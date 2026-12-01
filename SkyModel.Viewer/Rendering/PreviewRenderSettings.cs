using System.Numerics;
using System.Text.Json;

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
        Lighting.Presets.ToDictionary(item => item.Key, item => ReadPreset(item.Value));

    internal static RenderControl GetControl(string key) => Lighting.Controls[key];

    internal PreviewRenderSettings Normalize() => this with
    {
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

    internal string? FindPreset()
    {
        var settings = AsLighting();
        foreach (var (id, preset) in Presets)
        {
            if (preset == settings) return id;
        }
        return null;
    }

    internal static PreviewRenderSettings? RestoreCustom(PreviewRenderSettings active, PreviewRenderSettings? saved) =>
        saved?.Normalize().AsLighting() ?? (active.FindPreset() is null ? active.AsLighting() : null);

    internal Vector4 ToShaderLighting() => new((float)Ambient, (float)KeyLight, (float)Exposure, (float)(Warmth * Lighting.OverallWarmthScale));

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

    private static PreviewRenderSettings ReadPreset(Dictionary<string, double> values) => new()
    {
        Ambient = values["ambient"], KeyLight = values["keyLight"], Exposure = values["exposure"], Warmth = values["warmth"],
        AmbientWarmth = values["ambientWarmth"], KeyWarmth = values["keyWarmth"],
        KeyAzimuth = values["keyAzimuth"], KeyElevation = values["keyElevation"],
    };

    private static Catalog LoadCatalog()
    {
        using var stream = typeof(PreviewRenderSettings).Assembly.GetManifestResourceStream("SkyModel.Viewer.RenderLighting.json")
            ?? throw new InvalidOperationException("The shared render lighting catalog is missing.");
        return JsonSerializer.Deserialize<Catalog>(stream, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })
            ?? throw new InvalidOperationException("The shared render lighting catalog is empty.");
    }
}
