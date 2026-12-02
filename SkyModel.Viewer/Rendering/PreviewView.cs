using System.Numerics;
using System.Text.Json;

namespace SkyModel.Viewer;

internal readonly record struct PreviewProportions(int Width, int Depth)
{
    internal Vector3 Scale => new(Width / 100f, 1f, Depth / 100f);

    internal Vector3 InverseScale => new(100f / Width, 1f, 100f / Depth);

    internal Matrix4x4 ModelTransform(Vector3 center) =>
        Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateTranslation(center);

    internal float FitRadius(float radius) => Math.Max(radius, 0.0001f) * Math.Max(1f, Math.Max(Scale.X, Scale.Z));
}

internal static class PreviewView
{
    private const float FieldOfView = 35f * MathF.PI / 180f;
    private sealed record Catalog(
        int MinPercent, int MaxPercent, Dictionary<string, PreviewProportions> Presets,
        Dictionary<string, float[]> Views, float PoleOffsetRadians, float FitPadding);

    private static readonly Catalog Data = ReadCatalog();

    internal static int MinPercent => Data.MinPercent;
    internal static int MaxPercent => Data.MaxPercent;
    internal static float MaxPitch => MathF.PI / 2f - Data.PoleOffsetRadians;
    internal static PreviewProportions Default => Data.Presets["default"];
    internal static PreviewProportions Original => Data.Presets["original"];
    internal static IEnumerable<string> Directions => Data.Views.Keys;

    internal static int ClampPercent(double value, int fallback) => double.IsFinite(value)
        ? (int)Math.Round(Math.Clamp(value, MinPercent, MaxPercent), MidpointRounding.AwayFromZero)
        : fallback;

    internal static (float Yaw, float Pitch) Angles(string direction)
    {
        var axis = Data.Views[direction];
        if (axis[1] > 0) return (0f, MaxPitch);
        if (axis[1] < 0) return (MathF.PI, -MaxPitch);
        return (MathF.Atan2(axis[0], axis[2]), 0f);
    }

    internal static Vector3 CameraDirection(float yaw, float pitch)
    {
        var horizontal = MathF.Cos(pitch);
        return new(MathF.Sin(yaw) * horizontal, MathF.Sin(pitch), MathF.Cos(yaw) * horizontal);
    }

    internal static float Aspect(uint width, uint height) => Math.Max(width / (float)Math.Max(height, 1), 0.0001f);

    internal static float FitDistance(float radius, float verticalFov, float aspect)
    {
        var halfAngle = MathF.Atan(MathF.Tan(verticalFov / 2f) * Math.Min(1f, aspect));
        return radius * Data.FitPadding / MathF.Sin(halfAngle);
    }

    internal static Matrix4x4 ViewProjection(Vector3 target, Vector3 direction,
        float radius, float fittedRadius, float zoom, uint width, uint height)
    {
        var aspect = Aspect(width, height);
        var distance = FitDistance(fittedRadius, FieldOfView, aspect) * zoom;
        var eye = target + direction * distance;
        var nearPlane = Math.Max(radius * 0.005f, 0.0001f);
        var farPlane = Math.Max(distance + radius * 4f, nearPlane + 1f);
        return Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY)
            * Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView, aspect, nearPlane, farPlane);
    }

    private static Catalog ReadCatalog()
    {
        using var stream = typeof(PreviewView).Assembly.GetManifestResourceStream("SkyModel.Viewer.PreviewView.json")
            ?? throw new InvalidOperationException("The shared preview view catalog is missing.");
        return JsonSerializer.Deserialize<Catalog>(stream, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })
            ?? throw new InvalidOperationException("The shared preview view catalog is empty.");
    }
}
