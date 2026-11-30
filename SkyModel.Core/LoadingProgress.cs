namespace SkyModel.Core;

public enum LoadingStage
{
    DetectClient,
    ScanFiles,
    OpenPaks,
    ScanPak,
    IndexModels,
    UpdateList,
    ReadMesh,
    ParseMesh,
    FindMaterial,
    ScanMaterial,
    ReadTexture,
    ProcessTexture,
    PreparePreview,
    ReadOutfits,
    ParseAtlas,
    MatchIcons,
}

public readonly record struct LoadingProgress(LoadingStage Stage, int? Done = null, int? Total = null, string? Item = null);
