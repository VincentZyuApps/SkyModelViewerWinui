using System.Numerics;

namespace SkyModel.Viewer.Tests;

public sealed class PreviewViewTests
{
    [Fact]
    public void DefaultsAndOriginalProportionsScaleAboutTheModelCenter()
    {
        Assert.Equal(new PreviewProportions(112, 105), PreviewView.Default);
        Assert.Equal(new PreviewProportions(100, 100), PreviewView.Original);
        var center = new Vector3(3, -4, 6);
        var scale = new PreviewProportions(150, 50);
        var transform = scale.ModelTransform(center);
        Assert.Equal(center, Vector3.Transform(center, transform));
        Assert.Equal(center + new Vector3(3, 2, 1), Vector3.Transform(center + new Vector3(2), transform));
        Assert.Equal(Matrix4x4.Identity, PreviewView.Original.ModelTransform(center));
        Assert.Equal(Vector3.One, scale.Scale * scale.InverseScale);
        Assert.Equal(3, scale.FitRadius(2));
        Assert.Equal(2, new PreviewProportions(50, 50).FitRadius(2));
    }

    [Theory]
    [InlineData(12, 50)]
    [InlineData(151, 150)]
    [InlineData(110.5, 111)]
    [InlineData(double.NaN, 112)]
    public void ClampsAndRoundsProportions(double input, int expected) => Assert.Equal(expected, PreviewView.ClampPercent(input, 112));

    [Theory]
    [InlineData("front", 0, 0, 1)]
    [InlineData("back", 0, 0, -1)]
    [InlineData("left", -1, 0, 0)]
    [InlineData("right", 1, 0, 0)]
    [InlineData("top", 0, 1, 0)]
    [InlineData("bottom", 0, -1, 0)]
    public void SixDirectionsUseTheModelAxesWithStablePoles(string view, int x, int y, int z)
    {
        var (yaw, pitch) = PreviewView.Angles(view);
        var cameraDirection = PreviewView.CameraDirection(yaw, pitch);
        Assert.True(Vector3.Distance(new Vector3(x, y, z), cameraDirection) < 0.0011f);
        if (y != 0) Assert.InRange(cameraDirection.Z * y, 0.0009f, 0.0011f);
        var matrix = PreviewView.ViewProjection(new Vector3(1, 4, -2), cameraDirection, 1, 1, 1, 260, 540);
        Assert.True(float.IsFinite(matrix.GetDeterminant()));
    }

    [Theory]
    [InlineData((int)PreviewMode.White, 1200, 510)]
    [InlineData((int)PreviewMode.Color, 240, 590)]
    [InlineData((int)PreviewMode.CompareHorizontal, 1201, 540)]
    [InlineData((int)PreviewMode.CompareHorizontal, 901, 540)] // Docked settings sidebar.
    [InlineData((int)PreviewMode.CompareVertical, 940, 511)]
    public void EqualModelAxesOccupyEqualPixelLengthsInEachViewport(int mode, int width, int height)
    {
        var center = new Vector3(8, 3, 6);
        foreach (var viewport in PreviewViewportLayout.Create((PreviewMode)mode, (uint)width, (uint)height))
        {
            var matrix = PreviewView.Original.ModelTransform(center) * PreviewView.ViewProjection(
                center, Vector3.UnitZ, 2, 2, 1, viewport.Width, viewport.Height);
            Vector2 Project(Vector3 point)
            {
                var clip = Vector4.Transform(new Vector4(point, 1f), matrix);
                return new Vector2(viewport.Width * clip.X, viewport.Height * clip.Y) / (2f * clip.W);
            }
            var x = Vector2.Distance(Project(center - Vector3.UnitX), Project(center + Vector3.UnitX));
            var y = Vector2.Distance(Project(center - Vector3.UnitY), Project(center + Vector3.UnitY));
            Assert.InRange(x / y, 0.99999f, 1.00001f);
        }
    }
}
