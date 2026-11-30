using SkyModel.Core.Assets;
using SkyModel.Core.Clients;
using SkyModel.Core.Models;

namespace SkyModel.Core.Indexing;

public static class SkyInstallScanner
{
    private const string InstallDirectoryName = "Sky Children of the Light";
    private const string ExecutableName = "Sky.exe";
    private const string SteamSkyAppId = "2325290";

    public static ScanResult Scan(string installLocation, Action<LoadingProgress>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(installLocation) || !Directory.Exists(installLocation))
        {
            throw new DirectoryNotFoundException("Install location does not exist.");
        }

        progress?.Invoke(new(LoadingStage.DetectClient));
        var installRoot = ResolveClientRoot(installLocation, out var kind);
        if (installRoot is null)
        {
            throw new DirectoryNotFoundException(
                "Select the Sky install location. Expected Sky.exe with data/assets (Steam) or pak/initial.pak (NetEase).");
        }

        var source = SkyAssetSources.Open(installRoot, kind, progress);
        try
        {
            var meshes = new List<MeshCatalogEntry>();
            var total = source.Files.Count;
            progress?.Invoke(new(LoadingStage.IndexModels, 0, total));
            for (var index = 0; index < total; index++)
            {
                var file = source.Files[index];
                if (file.RelativePath.EndsWith(".mesh", StringComparison.OrdinalIgnoreCase)
                    && file.RelativePath.Contains("Data", StringComparison.OrdinalIgnoreCase))
                {
                    var name = Path.GetFileNameWithoutExtension(file.RelativePath);
                    meshes.Add(new MeshCatalogEntry
                    {
                        Name = name,
                        FullPath = file.DisplayPath,
                        RelativePath = file.RelativePath,
                        Category = InferCategory(file.RelativePath, name),
                    });
                }

                progress?.Invoke(new(LoadingStage.IndexModels, index + 1, total));
            }

            progress?.Invoke(new(LoadingStage.UpdateList));
            meshes.Sort((left, right) => string.Compare(
                left.RelativePath,
                right.RelativePath,
                StringComparison.OrdinalIgnoreCase));

            return new ScanResult
            {
                ClientKind = kind,
                InstallRoot = installRoot,
                AssetsRoot = source.DisplayName,
                Source = source,
                Meshes = meshes,
            };
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    public static SkyClientKind? DetectClient(string installLocation)
    {
        return ResolveClientRoot(installLocation, out var kind) is null ? null : kind;
    }

    public static bool IsValidInstallLocation(string installLocation)
    {
        return ResolveClientRoot(installLocation, out _) is not null;
    }

    public static string? FindDefaultInstallLocation()
    {
        foreach (var candidate in EnumerateDefaultInstallCandidates())
        {
            var installRoot = ResolveClientRoot(candidate, out _);
            if (installRoot is not null)
            {
                return installRoot;
            }
        }

        return null;
    }

    private static string? ResolveClientRoot(string installLocation, out SkyClientKind kind)
    {
        kind = default;
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(installLocation);
        }
        catch
        {
            return null;
        }

        if (TryDetectClient(fullPath, out kind))
        {
            return fullPath;
        }

        var nested = Path.Combine(fullPath, InstallDirectoryName);
        return TryDetectClient(nested, out kind) ? nested : null;
    }

    private static bool TryDetectClient(string path, out SkyClientKind kind)
    {
        kind = default;
        if (!Directory.Exists(path) || !File.Exists(Path.Combine(path, ExecutableName)))
        {
            return false;
        }

        var pakRoot = Path.Combine(path, "pak");
        if (File.Exists(Path.Combine(pakRoot, "initial.pak"))
            && File.Exists(Path.Combine(pakRoot, "meshes.pak")))
        {
            kind = SkyClientKind.Netease;
            return true;
        }

        var assetsRoot = Path.Combine(path, "data", "assets");
        if (HasSteamAssets(assetsRoot))
        {
            kind = SkyClientKind.Steam;
            return true;
        }

        return false;
    }

    private static bool HasSteamAssets(string assetsRoot)
    {
        if (!Directory.Exists(assetsRoot))
        {
            return false;
        }

        try
        {
            if (Directory.Exists(Path.Combine(assetsRoot, "initial", "Data"))
                || Directory.Exists(Path.Combine(assetsRoot, "meshes", "Data")))
            {
                return true;
            }

            return Directory.EnumerateDirectories(assetsRoot)
                .Any(directory => Directory.Exists(Path.Combine(directory, "Data")));
        }
        catch
        {
            return false;
        }
    }

    private static IEnumerable<string> EnumerateDefaultInstallCandidates()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var steamRoot in EnumerateSteamRoots())
        {
            foreach (var candidate in EnumerateSteamInstallCandidates(steamRoot))
            {
                if (seen.Add(candidate))
                {
                    yield return candidate;
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateSteamRoots()
    {
        foreach (var candidate in new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Steam"),
        })
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                yield return candidate;
            }
        }
    }

    private static IEnumerable<string> EnumerateSteamInstallCandidates(string steamRoot)
    {
        foreach (var libraryRoot in EnumerateSteamLibraryRoots(steamRoot))
        {
            var steamApps = Path.Combine(libraryRoot, "steamapps");
            var common = Path.Combine(steamApps, "common");
            yield return Path.Combine(common, InstallDirectoryName);

            var skyManifest = Path.Combine(steamApps, "appmanifest_" + SteamSkyAppId + ".acf");
            foreach (var candidate in EnumerateManifestInstallCandidates(common, skyManifest))
            {
                yield return candidate;
            }

            if (!Directory.Exists(steamApps))
            {
                continue;
            }

            foreach (var manifest in EnumerateFilesSafe(steamApps, "appmanifest_*.acf"))
            {
                foreach (var candidate in EnumerateManifestInstallCandidates(common, manifest))
                {
                    yield return candidate;
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateSteamLibraryRoots(string steamRoot)
    {
        yield return steamRoot;

        var libraryFolders = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(libraryFolders))
        {
            yield break;
        }

        foreach (var line in ReadLinesSafe(libraryFolders))
        {
            var path = ReadVdfLineValue(line, "path");
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                yield return path;
            }
        }
    }

    private static IEnumerable<string> EnumerateManifestInstallCandidates(string commonRoot, string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            yield break;
        }

        var installDir = string.Empty;
        var name = string.Empty;
        foreach (var line in ReadLinesSafe(manifestPath))
        {
            installDir = ReadVdfLineValue(line, "installdir") ?? installDir;
            name = ReadVdfLineValue(line, "name") ?? name;
        }

        if (string.IsNullOrWhiteSpace(installDir))
        {
            yield break;
        }

        if (installDir.Equals(InstallDirectoryName, StringComparison.OrdinalIgnoreCase)
            || name.Equals("Sky: Children of the Light", StringComparison.OrdinalIgnoreCase)
            || name.Equals(InstallDirectoryName, StringComparison.OrdinalIgnoreCase))
        {
            yield return Path.Combine(commonRoot, installDir);
        }
    }

    private static string? ReadVdfLineValue(string line, string key)
    {
        var trimmed = line.Trim();
        var quotedKey = "\"" + key + "\"";
        if (!trimmed.StartsWith(quotedKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var remainder = trimmed[quotedKey.Length..].Trim();
        if (!remainder.StartsWith('"'))
        {
            return null;
        }

        var end = remainder.IndexOf('"', 1);
        if (end <= 1)
        {
            return null;
        }

        return remainder[1..end].Replace("\\\\", "\\");
    }

    private static IEnumerable<string> EnumerateFilesSafe(string path, string searchPattern)
    {
        try
        {
            return Directory.EnumerateFiles(path, searchPattern, SearchOption.TopDirectoryOnly).ToList();
        }
        catch
        {
            return [];
        }
    }

    private static IEnumerable<string> ReadLinesSafe(string path)
    {
        try
        {
            return File.ReadLines(path).ToList();
        }
        catch
        {
            return [];
        }
    }

    private static string InferCategory(string relativePath, string meshName)
    {
        var lowerPath = relativePath.ToLowerInvariant();
        var lowerName = meshName.ToLowerInvariant();

        if (lowerName.StartsWith("body_") || lowerName.StartsWith("hair_") || lowerName.StartsWith("cape_"))
        {
            return "Character";
        }

        if (lowerName.StartsWith("char")
            || lowerPath.Contains("/meshes/data/meshes/bin/")
            || lowerPath.Contains("/data/meshes/bin/"))
        {
            return "Character";
        }

        if (lowerPath.Contains("/levels/"))
        {
            return "Level";
        }

        if (lowerName.StartsWith("prop_") || lowerName.StartsWith("furn_") || lowerName.StartsWith("bonfire"))
        {
            return "Prop";
        }

        return "Other";
    }
}
