namespace SkyModel.Core.Assets;

public sealed record SkyAssetFile(
    string RelativePath,
    long Length,
    DateTimeOffset LastWriteTime,
    string DisplayPath);
