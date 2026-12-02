using System.Numerics;
using System.Text.Json;
using YamlDotNet.Serialization;

namespace SkyModel.Viewer;

internal sealed record RenderControl(double Min, double Max, double Step);

internal sealed record SceneLight(float[] Ambient, float[] Key, float[] Edge, float[] Direction, float Bounce);

internal sealed record PreviewRenderSettings
{
    private sealed record Catalog(
        Dictionary<string, RenderControl> Controls,
        Dictionary<string, Dictionary<string, double>> Presets,
        Dictionary<string, SceneLight> Scenes,
        double OverallWarmthScale,
        double LightWarmthScale);

    private static readonly Catalog Lighting = LoadCatalog();

    public bool TextureOnly { get; init; }
    [YamlMember(Alias = "mode", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
    public string? StoredMode { get; init; }
    // Read beta.1's bool independently of YAML key order. Normalize drops it before saving.
    [YamlMember(Alias = "clothPreview", DefaultValuesHandling = DefaultValuesHandling.OmitDefaults)]
    public bool LegacyClothPreview { get; init; }
    [YamlMember(DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
    public string? Scene { get; init; }
    internal SceneLight? ActiveScene => UsesCloth && Scene is not null ? Lighting.Scenes.GetValueOrDefault(Scene) : null;
    internal bool UsesCloth => StoredMode == "fabric";
    public double ClothStrength { get; init; } = DefaultValue("clothStrength");
    public double Transmission { get; init; } = DefaultValue("transmission");
    public double Ambient { get; init; } = DefaultValue("ambient");
    public double KeyLight { get; init; } = DefaultValue("keyLight");
    public double Exposure { get; init; } = DefaultValue("exposure");
    public double Warmth { get; init; } = DefaultValue("warmth");
    public double AmbientWarmth { get; init; } = DefaultValue("ambientWarmth");
    public double KeyWarmth { get; init; } = DefaultValue("keyWarmth");
    public double KeyAzimuth { get; init; } = DefaultValue("keyAzimuth");
    public double KeyElevation { get; init; } = DefaultValue("keyElevation");

    internal static PreviewRenderSettings Default { get; } = new();
    internal static IReadOnlyDictionary<string, PreviewRenderSettings> Presets { get; } =
        Lighting.Presets.ToDictionary(item => item.Key, item => ReadPreset(item.Key, item.Value));

    internal static RenderControl GetControl(string key) => Lighting.Controls[key];

    internal PreviewRenderSettings Normalize()
    {
        var source = StoredMode is "fabric" or "cloth" or "backlight" or "classic"
            ? StoredMode : LegacyClothPreview ? "cloth" : "classic";
        return this with
        {
            StoredMode = source == "classic" ? null : "fabric",
            Scene = source == "fabric" && Scene is not null && Lighting.Scenes.ContainsKey(Scene) ? Scene : null,
            LegacyClothPreview = false,
            ClothStrength = NormalizeValue("clothStrength", ClothStrength),
            // The old cloth shader ignored any saved transmission. Keep that appearance on upgrade.
            Transmission = source == "cloth" ? 0 : NormalizeValue("transmission", Transmission),
            Ambient = NormalizeValue("ambient", Ambient),
            KeyLight = NormalizeValue("keyLight", KeyLight),
            Exposure = NormalizeValue("exposure", Exposure),
            Warmth = NormalizeValue("warmth", Warmth),
            AmbientWarmth = NormalizeValue("ambientWarmth", AmbientWarmth),
            KeyWarmth = NormalizeValue("keyWarmth", KeyWarmth),
            KeyAzimuth = NormalizeValue("keyAzimuth", KeyAzimuth),
            KeyElevation = NormalizeValue("keyElevation", KeyElevation),
        };
    }

    internal PreviewRenderSettings AsLighting() => this with { TextureOnly = false };

    internal bool IsFieldVisible(string key) => key switch
    {
        "exposure" => true,
        "clothStrength" or "transmission" => UsesCloth,
        _ => !UsesCloth,
    };

    internal string? FindPreset()
    {
        if (UsesCloth)
        {
            if (Scene is null || !Presets.TryGetValue(Scene, out var preset)) return null;
            return Exposure == preset.Exposure && ClothStrength == preset.ClothStrength
                && Transmission == preset.Transmission ? Scene : null;
        }
        var classic = AsLighting() with { ClothStrength = Default.ClothStrength, Transmission = Default.Transmission };
        return classic == Default ? "default" : null;
    }

    internal Vector4 ToShaderLighting() => new((float)Ambient, (float)KeyLight, (float)Exposure, (float)(Warmth * Lighting.OverallWarmthScale));

    // Negative selects classic lighting; zero still uses the experimental two-tone light field.
    internal float ToShaderClothAmount() => UsesCloth ? (float)(ClothStrength / 100) : -1f;
    internal float ToShaderTransmission() => UsesCloth && !TextureOnly ? (float)(Transmission / 100) : 0f;

    internal Vector4 ToShaderLightTints() => new(
        (float)(AmbientWarmth * Lighting.LightWarmthScale), (float)(KeyWarmth * Lighting.LightWarmthScale), 0, 0);

    internal Vector3 ToKeyDirection()
    {
        // Retain the exact previous vector at the default (rounded, user-facing) angles.
        if (KeyAzimuth == Default.KeyAzimuth && KeyElevation == Default.KeyElevation)
            return Vector3.Normalize(new(0.45f, 0.72f, 0.53f));

        var azimuth = KeyAzimuth * Math.PI / 180;
        var elevation = KeyElevation * Math.PI / 180;
        var horizontal = Math.Cos(elevation);
        return new((float)(horizontal * Math.Sin(azimuth)), (float)Math.Sin(elevation), (float)(horizontal * Math.Cos(azimuth)));
    }

    private static double DefaultValue(string key) => Lighting.Presets["default"][key];

    private static double NormalizeValue(string key, double value)
    {
        if (!double.IsFinite(value)) return DefaultValue(key);
        var control = GetControl(key);
        var digits = (int)Math.Round(-Math.Log10(control.Step));
        return Math.Round(Math.Clamp(value, control.Min, control.Max), digits, MidpointRounding.AwayFromZero);
    }

    private static PreviewRenderSettings ReadPreset(string id, Dictionary<string, double> values)
    {
        double Get(string key) => values.GetValueOrDefault(key, DefaultValue(key));
        return new PreviewRenderSettings
        {
            StoredMode = id == "default" ? null : "fabric", Scene = id == "default" ? null : id, ClothStrength = Get("clothStrength"), Transmission = Get("transmission"),
            Ambient = Get("ambient"), KeyLight = Get("keyLight"), Exposure = Get("exposure"), Warmth = Get("warmth"),
            AmbientWarmth = Get("ambientWarmth"), KeyWarmth = Get("keyWarmth"),
            KeyAzimuth = Get("keyAzimuth"), KeyElevation = Get("keyElevation"),
        };
    }

    private static Catalog LoadCatalog()
    {
        using var stream = typeof(PreviewRenderSettings).Assembly.GetManifestResourceStream("SkyModel.Viewer.RenderLighting.json")
            ?? throw new InvalidOperationException("The shared render lighting catalog is missing.");
        return JsonSerializer.Deserialize<Catalog>(stream, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })
            ?? throw new InvalidOperationException("The shared render lighting catalog is empty.");
    }
}

// A new window starts a new render session; none of this state belongs in ViewerSettings.
internal sealed class PreviewRenderSession
{
    internal PreviewRenderSettings Settings { get; private set; } = PreviewRenderSettings.Default;
    internal PreviewRenderSettings? Custom { get; private set; }

    internal bool Apply(PreviewRenderSettings settings, bool manual = false)
    {
        var normalized = settings.Normalize();
        if (Settings == normalized) return false;
        Settings = normalized;
        if (manual) Custom = normalized.AsLighting();
        return true;
    }

    internal bool SelectPreset(string id)
    {
        var preset = id == "custom" ? Custom : PreviewRenderSettings.Presets[id];
        return preset is not null && Apply(preset.AsLighting());
    }
}
