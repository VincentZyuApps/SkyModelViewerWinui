using SkyModel.Core.Models;

namespace SkyModel.Viewer;

public sealed record MeshListItem(MeshCatalogEntry Entry)
{
    public string Name => Entry.Name;
    public string RelativePath => Entry.RelativePath;
}
