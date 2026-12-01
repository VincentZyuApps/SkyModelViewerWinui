using System.Numerics;

namespace SkyModel.Viewer;

internal sealed record PreviewRenderSettings
{
    // Keep defaults and ranges in step with the WebUI's render-settings.ts.
    public bool TextureOnly { get; init; }
    public double Ambient { get; init; } = 0.72;
    public double KeyLight { get; init; } = 0.28;
    public double Exposure { get; init; } = 0.10;
    public double Warmth { get; init; } = 40;

    internal static PreviewRenderSettings Default { get; } = new();

    internal PreviewRenderSettings Normalize() => this with
    {
        Ambient = FiniteClamp(Ambient, 0, 1, Default.Ambient),
        KeyLight = FiniteClamp(KeyLight, 0, 1, Default.KeyLight),
        Exposure = FiniteClamp(Exposure, -2, 2, Default.Exposure),
        Warmth = FiniteClamp(Warmth, -100, 100, Default.Warmth, 0),
    };

    internal Vector4 ToShaderLighting() => new((float)Ambient, (float)KeyLight, (float)Exposure, (float)(Warmth * 0.0012));

    private static double FiniteClamp(double value, double minimum, double maximum, double fallback, int digits = 2) =>
        double.IsFinite(value) ? Math.Round(Math.Clamp(value, minimum, maximum), digits, MidpointRounding.AwayFromZero) : fallback;
}
