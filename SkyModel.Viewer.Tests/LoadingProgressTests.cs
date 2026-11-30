using SkyModel.Core;

namespace SkyModel.Viewer.Tests;

public sealed class LoadingProgressTests
{
    [Fact]
    public void OnlyReportsAPercentageWithARealPositiveTotal()
    {
        Assert.Equal((13, null, null), LoadingState.Values(new(LoadingStage.ScanFiles, 13)));
        Assert.Equal((0, null, null), LoadingState.Values(new(LoadingStage.IndexModels, 0, 0)));
        Assert.Equal((0, 8, 0), LoadingState.Values(new(LoadingStage.IndexModels, -3, 8)));
        Assert.Equal((8, 8, 100), LoadingState.Values(new(LoadingStage.IndexModels, 9, 8)));
        Assert.Equal((1, 8, 13), LoadingState.Values(new(LoadingStage.ScanMaterial, 1, 8)));
    }

    [Fact]
    public void DelaysFastOperationsAndRejectsStaleReportsAndEnds()
    {
        var state = new LoadingState();
        var first = state.Begin(new(LoadingStage.DetectClient), 1000);
        Assert.False(state.ShouldShow(1149));
        Assert.True(state.End(first));
        Assert.False(state.ShouldShow(1200));
        var second = state.Begin(new(LoadingStage.DetectClient), 1200);
        Assert.False(state.Report(first, new(LoadingStage.IndexModels), out _));
        Assert.False(state.End(first));
        Assert.True(state.Report(second, new(LoadingStage.OpenPaks, 0, 3), out var stageChanged));
        Assert.True(stageChanged);
        Assert.True(state.Report(second, new(LoadingStage.OpenPaks, 1, 3), out stageChanged));
        Assert.False(stageChanged);
        Assert.True(state.ShouldShow(1350));
        Assert.Equal(new LoadingProgress(LoadingStage.OpenPaks, 1, 3), state.Current);
    }
}
