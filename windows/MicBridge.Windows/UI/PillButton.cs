using System.Drawing.Drawing2D;

namespace MicBridge.UI;

/// <summary>Кнопка со скруглёнными углами и собственностью отрисовкой (без системной рамки).</summary>
public sealed class PillButton : Control
{
    private bool _hover;
    private bool _pressed;

    public Color SurfaceColor { get; set; } = Theme.Card;
    public Color NormalColor { get; set; } = Theme.ButtonBackground;
    public Color HoverColor { get; set; } = Theme.ButtonHover;
    public Color PressedColor { get; set; } = Theme.ButtonPressed;
    public Color TextColor { get; set; } = Theme.TextPrimary;
    public Color? BorderColor { get; set; }
    public Color HoverTextColor { get; set; } = Theme.TextPrimary;
    public int Radius { get; set; } = 8;

    public PillButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.StandardClick | ControlStyles.StandardDoubleClick | ControlStyles.UserMouse, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        TabStop = false;
        Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
    }

    public void ApplySurface(Color surface)
    {
        SurfaceColor = surface;
        BackColor = surface;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = false;
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        Invalidate();
        base.OnTextChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        Color fill = _pressed ? PressedColor : (_hover ? HoverColor : NormalColor);
        using (var path = Draw.RoundedRect(rect, Radius * s))
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);

        if (BorderColor.HasValue)
        {
            using var borderPath = Draw.RoundedRect(rect, Radius * s);
            using var pen = new Pen(BorderColor.Value, Math.Max(1f, s));
            g.DrawPath(pen, borderPath);
        }

        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), _hover ? HoverTextColor : TextColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}
