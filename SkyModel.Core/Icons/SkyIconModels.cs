namespace SkyModel.Core.Icons;

public sealed record SkyAtlasRegion(string Atlas, float[] Uv);

public sealed record SkyOutfitEntry(string Name, string Icon, string Type, string Season, string Mesh);

public sealed record SkyIconImage(int Width, int Height, byte[] Rgba);

public sealed record SkyAtlasImage(int Width, int Height, byte[] Alpha);
