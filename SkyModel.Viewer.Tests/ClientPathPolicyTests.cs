using SkyModel.Core.Clients;

namespace SkyModel.Viewer.Tests;

public sealed class ClientPathPolicyTests
{
    [Fact]
    public void KeysAndParsingAreStable()
    {
        Assert.Equal("steam", SavedClients.Key(SkyClientKind.Steam));
        Assert.Equal("netease", SavedClients.Key(SkyClientKind.Netease));
        Assert.Equal(SkyClientKind.Steam, SavedClients.Parse("steam"));
        Assert.Equal(SkyClientKind.Netease, SavedClients.Parse("Netease"));
        Assert.Null(SavedClients.Parse("unknown"));
    }

    [Fact]
    public void PrefersLastValidClient()
    {
        var (steam, netease, cleanup) = CreateRoots();
        try
        {
            var settings = new ViewerSettings
            {
                SteamInstallPath = steam,
                NeteaseInstallPath = netease,
                LastClient = "netease",
            };

            Assert.Equal(SkyClientKind.Netease, SavedClients.PickAutoLoad(settings, true));
        }
        finally
        {
            cleanup();
        }
    }

    [Fact]
    public void AutoLoadsSingleSavedClient()
    {
        var (steam, netease, cleanup) = CreateRoots();
        try
        {
            var settings = new ViewerSettings
            {
                SteamInstallPath = steam,
            };

            Assert.Equal(SkyClientKind.Steam, SavedClients.PickAutoLoad(settings, true));
            settings.SteamInstallPath = null;
            settings.NeteaseInstallPath = netease;
            Assert.Equal(SkyClientKind.Netease, SavedClients.PickAutoLoad(settings, true));
        }
        finally
        {
            cleanup();
        }
    }

    [Fact]
    public void DoesNotGuessWhenBothExistWithoutLastClient()
    {
        var (steam, netease, cleanup) = CreateRoots();
        try
        {
            var settings = new ViewerSettings
            {
                SteamInstallPath = steam,
                NeteaseInstallPath = netease,
            };

            Assert.Null(SavedClients.PickAutoLoad(settings, true));
            Assert.Null(SavedClients.PickAutoLoad(settings, false));
        }
        finally
        {
            cleanup();
        }
    }

    private static (string Steam, string Netease, Action Cleanup) CreateRoots()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "sky-model-tests",
            Guid.NewGuid().ToString("N"));
        var steam = Path.Combine(root, "steam");
        var netease = Path.Combine(root, "netease");
        Directory.CreateDirectory(Path.Combine(steam, "data", "assets", "initial", "Data"));
        File.WriteAllBytes(Path.Combine(steam, "Sky.exe"), []);
        Directory.CreateDirectory(Path.Combine(netease, "pak"));
        File.WriteAllBytes(Path.Combine(netease, "Sky.exe"), []);
        File.WriteAllBytes(Path.Combine(netease, "pak", "initial.pak"), []);
        File.WriteAllBytes(Path.Combine(netease, "pak", "meshes.pak"), []);
        return (steam, netease, () => Directory.Delete(root, true));
    }
}
