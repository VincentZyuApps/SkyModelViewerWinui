namespace SkyModel.Core.Assets;

public static class SkyPath
{
    public static string NormalizeRelative(string value)
    {
        return value.Replace('\\', '/').TrimStart('/');
    }

    /// <summary>
    /// NetEase pak entries are rooted at <c>Data/</c>; the viewer expects an
    /// <c>initial/</c> package. Entries that already start with <c>initial/</c>
    /// are kept as-is.
    /// </summary>
    public static string NormalizePakEntry(string value)
    {
        var path = NormalizeRelative(value);
        return path.StartsWith("initial/", StringComparison.OrdinalIgnoreCase)
            ? path
            : "initial/" + path;
    }

    public static bool IsUnderInitialData(string normalizedPath)
    {
        return normalizedPath.StartsWith("initial/Data/", StringComparison.OrdinalIgnoreCase);
    }

    public static string CombineRelative(params string?[] parts)
    {
        return string.Join(
            '/',
            parts.Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part!.Replace('\\', '/').Trim('/')));
    }
}
