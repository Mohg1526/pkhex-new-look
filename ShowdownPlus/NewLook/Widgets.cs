namespace ShowdownPlus.NewLook;

/// <summary>Base for controls drawn by hand on top of whatever is behind them.</summary>
internal abstract class Drawn : Control
{
    protected bool Hover, Pressed;

    protected Drawn()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = Color.White;
    }

    protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }

    private float pulse = -1;
    private Bitmap? fadeFrom;
    private float fade = 1;

    /// <summary>Corner roundness used by the pulse ring.</summary>
    protected virtual float PulseRadius => 12;

    /// <summary>A quick "done!" pop and glow, to show where something just changed.</summary>
    public void Pulse()
    {
        if (!Motion.Enabled || !IsHandleCreated || Width <= 0)
            return;
        Motion.Run((this, "pulse"), 560, t => { pulse = t; Invalidate(); }, () => { pulse = -1; Invalidate(); }, Motion.Linear);
    }

    /// <summary>Makes a change (new text, new color) and fades from the old look to the new one.</summary>
    public void Crossfade(Action change)
    {
        if (!Motion.Enabled || !IsHandleCreated || !Visible || Width <= 0 || Height <= 0)
        {
            change();
            return;
        }
        var old = Render();
        change();
        fadeFrom?.Dispose();
        fadeFrom = old;
        Motion.Run((this, "fade"), 260, t => { fade = t; Invalidate(); }, () => { fadeFrom?.Dispose(); fadeFrom = null; fade = 1; Invalidate(); });
    }

    private Bitmap Render()
    {
        var bmp = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        Theme.Smooth(g);
        Draw(g);
        return bmp;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        if (fadeFrom is not null && fade < 1)
        {
            // Old look shrinks away and fades out; the new one grows in. Anchored on the right (the legality badge is).
            using var now = Render();
            float sOld = Motion.Lerp(1, 0.9f, fade), sNew = Motion.Lerp(0.9f, 1, fade);
            Theme.Faded(g, fadeFrom, new RectangleF(Width - fadeFrom.Width * sOld, (Height - fadeFrom.Height * sOld) / 2, fadeFrom.Width * sOld, fadeFrom.Height * sOld), 1 - fade);
            Theme.Faded(g, now, new RectangleF(Width - now.Width * sNew, (Height - now.Height * sNew) / 2, now.Width * sNew, now.Height * sNew), fade);
            return;
        }
        if (pulse >= 0)
        {
            // Dip to 95% size and spring back, then glow.
            float s = 1 - 0.05f * MathF.Sin(MathF.PI * Math.Min(1, pulse * 1.8f));
            g.TranslateTransform(Width / 2f, Height / 2f);
            g.ScaleTransform(s, s);
            g.TranslateTransform(-Width / 2f, -Height / 2f);
            Draw(g);
            g.ResetTransform();
            int a = (int)(220 * (1 - pulse));
            var r = new RectangleF(2, 2, Width - 4, Height - 4);
            Theme.Fill(g, r, PulseRadius, Color.FromArgb(a / 3, Color.White));
            Theme.Stroke(g, r, PulseRadius, Color.FromArgb(a, Theme.AccentGlow), 3);
            return;
        }
        Draw(g);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Motion.Stop((this, "pulse"));
            Motion.Stop((this, "fade"));
            fadeFrom?.Dispose();
            fadeFrom = null;
        }
        base.Dispose(disposing);
    }

    protected abstract void Draw(Graphics g);

    /// <summary>True if clicking this does something (screen readers and automation then see a button).</summary>
    protected virtual bool IsButton => false;
    /// <summary>What screen readers say for this control.</summary>
    protected virtual string SpokenText => Text;

    /// <summary>Clicks it the way a screen reader or automation tool would.</summary>
    internal void InvokeClick() => OnClick(EventArgs.Empty);

    protected override AccessibleObject CreateAccessibilityInstance() => new DrawnAccessible(this);

    private sealed class DrawnAccessible(Drawn owner) : ControlAccessibleObject(owner)
    {
        public override AccessibleRole Role => owner.IsButton ? AccessibleRole.PushButton : AccessibleRole.StaticText;
        public override string? Name { get => owner.AccessibleName ?? owner.SpokenText; set { } }
        public override string? DefaultAction => owner.IsButton ? "Press" : null;
        public override AccessibleStates State => base.State | (owner.IsButton && owner.Enabled ? AccessibleStates.Focusable : 0);

        public override void DoDefaultAction()
        {
            if (owner.IsButton && owner.Enabled)
                owner.InvokeClick();
        }
    }
}

/// <summary>Tab: no fill of its own; a <see cref="Glide"/> highlight slides behind the one that's on.</summary>
internal enum PillKind { Light, Accent, Dark, Outline, Link, Tab }

/// <summary>A rounded button. Also used for chips and toggles (Selected shows the lime "picked" look).</summary>
internal sealed class Pill : Drawn
{
    private PillKind kind;
    private bool selected;
    private Color? chip;
    private string? sub;

    public PillKind Kind { get => kind; set { kind = value; Invalidate(); } }
    public bool Selected { get => selected; set { if (selected != value) { selected = value; Invalidate(); } } }
    /// <summary>A colored chip (like a move type) with white text.</summary>
    public Color? Chip { get => chip; set { chip = value; Invalidate(); } }
    /// <summary>Text color on a <see cref="Chip"/> (white if not set).</summary>
    public Color? ChipInk { get; set; }
    public string? Sub { get => sub; set { sub = value; Invalidate(); } }
    public Image? Icon { get; set; }
    public int IconScale { get; set; } = 1;
    /// <summary>-1 or 1 draws a left or right arrow instead of text.</summary>
    public int Arrow { get; set; }
    public float Radius { get; set; } = -1;
    public float FontPx { get; set; } = 15;
    public int Weight { get; set; } = 1;
    public StringAlignment Align { get; set; } = StringAlignment.Center;
    /// <summary>Not clickable: just shows information.</summary>
    public bool Static { get; set; }

    /// <summary>For <see cref="PillKind.Tab"/>: the sliding highlight is behind this one, so use dark text.</summary>
    public bool Lit { get => lit; set { if (lit != value) { lit = value; Invalidate(); } } }
    /// <summary>For <see cref="PillKind.Tab"/>: the fill under the mouse.</summary>
    public Color HoverFill { get; set; } = Theme.Deep;

    /// <summary>
    /// Must be held down to work (for things that can't be undone). It fills up while held and drains back if let go early.
    /// Screen readers and keyboard Enter still work: then <see cref="Held"/> is false, so the click handler should ask first.
    /// </summary>
    public bool Hold { get; set; }
    public int HoldMs { get; set; } = 900;
    /// <summary>Shown while it's being held.</summary>
    public string? HoldingText { get; set; }
    /// <summary>True inside the Click handler when the click came from a full hold.</summary>
    public bool Held { get; private set; }

    /// <summary>0 to 1 shows the button as a progress bar (with <see cref="ProgressText"/>); null is a normal button.</summary>
    public float? Progress { get => progress; set { progress = value; Invalidate(); } }
    public string? ProgressText { get; set; }

    private bool lit, holding, mouseDown, keyHolding;
    private float holdP;
    private float? progress;
    private double holdLast;
    private System.Windows.Forms.Timer? holdTimer;

    public Pill(string text, PillKind kind = PillKind.Light)
    {
        Text = text;
        this.kind = kind;
        Height = 44;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public Font PillFont => Theme.F(FontPx, Weight);

    protected override bool IsButton => !Static;
    protected override string SpokenText => Sub is null ? Text : $"{Text}, {Sub}";

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override float PulseRadius => Radius >= 0 ? Radius : (Height - 4) / 2f;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!Static && e.KeyCode is Keys.Enter or Keys.Space)
        {
            if (Hold && e.KeyCode == Keys.Space)
            {
                if (!keyHolding)
                {
                    keyHolding = true;
                    StartHold();
                }
            }
            else
            {
                mouseDown = false; // a press that ended off the button shouldn't swallow this one
                OnClick(EventArgs.Empty);
            }
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (keyHolding && e.KeyCode == Keys.Space)
        {
            keyHolding = false;
            StopHold();
        }
        base.OnKeyUp(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Hold && e.Button == MouseButtons.Left && Enabled && !Static)
        {
            mouseDown = true;
            StartHold();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (holding && !keyHolding)
            StopHold();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (holding && !keyHolding)
            StopHold();
        base.OnMouseLeave(e);
    }

    private void StartHold()
    {
        holding = true;
        holdLast = Motion.Now;
        holdTimer ??= MakeHoldTimer();
        holdTimer.Start();
        Invalidate();
    }

    private void StopHold()
    {
        holding = false;
        if (!Motion.Enabled)
            holdP = 0; // no draining animation
        Invalidate();
    }

    private System.Windows.Forms.Timer MakeHoldTimer()
    {
        var t = new System.Windows.Forms.Timer { Interval = 15 };
        t.Tick += (_, _) =>
        {
            double now = Motion.Now, dt = now - holdLast;
            holdLast = now;
            if (holding)
            {
                holdP = Math.Min(1, holdP + (float)(dt / HoldMs));
                if (holdP >= 1)
                {
                    holding = keyHolding = false;
                    t.Stop();
                    Held = true;
                    try { base.OnClick(EventArgs.Empty); }
                    finally { Held = false; }
                    if (!IsDisposed)
                    {
                        holdP = 0;
                        Invalidate();
                    }
                    return;
                }
            }
            else
            {
                holdP = Math.Max(0, holdP - (float)(dt / (HoldMs * 0.35)));
                if (holdP <= 0)
                    t.Stop();
            }
            Invalidate();
        };
        return t;
    }

    protected override void OnClick(EventArgs e)
    {
        if (Static)
            return;
        if (Hold && mouseDown)
        {
            mouseDown = false; // a mouse click only counts once it's been held all the way
            return;
        }
        base.OnClick(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            holdTimer?.Dispose();
        base.Dispose(disposing);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (Arrow != 0)
            return new Size(Height, Height);
        float w = Theme.Measure(Text, PillFont).Width;
        if (Sub is not null)
            w = Math.Max(w, Theme.Measure(Sub, Theme.F(12, 0)).Width);
        if (Icon is not null)
            w += Icon.Width * IconScale + 8;
        return new Size((int)Math.Ceiling(w) + 36, Height);
    }

    public Pill Fit()
    {
        Width = GetPreferredSize(Size.Empty).Width;
        return this;
    }

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        float radius = Radius >= 0 ? Radius : r.Height / 2;
        bool hover = Hover && !Static && Enabled;
        Color fg;

        if (!Enabled)
        {
            Theme.Fill(g, r, radius, Theme.Deep);
            fg = Color.FromArgb(150, Theme.Muted);
        }
        else if (Selected)
        {
            Theme.FillSelected(g, r, radius);
            fg = Theme.Ink;
        }
        else if (Chip is { } c)
        {
            Theme.Fill(g, r, radius, hover ? ControlPaint.Light(c, 0.15f) : c);
            fg = ChipInk ?? Color.White;
        }
        else
        {
            switch (Kind)
            {
                case PillKind.Accent:
                    Theme.Fill(g, r, radius, Pressed ? Theme.AccentGlow : hover ? Theme.AccentHover : Theme.Accent);
                    fg = Theme.Ink;
                    break;
                case PillKind.Dark:
                    Theme.Fill(g, r, radius, hover ? Theme.Row : Theme.Deep);
                    fg = Theme.Muted;
                    break;
                case PillKind.Outline:
                    if (hover)
                        Theme.Fill(g, r, radius, Theme.Deep);
                    Theme.Stroke(g, RectangleF.Inflate(r, -1, -1), radius, Theme.PanelEdge, 2);
                    fg = Theme.Muted;
                    break;
                case PillKind.Link:
                    if (hover)
                        Theme.Fill(g, r, radius, Theme.Deep);
                    fg = Theme.Muted;
                    break;
                case PillKind.Tab:
                    if (hover && !Lit)
                        Theme.Fill(g, r, radius, HoverFill);
                    fg = Lit ? Theme.Ink : Theme.Muted;
                    break;
                default:
                    Theme.Fill(g, r, radius, Pressed ? Theme.PillDown : hover ? Theme.PillHover : Theme.Pill);
                    fg = Theme.Ink;
                    break;
            }
        }

        if (Progress is { } done && Enabled)
        {
            // The button becomes its own progress bar: lime fills in from the left.
            Theme.Fill(g, r, radius, Theme.Track);
            using var path = Theme.Round(r, radius);
            var clip = g.Clip;
            g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
            var filled = new RectangleF(r.X, r.Y, r.Width * Math.Clamp(done, 0, 1), r.Height);
            using (var b = new SolidBrush(Theme.Accent))
                g.FillRectangle(b, filled);
            var label = ProgressText ?? Text;
            g.SetClip(filled, System.Drawing.Drawing2D.CombineMode.Intersect);
            Theme.Text(g, label, PillFont, Theme.Ink, r, StringAlignment.Center);
            g.Clip = clip;
            g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
            g.SetClip(filled, System.Drawing.Drawing2D.CombineMode.Exclude);
            Theme.Text(g, label, PillFont, Color.White, r, StringAlignment.Center);
            g.Clip = clip;
            return;
        }

        if (holdP > 0)
        {
            // Hold-to-confirm: a warm fill grows from the left while held.
            using var path = Theme.Round(r, radius);
            var clip = g.Clip;
            g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
            using (var b = new SolidBrush(Theme.Danger))
                g.FillRectangle(b, r.X, r.Y, r.Width * holdP, r.Height);
            g.Clip = clip;
            fg = Color.White;
        }

        if (Focused && ShowFocusCues && !Static)
        {
            using var pen = new Pen(Kind == PillKind.Light || Selected ? Theme.LabelInk : Theme.Accent, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            using var path = Theme.Round(RectangleF.Inflate(r, -4, -4), Math.Max(0, radius - 4));
            g.DrawPath(pen, path);
        }

        if (Arrow != 0)
        {
            Theme.Chevron(g, r, Arrow, fg);
            return;
        }

        float x = r.X + (Align == StringAlignment.Near ? 16 : 0);
        var textRect = new RectangleF(x, r.Y, r.Width - (Align == StringAlignment.Near ? 28 : 0), r.Height);
        if (Icon is not null)
        {
            float iw = Icon.Width * IconScale, ih = Icon.Height * IconScale;
            float total = iw + 8 + Theme.Measure(Text, PillFont).Width;
            float ix = Align == StringAlignment.Near ? x : r.X + Math.Max(4, (r.Width - total) / 2);
            Theme.Sprite(g, Icon, new RectangleF(ix, r.Y + (r.Height - ih) / 2, iw, ih));
            textRect = new RectangleF(ix + iw + 8, r.Y, r.Right - (ix + iw + 8) - 8, r.Height);
        }
        var align = Icon is not null ? StringAlignment.Near : Align;
        if (Sub is null)
        {
            Theme.Text(g, holding && HoldingText is not null ? HoldingText : Text, PillFont, fg, textRect, align);
        }
        else
        {
            var top = new RectangleF(textRect.X, r.Y + 4, textRect.Width, r.Height / 2 - 2);
            var bottom = new RectangleF(textRect.X, r.Y + r.Height / 2 - 1, textRect.Width, r.Height / 2 - 4);
            Theme.Text(g, Text, PillFont, fg, top, align, StringAlignment.Far);
            Theme.Text(g, Sub, Theme.F(12, 0), fg == Theme.Ink ? Theme.LabelInk : Theme.Muted, bottom, align, StringAlignment.Near);
        }
    }
}

/// <summary>A small labelled value on a light background, like "Ability: Blaze". Clickable when it has a Click handler.</summary>
internal sealed class InfoPill : Drawn
{
    private string caption, value;
    public string Caption { get => caption; set { caption = value; Invalidate(); } }
    public string Value { get => value; set { this.value = value; Invalidate(); } }
    public Image? Icon { get; set; }
    public bool Clickable { get; set; }

    public InfoPill(string caption, string value = "")
    {
        this.caption = caption;
        this.value = value;
        Height = 54;
    }

    protected override void OnClick(EventArgs e)
    {
        if (Clickable)
            base.OnClick(e);
    }

    protected override bool IsButton => Clickable;
    protected override string SpokenText => $"{Caption}: {Value}";

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        Theme.Fill(g, r, 12, Clickable && Hover ? Theme.PillHover : Theme.Pill);
        float x = 14;
        if (Icon is not null)
        {
            Theme.Sprite(g, Icon, new RectangleF(x - 4, (Height - Icon.Height) / 2f, Icon.Width, Icon.Height));
            x += Icon.Width + 2;
        }
        Theme.Text(g, Caption, Theme.F(12, 1), Theme.LabelInk, new RectangleF(x, 6, Width - x - 30, 18), StringAlignment.Near, StringAlignment.Near);
        Theme.Text(g, Value, Theme.F(16.5f, 1), Theme.Ink, new RectangleF(x, 22, Width - x - (Clickable ? 30 : 10), Height - 26), StringAlignment.Near, StringAlignment.Near);
        if (Clickable)
            Theme.Chevron(g, new RectangleF(Width - 32, 0, 28, Height), 1, Theme.LabelInk, 2.5f);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        Cursor = Clickable ? Cursors.Hand : Cursors.Default;
        base.OnMouseEnter(e);
    }
}

/// <summary>A lavender panel with a darker title strip, like the panels in the mockups.</summary>
internal class Card : Panel
{
    public const int Head = 44;
    private string title;
    private string? right;

    public string Title { get => title; set { title = value; Invalidate(); } }
    public string? RightText { get => right; set { right = value; Invalidate(); } }
    public bool ShowHeader { get; }

    public Card(string title, bool header = true)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = Color.White;
        this.title = title;
        ShowHeader = header;
        Padding = new Padding(14, header ? Head + 12 : 14, 14, 14);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var g = e.Graphics;
        Theme.Smooth(g);
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        using var path = Theme.Round(r, 16);
        using (var b = new SolidBrush(Theme.Panel))
            g.FillPath(b, path);
        if (ShowHeader)
        {
            g.SetClip(path);
            using (var b = new SolidBrush(Theme.PanelHead))
                g.FillRectangle(b, 0, 0, Width, Head);
            g.ResetClip();
            Theme.Text(g, Title, Theme.F(15, 1), Color.White, new RectangleF(16, 0, Width - 32, Head));
            if (RightText is not null)
                Theme.Text(g, RightText, Theme.F(14, 1), Theme.Muted, new RectangleF(16, 0, Width - 32, Head), StringAlignment.Far);
        }
        using var pen = new Pen(Theme.PanelEdge, 2);
        g.DrawPath(pen, path);
    }

    /// <summary>The area inside the padding, where content goes.</summary>
    public Rectangle Inner => new(Padding.Left, Padding.Top, Width - Padding.Horizontal, Height - Padding.Vertical);
}

/// <summary>A see-through container (so the screen background shows through).</summary>
internal class Clear : Panel
{
    public Clear()
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Color.Transparent;
    }
}

/// <summary>A see-through row of controls that wraps.</summary>
internal class Flow : FlowLayoutPanel
{
    public Flow(bool wrap = true)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.Transparent;
        WrapContents = wrap;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
    }

    public T Add<T>(T c, int right = 8, int bottom = 8) where T : Control
    {
        c.Margin = new Padding(0, 0, right, bottom);
        Controls.Add(c);
        return c;
    }
}

internal static class W
{
    public static Label L(string text, float px = 14, int weight = 1, Color? color = null, int maxWidth = 0) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.F(px, weight),
        ForeColor = color ?? Color.White,
        BackColor = Color.Transparent,
        Margin = Padding.Empty,
        MaximumSize = maxWidth > 0 ? new Size(maxWidth, 0) : Size.Empty,
        UseMnemonic = false,
    };

    public static Pill P(string text, PillKind kind = PillKind.Light, EventHandler? click = null, float px = 15, int height = 44)
    {
        var p = new Pill(text, kind) { FontPx = px, Height = height };
        if (click is not null)
            p.Click += click;
        return p.Fit();
    }
}

/// <summary>A rounded search box with a magnifying glass.</summary>
internal sealed class SearchBox : Drawn
{
    public readonly TextBox Box;

    public SearchBox(string placeholder)
    {
        Height = 40;
        Cursor = Cursors.IBeam;
        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Pill,
            ForeColor = Theme.Ink,
            Font = Theme.F(14, 0),
            PlaceholderText = placeholder,
        };
        Controls.Add(Box);
        Click += (_, _) => Box.Focus();
    }

    public string Query => Box.Text.Trim();

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Box is null)
            return; // setting the height in the constructor lays out before the text box exists
        int h = Box.PreferredHeight;
        Box.SetBounds(38, (Height - h) / 2, Math.Max(10, Width - 54), h);
    }

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        Theme.Fill(g, r, r.Height / 2, Theme.Pill);
        using var pen = new Pen(Theme.Ink, 2.2f);
        float cy = Height / 2f;
        g.DrawEllipse(pen, 13, cy - 8, 12, 12);
        g.DrawLine(pen, 23, cy + 2, 28, cy + 7);
    }
}

/// <summary>One line in a <see cref="RowList"/>: a section heading or a pickable row.</summary>
internal sealed class ListRow
{
    public string Title = "";
    public string? Sub;
    public string? Chip;
    public Color ChipColor = Theme.Row;
    public Image? ChipIcon;
    public Image? Icon;
    /// <summary>Loads <see cref="Icon"/> only when the row is first drawn (for long lists of pictures).</summary>
    public Func<Image?>? IconLoader;
    /// <summary>Above 0: the picture is drawn this big on a small tile of its own (like the bag's pockets).</summary>
    public float IconSize;
    /// <summary>When the picture arrived (for fading it in).</summary>
    public double LoadedAt = -1;
    public string? Right;
    public bool Header;
    public object? Tag;
}

/// <summary>
/// A fast, hand-drawn scrolling list with section headings. Handles hundreds of rows (every move, every item).
/// </summary>
internal sealed class RowList : Drawn
{
    private List<ListRow> rows = [];
    private readonly List<float> tops = [];
    private float total, scroll;
    private int selected = -1, hover = -1;
    private bool draggingThumb, ensurePending;
    private float dragOffset;
    private const float Gap = 6, Bar = 12;
    private readonly System.Windows.Forms.Timer loader = new() { Interval = 10 };
    private bool waiting;

    public event Action<ListRow>? Picked;
    public event Action<ListRow>? Activated;

    public ListRow? Selected => selected >= 0 && selected < rows.Count ? rows[selected] : null;
    public int ChipWidth { get; set; } = 84;
    public string EmptyText { get; set; } = "Nothing matches.";

    public RowList()
    {
        TabStop = true;
        loader.Tick += (_, _) => LoadVisible();
    }

    /// <summary>
    /// Pictures load a few at a time after the list is drawn, so it opens at once with placeholders that fill in,
    /// instead of freezing (or showing a half-empty list) while every picture loads.
    /// </summary>
    private void LoadVisible()
    {
        var start = Motion.Now;
        bool more = false, fading = false;
        for (int i = 0; i < rows.Count; i++)
        {
            float y = tops[i] - scroll, h = RowHeight(rows[i]);
            if (y + h < 0)
                continue;
            if (y > Height)
                break;
            var row = rows[i];
            if (row.IconLoader is not null)
            {
                if (Motion.Now - start > 12)
                {
                    more = true;
                    continue;
                }
                try { row.Icon = row.IconLoader(); }
                catch { row.Icon = null; }
                row.IconLoader = null;
                row.LoadedAt = Motion.Now;
            }
            if (row.LoadedAt >= 0 && Motion.Now - row.LoadedAt < 200)
                fading = true;
        }
        Invalidate();
        if (!more && !fading)
        {
            waiting = false;
            loader.Stop();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            loader.Dispose();
        base.Dispose(disposing);
    }

    private static float RowHeight(ListRow r) => r.Header ? 34 : r.Sub is null ? 44 : 58;

    public void SetRows(IEnumerable<ListRow> list, Func<ListRow, bool>? select = null, bool keepScroll = false)
    {
        rows = list.ToList();
        tops.Clear();
        float y = 0;
        foreach (var r in rows)
        {
            tops.Add(y);
            y += RowHeight(r) + Gap;
        }
        total = y;
        selected = select is null ? -1 : rows.FindIndex(r => !r.Header && select(r));
        hover = -1;
        if (!keepScroll)
            scroll = 0;
        Clamp();
        if (!keepScroll)
            EnsureVisible(selected);
        Invalidate();
    }

    public void Select(Func<ListRow, bool> match)
    {
        selected = rows.FindIndex(r => !r.Header && match(r));
        EnsureVisible(selected);
        Invalidate();
    }

    private float MaxScroll => Math.Max(0, total - Height);
    private void Clamp() => scroll = Math.Clamp(scroll, 0, MaxScroll);

    private void EnsureVisible(int index)
    {
        if (index < 0)
            return;
        if (Height <= 0)
        {
            ensurePending = true; // not sized yet: scroll once it is
            return;
        }
        float top = tops[index], bottom = top + RowHeight(rows[index]);
        if (index > 0 && rows[index - 1].Header)
            top = tops[index - 1];
        if (top < scroll)
            scroll = top;
        else if (bottom > scroll + Height)
            scroll = bottom - Height + Gap;
        Clamp();
    }

    private int HitTest(Point p)
    {
        float y = p.Y + scroll;
        for (int i = 0; i < rows.Count; i++)
        {
            if (y >= tops[i] && y < tops[i] + RowHeight(rows[i]))
                return rows[i].Header ? -1 : i;
        }
        return -1;
    }

    protected override void Draw(Graphics g)
    {
        float width = Width - (total > Height ? Bar + 4 : 0);
        if (rows.Count == 0)
        {
            Theme.Text(g, EmptyText, Theme.F(15, 1), Theme.Muted, new RectangleF(8, 8, width - 16, 40), StringAlignment.Near, StringAlignment.Near);
            return;
        }
        for (int i = 0; i < rows.Count; i++)
        {
            float h = RowHeight(rows[i]);
            float y = tops[i] - scroll;
            if (y + h < 0)
                continue;
            if (y > Height)
                break;
            DrawRow(g, rows[i], new RectangleF(0, y, width, h), i == selected, i == hover);
        }
        if (total > Height)
        {
            var track = new RectangleF(Width - Bar + 3, 2, Bar - 6, Height - 4);
            Theme.Fill(g, track, 3, Theme.Track);
            Theme.Fill(g, Thumb(), 3, Theme.Muted);
        }
    }

    private RectangleF Thumb()
    {
        float trackH = Height - 4;
        float h = Math.Max(30, trackH * Height / total);
        float y = 2 + (trackH - h) * (MaxScroll <= 0 ? 0 : scroll / MaxScroll);
        return new RectangleF(Width - Bar + 3, y, Bar - 6, h);
    }

    private void DrawRow(Graphics g, ListRow row, RectangleF r, bool isSelected, bool isHover)
    {
        if (row.Header)
        {
            var titleWidth = Theme.Measure(row.Title, Theme.F(15, 1)).Width;
            Theme.Text(g, row.Title, Theme.F(15, 1), Color.White, new RectangleF(r.X + 4, r.Y, r.Width - 8, r.Height), StringAlignment.Near, StringAlignment.Far);
            if (row.Sub is not null)
                Theme.Text(g, row.Sub, Theme.F(12.5f, 0), Theme.Muted, new RectangleF(r.X + 14 + titleWidth, r.Y, r.Width - titleWidth - 20, r.Height - 2), StringAlignment.Near, StringAlignment.Far);
            return;
        }

        if (isSelected)
            Theme.FillSelected(g, r, 12);
        else
            Theme.Fill(g, r, 12, isHover ? Theme.PillHover : Theme.Pill);

        float x = r.X + 6;
        if (row.Chip is not null)
        {
            var chip = new RectangleF(x, r.Y + 6, ChipWidth, r.Height - 12);
            Theme.Fill(g, chip, 8, row.ChipColor);
            if (row.ChipIcon is not null)
            {
                Theme.Sprite(g, row.ChipIcon, new RectangleF(chip.X + 5, chip.Y + (chip.Height - 20) / 2, 20, 20));
                Theme.Text(g, row.Chip, Theme.F(12, 1), Color.White, new RectangleF(chip.X + 26, chip.Y, chip.Width - 28, chip.Height), StringAlignment.Center);
            }
            else
            {
                Theme.Text(g, row.Chip, Theme.F(12.5f, 1), Color.White, chip, StringAlignment.Center);
            }
            x += ChipWidth + 12;
        }
        else
        {
            x += 8;
        }
        if (row.IconSize > 0)
        {
            // A tile with the picture on it, the same size whether or not the picture has loaded yet.
            float t = Math.Min(row.IconSize + 10, r.Height - 8);
            var tile = new RectangleF(x, r.Y + (r.Height - t) / 2, t, t);
            Theme.Fill(g, tile, 10, isSelected ? Theme.AccentGlow : Theme.TrackLight);
            if (row.Icon is null && row.IconLoader is not null && !waiting)
            {
                waiting = true;
                loader.Start();
            }
            if (row.Icon is { } pic)
            {
                float s = Math.Min(row.IconSize, t - 6), scale = Math.Min(s / pic.Width, s / pic.Height);
                float w = pic.Width * scale, h = pic.Height * scale;
                float alpha = row.LoadedAt < 0 || !Motion.Enabled ? 1 : (float)Math.Clamp((Motion.Now - row.LoadedAt) / 200, 0, 1);
                var mode = g.InterpolationMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                using var attrs = new System.Drawing.Imaging.ImageAttributes();
                attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = alpha });
                var dest = new RectangleF(tile.X + (t - w) / 2, tile.Y + (t - h) / 2, w, h);
                g.DrawImage(pic, new[] { dest.Location, new PointF(dest.Right, dest.Top), new PointF(dest.Left, dest.Bottom) }, new RectangleF(0, 0, pic.Width, pic.Height), GraphicsUnit.Pixel, attrs);
                g.InterpolationMode = mode;
            }
            x += t + 12;
        }
        else if (row.Icon is null && row.IconLoader is not null)
        {
            // Placeholder while the picture loads: a soft block with a light sweep across it.
            var box = new RectangleF(x + 4, r.Y + 8, Math.Min(56, r.Height + 4), r.Height - 16);
            Theme.Fill(g, box, 8, isSelected ? Theme.AccentGlow : Theme.TrackLight);
            if (Motion.Enabled)
            {
                float phase = (float)(Motion.Now % 1100 / 1100.0);
                float sx = box.X - box.Width + phase * box.Width * 3;
                using var path = Theme.Round(box, 8);
                var clip = g.Clip;
                g.SetClip(path, System.Drawing.Drawing2D.CombineMode.Intersect);
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(sx, box.Y, box.Width, box.Height), Color.FromArgb(0, Color.White), Color.FromArgb(0, Color.White), 0f))
                {
                    var blend = new System.Drawing.Drawing2D.ColorBlend(3)
                    {
                        Colors = [Color.FromArgb(0, Color.White), Color.FromArgb(150, Color.White), Color.FromArgb(0, Color.White)],
                        Positions = [0f, 0.5f, 1f],
                    };
                    b.InterpolationColors = blend;
                    g.FillRectangle(b, sx, box.Y, box.Width, box.Height);
                }
                g.Clip = clip;
            }
            x += box.Width + 12;
            if (!waiting)
            {
                waiting = true;
                loader.Start();
            }
        }
        else if (row.Icon is not null)
        {
            float ih = Math.Min(row.Icon.Height, r.Height - 4), iw = row.Icon.Width * ih / row.Icon.Height;
            float alpha = row.LoadedAt < 0 || !Motion.Enabled ? 1 : (float)Math.Clamp((Motion.Now - row.LoadedAt) / 200, 0, 1);
            Theme.Sprite(g, row.Icon, new RectangleF(x - 4, r.Y + (r.Height - ih) / 2, iw, ih), alpha);
            x += iw + 4;
        }

        float rightWidth = row.Right is null ? 0 : Math.Max(56, Theme.Measure(row.Right, Theme.F(14, 1)).Width + 16);
        float titleW = r.Right - x - rightWidth - 10;
        if (row.Sub is null)
        {
            Theme.Text(g, row.Title, Theme.F(16, 1), Theme.Ink, new RectangleF(x, r.Y, titleW, r.Height));
        }
        else
        {
            Theme.Text(g, row.Title, Theme.F(16, 1), Theme.Ink, new RectangleF(x, r.Y + 6, titleW, 24), StringAlignment.Near, StringAlignment.Near);
            Theme.Text(g, row.Sub, Theme.F(12.5f, 0), Theme.LabelInk, new RectangleF(x, r.Y + 30, titleW, 22), StringAlignment.Near, StringAlignment.Near);
        }
        if (row.Right is not null)
            Theme.Text(g, row.Right, Theme.F(14, 1), Theme.Ink, new RectangleF(r.Right - rightWidth - 8, r.Y, rightWidth, r.Height), StringAlignment.Far);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll -= e.Delta / 120f * 64;
        Clamp();
        hover = HitTest(e.Location);
        Invalidate();
        base.OnMouseWheel(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (total > Height && e.X >= Width - Bar)
        {
            var thumb = Thumb();
            if (thumb.Contains(e.Location))
            {
                draggingThumb = true;
                dragOffset = e.Y - thumb.Y;
            }
            else
            {
                scroll += e.Y < thumb.Y ? -Height : Height;
                Clamp();
                Invalidate();
            }
            return;
        }
        int hit = HitTest(e.Location);
        if (hit >= 0)
        {
            selected = hit;
            Invalidate();
            Picked?.Invoke(rows[hit]);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (draggingThumb)
        {
            float trackH = Height - 4, h = Thumb().Height;
            float frac = (e.Y - dragOffset - 2) / Math.Max(1, trackH - h);
            scroll = frac * MaxScroll;
            Clamp();
            Invalidate();
            return;
        }
        int hit = HitTest(e.Location);
        Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        if (hit != hover)
        {
            hover = hit;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        draggingThumb = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = -1;
        base.OnMouseLeave(e);
    }

    protected override void OnDoubleClick(EventArgs e)
    {
        base.OnDoubleClick(e);
        if (Selected is { } row)
            Activated?.Invoke(row);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Clamp();
        if (ensurePending && Height > 0)
        {
            ensurePending = false;
            if (selected < 0 || (selected > 0 && rows[selected - 1].Header && tops[selected - 1] == 0))
                scroll = 0;
            else
                EnsureVisible(selected);
            Invalidate();
        }
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = e.KeyCode switch { Keys.Up => -1, Keys.Down => 1, Keys.PageUp => -8, Keys.PageDown => 8, Keys.Home => -100000, Keys.End => 100000, _ => 0 };
        if (step != 0)
        {
            MoveSelection(step);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Enter && Selected is { } row)
        {
            Activated?.Invoke(row);
            e.Handled = true;
        }
    }

    /// <summary>Moves the selection up or down, skipping headings. Used by the arrow keys and by search boxes.</summary>
    public void MoveSelection(int step)
    {
        var items = Enumerable.Range(0, rows.Count).Where(i => !rows[i].Header).ToList();
        if (items.Count == 0)
            return;
        int pos = items.IndexOf(selected);
        pos = pos < 0 ? (step > 0 ? 0 : items.Count - 1) : Math.Clamp(pos + step, 0, items.Count - 1);
        selected = items[pos];
        EnsureVisible(selected);
        Invalidate();
        Picked?.Invoke(rows[selected]);
    }
}
