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
        Assert.False(legacy.RenderPreview.UsesCloth);
        Assert.Equal(100, legacy.RenderPreview.ClothStrength);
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

    [Theory]
    [InlineData("dayCool")]
    [InlineData("dayWarm")]
    [InlineData("nightCool")]
    [InlineData("nightWarm")]
    public void ScenePresetsRoundTripIndependently(string id)
    {
        var state = PreviewRenderSettings.Presets[id].Normalize();
        Assert.Equal(id, state.FindPreset());
        Assert.NotNull(state.ActiveScene);
        Assert.Null((state with { Exposure = 1 }).FindPreset());
        Assert.Null((state with { Scene = "unknown" }).Normalize().ActiveScene);
    }

    [Fact]
    public void PresetsUseSharedLightTintsAndNormalizedDirections()
    {
        Assert.Equal(new[] { "default", "dayCool", "dayWarm", "nightCool", "nightWarm" }, PreviewRenderSettings.Presets.Keys);
        var defaults = PreviewRenderSettings.Default;
        Assert.Equal("default", defaults.FindPreset());
        Assert.Null(PreviewRenderSettings.RestoreCustom(defaults, null));
        Assert.Equal(Vector3.Normalize(new(0.45f, 0.72f, 0.53f)), defaults.ToKeyDirection());
        var warm = defaults with { AmbientWarmth = -20, KeyWarmth = 75 };
        Assert.Null(warm.FindPreset());
        Assert.Equal(new Vector4(-0.06f, 0.225f, 0, 0), warm.ToShaderLightTints());
        var manual = (warm with { KeyAzimuth = 90, KeyElevation = 30.04 }).Normalize();
        Assert.Null(manual.FindPreset());
        Assert.True(Vector3.Distance(new((float)(Math.Sqrt(3) / 2), 0.5f, 0), manual.ToKeyDirection()) < 0.00001f);
    }

    [Theory]
    [InlineData(0.88, 0.12, 0, 0, 0, 46)]      // Former Soft preset
    [InlineData(0.80, 0.20, 0.05, -20, 75, 32)] // Former Warm preset
    public void RetiredClassicPresetsKeepTheirValuesAsCustom(double ambient, double key, double exposure, double ambientWarmth, double keyWarmth, double elevation)
    {
        var old = new PreviewRenderSettings { TextureOnly = true, Ambient = ambient, KeyLight = key, Exposure = exposure,
            Warmth = 10, AmbientWarmth = ambientWarmth, KeyWarmth = keyWarmth, KeyElevation = elevation };
        Assert.Equal(old, old.Normalize());
        Assert.Null(old.FindPreset());
        Assert.Equal(old.AsLighting(), PreviewRenderSettings.RestoreCustom(old, null));
    }

    [Fact]
    public void NormalizesInvalidRenderSettings()
    {
        var normalized = new PreviewRenderSettings { TextureOnly = true, Ambient = double.NaN, KeyLight = 4, Exposure = -5, Warmth = 110 }.Normalize();
        Assert.Equal(new PreviewRenderSettings { TextureOnly = true, Ambient = 0.72, KeyLight = 1, Exposure = -2, Warmth = 100 }, normalized);
        Assert.Equal(0.12f, normalized.ToShaderLighting().W);
    }

    [Theory]
    [InlineData(-12, 0)]
    [InlineData(0, 0)]
    [InlineData(49.5, 0.5)]
    [InlineData(100, 1)]
    [InlineData(111, 1)]
    [InlineData(double.NaN, 1)]
    public void ClothAmountBlendsTwoToneAndFabricInsteadOfSwitchingBackToClassic(double strength, float amount)
    {
        var cloth = (PreviewRenderSettings.Presets["nightCool"] with { ClothStrength = strength }).Normalize();
        Assert.Equal(amount, cloth.ToShaderClothAmount());
        Assert.Equal(amount == 1 ? "nightCool" : null, cloth.FindPreset());
        var classic = PreviewRenderSettings.Default with { ClothStrength = strength, Transmission = 87 };
        Assert.Equal(-1f, classic.ToShaderClothAmount());
        Assert.Equal("default", classic.FindPreset());
    }

    [Fact]
    public void ClothExposesOnlyItsOwnControlsAndSurvivesARawTextureRoundTrip()
    {
        var cloth = PreviewRenderSettings.Presets["nightCool"];
        Assert.True(cloth.UsesCloth);
        Assert.Equal(100, cloth.ClothStrength);
        Assert.Equal(0, cloth.Exposure);
        Assert.Equal("nightCool", (cloth with { Warmth = -25 }).FindPreset());
        foreach (var field in new[] { "ambient", "keyLight", "warmth", "ambientWarmth", "keyWarmth", "keyAzimuth", "keyElevation", "exposure", "clothStrength", "transmission" })
        {
            Assert.Equal(field is "clothStrength" or "transmission" or "exposure", cloth.IsFieldVisible(field));
            Assert.Equal(field is not ("clothStrength" or "transmission"), PreviewRenderSettings.Default.IsFieldVisible(field));
        }
        var manual = cloth with { ClothStrength = 50, Exposure = -0.3 };
        var raw = manual with { TextureOnly = true };
        var saved = new ViewerSettings { RenderPreview = raw, CustomRenderPreview = PreviewRenderSettings.RestoreCustom(raw, null) };
        var convention = CamelCaseNamingConvention.Instance;
        var yaml = new SerializerBuilder().WithNamingConvention(convention).Build().Serialize(saved);
        var restored = new DeserializerBuilder().WithNamingConvention(convention).Build().Deserialize<ViewerSettings>(yaml);
        Assert.Equal(raw, restored.RenderPreview);
        Assert.Equal(manual, restored.RenderPreview.AsLighting());
        Assert.Equal(manual, PreviewRenderSettings.RestoreCustom(PreviewRenderSettings.Default, restored.CustomRenderPreview));
    }

    [Theory]
    [InlineData("VSMain", "vs_5_0")]
    [InlineData("PSMain", "ps_5_0")]
    public void CompilesTheEmbeddedPreviewShader(string entryPoint, string target)
    {
        var bytecode = Compiler.Compile(PreviewRenderer.ReadShaderSource(), entryPoint, "Preview.hlsl", target, ShaderFlags.EnableStrictness);
        Assert.False(bytecode.IsEmpty);
    }

    [Theory]
    [InlineData("clothPreview: true", 0)]
    [InlineData("mode: cloth, transmission: 80", 0)] // Previously ignored even if saved.
    [InlineData("mode: backlight, transmission: 0", 0)]
    [InlineData("mode: backlight, transmission: 35", 35)]
    [InlineData("mode: backlight, transmission: 72", 72)]
    public void MigratesActiveAndCustomClothWithoutChangingTheirLook(string legacy, double expected)
    {
        var reader = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
        var writer = new SerializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
        foreach (var keys in new[] { "mode: classic, clothPreview: true", "clothPreview: true, mode: classic" })
            Assert.False(reader.Deserialize<ViewerSettings>("renderPreview: {" + keys + "}").RenderPreview.Normalize().UsesCloth);
        var saved = reader.Deserialize<ViewerSettings>(
            $"renderPreview: {{{legacy}, clothStrength: 68, exposure: -0.2, textureOnly: true}}\n" +
            $"customRenderPreview: {{{legacy}, clothStrength: 40, exposure: 0.1, textureOnly: true}}");
        var active = saved.RenderPreview.Normalize();
        Assert.True(active.UsesCloth);
        Assert.Equal(expected, active.Transmission);
        Assert.Equal(68, active.ClothStrength);
        Assert.Equal(-0.2, active.Exposure);
        Assert.True(active.TextureOnly);
        Assert.True(active.IsFieldVisible("transmission"));
        var custom = PreviewRenderSettings.RestoreCustom(active, saved.CustomRenderPreview);
        Assert.Equal(active.AsLighting() with { ClothStrength = 40, Exposure = 0.1 }, custom);
        var yaml = writer.Serialize(new ViewerSettings { RenderPreview = active, CustomRenderPreview = custom });
        Assert.DoesNotContain("clothPreview:", yaml);
        var restored = reader.Deserialize<ViewerSettings>(yaml);
        Assert.Equal(active, restored.RenderPreview.Normalize());
        Assert.Equal(custom, PreviewRenderSettings.RestoreCustom(restored.RenderPreview, restored.CustomRenderPreview));
    }

    [Fact]
    public void MergedClothKeepsTransmissionEditableAtZeroAndBypassesItInRawAndClassic()
    {
        var preset = PreviewRenderSettings.Presets["nightCool"];
        Assert.Equal("nightCool", preset.FindPreset());
        Assert.Equal(35, preset.Transmission);
        Assert.Equal(100, preset.ClothStrength);
        Assert.Equal(0, preset.Exposure);
        Assert.Equal(0.35f, preset.ToShaderTransmission());
        Assert.False(PreviewRenderSettings.Default.IsFieldVisible("transmission"));
        var manual = (preset with { Transmission = -1 }).Normalize();
        Assert.Equal(0, manual.Transmission);
        Assert.True(manual.IsFieldVisible("transmission"));
        Assert.Null(manual.FindPreset());
        Assert.Equal(0f, (preset with { TextureOnly = true }).ToShaderTransmission());
        Assert.Equal(0f, (PreviewRenderSettings.Default with { Transmission = 35 }).ToShaderTransmission());
        Assert.Equal(0f, manual.ToShaderTransmission());
        Assert.Equal(preset, (manual with { Transmission = 35 }).Normalize());
        Assert.Equal(100, (preset with { Transmission = 120 }).Normalize().Transmission);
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
