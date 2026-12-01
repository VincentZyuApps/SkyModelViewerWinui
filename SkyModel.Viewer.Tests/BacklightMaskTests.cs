using SkyModel.Core.Assets;
using SkyModel.Core.Models;
using SkyModel.Core.Resources;

namespace SkyModel.Viewer.Tests;

public sealed class BacklightMaskTests
{
    [Theory]
    [InlineData("CharSkyKid_Body_IvoryOveralls", "CharRampEvents", "Mask_General", 1)]
    [InlineData("CharSkyKid_Body_DarkRainbow", "CharRampRainbow", "Mask_General", 0)]
    [InlineData("CharSkyKid_Body_Rainbow_01", "CharRampRainbow", "Mask_General", 2)]
    [InlineData("Unknown", "CharRampEvents", "Mask_General", -1)]
    [InlineData("CharSkyKid_Body_IvoryOveralls", "Other", "Mask_General", -1)]
    [InlineData("CharSkyKid_Body_IvoryOveralls", "CharRampEvents", "", -1)]
    public void SameMaskDoesNotImplySameThinRegion(string outfit, string diffuse, string mask, int slot)
    {
        var material = new MaterialInfo { Source = "OutfitDefs", Shader = "Avatar", Name = outfit, DiffuseTex = diffuse, MaskTex = mask };
        Assert.Equal(slot, ClothRegion.Find(material)?.Channel ?? -1);
        Assert.Null(ClothRegion.Find(null));
    }

    [Fact]
    public async Task ReadsTheOptionalMaskAsLinearDataAndKeepsDiffuseWhenMaskIsUnavailable()
    {
        var root = Directory.CreateTempSubdirectory("sky-cloth-region-");
        try
        {
            var resources = root.CreateSubdirectory("initial/Data/Resources").FullName;
            var images = root.CreateSubdirectory("images/Data/Images/Bin/BC/masks").FullName;
            File.WriteAllText(Path.Combine(resources, "OutfitDefs.json"), """[{"name":"CharSkyKid_Body_IvoryOveralls","mesh":"Body_IvoryOveralls","shader":"Avatar","diffuseTex":"CharRampEvents","maskTex":"Mask_General"}]""");
            File.WriteAllText(Path.Combine(resources, "ImageDefs.lua"), """resourcedef "Image" "Mask_General" { source = "masks/labels.png" }""");
            File.WriteAllBytes(Path.Combine(images, "..", "CharRampEvents.ktx"), TextureTests.CreateKtx(0x8E8D, null, 16));
            var path = Path.Combine(images, "labels.ktx");
            File.WriteAllBytes(path, TextureTests.CreateKtx(0x8E8D, null, 1024, 32));
            using var source = new DiskSkyAssetSource(root.FullName, root.FullName);
            using var resolver = new SkyMaterialResolver(source);
            const string mesh = "initial/Data/Meshes/Bin/Body_IvoryOveralls.mesh";
            var diffuse = resolver.ResolveTexture(mesh);
            Assert.NotNull(diffuse.RelativePath);
            var mask = await BacklightMask.TryLoadAsync(source, resolver, mesh, diffuse.Material);
            Assert.NotNull(mask);
            Assert.False(mask.Texture.IsSrgb);
            Assert.False(mask.Texture.Linear);
            Assert.Equal(0.25f, mask.Profile.MaxUvV);
            File.WriteAllBytes(path, TextureTests.CreateKtx(0x8E8D, null, 16)); // other layout
            Assert.Null(await BacklightMask.TryLoadAsync(source, resolver, mesh, diffuse.Material));
            File.WriteAllBytes(path, []); // corrupt
            Assert.Null(await BacklightMask.TryLoadAsync(source, resolver, mesh, diffuse.Material));
            File.Delete(path);
            Assert.Null(await BacklightMask.TryLoadAsync(source, resolver, mesh, diffuse.Material));
            Assert.Equal(diffuse.RelativePath, resolver.ResolveTexture(mesh).RelativePath);
        }
        finally { root.Delete(true); }
    }
}
