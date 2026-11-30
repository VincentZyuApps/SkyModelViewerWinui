using SkyModel.Core.Clients;

namespace SkyModel.Core.Assets;

public interface ISkyAssetSource : IDisposable
{
    SkyClientKind Kind { get; }

    string InstallRoot { get; }

    string DisplayName { get; }

    IReadOnlyList<SkyAssetFile> Files { get; }

    bool TryGetFile(string relativePath, out SkyAssetFile file);

    byte[] ReadAllBytes(string relativePath);

    string ReadAllText(string relativePath);
}
