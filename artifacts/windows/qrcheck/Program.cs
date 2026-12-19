using System.Drawing;
using ZXing;
using ZXing.Common;

// Декодирует QR-код со скриншота панели MicBridge (W4) и печатает строку.
if (args.Length < 1)
{
    Console.Error.WriteLine("Использование: QrCheck <image.png>");
    return 2;
}

using var bmp = new Bitmap(args[0]);
var source = new BitmapLuminanceSource(bmp);
var reader = new BarcodeReaderGeneric
{
    AutoRotate = false,
    Options = new DecodingOptions
    {
        PossibleFormats = new List<BarcodeFormat> { BarcodeFormat.QR_CODE },
        TryHarder = true,
    },
};
var result = reader.Decode(source);
if (result == null)
{
    Console.WriteLine("QR_NOT_DECODED");
    return 1;
}
Console.WriteLine(result.Text);
return 0;

internal sealed class BitmapLuminanceSource : BaseLuminanceSource
{
    public BitmapLuminanceSource(Bitmap bmp) : base(bmp.Width, bmp.Height)
    {
        for (int y = 0; y < bmp.Height; y++)
        {
            for (int x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y);
                int lum = (int)(0.299 * c.R + 0.587 * c.G + 0.114 * c.B);
                luminances[y * bmp.Width + x] = (byte)Math.Clamp(lum, 0, 255);
            }
        }
    }

    private BitmapLuminanceSource(byte[] luminances, int width, int height) : base(luminances, width, height) { }

    protected override LuminanceSource CreateLuminanceSource(byte[] newLuminances, int width, int height) =>
        new BitmapLuminanceSource(newLuminances, width, height);
}
