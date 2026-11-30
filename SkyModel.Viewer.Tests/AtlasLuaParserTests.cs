using SkyModel.Core.Icons;

namespace SkyModel.Viewer.Tests;

public sealed class AtlasLuaParserTests
{
    [Fact]
    public void ParsesFractionsAndPlainNumbers()
    {
        const string text =
            "resource \"ImageRegion\" \"UiTestIcon\" { image = \"UIPackedAtlas1\", uv = { 0, 1/2048, 0.5, 1 } }";

        var regions = AtlasLuaParser.Parse(text);

        var region = Assert.Single(regions).Value;
        Assert.Equal("UIPackedAtlas1", region.Atlas);
        Assert.Equal(0f, region.Uv[0]);
        Assert.Equal(1f / 2048f, region.Uv[1], 6);
        Assert.Equal(0.5f, region.Uv[2]);
        Assert.Equal(1f, region.Uv[3]);
    }

    [Fact]
    public void SkipsMalformedRows()
    {
        const string text =
            "resource \"ImageRegion\" \"UiTestIcon\" { image = \"UIPackedAtlas1\", uv = { 0, 1, 2 } }";

        Assert.Empty(AtlasLuaParser.Parse(text));
    }
}
