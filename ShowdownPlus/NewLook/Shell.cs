using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>What the new look needs from PKHeX. The plugin provides it.</summary>
internal interface IHost
{
    SaveFile SAV { get; }
    bool HaX { get; }
    string Language { get; }
    /// <summary>Folder for files the plugin keeps (saved teams, settings).</summary>
    string DataFolder { get; }
    /// <summary>Tells PKHeX's own box view that slots changed.</summary>
    void SlotsChanged();
    void SaveToGame();
    void OpenSave();
    /// <summary>PKHeX's own save editors that this game has (Pokédex, event flags, trainer, bag…).</summary>
    IReadOnlyList<GameTool> GameTools();
    /// <summary>
    /// Opens one of PKHeX's own save editors, in the new look's colors. False if this game has no such editor.
    /// problem: what went wrong if the editor couldn't open.
    /// </summary>
    bool OpenTool(string id, out string? problem);
    void ShowClassic();
    /// <summary>Switches between legal mode and HaX (and remembers it). problem: why it couldn't.</summary>
    bool SetHaX(bool on, out string? problem);
}

/// <summary>One of PKHeX's own save editors. Id is its button's name in PKHeX.</summary>
internal sealed record GameTool(string Id, string Text, Image? Image = null);

/// <summary>
/// The whole new-look window: a top bar plus one screen at a time. It sits on top of PKHeX's own window,
/// which keeps running underneath (so everything PKHeX does still works, and Classic view is one click away).
/// </summary>
internal sealed class Shell : UserControl
{
    public IHost Host { get; }
    private readonly TopBar bar;
    private readonly Panel host;
    private readonly List<Screen> stack = [];
    private TeamData? data;

    public SaveFile SAV => Host.SAV;
    public TeamData Data => data ??= new TeamData(Host.SAV, Host.HaX);

    public Shell(IHost hostApp)
    {
        Host = hostApp;
        Dock = DockStyle.Fill;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        Font = Theme.F(14, 0);
        bar = new TopBar(this) { Dock = DockStyle.Top };
        host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Controls.Add(bar);
        Controls.Add(host);
        host.BringToFront();
    }

    public Screen? Current => stack.Count == 0 ? null : stack[^1];
    public TopBar Bar => bar;

    /// <summary>Starts over from the home screen, for example after a different save is opened.</summary>
    public void Reset()
    {
        data = null;
        foreach (var s in stack)
            s.Dispose();
        stack.Clear();
        host.Controls.Clear();
        Go(new HomeScreen(this));
        bar.UpdateInfo();
    }

    /// <param name="growFrom">Where on screen it was opened from (a box space): the new screen grows out of it.</param>
    public void Go(Screen screen, Rectangle? growFrom = null)
    {
        Bitmap? before = growFrom is not null && Motion.Enabled && Current is not null && host.Width > 0 && host.Height > 0 ? Snap(host) : null;
        if (Current is { } old)
            old.Visible = false;
        stack.Add(screen);
        screen.Body.ResumeLayout(false);
        host.Controls.Add(screen);
        screen.Visible = true;
        screen.BringToFront();
        screen.OnShown();
        bar.SetActive(screen.Section);
        screen.Focus();
        if (before is not null)
            GrowIn(screen, before, host.RectangleToClient(growFrom!.Value));
    }

    private static Bitmap Snap(Control c)
    {
        var bmp = new Bitmap(c.Width, c.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
        return bmp;
    }

    private void GrowIn(Screen screen, Bitmap before, Rectangle from)
    {
        Bitmap after;
        try
        {
            screen.PerformLayout();
            screen.Body.PerformLayout();
            after = Snap(screen);
        }
        catch
        {
            before.Dispose();
            return;
        }
        var overlay = new GrowOverlay(before, after, from);
        host.Controls.Add(overlay);
        overlay.BringToFront();
        Motion.Run(overlay, 280, t =>
        {
            overlay.T = t;
            overlay.Invalidate();
            overlay.Update();
        }, () =>
        {
            host.Controls.Remove(overlay);
            overlay.Dispose();
            screen.Focus();
        });
    }

    /// <summary>The guided tour of the home screen. Runs by itself the first time only.</summary>
    public void StartTour(bool force)
    {
        if (Answer is not null)
            return;
        if (!force && Prefs.Get(Host.DataFolder, "tour") == "done")
            return;
        if (!GoHome() || Current is not HomeScreen home)
            return;
        Prefs.Set(Host.DataFolder, "tour", "done");
        Tour.Start(this, home.TourSteps());
    }

    /// <summary>Starts the first-time tour once the window is up and showing the new look.</summary>
    public void TourSoon()
    {
        if (Answer is not null || Prefs.Get(Host.DataFolder, "tour") == "done")
            return;
        var timer = new System.Windows.Forms.Timer { Interval = 700 };
        int tries = 0;
        timer.Tick += (_, _) =>
        {
            if (++tries > 40 || IsDisposed)
            {
                timer.Dispose();
                return;
            }
            if (!Visible || FindForm() is not { Visible: true } f || f.WindowState == FormWindowState.Minimized || Form.ActiveForm != f)
                return;
            timer.Dispose();
            StartTour(false);
        };
        timer.Start();
    }

    /// <summary>Goes back one screen (the current one is closed).</summary>
    public void Back()
    {
        if (stack.Count <= 1)
            return;
        var top = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        host.Controls.Remove(top);
        top.Dispose();
        var now = stack[^1];
        now.Visible = true;
        now.BringToFront();
        now.OnShown();
        bar.SetActive(now.Section);
        bar.UpdateInfo();
    }

    /// <summary>Asks every open screen above home whether it's OK to leave, then goes home.</summary>
    public bool GoHome()
    {
        for (int i = stack.Count - 1; i >= 1; i--)
        {
            if (!stack[i].CanLeave())
                return false;
        }
        while (stack.Count > 1)
            Back();
        return true;
    }

    public void Navigate(string section)
    {
        switch (section)
        {
            case "pokemon":
                GoHome();
                break;
            case "teams":
                if (Current is TeamsScreen)
                    return;
                if (GoHome())
                    Go(new TeamsScreen(this));
                break;
            case "bag":
                if (Current is BagScreen)
                    return;
                if (GoHome())
                    Go(new BagScreen(this));
                break;
            case "trainer":
                if (Current is TrainerScreen)
                    return;
                if (GoHome())
                    Go(new TrainerScreen(this));
                break;
            case "more":
                if (Current is ToolsScreen)
                    return;
                if (GoHome())
                    Go(new ToolsScreen(this));
                break;
        }
    }

    /// <summary>
    /// Opens one of PKHeX's own save editors (dressed in the new look). If PKHeX's editor fails on this save,
    /// explains it in plain words instead of PKHeX's crash report.
    /// </summary>
    public bool OpenTool(string id, string name)
    {
        if (!Host.OpenTool(id, out var problem))
        {
            Say($"This game's save has no {name} to edit.");
            return false;
        }
        if (problem is not null)
        {
            Say(HasRealSave
                ? $"PKHeX's {name} window couldn't open this save.\n\nWhat PKHeX said: {problem}"
                : $"PKHeX's {name} window couldn't open, because no game save is open. PKHeX is showing an empty practice save, and it's missing what that window needs.\n\nOpen your game's save (\"Open my save\" at the top right), then try again.");
            return false;
        }
        Current?.OnShown();
        bar.UpdateInfo();
        Refresh();
        return true;
    }

    /// <summary>
    /// Legal mode or HaX. HaX asks first, since it lets you make things the real game wouldn't allow.
    /// Open screens are closed first (they were set up for the old mode), and the home screen starts over.
    /// </summary>
    public bool SetHaX(bool on)
    {
        if (Host.HaX == on)
            return true;
        if (on && !Ask(
                "Turn on HaX?\n\n" +
                "HaX lets you make Pokémon and items the real game wouldn't allow: any ability, moves it can't learn, " +
                "stats past the limits, any item in the bag, more than the game's limit.\n\n" +
                "Pokémon made this way may not work for trading or online battles. You can switch back to Legal any time, " +
                "and PKHeX will start in the mode you pick.", "HaX"))
            return false;
        if (!GoHome())
            return false;
        if (!Host.SetHaX(on, out var problem))
        {
            Say($"PKHeX couldn't switch to {(on ? "HaX" : "Legal")}." + (problem is null ? "" : $"\n\nWhat PKHeX said: {problem}"));
            bar.UpdateInfo();
            return false;
        }
        Reset();
        bar.ModePulse();
        return true;
    }

    /// <summary>Call after changing the save, so the top bar and PKHeX's own view catch up.</summary>
    public void SaveChanged()
    {
        SAV.State.Edited = true;
        Host.SlotsChanged();
        bar.UpdateInfo();
    }

    public void UpdateBar() => bar.UpdateInfo();

    /// <summary>For automated tests only: answers messages instead of showing them (text, is a question) → yes/no.</summary>
    internal static Func<string, bool, bool>? Answer;

    public static void Say(string text, string title = "PKHeX")
    {
        if (Answer is not null)
            Answer(text, false);
        else
            MessageBox.Show(text, title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public static bool Ask(string text, string title = "PKHeX") => Answer is not null
        ? Answer(text, true)
        : MessageBox.Show(text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>True when a real game save is open (not PKHeX's empty starter save).</summary>
    public bool HasRealSave => SAV.State.Exportable;
}

/// <summary>The dark bar across the top: logo, sections, which save is open, Save and Classic view.</summary>
internal sealed class TopBar : Panel
{
    private readonly Shell shell;
    private readonly List<(string Id, Pill Pill)> nav = [];
    private readonly Pill info, save, classic, help, legal, hax;
    private readonly Glide glide;

    public Pill? NavPill(string id) => nav.FirstOrDefault(n => n.Id == id).Pill;
    public Pill SavePill => save;
    public Pill ClassicPill => classic;
    public Pill HelpPill => help;
    public Pill LegalPill => legal;
    public Pill HaXPill => hax;

    public TopBar(Shell shell)
    {
        this.shell = shell;
        Height = 72;
        DoubleBuffered = true;
        BackColor = Theme.Bar;
        glide = new Glide(this);

        foreach (var (id, text) in new[] { ("pokemon", "My Pokémon"), ("teams", "Teams"), ("bag", "Bag"), ("trainer", "Trainer"), ("more", "More") })
        {
            var p = new Pill(text, PillKind.Link) { FontPx = 16 };
            p.Fit();
            p.Click += (_, _) => shell.Navigate(id);
            glide.Add(p, Theme.Deep);
            nav.Add((id, p));
            Controls.Add(p);
        }
        info = new Pill("", PillKind.Dark) { Static = true, FontPx = 14, Weight = 1, Cursor = Cursors.Default, TabStop = false };
        save = new Pill("Save to my game", PillKind.Accent) { FontPx = 15 };
        save.Click += (_, _) =>
        {
            if (shell.HasRealSave)
                shell.Host.SaveToGame();
            else
                shell.Host.OpenSave();
            UpdateInfo();
        };
        classic = new Pill("Classic view", PillKind.Outline) { FontPx = 14 };
        classic.Click += (_, _) => shell.Host.ShowClassic();
        help = new Pill("? Help", PillKind.Link) { FontPx = 14, AccessibleName = "Help: show me around" };
        help.Click += (_, _) => shell.StartTour(true);
        // Legal | HaX: two halves of one switch. The one that's on is lit.
        legal = new Pill("Legal", PillKind.Dark) { FontPx = 14, Height = 36, AccessibleName = "Legal mode: only what the game allows" };
        hax = new Pill("HaX", PillKind.Dark) { FontPx = 14, Height = 36, AccessibleName = "HaX mode: anything goes" };
        legal.Click += (_, _) => shell.SetHaX(false);
        hax.Click += (_, _) => shell.SetHaX(true);
        Controls.AddRange([info, save, classic, help, legal, hax]);
        SetActive("pokemon");
    }

    /// <summary>Shows where the mode just changed.</summary>
    public void ModePulse() => (shell.Host.HaX ? hax : legal).Pulse();

    public void SetActive(string section)
    {
        if (nav.FirstOrDefault(n => n.Id == section).Pill is { } p)
            glide.MoveTo(p);
    }

    public void UpdateInfo()
    {
        var sav = shell.SAV;
        if (!shell.HasRealSave)
        {
            info.Text = "No game save open";
            save.Text = "Open my save";
        }
        else
        {
            var list = GameInfo.Strings.gamelist;
            var game = (int)sav.Version < list.Length && !string.IsNullOrWhiteSpace(list[(int)sav.Version]) ? list[(int)sav.Version] : sav.Version.ToString();
            info.Text = string.IsNullOrWhiteSpace(sav.OT) ? game : $"{game} · {sav.OT}";
            if (sav.State.Edited)
                info.Text += " · not saved yet";
            save.Text = "Save to my game";
        }
        var tools = shell.Host.GameTools();
        foreach (var (id, p) in nav)
        {
            p.Visible = id switch
            {
                "bag" => (sav.HasParty && sav is not SAV4BR) || sav is SAV7b || tools.Any(t => t.Id == "B_OpenItemPouch"),
                "trainer" => sav.HasParty || sav is SAV7b || tools.Any(t => t.Id == "B_OpenTrainerInfo"),
                "more" => tools.Any(t => ToolsScreen.Listed(t.Id)),
                _ => true,
            };
        }
        bool on = shell.Host.HaX;
        legal.Selected = !on;
        hax.Chip = on ? Theme.Orange : null; // HaX lights up orange, as a gentle "careful"
        hax.ChipInk = Theme.Ink;
        legal.Fit();
        hax.Fit();
        legal.Width = hax.Width = Math.Max(legal.Width, hax.Width) + 6;
        info.Fit();
        save.Fit();
        classic.Fit();
        help.Fit();
        PerformLayout();
        Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (info is null)
            return;
        int x = 150, y = (Height - 44) / 2;
        foreach (var (_, p) in nav)
        {
            if (!p.Visible)
                continue;
            p.Location = new Point(x, y);
            x += p.Width + 4;
        }
        help.Location = new Point(x + 6, y);
        x = help.Right;
        int my = (Height - legal.Height) / 2;
        legal.Location = new Point(x + 14, my);
        hax.Location = new Point(legal.Right + 2, my);
        x = hax.Right;
        glide.Relayout();
        int right = Width - 20;
        classic.Location = new Point(right - classic.Width, y);
        right = classic.Left - 10;
        save.Location = new Point(right - save.Width, y);
        right = save.Left - 10;
        info.Location = new Point(right - info.Width, y);
        info.Visible = info.Left > x + 10;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        using (var pen = new Pen(Theme.BarLine, 2))
            g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        glide.Draw(g);
        // Logo: a simple ball outline and the program name.
        using (var pen = new Pen(Theme.Accent, 3))
        {
            float cy = Height / 2f;
            g.DrawEllipse(pen, 24, cy - 13, 26, 26);
            g.DrawLine(pen, 24, cy, 50, cy);
            using var b = new SolidBrush(Theme.Bar);
            g.FillEllipse(b, 32.5f, cy - 4.5f, 9, 9);
            g.DrawEllipse(pen, 32.5f, cy - 4.5f, 9, 9);
        }
        Theme.Text(g, "PKHeX", Theme.F(22, 2), Color.White, new RectangleF(58, 0, 100, Height));
    }
}

/// <summary>One full screen in the new look, with a footer bar at the bottom.</summary>
internal abstract class Screen : UserControl
{
    protected readonly Shell Shell;
    public readonly Clear Body;
    public readonly FooterBar Footer;

    /// <summary>Which top-bar section this screen belongs to.</summary>
    public virtual string Section => "pokemon";

    protected SaveFile SAV => Shell.SAV;

    protected Screen(Shell shell)
    {
        Shell = shell;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        ForeColor = Color.White;
        Dock = DockStyle.Fill;
        Footer = new FooterBar { Dock = DockStyle.Bottom };
        Body = new Clear { Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 18) };
        Body.SuspendLayout(); // until the screen is fully built; Shell.Go resumes it
        Controls.Add(Footer);
        Controls.Add(Body);
        Body.BringToFront();
        Body.Layout += (_, _) => LayoutBody();
    }

    /// <summary>Called whenever this screen becomes the visible one (including coming back to it).</summary>
    public virtual void OnShown() { }

    /// <summary>Return false to stay (for example, to keep unsaved changes).</summary>
    public virtual bool CanLeave() => true;

    protected virtual void LayoutBody() { }

    /// <summary>Space inside the body's padding.</summary>
    protected Rectangle Area => new(Body.Padding.Left, Body.Padding.Top,
        Math.Max(0, Body.Width - Body.Padding.Horizontal), Math.Max(0, Body.Height - Body.Padding.Vertical));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.Bg);
        Theme.Smooth(e.Graphics);
        Theme.Rings(e.Graphics, new Rectangle(0, 0, Width, Height - Footer.Height));
    }
}

/// <summary>The dark strip along the bottom of a screen: links on the left, buttons on the right.</summary>
internal sealed class FooterBar : Panel
{
    private readonly Flow left = new(false), right = new(false);

    public FooterBar()
    {
        Height = 68;
        BackColor = Theme.Bar;
        DoubleBuffered = true;
        left.AutoSize = right.AutoSize = true;
        left.AutoSizeMode = right.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Controls.Add(left);
        Controls.Add(right);
    }

    public T AddLeft<T>(T c) where T : Control { left.Add(c, 8, 0); PerformLayout(); return c; }
    public T AddRight<T>(T c) where T : Control { right.Add(c, 0, 0); c.Margin = new Padding(10, 0, 0, 0); PerformLayout(); return c; }

    public void ClearAll()
    {
        left.Controls.Clear();
        right.Controls.Clear();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        left.Location = new Point(24, (Height - left.Height) / 2);
        right.Location = new Point(Width - 24 - right.Width, (Height - right.Height) / 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(Theme.BarLine, 2);
        e.Graphics.DrawLine(pen, 0, 0, Width, 0);
    }
}
