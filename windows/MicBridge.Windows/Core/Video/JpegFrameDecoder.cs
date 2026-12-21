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
    internal static readonly Color LetterboxColor = Color.FromArgb(255, 0x15, 0x17, 0x1C);

    public static byte[] Decode(byte[] jpeg)
    {
        var destination = new byte[FrameBytes];
        using var session = new JpegFrameDecodeSession();
        session.DecodeToBgra(jpeg, destination);
        return destination;
    }

    public static void DecodeToBgra(ReadOnlySpan<byte> jpeg, byte[] destination)
    {
        if (jpeg.Length == 0)
            throw new InvalidDataException("JPEG payload is empty");
        if (destination == null || destination.Length < FrameBytes)
            throw new ArgumentException($"Destination must contain at least {FrameBytes} bytes", nameof(destination));

        using var session = new JpegFrameDecodeSession();
        session.DecodeToBgra(jpeg.ToArray(), destination);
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

/// <summary>
/// Переиспользуемый экземпляр декодера: держит один Bitmap 1280×720 и Graphics между кадрами,
/// чтобы не аллоцировать их на каждом кадре при 30 fps. Не потокобезопасен — использовать из одного потока.
/// </summary>
public sealed class JpegFrameDecodeSession : IDisposable
{
    private readonly Bitmap _bitmap;
    private readonly Graphics _graphics;
    private bool _disposed;

    public JpegFrameDecodeSession()
    {
        _bitmap = new Bitmap(JpegFrameDecoder.TargetWidth, JpegFrameDecoder.TargetHeight, PixelFormat.Format32bppArgb);
        _graphics = Graphics.FromImage(_bitmap);
        _graphics.CompositingMode = CompositingMode.SourceCopy;
        _graphics.CompositingQuality = CompositingQuality.HighSpeed;
        _graphics.SmoothingMode = SmoothingMode.None;
        _graphics.PixelOffsetMode = PixelOffsetMode.Half;
    }

    public void DecodeToBgra(byte[] jpeg, byte[] destination)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(JpegFrameDecodeSession));
        if (jpeg == null || jpeg.Length == 0)
            throw new InvalidDataException("JPEG payload is empty");
        if (destination == null || destination.Length < JpegFrameDecoder.FrameBytes)
            throw new ArgumentException($"Destination must contain at least {JpegFrameDecoder.FrameBytes} bytes", nameof(destination));

        try
        {
            using var stream = new MemoryStream(jpeg, writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            if (image.Width <= 0 || image.Height <= 0)
                throw new InvalidDataException("JPEG has invalid dimensions");

            if (image.Width == JpegFrameDecoder.TargetWidth && image.Height == JpegFrameDecoder.TargetHeight)
            {
                // Точный размер: 1:1 без масштабирования и без очистки — DrawImage перекрывает весь кадр.
                _graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                _graphics.PixelOffsetMode = PixelOffsetMode.Half;
                _graphics.DrawImage(
                    image,
                    new Rectangle(0, 0, JpegFrameDecoder.TargetWidth, JpegFrameDecoder.TargetHeight),
                    0,
                    0,
                    JpegFrameDecoder.TargetWidth,
                    JpegFrameDecoder.TargetHeight,
                    GraphicsUnit.Pixel);
            }
            else
            {
                _graphics.Clear(JpegFrameDecoder.LetterboxColor);
                _graphics.InterpolationMode = InterpolationMode.Bilinear;
                _graphics.PixelOffsetMode = PixelOffsetMode.Half;

                double scale = Math.Min(
                    (double)JpegFrameDecoder.TargetWidth / image.Width,
                    (double)JpegFrameDecoder.TargetHeight / image.Height);
                int drawWidth = Math.Clamp((int)Math.Round(image.Width * scale), 1, JpegFrameDecoder.TargetWidth);
                int drawHeight = Math.Clamp((int)Math.Round(image.Height * scale), 1, JpegFrameDecoder.TargetHeight);
                int x = (JpegFrameDecoder.TargetWidth - drawWidth) / 2;
                int y = (JpegFrameDecoder.TargetHeight - drawHeight) / 2;
                _graphics.DrawImage(image, new Rectangle(x, y, drawWidth, drawHeight), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel);
            }

            BitmapData data = _bitmap.LockBits(
                new Rectangle(0, 0, JpegFrameDecoder.TargetWidth, JpegFrameDecoder.TargetHeight),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                if (stride == JpegFrameDecoder.TargetStride)
                {
                    Marshal.Copy(data.Scan0, destination, 0, JpegFrameDecoder.FrameBytes);
                }
                else
                {
                    for (int row = 0; row < JpegFrameDecoder.TargetHeight; row++)
                    {
                        IntPtr rowPtr = IntPtr.Add(data.Scan0, row * stride);
                        Marshal.Copy(rowPtr, destination, row * JpegFrameDecoder.TargetStride, JpegFrameDecoder.TargetStride);
                    }
                }
            }
            finally
            {
                _bitmap.UnlockBits(data);
            }
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Invalid JPEG frame: " + ex.Message, ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _graphics.Dispose();
        _bitmap.Dispose();
    }
}
