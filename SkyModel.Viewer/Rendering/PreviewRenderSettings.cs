using System.Numerics;
using System.Text.Json;
using YamlDotNet.Serialization;

namespace SkyModel.Viewer;

internal sealed record RenderControl(double Min, double Max, double Step);

internal sealed record PreviewRenderSettings
{
    private sealed record Catalog(
        Dictionary<string, RenderControl> Controls,
        Dictionary<string, Dictionary<string, double>> Presets,
        double OverallWarmthScale,
        double LightWarmthScale);

    private static readonly Catalog Lighting = LoadCatalog();

    public bool TextureOnly { get; init; }
    [YamlMember(Alias = "mode", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
    public string? StoredMode { get; init; }
    // Read beta.1's bool independently of YAML key order. Normalize drops it before saving.
    [YamlMember(Alias = "clothPreview", DefaultValuesHandling = DefaultValuesHandling.OmitDefaults)]
    public bool LegacyClothPreview { get; init; }
    internal string Mode => StoredMode is "classic" or "cloth" or "backlight" ? StoredMode : LegacyClothPreview ? "cloth" : "classic";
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

    internal PreviewRenderSettings Normalize() => this with
    {
        StoredMode = Mode == "classic" ? null : Mode,
        LegacyClothPreview = false,
        ClothStrength = NormalizeValue("clothStrength", ClothStrength),
        Transmission = NormalizeValue("transmission", Transmission),
        Ambient = NormalizeValue("ambient", Ambient),
        KeyLight = NormalizeValue("keyLight", KeyLight),
        Exposure = NormalizeValue("exposure", Exposure),
        Warmth = NormalizeValue("warmth", Warmth),
        AmbientWarmth = NormalizeValue("ambientWarmth", AmbientWarmth),
        KeyWarmth = NormalizeValue("keyWarmth", KeyWarmth),
        KeyAzimuth = NormalizeValue("keyAzimuth", KeyAzimuth),
        KeyElevation = NormalizeValue("keyElevation", KeyElevation),
    };

    internal PreviewRenderSettings AsLighting() => this with { TextureOnly = false };

    internal bool IsFieldVisible(string key) => key == "transmission" ? Mode == "backlight"
        : Mode == "classic" ? key != "clothStrength" : key is "clothStrength" or "exposure";

    internal string? FindPreset()
    {
        if (Mode is "cloth" or "backlight")
        {
            var preset = Presets[Mode];
            return Exposure == preset.Exposure && ClothStrength == preset.ClothStrength
                && (Mode != "backlight" || Transmission == preset.Transmission) ? Mode : null;
        }
        var settings = AsLighting() with { StoredMode = null, LegacyClothPreview = false, ClothStrength = Default.ClothStrength, Transmission = Default.Transmission };
        foreach (var (id, preset) in Presets)
        {
            if (preset == settings) return id;
        }
        return null;
    }

    internal static PreviewRenderSettings? RestoreCustom(PreviewRenderSettings active, PreviewRenderSettings? saved) =>
        saved?.Normalize().AsLighting() ?? (active.FindPreset() is null ? active.AsLighting() : null);

    internal Vector4 ToShaderLighting() => new((float)Ambient, (float)KeyLight, (float)Exposure, (float)(Warmth * Lighting.OverallWarmthScale));

    // Negative selects classic lighting; zero still uses the experimental two-tone light field.
    internal float ToShaderClothAmount() => Mode == "classic" ? -1f : (float)(ClothStrength / 100);
    internal float ToShaderTransmission() => Mode == "backlight" && !TextureOnly ? (float)(Transmission / 100) : 0f;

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
            StoredMode = id is "cloth" or "backlight" ? id : null, ClothStrength = Get("clothStrength"), Transmission = Get("transmission"),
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
