using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MicBridge.UI;

public enum TrayStatus
{
    Stopped,
    Listening,
    Connected,
    Error,
}

/// <summary>Программная отрисовка иконки в трее (микрофон + цветной индикатор состояния).</summary>
public static class TrayIconFactory
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Color StatusColor(TrayStatus status) => status switch
    {
        TrayStatus.Listening => Theme.Warning,
        TrayStatus.Connected => Theme.Success,
        TrayStatus.Error => Theme.Danger,
        _ => Theme.Stopped,
    };

    public static Icon Create(TrayStatus status)
    {
        using var bmp = DrawIcon(status, 32);
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static Bitmap DrawIcon(TrayStatus status, int size)
    {
        var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        float u = size / 32f;

        // Фон: скруглённый квадрат с градиентом
        var bgRect = new RectangleF(1f * u, 1f * u, 30f * u, 30f * u);
        using var bgPath = Draw.RoundedRect(bgRect, 8f * u);
        Color bgFrom = status == TrayStatus.Stopped
            ? Color.FromArgb(0x52, 0x5C, 0x6E)
            : Color.FromArgb(0x5B, 0x9B, 0xFF);
        Color bgTo = status == TrayStatus.Stopped
            ? Color.FromArgb(0x33, 0x3A, 0x47)
            : Color.FromArgb(0x2A, 0x63, 0xD6);
        using (var bgBrush = new LinearGradientBrush(new RectangleF(0, 0, size, size), bgFrom, bgTo, 55f))
            g.FillPath(bgBrush, bgPath);

        // Глиф микрофона
        var glyphBox = new RectangleF(2f * u, 1.5f * u, 28f * u, 28f * u);
        Draw.DrawMicGlyph(g, glyphBox, Color.White, u);

        // Индикатор состояния в правом нижнем углу
        Color badge = StatusColor(status);
        float r = 5.6f * u;
        float cx = 24.4f * u;
        float cy = 24.6f * u;
        using (var outline = new SolidBrush(Color.FromArgb(0xF0, 0x18, 0x1B, 0x22)))
            g.FillEllipse(outline, cx - r - 1.9f * u, cy - r - 1.9f * u, (r + 1.9f * u) * 2, (r + 1.9f * u) * 2);
        using (var badgeBrush = new SolidBrush(badge))
            g.FillEllipse(badgeBrush, cx - r, cy - r, r * 2, r * 2);

        return bmp;
    }
}
