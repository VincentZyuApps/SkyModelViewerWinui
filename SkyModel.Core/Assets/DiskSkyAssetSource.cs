using SkyModel.Core.Clients;

namespace SkyModel.Core.Assets;

public sealed class DiskSkyAssetSource : ISkyAssetSource
{
    private readonly string _assetsRoot;
    private readonly Dictionary<string, SkyAssetFile> _files;

    public DiskSkyAssetSource(string installRoot, string assetsRoot, Action<LoadingProgress>? progress = null)
    {
        InstallRoot = installRoot;
        _assetsRoot = assetsRoot;

        var files = new Dictionary<string, SkyAssetFile>(StringComparer.OrdinalIgnoreCase);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };
        var scanned = 0;
        progress?.Invoke(new(LoadingStage.ScanFiles, scanned));
        foreach (var path in Directory.EnumerateFiles(assetsRoot, "*", options))
        {
            var relative = SkyPath.NormalizeRelative(Path.GetRelativePath(assetsRoot, path));
            if (string.IsNullOrEmpty(relative))
            {
                continue;
            }

            try
            {
                var info = new FileInfo(path);
                files[relative] = new SkyAssetFile(
                    relative,
                    info.Length,
                    info.LastWriteTimeUtc,
                    path);
            }
            catch
            {
                // Ignore files that disappear or cannot be queried during the scan.
            }

            progress?.Invoke(new(LoadingStage.ScanFiles, ++scanned));
        }

        _files = files;
        Files = files.Values.ToArray();
    }

    public SkyClientKind Kind => SkyClientKind.Steam;

    public string InstallRoot { get; }

    public string DisplayName => _assetsRoot;

    public IReadOnlyList<SkyAssetFile> Files { get; }

    public bool TryGetFile(string relativePath, out SkyAssetFile file)
    {
        return _files.TryGetValue(SkyPath.NormalizeRelative(relativePath), out file!);
    }

    public byte[] ReadAllBytes(string relativePath)
    {
        if (!TryGetFile(relativePath, out var file))
        {
            throw new FileNotFoundException($"未找到资源文件：{relativePath}", relativePath);
        }

        return File.ReadAllBytes(file.DisplayPath);
    }

    public string ReadAllText(string relativePath)
    {
        if (!TryGetFile(relativePath, out var file))
        {
            throw new FileNotFoundException($"未找到资源文件：{relativePath}", relativePath);
        }

        return File.ReadAllText(file.DisplayPath);
    }

    public void Dispose()
    {
    }
}
