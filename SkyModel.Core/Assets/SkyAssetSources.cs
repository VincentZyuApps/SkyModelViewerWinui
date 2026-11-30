using SkyModel.Core.Clients;

namespace SkyModel.Core.Assets;

public static class SkyAssetSources
{
    public static ISkyAssetSource Open(string installRoot, SkyClientKind kind)
    {
        return kind switch
        {
            SkyClientKind.Netease => new PakSkyAssetSource(
                installRoot,
                Path.Combine(installRoot, "pak")),
            _ => new DiskSkyAssetSource(
                installRoot,
                Path.Combine(installRoot, "data", "assets")),
        };
    }
}
