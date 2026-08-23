using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace XiaoPengPDF.Utils;

/// <summary>
/// 将 RGBA8888 像素数据直接构造为 Avalonia Bitmap，避免 SKBitmap + PNG 编解码的额外开销。
/// </summary>
public static class BitmapFactory
{
    public static Bitmap FromRgbaBytes(byte[] pixels, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Bitmap size must be positive.");
        if (pixels.Length < width * height * 4)
            throw new ArgumentException("Pixel buffer is smaller than the requested bitmap size.", nameof(pixels));

        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            return new Bitmap(
                PixelFormat.Rgba8888,
                AlphaFormat.Opaque,
                handle.AddrOfPinnedObject(),
                new PixelSize(width, height),
                new Vector(96, 96),
                width * 4);
        }
        finally
        {
            handle.Free();
        }
    }
}
