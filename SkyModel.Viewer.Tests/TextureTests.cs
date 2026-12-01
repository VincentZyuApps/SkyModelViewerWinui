using System.Buffers.Binary;

namespace SkyModel.Viewer.Tests;

public sealed class TextureTests
{
    [Fact]
    public void ReadsBc7SrgbMetadataAndMip()
    {
        var bytes = CreateKtx(0x8E8D, "KTXorientation\0S=r,T=d\0", 16);

        var texture = KtxTextureReader.Read(bytes);

        Assert.Equal(TextureEncoding.Bc7, texture.Encoding);
        Assert.True(texture.IsSrgb);
        Assert.True(texture.FlipV);
        Assert.Equal(4, texture.Width);
        Assert.Equal(4, texture.Height);
        var mip = Assert.Single(texture.Mips);
        Assert.Equal(16, mip.RowPitch);
        Assert.Equal(16, mip.Data.Length);
    }

    [Theory]
    [InlineData(0x8E8C, false)]
    [InlineData(0x8E8D, true)]
    public void DistinguishesLinearAndSrgbBc7(uint internalFormat, bool expectedSrgb)
    {
        var texture = KtxTextureReader.Read(CreateKtx(internalFormat, null, 16));

        Assert.Equal(expectedSrgb, texture.IsSrgb);
    }

    [Fact]
    public void RejectsTruncatedMipData()
    {
        var bytes = CreateKtx(0x8E8D, null, 8);

        Assert.Throws<InvalidDataException>(() => KtxTextureReader.Read(bytes));
    }

    internal static byte[] CreateKtx(uint internalFormat, string? metadata, int imageSize, uint side = 4)
    {
        var metadataPayload = metadata is null ? [] : System.Text.Encoding.UTF8.GetBytes(metadata);
        var metadataLength = metadata is null ? 0 : 4 + Align4(metadataPayload.Length);
        var bytes = new byte[64 + metadataLength + 4 + imageSize];
        byte[] identifier =
        [
            0xAB, 0x4B, 0x54, 0x58, 0x20, 0x31, 0x31, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A,
        ];
        identifier.CopyTo(bytes, 0);
        Write(bytes, 12, 0x04030201);
        Write(bytes, 28, internalFormat);
        Write(bytes, 32, 0x1908);
        Write(bytes, 36, side);
        Write(bytes, 40, side);
        Write(bytes, 52, 1);
        Write(bytes, 56, 1);
        Write(bytes, 60, (uint)metadataLength);

        var imageOffset = 64;
        if (metadata is not null)
        {
            Write(bytes, imageOffset, (uint)metadataPayload.Length);
            metadataPayload.CopyTo(bytes, imageOffset + 4);
            imageOffset += metadataLength;
        }
        Write(bytes, imageOffset, (uint)imageSize);
        return bytes;
    }

    private static int Align4(int value) => (value + 3) & ~3;

    private static void Write(byte[] bytes, int offset, uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset, 4), value);
}
