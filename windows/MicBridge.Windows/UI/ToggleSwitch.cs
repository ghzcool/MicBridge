using System.Drawing.Drawing2D;

namespace MicBridge.UI;

/// <summary>Переключатель вкл/выкл в стиле современного тёмного интерфейса.</summary>
public sealed class ToggleSwitch : Control
{
    private bool _checked;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.StandardClick | ControlStyles.StandardDoubleClick | ControlStyles.UserMouse, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        TabStop = false;
        AccessibleRole = AccessibleRole.CheckButton;
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;
            _checked = value;
            Invalidate();
        }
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
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        _checked = !_checked;
        Invalidate();
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;

        var track = new RectangleF(
            (Width - 46f * s) / 2f,
            (Height - 26f * s) / 2f,
            46f * s,
            26f * s);

        Color trackColor = _checked
            ? (_hover ? Theme.AccentHover : Theme.Accent)
            : (_hover ? Theme.ToggleOffHover : Theme.ToggleOff);

        using (var trackPath = Draw.RoundedRect(track, track.Height / 2f))
        using (var trackBrush = new SolidBrush(trackColor))
            g.FillPath(trackBrush, trackPath);

        float pad = 3f * s;
        float knobSize = track.Height - pad * 2f;
        float knobX = _checked ? track.Right - pad - knobSize : track.Left + pad;
        using (var knobBrush = new SolidBrush(Color.White))
            g.FillEllipse(knobBrush, knobX, track.Top + pad, knobSize, knobSize);
    }
}
