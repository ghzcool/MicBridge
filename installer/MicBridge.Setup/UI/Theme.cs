using System.Drawing.Drawing2D;

namespace MicBridge.Setup.UI;

internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(0x15, 0x17, 0x1C);
    public static readonly Color Card = Color.FromArgb(0x1D, 0x20, 0x27);
    public static readonly Color CardBorder = Color.FromArgb(0x2A, 0x2F, 0x3A);
    public static readonly Color InputBackground = Color.FromArgb(0x12, 0x14, 0x1A);
    public static readonly Color InputBorder = Color.FromArgb(0x30, 0x36, 0x46);

    public static readonly Color TextPrimary = Color.FromArgb(0xF2, 0xF4, 0xF8);
    public static readonly Color TextSecondary = Color.FromArgb(0x9B, 0xA3, 0xB4);
    public static readonly Color TextMuted = Color.FromArgb(0x6E, 0x76, 0x86);

    public static readonly Color Accent = Color.FromArgb(0x4C, 0x8D, 0xFF);
    public static readonly Color AccentHover = Color.FromArgb(0x6A, 0xA2, 0xFF);
    public static readonly Color AccentPressed = Color.FromArgb(0x3B, 0x76, 0xE0);
    public static readonly Color AccentText = Color.White;

    public static readonly Color Success = Color.FromArgb(0x34, 0xD3, 0x99);
    public static readonly Color Warning = Color.FromArgb(0xF5, 0xB9, 0x42);
    public static readonly Color Danger = Color.FromArgb(0xF8, 0x71, 0x71);
    public static readonly Color Stopped = Color.FromArgb(0x7C, 0x85, 0x98);

    public static readonly Color ButtonBackground = Color.FromArgb(0x26, 0x2B, 0x36);
    public static readonly Color ButtonHover = Color.FromArgb(0x31, 0x37, 0x45);
    public static readonly Color ButtonPressed = Color.FromArgb(0x20, 0x24, 0x2E);
    public static readonly Color ButtonDisabled = Color.FromArgb(0x22, 0x26, 0x2F);
    public static readonly Color DangerButtonBackground = Color.FromArgb(0x2A, 0x22, 0x27);
    public static readonly Color DangerButtonHover = Color.FromArgb(0x3A, 0x2A, 0x30);
    public static readonly Color DangerButtonPressed = Color.FromArgb(0x24, 0x1C, 0x21);

    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        if (d <= 0.01f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
