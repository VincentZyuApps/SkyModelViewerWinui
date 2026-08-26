using SkyModel.Core.Models;

namespace SkyModel.Viewer.Tests;

public sealed class PayloadTests
{
    [Fact]
    public void CreatesCompleteIndexedMeshAndDropsOnlyInvalidTriangles()
    {
        var mesh = new MeshData
        {
            Name = "quad",
            SourcePath = @"D:\assets\quad.mesh",
            Vertices = [(0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0)],
            PackedVertexAttrs = [],
            Uv0 = [(0, 0), (1, 0), (1, 1), (0, 1)],
            Indices = [(0, 1, 2), (0, 2, 3), (0, 3, 99)],
            BoneWeights = [],
            EmbeddedSkeleton = null,
            Version = 1,
            IsAnimated = false,
        };

        var payload = ModelPayloadFactory.Create(mesh, 2f, null, null, null, "no texture");

        Assert.Equal(4, payload.Vertices.Length);
        Assert.Equal<uint>([0, 1, 2, 0, 2, 3], payload.Indices);
        Assert.Equal(2, payload.TriangleCount);
        Assert.Equal(1, payload.DroppedTriangles);
        Assert.Equal(2f, payload.Scale);
        Assert.All(payload.Vertices, vertex => Assert.True(float.IsFinite(vertex.Normal.LengthSquared())));
        Assert.True(payload.Radius > 0f);
    }
}
