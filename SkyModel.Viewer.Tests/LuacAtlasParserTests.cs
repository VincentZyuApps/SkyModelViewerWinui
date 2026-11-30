using SkyModel.Core.Icons;

namespace SkyModel.Viewer.Tests;

public sealed class LuacAtlasParserTests
{
    [Fact]
    public void ParsesBothAtlasEncodingsFromFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "minimal.luac");
        var regions = LuacAtlasParser.Parse(File.ReadAllBytes(path));

        Assert.Equal(2, regions.Count);
        var first = regions["UiTestIconA"];
        Assert.Equal("UIPackedAtlas1", first.Atlas);
        Assert.Equal(new float[] { 0f, 0f, 0.5f, 0.5f }, first.Uv);
        var second = regions["UiTestIconB"];
        Assert.Equal("UIPackedAtlas2", second.Atlas);
        Assert.Equal(new float[] { 0f, 0f, 1f, 1f }, second.Uv);
    }

    [Fact]
    public void RejectsNonLuaInput()
    {
        Assert.Throws<InvalidDataException>(() =>
            LuacAtlasParser.Parse([0, 1, 2, 3, 4, 5]));
    }
}
