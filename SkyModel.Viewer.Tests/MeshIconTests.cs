using SkyModel.Core.Icons;
using SkyModel.Core.Models;

namespace SkyModel.Viewer.Tests;

public sealed class MeshIconTests
{
    [Fact]
    public void NormalizesVariantSuffixes()
    {
        Assert.Equal(
            "charskykid_body_ghost",
            SkyMeshIconIndex.NormalizeMeshName(
                "CharSkyKid_Body_Ghost_StripAnim_CompOcc_ZipPos.mesh"));
        Assert.Equal(
            "body_ap10overalls",
            SkyMeshIconIndex.NormalizeMeshName("Body_AP10Overalls_01.mesh"));
    }

    [Fact]
    public void FindsMeshEntryByOutfitMeshName()
    {
        var meshes = new List<MeshCatalogEntry>
        {
            new()
            {
                Name = "CharSkyKid_Body_Ghost_StripAnim_CompOcc_ZipPos",
                FullPath = "virtual",
                RelativePath = "initial/Data/Meshes/Bin/CharSkyKid_Body_Ghost_StripAnim_CompOcc_ZipPos.mesh",
                Category = "Character",
            },
            new()
            {
                Name = "AF_S27_CivilianTent_03",
                FullPath = "virtual",
                RelativePath = "initial/Data/Meshes/Bin/AF_S27_CivilianTent_03.mesh",
                Category = "Other",
            },
        };
        var outfit = new SkyOutfitEntry(
            "CharSkyKid_Body_Ghost",
            "UiOutfitBodyClassicDress",
            "body",
            string.Empty,
            "Body_Ghost");

        var found = SkyMeshIconIndex.FindMeshEntry(meshes, outfit);

        Assert.NotNull(found);
        Assert.Contains("CharSkyKid_Body_Ghost", found!.RelativePath);
    }
}
