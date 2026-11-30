using SkyModel.Core.Assets;
using SkyModel.Core.Clients;

namespace SkyModel.Core.Models;

public sealed class ScanResult
{
    public required SkyClientKind ClientKind { get; init; }
    public required string InstallRoot { get; init; }
    public required string AssetsRoot { get; init; }
    public required ISkyAssetSource Source { get; init; }
    public required List<MeshCatalogEntry> Meshes { get; init; }
}
