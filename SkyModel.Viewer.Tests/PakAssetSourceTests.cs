using System.IO.Compression;
using SkyModel.Core;
using SkyModel.Core.Assets;
using SkyModel.Core.Clients;

namespace SkyModel.Viewer.Tests;

public sealed class PakAssetSourceTests
{
    [Fact]
    public void MapsEntriesAndPrefersInitialPak()
    {
        var root = CreateTempDirectory();
        try
        {
            CreatePak(Path.Combine(root, "initial.pak"), new Dictionary<string, string>
            {
                ["Data/Resources/OutfitDefs.json"] = "initial",
                ["Data/Meshes/Bin/Foo.mesh"] = "mesh",
                ["Other/skip.txt"] = "skip",
            });
            CreatePak(Path.Combine(root, "images.pak"), new Dictionary<string, string>
            {
                ["Data/Images/Bin/BC/Atlas.ktx"] = "atlas",
            });
            CreatePak(Path.Combine(root, "meshes.pak"), new Dictionary<string, string>
            {
                ["Data/Resources/OutfitDefs.json"] = "meshes",
                ["Data/Meshes/Bin/Bar.mesh"] = "bar",
            });

            var ticks = new List<LoadingProgress>();
            using var source = new PakSkyAssetSource(root, root, ticks.Add);

            Assert.Contains(new LoadingProgress(LoadingStage.OpenPaks, 3, 3), ticks);
            Assert.Contains(new LoadingProgress(LoadingStage.ScanPak, 3, 3, "initial.pak"), ticks);
            Assert.Contains(new LoadingProgress(LoadingStage.ScanPak, 2, 2, "meshes.pak"), ticks);

            Assert.Equal(SkyClientKind.Netease, source.Kind);
            Assert.True(source.TryGetFile("initial/Data/Meshes/Bin/Foo.mesh", out var foo));
            Assert.Equal(4, foo.Length);
            Assert.Equal("mesh", source.ReadAllText("initial/Data/Meshes/Bin/Foo.mesh"));
            Assert.Equal("initial", source.ReadAllText("initial/Data/Resources/OutfitDefs.json"));
            Assert.False(source.TryGetFile("initial/Other/skip.txt", out _));
            Assert.Contains(source.Files, file => file.RelativePath == "initial/Data/Images/Bin/BC/Atlas.ktx");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task CombinesSparseNeteaseDefinitionsAndResolvesRegionalMaterialAndIcon()
    {
        var root = CreateTempDirectory();
        try
        {
            CreatePak(Path.Combine(root, "initial.pak"), new Dictionary<string, string>
            {
                ["Data/Resources/OutfitDefs.json"] = """[{"name":"shared","mesh":"Shared","icon":"UiTestIconB","diffuseTex":"Common"}]""",
                ["Data/Resources/OutfitDefs_Netease.json"] = """[{"name":"shared","diffuseTex":"Regional"},{"name":"CharSkyKid_Wing_CapeMC","mesh":"Wing_CapeMC","icon":"UITestIconA","diffuseTex":"CharRampS21Deer"}]""",
                ["Data/Images/Bin/BC/CharRampS21Deer.ktx"] = "present",
            });
            CreatePak(Path.Combine(root, "meshes.pak"), new Dictionary<string, string>());
            using (var pak = ZipFile.Open(Path.Combine(root, "initial.pak"), ZipArchiveMode.Update))
                pak.CreateEntryFromFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal.luac"), "Data/Resources/UIPackedAtlasNetease.lua.luac");
            using var source = new PakSkyAssetSource(root, root);
            using var resolver = new SkyModel.Core.Resources.SkyMaterialResolver(source);
            Assert.Equal("Regional", resolver.ResolveMaterial("Shared_CompOcc.mesh")?.DiffuseTex);
            var cape = resolver.ResolveTexture("initial/Data/Meshes/Bin/Wing_CapeMC_CompOcc.mesh");
            Assert.EndsWith("/CharRampS21Deer.ktx", cape.RelativePath);
            Assert.False(cape.DefaultDiffuseFlip(source.Kind));
            Assert.True(cape.DefaultDiffuseFlip(SkyClientKind.Steam));
            var icons = await SkyModel.Core.Icons.SkyIconLibrary.LoadAsync(source);
            Assert.Equal(2, icons.Entries.Count);
            Assert.True(new SkyModel.Core.Icons.SkyMeshIconIndex(icons).Supports("Wing_CapeMC_CompOcc.mesh"));
            Assert.True(icons.Supports("UiTestIconB"));
            Assert.False(KtxTextureReader.Read(TextureTests.CreateKtx(0x8E8D, null, 16), false).FlipV);
            Assert.True(KtxTextureReader.Read(TextureTests.CreateKtx(0x8E8D, "KTXorientation\0S=r,T=d\0", 16), false).FlipV);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void RequiresInitialAndMeshesPak()
    {
        var root = CreateTempDirectory();
        try
        {
            CreatePak(Path.Combine(root, "initial.pak"), new Dictionary<string, string>
            {
                ["Data/Resources/OutfitDefs.json"] = "[]",
            });

            Assert.Throws<FileNotFoundException>(() => new PakSkyAssetSource(root, root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "sky-model-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void CreatePak(string path, IReadOnlyDictionary<string, string> entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var pair in entries)
        {
            var entry = archive.CreateEntry(pair.Key);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(pair.Value);
        }
    }
}
