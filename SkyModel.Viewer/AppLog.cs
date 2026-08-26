namespace SkyModel.Viewer;

internal static class AppLog
{
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "SkyModelViewer.log");

    public static void Write(string message)
    {
        try { File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}"); }
        catch { }
    }
}
