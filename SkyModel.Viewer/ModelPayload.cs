using System.Numerics;
using SkyModel.Core.Models;
using static SkyModel.Viewer.ViewerLocale;

namespace SkyModel.Viewer;

[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
internal readonly record struct PreviewVertex(Vector3 Position, Vector3 Normal, Vector2 Uv);

internal sealed record ModelPayload(
    string Name,
    string SourcePath,
    float Scale,
    int MeshVersion,
    bool IsAnimated,
    int UvCount,
    PreviewVertex[] Vertices,
    uint[] Indices,
    Vector3 Center,
    float Radius,
    Vector4 ClothField,
    MaterialInfo? Material,
    string? TexturePath,
    TextureData? Texture,
    Message? TextureError,
    int DroppedTriangles)
{
    public int TriangleCount => Indices.Length / 3;
    public BacklightMask? BacklightMask { get; init; }
}

internal static class ModelPayloadFactory
{
    public static ModelPayload Create(
        MeshData mesh,
        float scale,
        MaterialInfo? material,
        string? texturePath,
        TextureData? texture,
        Message? textureError)
    {
        var positions = mesh.Vertices
            .Select(vertex => new Vector3(-vertex.X * scale, vertex.Y * scale, -vertex.Z * scale))
            .ToArray();
        var normals = new Vector3[positions.Length];
        var indices = new List<uint>(mesh.Indices.Count * 3);
        var dropped = 0;

        foreach (var triangle in mesh.Indices)
        {
            if ((uint)triangle.A >= positions.Length
                || (uint)triangle.B >= positions.Length
                || (uint)triangle.C >= positions.Length)
            {
                dropped++;
                continue;
            }

            var faceNormal = Vector3.Cross(
                positions[triangle.B] - positions[triangle.A],
                positions[triangle.C] - positions[triangle.A]);
            if (faceNormal.LengthSquared() > 1e-12f)
            {
                normals[triangle.A] += faceNormal;
                normals[triangle.B] += faceNormal;
                normals[triangle.C] += faceNormal;
            }

            indices.Add((uint)triangle.A);
            indices.Add((uint)triangle.B);
            indices.Add((uint)triangle.C);
        }

        if (positions.Length == 0)
        {
            throw new InvalidDataException("Mesh contains no vertices.");
        }

        var minimum = positions[0];
        var maximum = positions[0];
        var vertices = new PreviewVertex[positions.Length];
        for (var index = 0; index < positions.Length; index++)
        {
            minimum = Vector3.Min(minimum, positions[index]);
            maximum = Vector3.Max(maximum, positions[index]);
            var normal = normals[index].LengthSquared() > 1e-12f
                ? Vector3.Normalize(normals[index])
                : Vector3.UnitY;
            var uv = index < mesh.Uv0.Count
                ? new Vector2(mesh.Uv0[index].U, mesh.Uv0[index].V)
                : Vector2.Zero;
            vertices[index] = new PreviewVertex(positions[index], normal, uv);
        }

        var center = (minimum + maximum) * 0.5f;
        var radius = Math.Max(positions.Max(position => Vector3.Distance(position, center)), 0.0001f);
        // Same object-space light field as WebUI; independent of camera zoom and mesh unit scale.
        var halfWidth = (maximum.X - minimum.X) * 0.5f;
        var fieldCenter = center - Vector3.UnitY * ((maximum.Y - minimum.Y) * 0.025f);
        var clothField = new Vector4(fieldCenter, 1f / (halfWidth > 1e-6f ? halfWidth : radius));

        return new ModelPayload(
            mesh.Name,
            mesh.SourcePath,
            scale,
            mesh.Version,
            mesh.IsAnimated,
            mesh.Uv0.Count,
            vertices,
            indices.ToArray(),
            center,
            radius,
            clothField,
            material,
            texturePath,
            texture,
            textureError,
            dropped);
    }
}
