using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>A party or box space.</summary>
internal readonly record struct SlotRef(bool Party, int Box, int Slot)
{
    public const string Format = "ShowdownPlus.SlotRef";
}

/// <summary>The home screen: party on the left, the current box in the middle, a quick look at the picked Pokémon on the right.</summary>
internal sealed class HomeScreen : Screen
{
    private readonly Card partyCard, boxCard, quickCard;
    private readonly SlotStrip party;
    private readonly BoxGrid grid;
    private readonly Pill prev, next, boxName;
    private readonly SearchBox search;
    private readonly Label count;
    private readonly QuickLook quick;
    private int box;
    private SlotRef? selected;
    private SlotRef? pulseNext;

    /// <summary>The box being shown.</summary>
    public int CurrentBox => box;

    public HomeScreen(Shell shell) : base(shell)
    {
        partyCard = new Card("Party");
        party = new SlotStrip { Dock = DockStyle.Fill };
        partyCard.Controls.Add(party);
        party.Picked += i => SelectSlot(new SlotRef(true, 0, i));
        party.Activated += i => Edit(new SlotRef(true, 0, i));
        party.Dropped += (from, i) => MoveSlot(from, new SlotRef(true, 0, i));

        boxCard = new Card("");
        prev = new Pill("", PillKind.Light) { Arrow = -1, Width = 36, Height = 36 };
        next = new Pill("", PillKind.Light) { Arrow = 1, Width = 36, Height = 36 };
        boxName = new Pill("Box 1  ▾", PillKind.Dark) { FontPx = 17, Height = 36 };
        prev.Click += (_, _) => ShowBox(box - 1);
        next.Click += (_, _) => ShowBox(box + 1);
        boxName.Click += (_, _) => BoxMenu();
        count = W.L("", 14, 1, Theme.Muted);
        search = new SearchBox("Find a Pokémon, then press Enter");
        search.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            e.SuppressKeyPress = true;
            Find(search.Query);
        };
        grid = new BoxGrid();
        grid.Picked += i => SelectSlot(new SlotRef(false, box, i));
        grid.Activated += i => Edit(new SlotRef(false, box, i));
        grid.Dropped += (from, i) => MoveSlot(from, new SlotRef(false, box, i));
        boxCard.Controls.AddRange([prev, next, boxName, count, search, grid]);
        boxCard.Layout += (_, _) => LayoutBoxCard();

        quickCard = new Card("Quick look");
        quick = new QuickLook(this) { Dock = DockStyle.Fill };
        quickCard.Controls.Add(quick);

        Body.Controls.AddRange([partyCard, boxCard, quickCard]);

        Footer.AddLeft(W.L("Click a Pokémon to see it   ·   Double-click to change it   ·   Drag to move it", 14, 1, Theme.Muted));
        Footer.AddRight(W.P("Bring in a team from Showdown", PillKind.Light, (_, _) => Shell.Navigate("teams")));
    }

    public override void OnShown()
    {
        box = Math.Clamp(box, 0, Math.Max(0, SAV.BoxCount - 1));
        partyCard.Visible = SAV.HasParty;
        boxCard.Visible = SAV.HasBox;
        if (selected is null)
            selected = SAV.HasParty && SAV.PartyCount > 0 ? new SlotRef(true, 0, 0) : SAV.HasBox ? new SlotRef(false, box, 0) : null;
        Reload();
        PerformLayout();
        if (pulseNext is { } p)
        {
            pulseNext = null;
            Pulse(p);
        }
    }

    /// <summary>A quick glow on a space, to show where something just landed.</summary>
    private void Pulse(SlotRef s)
    {
        if (s.Party)
            party.PulseSlot(s.Slot);
        else if (s.Box == box)
            grid.PulseSlot(s.Slot);
    }

    /// <summary>Where a space is on screen (for growing the next screen out of it).</summary>
    private Rectangle? ScreenRect(SlotRef s)
    {
        if (s.Party)
            return party.Visible && party.IsHandleCreated ? party.ScreenRect(s.Slot) : null;
        return s.Box == box && grid.Visible && grid.IsHandleCreated ? grid.ScreenRect(s.Slot) : null;
    }

    /// <summary>The first-time tour of this screen.</summary>
    public List<Tour.Step> TourSteps()
    {
        var bar = Shell.Bar;
        bool real = Shell.HasRealSave;
        var steps = new List<Tour.Step>
        {
            new(() => null, "Welcome to the new look!", "Here's a quick tour. It takes half a minute, and the Help button at the top shows it again any time."),
            new(() => boxCard, "Your boxes", "Every Pokémon in this box. Click one to see it, double-click to change it, or click an empty space to add a new one. The arrows at the top switch boxes."),
            new(() => partyCard, "Your party", "The six Pokémon that travel with you. Drag a Pokémon to move it between your party and your boxes."),
            new(() => quickCard, "Quick look", "Whatever you click shows up here. Press \"Change this Pokémon\" to pick its moves, item, nature and more."),
            new(() => bar.NavPill("teams"), "Teams", "Got a team in Pokémon Showdown? Copy it there, paste it here, and add the whole team to your game in one click."),
        };
        if (bar.NavPill("bag") is { Visible: true })
            steps.Add(new(() => bar.NavPill("bag"), "Bag, Trainer and More", "Your items, your trainer card, and everything else in the save, like the Pokédex and story progress. Each one is a click away up here."));
        steps.AddRange(
        [
            new(() => bar.SavePill, real ? "Save to my game" : "Open my save", real
                ? "Changes stay in PKHeX until you press this. Then they're written into your game's save file."
                : "Start here: open your game's save file, so you can see and change your own Pokémon."),
            new(() => bar.ClassicPill, "Classic view", "This switches to PKHeX's original screen. To come back, open the Teams menu there and pick \"Switch to the new look\"."),
        ]);
        return steps;
    }

    protected override void LayoutBody()
    {
        var a = Area;
        int gap = 20;
        int partyW = partyCard.Visible ? 250 : 0;
        int quickW = a.Width >= 1180 ? 340 : 300;
        int x = a.X;
        if (partyCard.Visible)
        {
            partyCard.SetBounds(x, a.Y, partyW, a.Height);
            x += partyW + gap;
        }
        quickCard.SetBounds(a.Right - quickW, a.Y, quickW, a.Height);
        boxCard.SetBounds(x, a.Y, Math.Max(200, quickCard.Left - gap - x), a.Height);
    }

    private void LayoutBoxCard()
    {
        int w = boxCard.Width;
        prev.Location = new Point(8, 4);
        next.Location = new Point(w - 8 - next.Width, 4);
        boxName.Fit();
        boxName.Location = new Point((w - boxName.Width) / 2, 4);
        var inner = boxCard.Inner;
        int searchW = Math.Min(280, inner.Width / 2);
        search.SetBounds(inner.Right - searchW, inner.Top, searchW, 40);
        count.Location = new Point(inner.Left + 2, inner.Top + (40 - count.Height) / 2);
        grid.SetBounds(inner.Left, inner.Top + 52, inner.Width, inner.Height - 52);
    }

    public void Reload()
    {
        if (SAV.HasParty)
        {
            var mons = new PKM?[6];
            for (int i = 0; i < SAV.PartyCount && i < 6; i++)
                mons[i] = SAV.GetPartySlotAtIndex(i);
            party.Set(mons, selected is { Party: true } s ? s.Slot : -1);
            partyCard.RightText = $"{SAV.PartyCount} / 6";
        }
        if (SAV.HasBox)
        {
            int n = SAV.BoxSlotCount;
            var mons = new PKM?[n];
            var locked = new bool[n];
            int used = 0;
            for (int i = 0; i < n; i++)
            {
                var pk = SAV.GetBoxSlotAtIndex(box, i);
                mons[i] = pk.Species == 0 ? null : pk;
                locked[i] = SAV.IsBoxSlotOverwriteProtected(box, i);
                if (mons[i] is not null)
                    used++;
            }
            grid.Set(mons, locked, selected is { Party: false } s && s.Box == box ? s.Slot : -1);
            boxName.Text = ShowdownImporter.BoxName(SAV, box) + "  ▾";
            count.Text = $"{used} of {n} spaces used";
            prev.Enabled = box > 0;
            next.Enabled = box < SAV.BoxCount - 1;
            LayoutBoxCard();
        }
        quick.Show(selected, SelectedMon());
    }

    public PKM? SelectedMon()
    {
        if (selected is not { } s)
            return null;
        if (s.Party)
            return s.Slot < SAV.PartyCount ? SAV.GetPartySlotAtIndex(s.Slot) : null;
        var pk = SAV.GetBoxSlotAtIndex(s.Box, s.Slot);
        return pk.Species == 0 ? null : pk;
    }

    private void SelectSlot(SlotRef slot)
    {
        selected = slot;
        party.SetSelected(slot.Party ? slot.Slot : -1);
        grid.SetSelected(!slot.Party && slot.Box == box ? slot.Slot : -1);
        quick.Show(selected, SelectedMon());
    }

    private void ShowBox(int index)
    {
        if (index < 0 || index >= SAV.BoxCount)
            return;
        box = index;
        Reload();
    }

    private void BoxMenu()
    {
        var menu = new ContextMenuStrip { Font = Theme.F(14, 0) };
        for (int b = 0; b < SAV.BoxCount; b++)
        {
            int used = 0;
            for (int s = 0; s < SAV.BoxSlotCount; s++)
                if (SAV.GetBoxSlotAtIndex(b, s).Species != 0)
                    used++;
            int target = b;
            var item = menu.Items.Add($"{ShowdownImporter.BoxName(SAV, b)}   ({used}/{SAV.BoxSlotCount})");
            item.Click += (_, _) => ShowBox(target);
            if (b == box)
                ((ToolStripMenuItem)item).Checked = true;
        }
        menu.Show(boxName, new Point(0, boxName.Height));
    }

    private void Find(string text)
    {
        if (text.Length == 0)
            return;
        var list = GameInfo.Strings.specieslist;
        int start = selected is { Party: false } s ? s.Box * SAV.BoxSlotCount + s.Slot + 1 : 0;
        int total = SAV.BoxCount * SAV.BoxSlotCount;
        for (int k = 0; k < total; k++)
        {
            int i = (start + k) % total;
            int b = i / SAV.BoxSlotCount, slot = i % SAV.BoxSlotCount;
            var pk = SAV.GetBoxSlotAtIndex(b, slot);
            if (pk.Species == 0 || pk.Species >= list.Length)
                continue;
            if (list[pk.Species].Contains(text, StringComparison.OrdinalIgnoreCase) || pk.Nickname.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                box = b;
                selected = new SlotRef(false, b, slot);
                Reload();
                return;
            }
        }
        Shell.Say($"No Pokémon called \"{text}\" in your boxes.", "Find");
    }

    /// <summary>Opens the editor for a space. An empty space starts the "add a Pokémon" flow.</summary>
    public void Edit(SlotRef slot)
    {
        selected = slot;
        var pk = SelectedMon();
        if (pk is null)
        {
            AddNew(slot);
            return;
        }
        Shell.Go(new EditorScreen(Shell, pk, "My Pokémon", edited => Write(slot, edited)), ScreenRect(slot));
    }

    public void AddNew(SlotRef slot)
    {
        if (!slot.Party && SAV.IsBoxSlotOverwriteProtected(slot.Box, slot.Slot))
        {
            Shell.Say("That space is locked by the game (for example, it's part of a battle team), so nothing can go there.");
            return;
        }
        if (slot.Party && SAV.PartyCount >= 6)
            return;
        var from = ScreenRect(slot);
        Shell.Go(new SpeciesPickerScreen(Shell, "Add a Pokémon", (species, form) =>
        {
            var pk = NewMon.Make(Shell, species, form);
            if (pk is null)
                return;
            Shell.Back();
            var target = slot.Party ? new SlotRef(true, 0, SAV.PartyCount) : slot;
            Shell.Go(new EditorScreen(Shell, pk, "My Pokémon", edited => Write(target, edited), isNew: true));
        }), from);
    }

    private string? Write(SlotRef slot, PKM pk)
    {
        if (slot.Party)
        {
            int index = Math.Min(slot.Slot, SAV.PartyCount);
            if (index >= 6)
                return "Your party is full.";
            SAV.SetPartySlotAtIndex(pk, index, EntityImportSettings.All);
            selected = new SlotRef(true, 0, index);
            pulseNext = selected;
        }
        else
        {
            if (SAV.IsBoxSlotOverwriteProtected(slot.Box, slot.Slot))
                return "That space is locked by the game, so it can't be changed here.";
            SAV.SetBoxSlotAtIndex(pk, slot.Box, slot.Slot, EntityImportSettings.All);
            selected = slot;
            pulseNext = slot;
        }
        Shell.SaveChanged();
        return null;
    }

    /// <summary>Releases the picked Pokémon, after asking.</summary>
    public void Remove() => Release(confirmed: false);

    /// <summary>Releases the picked Pokémon. confirmed: the Release button was held down, so don't ask again.</summary>
    public void Release(bool confirmed)
    {
        if (selected is not { } s || SelectedMon() is not { } pk)
            return;
        var name = ShowdownImporter.SpeciesName(pk.Species);
        if (s.Party)
        {
            if (SAV.PartyCount <= 1)
            {
                Shell.Say("Your party needs at least one Pokémon.");
                return;
            }
            if (!confirmed && !Shell.Ask($"Release {name} from your party? This can't be undone once you save your game."))
                return;
            SAV.DeletePartySlot(s.Slot);
            selected = new SlotRef(true, 0, Math.Min(s.Slot, SAV.PartyCount - 1));
        }
        else
        {
            if (SAV.IsBoxSlotOverwriteProtected(s.Box, s.Slot))
            {
                Shell.Say("That space is locked by the game, so it can't be changed here.");
                return;
            }
            if (!confirmed && !Shell.Ask($"Release {name} from your box? This can't be undone once you save your game."))
                return;
            SAV.SetBoxSlotAtIndex(SAV.BlankPKM, s.Box, s.Slot, EntityImportSettings.None);
        }
        Shell.SaveChanged();
        Reload();
    }

    /// <summary>Drag and drop: swaps two spaces, or moves into an empty one.</summary>
    private void MoveSlot(SlotRef from, SlotRef to)
    {
        if (from == to)
            return;
        if ((!from.Party && SAV.IsBoxSlotOverwriteProtected(from.Box, from.Slot)) || (!to.Party && SAV.IsBoxSlotOverwriteProtected(to.Box, to.Slot)))
        {
            Shell.Say("One of those spaces is locked by the game, so it can't be moved here.");
            return;
        }
        PKM? Get(SlotRef s) => s.Party
            ? (s.Slot < SAV.PartyCount ? SAV.GetPartySlotAtIndex(s.Slot) : null)
            : SAV.GetBoxSlotAtIndex(s.Box, s.Slot) is { Species: not 0 } p ? p : null;

        var a = Get(from);
        var b = Get(to);
        if (a is null)
            return;

        if (from.Party && to.Party)
        {
            if (b is null)
                return; // the party has no gaps, so there's nothing to move into
            SAV.SetPartySlotAtIndex(b, from.Slot, EntityImportSettings.None);
            SAV.SetPartySlotAtIndex(a, to.Slot, EntityImportSettings.None);
        }
        else if (!from.Party && !to.Party)
        {
            SAV.SetBoxSlotAtIndex(a, to.Box, to.Slot, EntityImportSettings.None);
            SAV.SetBoxSlotAtIndex(b ?? SAV.BlankPKM, from.Box, from.Slot, EntityImportSettings.None);
        }
        else if (!from.Party && to.Party)
        {
            if (b is null)
            {
                if (SAV.PartyCount >= 6)
                    return;
                to = new SlotRef(true, 0, SAV.PartyCount);
                SAV.SetPartySlotAtIndex(a, to.Slot, EntityImportSettings.None);
                SAV.SetBoxSlotAtIndex(SAV.BlankPKM, from.Box, from.Slot, EntityImportSettings.None);
            }
            else
            {
                SAV.SetPartySlotAtIndex(a, to.Slot, EntityImportSettings.None);
                SAV.SetBoxSlotAtIndex(b, from.Box, from.Slot, EntityImportSettings.None);
            }
        }
        else // party to box
        {
            if (b is null)
            {
                if (SAV.PartyCount <= 1)
                {
                    Shell.Say("Your party needs at least one Pokémon.");
                    return;
                }
                SAV.SetBoxSlotAtIndex(a, to.Box, to.Slot, EntityImportSettings.None);
                SAV.DeletePartySlot(from.Slot);
            }
            else
            {
                SAV.SetBoxSlotAtIndex(a, to.Box, to.Slot, EntityImportSettings.None);
                SAV.SetPartySlotAtIndex(b, from.Slot, EntityImportSettings.None);
            }
        }
        selected = to;
        Shell.SaveChanged();
        Reload();
        Pulse(to);
    }

    public void CopySelected()
    {
        if (SelectedMon() is { } pk)
            Clipboard.SetText(ShowdownParsing.GetShowdownText(pk));
    }
}

/// <summary>The picked Pokémon's picture and key details, with buttons to change it.</summary>
internal sealed class QuickLook : Clear
{
    private readonly HomeScreen home;
    private readonly BigSprite sprite = new();
    private readonly NameTag name = new();
    private readonly InfoPill ability = new("Ability"), nature = new("Nature"), item = new("Holding");
    private readonly Label movesLabel = W.L("Moves", 13, 1, Theme.Muted);
    private readonly Pill[] moves = new Pill[4];
    private readonly Pill edit, copy, remove, add;
    private readonly Label empty = W.L("", 15, 1, Theme.Muted, 280);
    private SlotRef? slot;

    public QuickLook(HomeScreen home)
    {
        this.home = home;
        for (int i = 0; i < 4; i++)
            moves[i] = new Pill("", PillKind.Light) { Static = true, FontPx = 13, Height = 34, Radius = 10, Cursor = Cursors.Default, TabStop = false };
        edit = new Pill("Change this Pokémon", PillKind.Accent) { FontPx = 16 };
        edit.Click += (_, _) => { if (slot is { } s) home.Edit(s); };
        copy = new Pill("Copy for Showdown", PillKind.Light);
        copy.Click += (_, _) => home.CopySelected();
        // Held down to work, so a Pokémon is never released by a stray click.
        remove = new Pill("Hold to release", PillKind.Outline) { FontPx = 13, Height = 36, Hold = true, HoldingText = "Keep holding…", AccessibleName = "Release" };
        remove.Click += (_, _) => home.Release(confirmed: remove.Held);
        add = new Pill("Add a Pokémon here", PillKind.Accent) { FontPx = 16 };
        add.Click += (_, _) => { if (slot is { } s) home.AddNew(s); };
        Controls.AddRange([sprite, name, ability, nature, item, movesLabel, .. moves, edit, copy, remove, add, empty]);
        empty.AccessibleName = "Quick look";
    }

    public void Show(SlotRef? at, PKM? pk)
    {
        slot = at;
        bool has = pk is not null;
        foreach (Control c in Controls)
            c.Visible = has;
        empty.Visible = !has;
        add.Visible = !has && at is { } s && (!s.Party || s.Slot >= 0);
        if (pk is null)
        {
            empty.Text = at is null ? "Click a Pokémon in your party or boxes to see it here." : "This space is empty.";
            PerformLayout();
            return;
        }
        sprite.Image = Sprites.Pokemon(pk);
        name.Set(pk);
        ability.Value = ShowdownImporter.AbilityName(pk.Ability);
        var n = (int)(pk.Format >= 8 ? pk.StatAlignment : pk.Nature);
        nature.Value = n < GameInfo.Strings.natures.Length ? GameInfo.Strings.natures[n] : "—";
        item.Value = pk.HeldItem == 0 ? "Nothing" : ItemIds.Name(pk.HeldItem, pk.Context);
        item.Icon = Sprites.Item(ItemIds.Modern(pk.HeldItem, pk.Context), pk.Context);
        for (int i = 0; i < 4; i++)
        {
            var mv = pk.GetMove(i);
            moves[i].Visible = mv != 0;
            moves[i].Text = TeamData.MoveName(mv);
            moves[i].Chip = Theme.TypeColor(MoveInfo.GetType(mv, pk.Context));
        }
        movesLabel.Visible = moves.Any(m => m.Visible);
        remove.Visible = true;
        PerformLayout();
        Invalidate(true);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int w = Width, y = 0;
        if (empty.Visible)
        {
            empty.MaximumSize = new Size(w, 0);
            empty.Location = new Point(0, 4);
            add.SetBounds(0, empty.Bottom + 16, w, 48);
            return;
        }
        int spriteH = Height > 640 ? 170 : 120;
        sprite.SetBounds(0, y, w, spriteH);
        y += spriteH + 6;
        name.SetBounds(0, y, w, 62);
        y += 70;
        int half = (w - 8) / 2;
        ability.SetBounds(0, y, half, 54);
        nature.SetBounds(half + 8, y, w - half - 8, 54);
        y += 62;
        item.SetBounds(0, y, w, 54);
        y += 64;
        movesLabel.Location = new Point(2, y);
        y += 22;
        for (int i = 0; i < 4; i++)
            moves[i].SetBounds(i % 2 == 0 ? 0 : half + 8, y + i / 2 * 40, i % 2 == 0 ? half : w - half - 8, 34);
        y += 86;
        int bottom = Height;
        int removeW = Math.Max(remove.GetPreferredSize(Size.Empty).Width, 130);
        remove.SetBounds(w - removeW, bottom - 36, removeW, 36);
        copy.SetBounds(0, bottom - 36 - 10 - 44, w, 44);
        edit.SetBounds(0, copy.Top - 10 - 48, w, 48);
        // If there isn't room for everything, hide the moves rather than overlap the buttons.
        bool room = y <= edit.Top - 6;
        movesLabel.Visible &= room;
        foreach (var m in moves)
            m.Visible &= room;
    }
}

/// <summary>A big pixel-art sprite standing on a soft oval.</summary>
internal sealed class BigSprite : Drawn
{
    private Image? image;
    public Image? Image { get => image; set { image = value; Invalidate(); } }
    public int MaxScale { get; set; } = 4;
    /// <summary>Leans gently toward the mouse, like a card being looked at.</summary>
    public bool Tilt { get; set; } = true;
    private PointF tilt, aim;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Tilt || Width <= 0 || Height <= 0)
            return;
        aim = new PointF(Math.Clamp(e.X / (float)Width * 2 - 1, -1, 1), Math.Clamp(e.Y / (float)Height * 2 - 1, -1, 1));
        Animate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        aim = PointF.Empty;
        Animate();
    }

    private void Animate()
    {
        if (!Motion.Enabled)
        {
            tilt = PointF.Empty;
            return;
        }
        if (Motion.IsRunning((this, "tilt")))
            return;
        Motion.Loop((this, "tilt"), () =>
        {
            if (IsDisposed)
                return false;
            tilt = new PointF(tilt.X + (aim.X - tilt.X) * 0.14f, tilt.Y + (aim.Y - tilt.Y) * 0.14f);
            bool settled = Math.Abs(aim.X - tilt.X) < 0.003f && Math.Abs(aim.Y - tilt.Y) < 0.003f;
            if (settled)
                tilt = aim;
            Invalidate();
            return !settled;
        });
    }

    protected override void Draw(Graphics g)
    {
        float ow = Math.Min(Width * 0.8f, Height * 1.6f), oh = Math.Max(16, Height * 0.2f);
        using (var b = new SolidBrush(Theme.Track))
            g.FillEllipse(b, (Width - ow) / 2 - tilt.X * 5, Height - oh - 4, ow, oh);
        var box = new RectangleF(0, 0, Width, Height - 6);
        if (tilt.IsEmpty)
        {
            Theme.SpriteFit(g, Image, box, MaxScale);
            return;
        }
        // Not real 3D (pictures here are flat), but a lean, a little foreshortening and a shift reads as one.
        var state = g.Save();
        float cx = box.Width / 2, cy = box.Height / 2;
        using (var m = new System.Drawing.Drawing2D.Matrix())
        {
            m.Translate(cx + tilt.X * 7, cy + tilt.Y * 4);
            m.Shear(-tilt.Y * 0.06f, tilt.X * 0.07f);
            m.Scale(1 - 0.06f * Math.Abs(tilt.X), 1 - 0.05f * Math.Abs(tilt.Y));
            g.MultiplyTransform(m);
        }
        Theme.SpriteFit(g, Image, new RectangleF(-cx, -cy, box.Width, box.Height), MaxScale);
        g.Restore(state);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Motion.Stop((this, "tilt"));
        base.Dispose(disposing);
    }
}

/// <summary>Name, gender, level and type chips.</summary>
internal sealed class NameTag : Drawn
{
    private string title = "", genderSign = "", level = "";
    private Color genderColor;
    private int type1 = -1, type2 = -1;

    public void Set(PKM pk)
    {
        title = pk.IsEgg ? "Egg" : pk.IsNicknamed ? $"{pk.Nickname}" : ShowdownImporter.SpeciesName(pk.Species);
        if (pk.IsNicknamed && !pk.IsEgg)
            title += $" ({ShowdownImporter.SpeciesName(pk.Species)})";
        genderSign = pk.Gender switch { 0 => "♂", 1 => "♀", _ => "" };
        genderColor = pk.Gender == 0 ? Theme.Down : Theme.Up;
        level = $"Lv. {pk.CurrentLevel}";
        type1 = pk.PersonalInfo.Type1;
        type2 = pk.PersonalInfo.Type2 == pk.PersonalInfo.Type1 ? -1 : pk.PersonalInfo.Type2;
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        var levelW = Theme.Measure(level, Theme.F(16, 1)).Width + 4;
        var font = Theme.F(22, 2);
        float nameW = Math.Min(Width - levelW - 30, Theme.Measure(title, font).Width + 6);
        Theme.Text(g, title, font, Color.White, new RectangleF(0, 0, nameW, 32));
        Theme.Text(g, genderSign, Theme.F(18, 1), genderColor, new RectangleF(nameW + 4, 0, 24, 32));
        Theme.Text(g, level, Theme.F(16, 1), Color.White, new RectangleF(Width - levelW, 0, levelW, 32), StringAlignment.Far);
        float x = 0;
        foreach (var t in new[] { type1, type2 })
        {
            if (t < 0)
                continue;
            var name = Theme.TypeName(t);
            float w = Theme.Measure(name, Theme.F(13, 1)).Width + 22;
            var r = new RectangleF(x, 36, w, 24);
            Theme.Fill(g, r, 6, Theme.TypeColor(t));
            Theme.Text(g, name, Theme.F(13, 1), Color.White, r, StringAlignment.Center);
            x += w + 6;
        }
    }
}

/// <summary>Shared drawing and drag-and-drop for the party strip and the box grid.</summary>
internal abstract class SlotView : Drawn
{
    protected PKM?[] Mons = [];
    protected bool[] Locked = [];
    protected int SelectedIndex = -1, HoverIndex = -1, DropIndex = -1;
    /// <summary>The space being dragged from (its picture is lifted out while dragging).</summary>
    protected int DraggingIndex = -1;
    private Point downAt;
    private int downIndex = -1;
    private int pulseIndex = -1;
    private float pulseT;

    public event Action<int>? Picked;
    public event Action<int>? Activated;
    public event Action<SlotRef, int>? Dropped;

    protected abstract SlotRef RefFor(int index);
    protected abstract int HitTest(Point p);
    protected abstract RectangleF SlotRect(int index);

    public Rectangle ScreenRect(int index) => RectangleToScreen(Rectangle.Round(SlotRect(index)));

    /// <summary>A quick glow around one space, to show where something just landed.</summary>
    public void PulseSlot(int index)
    {
        if (!Motion.Enabled || index < 0 || !IsHandleCreated)
            return;
        pulseIndex = index;
        Motion.Run((this, "slot"), 700, t => { pulseT = t; Invalidate(); }, () => { pulseIndex = -1; Invalidate(); }, Motion.Linear);
    }

    protected void DrawPulse(Graphics g)
    {
        if (pulseIndex < 0)
            return;
        var r = SlotRect(pulseIndex);
        float grow = 5 * Motion.EaseOut(pulseT);
        int a = (int)(235 * (1 - pulseT));
        Theme.Fill(g, r, 12, Color.FromArgb(a / 3, Color.White));
        Theme.Stroke(g, RectangleF.Inflate(r, grow - 1, grow - 1), 12 + grow, Color.FromArgb(a, Theme.AccentGlow), 3);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Motion.Stop((this, "slot"));
        base.Dispose(disposing);
    }

    protected SlotView()
    {
        AllowDrop = true;
    }

    public void SetSelected(int index)
    {
        SelectedIndex = index;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int hit = HitTest(e.Location);
        if (hit < 0 || e.Button != MouseButtons.Left)
            return;
        downAt = e.Location;
        downIndex = hit;
        SelectedIndex = hit;
        Invalidate();
        Picked?.Invoke(hit);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hit = HitTest(e.Location);
        if (hit != HoverIndex)
        {
            HoverIndex = hit;
            Invalidate();
        }
        Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        if (e.Button == MouseButtons.Left && downIndex >= 0 && downIndex < Mons.Length && Mons[downIndex] is not null
            && (Math.Abs(e.X - downAt.X) > 6 || Math.Abs(e.Y - downAt.Y) > 6))
        {
            int from = downIndex;
            var data = new DataObject(SlotRef.Format, RefFor(from));
            downIndex = -1;
            // The picture lifts out of its space and follows the mouse, leaning as it moves.
            DragGhost? ghost = null;
            if (Motion.Enabled && Sprites.Pokemon(Mons[from]!) is { } img)
            {
                try
                {
                    ghost = new DragGhost(img, 2);
                    ghost.Start();
                    DraggingIndex = from;
                    Invalidate();
                    Update();
                }
                catch
                {
                    ghost?.Dispose();
                    ghost = null;
                }
            }
            try { DoDragDrop(data, DragDropEffects.Move); }
            finally
            {
                ghost?.Close();
                ghost?.Dispose();
                DraggingIndex = -1;
                Invalidate();
            }
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        downIndex = -1;
        base.OnMouseUp(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        HoverIndex = -1;
        base.OnMouseLeave(e);
    }

    protected override void OnDoubleClick(EventArgs e)
    {
        base.OnDoubleClick(e);
        int hit = HitTest(PointToClient(MousePosition));
        if (hit >= 0)
            Activated?.Invoke(hit);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        if (e.Data?.GetDataPresent(SlotRef.Format) != true)
        {
            e.Effect = DragDropEffects.None;
            return;
        }
        int hit = HitTest(PointToClient(new Point(e.X, e.Y)));
        e.Effect = hit >= 0 ? DragDropEffects.Move : DragDropEffects.None;
        if (hit != DropIndex)
        {
            DropIndex = hit;
            Invalidate();
        }
    }

    protected override void OnDragLeave(EventArgs e)
    {
        base.OnDragLeave(e);
        DropIndex = -1;
        Invalidate();
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        int hit = HitTest(PointToClient(new Point(e.X, e.Y)));
        DropIndex = -1;
        Invalidate();
        if (hit >= 0 && e.Data?.GetData(SlotRef.Format) is SlotRef from)
            Dropped?.Invoke(from, hit);
    }

    protected void DrawTileBack(Graphics g, RectangleF r, int i, bool filled, float radius = 12)
    {
        if (i == SelectedIndex)
            Theme.FillSelected(g, r, radius);
        else if (i == DropIndex)
            Theme.Fill(g, r, radius, Theme.AccentGlow);
        else
            Theme.Fill(g, r, radius, filled ? (i == HoverIndex ? Theme.PanelEdge : Theme.Row) : (i == HoverIndex ? Theme.Row : Theme.EmptyTile));
    }
}

/// <summary>The six party spaces, as rows.</summary>
internal sealed class SlotStrip : SlotView
{
    public void Set(PKM?[] mons, int selectedIndex)
    {
        Mons = mons;
        SelectedIndex = selectedIndex;
        Invalidate();
    }

    protected override SlotRef RefFor(int index) => new(true, 0, index);

    protected override RectangleF SlotRect(int index) => RowRect(index);

    private RectangleF RowRect(int i)
    {
        float gap = 8, h = Math.Min(68, (Height - gap * 5) / 6f);
        return new RectangleF(0, i * (h + gap), Width, h);
    }

    protected override int HitTest(Point p)
    {
        for (int i = 0; i < 6; i++)
            if (RowRect(i).Contains(p))
                return i;
        return -1;
    }

    protected override void Draw(Graphics g)
    {
        for (int i = 0; i < 6; i++)
        {
            var r = RowRect(i);
            var pk = i < Mons.Length ? Mons[i] : null;
            if (pk is null)
            {
                DrawTileBack(g, r, i, false, 14);
                Theme.Text(g, "Empty", Theme.F(14, 1), i == SelectedIndex ? Theme.Ink : Theme.Muted, RectangleF.Inflate(r, -16, 0));
                continue;
            }
            if (i == SelectedIndex)
                Theme.FillSelected(g, r, 14);
            else
                Theme.Fill(g, r, 14, i == DropIndex ? Theme.AccentGlow : i == HoverIndex ? Theme.PillHover : Theme.Pill);
            if (i != DraggingIndex)
                Theme.SpriteFit(g, Sprites.Pokemon(pk), new RectangleF(r.X + 2, r.Y, 68, r.Height), 1);
            var name = pk.IsEgg ? "Egg" : pk.IsNicknamed ? pk.Nickname : ShowdownImporter.SpeciesName(pk.Species);
            Theme.Text(g, name, Theme.F(16, 1), Theme.Ink, new RectangleF(r.X + 74, r.Y + 6, r.Width - 80, r.Height / 2), StringAlignment.Near, StringAlignment.Far);
            Theme.Text(g, $"Lv. {pk.CurrentLevel}", Theme.F(13, 1), Theme.LabelInk, new RectangleF(r.X + 74, r.Y + r.Height / 2 + 2, r.Width - 80, r.Height / 2 - 6), StringAlignment.Near, StringAlignment.Near);
        }
        DrawPulse(g);
    }
}

/// <summary>One box as a grid of tiles with pictures.</summary>
internal sealed class BoxGrid : SlotView
{
    public void Set(PKM?[] mons, bool[] locked, int selectedIndex)
    {
        Mons = mons;
        Locked = locked;
        SelectedIndex = selectedIndex;
        Invalidate();
    }

    protected override SlotRef RefFor(int index) => new(false, ParentBox(), index);

    private int ParentBox()
    {
        // The home screen keeps the box number; read it through the slot that started the drag.
        for (Control? c = Parent; c is not null; c = c.Parent)
            if (c is HomeScreen h)
                return h.CurrentBox;
        return 0;
    }

    private (float W, float H, int Cols, int Rows) Tiles()
    {
        int cols = 6, rows = Math.Max(1, (Mons.Length + cols - 1) / cols);
        float gap = 8;
        float w = (Width - gap * (cols - 1)) / cols;
        float h = (Height - gap * (rows - 1)) / rows;
        h = Math.Min(h, w * 0.85f);
        w = Math.Min(w, h * 1.4f);
        return (w, h, cols, rows);
    }

    protected override RectangleF SlotRect(int index) => TileRect(index);

    private RectangleF TileRect(int i)
    {
        var (w, h, cols, _) = Tiles();
        float gap = 8;
        float totalW = cols * w + (cols - 1) * gap;
        float x0 = (Width - totalW) / 2;
        return new RectangleF(x0 + i % cols * (w + gap), i / cols * (h + gap), w, h);
    }

    protected override int HitTest(Point p)
    {
        for (int i = 0; i < Mons.Length; i++)
            if (TileRect(i).Contains(p))
                return i;
        return -1;
    }

    protected override void Draw(Graphics g)
    {
        for (int i = 0; i < Mons.Length; i++)
        {
            var r = TileRect(i);
            var pk = Mons[i];
            DrawTileBack(g, r, i, pk is not null);
            if (pk is not null && i != DraggingIndex)
                Theme.SpriteFit(g, Sprites.Pokemon(pk), RectangleF.Inflate(r, -2, -2), 2);
            if (i < Locked.Length && Locked[i])
            {
                using var pen = new Pen(Theme.Warn, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var path = Theme.Round(RectangleF.Inflate(r, -3, -3), 10);
                g.DrawPath(pen, path);
            }
        }
        DrawPulse(g);
    }
}
