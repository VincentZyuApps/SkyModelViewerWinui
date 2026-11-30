using System.IO.Compression;
using System.Text;
using SkyModel.Core.Clients;

namespace SkyModel.Core.Assets;

/// <summary>
/// Read-only virtual filesystem over the NetEase <c>pak/*.pak</c> archives.
/// Entries are mapped to the same <c>initial/Data/...</c> layout the Steam
/// client uses, so the rest of the viewer can stay client-agnostic.
/// </summary>
public sealed class PakSkyAssetSource : ISkyAssetSource
{
    private sealed record PakHandle(string Path, FileStream Stream, ZipArchive Archive);

    private sealed record PakEntry(PakHandle Handle, ZipArchiveEntry Entry, string EntryPath);

    private readonly List<PakHandle> _handles = [];
    private readonly Dictionary<string, PakEntry> _entries;
    private readonly Dictionary<string, SkyAssetFile> _files;
    private readonly object _readLock = new();

    public PakSkyAssetSource(string installRoot, string pakRoot, Action<LoadingProgress>? progress = null)
    {
        InstallRoot = installRoot;
        var entries = new Dictionary<string, PakEntry>(StringComparer.OrdinalIgnoreCase);

        try
        {
            string[] names = ["initial.pak", "images.pak", "meshes.pak"];
            var checkedPaks = 0;
            foreach (var name in names)
            {
                progress?.Invoke(new(LoadingStage.OpenPaks, checkedPaks, names.Length));
                var path = Path.Combine(pakRoot, name);
                if (!File.Exists(path))
                {
                    if (name == "images.pak")
                    {
                        checkedPaks++;
                        continue;
                    }

                    throw new FileNotFoundException($"网易国服客户端缺少 pak/{name}", path);
                }

                var stream = File.OpenRead(path);
                ZipArchive archive;
                try
                {
                    archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }

                var handle = new PakHandle(path, stream, archive);
                _handles.Add(handle);

                var archiveEntries = archive.Entries;
                progress?.Invoke(new(LoadingStage.OpenPaks, ++checkedPaks, names.Length));
                progress?.Invoke(new(LoadingStage.ScanPak, 0, archiveEntries.Count, name));
                for (var index = 0; index < archiveEntries.Count; index++)
                {
                    var entry = archiveEntries[index];
                    if (!string.IsNullOrEmpty(entry.Name))
                    {
                        var normalized = SkyPath.NormalizePakEntry(entry.FullName);
                        if (SkyPath.IsUnderInitialData(normalized))
                        {
                            entries.TryAdd(normalized, new PakEntry(handle, entry, entry.FullName));
                        }
                    }

                    progress?.Invoke(new(LoadingStage.ScanPak, index + 1, archiveEntries.Count, name));
                }
            }
        }
        catch
        {
            foreach (var handle in _handles)
            {
                handle.Archive.Dispose();
                handle.Stream.Dispose();
            }

            _handles.Clear();
            throw;
        }

        _entries = entries;
        _files = entries.ToDictionary(
            pair => pair.Key,
            pair => new SkyAssetFile(
                pair.Key,
                Math.Max(0, pair.Value.Entry.Length),
                pair.Value.Entry.LastWriteTime,
                $"{pair.Value.Handle.Path}!{pair.Value.EntryPath}"),
            StringComparer.OrdinalIgnoreCase);
        Files = _files.Values.ToArray();
    }

    public SkyClientKind Kind => SkyClientKind.Netease;

    public string InstallRoot { get; }

    public string DisplayName => Path.Combine(InstallRoot, "pak");

    public IReadOnlyList<SkyAssetFile> Files { get; }

    public bool TryGetFile(string relativePath, out SkyAssetFile file)
    {
        return _files.TryGetValue(SkyPath.NormalizeRelative(relativePath), out file!);
    }

    public byte[] ReadAllBytes(string relativePath)
    {
        var key = SkyPath.NormalizeRelative(relativePath);
        lock (_readLock)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                throw new FileNotFoundException($"未找到资源文件：{relativePath}", relativePath);
            }

            using var source = entry.Entry.Open();
            using var destination = new MemoryStream();
            source.CopyTo(destination);
            return destination.ToArray();
        }
    }

    public string ReadAllText(string relativePath)
    {
        var bytes = ReadAllBytes(relativePath);
        using var stream = new MemoryStream(bytes);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    public void Dispose()
    {
        foreach (var handle in _handles)
        {
            handle.Archive.Dispose();
            handle.Stream.Dispose();
        }

        _handles.Clear();
    }
}
