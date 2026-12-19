using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>Moves: pick a space, then a move. The most-used moves on this Pokémon come first, like Showdown.</summary>
internal sealed class MovesPage : EditorPage
{
    private readonly Pill[] slots = new Pill[4];
    private readonly SearchBox search = new("Search moves");
    private readonly Pill typeFilter, learnFilter;
    private readonly Pill[] kindFilters;
    private readonly RowList list = new() { ChipWidth = 92 };
    private readonly Card detailCard = new("About this move");
    private readonly MoveInfoView detail = new();
    private readonly Pill use, remove;
    private LegalMoveInfo? learnable;
    private int type = -1, kind = -1, shown;
    private bool onlyLearnable = true;

    public MovesPage(EditorScreen ed) : base(ed)
    {
        for (int i = 0; i < 4; i++)
        {
            int slot = i;
            slots[i] = new Pill("", PillKind.Light) { FontPx = 15, Height = 52, Radius = 12 };
            slots[i].Click += (_, _) => { Ed.MoveSlot = slot; Reload(); };
            Controls.Add(slots[i]);
        }
        search.Box.TextChanged += (_, _) => Fill(false);
        search.Box.KeyDown += (_, e) => SearchKeys(e, list, () => { if (list.Selected?.Tag is int m) Use(m); });
        typeFilter = W.P("Any type  ▾", PillKind.Dark, (_, _) => TypeMenu(), 14, 40);
        learnFilter = W.P("✓ Only moves it can learn", PillKind.Dark, (_, _) =>
        {
            onlyLearnable = !onlyLearnable;
            learnFilter!.Text = (onlyLearnable ? "✓ " : "") + "Only moves it can learn";
            learnFilter.Selected = onlyLearnable;
            learnFilter.Fit();
            PerformLayout();
            Fill(false);
        }, 14, 40);
        learnFilter.Selected = true;
        // One click to see only Physical, Special or Status moves.
        kindFilters = new[] { (-1, "All moves"), (0, "Physical"), (1, "Special"), (2, "Status") }
            .Select(k => W.P(k.Item2, PillKind.Dark, (_, _) => SetKind(k.Item1), 14, 40)).ToArray();
        for (int i = 0; i < kindFilters.Length; i++)
            kindFilters[i].AccessibleName = i == 0 ? "All moves" : BattleData.CategoryName(i - 1) + " moves only";
        kindFilters[0].Selected = true;
        list.Picked += row => ShowDetail(row.Tag as int?);
        list.Activated += row => { if (row.Tag is int m) Use(m); };
        list.EmptyText = "No moves match. Try another search, or turn off \"Only moves it can learn\".";

        use = W.P("Use this move", PillKind.Accent, (_, _) => { if (list.Selected?.Tag is int m) Use(m); }, 16, 48);
        remove = W.P("Remove", PillKind.Outline, (_, _) => Remove(), 14, 48);
        detailCard.Controls.AddRange([detail, use, remove]);
        detailCard.Layout += (_, _) =>
        {
            var r = detailCard.Inner;
            int half = (r.Width - 10) * 2 / 3;
            use.SetBounds(r.X, r.Bottom - 48, half, 48);
            remove.SetBounds(r.X + half + 10, r.Bottom - 48, r.Width - half - 10, 48);
            detail.SetBounds(r.X, r.Y, r.Width, use.Top - 12 - r.Y);
        };
        Controls.AddRange([search, typeFilter, learnFilter, .. kindFilters, list, detailCard]);

        try
        {
            learnable = new LegalMoveInfo();
            learnable.ReloadMoves(new LegalityAnalysis(Pk));
        }
        catch { learnable = null; }
        if (Ed.MoveSlot is < 0 or > 3)
            Ed.MoveSlot = 0;
    }

    /// <summary>Up/Down in a search box move through the list; Enter picks.</summary>
    public static void SearchKeys(KeyEventArgs e, RowList list, Action enter)
    {
        switch (e.KeyCode)
        {
            case Keys.Down: list.MoveSelection(1); e.SuppressKeyPress = true; break;
            case Keys.Up: list.MoveSelection(-1); e.SuppressKeyPress = true; break;
            case Keys.Enter: enter(); e.SuppressKeyPress = true; break;
        }
    }

    private void TypeMenu()
    {
        var menu = new ContextMenuStrip { Font = Theme.F(14, 0) };
        menu.Items.Add("Any type").Click += (_, _) => SetType(-1);
        int count = Math.Min(18, GameInfo.Strings.types.Length);
        for (int t = 0; t < count; t++)
        {
            int pick = t;
            var item = (ToolStripMenuItem)menu.Items.Add(Theme.TypeName(t));
            item.Checked = t == type;
            item.Click += (_, _) => SetType(pick);
        }
        menu.Show(typeFilter, new Point(0, typeFilter.Height));
    }

    private void SetType(int t)
    {
        type = t;
        typeFilter.Text = (t < 0 ? "Any type" : Theme.TypeName(t)) + "  ▾";
        typeFilter.Selected = t >= 0;
        typeFilter.Fit();
        PerformLayout();
        Fill(false);
    }

    private void SetKind(int k)
    {
        kind = k;
        for (int i = 0; i < kindFilters.Length; i++)
            kindFilters[i].Selected = i - 1 == k;
        Fill(false);
    }

    private bool CanLearn(int move) => learnable is null || learnable.CanLearn((ushort)move);

    public override void Reload()
    {
        for (int i = 0; i < 4; i++)
        {
            var mv = Pk.GetMove(i);
            slots[i].Text = mv == 0 ? "Empty space" : TeamData.MoveName(mv);
            slots[i].Sub = $"Space {i + 1}";
            slots[i].Selected = i == Ed.MoveSlot;
            slots[i].Kind = mv == 0 ? PillKind.Dark : PillKind.Light;
            slots[i].Chip = mv == 0 || i == Ed.MoveSlot ? null : Theme.TypeColor(MoveInfo.GetType(mv, Pk.Context));
        }
        var current = Pk.GetMove(Ed.MoveSlot);
        remove.Enabled = current != 0;
        Fill(true);
        detailCard.PerformLayout();
    }

    private void Fill(bool keepScroll)
    {
        var query = search.Query;
        var allowed = Shell.Data.AllMoves;
        var known = Enumerable.Range(0, 4).Select(i => (int)Pk.GetMove(i)).Where(m => m != 0).ToHashSet();
        bool Matches(int id, string name) =>
            (query.Length == 0 || name.Contains(query, StringComparison.OrdinalIgnoreCase))
            && (type < 0 || MoveInfo.GetType((ushort)id, Pk.Context) == type)
            && (kind < 0 || BattleData.Category(id, Pk.Context) == kind)
            && (!onlyLearnable || CanLearn(id) || known.Contains(id));

        var rows = new List<ListRow>();
        var used = new HashSet<int>();
        var usage = BattleData.For(Pk.Context, Pk.Species, Pk.Form);
        var allowedIds = allowed.Select(c => c.Value).ToHashSet();
        if (usage is not null)
        {
            var popular = usage.Moves.Where(m => allowedIds.Contains(m.Id) && Matches(m.Id, TeamData.MoveName(m.Id))).ToList();
            if (popular.Count != 0)
            {
                rows.Add(new ListRow { Header = true, Title = $"★ Most used on {SpeciesName}", Sub = $"how many players use it · {usage.Source}" });
                foreach (var (id, pct) in popular)
                {
                    rows.Add(Row(id, known.Contains(id), $"{pct:0}%"));
                    used.Add(id);
                }
            }
        }
        var rest = allowed.Where(c => !used.Contains(c.Value) && Matches(c.Value, c.Text)).ToList();
        if (rest.Count != 0)
        {
            rows.Add(new ListRow { Header = true, Title = used.Count == 0 ? "All moves A–Z" : "Other moves A–Z", Sub = $"{rest.Count}" });
            foreach (var c in rest)
                rows.Add(Row(c.Value, known.Contains(c.Value), null));
        }
        shown = rows.Count(r => !r.Header);
        var current = (int)Pk.GetMove(Ed.MoveSlot);
        var previous = list.Selected?.Tag as int?;
        list.SetRows(rows, r => r.Tag is int m && m == (previous ?? current), keepScroll);
        if (list.Selected is null && query.Length != 0)
            list.MoveSelection(1);
        ShowDetail(list.Selected?.Tag as int? ?? (current == 0 ? null : current));
    }

    private ListRow Row(int id, bool known, string? right)
    {
        int t = MoveInfo.GetType((ushort)id, Pk.Context);
        var d = BattleData.Move(id);
        return new ListRow
        {
            Title = TeamData.MoveName(id) + (known ? "   ✓ knows it" : ""),
            Sub = d is null ? null : d.Category == 2 ? "Status move" : $"{BattleData.CategoryName(BattleData.Category(id, Pk.Context))} · Power {d.PowerText} · {d.AccuracyText}",
            Chip = Theme.TypeName(t),
            ChipColor = Theme.TypeColor(t),
            Right = right,
            Tag = id,
        };
    }

    private void ShowDetail(int? move)
    {
        detail.Set(move ?? 0, Pk);
        use.Enabled = move is > 0;
        if (move is > 0)
        {
            int at = Enumerable.Range(0, 4).FirstOrDefault(i => Pk.GetMove(i) == move.Value, -1);
            use.Text = at == Ed.MoveSlot ? "Already in this space" : at >= 0 ? $"Move to space {Ed.MoveSlot + 1}" : $"Use in space {Ed.MoveSlot + 1}";
            use.Enabled = at != Ed.MoveSlot;
        }
        else
        {
            use.Text = "Pick a move";
        }
    }

    private void Use(int move)
    {
        int slot = Ed.MoveSlot;
        int at = Enumerable.Range(0, 4).FirstOrDefault(i => Pk.GetMove(i) == move, -1);
        if (at == slot)
            return;
        if (at >= 0)
            Pk.SetMove(at, Pk.GetMove(slot)); // already known: swap the two spaces
        Pk.SetMove(slot, (ushort)move);
        Compact();
        // Go on to the next empty space, so filling four moves is four clicks.
        int empty = Enumerable.Range(0, 4).FirstOrDefault(i => Pk.GetMove(i) == 0, -1);
        Ed.MoveSlot = empty >= 0 ? empty : Enumerable.Range(0, 4).First(i => Pk.GetMove(i) == move);
        search.Box.Text = "";
        Ed.Changed();
        // Glow on the space the move went into, so it's clear where it landed.
        int landed = Enumerable.Range(0, 4).FirstOrDefault(i => Pk.GetMove(i) == move, -1);
        if (landed >= 0)
            slots[landed].Pulse();
    }

    private void Remove()
    {
        var mv = Pk.GetMove(Ed.MoveSlot);
        if (mv == 0)
            return;
        if (Enumerable.Range(0, 4).Count(i => Pk.GetMove(i) != 0) <= 1)
        {
            Shell.Say("A Pokémon needs at least one move. Pick a different move to replace it instead.");
            return;
        }
        Pk.SetMove(Ed.MoveSlot, 0);
        Compact();
        Ed.MoveSlot = Math.Min(Ed.MoveSlot, Enumerable.Range(0, 4).First(i => Pk.GetMove(i) == 0));
        Ed.Changed();
    }

    /// <summary>Moves empty spaces to the end and fills up PP, like the games do.</summary>
    private void Compact()
    {
        var moves = Enumerable.Range(0, 4).Select(i => Pk.GetMove(i)).Where(m => m != 0).ToList();
        for (int i = 0; i < 4; i++)
            Pk.SetMove(i, i < moves.Count ? moves[i] : (ushort)0);
        Pk.HealPP();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int gap = 10, w = Width;
        int slotW = (w - gap * 3) / 4;
        for (int i = 0; i < 4; i++)
            slots[i].SetBounds(i * (slotW + gap), 0, slotW, 52);
        int top = 68;
        int right = Math.Min(400, w * 34 / 100);
        int leftW = w - right - 20;
        // Row 1: search and type. Row 2: Physical / Special / Status, and "only moves it can learn".
        typeFilter.Location = new Point(leftW - typeFilter.Width, top);
        search.SetBounds(0, top, Math.Max(160, typeFilter.Left - 10), 40);
        int x = 0, row2 = top + 50;
        foreach (var k in kindFilters)
        {
            k.Location = new Point(x, row2);
            x = k.Right + 6;
        }
        learnFilter.Location = new Point(Math.Max(x + 10, leftW - learnFilter.Width), row2);
        list.SetBounds(0, row2 + 52, leftW, Math.Max(80, Height - row2 - 52));
        detailCard.SetBounds(leftW + 20, top, right, Math.Max(200, Height - top));
    }
}

/// <summary>Type, kind, power, accuracy, PP and what a move does.</summary>
internal sealed class MoveInfoView : Drawn
{
    private int move;
    private EntityContext context;
    private int pp;

    public void Set(int moveId, PKM pk)
    {
        move = moveId;
        context = pk.Context;
        try { pp = moveId == 0 ? 0 : MoveInfo.GetPP(pk.Context, (ushort)moveId); }
        catch { pp = 0; }
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        if (move == 0)
        {
            Theme.Text(g, "Click a move in the list to see what it does.", Theme.F(15, 1), Theme.Muted, new RectangleF(0, 0, Width, 60), StringAlignment.Near, StringAlignment.Near, true);
            return;
        }
        var d = BattleData.Move(move);
        int t = MoveInfo.GetType((ushort)move, context);
        Theme.Text(g, TeamData.MoveName(move), Theme.F(24, 2), Color.White, new RectangleF(0, 0, Width, 34), StringAlignment.Near, StringAlignment.Near);
        float x = 0, y = 40;
        foreach (var (text, color) in new[] { (Theme.TypeName(t), Theme.TypeColor(t)), (BattleData.CategoryName(BattleData.Category(move, context)), Theme.Deep) })
        {
            if (text.Length == 0)
                continue;
            float w = Theme.Measure(text, Theme.F(13, 1)).Width + 24;
            var r = new RectangleF(x, y, w, 26);
            Theme.Fill(g, r, 7, color);
            Theme.Text(g, text, Theme.F(13, 1), Color.White, r, StringAlignment.Center);
            x += w + 6;
        }
        y += 38;
        var boxes = new[] { ("Power", d?.PowerText ?? "—"), ("Accuracy", d?.AccuracyText ?? "—"), ("Uses (PP)", pp > 0 ? pp.ToString() : "—") };
        float bw = (Width - 16) / 3f;
        for (int i = 0; i < 3; i++)
        {
            var r = new RectangleF(i * (bw + 8), y, bw, 58);
            Theme.Fill(g, r, 10, Theme.Pill);
            Theme.Text(g, boxes[i].Item1, Theme.F(12, 1), Theme.LabelInk, new RectangleF(r.X + 10, r.Y + 6, r.Width - 16, 18), StringAlignment.Near, StringAlignment.Near);
            Theme.Text(g, boxes[i].Item2, Theme.F(boxes[i].Item2.Length > 6 ? 13 : 19, 2), Theme.Ink, new RectangleF(r.X + 10, r.Y + 24, r.Width - 16, 30), StringAlignment.Near);
        }
        y += 72;
        var text2 = d?.Text is { Length: > 0 } s ? s : "No description for this move.";
        var font = Theme.F(15, 0);
        float h = Theme.MeasureWrapped(text2, font, Width);
        Theme.Text(g, text2, font, Color.White, new RectangleF(0, y, Width, Math.Min(h + 6, Height - y)), StringAlignment.Near, StringAlignment.Near, true);
        y += h + 14;
        var tags = new List<string>();
        if (d is { Contact: true })
            tags.Add("Makes contact");
        if (d is { Priority: > 0 })
            tags.Add($"Goes first (+{d.Priority})");
        if (d is { Priority: < 0 })
            tags.Add($"Goes last ({d.Priority})");
        x = 0;
        foreach (var tag in tags)
        {
            if (y + 26 > Height)
                break;
            float w = Theme.Measure(tag, Theme.F(12.5f, 1)).Width + 22;
            var r = new RectangleF(x, y, w, 26);
            Theme.Stroke(g, r, 13, Theme.PanelEdge, 1.5f);
            Theme.Text(g, tag, Theme.F(12.5f, 1), Theme.Muted, r, StringAlignment.Center);
            x += w + 6;
        }
    }
}

/// <summary>Held item: the most-used items on this Pokémon first, then the rest in groups. Items that do nothing when held are hidden.</summary>
internal sealed class ItemPage : EditorPage
{
    private readonly SearchBox search = new("Search items");
    private readonly List<(ItemKind? Kind, Pill Pill)> filters = [];
    private readonly RowList list = new();
    private readonly Card detailCard = new("About this item");
    private readonly ItemInfoView detail = new();
    private readonly Pill give, none, showAll;
    private ItemKind? filter; // null: all
    private bool showNothing;
    private readonly List<(int Id, string Text, ItemKind[] Kinds)> items;

    public ItemPage(EditorScreen ed) : base(ed)
    {
        items = Shell.Data.Items.Where(c => c.Value != 0).Select(c => (c.Value, c.Text, ItemCatalog.Kinds(c.Value, Pk.Context))).ToList();
        search.Box.TextChanged += (_, _) => Fill(false);
        search.Box.KeyDown += (_, e) => MovesPage.SearchKeys(e, list, () => { if (list.Selected?.Tag is int i) Give(i); });
        AddFilter(null, "All");
        foreach (var g in ItemCatalog.Groups)
            if (items.Any(i => i.Kinds.Contains(g.Kind)))
                AddFilter(g.Kind, g.Label);
        list.Picked += row => ShowDetail(row.Tag as int? ?? 0);
        list.Activated += row => { if (row.Tag is int i) Give(i); };
        give = W.P("Give it", PillKind.Accent, (_, _) => { if (list.Selected?.Tag is int i) Give(i); }, 16, 48);
        none = W.P("Hold nothing", PillKind.Outline, (_, _) => Give(0), 14, 48);
        int hidden = items.Count(i => i.Kinds[0] == ItemKind.Nothing);
        showAll = W.P($"Also show the {hidden} items that do nothing when held", PillKind.Outline, (_, _) => { showNothing = !showNothing; UpdateShowAll(); Fill(false); }, 13, 40);
        showAll.Visible = hidden != 0;
        detailCard.Controls.AddRange([detail, give, none]);
        detailCard.Layout += (_, _) =>
        {
            var r = detailCard.Inner;
            int half = (r.Width - 10) * 3 / 5;
            give.SetBounds(r.X, r.Bottom - 48, half, 48);
            none.SetBounds(r.X + half + 10, r.Bottom - 48, r.Width - half - 10, 48);
            detail.SetBounds(r.X, r.Y, r.Width, give.Top - 12 - r.Y);
        };
        Controls.AddRange([search, list, detailCard, showAll]);
        SetFilter(null);
    }

    private void AddFilter(ItemKind? kind, string label)
    {
        var p = W.P(label, PillKind.Dark, (_, _) => SetFilter(kind), 14, 38);
        filters.Add((kind, p));
        Controls.Add(p);
    }

    private void UpdateShowAll()
    {
        int hidden = items.Count(i => i.Kinds[0] == ItemKind.Nothing);
        showAll.Text = showNothing ? "✓ Showing items that do nothing too" : $"Also show the {hidden} items that do nothing when held";
        showAll.Selected = showNothing;
    }

    private void SetFilter(ItemKind? f)
    {
        filter = f;
        foreach (var (k, p) in filters)
            p.Selected = k == f;
        Fill(false);
    }

    public override void Reload()
    {
        none.Enabled = Pk.HeldItem != 0;
        Fill(true);
    }

    private void Fill(bool keepScroll)
    {
        var query = search.Query;
        bool Matches(string name) => query.Length == 0 || name.Contains(query, StringComparison.OrdinalIgnoreCase);
        bool Visible((int Id, string Text, ItemKind[] Kinds) i) =>
            (showNothing || i.Kinds[0] != ItemKind.Nothing || i.Id == Pk.HeldItem) && (filter is null || i.Kinds.Contains(filter.Value));
        var shown = items.Where(i => Visible(i) && Matches(i.Text)).ToList();
        var rows = new List<ListRow>();
        var used = new HashSet<int>();

        var usage = BattleData.For(Pk.Context, Pk.Species, Pk.Form);
        if (usage is not null && filter is null)
        {
            var ok = shown.Select(i => i.Id).ToHashSet();
            var popular = usage.Items.Select(i => (Id: ItemIds.Local(i.Id, Pk.Context), i.Pct)).Where(i => ok.Contains(i.Id)).ToList();
            if (popular.Count != 0)
            {
                rows.Add(new ListRow { Header = true, Title = $"★ Most used on {SpeciesName}", Sub = $"how many players use it · {usage.Source}" });
                foreach (var (id, pct) in popular)
                {
                    rows.Add(Row(id, $"{pct:0}%"));
                    used.Add(id);
                }
            }
        }
        var order = ItemCatalog.Groups.Select(g => g.Kind).Append(ItemKind.Nothing);
        foreach (var kind in order)
        {
            var part = shown.Where(i => !used.Contains(i.Id) && (filter is null ? i.Kinds[0] == kind : kind == filter.Value)).ToList();
            if (part.Count == 0)
                continue;
            string help = kind == ItemKind.Nothing ? "Poké Balls, medicine, TMs, treasures, evolution stones and so on" : ItemCatalog.Groups.First(g => g.Kind == kind).Help;
            rows.Add(new ListRow { Header = true, Title = $"{ItemCatalog.Label(kind)}  ({part.Count})", Sub = help });
            foreach (var i in part)
                rows.Add(Row(i.Id, null));
        }
        if (!showNothing && query.Length != 0)
        {
            int hiddenHits = items.Count(i => i.Kinds[0] == ItemKind.Nothing && i.Id != Pk.HeldItem && Matches(i.Text));
            if (hiddenHits != 0)
                rows.Add(new ListRow { Header = true, Title = $"{hiddenHits} more that do nothing when held are hidden", Sub = "turn on \"Also show\" on the right to see them" });
        }
        if (rows.Count == 0)
            rows.Add(new ListRow { Header = true, Title = "Nothing matches" });
        var previous = list.Selected?.Tag as int?;
        list.SetRows(rows, r => r.Tag is int i && i == (previous ?? Pk.HeldItem), keepScroll);
        if (list.Selected is null && (query.Length != 0 || filter is not null))
            list.MoveSelection(1);
        ShowDetail(list.Selected?.Tag as int? ?? Pk.HeldItem);
    }

    private ListRow Row(int id, string? right)
    {
        int modern = ItemIds.Modern(id, Pk.Context);
        return new ListRow
        {
            Title = ItemIds.Name(id, Pk.Context) + (id == Pk.HeldItem ? "   ✓ holding it" : ""),
            Sub = (ItemCatalog.Primary(id, Pk.Context) == ItemKind.Training ? ItemCatalog.Outside(modern) ?? BattleData.Item(modern) : BattleData.Item(modern) ?? ItemCatalog.Outside(modern))
                ?? (ItemCatalog.Primary(id, Pk.Context) == ItemKind.Nothing ? "Does nothing when held" : null),
            IconLoader = () => Sprites.Item(modern, Pk.Context),
            Right = right,
            Tag = id,
        };
    }

    private void ShowDetail(int item)
    {
        detail.Set(item, Pk.Context);
        give.Enabled = item != 0 && item != Pk.HeldItem;
        give.Text = item != 0 && item == Pk.HeldItem ? "Already holding it" : $"Give it to {SpeciesName}";
    }

    private void Give(int item)
    {
        if (item == Pk.HeldItem)
            return;
        Pk.HeldItem = item;
        search.Box.Text = "";
        Ed.Changed();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int right = Math.Min(400, Width * 34 / 100);
        int leftW = Width - right - 20;
        search.SetBounds(0, 0, leftW, 40);
        int x = 0, y = 50;
        foreach (var (_, p) in filters)
        {
            if (x > 0 && x + p.Width > leftW)
            {
                x = 0;
                y += p.Height + 6;
            }
            p.Location = new Point(x, y);
            x += p.Width + 6;
        }
        int top = y + 38 + 12;
        list.SetBounds(0, top, leftW, Math.Max(80, Height - top));
        detailCard.SetBounds(leftW + 20, 0, right, Math.Min(Height - 56, 420));
        showAll.SetBounds(leftW + 20, detailCard.Bottom + 12, right, 40);
    }
}

internal sealed class ItemInfoView : Drawn
{
    private int item;
    private EntityContext context;

    public void Set(int id, EntityContext ctx)
    {
        item = id;
        context = ctx;
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        if (item == 0)
        {
            Theme.Text(g, "Holding nothing. Click an item in the list to see what it does.", Theme.F(15, 1), Theme.Muted, new RectangleF(0, 0, Width, 60), StringAlignment.Near, StringAlignment.Near, true);
            return;
        }
        int modern = ItemIds.Modern(item, context);
        var icon = Sprites.Item(modern, context);
        float x = 0;
        if (icon is not null)
        {
            Theme.Sprite(g, icon, new RectangleF(0, 0, icon.Width * 2, icon.Height * 2));
            x = icon.Width * 2 + 10;
        }
        float head = Math.Max(48, icon?.Height * 2 ?? 0);
        Theme.Text(g, ItemIds.Name(item, context), Theme.F(22, 2), Color.White, new RectangleF(x, 0, Width - x, head - 18), StringAlignment.Near);
        var kinds = ItemCatalog.Kinds(item, context);
        Theme.Text(g, string.Join(" · ", kinds.Select(ItemCatalog.Label)), Theme.F(13, 1), Theme.Muted, new RectangleF(x, head - 20, Width - x, 20), StringAlignment.Near);
        float y = head + 10;
        var battle = BattleData.Item(modern);
        var outside = ItemCatalog.Outside(modern);
        var text = battle is not null && outside is not null ? $"{battle}\n\nOutside battle: {outside}"
            : battle ?? outside ?? (kinds[0] == ItemKind.Nothing ? "Holding this does nothing. It's used from the bag instead." : "No description for this item.");
        Theme.Text(g, text, Theme.F(15, 0), Color.White, new RectangleF(0, y, Width, Height - y), StringAlignment.Near, StringAlignment.Near, true);
    }
}

/// <summary>Ability: the species' own abilities (with how often players pick each), or any ability in HaX. What each one does shows on the right.</summary>
internal sealed class AbilityPage : EditorPage
{
    private readonly RowList list = new();
    private readonly SearchBox search = new("Search every ability");
    private readonly Label note = W.L("", 14, 1, Theme.Muted);
    private readonly Card detailCard = new("What it does");
    private readonly AbilityInfoView detail = new();
    private readonly Pill give;

    public AbilityPage(EditorScreen ed) : base(ed)
    {
        list.Picked += row => ShowDetail(row.Tag as int? ?? Pk.Ability);
        list.Activated += row => { if (row.Tag is int a) Apply(a); };
        search.Box.TextChanged += (_, _) => Fill(false);
        search.Box.KeyDown += (_, e) => MovesPage.SearchKeys(e, list, () => { if (list.Selected?.Tag is int a) Apply(a); });
        search.Visible = Ed.HaX;
        note.Text = Ed.HaX
            ? "HaX is on, so you can give it any ability. Ones it can't normally have show as not legal. Click one to see what it does."
            : "These are the abilities it can have. Click one to see what it does. (Turn on HaX to pick any ability.)";
        give = W.P("Give it this ability", PillKind.Accent, (_, _) => { if (list.Selected?.Tag is int a) Apply(a); }, 16, 48);
        detailCard.Controls.AddRange([detail, give]);
        detailCard.Layout += (_, _) =>
        {
            var r = detailCard.Inner;
            give.SetBounds(r.X, r.Bottom - 48, r.Width, 48);
            detail.SetBounds(r.X, r.Y, r.Width, give.Top - 12 - r.Y);
        };
        Controls.AddRange([search, note, list, detailCard]);
    }

    public override void Reload() => Fill(true);

    private void Fill(bool keepScroll)
    {
        var rows = new List<ListRow>();
        var own = Shell.Data.GetAbilities(Pk.Species, Pk.Form);
        var usage = BattleData.For(Pk.Context, Pk.Species, Pk.Form);
        var query = search.Query;
        rows.Add(new ListRow { Header = true, Title = $"{SpeciesName}'s abilities", Sub = usage is null ? null : $"how many players use it · {usage.Source}" });
        foreach (var c in own)
        {
            var pct = usage?.Abilities.FirstOrDefault(a => a.Id == c.Value).Pct ?? 0;
            bool hidden = c.Text.EndsWith("(hidden ability)", StringComparison.Ordinal);
            rows.Add(new ListRow
            {
                Title = ShowdownImporter.AbilityName(c.Value) + (c.Value == Pk.Ability ? "   ✓ has it" : ""),
                Sub = (hidden ? "Hidden ability · " : "") + (BattleData.Ability(c.Value) ?? (hidden ? "rarer to find in the game" : "Normal ability")),
                Right = pct > 0 ? $"{pct:0}%" : null,
                Tag = c.Value,
            });
        }
        if (Ed.HaX)
        {
            var ownIds = own.Select(c => c.Value).ToHashSet();
            var rest = Shell.Data.AllAbilities.Where(c => !ownIds.Contains(c.Value) && (query.Length == 0 || c.Text.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();
            rows.Add(new ListRow { Header = true, Title = "Every other ability (HaX)", Sub = $"{rest.Count}" });
            rows.AddRange(rest.Select(c => new ListRow
            {
                Title = c.Text + (c.Value == Pk.Ability ? "   ✓ has it" : ""),
                Sub = BattleData.Ability(c.Value),
                Tag = c.Value,
            }));
        }
        var previous = list.Selected?.Tag as int?;
        list.SetRows(rows, r => r.Tag is int a && a == (previous ?? Pk.Ability), keepScroll);
        if (list.Selected is null && query.Length != 0)
            list.MoveSelection(1);
        ShowDetail(list.Selected?.Tag as int? ?? Pk.Ability);
    }

    private void ShowDetail(int ability)
    {
        var own = Shell.Data.GetAbilities(Pk.Species, Pk.Form);
        var mineText = own.FirstOrDefault(c => c.Value == ability)?.Text;
        string kind = mineText is null ? "Not one of its normal abilities (HaX)"
            : mineText.EndsWith("(hidden ability)", StringComparison.Ordinal) ? "Hidden ability: rarer to find in the game" : $"One of {SpeciesName}'s normal abilities";
        detail.Set(ShowdownImporter.AbilityName(ability), kind, BattleData.Ability(ability) ?? "No description for this ability.");
        give.Enabled = ability != 0 && ability != Pk.Ability;
        give.Text = ability == Pk.Ability ? "Already has it" : "Give it this ability";
    }

    private void Apply(int ability)
    {
        if (ability == Pk.Ability)
            return;
        int index = Pk.PersonalInfo.GetIndexOfAbility(ability);
        if (index >= 0)
        {
            Pk.SetAbilityIndex(index);
            if (Pk.Ability != ability)
                Pk.SetAbility(ability);
        }
        else
        {
            Pk.Ability = ability;
            if (Pk.Ability != ability)
            {
                Shell.Say("This game works the ability out from the Pokémon itself, so it can't be given one it can't normally have.");
                Reload();
                return;
            }
        }
        Ed.Changed();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int right = Math.Min(400, Width * 34 / 100);
        int leftW = Width - right - 20;
        int y = 0;
        if (search.Visible)
        {
            search.SetBounds(0, 0, Math.Min(360, leftW), 40);
            y = 52;
        }
        note.MaximumSize = new Size(leftW, 0);
        note.Location = new Point(2, y);
        y = note.Bottom + 12;
        list.SetBounds(0, y, leftW, Math.Max(80, Height - y));
        detailCard.SetBounds(leftW + 20, 0, right, Math.Min(Height, 360));
    }
}

internal sealed class AbilityInfoView : Drawn
{
    private string name = "", kind = "", text = "";

    public void Set(string abilityName, string abilityKind, string description)
    {
        name = abilityName;
        kind = abilityKind;
        text = description;
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        Theme.Text(g, name, Theme.F(22, 2), Color.White, new RectangleF(0, 0, Width, 36), StringAlignment.Near);
        Theme.Text(g, kind, Theme.F(13, 1), Theme.Muted, new RectangleF(0, 38, Width, 22), StringAlignment.Near);
        Theme.Text(g, text, Theme.F(16, 0), Color.White, new RectangleF(0, 70, Width, Height - 70), StringAlignment.Near, StringAlignment.Near, true);
    }
}

/// <summary>Form: regional forms, Mega-capable forms and so on, with a picture of each.</summary>
internal sealed class FormPage : EditorPage
{
    private readonly RowList list = new();

    public FormPage(EditorScreen ed) : base(ed)
    {
        list.Picked += row => { if (row.Tag is int f) Apply((byte)f); };
        Controls.Add(list);
    }

    public override void Reload()
    {
        var forms = Shell.Data.GetForms(Pk.Species);
        var rows = new List<ListRow> { new() { Header = true, Title = $"Forms {SpeciesName} can have in this game" } };
        foreach (var f in forms)
        {
            byte form = (byte)f.Value;
            var pi = Shell.SAV.Personal.GetFormEntry(Pk.Species, form);
            rows.Add(new ListRow
            {
                Title = f.Text,
                Sub = pi.Type1 == pi.Type2 ? Theme.TypeName(pi.Type1) : $"{Theme.TypeName(pi.Type1)} · {Theme.TypeName(pi.Type2)}",
                IconLoader = () => Sprites.Pokemon(Pk.Species, form, Pk.IsShiny, Pk.Context, Pk.Gender),
                Tag = f.Value,
            });
        }
        list.SetRows(rows, r => r.Tag is int f && f == Pk.Form, true);
    }

    private void Apply(byte form)
    {
        if (form == Pk.Form)
            return;
        int abilityIndex = Pk.AbilityNumber switch { 2 => 1, 4 => 2, _ => 0 };
        Pk.Form = form;
        try { Pk.RefreshAbility(abilityIndex); }
        catch { }
        Ed.Changed();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        list.SetBounds(0, 0, Math.Min(Width, 620), Height);
    }
}

/// <summary>Pick a species from a searchable list with pictures.</summary>
internal sealed class SpeciesPickerScreen : Screen
{
    private readonly Label title;
    private readonly SearchBox search = new("Type a name, like Pikachu");
    private readonly RowList list = new();
    private readonly Card previewCard = new("", header: false);
    private readonly BigSprite preview = new();
    private readonly Label previewName = W.L("", 24, 2, Color.White), previewTypes = W.L("", 14, 1, Theme.Muted);
    private readonly Pill pick;
    private readonly Action<ushort, byte> picked;
    private readonly string section;

    public override string Section => section;

    public SpeciesPickerScreen(Shell shell, string heading, Action<ushort, byte> picked, string section = "pokemon") : base(shell)
    {
        this.picked = picked;
        this.section = section;
        title = W.L(heading, 26, 2, Color.White);
        search.Box.TextChanged += (_, _) => Fill();
        search.Box.KeyDown += (_, e) => MovesPage.SearchKeys(e, list, Pick);
        list.Picked += row => ShowPreview(row.Tag as int? ?? 0);
        list.Activated += _ => Pick();
        list.EmptyText = "No Pokémon with that name in this game.";
        previewCard.Controls.AddRange([preview, previewName, previewTypes]);
        previewCard.Layout += (_, _) =>
        {
            var r = previewCard.Inner;
            preview.SetBounds(r.X, r.Y, r.Width, Math.Min(260, r.Height - 90));
            previewName.Location = new Point(r.X + 4, preview.Bottom + 10);
            previewTypes.Location = new Point(r.X + 6, previewName.Bottom + 4);
        };
        Body.Controls.AddRange([title, search, list, previewCard]);

        Footer.AddLeft(W.P("‹ Back", PillKind.Link, (_, _) => Shell.Back()));
        pick = Footer.AddRight(W.P("Pick this Pokémon", PillKind.Accent, (_, _) => Pick(), 16));
        Fill();
    }

    public override void OnShown()
    {
        search.Box.Focus();
    }

    private void Fill()
    {
        var q = search.Query;
        ListRow Row(Choice c)
        {
            ushort sp = (ushort)c.Value;
            var pi = SAV.Personal[sp];
            return new ListRow
            {
                Title = c.Text,
                Sub = pi.Type1 == pi.Type2 ? Theme.TypeName(pi.Type1) : $"{Theme.TypeName(pi.Type1)} · {Theme.TypeName(pi.Type2)}",
                IconLoader = () => Sprites.Pokemon(sp, 0, false, SAV.Context),
                Tag = c.Value,
            };
        }
        var matches = Shell.Data.Species
            .Where(c => q.Length == 0 || c.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => q.Length != 0 && !c.Text.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            .ThenBy(c => c.Text)
            .ToList();
        var rows = new List<ListRow>();
        if (q.Length == 0)
        {
            // Fewer choices to look through: the ones players use most come first, like the moves and items.
            var byId = matches.GroupBy(c => c.Value).ToDictionary(g => g.Key, g => g.First());
            var popular = BattleData.Popular(SAV.Context).Where(id => byId.ContainsKey(id)).Take(18).ToList();
            if (popular.Count != 0)
            {
                rows.Add(new ListRow { Header = true, Title = "★ Popular in battles", Sub = "used most by players on Smogon" });
                rows.AddRange(popular.Select(id => Row(byId[id])));
                rows.Add(new ListRow { Header = true, Title = "All Pokémon A–Z", Sub = $"{matches.Count}" });
            }
        }
        rows.AddRange(matches.Select(Row));
        list.SetRows(rows);
        if (rows.Count != 0)
            list.MoveSelection(1);
        else
            ShowPreview(0);
    }

    private void ShowPreview(int species)
    {
        pick.Enabled = species != 0;
        if (species == 0)
        {
            preview.Image = null;
            previewName.Text = previewTypes.Text = "";
            return;
        }
        var pi = SAV.Personal[species];
        preview.Image = Sprites.Pokemon((ushort)species, 0, false, SAV.Context);
        previewName.Text = ShowdownImporter.SpeciesName((ushort)species);
        previewTypes.Text = pi.Type1 == pi.Type2 ? Theme.TypeName(pi.Type1) : $"{Theme.TypeName(pi.Type1)} · {Theme.TypeName(pi.Type2)}";
        previewCard.PerformLayout();
    }

    private void Pick()
    {
        if (list.Selected?.Tag is not int species || species == 0)
            return;
        // Finding a legal way to make it can take a moment: show that on the button.
        pick.ProgressText = "Getting it ready…";
        pick.Progress = 0.6f;
        pick.Refresh();
        try { picked((ushort)species, 0); }
        finally
        {
            if (!pick.IsDisposed)
                pick.Progress = null;
        }
    }

    protected override void LayoutBody()
    {
        var a = Area;
        title.Location = new Point(a.X, a.Y);
        int right = Math.Min(380, a.Width * 34 / 100);
        int leftW = a.Width - right - 20;
        search.SetBounds(a.X, title.Bottom + 14, Math.Min(leftW, 460), 44);
        list.SetBounds(a.X, search.Bottom + 12, leftW, Math.Max(80, a.Bottom - search.Bottom - 12));
        previewCard.SetBounds(a.Right - right, a.Y, right, Math.Min(a.Height, 420));
    }
}

/// <summary>Makes a new Pokémon ready to use: the moves, item and ability players use most, at level 50.</summary>
internal static class NewMon
{
    public static PKM? Make(Shell shell, ushort species, byte form)
    {
        var sav = shell.SAV;
        var set = TeamMember.Create(sav, species);
        set.Form = form;
        set.Level = 50;
        var usage = BattleData.For(sav.Context, species, form);
        var pi = sav.Personal.GetFormEntry(species, form);
        if (usage is not null)
        {
            foreach (var (id, _) in usage.Abilities)
            {
                if (pi.GetIndexOfAbility(id) >= 0)
                {
                    set.Ability = id;
                    break;
                }
            }
            if (sav.Generation >= 2)
            {
                var items = shell.Data.Items.Select(c => c.Value).ToHashSet();
                foreach (var (modern, _) in usage.Items)
                {
                    int id = ItemIds.Local(modern, sav.Context);
                    if (id > 0 && items.Contains(id) && ItemRestrictions.IsHeldItemAllowed(id, sav.Context))
                    {
                        set.HeldItem = id;
                        break;
                    }
                }
            }
        }

        // No usage data (or its favourite ability doesn't exist in this game yet): use the species' first ability.
        if (set.Ability <= 0 && pi is IPersonalAbility abilities && abilities.AbilityCount > 0)
            set.Ability = abilities.GetAbilityAtIndex(0);

        var notes = new List<ImportNote>();
        var pk = ShowdownImporter.Build(sav, set, shell.Host.HaX, notes, includeParseErrors: false, shell.Host.Language);
        if (pk is null)
        {
            Shell.Say(notes.FirstOrDefault()?.Text ?? "That Pokémon can't be made in this game.");
            return null;
        }

        var moves = new List<ushort>();
        try
        {
            var la = new LegalityAnalysis(pk);
            if (usage is not null)
            {
                var info = new LegalMoveInfo();
                info.ReloadMoves(la);
                var allowed = shell.Data.AllMoves.Select(c => c.Value).ToHashSet();
                moves.AddRange(usage.Moves.Where(m => allowed.Contains(m.Id) && info.CanLearn((ushort)m.Id)).Select(m => (ushort)m.Id).Take(4));
            }
            if (moves.Count < 4)
            {
                Span<ushort> suggested = stackalloc ushort[4];
                la.GetSuggestedCurrentMoves(suggested);
                foreach (var m in suggested)
                    if (m != 0 && moves.Count < 4 && !moves.Contains(m))
                        moves.Add(m);
            }
        }
        catch { }
        if (moves.Count != 0)
        {
            for (int i = 0; i < 4; i++)
                pk.SetMove(i, i < moves.Count ? moves[i] : (ushort)0);
            pk.HealPP();
        }
        pk.ResetPartyStats();
        pk.RefreshChecksum();

        // Give it a real origin (where it was caught) so it passes the legality check, when PKHeX can find one.
        return Legalizer.TryLegal(sav, pk) ?? pk;
    }
}
