using System.Globalization;
using System.Runtime.InteropServices;

namespace SkyModel.Viewer;

internal static partial class DisplayDiagnostics
{
    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowDpiAwarenessContext(nint hwnd);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AreDpiAwarenessContextsEqual(nint first, nint second);

    internal static string Capture(nint hwnd, string version, double? rasterScale,
        (double Width, double Height) panel, (float X, float Y) composition, (uint Width, uint Height)? buffer)
    {
        var context = GetWindowDpiAwarenessContext(hwnd);
        var awareness = new (int Id, string Name)[]
        {
            (-4, "PerMonitorV2"), (-3, "PerMonitor"), (-2, "System"), (-5, "UnawareGdiScaled"), (-1, "Unaware"),
        }.FirstOrDefault(item => AreDpiAwarenessContextsEqual(context, item.Id)).Name ?? "Unknown";
        var dpi = GetDpiForWindow(hwnd);
        return string.Join(Environment.NewLine,
            $"Sky Model Viewer {version} (WinUI)",
            $"Windows: {Environment.OSVersion.Version}",
            $"DPI awareness: {awareness}",
            $"Window DPI: {(dpi == 0 ? "N/A" : dpi.ToString(CultureInfo.InvariantCulture))}",
            $"XAML rasterization scale: {(rasterScale?.ToString("0.###", CultureInfo.InvariantCulture) ?? "N/A")}",
            FormattableString.Invariant($"Preview panel (DIP): {panel.Width:0.##} x {panel.Height:0.##}"),
            FormattableString.Invariant($"Composition scale: {composition.X:0.###} x {composition.Y:0.###}"),
            $"Swap chain back buffer (px): {(buffer is { } size ? $"{size.Width} x {size.Height}" : "N/A")}");
    }
}
