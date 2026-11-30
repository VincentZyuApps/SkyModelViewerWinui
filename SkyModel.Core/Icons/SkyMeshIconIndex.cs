using System.Text.RegularExpressions;
using SkyModel.Core.Models;

namespace SkyModel.Core.Icons;

public sealed class SkyMeshIconIndex
{
    private static readonly Regex VariantSuffixPattern = new(
        @"_(StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision).*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex TrailingIndexPattern = new(
        @"_\d+$",
        RegexOptions.Compiled);

    private readonly Dictionary<string, SkyOutfitEntry> _lookup = new(StringComparer.Ordinal);

    public SkyMeshIconIndex(SkyIconLibrary library)
    {
        Library = library;
        foreach (var entry in library.Entries)
        {
            foreach (var key in EntryKeys(entry))
            {
                _lookup.TryAdd(key, entry);
            }
        }
    }

    public SkyIconLibrary Library { get; }

    public SkyOutfitEntry? Lookup(string stem)
    {
        var trimmed = RemoveMeshExtension(stem);
        var full = trimmed.ToLowerInvariant();
        if (_lookup.TryGetValue(full, out var entry))
        {
            return entry;
        }

        return _lookup.TryGetValue(NormalizeMeshName(stem), out entry) ? entry : null;
    }

    public bool Supports(string stem)
    {
        var outfit = Lookup(stem);
        return outfit is not null && Library.Supports(outfit.Icon);
    }

    public static MeshCatalogEntry? FindMeshEntry(
        IEnumerable<MeshCatalogEntry> meshes,
        SkyOutfitEntry entry)
    {
        var keys = EntryKeys(entry).ToHashSet(StringComparer.Ordinal);
        foreach (var mesh in meshes)
        {
            var stem = mesh.RelativePath.Split('/').Last();
            var full = RemoveMeshExtension(stem).ToLowerInvariant();
            if (keys.Contains(full) || keys.Contains(NormalizeMeshName(stem)))
            {
                return mesh;
            }
        }

        return null;
    }

    public static string NormalizeMeshName(string value)
    {
        var name = RemoveMeshExtension(value.Trim());
        name = VariantSuffixPattern.Replace(name, string.Empty);
        name = TrailingIndexPattern.Replace(name, string.Empty);
        return name.ToLowerInvariant();
    }

    private static IEnumerable<string> EntryKeys(SkyOutfitEntry entry)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in new[] { entry.Name, entry.Mesh, "CharSkyKid_" + entry.Mesh })
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            keys.Add(name.ToLowerInvariant());
            keys.Add(NormalizeMeshName(name));
        }

        return keys;
    }

    private static string RemoveMeshExtension(string value)
    {
        return value.EndsWith(".mesh", StringComparison.OrdinalIgnoreCase)
            ? value[..^5]
            : value;
    }
}
