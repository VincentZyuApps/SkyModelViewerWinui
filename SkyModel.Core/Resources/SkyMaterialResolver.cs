using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SkyModel.Core.Assets;
using SkyModel.Core.Models;

namespace SkyModel.Core.Resources;

public sealed record ResolvedTexture(
    MaterialInfo? Material,
    string ImageSource,
    string? RelativePath,
    string? Error);

/// <summary>
/// Resolves material and colour-texture references for a client-agnostic
/// <see cref="ISkyAssetSource"/>. The lookups mirror the WebUI resolver:
/// OutfitDefs, PlaceableDefs, ImageDefs, then an Objects.level.bin scan.
/// </summary>
public sealed class SkyMaterialResolver : IDisposable
{
    private sealed record BinaryString(int Offset, string Text);

    private sealed class ResourceBundle
    {
        public List<JsonElement> Outfits { get; } = [];
        public List<JsonElement> NeteaseOutfits { get; } = [];
        public List<JsonElement> Placeables { get; } = [];
        public List<JsonElement> NeteasePlaceables { get; } = [];
        public Dictionary<string, string> Images { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Shaders { get; } = new(StringComparer.Ordinal);
    }

    private static readonly Regex ImageDefPattern = new(
        "resourcedef\\s+\"Image\"\\s+\"([^\"]+)\"\\s*\\{[^}]*source\\s*=\\s*\"([^\"]+)\"",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex ShaderDefPattern = new(
        "resource\\s+\"Shader\"\\s+\"([^\"]+)\"",
        RegexOptions.Compiled);

    private static readonly Regex VariantSuffixPattern = new(
        @"_(StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision).*$",
        RegexOptions.Compiled);

    private static readonly Regex TrailingIndexPattern = new(
        @"_\d+$",
        RegexOptions.Compiled);

    private readonly ISkyAssetSource _source;
    private readonly Lazy<ResourceBundle> _resources;
    private readonly Dictionary<string, MaterialInfo?> _objectCache = new(StringComparer.OrdinalIgnoreCase);

    public SkyMaterialResolver(ISkyAssetSource source)
    {
        _source = source;
        _resources = new Lazy<ResourceBundle>(LoadResources);
    }

    public MaterialInfo? ResolveMaterial(string meshRelativePath, Action<LoadingProgress>? progress = null)
    {
        var meshName = Path.GetFileNameWithoutExtension(meshRelativePath);
        var resources = _resources.Value;

        var outfit = LookupOutfit(resources.Outfits, meshName)
            ?? LookupOutfit(resources.NeteaseOutfits, meshName);
        if (outfit is not null)
        {
            var value = outfit.Value;
            return new MaterialInfo
            {
                Source = "OutfitDefs",
                Name = GetString(value, "name"),
                Shader = GetString(value, "shader"),
                DiffuseTex = GetString(value, "diffuseTex"),
                NormTex = GetString(value, "normTex"),
                MaskTex = GetString(value, "maskTex"),
                AttribTex = GetString(value, "attribTex"),
                BaseRgba = GetFloatArray(value, "baseRgba"),
                SelfLit = GetFloatArray(value, "selfLit"),
            };
        }

        var placeable = LookupPlaceable(resources.Placeables, meshName)
            ?? LookupPlaceable(resources.NeteasePlaceables, meshName);
        if (placeable is not null)
        {
            var value = placeable.Value;
            return new MaterialInfo
            {
                Source = "PlaceableDefs",
                Name = GetString(value, "name"),
                Shader = GetString(value, "shader"),
                DiffuseTex = GetString(value, "diffuse1Tex"),
                Diffuse2Tex = GetString(value, "diffuse2Tex"),
                NormTex = GetString(value, "normTex"),
                AttribTex = GetString(value, "attribTex"),
                EmissionScale = GetFloat(value, "emission_scale"),
                NormalScale = GetFloat(value, "normal_scale", 1.0f),
            };
        }

        var imageDefs = LookupImageDefs(resources.Images, meshName);
        if (imageDefs is not null)
        {
            return imageDefs;
        }

        return LookupObjectMaterial(resources, meshRelativePath, meshName, progress);
    }

    public ResolvedTexture ResolveTexture(string meshRelativePath, Action<LoadingProgress>? progress = null)
    {
        var material = ResolveMaterial(meshRelativePath, progress);
        if (material is null || string.IsNullOrWhiteSpace(material.DiffuseTex))
        {
            return new ResolvedTexture(material, string.Empty, null, "颜色模式：未找到关联材质");
        }

        var (imageSource, relative) = FindImage(meshRelativePath, material.DiffuseTex, material.PackageName);
        return new ResolvedTexture(material, imageSource, relative, relative is null
            ? $"颜色模式：找不到贴图文件 ({material.DiffuseTex} -> {imageSource})" : null);
    }

    public (string ImageSource, string? RelativePath) FindImage(string meshRelativePath, string name, string? packageName)
    {
        var imageSource = _resources.Value.Images.GetValueOrDefault(name, name);
        var meshPackage = GetPackageName(meshRelativePath);
        var packages = new[] { packageName, meshPackage, "images", "initial" }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var candidates = TextureVariants(imageSource)
            .Concat(TextureVariants(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var basePaths = new[]
        {
            new[] { "Data", "Images", "Bin", "BC" },
            new[] { "Data", "Images" },
        };

        foreach (var packagePart in packages)
        {
            foreach (var candidate in candidates)
            {
                foreach (var extension in new[] { ".ktx", ".png", ".jpg", ".jpeg" })
                {
                    foreach (var basePath in basePaths)
                    {
                        var relative = SkyPath.CombineRelative(
                            new[] { packagePart }.Concat(basePath).Concat(candidate.Split(
                                '/',
                                StringSplitOptions.RemoveEmptyEntries)).ToArray()) + extension;
                        if (_source.TryGetFile(relative, out _))
                        {
                            return (imageSource, relative);
                        }
                    }
                }
            }
        }

        return (imageSource, null);
    }

    public float? ResolveScale(string meshRelativePath)
    {
        var meshName = Path.GetFileNameWithoutExtension(meshRelativePath);
        return LookupPlaceableScale(_resources.Value.Placeables, meshName);
    }

    public void Dispose()
    {
        _objectCache.Clear();
    }

    private ResourceBundle LoadResources()
    {
        var bundle = new ResourceBundle();
        ReadJsonArray("initial/Data/Resources/OutfitDefs.json", bundle.Outfits);
        ReadJsonArray("initial/Data/Resources/PlaceableDefs.json", bundle.Placeables);
        if (_source.Kind == Clients.SkyClientKind.Netease)
        {
            ReadJsonArray("initial/Data/Resources/OutfitDefs_Netease.json", bundle.NeteaseOutfits);
            ReadJsonArray("initial/Data/Resources/PlaceableDefs_Netease.json", bundle.NeteasePlaceables);
        }

        var images = TryReadText("initial/Data/Resources/ImageDefs.lua");
        if (images is not null)
        {
            foreach (Match match in ImageDefPattern.Matches(images))
            {
                bundle.Images[match.Groups[1].Value] = match.Groups[2].Value;
            }
        }

        var shaders = TryReadText("initial/Data/Resources/ShaderDefs.lua");
        if (shaders is not null)
        {
            foreach (Match match in ShaderDefPattern.Matches(shaders))
            {
                bundle.Shaders.Add(match.Groups[1].Value);
            }
        }

        return bundle;
    }

    private void ReadJsonArray(string relativePath, List<JsonElement> target)
    {
        var text = TryReadText(relativePath);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var row in document.RootElement.EnumerateArray())
            {
                target.Add(row.Clone());
            }
        }
        catch (JsonException)
        {
            // Ignore malformed client resource files.
        }
    }

    private string? TryReadText(string relativePath)
    {
        try
        {
            return _source.ReadAllText(relativePath);
        }
        catch
        {
            return null;
        }
    }

    private MaterialInfo? LookupObjectMaterial(
        ResourceBundle resources,
        string meshRelativePath,
        string meshName,
        Action<LoadingProgress>? progress)
    {
        if (_objectCache.TryGetValue(meshName, out var cached))
        {
            return cached;
        }

        var package = GetPackageName(meshRelativePath);
        var local = new List<SkyAssetFile>();
        var remote = new List<SkyAssetFile>();
        foreach (var file in _source.Files)
        {
            if (!file.RelativePath.EndsWith("Objects.level.bin", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (GetPackageName(file.RelativePath).Equals(package, StringComparison.OrdinalIgnoreCase))
            {
                local.Add(file);
            }
            else
            {
                remote.Add(file);
            }
        }

        MaterialInfo? best = null;
        var bestScore = -1;
        var total = local.Count + remote.Count;
        var done = 0;
        if (total > 0) progress?.Invoke(new(LoadingStage.ScanMaterial, done, total));
        foreach (var file in local.Concat(remote))
        {
            byte[] raw;
            try
            {
                raw = _source.ReadAllBytes(file.RelativePath);
            }
            catch
            {
                progress?.Invoke(new(LoadingStage.ScanMaterial, ++done, total));
                continue;
            }

            var scanPackage = GetPackageName(file.RelativePath);
            var needle = Encoding.ASCII.GetBytes(meshName);
            var search = raw.AsSpan();
            var baseOffset = 0;
            while (search.Length >= needle.Length)
            {
                var relative = search.IndexOf(needle);
                if (relative < 0)
                {
                    break;
                }

                var hit = baseOffset + relative;
                var material = ExtractObjectMaterial(raw, hit, meshName, resources.Shaders, scanPackage);
                if (material is not null)
                {
                    var score = ScoreObjectMaterial(material, meshName);
                    if (score > bestScore)
                    {
                        best = material;
                        bestScore = score;
                    }
                }

                var next = relative + 1;
                baseOffset += next;
                search = search[next..];
            }

            progress?.Invoke(new(LoadingStage.ScanMaterial, ++done, total));
            if (bestScore >= 13)
            {
                break;
            }
        }

        _objectCache[meshName] = best;
        return best;
    }

    private static MaterialInfo? ExtractObjectMaterial(
        byte[] raw,
        int meshOffset,
        string meshName,
        HashSet<string> shaderNames,
        string packageName)
    {
        var start = Math.Max(0, meshOffset - 0x300);
        var end = Math.Min(raw.Length, meshOffset + 0x80);
        var prior = ExtractAsciiStrings(raw, start, end)
            .Where(value => value.Offset < meshOffset)
            .ToList();
        if (prior.Count == 0)
        {
            return null;
        }

        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        var valueOffsets = new HashSet<int>();
        for (var index = 0; index + 1 < prior.Count; index++)
        {
            var current = prior[index];
            if (!current.Text.StartsWith("u_", StringComparison.Ordinal))
            {
                continue;
            }

            var next = prior[index + 1];
            if (next.Text.StartsWith("u_", StringComparison.Ordinal)
                || next.Text.StartsWith("BstNode_", StringComparison.Ordinal))
            {
                continue;
            }

            parameters[current.Text] = next.Text;
            valueOffsets.Add(next.Offset);
        }

        var diffuse = GetFirstParameter(parameters, "u_diffuse1Tex", "u_diffuseTex", "u_tex", "u_mainTex");
        var normal = GetFirstParameter(parameters, "u_normTex", "u_normalTex");
        var attrib = GetFirstParameter(parameters, "u_attribTex");
        var shader = string.Empty;
        for (var index = prior.Count - 1; index >= 0; index--)
        {
            var candidate = prior[index];
            if (valueOffsets.Contains(candidate.Offset)
                || candidate.Text.StartsWith("u_", StringComparison.Ordinal)
                || candidate.Text.StartsWith("BstNode_", StringComparison.Ordinal))
            {
                continue;
            }

            if (shaderNames.Contains(candidate.Text))
            {
                shader = candidate.Text;
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(diffuse)
            && string.IsNullOrWhiteSpace(normal)
            && string.IsNullOrWhiteSpace(attrib)
            && string.IsNullOrWhiteSpace(shader))
        {
            return null;
        }

        return new MaterialInfo
        {
            Source = "Objects.level.bin",
            Name = meshName,
            Shader = shader,
            DiffuseTex = diffuse ?? string.Empty,
            NormTex = normal ?? string.Empty,
            AttribTex = attrib ?? string.Empty,
            PackageName = packageName,
        };
    }

    private static List<BinaryString> ExtractAsciiStrings(
        byte[] raw,
        int start,
        int end,
        int minLength = 3)
    {
        var result = new List<BinaryString>();
        var textStart = -1;
        var chars = new List<char>();

        for (var index = start; index < end; index++)
        {
            var value = raw[index];
            if (value is >= 32 and <= 126)
            {
                if (textStart < 0)
                {
                    textStart = index;
                }

                chars.Add((char)value);
                continue;
            }

            if (textStart >= 0 && chars.Count >= minLength)
            {
                result.Add(new BinaryString(textStart, new string(chars.ToArray())));
            }

            textStart = -1;
            chars.Clear();
        }

        if (textStart >= 0 && chars.Count >= minLength)
        {
            result.Add(new BinaryString(textStart, new string(chars.ToArray())));
        }

        return result;
    }

    private static IEnumerable<string> TextureVariants(string value)
    {
        var normalized = value.Trim().Trim('"').Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return [];
        }

        var stripped = Regex.Replace(
            normalized,
            "^(?:data/images/bin/bc/|data/images/|images/bin/bc/|images/|bin/bc/)",
            string.Empty,
            RegexOptions.IgnoreCase);
        var withoutExtension = Path.ChangeExtension(stripped, null)?.Replace('\\', '/') ?? stripped;
        var variants = new List<string> { withoutExtension };
        var file = withoutExtension.Split('/').Last();
        if (!string.Equals(file, withoutExtension, StringComparison.OrdinalIgnoreCase))
        {
            variants.Add(file);
        }

        return variants;
    }

    private static JsonElement? LookupOutfit(IReadOnlyList<JsonElement> rows, string meshName)
    {
        JsonElement? best = null;
        var bestLength = 0;
        var meshLower = meshName.ToLowerInvariant();

        foreach (var entry in rows)
        {
            var entryMesh = GetString(entry, "mesh");
            if (string.IsNullOrWhiteSpace(entryMesh))
            {
                continue;
            }

            if (entryMesh.Equals(meshName, StringComparison.Ordinal))
            {
                return entry;
            }

            var entryLower = entryMesh.ToLowerInvariant();
            if (meshLower == entryLower
                || meshLower.StartsWith(entryLower + "_", StringComparison.Ordinal))
            {
                if (entryLower.Length > bestLength)
                {
                    best = entry;
                    bestLength = entryLower.Length;
                }
            }
        }

        return best;
    }

    private static JsonElement? LookupPlaceable(IReadOnlyList<JsonElement> rows, string meshName)
    {
        var meshLower = meshName.ToLowerInvariant();
        JsonElement? best = null;
        var bestLength = 0;
        foreach (var entry in rows)
        {
            var entryMesh = GetString(entry, "mesh");
            if (string.IsNullOrWhiteSpace(entryMesh))
            {
                continue;
            }

            var entryLower = entryMesh.ToLowerInvariant();
            if (meshLower == entryLower
                || meshLower.StartsWith(entryLower + "_", StringComparison.Ordinal)
                || meshLower.EndsWith("_" + entryLower, StringComparison.Ordinal)
                || meshLower.EndsWith(entryLower, StringComparison.Ordinal))
            {
                if (entryLower.Length > bestLength)
                {
                    best = entry;
                    bestLength = entryLower.Length;
                }
            }
        }

        return best;
    }

    private static MaterialInfo? LookupImageDefs(IReadOnlyDictionary<string, string> images, string meshName)
    {
        if (images.Count == 0)
        {
            return null;
        }

        foreach (var candidate in new[] { meshName, StripMeshVariantSuffix(meshName) })
        {
            if (images.ContainsKey(candidate))
            {
                return new MaterialInfo
                {
                    Source = "ImageDefs",
                    Name = candidate,
                    Shader = "Mesh",
                    DiffuseTex = candidate,
                };
            }
        }

        return null;
    }

    private static float? LookupPlaceableScale(IReadOnlyList<JsonElement> rows, string meshName)
    {
        var meshLower = meshName.ToLowerInvariant();
        float? best = null;
        var bestLength = 0;

        foreach (var entry in rows)
        {
            var entryMesh = GetString(entry, "mesh");
            if (string.IsNullOrWhiteSpace(entryMesh))
            {
                continue;
            }

            var entryLower = entryMesh.ToLowerInvariant();
            if (meshLower == entryLower
                || meshLower.StartsWith(entryLower + "_", StringComparison.Ordinal)
                || meshLower.EndsWith("_" + entryLower, StringComparison.Ordinal)
                || meshLower.EndsWith(entryLower, StringComparison.Ordinal))
            {
                if (entryLower.Length <= bestLength)
                {
                    continue;
                }

                if (entry.TryGetProperty("scale", out var scale)
                    && scale.ValueKind == JsonValueKind.Array
                    && scale.GetArrayLength() > 0)
                {
                    best = scale[0].GetSingle();
                    bestLength = entryLower.Length;
                }
            }
        }

        return best;
    }

    private static int ScoreObjectMaterial(MaterialInfo material, string meshName)
    {
        var baseName = StripMeshVariantSuffix(meshName);
        var score = 0;

        if (!string.IsNullOrWhiteSpace(material.DiffuseTex))
        {
            score += 4;
            if (material.DiffuseTex.Equals(baseName, StringComparison.OrdinalIgnoreCase))
            {
                score += 4;
            }
            else if (material.DiffuseTex.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)
                || baseName.StartsWith(material.DiffuseTex, StringComparison.OrdinalIgnoreCase))
            {
                score += 2;
            }
        }

        if (!string.IsNullOrWhiteSpace(material.NormTex))
        {
            score += 2;
            if (!material.NormTex.Equals("UpNormal", StringComparison.OrdinalIgnoreCase)
                && !material.NormTex.Equals("FlatNormal", StringComparison.OrdinalIgnoreCase)
                && !material.NormTex.Equals("DefaultNormal", StringComparison.OrdinalIgnoreCase))
            {
                score += 2;
            }
        }

        if (!string.IsNullOrWhiteSpace(material.AttribTex))
        {
            score += 2;
        }

        if (!string.IsNullOrWhiteSpace(material.Shader))
        {
            score += 3;
        }

        return score;
    }

    private static string? GetFirstParameter(Dictionary<string, string> parameters, params string[] names)
    {
        foreach (var name in names)
        {
            if (parameters.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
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

    private static float GetFloat(JsonElement element, string propertyName, float defaultValue = 0.0f)
    {
        if (element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return defaultValue;
    }

    private static float[]? GetFloatArray(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value)
            || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var result = new List<float>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number)
            {
                return null;
            }

            result.Add(item.GetSingle());
        }

        return result.Count == 0 ? null : result.ToArray();
    }

    private static string StripMeshVariantSuffix(string meshName)
    {
        var name = VariantSuffixPattern.Replace(meshName, string.Empty);
        return TrailingIndexPattern.Replace(name, string.Empty);
    }

    private static string GetPackageName(string relativePath)
    {
        var normalized = SkyPath.NormalizeRelative(relativePath);
        var separator = normalized.IndexOf('/');
        return separator <= 0 ? string.Empty : normalized[..separator];
    }
}
