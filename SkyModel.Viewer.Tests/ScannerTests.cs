using SkyModel.Core.Clients;
using SkyModel.Core.Indexing;

namespace SkyModel.Viewer.Tests;

public sealed class ScannerTests
{
    [Fact]
    public void DetectsNeteaseBeforeEmptySteamAssets()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllBytes(Path.Combine(root, "Sky.exe"), []);
            Directory.CreateDirectory(Path.Combine(root, "data", "assets"));
            Directory.CreateDirectory(Path.Combine(root, "pak"));
            File.WriteAllBytes(Path.Combine(root, "pak", "initial.pak"), []);
            File.WriteAllBytes(Path.Combine(root, "pak", "meshes.pak"), []);

            Assert.Equal(SkyClientKind.Netease, SkyInstallScanner.DetectClient(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void DetectsSteamFromPackageData()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllBytes(Path.Combine(root, "Sky.exe"), []);
            Directory.CreateDirectory(Path.Combine(root, "data", "assets", "initial", "Data"));

            Assert.Equal(SkyClientKind.Steam, SkyInstallScanner.DetectClient(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void RejectsSkyExecutableWithoutAssets()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllBytes(Path.Combine(root, "Sky.exe"), []);

            Assert.Null(SkyInstallScanner.DetectClient(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string CreateRoot()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "sky-model-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
