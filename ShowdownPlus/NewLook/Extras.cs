using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>Small saved choices (settings.txt in the plugin's folder), one "name=value" per line.</summary>
internal static class Prefs
{
    private static string FileIn(string folder) => Path.Combine(folder, "settings.txt");

    public static string? Get(string folder, string key)
    {
        try
        {
            var file = FileIn(folder);
            if (!File.Exists(file))
                return null;
            foreach (var line in File.ReadAllLines(file))
            {
                int i = line.IndexOf('=');
                if (i > 0 && line[..i].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return line[(i + 1)..].Trim();
            }
        }
        catch { }
        return null;
    }

    public static void Set(string folder, string key, string value)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var file = FileIn(folder);
            var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : [];
            int at = lines.FindIndex(l => l.IndexOf('=') is > 0 and var i && l[..i].Trim().Equals(key, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                lines[at] = $"{key}={value}";
            else
                lines.Add($"{key}={value}");
            File.WriteAllLines(file, lines);
        }
        catch { }
    }
}

/// <summary>
/// The light highlight behind the tab that's on. It slides to the next tab instead of jumping.
/// The pills are <see cref="PillKind.Tab"/>; the owner draws this in its OnPaint.
/// </summary>
internal sealed class Glide(Control owner)
{
    private readonly List<Pill> pills = [];
    private Pill? target;
    private RectangleF now;
    private bool placed;

    public void Add(Pill p, Color hover)
    {
        p.Kind = PillKind.Tab;
        p.HoverFill = hover;
        pills.Add(p);
    }

    public void MoveTo(Pill p)
    {
        if (p == target && placed)
            return;
        var from = now;
        bool animate = placed && target is not null && target.Visible && p.Visible && Motion.Enabled;
        target = p;
        if (!animate)
        {
            Snap();
            return;
        }
        var to = (RectangleF)p.Bounds;
        Motion.Run(this, 300, t =>
        {
            now = Motion.Lerp(from, to, t);
            UpdateLit();
            owner.Invalidate(true);
        }, Snap);
    }

    /// <summary>After a layout change: puts the highlight back on its tab, unless it's sliding there now.</summary>
    public void Relayout()
    {
        if (!Motion.IsRunning(this))
            Snap();
    }

    /// <summary>Puts the highlight right on its tab.</summary>
    public void Snap()
    {
        if (target is null)
            return;
        Motion.Stop(this);
        now = target.Bounds;
        placed = true;
        UpdateLit();
        owner.Invalidate(true);
    }

    private void UpdateLit()
    {
        foreach (var p in pills)
        {
            var b = p.Bounds;
            float overlap = Math.Max(0, Math.Min(b.Right, now.Right) - Math.Max(b.Left, now.Left));
            p.Lit = p.Visible && overlap > b.Width * 0.5f;
        }
    }

    public void Draw(Graphics g)
    {
        if (!placed || target is null || !target.Visible || now.Width <= 2)
            return;
        var r = new RectangleF(now.X + 1, now.Y + 1, now.Width - 2, now.Height - 2);
        Theme.Fill(g, r, r.Height / 2, Theme.Pill);
    }
}

/// <summary>A row of tabs with a sliding highlight (the editor's Summary / Moves / ... row).</summary>
internal sealed class TabStrip : Flow
{
    public readonly Glide Glide;

    public TabStrip()
    {
        Glide = new Glide(this);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    public void AddTab(Pill p)
    {
        Glide.Add(p, Theme.Row);
        Add(p, 6, 6);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        Glide?.Relayout(); // null while the base constructor lays out
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Smooth(g);
        foreach (Control c in Controls)
        {
            if (!c.Visible)
                continue;
            var r = new RectangleF(c.Left + 1, c.Top + 1, c.Width - 2, c.Height - 2);
            Theme.Fill(g, r, r.Height / 2, Theme.Deep);
        }
        Glide.Draw(g);
    }
}

/// <summary>
/// The Pokémon picture that follows the mouse while dragging, tilting the way it's being moved.
/// The mouse goes straight through it, so dropping still works normally.
/// </summary>
internal sealed class DragGhost : Form
{
    private static readonly Color Key = Color.FromArgb(255, 0, 255);
    private readonly Image image;
    private readonly int scale;
    private float angle, lift;
    private Point last;

    public DragGhost(Image image, int scale)
    {
        this.image = image;
        this.scale = scale;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Key;
        TransparencyKey = Key;
        int d = (int)(Math.Sqrt(image.Width * image.Width + image.Height * image.Height) * scale) + 16;
        Size = new Size(d, d);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        last = Cursor.Position;
        Follow();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000; // layered, click-through, tool window, never takes focus
            return cp;
        }
    }

    /// <summary>Starts following the mouse. Call <see cref="Close"/> when the drag ends.</summary>
    public void Start()
    {
        Show();
        Motion.Loop(this, () =>
        {
            if (IsDisposed)
                return false;
            Follow();
            return true;
        });
    }

    private void Follow()
    {
        var p = Cursor.Position;
        float vx = p.X - last.X;
        last = p;
        // Lean into the movement, and settle back upright when the mouse stops.
        float target = Math.Clamp(vx * 1.6f, -22, 22);
        angle += (target - angle) * 0.25f;
        lift = Math.Min(1, lift + 0.15f);
        Location = new Point(p.X - Width / 2, p.Y - Height / 2 - 6);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Key);
        g.SmoothingMode = SmoothingMode.None;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        float s = scale * (0.9f + 0.12f * lift);
        float w = image.Width * s, h = image.Height * s;
        g.TranslateTransform(Width / 2f, Height / 2f);
        g.RotateTransform(angle);
        g.DrawImage(image, -w / 2, -h / 2, w, h);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Motion.Stop(this);
        base.OnFormClosed(e);
    }
}

/// <summary>
/// Covers the screen for a moment while a new screen grows out of the box space that was clicked.
/// </summary>
internal sealed class GrowOverlay : Control
{
    private readonly Bitmap before, after;
    private readonly RectangleF from;
    public float T;

    public GrowOverlay(Bitmap before, Bitmap after, RectangleF from)
    {
        this.before = before;
        this.after = after;
        this.from = from;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        Dock = DockStyle.Fill;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(before, 0, 0);
        using (var dim = new SolidBrush(Color.FromArgb((int)(90 * T), Theme.Bg)))
            g.FillRectangle(dim, ClientRectangle);
        var to = new RectangleF(0, 0, Width, Height);
        var r = Motion.Lerp(from, to, T);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.Round(r, Motion.Lerp(14, 0, T));
        g.SetClip(path);
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Clamp(T * 2.2f, 0, 1) });
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.DrawImage(after, Rectangle.Round(r), 0, 0, after.Width, after.Height, GraphicsUnit.Pixel, attrs);
        g.ResetClip();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            before.Dispose();
            after.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// "Save these changes?" with the Pokémon before and after, side by side, and what changed highlighted.
/// </summary>
internal sealed class CompareDialog : Form
{
    private sealed record Side(PKM Pk, Image? Sprite, string Name, string Line, string Ability, string Item, string Legal, bool IsLegal, int[] Stats, (string Name, Color Color)[] Moves);

    private readonly Side a, b;
    private readonly bool showNature, showAbility, showItem;
    private readonly Pill save, keep, never;
    public bool StopShowing { get; private set; }

    private CompareDialog(PKM before, PKM after)
    {
        showNature = after.Format >= 3;
        showAbility = after.Format >= 3;
        showItem = after.Format >= 2;
        a = Describe(before);
        b = Describe(after);

        Text = "Save changes";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        ForeColor = Color.White;
        ClientSize = new Size(880, 640);
        KeyPreview = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        save = W.P("Save it", PillKind.Accent, (_, _) => { DialogResult = DialogResult.OK; Close(); }, 16, 48);
        keep = W.P("Keep changing", PillKind.Light, (_, _) => { DialogResult = DialogResult.Cancel; Close(); }, 15, 48);
        never = W.P("Don't show this again", PillKind.Link, null, 14, 40);
        never.Click += (_, _) =>
        {
            StopShowing = !StopShowing;
            never.Text = (StopShowing ? "✓ " : "") + "Don't show this again";
            never.Fit();
        };
        Controls.AddRange([save, keep, never]);
        save.Location = new Point(ClientSize.Width - 24 - save.Width, ClientSize.Height - 24 - 48);
        keep.Location = new Point(save.Left - 12 - keep.Width, save.Top);
        never.Location = new Point(20, save.Top + 4);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4); // dark title bar, to match
        }
        catch { }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        save.Focus();
        if (Motion.Enabled)
        {
            Opacity = 0;
            Motion.Run(this, 180, t => { if (!IsDisposed) Opacity = t; });
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
        base.OnKeyDown(e);
    }

    private Side Describe(PKM pk)
    {
        var p = pk.Clone();
        p.ResetPartyStats();
        var species = ShowdownImporter.SpeciesName(p.Species);
        var name = p.IsNicknamed ? $"{p.Nickname} ({species})" : species;
        var nature = EditorPage.StatNature(p);
        var line = $"Lv. {p.CurrentLevel}" + (showNature && nature < GameInfo.Strings.natures.Length ? $" · {GameInfo.Strings.natures[nature]}" : "") + (p.IsShiny ? " · Shiny" : "");
        bool legal;
        try { legal = new LegalityAnalysis(p).Valid; }
        catch { legal = false; }
        var moves = Enumerable.Range(0, 4).Select(i => p.GetMove(i)).Select(m => m == 0
            ? ("—", Theme.EmptyTile)
            : (TeamData.MoveName(m), Theme.TypeColor(MoveInfo.GetType(m, p.Context)))).ToArray();
        return new Side(p, Sprites.Pokemon(p), name, line,
            ShowdownImporter.AbilityName(p.Ability),
            p.HeldItem == 0 ? "Nothing" : ItemIds.Name(p.HeldItem, p.Context),
            legal ? "✓ Legal" : "⚠ Not legal", legal, EditorPage.Stats(p), moves);
    }

    /// <summary>What changed, as plain lines (empty if nothing a person would notice).</summary>
    private List<string> Changes()
    {
        var list = new List<string>();
        void Add(string what, string x, string y) { if (x != y) list.Add($"{what}: {x} → {y}"); }
        Add("Name", a.Name, b.Name);
        Add(showNature ? "Level and nature" : "Level", a.Line, b.Line);
        if (showAbility)
            Add("Ability", a.Ability, b.Ability);
        if (showItem)
            Add("Holding", a.Item, b.Item);
        for (int i = 0; i < 6; i++)
            Add(EditorPage.StatNames[i], a.Stats[i].ToString(), b.Stats[i].ToString());
        for (int i = 0; i < 4; i++)
            Add($"Move {i + 1}", a.Moves[i].Name, b.Moves[i].Name);
        Add("Legality", a.Legal, b.Legal);
        return list;
    }

    /// <summary>
    /// Shows the before/after and returns true to save. Returns true straight away when nothing visible changed.
    /// </summary>
    public static bool Confirm(IWin32Window? owner, PKM before, PKM after, out bool stopShowing)
    {
        stopShowing = false;
        using var dlg = new CompareDialog(before, after);
        var changes = dlg.Changes();
        if (changes.Count == 0)
            return true;
        if (Shell.Answer is not null)
            return Shell.Answer($"Save these changes to {dlg.b.Name}?\n\n" + string.Join("\n", changes), true);
        bool ok = dlg.ShowDialog(owner) == DialogResult.OK;
        stopShowing = dlg.StopShowing;
        return ok;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Theme.Bg);
        Theme.Text(g, "Save these changes?", Theme.F(24, 2), Color.White, new RectangleF(24, 16, Width - 48, 36), StringAlignment.Near, StringAlignment.Near);
        Theme.Text(g, "Here it is before and after. What changed is in green.", Theme.F(14, 1), Theme.Muted, new RectangleF(24, 54, Width - 48, 22), StringAlignment.Near, StringAlignment.Near);

        int top = 88, bottom = ClientSize.Height - 24 - 48 - 18, gap = 44;
        int w = (ClientSize.Width - 48 - gap) / 2;
        var left = new RectangleF(24, top, w, bottom - top);
        var right = new RectangleF(24 + w + gap, top, w, bottom - top);
        DrawSide(g, left, "Before", a, null);
        DrawSide(g, right, "After", b, a);

        // An arrow between the two.
        float cx = left.Right + gap / 2f, cy = top + (bottom - top) / 2f;
        Theme.Fill(g, new RectangleF(cx - 17, cy - 17, 34, 34), 17, Theme.Accent);
        Theme.Chevron(g, new RectangleF(cx - 17, cy - 17, 34, 34), 1, Theme.Ink, 3);
    }

    private static readonly Color Changed = Theme.Accent;

    private void DrawSide(Graphics g, RectangleF r, string title, Side s, Side? old)
    {
        using (var path = Theme.Round(r, 16))
        using (var bg = new SolidBrush(Theme.Panel))
        {
            g.FillPath(bg, path);
            g.SetClip(path);
            using (var head = new SolidBrush(Theme.PanelHead))
                g.FillRectangle(head, r.X, r.Y, r.Width, 40);
            g.ResetClip();
            using var pen = new Pen(old is null ? Theme.PanelEdge : Theme.Accent, 2);
            g.DrawPath(pen, path);
        }
        Theme.Text(g, title, Theme.F(15, 1), Color.White, new RectangleF(r.X + 16, r.Y, r.Width - 32, 40));
        Color C(bool changed, Color normal) => changed ? Changed : normal;

        float x = r.X + 16, y = r.Y + 52;
        Theme.SpriteFit(g, s.Sprite, new RectangleF(x - 4, y, 110, 92), 2);
        float tx = x + 112, tw = r.Right - 16 - tx;
        Theme.Text(g, s.Name, Theme.F(19, 2), C(old is not null && old.Name != s.Name, Color.White), new RectangleF(tx, y, tw, 28), StringAlignment.Near, StringAlignment.Near);
        Theme.Text(g, s.Line, Theme.F(14, 1), C(old is not null && old.Line != s.Line, Theme.Muted), new RectangleF(tx, y + 30, tw, 22), StringAlignment.Near, StringAlignment.Near);
        var legal = new RectangleF(tx, y + 58, Theme.Measure(s.Legal, Theme.F(12.5f, 1)).Width + 20, 26);
        Theme.Fill(g, legal, 13, s.IsLegal ? Theme.C(0x1E6B45) : Theme.WarnInk);
        if (old is not null && old.IsLegal != s.IsLegal)
            Theme.Stroke(g, RectangleF.Inflate(legal, 2, 2), 15, Changed, 2);
        Theme.Text(g, s.Legal, Theme.F(12.5f, 1), Color.White, legal, StringAlignment.Center);
        y += 102;

        void Field(string caption, string value, bool changed)
        {
            Theme.Text(g, caption, Theme.F(12, 1), Theme.Muted, new RectangleF(x, y, 80, 22), StringAlignment.Near);
            Theme.Text(g, value, Theme.F(14.5f, 1), C(changed, Color.White), new RectangleF(x + 80, y, r.Right - 16 - x - 80, 22), StringAlignment.Near);
            y += 24;
        }
        if (showAbility)
            Field("Ability", s.Ability, old is not null && old.Ability != s.Ability);
        if (showItem)
            Field("Holding", s.Item, old is not null && old.Item != s.Item);
        y += 8;

        // Stats, as bars on the same scale on both sides.
        int max = Math.Max(1, Math.Max(a.Stats.Max(), b.Stats.Max()));
        for (int i = 0; i < 6; i++)
        {
            bool changed = old is not null && old.Stats[i] != s.Stats[i];
            Theme.Text(g, EditorPage.StatNames[i], Theme.F(12.5f, 1), Theme.Muted, new RectangleF(x, y, 70, 22), StringAlignment.Near);
            var track = new RectangleF(x + 72, y + 7, r.Right - 16 - x - 72 - 92, 9);
            Theme.Fill(g, track, 4.5f, Theme.Track);
            Theme.Fill(g, new RectangleF(track.X, track.Y, Math.Max(9, track.Width * s.Stats[i] / (max * 1.05f)), track.Height), 4.5f, changed ? Changed : Theme.Neutral);
            Theme.Text(g, s.Stats[i].ToString(), Theme.F(14, 1), C(changed, Color.White), new RectangleF(track.Right + 6, y, 40, 22), StringAlignment.Far);
            if (changed)
            {
                int d = s.Stats[i] - old!.Stats[i];
                Theme.Text(g, d > 0 ? $"+{d}" : $"{d}", Theme.F(12.5f, 1), d > 0 ? Theme.Up : Theme.Down, new RectangleF(track.Right + 48, y, 44, 22), StringAlignment.Near);
            }
            y += 25;
        }
        y += 10;

        // Moves, two by two.
        float mw = (r.Width - 32 - 8) / 2;
        for (int i = 0; i < 4; i++)
        {
            var m = new RectangleF(x + i % 2 * (mw + 8), y + i / 2 * 40, mw, 34);
            Theme.Fill(g, m, 10, s.Moves[i].Color);
            if (old is not null && old.Moves[i].Name != s.Moves[i].Name)
                Theme.Stroke(g, RectangleF.Inflate(m, 1, 1), 11, Changed, 3);
            Theme.Text(g, s.Moves[i].Name, Theme.F(13.5f, 1), Color.White, RectangleF.Inflate(m, -8, 0), StringAlignment.Center);
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}

/// <summary>
/// The first-time tour: everything goes dim except one thing, with a note next to it. Next / Back / Skip.
/// </summary>
internal sealed class Tour
{
    public sealed record Step(Func<Control?> Target, string Title, string Text);

    private readonly Shell shell;
    private readonly Form main;
    private readonly List<Step> steps;
    private readonly DimForm dim;
    private readonly Bubble bubble;
    private int index;
    private RectangleF hole;
    private bool closed;

    private static Tour? Open;

    private Tour(Shell shell, Form main, List<Step> steps)
    {
        this.shell = shell;
        this.main = main;
        this.steps = steps;
        dim = new DimForm { Owner = main };
        bubble = new Bubble(this) { Owner = dim };
        main.Move += Reposition;
        main.Resize += Reposition;
        main.FormClosing += (_, _) => Close();
    }

    public static void Start(Shell shell, List<Step> steps)
    {
        Open?.Close();
        if (shell.FindForm() is not { Visible: true } main || main.WindowState == FormWindowState.Minimized)
            return;
        var useful = steps.Where(s => s.Target() is not { } c || c.Visible).ToList();
        if (useful.Count == 0)
            return;
        var tour = new Tour(shell, main, useful);
        Open = tour;
        tour.dim.Show(main);
        tour.Go(0, false);
        tour.bubble.Show(tour.dim);
        if (Motion.Enabled)
        {
            tour.dim.Opacity = 0;
            Motion.Run(tour.dim, 250, t => { if (!tour.dim.IsDisposed) tour.dim.Opacity = 0.62 * t; });
        }
        tour.bubble.Activate();
    }

    private Rectangle ShellScreen => shell.RectangleToScreen(shell.ClientRectangle);

    private RectangleF HoleFor(Step s)
    {
        var c = s.Target();
        if (c is null || !c.Visible)
            return RectangleF.Empty;
        var r = c.RectangleToScreen(c.ClientRectangle);
        r.Inflate(8, 8);
        return r;
    }

    public void Next()
    {
        if (index >= steps.Count - 1)
            Close();
        else
            Go(index + 1, true);
    }

    public void Back()
    {
        if (index > 0)
            Go(index - 1, true);
    }

    private void Go(int i, bool animate)
    {
        index = i;
        var to = HoleFor(steps[i]);
        var from = hole;
        bubble.Set(steps[i], i, steps.Count);
        PlaceBubble(to);
        if (!animate || !Motion.Enabled || from.IsEmpty || to.IsEmpty)
        {
            SetHole(to);
            return;
        }
        Motion.Run(this, 320, t => SetHole(Motion.Lerp(from, to, t)));
    }

    private void SetHole(RectangleF screenRect)
    {
        if (closed)
            return;
        hole = screenRect;
        var area = ShellScreen;
        dim.Bounds = area;
        var region = new Region(new Rectangle(0, 0, area.Width, area.Height));
        if (!screenRect.IsEmpty)
        {
            var local = new RectangleF(screenRect.X - area.X, screenRect.Y - area.Y, screenRect.Width, screenRect.Height);
            using var path = Theme.Round(local, 16);
            region.Exclude(path);
        }
        var oldRegion = dim.Region;
        dim.Region = region;
        oldRegion?.Dispose();
        dim.Hole = screenRect.IsEmpty ? RectangleF.Empty : new RectangleF(screenRect.X - area.X, screenRect.Y - area.Y, screenRect.Width, screenRect.Height);
        dim.Invalidate();
    }

    private void PlaceBubble(RectangleF target)
    {
        var area = ShellScreen;
        var size = bubble.Size;
        Point at;
        if (target.IsEmpty)
        {
            at = new Point(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2);
        }
        else
        {
            int cx = (int)(target.X + target.Width / 2 - size.Width / 2f);
            if (target.Bottom + 14 + size.Height <= area.Bottom - 8)
                at = new Point(cx, (int)target.Bottom + 14);
            else if (target.Top - 14 - size.Height >= area.Top + 8)
                at = new Point(cx, (int)target.Top - 14 - size.Height);
            else if (target.Right + 14 + size.Width <= area.Right - 8)
                at = new Point((int)target.Right + 14, (int)(target.Y + target.Height / 2 - size.Height / 2f));
            else if (target.Left - 14 - size.Width >= area.Left + 8)
                at = new Point((int)target.Left - 14 - size.Width, (int)(target.Y + target.Height / 2 - size.Height / 2f));
            else
                at = new Point(cx, (int)target.Bottom - size.Height - 24); // a big target: sit inside it, near the bottom
        }
        at.X = Math.Clamp(at.X, area.Left + 8, Math.Max(area.Left + 8, area.Right - size.Width - 8));
        at.Y = Math.Clamp(at.Y, area.Top + 8, Math.Max(area.Top + 8, area.Bottom - size.Height - 8));
        bubble.Location = at;
    }

    private void Reposition(object? sender, EventArgs e)
    {
        if (closed)
            return;
        if (main.WindowState == FormWindowState.Minimized)
        {
            Close();
            return;
        }
        Motion.Stop(this);
        var to = HoleFor(steps[index]);
        SetHole(to);
        PlaceBubble(to);
    }

    public void Close()
    {
        if (closed)
            return;
        closed = true;
        Motion.Stop(this);
        main.Move -= Reposition;
        main.Resize -= Reposition;
        if (Open == this)
            Open = null;
        bubble.Close();
        dim.Close();
        main.Activate();
    }

    /// <summary>The see-through dark layer, with a hole where the thing being shown is.</summary>
    private sealed class DimForm : Form
    {
        public RectangleF Hole;

        public DimForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(8, 6, 28);
            Opacity = 0.62;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override bool ShowWithoutActivation => true;

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            if (Hole.IsEmpty)
                return;
            Theme.Smooth(e.Graphics);
            Theme.Stroke(e.Graphics, RectangleF.Inflate(Hole, 3, 3), 18, Theme.Accent, 4);
        }
    }

    /// <summary>The note: a title, a sentence or two, and the buttons.</summary>
    private sealed class Bubble : Form
    {
        private readonly Tour tour;
        private readonly Pill next, back, skip;
        private string title = "", text = "", count = "";

        public Bubble(Tour tour)
        {
            this.tour = tour;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Panel;
            KeyPreview = true;
            Size = new Size(400, 210);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            next = W.P("Next", PillKind.Accent, (_, _) => tour.Next(), 15, 42);
            back = W.P("Back", PillKind.Light, (_, _) => tour.Back(), 14, 42);
            skip = W.P("Skip the tour", PillKind.Link, (_, _) => tour.Close(), 13, 36);
            Controls.AddRange([next, back, skip]);
        }

        public void Set(Step s, int i, int total)
        {
            title = s.Title;
            text = s.Text;
            count = $"{i + 1} of {total}";
            next.Text = i == total - 1 ? "Got it!" : "Next";
            next.Fit();
            back.Visible = i > 0;
            skip.Visible = i < total - 1;
            using (var g = CreateGraphics())
            {
                var size = TextRenderer.MeasureText(g, text, Theme.F(14.5f, 0), new Size(Width - 40, 1000), TextFormatFlags.WordBreak);
                Height = 62 + size.Height + 74;
            }
            next.Location = new Point(Width - 20 - next.Width, Height - 20 - next.Height);
            back.Location = new Point(next.Left - 10 - back.Width, next.Top);
            skip.Location = new Point(12, next.Top + 3);
            using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), 18))
                Region = new Region(path);
            Invalidate();
            next.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Escape: tour.Close(); e.Handled = true; break;
                case Keys.Right: tour.Next(); e.Handled = true; break;
                case Keys.Left: tour.Back(); e.Handled = true; break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Theme.Panel);
            using (var pen = new Pen(Theme.Accent, 3))
            using (var path = Theme.Round(new RectangleF(1.5f, 1.5f, Width - 3, Height - 3), 17))
                g.DrawPath(pen, path);
            Theme.Text(g, title, Theme.F(19, 2), Color.White, new RectangleF(20, 16, Width - 110, 30), StringAlignment.Near, StringAlignment.Near);
            Theme.Text(g, count, Theme.F(12.5f, 1), Theme.Muted, new RectangleF(Width - 100, 20, 80, 24), StringAlignment.Far, StringAlignment.Near);
            TextRenderer.DrawText(g, text, Theme.F(14.5f, 0), new Rectangle(20, 54, Width - 40, Height - 54 - 70), Color.White, TextFormatFlags.WordBreak);
        }
    }
}
