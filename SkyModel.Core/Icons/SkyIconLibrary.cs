using System.Globalization;
using System.Text.Json;
using SkyModel.Core.Assets;
using SkyModel.Core.Clients;
using SkyModel.Core.Resources;

namespace SkyModel.Core.Icons;

public sealed class SkyIconLibrary
{
    private const string OutfitDefsPath = "initial/Data/Resources/OutfitDefs.json";
    private const string SteamAtlasLuaPath = "initial/Data/Resources/UIPackedAtlas.lua";
    private const string NeteaseAtlasLuacPath = "initial/Data/Resources/UIPackedAtlas.lua.luac";

    private readonly ISkyAssetSource _source;
    private readonly IReadOnlyDictionary<string, SkyAtlasRegion>? _regions;
    private readonly Dictionary<string, Task<SkyAtlasImage>> _atlasCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _atlasLock = new();

    private SkyIconLibrary(
        ISkyAssetSource source,
        IReadOnlyList<SkyOutfitEntry> entries,
        IReadOnlyDictionary<string, SkyAtlasRegion>? regions,
        string message)
    {
        _source = source;
        Entries = entries;
        _regions = regions;
        Message = message;
        Kind = source.Kind;
    }

    public SkyClientKind Kind { get; }

    public IReadOnlyList<SkyOutfitEntry> Entries { get; }

    public IReadOnlyDictionary<string, SkyAtlasRegion>? Regions => _regions;

    public string Message { get; }

    public static Task<SkyIconLibrary> LoadAsync(
        ISkyAssetSource source,
        CancellationToken cancellationToken = default,
        Action<LoadingProgress>? progress = null)
    {
        return Task.Run(() => Load(source, cancellationToken, progress), cancellationToken);
    }

    public bool Supports(string icon)
    {
        return _regions?.ContainsKey(icon) == true;
    }

    public async Task<SkyIconImage?> RenderAsync(
        string icon,
        int size = 96,
        CancellationToken cancellationToken = default)
    {
        if (_regions is null || !_regions.TryGetValue(icon, out var region))
        {
            return null;
        }

        try
        {
            var atlas = await LoadAtlasAsync(region.Atlas, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return Bc4Atlas.Crop(atlas.Alpha, atlas.Width, atlas.Height, region.Uv, size);
        }
        catch
        {
            return null;
        }
    }

    private static SkyIconLibrary Load(ISkyAssetSource source, CancellationToken cancellationToken, Action<LoadingProgress>? progress)
    {
        progress?.Invoke(new(LoadingStage.ReadOutfits));
        var entries = LoadEntries(source);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Invoke(new(LoadingStage.ParseAtlas));
        var regions = LoadRegions(source);
        cancellationToken.ThrowIfCancellationRequested();
        var usable = regions.Count > 0 ? regions : null;
        var renderable = usable is null
            ? 0
            : entries.Count(entry => usable.ContainsKey(entry.Icon));

        var message = source.Kind switch
        {
            SkyClientKind.Netease when usable is not null =>
                $"网易国服 · 共 {entries.Count.ToString("N0", CultureInfo.CurrentCulture)} 个图标"
                + $"（本地 {renderable.ToString("N0", CultureInfo.CurrentCulture)} 个可渲染）",
            SkyClientKind.Netease =>
                "网易国服 · 本地图标解析失败，未找到可用图标映射",
            _ when usable is not null =>
                $"共 {renderable.ToString("N0", CultureInfo.CurrentCulture)} 个可渲染图标",
            _ => "客户端中没有可用的 UIPackedAtlas.lua 图标映射。",
        };

        return new SkyIconLibrary(source, entries, usable, message);
    }

    private static List<SkyOutfitEntry> LoadEntries(ISkyAssetSource source)
    {
        if (!source.TryGetFile(OutfitDefsPath, out _))
        {
            throw new InvalidOperationException("客户端中未找到 OutfitDefs.json");
        }

        var entries = new List<SkyOutfitEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in SkyDefinitions.Load(source, "OutfitDefs"))
        {
            var name = GetString(row, "name").Trim();
            var icon = GetString(row, "icon").Trim();
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(icon) || !seen.Add(name))
            {
                continue;
            }

            entries.Add(new SkyOutfitEntry(
                name,
                icon,
                GetString(row, "type"),
                GetString(row, "season"),
                GetString(row, "mesh")));
        }

        return entries;
    }

    private static Dictionary<string, SkyAtlasRegion> LoadRegions(ISkyAssetSource source)
    {
        if (source.Kind == SkyClientKind.Netease)
        {
            var regions = new Dictionary<string, SkyAtlasRegion>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in new[] { NeteaseAtlasLuacPath, "initial/Data/Resources/UIPackedAtlasNetease.lua.luac" })
            {
                if (!source.TryGetFile(path, out _)) continue;
                try
                {
                    foreach (var (icon, region) in LuacAtlasParser.Parse(source.ReadAllBytes(path))) regions[icon] = region;
                }
                catch (InvalidDataException) { /* A bad bank does not invalidate the other one. */ }
            }
            return regions;
        }

        return source.TryGetFile(SteamAtlasLuaPath, out _)
            ? AtlasLuaParser.Parse(source.ReadAllText(SteamAtlasLuaPath))
            : new Dictionary<string, SkyAtlasRegion>(StringComparer.Ordinal);
    }

    private Task<SkyAtlasImage> LoadAtlasAsync(string name, CancellationToken cancellationToken)
    {
        lock (_atlasLock)
        {
            if (_atlasCache.TryGetValue(name, out var cached))
            {
                return cached;
            }

            var task = Task.Run(
                () =>
                {
                    var path = "initial/Data/Images/Bin/BC/" + name + ".ktx";
                    var bytes = _source.ReadAllBytes(path);
                    return Bc4Atlas.ParseKtx(bytes, allowBc7Mask: Kind == SkyClientKind.Netease && name == "UIPackedAtlasNeteaseYunMusic1");
                },
                cancellationToken);
            _atlasCache[name] = task;
            return task;
        }
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? string.Empty;
        }

        return string.Empty;
    }
}
