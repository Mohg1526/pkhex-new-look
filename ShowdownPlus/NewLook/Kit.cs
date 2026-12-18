using PKHeX.Core;

namespace ShowdownPlus.NewLook;

// The pieces the rebuilt "More" editors are made of. Each editor (a ToolDef) is just a description:
// tabs (Parts) of lists, fields and one-click actions, reading and writing a working copy of the save.
// Nothing reaches the real save until Save, so Undo works for everything, and anything a save
// doesn't have is left out instead of crashing.

/// <summary>One of PKHeX's editors, rebuilt in the new look.</summary>
internal sealed class ToolDef
{
    /// <summary>PKHeX's button for the same editor (for the "PKHeX's own window" link).</summary>
    public required string Id;
    public required string Title;
    public required string Help;
    /// <summary>Makes the tabs, reading and writing the working copy it's given.</summary>
    public required Func<SaveFile, List<Part>> Build;
    /// <summary>Offer PKHeX's own window for the details this page leaves out.</summary>
    public bool Classic = true;
}

internal enum FieldKind { Toggle, Number, Pick, Text, Info }

/// <summary>One thing you can see or change: a yes/no, a number, a choice, a name, or just information.</summary>
internal sealed class Field
{
    public required string Label;
    public string? Help;
    public FieldKind Kind;
    public Func<bool>? GetOn;
    public Action<bool>? SetOn;
    public string OnText = "Yes", OffText = "No";
    public Func<long>? GetNum;
    public Action<long>? SetNum;
    public long Min, Max = 9999;
    public Func<int>? GetPick;
    public Action<int>? SetPick;
    public IReadOnlyList<string> Options = [];
    public Func<string>? GetText;
    public Action<string>? SetText;
    public int MaxLength = 12;
    public Func<string>? GetInfo;

    public static Field Toggle(string label, Func<bool> get, Action<bool> set, string on = "Yes", string off = "No", string? help = null) =>
        new() { Label = label, Kind = FieldKind.Toggle, GetOn = get, SetOn = set, OnText = on, OffText = off, Help = help };
    public static Field Number(string label, Func<long> get, Action<long> set, long max, string? help = null, long min = 0) =>
        new() { Label = label, Kind = FieldKind.Number, GetNum = get, SetNum = set, Max = max, Min = min, Help = help };
    public static Field Pick(string label, Func<int> get, Action<int> set, IReadOnlyList<string> options, string? help = null) =>
        new() { Label = label, Kind = FieldKind.Pick, GetPick = get, SetPick = set, Options = options, Help = help };
    public static Field Text(string label, Func<string> get, Action<string> set, int maxLength, string? help = null) =>
        new() { Label = label, Kind = FieldKind.Text, GetText = get, SetText = set, MaxLength = maxLength, Help = help };
    public static Field Info(string label, Func<string> get, string? help = null) =>
        new() { Label = label, Kind = FieldKind.Info, GetInfo = get, Help = help };

    /// <summary>Whether this save can show it at all (reading it doesn't fail).</summary>
    public bool Works()
    {
        try
        {
            switch (Kind)
            {
                case FieldKind.Toggle: _ = GetOn!(); break;
                case FieldKind.Number: _ = GetNum!(); break;
                case FieldKind.Pick: _ = GetPick!(); break;
                case FieldKind.Text: _ = GetText!(); break;
                case FieldKind.Info: _ = GetInfo!(); break;
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Short text for a list's right side.</summary>
    public string Short()
    {
        try
        {
            return Kind switch
            {
                FieldKind.Toggle => GetOn!() ? "✓ " + OnText : OffText,
                FieldKind.Number => GetNum!().ToString("N0"),
                FieldKind.Pick => GetPick!() is var i && i >= 0 && i < Options.Count ? Options[i] : "—",
                FieldKind.Text => GetText!(),
                _ => GetInfo!(),
            };
        }
        catch { return "—"; }
    }
}

/// <summary>A one-click change. Run does it to the working copy and says what happened (null: nothing to say).</summary>
internal sealed class Act
{
    public required string Name;
    public string? Help;
    public required Func<string?> Run;
    /// <summary>Asked before running (for big changes).</summary>
    public string? Confirm;
    /// <summary>Can be pressed again after running.</summary>
    public bool Repeat;
    /// <summary>False for buttons that only copy or export something: the save isn't changed, so there's nothing to keep.</summary>
    public bool Changes = true;
    /// <summary>Return this from Run when nothing happened (for example, a file picker was cancelled).</summary>
    public static readonly string Nothing = new('\0', 1);
}

/// <summary>A row in a list tab.</summary>
internal sealed class Entry
{
    public required string Name;
    public string? Sub;
    public string? Group;
    public Func<Image?>? Icon;
    public List<Field> Fields = [];
    public List<Act> Actions = [];
    /// <summary>Extra words the search box finds it by.</summary>
    public string? Search;
    /// <summary>The list's right side (default: the first field's value).</summary>
    public Func<string>? Right;
}

/// <summary>One tab of an editor.</summary>
internal abstract class Part(string title)
{
    public string Title { get; } = title;
    public KitScreen Page = null!;
    public abstract Control Create();
    /// <summary>Values may have changed (an action ran): show them again.</summary>
    public virtual void Reload() { }
}

/// <summary>
/// The page for one rebuilt editor: a title, tabs, and Save / Undo. Works on a copy of the save.
/// </summary>
internal sealed class KitScreen : Screen
{
    private readonly ToolDef def;
    private readonly Label title = W.L("", 22, 2), help = W.L("", 14, 1, Theme.Muted);
    private readonly TabStrip tabs = new();
    private readonly List<(Part Part, Pill Pill)> tabPills = [];
    private readonly Clear host = new();
    private readonly Pill save, undo;
    private readonly Pill? classic;
    private Control? content;
    private Part? current;
    private List<Part> parts = [];
    private bool dirty;

    public SaveFile Work { get; private set; } = null!;
    public override string Section => "more";
    public bool Dirty => dirty;
    /// <summary>Why the page couldn't be built (null when it was).</summary>
    public string? Problem { get; private set; }
    public IReadOnlyList<Part> Parts => parts;
    public new Shell Shell => base.Shell;

    public KitScreen(Shell shell, ToolDef def) : base(shell)
    {
        this.def = def;
        title.Text = def.Title;
        help.Text = def.Help;
        Body.Controls.AddRange([title, help, tabs, host]);

        Footer.AddLeft(W.P("‹ Back to More", PillKind.Link, (_, _) => { if (CanLeave()) { dirty = false; Shell.Back(); } }));
        if (def.Classic && Shell.Host.GameTools().Any(t => t.Id == def.Id))
            classic = Footer.AddLeft(W.P("Every detail: PKHeX's own window", PillKind.Link, (_, _) => OpenClassic()));
        undo = Footer.AddRight(W.P("Undo changes", PillKind.Link, (_, _) => Rebuild(), 15));
        save = Footer.AddRight(W.P("Save", PillKind.Accent, (_, _) => Save(), 16));
        Rebuild();
    }

    /// <summary>Starts again from the save as it is now.</summary>
    private void Rebuild()
    {
        var keep = current?.Title;
        foreach (var t in tabPills)
            t.Pill.Dispose();
        tabPills.Clear();
        tabs.Controls.Clear();
        content?.Dispose();
        content = null;
        current = null;
        dirty = false;
        string? failed = null;
        try
        {
            Work = SAV.Clone();
            parts = def.Build(Work);
        }
        catch (Exception e)
        {
            parts = [];
            failed = e.Message;
        }
        Problem = failed;
        foreach (var p in parts)
        {
            p.Page = this;
            var pill = new Pill(p.Title, PillKind.Dark) { FontPx = 15, Height = 40 };
            pill.Fit();
            var part = p;
            pill.Click += (_, _) => ShowPart(part);
            tabPills.Add((p, pill));
            tabs.AddTab(pill);
        }
        tabs.Visible = parts.Count > 1;
        if (parts.Count == 0)
        {
            var card = new Card(def.Title);
            var msg = W.L(Shell.HasRealSave
                ? "This save doesn't have anything here that this page can show." + (failed is null ? "" : $"\n\nWhat PKHeX said: {failed}")
                : "PKHeX's empty practice save doesn't have this yet. Open your game's save (\"Open my save\" at the top right) to see your own.", 15, 1, Theme.Muted);
            card.Controls.Add(msg);
            card.Layout += (_, _) =>
            {
                msg.MaximumSize = new Size(card.Inner.Width, 0);
                msg.Location = card.Inner.Location;
                card.Height = msg.Bottom + card.Padding.Bottom + 4;
            };
            content = card;
            host.Controls.Add(card);
            card.Width = 700;
        }
        else
            ShowPart(parts.FirstOrDefault(p => p.Title == keep) ?? parts[0]);
        UpdateButtons();
        Body.PerformLayout();
    }

    internal void ShowPart(Part p)
    {
        if (current == p && content is not null)
            return;
        content?.Dispose();
        current = p;
        try { content = p.Create(); }
        catch (Exception e) { content = W.L("This part couldn't be shown: " + e.Message, 15, 1, Theme.Warn); }
        content.Dock = DockStyle.Fill;
        host.Controls.Add(content);
        tabs.Glide.MoveTo(tabPills.First(t => t.Part == p).Pill);
        Body.PerformLayout();
    }

    /// <summary>Parts call this after changing the working copy.</summary>
    public void Changed()
    {
        dirty = true;
        UpdateButtons();
    }

    /// <summary>After an action: every tab shows the new values.</summary>
    public void ReloadAll()
    {
        foreach (var p in parts)
            p.Reload();
    }

    private void UpdateButtons()
    {
        save.Enabled = dirty;
        undo.Visible = dirty;
        save.Text = dirty ? "Save" : "Saved";
        save.Fit();
        Footer.PerformLayout();
    }

    internal bool Save()
    {
        try { SAV.CopyChangesFrom(Work); }
        catch (Exception e)
        {
            Shell.Say($"This save wouldn't take the changes.\n\nWhat PKHeX said: {e.Message}", def.Title);
            return false;
        }
        Shell.SaveChanged();
        dirty = false;
        UpdateButtons();
        save.Pulse();
        return true;
    }

    public override bool CanLeave()
    {
        if (!dirty)
            return true;
        if (Shell.Ask($"Keep the changes to {def.Title}?\n\nYes saves them. No throws them away."))
            return Save();
        return true;
    }

    private void OpenClassic()
    {
        if (dirty && !CanLeave())
            return;
        Shell.OpenTool(def.Id, def.Title);
        Rebuild();
    }

    public override void OnShown()
    {
        if (!dirty)
            Rebuild();
    }

    protected override void LayoutBody()
    {
        var a = Area;
        title.Location = new Point(a.X, a.Y);
        help.MaximumSize = new Size(Math.Min(a.Width, 1000), 0);
        help.Location = new Point(a.X + 2, title.Bottom + 2);
        int top = help.Bottom + 14;
        if (tabs.Visible)
        {
            var size = tabs.GetPreferredSize(new Size(a.Width, 0));
            tabs.AutoSize = false;
            tabs.SetBounds(a.X, top, Math.Min(a.Width, size.Width), size.Height);
            top = tabs.Bottom + 14;
        }
        host.SetBounds(a.X, top, a.Width, Math.Max(100, a.Bottom - top));
        if (content is Card c && !c.Dock.HasFlag(DockStyle.Fill))
            c.Location = Point.Empty;
    }
}

/// <summary>Shows and changes one <see cref="Field"/>: a caption, then pills, a number box or a choice list.</summary>
internal sealed class FieldView : Clear
{
    private readonly Field f;
    private readonly KitScreen page;
    private readonly Label caption, help;
    private readonly List<Pill> pills = [];
    private FieldBox? box;
    private RowList? list;
    private Label? info;
    private bool loading;

    public FieldView(Field f, KitScreen page)
    {
        this.f = f;
        this.page = page;
        caption = W.L(f.Label, 15, 2);
        help = W.L(f.Help ?? "", 13, 1, Theme.Muted);
        help.Visible = f.Help is not null;
        Controls.AddRange([caption, help]);
        switch (f.Kind)
        {
            case FieldKind.Toggle:
                AddPill(f.OnText, () => Set(() => f.SetOn!(true)));
                AddPill(f.OffText, () => Set(() => f.SetOn!(false)));
                break;
            case FieldKind.Number:
                box = new FieldBox(f.Label);
                box.Box.KeyPress += (_, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && !(e.KeyChar == '-' && f.Min < 0)) e.Handled = true; };
                box.Box.MaxLength = 12;
                box.Box.TextChanged += (_, _) => TypedNumber();
                Controls.Add(box);
                AddPill("−", () => Step(-1));
                AddPill("+", () => Step(1));
                AddPill($"Most ({f.Max:N0})", () => SetNumber(f.Max));
                AddPill(f.Min == 0 ? "None" : $"Least ({f.Min:N0})", () => SetNumber(f.Min));
                caption.Visible = false;
                break;
            case FieldKind.Pick when f.Options.Count <= 8:
                for (int i = 0; i < f.Options.Count; i++)
                {
                    int k = i;
                    AddPill(f.Options[i], () => Set(() => f.SetPick!(k)));
                }
                break;
            case FieldKind.Pick:
                list = new RowList { EmptyText = "" };
                list.Picked += r => { if (!loading && r.Tag is int k) Set(() => f.SetPick!(k)); };
                Controls.Add(list);
                break;
            case FieldKind.Text:
                box = new FieldBox(f.Label);
                box.Box.MaxLength = Math.Max(1, f.MaxLength);
                box.Box.TextChanged += (_, _) => { if (!loading) Set(() => f.SetText!(box.Box.Text), reload: false); };
                Controls.Add(box);
                caption.Visible = false;
                break;
            case FieldKind.Info:
                info = W.L("", 15, 1);
                Controls.Add(info);
                break;
        }
        Reload();
    }

    private void AddPill(string text, Action click)
    {
        var p = W.P(text, PillKind.Dark, (_, _) => click(), 15, 40);
        p.Width += 12;
        pills.Add(p);
        Controls.Add(p);
    }

    private void Set(Action write, bool reload = true)
    {
        try { write(); }
        catch (Exception e)
        {
            Shell.Say($"This save wouldn't take that.\n\nWhat PKHeX said: {e.Message}", f.Label);
        }
        page.Changed();
        if (reload)
            Reload();
        Changed?.Invoke();
    }

    /// <summary>After a change (so a list can show the new value).</summary>
    public event Action? Changed;

    private long Now() { try { return f.GetNum!(); } catch { return 0; } }

    private void Step(int by) => SetNumber(Math.Clamp(Now() + by, f.Min, f.Max));

    private void SetNumber(long v) => Set(() => f.SetNum!(Math.Clamp(v, f.Min, f.Max)));

    private void TypedNumber()
    {
        if (loading || box is null)
            return;
        if (!long.TryParse(box.Box.Text.Trim(), out var v))
            return;
        if (v > f.Max || v < f.Min)
        {
            help.Text = $"Pick a number from {f.Min:N0} to {f.Max:N0}.";
            help.ForeColor = Theme.Warn;
            help.Visible = true;
            return;
        }
        help.Text = f.Help ?? "";
        help.ForeColor = Theme.Muted;
        help.Visible = f.Help is not null;
        Set(() => f.SetNum!(v), reload: false);
    }

    public void Reload()
    {
        loading = true;
        try
        {
            switch (f.Kind)
            {
                case FieldKind.Toggle:
                    bool on = Safe(() => f.GetOn!());
                    pills[0].Selected = on;
                    pills[1].Selected = !on;
                    break;
                case FieldKind.Number:
                    var text = Now().ToString();
                    if (box!.Box.Text != text && !box.Box.Focused)
                        box.Box.Text = text;
                    break;
                case FieldKind.Pick:
                    int at = Safe(() => f.GetPick!());
                    if (list is null)
                        for (int i = 0; i < pills.Count; i++)
                            pills[i].Selected = i == at;
                    else
                        list.SetRows(f.Options.Select((o, i) => new ListRow { Title = o, Tag = i, Right = i == at ? "✓" : null }), r => r.Tag is int k && k == at, keepScroll: true);
                    break;
                case FieldKind.Text:
                    var t = Safe(() => f.GetText!()) ?? "";
                    if (box!.Box.Text != t)
                        box.Box.Text = t;
                    break;
                case FieldKind.Info:
                    info!.Text = Safe(() => f.GetInfo!()) ?? "";
                    break;
            }
        }
        finally { loading = false; }
        PerformLayout();
    }

    private static T? Safe<T>(Func<T> get)
    {
        try { return get(); }
        catch { return default; }
    }

    /// <summary>Lays itself out at a width and returns the height it needs.</summary>
    public int Fit(int width)
    {
        int y = 0;
        if (caption.Visible)
        {
            caption.MaximumSize = new Size(width, 0);
            caption.Location = new Point(0, 0);
            y = caption.Bottom + 6;
        }
        if (box is not null)
        {
            int boxW = f.Kind == FieldKind.Number ? Math.Min(260, width) : Math.Min(420, width);
            box.SetBounds(0, y, boxW, 58);
            int x = box.Right + 10, py = y + 9;
            foreach (var p in pills)
            {
                if (x + p.Width > width)
                {
                    x = 0;
                    py = Math.Max(py, box.Bottom) + 8;
                }
                p.Location = new Point(x, py);
                x = p.Right + 8;
            }
            y = Math.Max(box.Bottom, pills.Count > 0 ? pills[^1].Bottom : 0) + 6;
        }
        else if (list is not null)
        {
            list.SetBounds(0, y, width, Math.Min(260, 50 * f.Options.Count));
            y = list.Bottom + 6;
        }
        else if (info is not null)
        {
            info.MaximumSize = new Size(width, 0);
            info.Location = new Point(0, y);
            y = info.Bottom + 6;
        }
        else
        {
            int x = 0;
            foreach (var p in pills)
            {
                if (x > 0 && x + p.Width > width)
                {
                    x = 0;
                    y = p.Bottom + 8;
                }
                p.Location = new Point(x, y);
                x = p.Right + 8;
            }
            if (pills.Count > 0)
                y = pills[^1].Bottom + 6;
        }
        if (help.Visible)
        {
            help.MaximumSize = new Size(width, 0);
            help.Location = new Point(2, y);
            y = help.Bottom + 4;
        }
        Size = new Size(width, y);
        return y;
    }
}

/// <summary>Big one-click buttons, two columns. Each one runs straight away on the working copy.</summary>
internal sealed class ActsView : Clear
{
    private readonly List<(Act Act, Pill Pill)> pills = [];

    public ActsView(IEnumerable<Act> acts, KitScreen page, Action? after = null)
    {
        foreach (var a in acts)
        {
            var act = a;
            var p = new Pill(a.Name, PillKind.Dark) { FontPx = 16, Weight = 2, Height = 64, Sub = a.Help, Align = StringAlignment.Near };
            p.Click += (_, _) =>
            {
                if (act.Confirm is not null && !Shell.Ask(act.Confirm, act.Name))
                    return;
                string? said;
                try { said = act.Run(); }
                catch (Exception e)
                {
                    Shell.Say($"This save couldn't do that.\n\nWhat PKHeX said: {e.Message}", act.Name);
                    return;
                }
                if (ReferenceEquals(said, Act.Nothing))
                    return;
                if (act.Changes)
                    page.Changed();
                p.Selected = !act.Repeat;
                p.Text = (act.Repeat ? "" : "✓  ") + act.Name;
                p.Sub = (said ?? "Done.") + (act.Changes ? "  Press Save to keep it." : "");
                if (!act.Repeat)
                    p.Enabled = false;
                page.ReloadAll();
                after?.Invoke();
                p.Pulse();
            };
            pills.Add((act, p));
            Controls.Add(p);
        }
    }

    public int Fit(int width)
    {
        int gap = 10, cols = width >= 700 && pills.Count > 1 ? 2 : 1;
        int w = (width - (cols - 1) * gap) / cols;
        for (int i = 0; i < pills.Count; i++)
            pills[i].Pill.SetBounds(i % cols * (w + gap), i / cols * (64 + gap), w, 64);
        int h = pills.Count == 0 ? 0 : (pills.Count + cols - 1) / cols * (64 + gap) - gap;
        Size = new Size(width, h);
        return h;
    }
}

/// <summary>A tab of fields (and optional actions) on one card.</summary>
internal sealed class FieldsPart(string title, List<Field> fields, List<Act>? acts = null, string? intro = null) : Part(title)
{
    private readonly List<FieldView> views = [];

    public override Control Create()
    {
        views.Clear();
        var card = new Card(Title);
        var scroll = new Panel { AutoScroll = true, BackColor = Color.Transparent, Dock = DockStyle.Fill };
        var introLabel = W.L(intro ?? "", 14, 1, Theme.Muted);
        introLabel.Visible = intro is not null;
        card.Controls.Add(introLabel);
        foreach (var f in fields.Where(f => f.Works()))
        {
            var v = new FieldView(f, Page);
            views.Add(v);
            card.Controls.Add(v);
        }
        ActsView? actsView = acts is { Count: > 0 } ? new ActsView(acts, Page) : null;
        if (actsView is not null)
            card.Controls.Add(actsView);
        var none = W.L("This save doesn't keep any of these.", 14, 1, Theme.Muted);
        none.Visible = views.Count == 0 && actsView is null;
        card.Controls.Add(none);
        void Lay()
        {
            int width = Math.Min(1000, Math.Max(300, scroll.ClientSize.Width - 4));
            card.Width = width;
            var r = card.Inner;
            int y = r.Y;
            if (introLabel.Visible)
            {
                introLabel.MaximumSize = new Size(r.Width, 0);
                introLabel.Location = new Point(r.X, y);
                y = introLabel.Bottom + 14;
            }
            int cols = r.Width >= 760 && views.Count > 3 ? 2 : 1, gap = 24;
            int colW = (r.Width - (cols - 1) * gap) / cols;
            int[] colY = Enumerable.Repeat(y, cols).ToArray();
            foreach (var v in views)
            {
                int c = Array.IndexOf(colY, colY.Min());
                int h = v.Fit(colW);
                v.Location = new Point(r.X + c * (colW + gap), colY[c]);
                colY[c] += h + 18;
            }
            y = colY.Max();
            if (actsView is not null)
            {
                actsView.Location = new Point(r.X, y);
                y += actsView.Fit(r.Width) + 14;
            }
            if (none.Visible)
            {
                none.Location = new Point(r.X, y);
                y = none.Bottom + 14;
            }
            card.Height = y + card.Padding.Bottom - 10;
        }
        scroll.Controls.Add(card);
        scroll.Layout += (_, _) => Lay();
        card.Location = Point.Empty;
        return scroll;
    }

    public override void Reload()
    {
        foreach (var v in views)
            if (!v.IsDisposed)
                v.Reload();
    }
}

/// <summary>A tab of one-click actions.</summary>
internal sealed class ActsPart(string title, List<Act> acts, string? intro = null) : Part(title)
{
    public override Control Create() => new FieldsPart(Title, [], acts, intro ?? "Each of these happens straight away on this page. Press Save to keep them, or Undo changes to take them back.") { Page = Page }.Create();
}

/// <summary>
/// A tab with a searchable list on the left and the picked row's details on the right.
/// A row with a single yes/no flips with one click.
/// </summary>
internal sealed class ListPart(string title, List<Entry> entries, List<Act>? bulk = null, string search = "Search") : Part(title)
{
    private RowList? rows;
    private SearchBox? find;
    private Card? detail;
    private Entry? picked;
    private readonly List<FieldView> views = [];
    private Label? detailSub, count;
    private ActsView? detailActs;
    private PictureBox? detailIcon;
    private Panel? detailBody;

    public IReadOnlyList<Entry> Entries => entries;
    public IReadOnlyList<Act> Bulk => bulk ?? [];

    public override Control Create()
    {
        var root = new Clear();
        find = new SearchBox(search);
        rows = new RowList();
        count = W.L("", 13, 1, Theme.Muted);
        var bulkFlow = new Flow(true);
        foreach (var b in bulk ?? [])
        {
            var act = b;
            var p = W.P(b.Name, PillKind.Light, (_, _) => RunBulk(act), 14, 38);
            bulkFlow.Add(p, 8, 8);
        }
        detail = new Card("");
        detailSub = W.L("", 14, 1, Theme.Muted);
        detailIcon = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent, Size = new Size(96, 80) };
        detailBody = new Panel { AutoScroll = true, BackColor = Color.Transparent };
        detailBody.Controls.AddRange([detailSub, detailIcon]);
        detail.Controls.Add(detailBody);
        root.Controls.AddRange([find, bulkFlow, count, rows, detail]);
        find.Box.TextChanged += (_, _) => Fill();
        rows.Picked += r =>
        {
            if (r.Tag is not Entry e)
                return;
            bool click = Control.MouseButtons.HasFlag(MouseButtons.Left);
            if (click && picked == e && e.Fields is [{ Kind: FieldKind.Toggle } only] && e.Actions.Count == 0)
                Flip(e, only);
            else if (click && e.Fields is [{ Kind: FieldKind.Toggle } single] && e.Actions.Count == 0 && entries.Count > 1)
                Flip(e, single);
            Pick(e);
        };
        rows.Activated += r =>
        {
            if (r.Tag is Entry { Fields: [{ Kind: FieldKind.Toggle } f] } e)
                Flip(e, f);
        };
        root.Layout += (_, _) =>
        {
            int w = root.Width, h = root.Height, gap = 18;
            int left = Math.Clamp(w * 46 / 100, 320, 560);
            find.SetBounds(0, 0, left, 40);
            int y = find.Bottom + 10;
            bulkFlow.Visible = bulkFlow.Controls.Count > 0;
            if (bulkFlow.Visible)
            {
                var size = bulkFlow.GetPreferredSize(new Size(left, 0));
                bulkFlow.SetBounds(0, y, left, size.Height);
                y = bulkFlow.Bottom + 2;
            }
            count.Location = new Point(2, y);
            y = count.Bottom + 6;
            rows.SetBounds(0, y, left, Math.Max(80, h - y));
            detail.SetBounds(left + gap, 0, Math.Max(200, w - left - gap), Math.Max(120, h));
            LayoutDetail();
        };
        Fill();
        if (entries.Count > 0)
            Pick(entries[0]);
        return root;
    }

    private void Flip(Entry e, Field f)
    {
        try { f.SetOn!(!f.GetOn!()); }
        catch (Exception ex)
        {
            Shell.Say($"This save wouldn't take that.\n\nWhat PKHeX said: {ex.Message}", e.Name);
            return;
        }
        Page.Changed();
        foreach (var v in views)
            v.Reload();
        Fill(keepScroll: true);
    }

    private void RunBulk(Act act)
    {
        if (act.Confirm is not null && !Shell.Ask(act.Confirm, act.Name))
            return;
        string? said;
        try { said = act.Run(); }
        catch (Exception e)
        {
            Shell.Say($"This save couldn't do that.\n\nWhat PKHeX said: {e.Message}", act.Name);
            return;
        }
        if (ReferenceEquals(said, Act.Nothing))
            return;
        if (!act.Changes)
        {
            if (said is not null)
                Shell.Say(said, act.Name);
            return;
        }
        Page.Changed();
        Page.ReloadAll();
        if (said is not null)
            Shell.Say(said + "\n\nPress Save to keep it, or Undo changes to take it back.", act.Name);
    }

    private static string RightOf(Entry e)
    {
        if (e.Right is not null)
        {
            try { return e.Right(); }
            catch { return ""; }
        }
        return e.Fields.Count > 0 ? e.Fields[0].Short() : "";
    }

    private void Fill(bool keepScroll = false)
    {
        if (rows is null || find is null)
            return;
        var q = find.Query;
        var shown = entries.Where(e => q.Length == 0
            || e.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (e.Sub?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (e.Search?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        var list = new List<ListRow>();
        string? group = null;
        foreach (var e in shown)
        {
            if (e.Group is not null && e.Group != group)
            {
                group = e.Group;
                list.Add(new ListRow { Title = group, Header = true });
            }
            var r = new ListRow { Title = e.Name, Sub = e.Sub, Right = RightOf(e), Tag = e };
            if (e.Icon is not null)
                r.IconLoader = e.Icon;
            list.Add(r);
        }
        rows.SetRows(list, r => r.Tag == picked, keepScroll);
        count!.Text = q.Length == 0 ? $"{entries.Count:N0} in all" : $"{shown.Count:N0} of {entries.Count:N0} match";
    }

    private void Pick(Entry e)
    {
        picked = e;
        foreach (var v in views)
            v.Dispose();
        views.Clear();
        detailActs?.Dispose();
        detailActs = null;
        detail!.Title = e.Name;
        detailSub!.Text = e.Sub ?? "";
        detailSub.Visible = e.Sub is not null;
        Image? icon = null;
        try { icon = e.Icon?.Invoke(); }
        catch { }
        detailIcon!.Image = icon;
        detailIcon.Visible = icon is not null;
        foreach (var f in e.Fields.Where(f => f.Works()))
        {
            var v = new FieldView(f, Page);
            v.Changed += () => Fill(keepScroll: true);
            views.Add(v);
            detailBody!.Controls.Add(v);
        }
        if (e.Actions.Count > 0)
        {
            detailActs = new ActsView(e.Actions, Page, () => Fill(keepScroll: true));
            detailBody!.Controls.Add(detailActs);
        }
        detailBody!.AutoScrollPosition = Point.Empty;
        LayoutDetail();
    }

    private void LayoutDetail()
    {
        if (detail is null || detailBody is null)
            return;
        detailBody.SetBounds(detail.Inner.X, detail.Inner.Y, detail.Inner.Width + 10, Math.Max(40, detail.Height - detail.Inner.Y - 8));
        var o = detailBody.AutoScrollPosition;
        var r = new Rectangle(o.X, o.Y, detail.Inner.Width - 8, 0);
        int y = r.Y, x = r.X;
        if (detailIcon!.Visible)
        {
            detailIcon.Location = new Point(r.X, y);
            x = detailIcon.Right + 12;
        }
        if (detailSub!.Visible)
        {
            detailSub.MaximumSize = new Size(r.Right - x, 0);
            detailSub.Location = new Point(x, y + 4);
        }
        y = Math.Max(detailIcon.Visible ? detailIcon.Bottom : y, detailSub.Visible ? detailSub.Bottom : y) + (detailIcon.Visible || detailSub.Visible ? 14 : 0);
        foreach (var v in views)
        {
            v.Location = new Point(r.X, y);
            y += v.Fit(r.Width) + 18;
        }
        if (detailActs is not null)
        {
            detailActs.Location = new Point(r.X, y);
            detailActs.Fit(r.Width);
        }
    }

    /// <summary>For tests: the picked row's details need this much room (more than the card has means it scrolls).</summary>
    internal (int Need, int Have) DetailRoom => detailBody is null ? (0, 0) : (detailBody.DisplayRectangle.Height, detailBody.ClientSize.Height);

    public override void Reload()
    {
        foreach (var v in views)
            if (!v.IsDisposed)
                v.Reload();
        Fill(keepScroll: true);
    }
}
