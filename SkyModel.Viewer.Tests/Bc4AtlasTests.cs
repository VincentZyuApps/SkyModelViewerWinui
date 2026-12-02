using System.Buffers.Binary;
using SkyModel.Core.Icons;

namespace SkyModel.Viewer.Tests;

public sealed class Bc4AtlasTests
{
    [Fact]
    public void YunMusicBc7ReadsGrayscaleCoverageNotOpaqueAlpha()
    {
        var ktx = TextureTests.CreateKtx(0x8E8C, null, 16);
        // Mode 6: RGB endpoints 0, alpha endpoints 127, both endpoint p-bits 0.
        var block = ktx.AsSpan(ktx.Length - 16);
        block.Clear();
        block[0] = 0x40;
        for (int bit = 49; bit < 63; bit++) block[bit / 8] |= (byte)(1 << (bit % 8));
        Assert.Throws<InvalidDataException>(() => Bc4Atlas.ParseKtx(ktx));
        var atlas = Bc4Atlas.ParseKtx(ktx, allowBc7Mask: true);
        Assert.All(atlas.Alpha, a => Assert.Equal(0, a));
    }

    [Fact]
    public void DecodesSingleBlock()
    {
        var data = new byte[]
        {
            255, 0,
            0, 0, 0, 0,
            0, 0,
        };

        var alpha = Bc4Atlas.DecodeAlpha(data, 4, 4);

        Assert.Equal(16, alpha.Length);
        Assert.All(alpha, value => Assert.Equal(255, value));
    }

    [Fact]
    public void CropsAndTintsAtlas()
    {
        var alpha = Enumerable.Repeat((byte)128, 4 * 4).ToArray();

        var image = Bc4Atlas.Crop(alpha, 4, 4, [0f, 0f, 1f, 1f], 2);

        Assert.Equal(2, image.Width);
        Assert.Equal(2, image.Height);
        Assert.Equal(255, image.Rgba[0]);
        Assert.Equal(246, image.Rgba[1]);
        Assert.Equal(216, image.Rgba[2]);
        Assert.Equal(128, image.Rgba[3]);
    }

    [Fact]
    public void ParsesBc4Ktx()
    {
        var ktx = CreateKtx();

        var atlas = Bc4Atlas.ParseKtx(ktx);

        Assert.Equal(4, atlas.Width);
        Assert.Equal(4, atlas.Height);
        Assert.Equal(16, atlas.Alpha.Length);
    }

    [Fact]
    public void RejectsUnsupportedKtxFormat()
    {
        var ktx = CreateKtx(internalFormat: 0x83f3);

        Assert.Throws<InvalidDataException>(() => Bc4Atlas.ParseKtx(ktx));
    }

    private static byte[] CreateKtx(uint internalFormat = 0x8dbb)
    {
        var bytes = new byte[64 + 4 + 8];
        byte[] magic =
        [
            0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a,
        ];
        magic.CopyTo(bytes, 0);
        Write(bytes, 12, 0x04030201);
        Write(bytes, 28, internalFormat);
        Write(bytes, 36, 4);
        Write(bytes, 40, 4);
        Write(bytes, 44, 0);
        Write(bytes, 48, 0);
        Write(bytes, 52, 1);
        Write(bytes, 56, 1);
        Write(bytes, 60, 0);
        Write(bytes, 64, 8);
        bytes[68] = 255;
        bytes[69] = 0;
        return bytes;
    }

    private static void Write(byte[] bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, 4), value);
    }
}
