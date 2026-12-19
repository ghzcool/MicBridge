using QRCoder;

namespace MicBridge.UI;

/// <summary>Генерация QR-кода через QRCoder PngByteQRCode (без зависимости от System.Drawing внутри QRCoder).</summary>
internal static class QrCodeRenderer
{
    public static Bitmap Render(string payload, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(
            pixelsPerModule,
            new byte[] { 0x0B, 0x0D, 0x12, 0xFF },
            new byte[] { 0xFF, 0xFF, 0xFF, 0xFF },
            drawQuietZones: true);
        using var ms = new MemoryStream(png);
        using var decoded = new Bitmap(ms);
        return new Bitmap(decoded);
    }
}
