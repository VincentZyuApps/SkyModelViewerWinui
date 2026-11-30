using System.Text.RegularExpressions;

namespace SkyModel.Core.Indexing;

public sealed record SkyClientInfo(
    string AppId,
    string Environment,
    string Branch,
    string Channel,
    string Version,
    string BuildNumber,
    string CommitHash)
{
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(AppId)
        && string.IsNullOrWhiteSpace(Environment)
        && string.IsNullOrWhiteSpace(Branch)
        && string.IsNullOrWhiteSpace(Channel)
        && string.IsNullOrWhiteSpace(Version)
        && string.IsNullOrWhiteSpace(BuildNumber)
        && string.IsNullOrWhiteSpace(CommitHash);
}

public static partial class SkyClientInfoReader
{
    private const string AppInfoRelativePath = "data/AppInfo.tgc";

    public static SkyClientInfo? Read(string installRoot)
    {
        var path = Path.Combine(installRoot, "data", "AppInfo.tgc");
        if (!File.Exists(path))
        {
            return null;
        }

        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch
        {
            return null;
        }

        string Value(int index) => index < lines.Length ? lines[index].Trim() : string.Empty;
        var commitHash = lines
            .Select(line => line.Trim())
            .FirstOrDefault(line => CommitHashPattern().IsMatch(line)) ?? string.Empty;

        var info = new SkyClientInfo(
            Value(0),
            Value(1),
            Value(2),
            Value(3),
            Value(4),
            Value(5),
            commitHash);
        return info.IsEmpty ? null : info;
    }

    [GeneratedRegex("^[0-9a-f]{40}$", RegexOptions.IgnoreCase)]
    private static partial Regex CommitHashPattern();
}
