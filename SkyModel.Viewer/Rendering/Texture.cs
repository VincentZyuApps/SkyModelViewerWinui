using System.Buffers.Binary;
using System.Text;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace SkyModel.Viewer;

internal enum TextureEncoding
{
    Rgba8,
    Bc1,
    Bc3,
    Bc4,
    Bc7,
}

internal sealed record TextureMip(int Width, int Height, int RowPitch, byte[] Data);

internal sealed record TextureData(
    int Width,
    int Height,
    TextureEncoding Encoding,
    bool IsSrgb,
    bool FlipV,
    bool Repeat,
    bool Linear,
    IReadOnlyList<TextureMip> Mips)
{
    public string DisplayFormat => $"{Encoding.ToString().ToUpperInvariant()}{(IsSrgb ? " sRGB" : string.Empty)}";

    public static async Task<TextureData> LoadAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        return await LoadAsync(bytes, Path.GetExtension(path));
    }

    public static async Task<TextureData> LoadAsync(byte[] bytes, string extension, bool asData = false, bool defaultFlip = true)
    {
        var texture = extension.Equals(".ktx", StringComparison.OrdinalIgnoreCase)
            ? await Task.Run(() => KtxTextureReader.Read(bytes, defaultFlip)) : await DecodeBitmapAsync(bytes, asData);
        return asData ? texture with { IsSrgb = false } : texture;
    }

    private static async Task<TextureData> DecodeBitmapAsync(byte[] bytes, bool asData)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var pixels = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Rgba8,
            BitmapAlphaMode.Straight,
            new BitmapTransform(),
            ExifOrientationMode.RespectExifOrientation,
            asData ? ColorManagementMode.DoNotColorManage : ColorManagementMode.ColorManageToSRgb);
        var width = checked((int)decoder.PixelWidth);
        var height = checked((int)decoder.PixelHeight);
        return new TextureData(
            width,
            height,
            TextureEncoding.Rgba8,
            true,
            true,
            true,
            true,
            [new TextureMip(width, height, checked(width * 4), pixels.DetachPixelData())]);
    }
}

internal static class KtxTextureReader
{
    private static readonly byte[] Identifier =
    [
        0xAB, 0x4B, 0x54, 0x58, 0x20, 0x31, 0x31, 0xBB, 0x0D, 0x0A, 0x1A, 0x0A,
    ];

    public static TextureData Read(ReadOnlySpan<byte> bytes, bool defaultFlip = true)
    {
        if (bytes.Length < 68 || !bytes[..Identifier.Length].SequenceEqual(Identifier))
        {
            throw new InvalidDataException("Invalid KTX1 file.");
        }

        if (ReadUInt32(bytes, 12) != 0x04030201)
        {
            throw new InvalidDataException("Big-endian KTX files are not supported.");
        }

        var glType = ReadUInt32(bytes, 16);
        var glFormat = ReadUInt32(bytes, 24);
        var internalFormat = ReadUInt32(bytes, 28);
        var width = checked((int)ReadUInt32(bytes, 36));
        var height = checked((int)ReadUInt32(bytes, 40));
        var depth = ReadUInt32(bytes, 44);
        var arrays = ReadUInt32(bytes, 48);
        var faces = ReadUInt32(bytes, 52);
        var mipCount = Math.Max(1, checked((int)ReadUInt32(bytes, 56)));
        var keyValueBytes = checked((int)ReadUInt32(bytes, 60));
        if (width <= 0 || height <= 0 || depth != 0 || arrays != 0 || faces != 1)
        {
            throw new InvalidDataException("Only single-layer 2D KTX textures are supported.");
        }

        var (encoding, isSrgb, blockBytes) = internalFormat switch
        {
            0x8058 when glType == 0x1401 && glFormat == 0x1908 => (TextureEncoding.Rgba8, false, 0),
            0x8C43 when glType == 0x1401 && glFormat == 0x1908 => (TextureEncoding.Rgba8, true, 0),
            0x83F0 or 0x83F1 => (TextureEncoding.Bc1, false, 8),
            0x8C4C or 0x8C4D => (TextureEncoding.Bc1, true, 8),
            0x83F3 => (TextureEncoding.Bc3, false, 16),
            0x8C4F => (TextureEncoding.Bc3, true, 16),
            0x8DBB => (TextureEncoding.Bc4, false, 8),
            0x8E8C => (TextureEncoding.Bc7, false, 16),
            0x8E8D => (TextureEncoding.Bc7, true, 16),
            _ => throw new InvalidDataException($"Unsupported KTX format 0x{internalFormat:X}.")
        };

        var metadataStart = 64;
        var metadataEnd = checked(metadataStart + keyValueBytes);
        if (metadataEnd > bytes.Length)
        {
            throw new InvalidDataException("KTX metadata is truncated.");
        }

        string? orientation = null;
        string? address = null;
        string? filter = null;
        for (var cursor = metadataStart; cursor + 4 <= metadataEnd;)
        {
            var size = checked((int)ReadUInt32(bytes, cursor));
            cursor += 4;
            if (size < 0 || cursor + size > metadataEnd)
            {
                throw new InvalidDataException("KTX metadata entry is truncated.");
            }

            var payload = bytes.Slice(cursor, size);
            var separator = payload.IndexOf((byte)0);
            if (separator >= 0)
            {
                var key = Encoding.UTF8.GetString(payload[..separator]);
                var value = Encoding.UTF8.GetString(payload[(separator + 1)..]).TrimEnd('\0');
                if (key == "KTXorientation") orientation = value;
                else if (key == "KramAddress") address = value;
                else if (key == "KramFilter") filter = value;
            }

            cursor = checked(cursor + size + ((4 - size % 4) % 4));
        }

        var mips = new List<TextureMip>(mipCount);
        var imageCursor = metadataEnd;
        for (var level = 0; level < mipCount; level++)
        {
            if (imageCursor + 4 > bytes.Length)
            {
                throw new InvalidDataException("KTX mip header is truncated.");
            }

            var imageSize = checked((int)ReadUInt32(bytes, imageCursor));
            imageCursor += 4;
            if (imageSize < 0 || imageCursor + imageSize > bytes.Length)
            {
                throw new InvalidDataException("KTX mip data is truncated.");
            }

            var mipWidth = Math.Max(1, width >> level);
            var mipHeight = Math.Max(1, height >> level);
            var rowPitch = encoding == TextureEncoding.Rgba8
                ? checked(mipWidth * 4)
                : checked(Math.Max(1, (mipWidth + 3) / 4) * blockBytes);
            var minimumSize = encoding == TextureEncoding.Rgba8
                ? checked(rowPitch * mipHeight)
                : checked(rowPitch * Math.Max(1, (mipHeight + 3) / 4));
            if (imageSize < minimumSize)
            {
                throw new InvalidDataException("KTX mip data is smaller than its declared dimensions.");
            }

            mips.Add(new TextureMip(mipWidth, mipHeight, rowPitch, bytes.Slice(imageCursor, imageSize).ToArray()));
            imageCursor = checked(imageCursor + imageSize + ((4 - imageSize % 4) % 4));
        }

        return new TextureData(
            width,
            height,
            encoding,
            isSrgb,
            orientation is null ? defaultFlip : orientation.Contains("T=d", StringComparison.OrdinalIgnoreCase),
            address?.Contains("Rep", StringComparison.OrdinalIgnoreCase) ?? true,
            filter?.Contains("Lin", StringComparison.OrdinalIgnoreCase) ?? true,
            mips);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int offset)
    {
        if ((uint)offset > bytes.Length - 4)
        {
            throw new InvalidDataException("KTX header is truncated.");
        }

        return BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4));
    }
}
