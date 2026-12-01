using System.Numerics;
using Vortice.D3DCompiler;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SkyModel.Viewer.Tests;

public sealed class RendererTests
{
    [Fact]
    public void RenderSettingsDefaultForOldYamlAndRoundTrip()
    {
        var convention = CamelCaseNamingConvention.Instance;
        var reader = new DeserializerBuilder().WithNamingConvention(convention).Build();
        var writer = new SerializerBuilder().WithNamingConvention(convention).Build();
        var legacy = reader.Deserialize<ViewerSettings>("themeVersion: 1");
        Assert.Equal(PreviewRenderSettings.Default, legacy.RenderPreview);
        Assert.Equal(0.72, legacy.RenderPreview.Ambient);
        Assert.Equal(0.28, legacy.RenderPreview.KeyLight);
        Assert.Equal(0.10, legacy.RenderPreview.Exposure);
        Assert.Equal(40, legacy.RenderPreview.Warmth);

        legacy = reader.Deserialize<ViewerSettings>("renderPreview: {textureOnly: true, ambient: 0.4, keyLight: 0.6, exposure: 0.5, warmth: -25}");
        Assert.Equal(0, legacy.RenderPreview.AmbientWarmth);
        Assert.Equal(0, legacy.RenderPreview.KeyWarmth);
        Assert.Equal(40.3, legacy.RenderPreview.KeyAzimuth);
        Assert.Equal(46, legacy.RenderPreview.KeyElevation);
        Assert.Null(legacy.CustomRenderPreview);
        legacy.CustomRenderPreview = PreviewRenderSettings.RestoreCustom(legacy.RenderPreview, null);
        Assert.Equal(legacy.RenderPreview with { TextureOnly = false }, legacy.CustomRenderPreview);

        legacy.RenderPreview = PreviewRenderSettings.Presets["default"];
        var restored = reader.Deserialize<ViewerSettings>(writer.Serialize(legacy));
        Assert.Equal(legacy.RenderPreview, restored.RenderPreview);
        Assert.Equal(legacy.CustomRenderPreview, PreviewRenderSettings.RestoreCustom(restored.RenderPreview, restored.CustomRenderPreview));
    }

    [Fact]
    public void PresetsUseSharedLightTintsAndNormalizedDirections()
    {
        Assert.Equal(new[] { "default", "soft", "warm" }, PreviewRenderSettings.Presets.Keys);
        var defaults = PreviewRenderSettings.Default;
        Assert.Equal("default", defaults.FindPreset());
        Assert.Null(PreviewRenderSettings.RestoreCustom(defaults, null));
        Assert.Equal(Vector3.Normalize(new(0.45f, 0.72f, 0.53f)), defaults.ToKeyDirection());
        var warm = PreviewRenderSettings.Presets["warm"];
        Assert.Equal("warm", warm.FindPreset());
        Assert.Equal(new Vector4(-0.06f, 0.225f, 0, 0), warm.ToShaderLightTints());
        var manual = (warm with { KeyAzimuth = 90, KeyElevation = 30.04 }).Normalize();
        Assert.Null(manual.FindPreset());
        Assert.True(Vector3.Distance(new((float)(Math.Sqrt(3) / 2), 0.5f, 0), manual.ToKeyDirection()) < 0.00001f);
    }

    [Fact]
    public void NormalizesInvalidRenderSettings()
    {
        var normalized = new PreviewRenderSettings { TextureOnly = true, Ambient = double.NaN, KeyLight = 4, Exposure = -5, Warmth = 110 }.Normalize();
        Assert.Equal(new PreviewRenderSettings { TextureOnly = true, Ambient = 0.72, KeyLight = 1, Exposure = -2, Warmth = 100 }, normalized);
        Assert.Equal(0.12f, normalized.ToShaderLighting().W);
    }

    [Theory]
    [InlineData("VSMain", "vs_5_0")]
    [InlineData("PSMain", "ps_5_0")]
    public void CompilesTheEmbeddedPreviewShader(string entryPoint, string target)
    {
        using var source = typeof(PreviewRenderer).Assembly.GetManifestResourceStream("SkyModel.Viewer.Rendering.Preview.hlsl");
        Assert.NotNull(source);
        using var reader = new StreamReader(source);
        var bytecode = Compiler.Compile(reader.ReadToEnd(), entryPoint, "Preview.hlsl", target, ShaderFlags.EnableStrictness);
        Assert.False(bytecode.IsEmpty);
    }

    [Fact]
    public void HorizontalComparisonCoversEntireSurfaceWithoutOverlap()
    {
        var viewports = PreviewViewportLayout.Create(PreviewMode.CompareHorizontal, 100, 61);

        Assert.Equal(3, viewports.Length);
        Assert.Equal(
            [
                new PreviewViewport(PreviewMode.White, 0, 0, 33, 61),
                new PreviewViewport(PreviewMode.Color, 33, 0, 33, 61),
                new PreviewViewport(PreviewMode.Wire, 66, 0, 34, 61),
            ],
            viewports);
    }

    [Fact]
    public void VerticalComparisonCoversEntireSurfaceWithoutOverlap()
    {
        var viewports = PreviewViewportLayout.Create(PreviewMode.CompareVertical, 100, 61);

        Assert.Equal(3, viewports.Length);
        Assert.Equal(
            [
                new PreviewViewport(PreviewMode.White, 0, 0, 100, 20),
                new PreviewViewport(PreviewMode.Color, 0, 20, 100, 20),
                new PreviewViewport(PreviewMode.Wire, 0, 40, 100, 21),
            ],
            viewports);
    }
}
