using SkyModel.Core.Clients;

namespace SkyModel.Core.Assets;

public static class SkyAssetSources
{
    public static ISkyAssetSource Open(string installRoot, SkyClientKind kind, Action<LoadingProgress>? progress = null)
    {
        return kind switch
        {
            SkyClientKind.Netease => new PakSkyAssetSource(
                installRoot,
                Path.Combine(installRoot, "pak"), progress),
            _ => new DiskSkyAssetSource(
                installRoot,
                Path.Combine(installRoot, "data", "assets"), progress),
        };
    }
}
