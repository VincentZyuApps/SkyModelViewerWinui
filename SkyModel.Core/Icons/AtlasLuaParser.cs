using System.Globalization;
using System.Text.RegularExpressions;

namespace SkyModel.Core.Icons;

public static class AtlasLuaParser
{
    private static readonly Regex RegionPattern = new(
        "resource\\s+\"ImageRegion\"\\s+\"([^\"]+)\"\\s*\\{[^}]*?image\\s*=\\s*\"([^\"]+)\"\\s*,\\s*uv\\s*=\\s*\\{([^}]+)\\}",
        RegexOptions.Singleline | RegexOptions.Compiled);

    public static Dictionary<string, SkyAtlasRegion> Parse(string text)
    {
        var regions = new Dictionary<string, SkyAtlasRegion>(StringComparer.Ordinal);
        foreach (Match match in RegionPattern.Matches(text))
        {
            var parts = match.Groups[3].Value.Split(',');
            if (parts.Length != 4)
            {
                continue;
            }

            var values = parts.Select(ParseLuaNumber).ToArray();
            if (values.Any(value => !float.IsFinite(value)))
            {
                continue;
            }

            regions[match.Groups[1].Value] = new SkyAtlasRegion(match.Groups[2].Value, values);
        }

        return regions;
    }

    public static float ParseLuaNumber(string value)
    {
        var text = value.Trim();
        if (text.Contains('/'))
        {
            var parts = text.Split('/', 2);
            if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator)
                && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator)
                && denominator != 0)
            {
                return numerator / denominator;
            }

            return float.NaN;
        }

        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : float.NaN;
    }
}
