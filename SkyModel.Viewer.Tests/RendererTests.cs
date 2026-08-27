namespace SkyModel.Viewer.Tests;

public sealed class RendererTests
{
    [Fact]
    public void HorizontalComparisonCoversEntireSurfaceWithoutOverlap()
    {
        var viewports = PreviewViewportLayout.Create(PreviewMode.CompareHorizontal, 100, 61);

        Assert.Equal(3, viewports.Length);
        Assert.Equal(
            [
                new PreviewViewport(PreviewMode.White, 0, 0, 33, 61),
                new PreviewViewport(PreviewMode.Color, 33, 0, 33, 61),
                new PreviewViewport(PreviewMode.Wire, 66, 0, 34, 61),
            ],
            viewports);
    }

    [Fact]
    public void VerticalComparisonCoversEntireSurfaceWithoutOverlap()
    {
        var viewports = PreviewViewportLayout.Create(PreviewMode.CompareVertical, 100, 61);

        Assert.Equal(3, viewports.Length);
        Assert.Equal(
            [
                new PreviewViewport(PreviewMode.White, 0, 0, 100, 20),
                new PreviewViewport(PreviewMode.Color, 0, 20, 100, 20),
                new PreviewViewport(PreviewMode.Wire, 0, 40, 100, 21),
            ],
            viewports);
    }
}
