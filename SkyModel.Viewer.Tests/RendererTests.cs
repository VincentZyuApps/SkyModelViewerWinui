using System.Numerics;
using Vortice.D3DCompiler;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SkyModel.Viewer.Tests;

public sealed class RendererTests
{
    [Fact]
    public void AppPreferencesRoundTripWithoutReadingOrWritingLegacyRenderSettings()
    {
        var saved = SettingsStore.Deserialize("""
            theme: Dark
            locale: en-US
            designFont: false
            steamInstallPath: C:\Games\Sky
            neteaseInstallPath: D:\Games\Sky
            lastClient: netease
            meshPageSize: 20
            onlyShowIcons: true
            autoLoadSavedPath: false
            autoRenderOnSelection: false
            windowWidth: 1200
            windowHeight: 800
            invertHorizontalOrbit: true
            invertVerticalOrbit: true
            renderPreview: {textureOnly: true, ambient: 0.4, exposure: 0.5}
            customRenderPreview: {exposure: 0.4}
            """);
        var yaml = SettingsStore.Serialize(saved);
        Assert.DoesNotContain("renderPreview", yaml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("invertHorizontalOrbit", yaml);
        Assert.DoesNotContain("invertVerticalOrbit", yaml);
        var restored = SettingsStore.Deserialize(yaml);
        Assert.Equal(AppTheme.Dark, restored.Theme);
        Assert.Equal("en-US", restored.Locale);
        Assert.False(restored.DesignFont);
        Assert.Equal(@"C:\Games\Sky", restored.SteamInstallPath);
        Assert.Equal(@"D:\Games\Sky", restored.NeteaseInstallPath);
        Assert.Equal("netease", restored.LastClient);
        Assert.Equal(20, restored.MeshPageSize);
        Assert.True(restored.OnlyShowIcons);
        Assert.False(restored.AutoLoadSavedPath);
        Assert.False(restored.AutoRenderOnSelection);
        Assert.Equal((1200, 800), (restored.WindowWidth, restored.WindowHeight));
    }

    [Fact]
    public void ANewRenderSessionStartsWithDefaultLightingAndNoCustomPreset()
    {
        var session = new PreviewRenderSession();
        Assert.False(session.SelectPreset("custom"));
        var defaults = session.Settings;
        Assert.Equal(PreviewRenderSettings.Default, defaults);
        Assert.Equal((0.72, 0.28, 0.10, 40.0), (defaults.Ambient, defaults.KeyLight, defaults.Exposure, defaults.Warmth));
        Assert.False(defaults.TextureOnly);
        Assert.True(session.Apply(defaults with { Warmth = -25 }, manual: true));
        Assert.True(session.Apply(session.Settings with { TextureOnly = true }));
        Assert.True(session.SelectPreset("nightWarm"));
        Assert.True(session.SelectPreset("custom"));
        Assert.Equal(defaults with { Warmth = -25 }, session.Settings);
        var fresh = new PreviewRenderSession();
        Assert.Equal(defaults, fresh.Settings);
        Assert.Null(fresh.Custom);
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
        var session = new PreviewRenderSession();
        Assert.True(session.Apply(old, manual: true));
        Assert.True(session.SelectPreset("default"));
        Assert.True(session.SelectPreset("custom"));
        Assert.Equal(old.AsLighting(), session.Settings);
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
        var session = new PreviewRenderSession();
        Assert.True(session.Apply(manual, manual: true));
        Assert.True(session.Apply(raw));
        Assert.True(session.SelectPreset("default"));
        Assert.True(session.SelectPreset("custom"));
        Assert.Equal(manual, session.Settings);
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
    public void NormalizesLegacyClothValuesWithoutChangingTransmission(string legacy, double expected)
    {
        var reader = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
        foreach (var keys in new[] { "mode: classic, clothPreview: true", "clothPreview: true, mode: classic" })
            Assert.False(reader.Deserialize<PreviewRenderSettings>("{" + keys + "}").Normalize().UsesCloth);
        var active = reader.Deserialize<PreviewRenderSettings>($"{{{legacy}, clothStrength: 68, exposure: -0.2, textureOnly: true}}").Normalize();
        Assert.True(active.UsesCloth);
        Assert.Equal(expected, active.Transmission);
        Assert.Equal(68, active.ClothStrength);
        Assert.Equal(-0.2, active.Exposure);
        Assert.True(active.TextureOnly);
        Assert.True(active.IsFieldVisible("transmission"));
        Assert.Equal(active, active.Normalize());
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
