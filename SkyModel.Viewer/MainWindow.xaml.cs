using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using SkyModel.Core.Indexing;
using SkyModel.Core.Models;
using SkyModel.Core.Parsing;
using SkyModel.Core.Resources;
using Windows.ApplicationModel.DataTransfer;
using WinRT.Interop;

namespace SkyModel.Viewer;

public sealed partial class MainWindow : Window
{
    private enum PointerOperation
    {
        None,
        Pan,
        Orbit,
    }

    private enum BusyOperation
    {
        None,
        Index,
        Render,
    }

    private const int InitialMeshDisplayLimit = 100;
    private static readonly TimeSpan NotificationAutoDismissDelay = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions ModelInfoJsonOptions = new() { WriteIndented = true };
    private readonly ViewerSettings _settings = SettingsStore.Load();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _windowSizeSaveTimer;
    private List<MeshCatalogEntry> _meshes = [];
    private MeshListItem? _selectedItem;
    private ModelPayload? _payload;
    private PreviewRenderer? _renderer;
    private uint _pointerId;
    private PointerOperation _pointerOperation;
    private Windows.Foundation.Point _lastPointer;
    private bool _startupScanStarted;
    private int _renderRequest;
    private PreviewMode _previewMode = PreviewMode.CompareHorizontal;
    private BusyOperation _busyOperation;
    private bool _modelTransitionActive;
    private int _notificationVersion;
    private bool _notificationIsPersistent;
    private Storyboard? _notificationStoryboard;

    public MainWindow()
    {
        InitializeComponent();
        ApplyWindowIcon();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Clamp(_settings.WindowWidth, 640, 3840),
            Math.Clamp(_settings.WindowHeight, 600, 2160)));

        _windowSizeSaveTimer = DispatcherQueue.CreateTimer();
        _windowSizeSaveTimer.Interval = TimeSpan.FromMilliseconds(300);
        _windowSizeSaveTimer.IsRepeating = false;
        _windowSizeSaveTimer.Tick += (_, _) => SettingsStore.Save(_settings);
        AppWindow.Changed += (_, args) =>
        {
            if (!args.DidSizeChange || !TryCaptureWindowSize()) return;
            _windowSizeSaveTimer.Stop();
            _windowSizeSaveTimer.Start();
        };

        ApplyTheme();
        AutoLoadSwitch.IsOn = _settings.AutoLoadSavedPath;
        AutoRenderSwitch.IsOn = _settings.AutoRenderOnSelection;
        InvertHorizontalOrbitSwitch.IsOn = _settings.InvertHorizontalOrbit;
        InvertVerticalOrbitSwitch.IsOn = _settings.InvertVerticalOrbit;
        InstallPathBox.Text = IsSavedPathValid()
            ? _settings.SkyInstallPath!
            : SkyInstallScanner.FindDefaultInstallLocation() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(InstallPathBox.Text)) SaveInstallPath(InstallPathBox.Text);
        RefreshInteractionState();

        Closed += (_, _) =>
        {
            _windowSizeSaveTimer.Stop();
            TryCaptureWindowSize();
            SettingsStore.Save(_settings);
            _renderer?.Dispose();
            _renderer = null;
        };
    }

    private void ApplyWindowIcon()
    {
        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "SkyModelViewer.ico");
        if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
    }

    private bool TryCaptureWindowSize()
    {
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter
            && presenter.State != Microsoft.UI.Windowing.OverlappedPresenterState.Restored)
        {
            return false;
        }

        var size = AppWindow.Size;
        if (size.Width <= 0 || size.Height <= 0) return false;
        _settings.WindowWidth = size.Width;
        _settings.WindowHeight = size.Height;
        return true;
    }

    private bool IsSavedPathValid() => !string.IsNullOrWhiteSpace(_settings.SkyInstallPath)
        && SkyInstallScanner.IsValidInstallLocation(_settings.SkyInstallPath);

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (_startupScanStarted) return;
        _startupScanStarted = true;
        if (_settings.AutoLoadSavedPath && IsSavedPathValid())
        {
            await ScanInstallPathAsync(_settings.SkyInstallPath!);
        }
    }

    private void AutoLoadSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoLoadSavedPath = AutoLoadSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void AutoRenderSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoRenderOnSelection = AutoRenderSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void InvertHorizontalOrbitSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.InvertHorizontalOrbit = InvertHorizontalOrbitSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void InvertVerticalOrbitSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.InvertVerticalOrbit = InvertVerticalOrbitSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.Theme = _settings.Theme switch
        {
            AppTheme.System => AppTheme.Light,
            AppTheme.Light => AppTheme.Dark,
            _ => AppTheme.System,
        };
        SettingsStore.Save(_settings);
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        RootGrid.RequestedTheme = _settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ThemeButtonText.Text = _settings.Theme switch
        {
            AppTheme.Light => "浅色模式",
            AppTheme.Dark => "深色模式",
            _ => "跟随系统",
        };
        DispatcherQueue.TryEnqueue(UpdateRendererTheme);
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selectedFile = NativeFilePicker.PickSkyExecutable(WindowNative.GetWindowHandle(this));
            if (selectedFile is null) return;

            var installDirectory = System.IO.Path.GetDirectoryName(selectedFile);
            if (string.IsNullOrWhiteSpace(installDirectory)
                || !SkyInstallScanner.IsValidInstallLocation(installDirectory))
            {
                SetStatus("所选 Sky.exe 不包含 data/assets", InfoBarSeverity.Error);
                ShowTransientNotification("所选 Sky.exe 不包含 data/assets", InfoBarSeverity.Error);
                return;
            }

            InstallPathBox.Text = installDirectory;
            SaveInstallPath(installDirectory);
            SetStatus("已选择 Sky.exe");
            ShowTransientNotification("已选择 Sky.exe", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Sky.exe picker failed: {ex}");
            SetStatus($"无法打开文件选择器: {ex.Message}", InfoBarSeverity.Error);
            ShowTransientNotification($"无法打开文件选择器: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        await ScanInstallPathAsync(InstallPathBox.Text.Trim().Trim('"'));
    }

    private async Task ScanInstallPathAsync(string path)
    {
        if (!SkyInstallScanner.IsValidInstallLocation(path))
        {
            SetStatus("无效的 Sky 安装目录", InfoBarSeverity.Error);
            ShowTransientNotification("无效的 Sky 安装目录", InfoBarSeverity.Error);
            return;
        }

        var notification = BeginProgressNotification("正在索引 Sky 资源...");
        SetBusyOperation(BusyOperation.Index);
        try
        {
            SetStatus("正在索引资源...");
            await Task.Yield();
            var result = await Task.Run(() => SkyInstallScanner.Scan(path));
            _meshes = result.Meshes;
            ClearSelectionAndPreview(false);
            SaveInstallPath(result.InstallRoot);
            ApplyFilter();
            ShowIndexInfo(result.InstallRoot, result.AssetsRoot, result.Meshes.Count);
            SetStatus($"已索引 {result.Meshes.Count:N0} 个模型");
            CompleteProgressNotification(notification, $"已索引 {result.Meshes.Count:N0} 个模型", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
            SetStatus($"索引失败: {ex.Message}", InfoBarSeverity.Error);
            CompleteProgressNotification(notification, $"索引失败: {ex.Message}", InfoBarSeverity.Error);
        }
        finally
        {
            SetBusyOperation(BusyOperation.None);
        }
    }

    private void SaveInstallPath(string path)
    {
        _settings.SkyInstallPath = path;
        SettingsStore.Save(_settings);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        var matching = string.IsNullOrEmpty(query)
            ? _meshes
            : _meshes.Where(entry =>
                entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || entry.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        var displayed = matching.Take(InitialMeshDisplayLimit).Select(entry => new MeshListItem(entry)).ToList();
        MeshList.ItemsSource = displayed;
        MeshCountText.Text = matching.Count > displayed.Count
            ? $"显示前 {displayed.Count:N0} / {matching.Count:N0} 个模型；请筛选缩小范围"
            : query.Length == 0
                ? $"{_meshes.Count:N0} 个模型"
                : $"{matching.Count:N0} / {_meshes.Count:N0} 个模型";
    }

    private async void MeshList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_busyOperation != BusyOperation.None) return;
        if (MeshList.SelectedItem is not MeshListItem item) return;
        _selectedItem = item;
        SelectionTitle.Text = item.Name;
        SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath} | 等待渲染";
        ShowSelectedModelInfo(item);
        RefreshInteractionState();
        if (_settings.AutoRenderOnSelection) await LoadMeshAsync(item);
    }

    private async void RenderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is not null) await LoadMeshAsync(_selectedItem);
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e) => ClearSelectionAndPreview(true);

    private void ClearSelectionAndPreview(bool announce)
    {
        _renderRequest++;
        EndModelTransition();
        _selectedItem = null;
        _payload = null;
        MeshList.SelectedItem = null;
        SelectionTitle.Text = "未选择模型";
        SelectionMeta.Text = string.Empty;
        ShowEmptyModelInfo();
        PreviewHint.Text = "选择一个模型以预览";
        PreviewHint.Visibility = Visibility.Visible;
        _renderer?.SetScene(null);
        RefreshInteractionState();
        if (announce) SetStatus("已清空模型选择与预览");
    }

    private async Task LoadMeshAsync(MeshListItem item)
    {
        var request = ++_renderRequest;
        var notification = BeginProgressNotification($"正在加载 {item.Name}...");
        var completed = false;
        SetBusyOperation(BusyOperation.Render);
        try
        {
            BeginModelTransition("正在读取模型...");
            UpdateProgressNotification(notification, "正在读取模型...");
            SetStatus($"正在加载 {item.Name}...");
            await Task.Yield();

            UpdateModelTransition("正在解析模型...");
            UpdateProgressNotification(notification, "正在解析模型...");
            var loaded = await Task.Run(() =>
            {
                var mesh = TgcMeshReader.ReadMesh(item.Entry.FullPath);
                var material = SkyResourceResolver.ResolveMaterial(item.Entry.FullPath);
                var scale = SkyResourceResolver.ResolveScale(item.Entry.FullPath) ?? 1f;
                var texturePath = material is null
                    ? null
                    : SkyResourceResolver.FindTextureFile(item.Entry.FullPath, material.DiffuseTex);
                return (Mesh: mesh, Material: material, Scale: scale, TexturePath: texturePath);
            });
            if (request != _renderRequest) return;

            UpdateModelTransition("正在读取颜色贴图...");
            UpdateProgressNotification(notification, "正在读取颜色贴图...");
            TextureData? texture = null;
            string? textureError = null;
            if (loaded.Material is null || string.IsNullOrWhiteSpace(loaded.Material.DiffuseTex))
            {
                textureError = "未找到关联材质或 diffuseTex";
            }
            else if (loaded.TexturePath is null)
            {
                textureError = $"找不到贴图文件: {loaded.Material.DiffuseTex}";
            }
            else
            {
                try
                {
                    UpdateProgressNotification(notification, "正在读取颜色贴图...");
                    texture = await TextureData.LoadAsync(loaded.TexturePath);
                }
                catch (Exception ex)
                {
                    textureError = $"贴图加载失败: {ex.Message}";
                    AppLog.Write($"Texture load failed: path={loaded.TexturePath}; error={ex}");
                }
            }
            if (request != _renderRequest) return;

            UpdateModelTransition("正在准备渲染数据...");
            UpdateProgressNotification(notification, "正在准备渲染数据...");
            _payload = await Task.Run(() => ModelPayloadFactory.Create(
                loaded.Mesh,
                loaded.Scale,
                loaded.Material,
                loaded.TexturePath,
                texture,
                textureError));
            if (request != _renderRequest) return;

            SelectionTitle.Text = loaded.Mesh.Name;
            SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath}";
            PreviewHint.Visibility = Visibility.Collapsed;
            _renderer?.SetScene(_payload);
            ShowModelInfo(item, _payload);
            EndModelTransition();

            var textureStatus = texture is null
                ? $"颜色模式回退白模: {textureError}"
                : $"{texture.DisplayFormat} {texture.Width}x{texture.Height}";
            AppLog.Write(
                $"Model loaded: path={loaded.Mesh.SourcePath}; triangles={_payload.TriangleCount}; "
                + $"texture={loaded.TexturePath ?? "<none>"}; textureStatus={textureStatus}");
            SetStatus(
                $"已加载 {loaded.Mesh.Name} · {textureStatus}",
                texture is null ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            CompleteProgressNotification(
                notification,
                $"已加载 {loaded.Mesh.Name} · {textureStatus}",
                texture is null ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            completed = true;
        }
        catch (Exception ex)
        {
            if (request != _renderRequest) return;
            AppLog.Write(ex.ToString());
            ShowModelLoadFailure(item, ex.Message);
            SetStatus($"加载失败: {ex.Message}", InfoBarSeverity.Error);
            CompleteProgressNotification(notification, $"加载失败: {ex.Message}", InfoBarSeverity.Error);
            completed = true;
        }
        finally
        {
            if (!completed) CancelProgressNotification(notification);
            if (_busyOperation == BusyOperation.Render) SetBusyOperation(BusyOperation.None);
        }
    }

    private void BeginModelTransition(string stage)
    {
        _modelTransitionActive = true;
        _payload = null;
        _renderer?.SetScene(null);
        PreviewHint.Visibility = Visibility.Collapsed;
        SelectionInfoContent.Visibility = Visibility.Collapsed;
        SelectionLoadingContent.Visibility = Visibility.Visible;
        PreviewLoadingOverlay.Visibility = Visibility.Visible;
        ModelInfoHeaderContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingHeader.Visibility = Visibility.Visible;
        ModelInfoContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingContent.Visibility = Visibility.Visible;
        UpdateModelTransition(stage);
    }

    private void UpdateModelTransition(string stage)
    {
        SelectionLoadingStageText.Text = stage;
        PreviewLoadingStageText.Text = stage;
        ModelInfoLoadingStageText.Text = stage;
        InfoSummaryText.Text = stage;
        RefreshInteractionState();
    }

    private void EndModelTransition()
    {
        _modelTransitionActive = false;
        SelectionInfoContent.Visibility = Visibility.Visible;
        SelectionLoadingContent.Visibility = Visibility.Collapsed;
        PreviewLoadingOverlay.Visibility = Visibility.Collapsed;
        ModelInfoHeaderContent.Visibility = Visibility.Visible;
        ModelInfoLoadingHeader.Visibility = Visibility.Collapsed;
        ModelInfoContent.Visibility = Visibility.Visible;
        ModelInfoLoadingContent.Visibility = Visibility.Collapsed;
        RefreshInteractionState();
    }

    private void ShowModelLoadFailure(MeshListItem item, string message)
    {
        _payload = null;
        _renderer?.SetScene(null);
        EndModelTransition();
        SelectionTitle.Text = item.Name;
        SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath} | 加载失败: {message}";
        ShowSelectedModelInfo(item);
        InfoSummaryText.Text = "模型加载失败";
        InfoTextureValue.Text = "未加载";
        SetPathValue(InfoTexturePathValue, "—");
        InfoMaterialValue.Text = "加载失败";
        InfoShaderValue.Text = "—";
        InfoSamplerValue.Text = "—";
        PreviewHint.Text = "模型加载失败";
        PreviewHint.Visibility = Visibility.Visible;
    }

    private void ShowEmptyModelInfo()
    {
        InfoSummaryText.Text = "选择模型后显示详细信息";
        InfoCategoryValue.Text = "—";
        InfoVertexValue.Text = "—";
        InfoTriangleValue.Text = "—";
        InfoTextureValue.Text = "—";
        SetPathValue(InfoRelativePathValue, "—");
        SetPathValue(InfoAbsolutePathValue, "—");
        SetPathValue(InfoTexturePathValue, "—");
        InfoMaterialValue.Text = "—";
        InfoShaderValue.Text = "—";
        InfoSamplerValue.Text = "—";
        InfoGpuValue.Text = RendererDisplayName();
    }

    private void ShowIndexInfo(string installRoot, string assetsRoot, int count)
    {
        ShowEmptyModelInfo();
        InfoSummaryText.Text = $"已索引 {count:N0} 个模型";
        InfoCategoryValue.Text = "资源索引";
        SetPathValue(InfoAbsolutePathValue, installRoot);
        SetPathValue(InfoRelativePathValue, assetsRoot);
    }

    private void ShowSelectedModelInfo(MeshListItem item)
    {
        ShowEmptyModelInfo();
        InfoSummaryText.Text = "已选择，等待渲染";
        InfoCategoryValue.Text = item.Entry.Category;
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, item.Entry.FullPath);
        CopyModelInfoButton.IsEnabled = true;
    }

    private void ShowModelInfo(MeshListItem item, ModelPayload payload)
    {
        var texture = payload.Texture;
        var textureDisplay = texture is null
            ? "白模回退"
            : $"{texture.DisplayFormat} {texture.Width}×{texture.Height}";
        InfoSummaryText.Text = $"{payload.Vertices.Length:N0} 顶点 · {payload.TriangleCount:N0} 三角面 · {textureDisplay}";
        InfoCategoryValue.Text = item.Entry.Category;
        InfoVertexValue.Text = payload.Vertices.Length.ToString("N0");
        InfoTriangleValue.Text = payload.DroppedTriangles == 0
            ? payload.TriangleCount.ToString("N0")
            : $"{payload.TriangleCount:N0}（丢弃 {payload.DroppedTriangles:N0}）";
        InfoTextureValue.Text = textureDisplay;
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, payload.SourcePath);
        SetPathValue(InfoTexturePathValue, payload.TexturePath ?? payload.TextureError ?? "未找到");
        InfoMaterialValue.Text = JoinAvailable(payload.Material?.Source, payload.Material?.Name);
        InfoShaderValue.Text = ValueOrFallback(payload.Material?.Shader);
        InfoSamplerValue.Text = texture is null
            ? "—"
            : $"{(texture.Linear ? "线性" : "点采样")} · {(texture.Repeat ? "重复" : "钳制")} · {(texture.FlipV ? "翻转 V" : "保持 V")}";
        InfoGpuValue.Text = RendererDisplayName();
        CopyModelInfoButton.IsEnabled = true;
    }

    private string RendererDisplayName() => _renderer is null
        ? "等待 D3D11"
        : $"{_renderer.AdapterName} · {_renderer.FeatureLevel}{(_renderer.UsesWarp ? " · WARP" : string.Empty)}";

    private static void SetPathValue(TextBlock target, string value)
    {
        target.Text = value;
        ToolTipService.SetToolTip(target, value == "—" ? null : value);
    }

    private static string JoinAvailable(params string?[] values)
    {
        var available = values.Where(value => !string.IsNullOrWhiteSpace(value));
        var result = string.Join(" · ", available);
        return result.Length == 0 ? "未找到" : result;
    }

    private static string ValueOrFallback(string? value) => string.IsNullOrWhiteSpace(value) ? "未找到" : value;

    private void CopyModelInfoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        try
        {
            var json = JsonSerializer.Serialize(BuildModelInfoExport(_selectedItem, _payload), ModelInfoJsonOptions);
            var package = new DataPackage();
            package.SetText(json);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            SetStatus("模型信息 JSON 已复制", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Copy model info failed: {ex}");
            SetStatus($"复制模型信息失败: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private object BuildModelInfoExport(MeshListItem item, ModelPayload? payload)
    {
        var file = new FileInfo(item.Entry.FullPath);
        return new
        {
            schemaVersion = 1,
            exportedAt = DateTimeOffset.Now,
            application = new { name = "Sky Model Viewer", frontend = "WinUI", renderer = "D3D11" },
            model = new
            {
                name = item.Name,
                category = item.Entry.Category,
                paths = new { relative = item.Entry.RelativePath, absolute = item.Entry.FullPath },
                file = new
                {
                    extension = file.Extension,
                    sizeBytes = file.Exists ? file.Length : (long?)null,
                    lastModified = file.Exists ? file.LastWriteTimeUtc : (DateTime?)null,
                },
                geometry = BuildGeometryExport(payload),
                material = BuildMaterialExport(payload),
                texture = BuildTextureExport(payload),
            },
            renderer = _renderer is null ? null : new
            {
                api = "Direct3D 11",
                adapter = _renderer.AdapterName,
                featureLevel = _renderer.FeatureLevel.ToString(),
                hardwareAccelerated = !_renderer.UsesWarp,
                mode = _previewMode.ToString(),
            },
        };
    }

    private static object? BuildGeometryExport(ModelPayload? payload) => payload is null ? null : new
    {
        version = $"0x{payload.MeshVersion:X}",
        animated = payload.IsAnimated,
        vertices = payload.Vertices.Length,
        triangles = payload.TriangleCount,
        droppedTriangles = payload.DroppedTriangles,
        uvCount = payload.UvCount,
        scale = payload.Scale,
        bounds = new
        {
            center = new { x = payload.Center.X, y = payload.Center.Y, z = payload.Center.Z },
            radius = payload.Radius,
        },
    };

    private static object? BuildMaterialExport(ModelPayload? payload)
    {
        var material = payload?.Material;
        return material is null ? null : new
        {
            material.Name,
            material.Source,
            material.Shader,
            diffuseTexture = material.DiffuseTex,
            secondaryDiffuseTexture = material.Diffuse2Tex,
            normalTexture = material.NormTex,
            maskTexture = material.MaskTex,
            attributeTexture = material.AttribTex,
            material.BaseRgba,
            material.SelfLit,
            material.EmissionScale,
            material.NormalScale,
        };
    }

    private static object? BuildTextureExport(ModelPayload? payload)
    {
        if (payload is null) return null;
        var texture = payload.Texture;
        return new
        {
            reference = payload.Material?.DiffuseTex,
            absolutePath = payload.TexturePath,
            loaded = texture is not null,
            error = payload.TextureError,
            format = texture?.DisplayFormat,
            width = texture?.Width,
            height = texture?.Height,
            mipLevels = texture?.Mips.Count,
            isSrgb = texture?.IsSrgb,
            flipV = texture?.FlipV,
            filtering = texture is null ? null : texture.Linear ? "linear" : "point",
            addressing = texture is null ? null : texture.Repeat ? "repeat" : "clamp",
        };
    }

    private void PreviewModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton button
            || !int.TryParse(button.Tag?.ToString(), out var index)
            || !Enum.IsDefined(typeof(PreviewMode), index))
        {
            return;
        }

        _previewMode = (PreviewMode)index;
        var buttons = new[]
        {
            WhiteModeButton,
            ColorModeButton,
            WireModeButton,
            CompareHorizontalModeButton,
            CompareVerticalModeButton,
        };
        for (var buttonIndex = 0; buttonIndex < buttons.Length; buttonIndex++)
        {
            buttons[buttonIndex].IsChecked = buttonIndex == index;
        }

        CompareHorizontalOverlay.Visibility = _previewMode == PreviewMode.CompareHorizontal
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompareVerticalOverlay.Visibility = _previewMode == PreviewMode.CompareVertical
            ? Visibility.Visible
            : Visibility.Collapsed;
        _renderer?.SetMode(_previewMode);
    }

    private void PreviewPanel_Loaded(object sender, RoutedEventArgs e)
    {
        if (_renderer is not null) return;
        try
        {
            _renderer = new PreviewRenderer(PreviewPanel);
            _renderer.SetMode(_previewMode);
            UpdateRendererTheme();
            if (_payload is not null)
            {
                _renderer.SetScene(_payload);
                if (_selectedItem is not null) ShowModelInfo(_selectedItem, _payload);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"D3D11 renderer initialization failed: {ex}");
            SetStatus($"D3D11 渲染器初始化失败: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private void PreviewPanel_SizeChanged(object sender, SizeChangedEventArgs e) => _renderer?.Resize();

    private void PreviewPanel_CompositionScaleChanged(SwapChainPanel sender, object args) => _renderer?.Resize();

    private void PreviewSurface_ActualThemeChanged(FrameworkElement sender, object args) => UpdateRendererTheme();

    private void UpdateRendererTheme()
    {
        if (_renderer is null) return;
        var color = (PreviewSurface.Background as SolidColorBrush)?.Color
            ?? Windows.UI.Color.FromArgb(255, 247, 247, 247);
        _renderer.SetTheme(color, RootGrid.ActualTheme == ElementTheme.Dark);
    }

    private void PreviewPanel_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(PreviewPanel);
        _pointerOperation = point.Properties.IsMiddleButtonPressed
            ? PointerOperation.Orbit
            : point.Properties.IsLeftButtonPressed
                ? PointerOperation.Pan
                : PointerOperation.None;
        if (_pointerOperation == PointerOperation.None) return;

        _pointerId = e.Pointer.PointerId;
        _lastPointer = point.Position;
        PreviewPanel.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void PreviewPanel_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_pointerId != e.Pointer.PointerId || _pointerOperation == PointerOperation.None) return;
        var position = e.GetCurrentPoint(PreviewPanel).Position;
        var deltaX = position.X - _lastPointer.X;
        var deltaY = position.Y - _lastPointer.Y;
        _lastPointer = position;

        if (_pointerOperation == PointerOperation.Pan)
        {
            _renderer?.Pan(deltaX, deltaY);
        }
        else
        {
            var horizontal = _settings.InvertHorizontalOrbit ? -deltaX : deltaX;
            var vertical = _settings.InvertVerticalOrbit ? -deltaY : deltaY;
            _renderer?.Orbit(horizontal, vertical);
        }
        e.Handled = true;
    }

    private void PreviewPanel_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_pointerId != e.Pointer.PointerId) return;
        PreviewPanel.ReleasePointerCapture(e.Pointer);
        ResetPointer();
        e.Handled = true;
    }

    private void PreviewPanel_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => ResetPointer();

    private void ResetPointer()
    {
        _pointerId = 0;
        _pointerOperation = PointerOperation.None;
    }

    private void PreviewPanel_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        _renderer?.Zoom(e.GetCurrentPoint(PreviewPanel).Properties.MouseWheelDelta);
        e.Handled = true;
    }

    private void SetBusyOperation(BusyOperation operation)
    {
        _busyOperation = operation;
        RefreshInteractionState();
    }

    private void RefreshInteractionState()
    {
        var busy = _busyOperation != BusyOperation.None;
        var hasSelection = _selectedItem is not null;
        BrowseButton.IsEnabled = !busy;
        ScanButton.IsEnabled = !busy;
        InstallPathBox.IsEnabled = !busy;
        SearchBox.IsEnabled = !busy;
        MeshList.IsEnabled = !busy && _meshes.Count > 0;
        RenderButton.IsEnabled = !busy && hasSelection;
        ClearButton.IsEnabled = !busy && hasSelection;
        var previewModeEnabled = _busyOperation != BusyOperation.Render;
        WhiteModeButton.IsEnabled = previewModeEnabled;
        ColorModeButton.IsEnabled = previewModeEnabled;
        WireModeButton.IsEnabled = previewModeEnabled;
        CompareHorizontalModeButton.IsEnabled = previewModeEnabled;
        CompareVerticalModeButton.IsEnabled = previewModeEnabled;
        CopyModelInfoButton.IsEnabled = hasSelection && !_modelTransitionActive;
        SetProgressVisual(ScanButtonIcon, ScanProgressRing, _busyOperation == BusyOperation.Index);
        SetProgressVisual(RenderButtonIcon, RenderProgressRing, _busyOperation == BusyOperation.Render);
    }

    private static void SetProgressVisual(UIElement icon, ProgressRing progress, bool active)
    {
        icon.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        progress.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        progress.IsActive = active;
    }

    private int BeginProgressNotification(string message) => ShowOperationNotification(message, InfoBarSeverity.Informational, persistent: true, autoDismiss: false);

    private void UpdateProgressNotification(int token, string message)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        OperationNotificationBar.Message = message;
    }

    private void CompleteProgressNotification(int token, string message, InfoBarSeverity severity)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);
    }

    private void CancelProgressNotification(int token)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        HideOperationNotification();
    }

    private void ShowTransientNotification(string message, InfoBarSeverity severity) =>
        ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);

    private int ShowOperationNotification(string message, InfoBarSeverity severity, bool persistent, bool autoDismiss)
    {
        var wasOpen = OperationNotificationBar.IsOpen;
        var version = ++_notificationVersion;
        StopNotificationAnimation();
        _notificationIsPersistent = persistent;
        OperationNotificationBar.Title = persistent
            ? "正在处理"
            : severity switch
            {
                InfoBarSeverity.Success => "操作完成",
                InfoBarSeverity.Warning => "需要注意",
                InfoBarSeverity.Error => "操作失败",
                _ => "提示",
            };
        OperationNotificationBar.Message = message;
        OperationNotificationBar.Severity = severity;
        OperationNotificationBar.IsClosable = !persistent;
        OperationNotificationBar.IsOpen = true;

        if (wasOpen)
        {
            OperationNotificationBar.Opacity = 1;
            OperationNotificationTransform.TranslateY = 0;
        }
        else
        {
            OperationNotificationBar.Opacity = 0;
            OperationNotificationTransform.TranslateY = -8;
            if (!DispatcherQueue.TryEnqueue(() => StartNotificationEntranceAnimation(version)))
            {
                OperationNotificationBar.Opacity = 1;
                OperationNotificationTransform.TranslateY = 0;
            }
        }

        if (autoDismiss) _ = HideOperationNotificationAfterDelayAsync(version);
        return version;
    }

    private void StartNotificationEntranceAnimation(int version)
    {
        if (version != _notificationVersion || !OperationNotificationBar.IsOpen) return;
        var storyboard = CreateNotificationStoryboard(1, 0, 180, 220, EasingMode.EaseOut);
        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(_notificationStoryboard, storyboard)) _notificationStoryboard = null;
        };
        _notificationStoryboard = storyboard;
        storyboard.Begin();
    }

    private void HideOperationNotification()
    {
        var version = ++_notificationVersion;
        _notificationIsPersistent = false;
        if (!OperationNotificationBar.IsOpen) return;
        StopNotificationAnimation();
        var storyboard = CreateNotificationStoryboard(0, -6, 140, 160, EasingMode.EaseIn);
        storyboard.Completed += (_, _) =>
        {
            if (version == _notificationVersion) OperationNotificationBar.IsOpen = false;
            if (ReferenceEquals(_notificationStoryboard, storyboard)) _notificationStoryboard = null;
        };
        _notificationStoryboard = storyboard;
        storyboard.Begin();
    }

    private async Task HideOperationNotificationAfterDelayAsync(int version)
    {
        await Task.Delay(NotificationAutoDismissDelay);
        if (_notificationVersion == version) HideOperationNotification();
    }

    private Storyboard CreateNotificationStoryboard(
        double opacity,
        double translateY,
        int opacityDurationMilliseconds,
        int translationDurationMilliseconds,
        EasingMode easingMode)
    {
        var fade = new DoubleAnimation
        {
            To = opacity,
            Duration = TimeSpan.FromMilliseconds(opacityDurationMilliseconds),
            EasingFunction = new CubicEase { EasingMode = easingMode },
        };
        Storyboard.SetTarget(fade, OperationNotificationBar);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var slide = new DoubleAnimation
        {
            To = translateY,
            Duration = TimeSpan.FromMilliseconds(translationDurationMilliseconds),
            EasingFunction = new CubicEase { EasingMode = easingMode },
            EnableDependentAnimation = true,
        };
        Storyboard.SetTarget(slide, OperationNotificationTransform);
        Storyboard.SetTargetProperty(slide, "TranslateY");

        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Children.Add(slide);
        return storyboard;
    }

    private void StopNotificationAnimation()
    {
        _notificationStoryboard?.Stop();
        _notificationStoryboard = null;
    }

    private void SetStatus(string title, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        StatusBar.Title = title;
        StatusBar.Severity = severity;
    }
}

internal static class NativeFilePicker
{
    private const int ErrorCancelled = unchecked((int)0x800704C7);
    private const uint SigDnFileSystemPath = 0x80058000;

    public static string? PickSkyExecutable(nint ownerWindow)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialog();
        try
        {
            dialog.SetTitle("寻找 Sky.exe");
            dialog.SetFileTypes(1, [new ComDlgFilterSpec("Sky.exe", "Sky.exe")]);
            dialog.SetFileName("Sky.exe");
            var result = dialog.Show(ownerWindow);
            if (result == ErrorCancelled) return null;
            Marshal.ThrowExceptionForHR(result);
            dialog.GetResult(out var item);
            try
            {
                item.GetDisplayName(SigDnFileSystemPath, out var fileName);
                return fileName;
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct ComDlgFilterSpec(string name, string spec)
{
    [MarshalAs(UnmanagedType.LPWStr)] public string Name = name;
    [MarshalAs(UnmanagedType.LPWStr)] public string Spec = spec;
}

[ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
internal class FileOpenDialog
{
}

[ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOpenDialog
{
    [PreserveSig] int Show(nint parent);
    void SetFileTypes(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] ComDlgFilterSpec[] filters);
    void SetFileTypeIndex(uint index);
    void GetFileTypeIndex(out uint index);
    void Advise(nint events, out uint cookie);
    void Unadvise(uint cookie);
    void SetOptions(uint options);
    void GetOptions(out uint options);
    void SetDefaultFolder(nint item);
    void SetFolder(nint item);
    void GetFolder(out nint item);
    void GetCurrentSelection(out nint item);
    void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
    void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
    void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
    void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
    void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
    void GetResult(out IShellItem item);
    void AddPlace(nint item, int placement);
    void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
    void Close(int result);
    void SetClientGuid(ref Guid guid);
    void ClearClientData();
    void SetFilter(nint filter);
}

[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem
{
    void BindToHandler(nint bindContext, ref Guid bhid, ref Guid riid, out nint result);
    void GetParent(out IShellItem parent);
    void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    void GetAttributes(uint mask, out uint attributes);
    void Compare(IShellItem other, uint hint, out int order);
}
