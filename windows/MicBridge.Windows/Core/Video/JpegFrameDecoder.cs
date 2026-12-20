using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MicBridge.Core.Video;

/// <summary>
/// Декодирует JPEG в BGRA32 1280×720 (top-down, alpha=255) с сохранением пропорций и тёмными полями.
/// Использует GDI+ (System.Drawing) — допустимая альтернатива WIC для WinForms-приложения.
/// </summary>
public static class JpegFrameDecoder
{
    public const int TargetWidth = 1280;
    public const int TargetHeight = 720;
    public const int TargetStride = TargetWidth * 4;
    public const int FrameBytes = TargetStride * TargetHeight;
    private static readonly Color LetterboxColor = Color.FromArgb(255, 0x15, 0x17, 0x1C);

    public static byte[] Decode(byte[] jpeg)
    {
        var destination = new byte[FrameBytes];
        DecodeToBgra(jpeg, destination);
        return destination;
    }

    public static void DecodeToBgra(ReadOnlySpan<byte> jpeg, byte[] destination)
    {
        if (jpeg.Length == 0)
            throw new InvalidDataException("JPEG payload is empty");
        if (destination == null || destination.Length < FrameBytes)
            throw new ArgumentException($"Destination must contain at least {FrameBytes} bytes", nameof(destination));

        try
        {
            using var stream = new MemoryStream(jpeg.ToArray(), writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            if (image.Width <= 0 || image.Height <= 0)
                throw new InvalidDataException("JPEG has invalid dimensions");

            using var bitmap = new Bitmap(TargetWidth, TargetHeight, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(LetterboxColor);
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                double scale = Math.Min((double)TargetWidth / image.Width, (double)TargetHeight / image.Height);
                int drawWidth = Math.Clamp((int)Math.Round(image.Width * scale), 1, TargetWidth);
                int drawHeight = Math.Clamp((int)Math.Round(image.Height * scale), 1, TargetHeight);
                int x = (TargetWidth - drawWidth) / 2;
                int y = (TargetHeight - drawHeight) / 2;
                graphics.DrawImage(image, new Rectangle(x, y, drawWidth, drawHeight));
            }

            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, TargetWidth, TargetHeight), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                for (int row = 0; row < TargetHeight; row++)
                {
                    IntPtr rowPtr = IntPtr.Add(data.Scan0, row * stride);
                    Marshal.Copy(rowPtr, destination, row * TargetStride, TargetStride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            // Гарантируем непрозрачность BGRA (alpha = 255).
            for (int i = 0; i + 3 < FrameBytes; i += 4)
                destination[i + 3] = 255;
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Invalid JPEG frame: " + ex.Message, ex);
        }
    }

    /// <summary>Получить BGRA-пиксель из буфера 1280×720 (для тестов/диагностики).</summary>
    public static (byte B, byte G, byte R, byte A) GetPixel(byte[] bgra, int x, int y)
    {
        if (bgra == null || bgra.Length < FrameBytes)
            throw new ArgumentException("Invalid BGRA buffer", nameof(bgra));
        if (x < 0 || x >= TargetWidth || y < 0 || y >= TargetHeight)
            throw new ArgumentOutOfRangeException(nameof(x));
        int i = y * TargetStride + x * 4;
        return (bgra[i], bgra[i + 1], bgra[i + 2], bgra[i + 3]);
    }
}
