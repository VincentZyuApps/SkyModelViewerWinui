using System.Buffers.Binary;
using BCnEncoder.Decoder;
using BCnEncoder.Shared;

namespace SkyModel.Core.Icons;

public static class Bc4Atlas
{
    private static readonly byte[] KtxMagic =
    [
        0xab, 0x4b, 0x54, 0x58, 0x20, 0x31, 0x31, 0xbb, 0x0d, 0x0a, 0x1a, 0x0a,
    ];

    private static readonly float[] WarmTint = [255, 246, 216];

    public static SkyAtlasImage ParseKtx(byte[] data, bool allowBc7Mask = false)
    {
        if (data.Length < 68 || !data.AsSpan(0, KtxMagic.Length).SequenceEqual(KtxMagic))
        {
            throw new InvalidDataException("不是 KTX1 文件");
        }

        if (ReadUInt32(data, 12) != 0x04030201)
        {
            throw new InvalidDataException("不支持大端 KTX 文件");
        }

        var internalFormat = ReadUInt32(data, 28);
        var bc7 = allowBc7Mask && internalFormat is 0x8e8c or 0x8e8d;
        if (internalFormat != 0x8dbb && !bc7)
        {
            throw new InvalidDataException($"不支持的图标 atlas 格式 0x{internalFormat:x}");
        }

        var width = checked((int)ReadUInt32(data, 36));
        var height = checked((int)ReadUInt32(data, 40));
        var depth = ReadUInt32(data, 44);
        var arrays = ReadUInt32(data, 48);
        var faces = ReadUInt32(data, 52);
        if (width <= 0 || height <= 0 || depth != 0 || arrays != 0 || faces != 1)
        {
            throw new InvalidDataException("仅支持单层 2D 图标 atlas");
        }

        var keyValueBytes = checked((int)ReadUInt32(data, 60));
        var imageSizeOffset = 64 + keyValueBytes;
        if (imageSizeOffset < 0 || imageSizeOffset + 4 > data.Length)
        {
            throw new InvalidDataException("KTX 缺少 mip 数据");
        }

        var imageSize = checked((int)ReadUInt32(data, imageSizeOffset));
        var imageOffset = imageSizeOffset + 4;
        if (imageSize < 0 || imageOffset + imageSize > data.Length)
        {
            throw new InvalidDataException("KTX mip 数据越界");
        }

        if (bc7)
        {
            // YunMusic stores its monochrome coverage in RGB; its alpha is opaque.
            var expectedBytes = checked(((width + 3) / 4) * ((height + 3) / 4) * 16);
            if (imageSize != expectedBytes) throw new InvalidDataException("BC7 atlas mip size mismatch");
            var rgba = new BcDecoder().DecodeRaw(data.AsSpan(imageOffset, imageSize).ToArray(), width, height, CompressionFormat.Bc7);
            return new SkyAtlasImage(width, height, Array.ConvertAll(rgba, p => p.r));
        }

        return new SkyAtlasImage(
            width,
            height,
            DecodeAlpha(data.AsSpan(imageOffset, imageSize), width, height));
    }

    public static byte[] DecodeAlpha(ReadOnlySpan<byte> data, int width, int height)
    {
        var blocksX = (width + 3) / 4;
        var blocksY = (height + 3) / 4;
        var output = new byte[width * height];
        var offset = 0;

        for (var blockY = 0; blockY < blocksY; blockY++)
        {
            for (var blockX = 0; blockX < blocksX; blockX++)
            {
                if (offset + 8 > data.Length)
                {
                    throw new InvalidDataException("BC4 数据不完整");
                }

                var a0 = data[offset];
                var a1 = data[offset + 1];
                var values = Bc4Values(a0, a1);
                var low = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 2, 4));
                var high = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 6, 2));
                offset += 8;

                for (var pixelY = 0; pixelY < 4; pixelY++)
                {
                    var y = blockY * 4 + pixelY;
                    if (y >= height)
                    {
                        low = 0;
                        high = 0;
                        continue;
                    }

                    for (var pixelX = 0; pixelX < 4; pixelX++)
                    {
                        var index = (int)(low & 7);
                        low = (low >> 3) | ((uint)(high & 7) << 29);
                        high >>= 3;
                        var x = blockX * 4 + pixelX;
                        if (x < width)
                        {
                            output[y * width + x] = values[index];
                        }
                    }
                }
            }
        }

        return output;
    }

    public static SkyIconImage Crop(
        byte[] alpha,
        int atlasWidth,
        int atlasHeight,
        float[] uv,
        int size,
        float[]? tint = null)
    {
        size = Math.Clamp(size, 1, 512);
        var color = tint ?? WarmTint;
        var x0 = Math.Clamp(RoundToInt(uv[0] * atlasWidth), 0, atlasWidth - 1);
        var y0 = Math.Clamp(RoundToInt(uv[1] * atlasHeight), 0, atlasHeight - 1);
        var x1 = Math.Clamp(RoundToInt(uv[2] * atlasWidth), x0 + 1, atlasWidth);
        var y1 = Math.Clamp(RoundToInt(uv[3] * atlasHeight), y0 + 1, atlasHeight);
        var sourceWidth = x1 - x0;
        var sourceHeight = y1 - y0;
        var rgba = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            var sourceY = y0 + Math.Min(sourceHeight - 1, (int)Math.Floor(y / (float)size * sourceHeight));
            for (var x = 0; x < size; x++)
            {
                var sourceX = x0 + Math.Min(sourceWidth - 1, (int)Math.Floor(x / (float)size * sourceWidth));
                var target = (y * size + x) * 4;
                rgba[target] = (byte)color[0];
                rgba[target + 1] = (byte)color[1];
                rgba[target + 2] = (byte)color[2];
                rgba[target + 3] = alpha[sourceY * atlasWidth + sourceX];
            }
        }

        return new SkyIconImage(size, size, rgba);
    }

    private static byte[] Bc4Values(byte a0, byte a1)
    {
        if (a0 > a1)
        {
            return
            [
                a0,
                a1,
                (byte)((6 * a0 + a1) / 7),
                (byte)((5 * a0 + 2 * a1) / 7),
                (byte)((4 * a0 + 3 * a1) / 7),
                (byte)((3 * a0 + 4 * a1) / 7),
                (byte)((2 * a0 + 5 * a1) / 7),
                (byte)((a0 + 6 * a1) / 7),
            ];
        }

        return
        [
            a0,
            a1,
            (byte)((4 * a0 + a1) / 5),
            (byte)((3 * a0 + 2 * a1) / 5),
            (byte)((2 * a0 + 3 * a1) / 5),
            (byte)((a0 + 4 * a1) / 5),
            0,
            255,
        ];
    }

    private static int RoundToInt(float value)
    {
        return (int)MathF.Floor(value + 0.5f);
    }

    private static uint ReadUInt32(byte[] data, int offset)
    {
        if (offset < 0 || offset + 4 > data.Length)
        {
            throw new InvalidDataException("KTX 头部不完整");
        }

        return BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));
    }
}
