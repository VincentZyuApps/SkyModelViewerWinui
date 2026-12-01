using System.Text.Json;
using SkyModel.Core.Assets;
using SkyModel.Core.Models;
using SkyModel.Core.Resources;

namespace SkyModel.Viewer;

internal sealed record ClothRegion(string Outfit, string DiffuseTex, string MaskTex, int Channel, float MaxUvV)
{
    private static readonly ClothRegion[] Profiles = Load();
    private static ClothRegion[] Load()
    {
        using var stream = typeof(ClothRegion).Assembly.GetManifestResourceStream("SkyModel.Viewer.ClothRegions.json")
            ?? throw new InvalidOperationException("Missing cloth region catalog");
        return JsonSerializer.Deserialize<ClothRegion[]>(stream, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;
    }

    internal static ClothRegion? Find(MaterialInfo? material) => material is { Source: "OutfitDefs", Shader: "Avatar" }
        ? Array.Find(Profiles, p => p.Outfit == material.Name && p.DiffuseTex == material.DiffuseTex && p.MaskTex == material.MaskTex) : null;
}

internal sealed record BacklightMask(ClothRegion Profile, TextureData Texture)
{
    internal static async Task<BacklightMask?> TryLoadAsync(ISkyAssetSource source, SkyMaterialResolver resolver, string mesh, MaterialInfo? material)
    {
        if (ClothRegion.Find(material) is not { } profile) return null;
        try
        {
            var path = resolver.FindImage(mesh, profile.MaskTex, material!.PackageName).RelativePath;
            if (path is null) return null;
            var texture = await TextureData.LoadAsync(source.ReadAllBytes(path), Path.GetExtension(path), asData: true);
            return texture.Width == 32 && texture.Height == 32 ? new(profile, texture with { Linear = false }) : null;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Optional cloth region unavailable: mesh={mesh}; error={ex.Message}");
            return null;
        }
    }
}
