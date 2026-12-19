using System.Drawing.Drawing2D;
using MicBridge.Core.Localization;

namespace MicBridge.UI;

/// <summary>Выпадающий список IP-адресов с тёмным оформлением и всплывающим окном без активации.</summary>
public sealed class IpSelector : Control
{
    private readonly List<string> _items = new();
    private string? _selected;
    private DropDownListForm? _popup;
    private bool _hover;

    public event Action<string>? SelectedItemChanged;

    public string? SelectedItem => _selected;
    public IReadOnlyList<string> Items => _items;
    public bool IsDropDownOpen => _popup != null;

    public IpSelector()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick | ControlStyles.UserMouse, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        TabStop = false;
        AccessibleRole = AccessibleRole.ComboBox;
        AccessibleName = Loc.T(L.A11yIpSelector);
    }

    public void SetItems(IEnumerable<string> items, string? selected)
    {
        CloseDropDown();
        _items.Clear();
        _items.AddRange(items);
        _selected = selected != null && _items.Contains(selected) ? selected : _items.FirstOrDefault();
        Invalidate();
    }

    public void SetSelected(string? selected)
    {
        string? newValue = selected != null && _items.Contains(selected) ? selected : null;
        if (_selected != newValue)
        {
            _selected = newValue;
            Invalidate();
        }
    }

    public void CloseDropDown()
    {
        var popup = _popup;
        _popup = null;
        if (popup != null)
        {
            try { popup.Close(); popup.Dispose(); } catch { }
        }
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
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
            ToggleDropDown();
    }

    private void ToggleDropDown()
    {
        if (_popup != null)
        {
            CloseDropDown();
            return;
        }
        if (_items.Count == 0)
            return;

        var owner = FindForm();
        if (owner == null)
            return;

        float s = DeviceDpi / 96f;
        int rowHeight = (int)Math.Round(32 * s);
        int pad = (int)Math.Round(6 * s);
        int selectedIndex = _selected != null ? _items.IndexOf(_selected) : -1;

        var popup = new DropDownListForm(_items, selectedIndex, Width, rowHeight, pad, s);
        var wa = Screen.FromControl(this).WorkingArea;
        Point below = PointToScreen(new Point(0, Height + (int)Math.Round(4 * s)));
        int x = Math.Max(wa.Left + 4, Math.Min(below.X, wa.Right - popup.Width - 4));
        int y = below.Y;
        if (y + popup.Height > wa.Bottom - 4)
        {
            Point above = PointToScreen(new Point(0, 0));
            y = above.Y - popup.Height - (int)Math.Round(4 * s);
        }
        popup.Location = new Point(x, Math.Max(wa.Top + 4, y));

        popup.ItemClicked += index =>
        {
            string? chosen = index >= 0 && index < _items.Count ? _items[index] : null;
            if (ReferenceEquals(_popup, popup))
            {
                _popup = null;
                try { popup.Close(); popup.Dispose(); } catch { }
            }
            if (chosen != null && chosen != _selected)
            {
                _selected = chosen;
                Invalidate();
                SelectedItemChanged?.Invoke(chosen);
            }
        };
        popup.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_popup, popup))
                _popup = null;
            Invalidate();
        };

        _popup = popup;
        Invalidate();
        popup.Show(owner);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (var path = Draw.RoundedRect(rect, 8f * s))
        using (var fill = new SolidBrush(Theme.InputBackground))
            g.FillPath(fill, path);

        Color borderColor = _popup != null ? Theme.Accent : (_hover ? Color.FromArgb(0x45, 0x4E, 0x62) : Theme.InputBorder);
        using (var path = Draw.RoundedRect(rect, 8f * s))
        using (var pen = new Pen(borderColor, 1f))
            g.DrawPath(pen, path);

        string text = _selected ?? (_items.Count == 0 ? Loc.T(L.IpNoAddresses) : Loc.T(L.IpSelectAddress));
        Color textColor = _selected != null ? Theme.TextPrimary : Theme.TextMuted;
        var textRect = new Rectangle((int)Math.Round(12 * s), 0, Width - (int)Math.Round(38 * s), Height);
        TextRenderer.DrawText(g, text, Font, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Шеврон
        float cx = Width - 19 * s;
        float cy = Height / 2f;
        using var chevron = new Pen(Theme.TextSecondary, Math.Max(1.4f, 1.7f * s))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        g.DrawLines(chevron, new[]
        {
            new PointF(cx - 4.5f * s, cy - 2.2f * s),
            new PointF(cx, cy + 2.6f * s),
            new PointF(cx + 4.5f * s, cy - 2.2f * s),
        });
    }
}

internal sealed class DropDownListForm : Form
{
    private readonly IReadOnlyList<string> _items;
    private readonly int _rowHeight;
    private readonly int _pad;
    private readonly int _selectedIndex;
    private readonly float _scale;
    private readonly Font _font;
    private int _hoverIndex = -1;

    public event Action<int>? ItemClicked;

    public DropDownListForm(IReadOnlyList<string> items, int selectedIndex, int width, int rowHeight, int pad, float scale)
    {
        _items = items;
        _selectedIndex = selectedIndex;
        _rowHeight = rowHeight;
        _pad = pad;
        _scale = scale;
        _font = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Card;
        TopMost = true;
        ClientSize = new Size(width, items.Count * rowHeight + pad * 2);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE — не забирает фокус у панели
            cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
            cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
            return cp;
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (Width > 0 && Height > 0)
        {
            using var path = Draw.RoundedRect(new RectangleF(0, 0, Width, Height), 8f * _scale);
            Region = new Region(path);
        }
    }

    private int IndexAt(Point p)
    {
        if (p.Y < _pad || p.X < 0 || p.X >= ClientSize.Width)
            return -1;
        int idx = (p.Y - _pad) / _rowHeight;
        return idx >= 0 && idx < _items.Count ? idx : -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = IndexAt(e.Location);
        if (idx != _hoverIndex)
        {
            _hoverIndex = idx;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left)
            return;
        int idx = IndexAt(e.Location);
        if (idx >= 0)
            ItemClicked?.Invoke(idx);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Card);

        using (var borderPath = Draw.RoundedRect(new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f), 8f * _scale))
        using (var pen = new Pen(Theme.InputBorder, 1f))
            g.DrawPath(pen, borderPath);

        for (int i = 0; i < _items.Count; i++)
        {
            var row = new RectangleF(_pad, _pad + i * _rowHeight, ClientSize.Width - _pad * 2, _rowHeight);
            if (i == _hoverIndex)
            {
                var hoverRect = new RectangleF(row.X + 2 * _scale, row.Y + 1 * _scale, row.Width - 4 * _scale, row.Height - 2 * _scale);
                using var hoverPath = Draw.RoundedRect(hoverRect, 6f * _scale);
                using var hoverBrush = new SolidBrush(Color.FromArgb(0x2A, 0x32, 0x42));
                g.FillPath(hoverBrush, hoverPath);
            }
            Color color = i == _selectedIndex ? Theme.AccentText : Theme.TextPrimary;
            TextRenderer.DrawText(g, _items[i], _font, Rectangle.Round(row), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _font.Dispose();
        base.Dispose(disposing);
    }
}
