using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Changes one Pokémon. Works on a copy: nothing touches the save (or the team) until "Save changes".
/// </summary>
internal sealed class EditorScreen : Screen
{
    public PKM Work { get; }
    /// <summary>How it was when the editor opened (for the before/after on save).</summary>
    private readonly PKM before;
    private readonly Func<PKM, string?> commit;
    private readonly bool isNew;
    private readonly string section;
    private bool dirty;
    private readonly EditorHeader header = new();
    private readonly Pill legal;
    private readonly TabStrip tabs = new();
    private readonly List<(string Id, Pill Pill)> tabPills = [];
    private readonly Clear pageHost = new();
    private EditorPage? page;
    private LegalityAnalysis? legality;

    /// <summary>Which move space the Moves page changes.</summary>
    public int MoveSlot { get; set; }

    public bool HaX => Shell.Host.HaX;
    public new Shell Shell => base.Shell;
    public override string Section => section;

    public EditorScreen(Shell shell, PKM original, string backTo, Func<PKM, string?> commit, bool isNew = false, string section = "pokemon") : base(shell)
    {
        Work = original.Clone();
        Work.ResetPartyStats();
        before = original.Clone();
        this.commit = commit;
        this.isNew = isNew;
        this.section = section;
        dirty = isNew;

        legal = new Pill("", PillKind.Dark) { FontPx = 14, Height = 40 };
        legal.Click += (_, _) => ExplainLegality();

        foreach (var (id, text) in Tabs())
        {
            var p = new Pill(text, PillKind.Dark) { FontPx = 15, Height = 40 };
            p.Fit();
            p.Click += (_, _) => Show(id);
            tabPills.Add((id, p));
            tabs.AddTab(p);
        }
        Body.Controls.AddRange([header, legal, tabs, pageHost]);

        Footer.AddLeft(W.P($"‹ Back to {backTo} without saving", PillKind.Link, (_, _) => { if (CanLeave()) { dirty = false; Shell.Back(); } }));
        Footer.AddRight(W.P("Copy for Showdown", PillKind.Light, (_, _) => Clipboard.SetText(ShowdownParsing.GetShowdownText(Work))));
        Footer.AddRight(W.P(isNew ? "Add it" : "Save changes", PillKind.Accent, (_, _) => Save(), 16));

        UpdateHeader();
        Show("summary");
    }

    private IEnumerable<(string, string)> Tabs()
    {
        yield return ("summary", "Summary");
        if (TrainingPage.Supported(Work))
            yield return ("training", "Training");
        yield return ("moves", "Moves");
        if (Work.Format >= 3)
            yield return ("nature", "Nature");
        if (Work.Format >= 2 && Shell.Data.Items.Count > 1) // Let's Go and Legends: Arceus have no held items
            yield return ("item", "Item");
        if (Work.Format >= 3)
            yield return ("ability", "Ability");
        if (Work is ITeraType)
            yield return ("tera", "Tera Type");
        if (RibbonsPage.Supported(Work))
            yield return ("ribbons", "Ribbons");
        if (Shell.Data.GetForms(Work.Species).Count > 1)
            yield return ("form", "Form");
    }

    public void Show(string id)
    {
        if (tabPills.All(t => t.Id != id))
            id = "summary";
        page?.Dispose();
        page = id switch
        {
            "training" => new TrainingPage(this),
            "moves" => new MovesPage(this),
            "nature" => new NaturePage(this),
            "item" => new ItemPage(this),
            "ability" => new AbilityPage(this),
            "tera" => new TeraPage(this),
            "ribbons" => new RibbonsPage(this),
            "form" => new FormPage(this),
            _ => new SummaryPage(this),
        };
        page.Dock = DockStyle.Fill;
        page.ResumeLayout(false);
        pageHost.Controls.Add(page);
        tabs.Glide.MoveTo(tabPills.First(t => t.Id == id).Pill);
        page.Reload();
    }

    /// <summary>Call after changing <see cref="Work"/>.</summary>
    public void Changed()
    {
        dirty = true;
        Work.ResetPartyStats();
        Work.RefreshChecksum();
        UpdateHeader();
        page?.Reload();
    }

    private void UpdateHeader()
    {
        header.Set(Work);
        try { legality = new LegalityAnalysis(Work); }
        catch { legality = null; }
        var (text, chip) = legality is null ? ("Can't check legality", (Color?)null)
            : legality.Valid ? ("✓ Legal", Theme.C(0x1E6B45))
            : ("⚠ Not legal · why?", Theme.WarnInk);
        void Apply()
        {
            legal.Text = text;
            legal.Chip = chip;
            legal.Fit();
            Body.PerformLayout();
        }
        // When it flips between legal and not, the badge fades from one to the other instead of just swapping.
        if (legal.Text.Length != 0 && legal.Text != text)
            legal.Crossfade(Apply);
        else
            Apply();
    }

    private void ExplainLegality()
    {
        if (legality is null || legality.Valid)
        {
            Shell.Say("PKHeX's legality check found no problems with this Pokémon.", "Legality");
            return;
        }
        string report;
        try { report = legality.Report(false); }
        catch { report = "PKHeX couldn't explain it."; }
        var hax = HaX ? "\n\nHaX is on, so that's allowed here." : "";
        Shell.Say("PKHeX's legality check says:\n\n" + report + "\n\nThe game itself usually doesn't mind; online battles and trades might." + hax, "Why isn't it legal?");
    }

    protected override void LayoutBody()
    {
        var a = Area;
        legal.Location = new Point(a.Right - legal.Width, a.Y + 12);
        // Tabs sit between the name and the legality badge, on one line if they fit.
        int tabsW = tabs.GetPreferredSize(new Size(10000, 0)).Width;
        int headerW = Math.Clamp(legal.Left - 32 - tabsW - a.X, 240, 420);
        header.SetBounds(a.X, a.Y, headerW, 64);
        int tabsX = header.Right + 16, room = Math.Max(200, legal.Left - 16 - tabsX);
        var size = tabs.GetPreferredSize(new Size(room, 0));
        tabs.AutoSize = false;
        tabs.SetBounds(tabsX, a.Y + 12, Math.Min(room, size.Width), size.Height);
        int top = Math.Max(header.Bottom, tabs.Bottom) + 12;
        pageHost.SetBounds(a.X, top, a.Width, Math.Max(100, a.Bottom - top));
    }

    private void Save()
    {
        Work.RefreshChecksum();
        // Show before and after side by side, so it's clear what's about to change (can be turned off).
        if (!isNew && Prefs.Get(Shell.Host.DataFolder, "compare") != "off")
        {
            if (!CompareDialog.Confirm(FindForm(), before, Work, out bool stop))
                return;
            if (stop)
                Prefs.Set(Shell.Host.DataFolder, "compare", "off");
        }
        var error = commit(Work);
        if (error is not null)
        {
            Shell.Say(error);
            return;
        }
        dirty = false;
        Shell.Back();
    }

    public override bool CanLeave()
    {
        if (!dirty)
            return true;
        var name = ShowdownImporter.SpeciesName(Work.Species);
        return Shell.Ask(isNew ? $"Leave without adding {name}?" : $"Leave without saving your changes to {name}?");
    }
}

/// <summary>Small sprite and name at the top of the editor.</summary>
internal sealed class EditorHeader : Drawn
{
    private Image? sprite;
    private string title = "", sub = "";

    public void Set(PKM pk)
    {
        sprite = Sprites.Pokemon(pk);
        var species = ShowdownImporter.SpeciesName(pk.Species);
        title = pk.IsNicknamed ? $"{pk.Nickname} ({species})" : species;
        var n = (int)(pk.Format >= 8 ? pk.StatAlignment : pk.Nature);
        var nature = n < GameInfo.Strings.natures.Length ? GameInfo.Strings.natures[n] : "";
        sub = $"Lv. {pk.CurrentLevel}" + (pk.Format >= 3 ? $" · {nature}" : "") + (pk.IsShiny ? " · Shiny" : "");
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        Theme.SpriteFit(g, sprite, new RectangleF(0, 0, 68, Height), 1);
        Theme.Text(g, title, Theme.F(24, 2), Color.White, new RectangleF(76, 2, Width - 76, 34), StringAlignment.Near, StringAlignment.Near);
        Theme.Text(g, sub, Theme.F(14, 1), Theme.Muted, new RectangleF(76, 36, Width - 76, 24), StringAlignment.Near, StringAlignment.Near);
    }
}

/// <summary>One tab of the editor.</summary>
internal abstract class EditorPage : Clear
{
    protected readonly EditorScreen Ed;
    protected PKM Pk => Ed.Work;
    protected Shell Shell => Ed.Shell;
    protected string SpeciesName => ShowdownImporter.SpeciesName(Pk.Species);

    protected EditorPage(EditorScreen ed)
    {
        Ed = ed;
        SuspendLayout(); // until the page is fully built; EditorScreen.Show resumes it
    }

    public abstract void Reload();

    /// <summary>Nature index (PKHeX order) that changes stats: the mint on Gen 8+, the real nature before.</summary>
    public static int StatNature(PKM pk) => (int)(pk.Format >= 8 ? pk.StatAlignment : pk.Nature);

    // Display order is HP, Atk, Def, SpA, SpD, Spe. PKHeX's nature order is Atk, Def, Spe, SpA, SpD.
    public static readonly string[] StatNames = ["HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed"];
    private static readonly int[] NatureToDisplay = [1, 2, 5, 3, 4];

    /// <summary>+1 if the nature raises this stat (display order), -1 if it lowers it, else 0.</summary>
    public static int NatureEffect(int nature, int displayStat)
    {
        if (nature is < 0 or >= 25)
            return 0;
        int up = NatureToDisplay[nature / 5], down = NatureToDisplay[nature % 5];
        if (up == down)
            return 0;
        return displayStat == up ? 1 : displayStat == down ? -1 : 0;
    }

    public static string DescribeNature(int nature)
    {
        if (nature is < 0 or >= 25)
            return "";
        int up = NatureToDisplay[nature / 5], down = NatureToDisplay[nature % 5];
        return up == down ? "no change to stats" : $"▲ {StatNames[up]}   ▼ {StatNames[down]}";
    }

    public static int[] Stats(PKM pk) => [pk.Stat_HPMax, pk.Stat_ATK, pk.Stat_DEF, pk.Stat_SPA, pk.Stat_SPD, pk.Stat_SPE];
    public static int[] EVs(PKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE];
    public static int[] IVs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    public static void SetEV(PKM pk, int stat, int value)
    {
        switch (stat)
        {
            case 0: pk.EV_HP = value; break;
            case 1: pk.EV_ATK = value; break;
            case 2: pk.EV_DEF = value; break;
            case 3: pk.EV_SPA = value; break;
            case 4: pk.EV_SPD = value; break;
            default: pk.EV_SPE = value; break;
        }
    }

    public static void SetIV(PKM pk, int stat, int value)
    {
        switch (stat)
        {
            case 0: pk.IV_HP = value; break;
            case 1: pk.IV_ATK = value; break;
            case 2: pk.IV_DEF = value; break;
            case 3: pk.IV_SPA = value; break;
            case 4: pk.IV_SPD = value; break;
            default: pk.IV_SPE = value; break;
        }
    }
}

/// <summary>The overview: stats on the left, the Pokémon in the middle, moves, ability and item on the right.</summary>
internal sealed class SummaryPage : EditorPage
{
    private readonly Card statsCard = new("Stats"), movesCard = new("Moves"), extraCard = new("Ability and item");
    private readonly StatsView stats = new();
    private readonly InfoPill nature = new("Nature") { Clickable = true };
    private readonly BigSprite sprite = new();
    private readonly NameTag nameTag = new();
    private readonly FieldBox nickname = new("Nickname (leave empty for none)");
    private readonly Pill levelDown, levelUp, level50, level100, shiny, gender;
    private readonly Label levelLabel = W.L("", 18, 2, Color.White);
    private readonly MoveRow[] moves = new MoveRow[4];
    private readonly InfoPill ability = new("Ability") { Clickable = true }, item = new("Holding") { Clickable = true };
    private bool loading;

    public SummaryPage(EditorScreen ed) : base(ed)
    {
        statsCard.RightText = "Change training ›";
        stats.Click += (_, _) => Ed.Show("training");
        stats.Cursor = Cursors.Hand;
        nature.Click += (_, _) => Ed.Show("nature");
        statsCard.Controls.AddRange([stats, nature]);
        statsCard.Layout += (_, _) =>
        {
            var r = statsCard.Inner;
            nature.SetBounds(r.X, r.Bottom - 54, r.Width, 54);
            stats.SetBounds(r.X, r.Y, r.Width, nature.Top - r.Y - 10);
        };

        nickname.Box.TextChanged += (_, _) =>
        {
            if (loading)
                return;
            var text = nickname.Box.Text.Trim();
            if (text.Length == 0)
                Pk.ClearNickname();
            else
                Pk.SetNickname(text);
            Ed.Changed();
        };
        levelDown = W.P("−", PillKind.Light, (_, _) => SetLevel(Pk.CurrentLevel - 1), 20);
        levelUp = W.P("+", PillKind.Light, (_, _) => SetLevel(Pk.CurrentLevel + 1), 20);
        levelDown.Width = levelUp.Width = 44;
        level50 = W.P("50", PillKind.Dark, (_, _) => SetLevel(50), 14);
        level100 = W.P("100", PillKind.Dark, (_, _) => SetLevel(100), 14);
        shiny = W.P("★ Shiny", PillKind.Dark, (_, _) => { Pk.SetIsShiny(!Pk.IsShiny); Ed.Changed(); }, 14);
        gender = W.P("♂ Male", PillKind.Dark, (_, _) => ToggleGender(), 14);

        for (int i = 0; i < 4; i++)
        {
            int slot = i;
            moves[i] = new MoveRow();
            moves[i].Click += (_, _) => { Ed.MoveSlot = slot; Ed.Show("moves"); };
            movesCard.Controls.Add(moves[i]);
        }
        movesCard.RightText = "Uses (PP)";
        movesCard.Layout += (_, _) =>
        {
            var r = movesCard.Inner;
            for (int i = 0; i < 4; i++)
                moves[i].SetBounds(r.X, r.Y + i * 58, r.Width, 50);
        };
        ability.Click += (_, _) => Ed.Show("ability");
        item.Click += (_, _) => Ed.Show("item");
        extraCard.Controls.AddRange([ability, item]);
        extraCard.Layout += (_, _) =>
        {
            var r = extraCard.Inner;
            int half = (r.Width - 8) / 2;
            ability.SetBounds(r.X, r.Y, half, 54);
            item.SetBounds(r.X + half + 8, r.Y, r.Width - half - 8, 54);
        };

        Controls.AddRange([statsCard, sprite, nameTag, nickname, levelDown, levelLabel, levelUp, level50, level100, shiny, gender, movesCard, extraCard]);
    }

    private void SetLevel(int value)
    {
        value = Math.Clamp(value, 1, 100);
        if (value == Pk.CurrentLevel)
            return;
        Pk.CurrentLevel = (byte)value;
        Ed.Changed();
    }

    private void ToggleGender()
    {
        if (!Pk.PersonalInfo.IsDualGender)
            return;
        Pk.SetGender((byte)(Pk.Gender == 0 ? 1 : 0));
        Ed.Changed();
    }

    public override void Reload()
    {
        loading = true;
        stats.Set(Pk);
        int n = StatNature(Pk);
        nature.Value = Pk.Format >= 3 && n < 25 ? $"{GameInfo.Strings.natures[n]}    {DescribeNature(n)}" : "—";
        nature.Visible = Pk.Format >= 3;
        sprite.Image = Sprites.Pokemon(Pk);
        nameTag.Set(Pk);
        if (nickname.Box.Text != (Pk.IsNicknamed ? Pk.Nickname : ""))
            nickname.Box.Text = Pk.IsNicknamed ? Pk.Nickname : "";
        nickname.Box.MaxLength = Math.Max(1, Pk.MaxStringLengthNickname);
        nickname.Box.PlaceholderText = SpeciesName;
        levelLabel.Text = $"Lv. {Pk.CurrentLevel}";
        shiny.Selected = Pk.IsShiny;
        gender.Visible = Pk.PersonalInfo.IsDualGender && Pk.Format >= 2;
        gender.Text = Pk.Gender == 1 ? "♀ Female" : "♂ Male";
        gender.Fit();
        for (int i = 0; i < 4; i++)
            moves[i].Set(Pk, i);
        ability.Value = ShowdownImporter.AbilityName(Pk.Ability);
        ability.Visible = Pk.Format >= 3;
        item.Value = Pk.HeldItem == 0 ? "Nothing" : ItemIds.Name(Pk.HeldItem, Pk.Context);
        item.Icon = Sprites.Item(ItemIds.Modern(Pk.HeldItem, Pk.Context), Pk.Context);
        item.Visible = Pk.Format >= 2;
        extraCard.Visible = ability.Visible || item.Visible;
        loading = false;
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int gap = 20, h = Height;
        int left = Math.Min(420, Width * 34 / 100), right = Math.Min(390, Width * 31 / 100);
        statsCard.SetBounds(0, 0, left, Math.Min(h, 440));
        int rx = Width - right;
        movesCard.SetBounds(rx, 0, right, 44 + 12 + 4 * 58 + 6);
        extraCard.SetBounds(rx, movesCard.Bottom + 14, right, 44 + 12 + 54 + 14);

        int cx = left + gap, cw = rx - gap - cx;
        int spriteH = Math.Clamp(h - 290, 120, 250);
        sprite.SetBounds(cx, 0, cw, spriteH);
        nameTag.SetBounds(cx + 10, sprite.Bottom + 6, cw - 20, 62);
        int y = nameTag.Bottom + 10;
        nickname.SetBounds(cx + 10, y, cw - 20, 58);
        y = nickname.Bottom + 10;
        int x = cx + 10;
        levelDown.Location = new Point(x, y);
        levelLabel.Location = new Point(levelDown.Right + 8, y + (44 - levelLabel.Height) / 2);
        levelUp.Location = new Point(levelLabel.Right + 8, y);
        level50.Location = new Point(levelUp.Right + 10, y);
        level100.Location = new Point(level50.Right + 6, y);
        y += 52;
        shiny.Location = new Point(cx + 10, y);
        gender.Location = new Point(shiny.Right + 8, y);
    }
}

/// <summary>A text box on a light pill with a small caption.</summary>
internal sealed class FieldBox : Drawn
{
    public readonly TextBox Box;
    private readonly string caption;

    public FieldBox(string caption)
    {
        this.caption = caption;
        Height = 58;
        Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Pill, ForeColor = Theme.Ink, Font = Theme.F(17, 1) };
        Controls.Add(Box);
        Cursor = Cursors.IBeam;
        Click += (_, _) => Box.Focus();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Box is null)
            return;
        Box.SetBounds(14, 26, Width - 28, Box.PreferredHeight);
    }

    protected override void Draw(Graphics g)
    {
        Theme.Fill(g, new RectangleF(1, 1, Width - 2, Height - 2), 12, Theme.Pill);
        Theme.Text(g, caption, Theme.F(12, 1), Theme.LabelInk, new RectangleF(14, 5, Width - 28, 20), StringAlignment.Near, StringAlignment.Near);
    }
}

/// <summary>The stats table on the Summary tab: value, nature arrows and how full the training is.</summary>
internal sealed class StatsView : Drawn
{
    private int[] stats = new int[6], evs = new int[6];
    private int nature = -1, maxEv = 252;
    private bool hasEvs = true;

    public void Set(PKM pk)
    {
        stats = EditorPage.Stats(pk);
        evs = EditorPage.EVs(pk);
        nature = pk.Format >= 3 ? EditorPage.StatNature(pk) : -1;
        hasEvs = TrainingPage.Supported(pk);
        maxEv = Math.Max(1, pk.MaxEV);
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        float rowH = Math.Min(42, (Height - 26 - 5 * 6) / 6f);
        float barW = Math.Min(130, Width * 0.32f);
        float evX = Width - 44, barX = evX - 8 - barW, valX = barX - 10 - 50, arrowX = valX - 22;
        var hint = Theme.F(12, 1);
        Theme.Text(g, "Stat", hint, Theme.Muted, new RectangleF(valX, 0, 50, 20), StringAlignment.Far);
        if (hasEvs)
        {
            Theme.Text(g, "Training", hint, Theme.Muted, new RectangleF(barX, 0, barW, 20));
            Theme.Text(g, "EVs", hint, Theme.Muted, new RectangleF(evX, 0, 40, 20), StringAlignment.Far);
        }
        for (int i = 0; i < 6; i++)
        {
            var r = new RectangleF(0, 26 + i * (rowH + 6), Width, rowH);
            Theme.Fill(g, r, 10, Hover ? Theme.PanelEdge : Theme.Row);
            Theme.StatIcon(g, i, new RectangleF(r.X + 10, r.Y + (rowH - 22) / 2, 22, 22), Color.White);
            Theme.Text(g, EditorPage.StatNames[i], Theme.F(16, 1), Color.White, new RectangleF(r.X + 42, r.Y, arrowX - 42, rowH));
            int effect = EditorPage.NatureEffect(nature, i);
            if (effect != 0)
                Theme.Text(g, effect > 0 ? "▲" : "▼", Theme.F(13, 1), effect > 0 ? Theme.Up : Theme.Down, new RectangleF(arrowX, r.Y, 20, rowH), StringAlignment.Center);
            Theme.Text(g, stats[i].ToString(), Theme.F(17, 2), Color.White, new RectangleF(valX, r.Y, 50, rowH), StringAlignment.Far);
            if (!hasEvs)
                continue;
            var track = new RectangleF(barX, r.Y + (rowH - 12) / 2, barW, 12);
            Theme.Fill(g, track, 6, Theme.Track);
            float frac = Math.Clamp(evs[i] / (float)Math.Min(maxEv, 252), 0, 1);
            if (frac > 0)
                Theme.Fill(g, new RectangleF(track.X, track.Y, Math.Max(12, track.Width * frac), track.Height), 6, Theme.Orange);
            Theme.Text(g, evs[i].ToString(), Theme.F(15, 1), Color.White, new RectangleF(evX, r.Y, 36, rowH), StringAlignment.Far);
        }
    }
}

/// <summary>A move on the Summary tab: type chip, name and PP.</summary>
internal sealed class MoveRow : Drawn
{
    private string name = "", type = "", pp = "";
    private Color color;
    private Image? icon;
    private bool empty;

    protected override bool IsButton => true;
    protected override string SpokenText => empty ? name : $"{name}, {type}, {pp} PP";

    public MoveRow()
    {
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public void Set(PKM pk, int slot)
    {
        var mv = pk.GetMove(slot);
        empty = mv == 0;
        name = empty ? "+ Add a move" : TeamData.MoveName(mv);
        int t = MoveInfo.GetType(mv, pk.Context);
        type = empty ? "" : Theme.TypeName(t);
        color = Theme.TypeColor(t);
        icon = empty ? null : Sprites.Type(t);
        int ups = slot switch { 0 => pk.Move1_PPUps, 1 => pk.Move2_PPUps, 2 => pk.Move3_PPUps, _ => pk.Move4_PPUps };
        int now = slot switch { 0 => pk.Move1_PP, 1 => pk.Move2_PP, 2 => pk.Move3_PP, _ => pk.Move4_PP };
        int max = empty ? 0 : pk.GetMovePP(mv, ups);
        pp = empty ? "" : $"{now} / {max}";
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        if (empty)
        {
            Theme.Fill(g, r, 12, Hover ? Theme.Row : Theme.EmptyTile);
            Theme.Text(g, name, Theme.F(16, 1), Theme.Muted, RectangleF.Inflate(r, -16, 0));
            return;
        }
        Theme.Fill(g, r, 12, Hover ? Theme.PillHover : Theme.Pill);
        var chip = new RectangleF(r.X + 4, r.Y + 4, 92, r.Height - 8);
        Theme.Fill(g, chip, 9, color);
        if (icon is not null)
        {
            Theme.Sprite(g, icon, new RectangleF(chip.X + 5, chip.Y + (chip.Height - 20) / 2, 20, 20));
            Theme.Text(g, type, Theme.F(12, 1), Color.White, new RectangleF(chip.X + 26, chip.Y, chip.Width - 28, chip.Height), StringAlignment.Center);
        }
        else
        {
            Theme.Text(g, type, Theme.F(12.5f, 1), Color.White, chip, StringAlignment.Center);
        }
        Theme.Text(g, name, Theme.F(17, 1), Theme.Ink, new RectangleF(chip.Right + 12, r.Y, r.Width - chip.Right - 100, r.Height));
        Theme.Text(g, pp, Theme.F(15, 1), Theme.Ink, new RectangleF(r.Right - 90, r.Y, 76, r.Height), StringAlignment.Far);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
            OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}

/// <summary>Training (EVs): plus/minus per stat, a bar you can click, and one-click presets.</summary>
internal sealed class TrainingPage : EditorPage
{
    private readonly Card card = new("Training points (EVs)"), natureCard = new("Nature"), ivCard = new("Hidden potential (IVs)");
    private readonly TrainRow[] rows = new TrainRow[6];
    private readonly Label presetLabel = W.L("Or pick what it should be good at:", 14, 1, Theme.Muted);
    private readonly Flow presets = new();
    private readonly InfoPill nature = new("Nature") { Clickable = true };
    private readonly Pill perfect, custom;
    private readonly Label ivHint = W.L("Perfect (31 in every stat) is what most battlers want.", 13, 1, Theme.Muted);
    private readonly NumericUpDown[] ivBoxes = new NumericUpDown[6];
    private readonly Label[] ivLabels = new Label[6];
    private readonly Label how = W.L("", 14, 1, Theme.Muted);
    private bool showIvBoxes, loading;

    /// <summary>Games that use normal EVs (not Let's Go's AVs, Legends: Arceus's effort levels, or Gen 1-2 stat experience).</summary>
    public static bool Supported(PKM pk) => pk.Format >= 3 && pk is not PB7 && pk is not PA8;

    private int Total => EVs(Pk).Sum();
    private int MaxOne => Math.Min(252, Pk.MaxEV);

    public TrainingPage(EditorScreen ed) : base(ed)
    {
        for (int i = 0; i < 6; i++)
        {
            int stat = i;
            rows[i] = new TrainRow(i);
            rows[i].Requested += v => SetEv(stat, v);
            card.Controls.Add(rows[i]);
        }
        foreach (var preset in TrainingPreset.All.Where(p => p != TrainingPreset.Custom))
        {
            var name = preset.Name.Split(" (")[0];
            var p = new Pill(name, PillKind.Light) { FontPx = 14, Height = 40 };
            p.Fit();
            p.Tag = preset;
            p.Click += (_, _) => ApplyPreset(preset);
            presets.Add(p, 8, 8);
        }
        card.Controls.AddRange([presetLabel, presets]);
        card.Layout += (_, _) => LayoutCard();

        nature.Click += (_, _) => Ed.Show("nature");
        natureCard.Controls.Add(nature);
        natureCard.Layout += (_, _) => nature.SetBounds(natureCard.Inner.X, natureCard.Inner.Y, natureCard.Inner.Width, 54);

        perfect = W.P("All perfect (31)", PillKind.Light, (_, _) => { for (int s = 0; s < 6; s++) SetIV(Pk, s, Pk.MaxIV); showIvBoxes = false; Ed.Changed(); }, 14);
        custom = W.P("Set each one", PillKind.Light, (_, _) => { showIvBoxes = true; Reload(); }, 14);
        ivCard.Controls.AddRange([perfect, custom, ivHint]);
        for (int i = 0; i < 6; i++)
        {
            int stat = i;
            ivLabels[i] = W.L(EditorPage.StatNames[i], 13, 1, Theme.Muted);
            ivBoxes[i] = new NumericUpDown { Minimum = 0, Maximum = 31, Font = Theme.F(15, 1), BorderStyle = BorderStyle.None, BackColor = Theme.Pill, ForeColor = Theme.Ink, TextAlign = HorizontalAlignment.Center, Width = 64 };
            ivBoxes[i].ValueChanged += (_, _) =>
            {
                if (loading)
                    return;
                SetIV(Pk, stat, (int)ivBoxes[stat].Value);
                Ed.Changed();
            };
            ivCard.Controls.Add(ivLabels[i]);
            ivCard.Controls.Add(ivBoxes[i]);
        }
        ivCard.Layout += (_, _) => LayoutIvCard();

        how.Text = "Training points make a stat bigger. Each stat can take up to 252, and all six together up to 510. Hold + or − to change quickly, or click on a bar.";
        Controls.AddRange([card, natureCard, ivCard, how]);
    }

    private void SetEv(int stat, int value)
    {
        var evs = EVs(Pk);
        int others = evs.Sum() - evs[stat];
        value = Math.Clamp(value, 0, Math.Min(MaxOne, 510 - others));
        if (value == evs[stat])
            return;
        EditorPage.SetEV(Pk, stat, value);
        Ed.Changed();
    }

    private void ApplyPreset(TrainingPreset preset)
    {
        // Preset arrays use PKHeX's order (HP, Atk, Def, Spe, SpA, SpD).
        Pk.EV_HP = preset.EVs[0]; Pk.EV_ATK = preset.EVs[1]; Pk.EV_DEF = preset.EVs[2];
        Pk.EV_SPE = preset.EVs[3]; Pk.EV_SPA = preset.EVs[4]; Pk.EV_SPD = preset.EVs[5];
        Ed.Changed();
    }

    public override void Reload()
    {
        loading = true;
        var stats = Stats(Pk);
        var evs = EVs(Pk);
        int n = StatNature(Pk);
        for (int i = 0; i < 6; i++)
            rows[i].Set(stats[i], evs[i], MaxOne, NatureEffect(n, i));
        card.RightText = $"{Total} / 510 used";
        var current = new[] { Pk.EV_HP, Pk.EV_ATK, Pk.EV_DEF, Pk.EV_SPE, Pk.EV_SPA, Pk.EV_SPD };
        foreach (Control c in presets.Controls)
            if (c is Pill p && p.Tag is TrainingPreset tp)
                p.Selected = tp.EVs.SequenceEqual(current);
        nature.Value = n < 25 ? $"{GameInfo.Strings.natures[n]}    {DescribeNature(n)}" : "—";
        var ivs = IVs(Pk);
        bool allPerfect = ivs.All(v => v == Pk.MaxIV);
        perfect.Selected = allPerfect && !showIvBoxes;
        custom.Selected = showIvBoxes || !allPerfect;
        for (int i = 0; i < 6; i++)
        {
            ivBoxes[i].Maximum = Pk.MaxIV;
            ivBoxes[i].Value = Math.Clamp(ivs[i], 0, Pk.MaxIV);
            ivBoxes[i].Visible = ivLabels[i].Visible = showIvBoxes || !allPerfect;
        }
        loading = false;
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int right = Math.Min(380, Width * 32 / 100), gap = 20;
        int leftW = Width - right - gap;
        presets.MaximumSize = new Size(leftW - 28, 0);
        presets.AutoSize = true;
        int cardH = Card.Head + 12 + 6 * 58 + 12 + presetLabel.Height + 8 + presets.PreferredSize.Height + 14;
        card.SetBounds(0, 0, leftW, Math.Min(Height, cardH));
        int rx = leftW + gap;
        natureCard.SetBounds(rx, 0, right, Card.Head + 12 + 54 + 14);
        bool boxes = ivBoxes[0].Visible;
        ivCard.SetBounds(rx, natureCard.Bottom + 14, right, Card.Head + 12 + 44 + 10 + (boxes ? 2 * 62 + 6 : 0) + ivHint.Height + 18);
        how.MaximumSize = new Size(right - 8, 0);
        how.Location = new Point(rx + 4, ivCard.Bottom + 16);
    }

    private void LayoutCard()
    {
        var r = card.Inner;
        for (int i = 0; i < 6; i++)
            rows[i].SetBounds(r.X, r.Y + i * 58, r.Width, 50);
        int y = r.Y + 6 * 58 + 6;
        presetLabel.Location = new Point(r.X + 2, y);
        presets.Location = new Point(r.X, presetLabel.Bottom + 8);
    }

    private void LayoutIvCard()
    {
        var r = ivCard.Inner;
        int half = (r.Width - 8) / 2;
        perfect.SetBounds(r.X, r.Y, half, 44);
        custom.SetBounds(r.X + half + 8, r.Y, r.Width - half - 8, 44);
        int y = r.Y + 54;
        if (ivBoxes[0].Visible)
        {
            int colW = r.Width / 3;
            for (int i = 0; i < 6; i++)
            {
                int cx = r.X + i % 3 * colW, cy = y + i / 3 * 62;
                ivLabels[i].Location = new Point(cx, cy);
                ivBoxes[i].Location = new Point(cx, cy + 22);
                ivBoxes[i].Width = colW - 12;
            }
            y += 2 * 62 + 6;
        }
        ivHint.MaximumSize = new Size(r.Width, 0);
        ivHint.Location = new Point(r.X, y);
    }
}

/// <summary>One stat on the Training tab. Hold + or − to keep changing; click the bar to jump.</summary>
internal sealed class TrainRow : Drawn
{
    private readonly int stat;
    private int value, ev, max = 252, effect;
    private readonly System.Windows.Forms.Timer repeat = new() { Interval = 380 };
    private int repeatStep;
    private bool draggingBar;

    public event Action<int>? Requested;

    public TrainRow(int stat)
    {
        this.stat = stat;
        Height = 50;
        repeat.Tick += (_, _) =>
        {
            repeat.Interval = 60;
            Requested?.Invoke(ev + repeatStep);
        };
    }

    public void Set(int statValue, int evValue, int maxEv, int natureEffect)
    {
        value = statValue;
        ev = evValue;
        max = maxEv;
        effect = natureEffect;
        Invalidate();
    }

    private RectangleF Minus => new(Bar.X - 52, 4, 44, Height - 8);
    private RectangleF Plus => new(Bar.Right + 8, 4, 44, Height - 8);
    private RectangleF MaxButton => new(Width - 70, 6, 64, Height - 12);
    private RectangleF Bar
    {
        get
        {
            float left = 266, right = Width - 70 - 8 - 50 - 52;
            return new RectangleF(left, (Height - 16) / 2f, Math.Max(40, right - left), 16);
        }
    }

    protected override void Draw(Graphics g)
    {
        var r = new RectangleF(1, 1, Width - 2, Height - 2);
        Theme.Fill(g, r, 12, Theme.Pill);
        Theme.StatIcon(g, stat, new RectangleF(12, (Height - 22) / 2f, 22, 22), Theme.Ink);
        Theme.Text(g, EditorPage.StatNames[stat], Theme.F(16, 1), Theme.Ink, new RectangleF(42, 0, 100, Height));
        if (effect != 0)
            Theme.Text(g, effect > 0 ? "▲" : "▼", Theme.F(13, 1), effect > 0 ? Theme.UpInk : Theme.DownInk, new RectangleF(126, 0, 20, Height), StringAlignment.Center);
        Theme.Text(g, value.ToString(), Theme.F(19, 2), Theme.Ink, new RectangleF(146, 0, 52, Height), StringAlignment.Far);

        var mouse = PointToClient(MousePosition);
        DrawButton(g, Minus, "−", Hover && Minus.Contains(mouse));
        DrawButton(g, Plus, "+", Hover && Plus.Contains(mouse));
        var bar = Bar;
        Theme.Fill(g, bar, 8, Theme.TrackLight);
        float frac = Math.Clamp(ev / (float)Math.Max(1, max), 0, 1);
        if (frac > 0)
            Theme.Fill(g, new RectangleF(bar.X, bar.Y, Math.Max(16, bar.Width * frac), bar.Height), 8, Theme.Orange);
        Theme.Text(g, ev.ToString(), Theme.F(17, 2), Theme.Ink, new RectangleF(Plus.Right + 2, 0, 46, Height), StringAlignment.Far);
        var mx = MaxButton;
        Theme.Fill(g, mx, 10, Hover && mx.Contains(mouse) ? Theme.LabelInk : Theme.Ink);
        Theme.Text(g, "Max", Theme.F(13, 1), Color.White, mx, StringAlignment.Center);
    }

    private static void DrawButton(Graphics g, RectangleF r, string text, bool hover)
    {
        Theme.Fill(g, r, 10, hover ? Theme.TrackLight : Theme.PillDown);
        Theme.Text(g, text, Theme.F(22, 2), Theme.Ink, r, StringAlignment.Center);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        if (Minus.Contains(e.Location) || Plus.Contains(e.Location))
        {
            repeatStep = Minus.Contains(e.Location) ? -4 : 4;
            Requested?.Invoke(ev + repeatStep);
            repeat.Interval = 380;
            repeat.Start();
        }
        else if (MaxButton.Contains(e.Location))
        {
            Requested?.Invoke(ev >= max ? 0 : max);
        }
        else if (RectangleF.Inflate(Bar, 0, 10).Contains(e.Location))
        {
            draggingBar = true;
            FromBar(e.X);
        }
    }

    private void FromBar(int x)
    {
        var bar = Bar;
        float frac = Math.Clamp((x - bar.X) / bar.Width, 0, 1);
        int v = (int)Math.Round(frac * max / 4) * 4;
        Requested?.Invoke(Math.Min(max, v));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (draggingBar)
            FromBar(e.X);
        bool clickable = Minus.Contains(e.Location) || Plus.Contains(e.Location) || MaxButton.Contains(e.Location) || RectangleF.Inflate(Bar, 0, 10).Contains(e.Location);
        Cursor = clickable ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        repeat.Stop();
        draggingBar = false;
        base.OnMouseUp(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        repeat.Stop();
        base.OnMouseLeave(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            repeat.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>The 5×5 nature grid: rows raise a stat, columns lower one.</summary>
internal sealed class NaturePage : EditorPage
{
    private readonly Card card = new("Pick a nature: the row goes up 10%, the column goes down 10%");
    private readonly Pill[] cells = new Pill[25];
    private readonly Pill[] rowHeads = new Pill[5], colHeads = new Pill[5];
    private readonly Label corner = W.L("Goes up ▼    Goes down ▶", 12, 1, Theme.Muted);
    private readonly Label pick = W.L("", 20, 2, Color.White);
    private readonly Pill revert, alsoReal;
    private readonly int original;
    private static readonly int[] DisplayToPkhex = [0, 1, 3, 4, 2]; // Atk, Def, SpA, SpD, Spe
    private static readonly string[] Heads = ["Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed"];

    public NaturePage(EditorScreen ed) : base(ed)
    {
        original = StatNature(Pk);
        for (int i = 0; i < 5; i++)
        {
            rowHeads[i] = new Pill(Heads[i] + "  ▲", PillKind.Dark) { Static = true, Chip = Theme.PanelHead, FontPx = 15, Radius = 10, TabStop = false, Cursor = Cursors.Default };
            colHeads[i] = new Pill(Heads[i] + "  ▼", PillKind.Dark) { Static = true, Chip = Theme.PanelHead, FontPx = 15, Radius = 10, TabStop = false, Cursor = Cursors.Default };
            card.Controls.Add(rowHeads[i]);
            card.Controls.Add(colHeads[i]);
        }
        for (int r = 0; r < 5; r++)
        {
            for (int c = 0; c < 5; c++)
            {
                int nature = DisplayToPkhex[r] * 5 + DisplayToPkhex[c];
                var p = new Pill(GameInfo.Strings.natures[nature], PillKind.Light) { FontPx = 16, Radius = 12 };
                if (r == c)
                    p.Sub = "no change";
                p.Tag = nature;
                p.Click += (_, _) => Apply(nature);
                cells[r * 5 + c] = p;
                card.Controls.Add(p);
            }
        }
        card.Controls.Add(corner);
        card.Layout += (_, _) => LayoutGrid();

        revert = W.P($"Go back to: {GameInfo.Strings.natures[original]}", PillKind.Dark, (_, _) => Apply(original), 14);
        alsoReal = W.P("✓ Change the real nature too, not just the mint", PillKind.Dark, (_, _) => { alsoReal!.Selected = !alsoReal.Selected; alsoReal.Text = (alsoReal.Selected ? "✓ " : "") + "Change the real nature too, not just the mint"; alsoReal.Fit(); }, 14);
        alsoReal.Selected = true;
        alsoReal.Visible = Pk.Format >= 8;
        Controls.AddRange([card, pick, revert, alsoReal]);
    }

    private void Apply(int nature)
    {
        var n = (Nature)nature;
        if (Pk.Format >= 8)
        {
            Pk.StatAlignment = n;
            if (alsoReal.Selected)
                Pk.Nature = n;
        }
        else
        {
            Pk.SetNature(n);
        }
        Ed.Changed();
    }

    public override void Reload()
    {
        int n = StatNature(Pk);
        foreach (var p in cells)
        {
            int nature = (int)p.Tag!;
            p.Selected = nature == n;
            p.Kind = nature / 5 == nature % 5 ? PillKind.Dark : PillKind.Light;
        }
        pick.Text = n < 25 ? $"{GameInfo.Strings.natures[n]}:  {DescribeNature(n)}" : "";
        revert.Visible = n != original;
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int gridH = Math.Min(Height - 70, Card.Head + 12 + 6 * 58 + 14);
        card.SetBounds(0, 0, Width, gridH);
        pick.Location = new Point(4, card.Bottom + 18);
        revert.Location = new Point(Width - revert.Width, card.Bottom + 14);
        alsoReal.Location = new Point(revert.Visible ? revert.Left - 10 - alsoReal.Width : Width - alsoReal.Width, card.Bottom + 14);
    }

    private void LayoutGrid()
    {
        var r = card.Inner;
        int labelW = 150, gap = 10;
        int colW = (r.Width - labelW - gap * 5) / 5;
        int rowH = Math.Min(52, (r.Height - 44 - gap * 5) / 5);
        corner.Location = new Point(r.X, r.Y + 12);
        for (int c = 0; c < 5; c++)
            colHeads[c].SetBounds(r.X + labelW + gap + c * (colW + gap), r.Y, colW, 44);
        for (int row = 0; row < 5; row++)
        {
            int y = r.Y + 44 + gap + row * (rowH + gap);
            rowHeads[row].SetBounds(r.X, y, labelW, rowH);
            for (int c = 0; c < 5; c++)
                cells[row * 5 + c].SetBounds(r.X + labelW + gap + c * (colW + gap), y, colW, rowH);
        }
    }
}

/// <summary>Tera Type (Scarlet/Violet): the type it turns into when it Terastallizes.</summary>
internal sealed class TeraPage : EditorPage
{
    private readonly Card card = new("Tera Type: the type it turns into when it Terastallizes");
    private readonly List<Pill> cells = [];
    private readonly Label pick = W.L("", 20, 2, Color.White);
    private readonly Label note = W.L("", 14, 1, Theme.Muted);
    private readonly Pill revert;
    private readonly bool locked;

    public TeraPage(EditorScreen ed) : base(ed)
    {
        var types = GameInfo.Strings.types;
        var values = Enumerable.Range(0, TeraTypeUtil.MaxType + 1).Select(i => (byte)i).Append(TeraTypeUtil.Stellar);
        foreach (var v in values)
        {
            string name = v == TeraTypeUtil.Stellar ? types[TeraTypeUtil.StellarTypeDisplayStringIndex] : types[v];
            var p = new Pill(name, PillKind.Light) { FontPx = 16, Radius = 12, Tag = v };
            try { p.Icon = Sprites.Type(v == TeraTypeUtil.Stellar ? TeraTypeUtil.StellarTypeDisplayStringIndex : v); }
            catch { p.Icon = null; }
            p.Click += (_, _) => Apply(v);
            cells.Add(p);
            card.Controls.Add(p);
        }
        card.Layout += (_, _) => LayoutGrid();
        locked = !TeraTypeUtil.CanChangeTeraType(Pk.Species) && !Ed.HaX;
        revert = W.P("Go back to the Tera Type it was caught with", PillKind.Dark, (_, _) => Revert(), 14);
        Controls.AddRange([card, pick, note, revert]);
    }

    private ITeraType T => (ITeraType)Pk;

    private void Apply(byte type)
    {
        if (locked)
        {
            Shell.Say($"{SpeciesName}'s Tera Type can't be changed in the game. (Turn on HaX to change it anyway.)");
            return;
        }
        if ((byte)T.GetTeraType() == type)
            return;
        T.SetTeraType(type);
        Ed.Changed();
    }

    private void Revert()
    {
        T.TeraTypeOverride = (MoveType)TeraTypeUtil.OverrideNone;
        Ed.Changed();
    }

    public override void Reload()
    {
        byte now = (byte)T.GetTeraType();
        foreach (var p in cells)
        {
            p.Selected = (byte)p.Tag! == now;
            p.Enabled = !locked || p.Selected;
        }
        var types = GameInfo.Strings.types;
        string Name(byte v) => v == TeraTypeUtil.Stellar ? types[TeraTypeUtil.StellarTypeDisplayStringIndex] : v < types.Length ? types[v] : "?";
        byte orig = (byte)T.TeraTypeOriginal;
        byte over = (byte)T.TeraTypeOverride;
        bool changed = over != TeraTypeUtil.OverrideNone && over != orig;
        pick.Text = $"Tera Type: {Name(now)}";
        note.Text = locked
            ? $"{SpeciesName} always has this Tera Type in the game, so it can't be changed. Turn on HaX to change it anyway."
            : changed
                ? $"It was caught with {Name(orig)}, and changed to {Name(over)}, like using Tera Shards in the game."
                : $"This is the Tera Type it was caught with. Picking another one works like using Tera Shards in the game.";
        revert.Visible = changed;
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int rows = (cells.Count + 4) / 5;
        int gridH = Math.Min(Height - 110, Card.Head + 12 + rows * 62 + 14);
        card.SetBounds(0, 0, Width, gridH);
        pick.Location = new Point(4, card.Bottom + 18);
        revert.Location = new Point(Width - revert.Width, card.Bottom + 14);
        note.MaximumSize = new Size(Math.Max(200, Width - 8), 0);
        note.Location = new Point(4, pick.Bottom + 8);
    }

    private void LayoutGrid()
    {
        var r = card.Inner;
        int gap = 10, cols = 5;
        int rows = (cells.Count + cols - 1) / cols;
        int colW = (r.Width - gap * (cols - 1)) / cols;
        int rowH = Math.Min(52, (r.Height - gap * (rows - 1)) / rows);
        for (int i = 0; i < cells.Count; i++)
            cells[i].SetBounds(r.X + (i % cols) * (colW + gap), r.Y + (i / cols) * (rowH + gap), colW, rowH);
    }
}
