using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Controls;
using SharpGen.Runtime;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using WinRT;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;

namespace SkyModel.Viewer;

internal enum PreviewMode
{
    White,
    Color,
    Wire,
    CompareHorizontal,
    CompareVertical,
}

internal readonly record struct PreviewViewport(
    PreviewMode Mode,
    uint Left,
    uint Top,
    uint Width,
    uint Height);

internal static class PreviewViewportLayout
{
    private static readonly PreviewMode[] ComparisonModes =
    [
        PreviewMode.White,
        PreviewMode.Color,
        PreviewMode.Wire,
    ];

    public static PreviewViewport[] Create(PreviewMode mode, uint width, uint height)
    {
        if (mode is not (PreviewMode.CompareHorizontal or PreviewMode.CompareVertical))
        {
            return [new PreviewViewport(mode, 0, 0, width, height)];
        }

        var horizontal = mode == PreviewMode.CompareHorizontal;
        var viewports = new PreviewViewport[ComparisonModes.Length];
        for (var index = 0; index < viewports.Length; index++)
        {
            var start = PartitionStart(horizontal ? width : height, index);
            var end = PartitionStart(horizontal ? width : height, index + 1);
            viewports[index] = horizontal
                ? new PreviewViewport(ComparisonModes[index], start, 0, end - start, height)
                : new PreviewViewport(ComparisonModes[index], 0, start, width, end - start);
        }
        return viewports;
    }

    private static uint PartitionStart(uint extent, int index) =>
        (uint)((ulong)extent * (uint)index / (uint)ComparisonModes.Length);
}

internal sealed unsafe class PreviewRenderer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SceneConstants
    {
        public Matrix4x4 WorldViewProjection;
        public Vector4 BaseColor;
        public Vector4 LightDirectionAndTexture;
        public Vector4 TextureOptions;
        public Vector4 PreviewLighting;
        public Vector4 PreviewLightTints;
        public Vector4 ClothField;
        public Vector4 ClothViewAndAmount;
        public Vector4 ClothRegion;
        public Vector4 SceneAmbient, SceneKey, SceneEdge, SceneDirection;
    }

    private static readonly FeatureLevel[] FeatureLevels =
    [
        FeatureLevel.Level_11_1,
        FeatureLevel.Level_11_0,
        FeatureLevel.Level_10_1,
        FeatureLevel.Level_10_0,
    ];

    private static readonly InputElementDescription[] InputElements =
    [
        new("POSITION", 0, Format.R32G32B32_Float, 0, 0),
        new("NORMAL", 0, Format.R32G32B32_Float, 12, 0),
        new("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
    ];

    private readonly SwapChainPanel _panel;
    private Vortice.WinUI.ISwapChainPanelNative? _panelNative;
    private IDXGIFactory2? _factory;
    private ID3D11Device? _device;
    private ID3D11DeviceContext? _context;
    private IDXGISwapChain3? _swapChain;
    private ID3D11Texture2D? _backBuffer;
    private ID3D11RenderTargetView? _renderTarget;
    private ID3D11Texture2D? _depthTexture;
    private ID3D11DepthStencilView? _depthView;
    private ID3D11VertexShader? _vertexShader;
    private ID3D11PixelShader? _pixelShader;
    private ID3D11InputLayout? _inputLayout;
    private ID3D11Buffer? _constantBuffer;
    private ID3D11RasterizerState? _solidRasterizer;
    private ID3D11RasterizerState? _wireRasterizer;
    private ID3D11DepthStencilState? _depthState;
    private ID3D11DepthStencilState? _arrowDepthState;
    private ID3D11SamplerState? _linearWrapSampler;
    private ID3D11SamplerState? _linearClampSampler;
    private ID3D11SamplerState? _pointWrapSampler;
    private ID3D11SamplerState? _pointClampSampler;
    private ID3D11Buffer? _vertexBuffer;
    private ID3D11Buffer? _indexBuffer;
    private ID3D11Buffer? _arrowVertexBufferX;
    private ID3D11Buffer? _arrowVertexBufferY;
    private ID3D11Buffer? _arrowVertexBufferZ;
    private ID3D11ShaderResourceView? _textureView;
    private ID3D11ShaderResourceView? _regionView;
    private ModelPayload? _scene;
    private PreviewMode _mode = PreviewMode.CompareHorizontal;
    private PreviewRenderSettings _renderSettings = PreviewRenderSettings.Default;
    private Color4 _background = new(0.97f, 0.97f, 0.97f, 1.0f);
    private Vector4 _wireColor = new(0.12f, 0.12f, 0.12f, 1.0f);
    private bool _showArrows = true;
    private float _yaw = -2.356f;
    private float _pitch = -0.35f;
    private float _zoom = 1.0f;
    private Vector3 _pan;
    private uint _width;
    private uint _height;

    internal (uint Width, uint Height)? BackBufferSize => _backBuffer is { } buffer
        ? (buffer.Description.Width, buffer.Description.Height)
        : null;
    private bool _disposed;
    private bool _recreating;

    public PreviewRenderer(SwapChainPanel panel)
    {
        _panel = panel;
        CreateDeviceResources();
        Resize();
    }

    public string AdapterName { get; private set; } = "Unknown";
    public FeatureLevel FeatureLevel { get; private set; }
    public bool UsesWarp { get; private set; }
    internal bool HasBacklightMask => _regionView is not null;

    public void SetScene(ModelPayload? scene)
    {
        _scene = scene;
        ReleaseSceneResources();
        if (scene is null)
        {
            Draw();
            return;
        }

        _vertexBuffer = _device!.CreateBuffer(scene.Vertices.AsSpan(), BindFlags.VertexBuffer);
        _indexBuffer = _device.CreateBuffer(scene.Indices.AsSpan(), BindFlags.IndexBuffer);
        if (scene.Texture is not null)
        {
            _textureView = CreateTextureView(scene.Texture);
            if (scene.BacklightMask is { } mask)
            {
                try { _regionView = CreateTextureView(mask.Texture); }
                catch (SharpGenException ex) when (!IsDeviceLost(ex.ResultCode))
                {
                    AppLog.Write($"Optional cloth region could not be uploaded; using original cloth shading: {ex.Message}");
                }
            }
        }

        BuildArrows();
        Frame();
    }

    public void SetMode(PreviewMode mode)
    {
        _mode = mode;
        Draw();
    }

    public void SetRenderSettings(PreviewRenderSettings settings)
    {
        if (_renderSettings == settings) return;
        _renderSettings = settings;
        if (_scene?.Texture is not null && _mode is not (PreviewMode.White or PreviewMode.Wire)) Draw();
    }

    public void SetTheme(Windows.UI.Color color, bool dark)
    {
        _background = new Color4(color.R / 255f, color.G / 255f, color.B / 255f, 1f);
        _wireColor = dark
            ? new Vector4(0.94f, 0.94f, 0.94f, 1f)
            : new Vector4(0.10f, 0.10f, 0.10f, 1f);
        Draw();
    }

    public void SetArrows(bool show)
    {
        _showArrows = show;
        Draw();
    }

    public void Resize(Windows.Foundation.Size? arrangedSize = null)
    {
        if (_disposed || _device is null) return;
        // Match the buffer to the arranged viewport. Cropping an oversized swap chain can
        // leave the compositor stretching the preview relative to the XAML comparison guides.
        var width = (uint)Math.Max(1, Math.Round((arrangedSize?.Width ?? _panel.ActualWidth) * _panel.CompositionScaleX));
        var height = (uint)Math.Max(1, Math.Round((arrangedSize?.Height ?? _panel.ActualHeight) * _panel.CompositionScaleY));
        if (_swapChain is not null && width == _width && height == _height)
        {
            UpdateMatrixTransform();
            return;
        }

        _width = width;
        _height = height;
        try
        {
            CreateSizeDependentResources();
            UpdateMatrixTransform();
            Draw();
        }
        catch (SharpGenException exception) when (IsDeviceLost(exception.ResultCode))
        {
            RecreateAfterDeviceLoss(exception.ResultCode);
        }
    }

    public void Orbit(double deltaX, double deltaY)
    {
        _yaw -= (float)deltaX * 0.01f;
        _pitch = Math.Clamp(_pitch + (float)deltaY * 0.01f, -1.45f, 1.45f);
        Draw();
    }

    public void Pan(double deltaX, double deltaY)
    {
        if (_scene is null) return;
        var direction = CameraDirection();
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, direction));
        var up = Vector3.Normalize(Vector3.Cross(direction, right));
        var scale = _scene.Radius * _zoom * 2.2f / Math.Max(1f, Math.Min(_width, _height));
        _pan += right * (float)-deltaX * scale + up * (float)deltaY * scale;
        Draw();
    }

    public void Zoom(int wheelDelta)
    {
        _zoom = Math.Clamp(_zoom * MathF.Exp(-wheelDelta * 0.0012f), 0.12f, 20f);
        Draw();
    }

    public void Frame()
    {
        _yaw = -2.356f;
        _pitch = -0.35f;
        _zoom = 1f;
        _pan = Vector3.Zero;
        Draw();
    }

    public void Draw()
    {
        if (_disposed || _context is null || _renderTarget is null || _depthView is null || _swapChain is null) return;
        try
        {
            _context.OMSetRenderTargets(_renderTarget, _depthView);
            _context.ClearRenderTargetView(_renderTarget, _background);
            _context.ClearDepthStencilView(_depthView, DepthStencilClearFlags.Depth, 1f, 0);
            if (_scene is not null && _vertexBuffer is not null && _indexBuffer is not null)
            {
                BindPipeline();
                foreach (var viewport in PreviewViewportLayout.Create(_mode, _width, _height))
                {
                    DrawViewport(viewport);
                }
            }

            if (_showArrows && _scene is not null
                && _arrowVertexBufferX is not null
                && _arrowVertexBufferY is not null
                && _arrowVertexBufferZ is not null)
            {
                foreach (var viewport in PreviewViewportLayout.Create(_mode, _width, _height))
                {
                    DrawArrowViewport(viewport, _arrowVertexBufferX, _arrowVertexBufferY, _arrowVertexBufferZ);
                }
            }

            var result = _swapChain.Present(1, PresentFlags.None);
            if (IsDeviceLost(result)) RecreateAfterDeviceLoss(result);
            else result.CheckError();
        }
        catch (SharpGenException exception) when (IsDeviceLost(exception.ResultCode))
        {
            RecreateAfterDeviceLoss(exception.ResultCode);
        }
    }

    private void CreateDeviceResources()
    {
        var flags = DeviceCreationFlags.BgraSupport;
#if DEBUG
        if (SdkLayersAvailable()) flags |= DeviceCreationFlags.Debug;
#endif
        var result = D3D11CreateDevice(
            null,
            DriverType.Hardware,
            flags,
            FeatureLevels,
            out var device,
            out var featureLevel,
            out var context);
        UsesWarp = result.Failure;
        if (result.Failure)
        {
            result = D3D11CreateDevice(
                null,
                DriverType.Warp,
                flags & ~DeviceCreationFlags.Debug,
                FeatureLevels,
                out device,
                out featureLevel,
                out context);
        }
        result.CheckError();

        _device = device;
        _context = context;
        FeatureLevel = featureLevel;
        _factory = CreateDXGIFactory1<IDXGIFactory2>();
        using (var dxgiDevice = _device.QueryInterface<IDXGIDevice>())
        {
            dxgiDevice.GetAdapter(out var adapter).CheckError();
            using (adapter)
            {
                AdapterName = adapter.Description.Description.TrimEnd('\0');
            }
        }

        CreatePipelineResources();
        AppLog.Write($"D3D11 renderer created: adapter={AdapterName}; featureLevel={FeatureLevel}; warp={UsesWarp}");
    }

    private void CreatePipelineResources()
    {
        var shaderSource = ReadShaderSource();
        var flags = ShaderFlags.EnableStrictness;
#if DEBUG
        flags |= ShaderFlags.Debug;
#else
        flags |= ShaderFlags.OptimizationLevel3;
#endif
        var vertexBytecode = Compiler.Compile(shaderSource, "VSMain", "Preview.hlsl", "vs_5_0", flags);
        var pixelBytecode = Compiler.Compile(shaderSource, "PSMain", "Preview.hlsl", "ps_5_0", flags);
        _vertexShader = _device!.CreateVertexShader(vertexBytecode.Span);
        _pixelShader = _device.CreatePixelShader(pixelBytecode.Span);
        _inputLayout = _device.CreateInputLayout(InputElements, vertexBytecode.Span);

        _constantBuffer = _device.CreateBuffer(new BufferDescription
        {
            ByteWidth = (uint)((sizeof(SceneConstants) + 15) & ~15),
            BindFlags = BindFlags.ConstantBuffer,
            CPUAccessFlags = CpuAccessFlags.Write,
            Usage = ResourceUsage.Dynamic,
        });
        _solidRasterizer = _device.CreateRasterizerState(new RasterizerDescription
        {
            FillMode = FillMode.Solid,
            CullMode = CullMode.None,
            DepthClipEnable = true,
            ScissorEnable = true,
        });
        _wireRasterizer = _device.CreateRasterizerState(new RasterizerDescription
        {
            FillMode = FillMode.Wireframe,
            CullMode = CullMode.None,
            DepthClipEnable = true,
            ScissorEnable = true,
        });
        _depthState = _device.CreateDepthStencilState(new DepthStencilDescription
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunction.LessEqual,
            StencilEnable = false,
        });
        _arrowDepthState = _device.CreateDepthStencilState(new DepthStencilDescription
        {
            DepthEnable = false,
            DepthWriteMask = DepthWriteMask.Zero,
            StencilEnable = false,
        });
        _linearWrapSampler = _device.CreateSamplerState(SamplerDescription.LinearWrap);
        _pointWrapSampler = _device.CreateSamplerState(SamplerDescription.PointWrap);
        _linearClampSampler = _device.CreateSamplerState(CreateSampler(Filter.MinMagMipLinear, TextureAddressMode.Clamp));
        _pointClampSampler = _device.CreateSamplerState(CreateSampler(Filter.MinMagMipPoint, TextureAddressMode.Clamp));
    }

    private void CreateSizeDependentResources()
    {
        _context!.UnsetRenderTargets();
        ReleaseSizeDependentResources();
        _context.Flush();

        if (_swapChain is null)
        {
            var description = new SwapChainDescription1
            {
                Width = _width,
                Height = _height,
                Format = Format.B8G8R8A8_UNorm,
                BufferCount = 2,
                BufferUsage = Usage.RenderTargetOutput,
                SampleDescription = SampleDescription.Default,
                Scaling = Scaling.Stretch,
                SwapEffect = SwapEffect.FlipSequential,
                AlphaMode = AlphaMode.Ignore,
            };
            using var temporarySwapChain = _factory!.CreateSwapChainForComposition(_device!, description, null);
            _swapChain = temporarySwapChain.QueryInterface<IDXGISwapChain3>();

            var guid = typeof(Vortice.WinUI.ISwapChainPanelNative).GUID;
            Marshal.ThrowExceptionForHR(((IWinRTObject)_panel).NativeObject.TryAs(guid, out var panelHandle));
            _panelNative = new Vortice.WinUI.ISwapChainPanelNative(panelHandle);
            _panelNative.SetSwapChain(_swapChain).CheckError();
        }
        else
        {
            var result = _swapChain.ResizeBuffers(2, _width, _height, Format.B8G8R8A8_UNorm, SwapChainFlags.None);
            if (IsDeviceLost(result))
            {
                RecreateAfterDeviceLoss(result);
                return;
            }
            result.CheckError();
        }

        _backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _renderTarget = _device!.CreateRenderTargetView(_backBuffer);
        _depthTexture = _device.CreateTexture2D(new Texture2DDescription
        {
            Width = _width,
            Height = _height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.D24_UNorm_S8_UInt,
            SampleDescription = SampleDescription.Default,
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.DepthStencil,
        });
        _depthView = _device.CreateDepthStencilView(_depthTexture);
    }

    private void UpdateMatrixTransform()
    {
        if (_swapChain is null) return;
        _swapChain.MatrixTransform = new Matrix3x2
        {
            M11 = 1f / Math.Max(_panel.CompositionScaleX, 0.01f),
            M22 = 1f / Math.Max(_panel.CompositionScaleY, 0.01f),
        };
    }

    private void BindPipeline()
    {
        _context!.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _context.IASetInputLayout(_inputLayout);
        _context.IASetVertexBuffer(0, _vertexBuffer!, (uint)sizeof(PreviewVertex));
        _context.IASetIndexBuffer(_indexBuffer!, Format.R32_UInt, 0);
        _context.VSSetShader(_vertexShader);
        _context.VSSetConstantBuffer(0, _constantBuffer!);
        _context.PSSetShader(_pixelShader);
        _context.PSSetConstantBuffer(0, _constantBuffer!);
        if (_textureView is not null)
        {
            _context.PSSetShaderResource(0, _textureView);
            if (_regionView is not null) _context.PSSetShaderResource(1, _regionView);
        }
        _context.OMSetDepthStencilState(_depthState);
    }

    private void DrawViewport(PreviewViewport viewport)
    {
        if (_scene is null || viewport.Width == 0 || viewport.Height == 0) return;
        _context!.RSSetViewport(new Viewport(
            viewport.Left,
            viewport.Top,
            viewport.Width,
            viewport.Height));
        _context.RSSetScissorRect(
            (int)viewport.Left,
            (int)viewport.Top,
            (int)(viewport.Left + viewport.Width),
            (int)(viewport.Top + viewport.Height));
        _context.RSSetState(viewport.Mode == PreviewMode.Wire ? _wireRasterizer : _solidRasterizer);
        _context.OMSetDepthStencilState(_depthState);

        var textureEnabled = viewport.Mode == PreviewMode.Color && _textureView is not null;
        var baseColor = viewport.Mode switch
        {
            PreviewMode.Wire => _wireColor,
            PreviewMode.White => SrgbToLinear(new Vector4(0.90f, 0.91f, 0.94f, 1f)),
            _ => Vector4.One,
        };
        var light = _renderSettings.ActiveScene;
        static Vector4 Pack(float[]? v, float w = 0) => v is null ? default : new(v[0], v[1], v[2], w);
        var constants = new SceneConstants
        {
            SceneAmbient = Pack(light?.Ambient, 1), SceneKey = Pack(light?.Key),
            SceneEdge = Pack(light?.Edge, light?.Bounce ?? 0), SceneDirection = Pack(light?.Direction),
            WorldViewProjection = CreateViewProjection(viewport.Width, viewport.Height),
            BaseColor = baseColor,
            LightDirectionAndTexture = textureEnabled ? new Vector4(-_renderSettings.ToKeyDirection(), 1f) : new Vector4(-0.45f, -0.72f, -0.53f, 0f),
            TextureOptions = new Vector4(
                _scene.Texture?.FlipV == true ? 1f : 0f,
                _scene.Texture?.Encoding == TextureEncoding.Bc4 ? 1f : 0f,
                0f,
                _renderSettings.TextureOnly ? 1f : 0f),
            PreviewLighting = _renderSettings.ToShaderLighting(),
            PreviewLightTints = _renderSettings.ToShaderLightTints(),
            ClothField = _scene.ClothField,
            ClothViewAndAmount = new Vector4(CameraDirection(), _renderSettings.ToShaderClothAmount()),
            ClothRegion = HasBacklightMask && _scene.BacklightMask is { } mask
                ? new(mask.Profile.Channel, mask.Profile.MaxUvV, mask.Texture.FlipV ? 1f : 0f, _renderSettings.ToShaderTransmission())
                : new(-1f, 0f, 0f, 0f),
        };
        SetConstantBuffer(constants);
        _context.PSSetSampler(0, SelectSampler(_scene.Texture));
        if (HasBacklightMask && _scene.BacklightMask is { } region) _context.PSSetSampler(1, SelectSampler(region.Texture));
        _context.DrawIndexed((uint)_scene.Indices.Length, 0, 0);
    }

    private void BuildArrows()
    {
        ReleaseArrows();
        if (_device is null || _scene is null) return;

        var radius = Math.Max(_scene.Radius, 0.0001f);
        var length = radius * 1.5f;
        var thickness = radius * 0.012f;
        var labelFacing = Vector3.Normalize(new Vector3(-1f, 0f, -1f));
        var labelUp = Vector3.UnitY;
        var labelSide = Vector3.Normalize(Vector3.Cross(labelFacing, labelUp));
        _arrowVertexBufferX = BuildArrowBuffer(_scene.Center, Vector3.UnitX, length, thickness, "X", labelUp, labelSide);
        _arrowVertexBufferY = BuildArrowBuffer(_scene.Center, Vector3.UnitY, length, thickness, "Y", labelUp, labelSide);
        _arrowVertexBufferZ = BuildArrowBuffer(_scene.Center, Vector3.UnitZ, length, thickness, "Z", labelUp, labelSide);
    }

    private ID3D11Buffer BuildArrowBuffer(
        Vector3 origin,
        Vector3 axis,
        float length,
        float thickness,
        string label,
        Vector3 labelUp,
        Vector3 labelSide)
    {
        var vertices = new List<PreviewVertex>();
        var right = axis.X != 0f ? Vector3.UnitY : Vector3.UnitX;
        var up = Vector3.Normalize(Vector3.Cross(axis, right));
        var side = Vector3.Normalize(Vector3.Cross(up, axis));
        var tip = origin + axis * length;
        var shaftStart = origin + axis * (length * 0.05f);
        var shaftEnd = origin + axis * (length * 0.85f);
        var p0 = shaftStart - side * thickness + up * thickness;
        var p1 = shaftStart - side * thickness - up * thickness;
        var p2 = shaftEnd - side * thickness - up * thickness;
        var p3 = shaftEnd - side * thickness + up * thickness;
        AddQuad(vertices, p0, p1, p2, p3);
        var headLeft = shaftEnd - side * (thickness * 2.2f);
        var headRight = shaftEnd + side * (thickness * 2.2f);
        var headUp = shaftEnd + up * (thickness * 2.2f);
        var headDown = shaftEnd - up * (thickness * 2.2f);
        AddTriangle(vertices, tip, headLeft, headUp);
        AddTriangle(vertices, tip, headUp, headRight);
        AddTriangle(vertices, tip, headRight, headDown);
        AddTriangle(vertices, tip, headDown, headLeft);

        AddAxisLabel(vertices, tip, labelUp, labelSide, thickness, label);

        return _device!.CreateBuffer(vertices.ToArray().AsSpan(), BindFlags.VertexBuffer);
    }

    private static void AddSegment(
        List<PreviewVertex> target,
        Vector3 a,
        Vector3 b,
        Vector3 planeNormal,
        float width)
    {
        var direction = b - a;
        var normal = Vector3.Normalize(Vector3.Cross(direction, planeNormal));
        if (normal.LengthSquared() < 1e-6f) return;
        var half = normal * width;
        AddQuad(target, a - half, a + half, b + half, b - half);
    }

    private static void AddQuad(List<PreviewVertex> target, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        AddTriangle(target, a, b, c);
        AddTriangle(target, a, c, d);
    }

    private static void AddTriangle(List<PreviewVertex> target, Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
        target.Add(new PreviewVertex(a, normal, Vector2.Zero));
        target.Add(new PreviewVertex(b, normal, Vector2.Zero));
        target.Add(new PreviewVertex(c, normal, Vector2.Zero));
    }

    private static void AddAxisLabel(
        List<PreviewVertex> target,
        Vector3 tip,
        Vector3 up,
        Vector3 side,
        float thickness,
        string label)
    {
        var width = thickness * 1.2f;
        var offset = tip + side * (thickness * 6f) + up * (thickness * 2f);
        var scale = thickness * 10f;
        var half = scale * 0.5f;
        var planeNormal = Vector3.Normalize(Vector3.Cross(side, up));

        var top = offset + up * half;
        var bottom = offset - up * half;
        var left = offset - side * half;
        var right = offset + side * half;

        void Segment(Vector3 a, Vector3 b) => AddSegment(target, a, b, planeNormal, width);

        switch (label)
        {
            case "X":
                Segment(top + side * -half, bottom + side * half);
                Segment(top + side * half, bottom + side * -half);
                break;
            case "Y":
                Segment(top + side * -half, offset);
                Segment(top + side * half, offset);
                Segment(offset, bottom);
                break;
            case "Z":
                Segment(top + side * -half, top + side * half);
                Segment(top + side * half, bottom + side * -half);
                Segment(bottom + side * -half, bottom + side * half);
                break;
        }
    }

    private void DrawArrowViewport(PreviewViewport viewport, ID3D11Buffer x, ID3D11Buffer y, ID3D11Buffer z)
    {
        if (_scene is null || viewport.Width == 0 || viewport.Height == 0)
        {
            return;
        }

        _context!.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _context.IASetInputLayout(_inputLayout);
        _context.VSSetShader(_vertexShader);
        _context.VSSetConstantBuffer(0, _constantBuffer!);
        _context.PSSetShader(_pixelShader);
        _context.PSSetConstantBuffer(0, _constantBuffer!);
        _context.PSSetShaderResource(0, null!);
        _context.OMSetDepthStencilState(_arrowDepthState);
        _context.PSSetSampler(0, _linearWrapSampler!);
        _context.RSSetState(_solidRasterizer);
        _context.RSSetViewport(new Viewport(
            viewport.Left,
            viewport.Top,
            viewport.Width,
            viewport.Height));
        _context.RSSetScissorRect(
            (int)viewport.Left,
            (int)viewport.Top,
            (int)(viewport.Left + viewport.Width),
            (int)(viewport.Top + viewport.Height));

        var projection = CreateArrowViewProjection(viewport.Width, viewport.Height);
        DrawArrowAxis(x, new Vector4(0.894f, 0.29f, 0.29f, 1f), projection);
        DrawArrowAxis(y, new Vector4(0.26f, 0.627f, 0.278f, 1f), projection);
        DrawArrowAxis(z, new Vector4(0.262f, 0.52f, 0.847f, 1f), projection);
    }

    private void DrawArrowAxis(ID3D11Buffer buffer, Vector4 color, Matrix4x4 viewProjection)
    {
        _context!.IASetVertexBuffer(0, buffer, (uint)sizeof(PreviewVertex));
        var constants = new SceneConstants
        {
            WorldViewProjection = viewProjection,
            BaseColor = SrgbToLinear(color),
            LightDirectionAndTexture = Vector4.Zero,
            TextureOptions = new Vector4(0f, 0f, 1f, 0f),
        };
        SetConstantBuffer(constants);
        var vertexCount = checked((int)(buffer.Description.ByteWidth / (uint)sizeof(PreviewVertex)));
        _context.Draw((uint)vertexCount, 0);
    }

    private Matrix4x4 CreateArrowViewProjection(uint width, uint height)
    {
        var radius = _scene!.Radius;
        var aspect = Math.Max(width / (float)Math.Max(height, 1), 0.01f);
        const float fieldOfView = 35f * MathF.PI / 180f;
        var halfVertical = fieldOfView * 0.5f;
        var halfHorizontal = MathF.Atan(MathF.Tan(halfVertical) * aspect);
        var fitAngle = MathF.Max(0.08f, MathF.Min(halfVertical, halfHorizontal));
        var distance = radius / MathF.Sin(fitAngle) * _zoom;
        var target = _scene.Center + _pan;
        var eye = target + CameraDirection() * distance;
        var nearPlane = Math.Max(radius * 0.005f, 0.0001f);
        var farPlane = Math.Max(distance + radius * 4f, nearPlane + 1f);
        var view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspect, nearPlane, farPlane);
        return view * projection;
    }

    private void ReleaseArrows()
    {
        _arrowVertexBufferX?.Dispose();
        _arrowVertexBufferY?.Dispose();
        _arrowVertexBufferZ?.Dispose();
        _arrowVertexBufferX = null;
        _arrowVertexBufferY = null;
        _arrowVertexBufferZ = null;
    }

    private Matrix4x4 CreateViewProjection(uint width, uint height)
    {
        var radius = _scene!.Radius;
        var aspect = Math.Max(width / (float)Math.Max(height, 1), 0.01f);
        const float fieldOfView = 35f * MathF.PI / 180f;
        var halfVertical = fieldOfView * 0.5f;
        var halfHorizontal = MathF.Atan(MathF.Tan(halfVertical) * aspect);
        var fitAngle = MathF.Max(0.08f, MathF.Min(halfVertical, halfHorizontal));
        var distance = radius / MathF.Sin(fitAngle) * _zoom;
        var target = _scene.Center + _pan;
        var eye = target + CameraDirection() * distance;
        var nearPlane = Math.Max(radius * 0.005f, 0.0001f);
        var farPlane = Math.Max(distance + radius * 4f, nearPlane + 1f);
        var view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspect, nearPlane, farPlane);
        return view * projection;
    }

    private Vector3 CameraDirection()
    {
        var cosPitch = MathF.Cos(_pitch);
        return Vector3.Normalize(new Vector3(
            MathF.Sin(_yaw) * cosPitch,
            MathF.Sin(_pitch),
            MathF.Cos(_yaw) * cosPitch));
    }

    private void SetConstantBuffer(SceneConstants constants)
    {
        var mapped = _context!.Map(_constantBuffer!, MapMode.WriteDiscard);
        Unsafe.Copy(mapped.DataPointer.ToPointer(), ref constants);
        _context.Unmap(_constantBuffer!, 0);
    }

    private ID3D11ShaderResourceView CreateTextureView(TextureData data)
    {
        var format = data.Encoding switch
        {
            TextureEncoding.Rgba8 => data.IsSrgb ? Format.R8G8B8A8_UNorm_SRgb : Format.R8G8B8A8_UNorm,
            TextureEncoding.Bc1 => data.IsSrgb ? Format.BC1_UNorm_SRgb : Format.BC1_UNorm,
            TextureEncoding.Bc3 => data.IsSrgb ? Format.BC3_UNorm_SRgb : Format.BC3_UNorm,
            TextureEncoding.Bc4 => Format.BC4_UNorm,
            TextureEncoding.Bc7 => data.IsSrgb ? Format.BC7_UNorm_SRgb : Format.BC7_UNorm,
            _ => throw new ArgumentOutOfRangeException(nameof(data)),
        };
        var handles = new GCHandle[data.Mips.Count];
        try
        {
            var subresources = new SubresourceData[data.Mips.Count];
            for (var index = 0; index < data.Mips.Count; index++)
            {
                var mip = data.Mips[index];
                handles[index] = GCHandle.Alloc(mip.Data, GCHandleType.Pinned);
                subresources[index] = new SubresourceData(
                    handles[index].AddrOfPinnedObject(),
                    (uint)mip.RowPitch,
                    (uint)mip.Data.Length);
            }

            using var texture = _device!.CreateTexture2D(new Texture2DDescription
            {
                Width = (uint)data.Width,
                Height = (uint)data.Height,
                MipLevels = (uint)data.Mips.Count,
                ArraySize = 1,
                Format = format,
                SampleDescription = SampleDescription.Default,
                Usage = ResourceUsage.Immutable,
                BindFlags = BindFlags.ShaderResource,
            }, subresources);
            return _device.CreateShaderResourceView(texture);
        }
        finally
        {
            foreach (var handle in handles)
            {
                if (handle.IsAllocated) handle.Free();
            }
        }
    }

    private ID3D11SamplerState SelectSampler(TextureData? data)
    {
        if (data?.Linear != false)
        {
            return data?.Repeat != false ? _linearWrapSampler! : _linearClampSampler!;
        }
        return data.Repeat ? _pointWrapSampler! : _pointClampSampler!;
    }

    private static SamplerDescription CreateSampler(Filter filter, TextureAddressMode addressMode) => new()
    {
        Filter = filter,
        AddressU = addressMode,
        AddressV = addressMode,
        AddressW = addressMode,
        MaxLOD = float.MaxValue,
    };

    private static Vector4 SrgbToLinear(Vector4 color)
    {
        static float Convert(float value) => value <= 0.04045f
            ? value / 12.92f
            : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
        return new Vector4(Convert(color.X), Convert(color.Y), Convert(color.Z), color.W);
    }

    private static bool IsDeviceLost(Result result) => result == Vortice.DXGI.ResultCode.DeviceRemoved
        || result == Vortice.DXGI.ResultCode.DeviceReset
        || result == Vortice.DXGI.ResultCode.DriverInternalError;

    private void RecreateAfterDeviceLoss(Result reason)
    {
        if (_recreating || _disposed) return;
        _recreating = true;
        try
        {
            var removedReason = _device?.DeviceRemovedReason ?? reason;
            AppLog.Write($"D3D11 device lost: result={reason}; reason={removedReason}");
            var scene = _scene;
            ReleaseAllResources(false);
            CreateDeviceResources();
            Resize();
            if (scene is not null) SetScene(scene);
        }
        finally
        {
            _recreating = false;
        }
    }

    internal static string ReadShaderSource()
    {
        static string Read(string file)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SkyModel.Viewer.Rendering." + file)
                ?? throw new InvalidOperationException($"Embedded {file} was not found.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        return Read("Preview.hlsl").Replace("#include \"cloth-preview.glsl\"", Read("cloth-preview.glsl"), StringComparison.Ordinal);
    }

    private void ReleaseSceneResources()
    {
        _context?.PSSetShaderResource(0, null!);
        _context?.PSSetShaderResource(1, null!);
        _textureView?.Dispose();
        _regionView?.Dispose();
        _indexBuffer?.Dispose();
        _vertexBuffer?.Dispose();
        ReleaseArrows();
        _textureView = null;
        _regionView = null;
        _indexBuffer = null;
        _vertexBuffer = null;
    }

    private void ReleaseSizeDependentResources()
    {
        _depthView?.Dispose();
        _depthTexture?.Dispose();
        _renderTarget?.Dispose();
        _backBuffer?.Dispose();
        _depthView = null;
        _depthTexture = null;
        _renderTarget = null;
        _backBuffer = null;
    }

    private void ReleaseAllResources(bool detachPanel)
    {
        _context?.UnsetRenderTargets();
        ReleaseSceneResources();
        ReleaseSizeDependentResources();
        _pointClampSampler?.Dispose();
        _pointWrapSampler?.Dispose();
        _linearClampSampler?.Dispose();
        _linearWrapSampler?.Dispose();
        _arrowDepthState?.Dispose();
        _depthState?.Dispose();
        _wireRasterizer?.Dispose();
        _solidRasterizer?.Dispose();
        _constantBuffer?.Dispose();
        _inputLayout?.Dispose();
        _pixelShader?.Dispose();
        _vertexShader?.Dispose();
        if (detachPanel) _panelNative?.SetSwapChain(null);
        _panelNative?.Dispose();
        _swapChain?.Dispose();
        _context?.Dispose();
        _device?.Dispose();
        _factory?.Dispose();
        _panelNative = null;
        _swapChain = null;
        _context = null;
        _device = null;
        _factory = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseAllResources(true);
        GC.SuppressFinalize(this);
    }
}
