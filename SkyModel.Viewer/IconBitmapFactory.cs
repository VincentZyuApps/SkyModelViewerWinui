using Microsoft.UI.Xaml.Media.Imaging;
using SkyModel.Core.Icons;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace SkyModel.Viewer;

internal sealed record IconBitmap(
    SoftwareBitmapSource Source,
    SoftwareBitmap Bitmap,
    SkyIconImage Image);

internal static class IconBitmapFactory
{
    public static async Task<IconBitmap> CreateAsync(SkyIconImage image)
    {
        var pixels = ToBgraPremultiplied(image);
        var writer = new DataWriter();
        writer.WriteBytes(pixels);
        var buffer = writer.DetachBuffer();
        var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            buffer,
            BitmapPixelFormat.Bgra8,
            image.Width,
            image.Height,
            BitmapAlphaMode.Premultiplied);
        var source = new SoftwareBitmapSource();
        await source.SetBitmapAsync(bitmap);
        return new IconBitmap(source, bitmap, image);
    }

    public static async Task<byte[]> EncodePngBytesAsync(SkyIconImage image)
    {
        var stream = await EncodePngAsync(image);
        using (stream)
        {
            using var reader = new DataReader(stream.GetInputStreamAt(0));
            var size = checked((uint)stream.Size);
            await reader.LoadAsync(size);
            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
    }

    public static async Task<InMemoryRandomAccessStream> EncodePngAsync(SkyIconImage image)
    {
        var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            (uint)image.Width,
            (uint)image.Height,
            96,
            96,
            ToBgraPremultiplied(image));
        await encoder.FlushAsync();
        stream.Seek(0);
        return stream;
    }

    private static byte[] ToBgraPremultiplied(SkyIconImage image)
    {
        var rgba = image.Rgba;
        var pixels = new byte[rgba.Length];
        for (var index = 0; index + 3 < rgba.Length; index += 4)
        {
            var alpha = rgba[index + 3];
            pixels[index] = (byte)(rgba[index + 2] * alpha / 255);
            pixels[index + 1] = (byte)(rgba[index + 1] * alpha / 255);
            pixels[index + 2] = (byte)(rgba[index] * alpha / 255);
            pixels[index + 3] = alpha;
        }

        return pixels;
    }
}
