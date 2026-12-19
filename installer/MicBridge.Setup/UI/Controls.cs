using System.Drawing.Drawing2D;

namespace MicBridge.Setup.UI;

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Card;
        Padding = new Padding(18, 14, 18, 14);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Background);

        var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using GraphicsPath path = Theme.RoundedRect(rect, 10f);
        using var fill = new SolidBrush(Theme.Card);
        g.FillPath(fill, path);
        using var border = new Pen(Theme.CardBorder, 1f);
        g.DrawPath(border, path);

        base.OnPaint(e);
    }
}

internal sealed class ThemeButton : Button
{
    private bool _hover;
    private bool _pressed;

    public ThemeButton()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Theme.Background;
        ForeColor = Theme.TextPrimary;
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        Font = new Font("Segoe UI", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
        Height = 38;
    }

    public Color NormalColor { get; set; } = Theme.ButtonBackground;
    public Color HoverColor { get; set; } = Theme.ButtonHover;
    public Color PressedColor { get; set; } = Theme.ButtonPressed;
    public Color BorderColor { get; set; } = Color.Transparent;
    public Color DisabledColor { get; set; } = Theme.ButtonDisabled;
    public int CornerRadius { get; set; } = 8;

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

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        _pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        _hover = false;
        _pressed = false;
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        Graphics g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Background);

        var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using GraphicsPath path = Theme.RoundedRect(rect, CornerRadius);

        Color fill = !Enabled
            ? DisabledColor
            : _pressed
                ? PressedColor
                : _hover
                    ? HoverColor
                    : NormalColor;
        using var fillBrush = new SolidBrush(fill);
        g.FillPath(fillBrush, path);

        if (BorderColor != Color.Transparent)
        {
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }

        if (Focused && Enabled)
        {
            var focusRect = Rectangle.Inflate(rect, -3, -3);
            using GraphicsPath focusPath = Theme.RoundedRect(focusRect, Math.Max(1f, CornerRadius - 2f));
            using var focusPen = new Pen(Color.FromArgb(120, Theme.Accent), 1f);
            g.DrawPath(focusPen, focusPath);
        }

        Color textColor = Enabled ? ForeColor : Theme.TextMuted;
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter |
            TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix);
    }
}
