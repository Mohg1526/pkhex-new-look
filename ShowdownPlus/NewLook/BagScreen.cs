using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Bag: every pocket of the bag, with pictures. Pick a pocket, pick an item, set how many, or add new items by name.
/// Changes stay on this screen until "Save bag", and are written the same way PKHeX's own bag window writes them.
/// </summary>
internal sealed class BagScreen : Screen
{
    private sealed class Entry
    {
        public int Id;
        public int Count;
        public InventoryItem? Source;
    }

    private sealed class Pocket(InventoryPouch pouch)
    {
        public readonly InventoryPouch Pouch = pouch;
        public List<Entry> Entries = [];
        public IEnumerable<Entry> Held => Entries.Where(e => e.Id > 0 && e.Count > 0);
        /// <summary>A space for every item it can hold (Scarlet/Violet, Legends: Z-A): adding means a count above 0.</summary>
        public bool Fixed;
        /// <summary>Gold/Silver/Crystal's TM pocket: PKHeX can change how many, but can't take a TM out again.</summary>
        public bool Keeps;
    }

    private readonly Card pocketsCard = new("Pockets");
    private readonly RowList pocketList = new();
    private readonly Card itemsCard = new("Items");
    private readonly SearchBox search = new("Find an item in this pocket");
    private readonly RowList itemList = new();
    private readonly Pill addItem;
    private readonly Card detailCard = new("");
    private readonly ItemInfoView info = new();
    private readonly Label howMany = W.L("How many", 13, 1, Theme.Muted);
    private readonly NumericUpDown count = new();
    private readonly Pill minus, plus, one, ten, max, remove;
    private readonly SearchBox addSearch = new("Type an item's name");
    private readonly RowList addList = new();
    private readonly Pill addCancel;
    private readonly Label message = W.L("", 17, 1, Theme.Muted, 620);
    private readonly Label keepNote = W.L("Gold, Silver and Crystal keep each TM in its own space. PKHeX can change how many you have, but can't take a TM out again.", 13, 1, Theme.Muted);
    private readonly Pill openSave;
    private readonly Pill giveAll, sort, empty, undo, save;

    private PlayerBag? bag;
    private string[] names = [];
    private readonly List<Pocket> pockets = [];
    private bool hasNew, dirty, adding, loadingCount;
    private int current;
    private Entry? selected;

    public override string Section => "bag";

    public BagScreen(Shell shell) : base(shell)
    {
        pocketList.Picked += row => { if (row.Tag is int i) ShowPocket(i); };
        pocketsCard.Controls.Add(pocketList);
        pocketsCard.Layout += (_, _) => pocketList.Bounds = pocketsCard.Inner;

        addItem = W.P("+ Add an item", PillKind.Accent, (_, _) => StartAdding(), 15, 44);
        search.Box.TextChanged += (_, _) => FillItems(keepScroll: false);
        itemList.Picked += row => { if (row.Tag is Entry e) Pick(e); };
        itemList.EmptyText = "Nothing in this pocket yet.";
        itemsCard.Controls.AddRange([search, itemList, addItem]);
        itemsCard.Layout += (_, _) =>
        {
            var r = itemsCard.Inner;
            search.SetBounds(r.X, r.Y, r.Width, 40);
            addItem.SetBounds(r.X, r.Bottom - 44, r.Width, 44);
            itemList.SetBounds(r.X, search.Bottom + 10, r.Width, addItem.Top - 10 - search.Bottom - 10);
        };

        count.Minimum = 0;
        count.Font = Theme.F(20, 1);
        count.BorderStyle = BorderStyle.None;
        count.BackColor = Theme.Pill;
        count.ForeColor = Theme.Ink;
        count.TextAlign = HorizontalAlignment.Center;
        count.ValueChanged += (_, _) => CountChanged();
        minus = W.P("−", PillKind.Light, (_, _) => Step(-1), 20, 44);
        plus = W.P("+", PillKind.Light, (_, _) => Step(1), 20, 44);
        minus.Width = plus.Width = 44;
        one = W.P("1", PillKind.Dark, (_, _) => SetCount(1), 14, 40);
        ten = W.P("10", PillKind.Dark, (_, _) => SetCount(10), 14, 40);
        max = W.P("Most", PillKind.Dark, (_, _) => SetCount((int)count.Maximum), 14, 40);
        // Held down to work, so an item is never thrown away by a stray click.
        remove = W.P("Hold to take it out of the bag", PillKind.Outline, null, 14, 44);
        remove.Hold = true;
        remove.HoldingText = "Keep holding…";
        remove.AccessibleName = "Take out of the bag";
        remove.Click += (_, _) => RemoveSelected(remove.Held);

        addSearch.Box.TextChanged += (_, _) => FillAdd();
        addSearch.Box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && addList.Selected is { Tag: int id })
            {
                e.SuppressKeyPress = true;
                Add(id);
            }
            else if (e.KeyCode is Keys.Down or Keys.Up)
            {
                e.SuppressKeyPress = true;
                addList.MoveSelection(e.KeyCode == Keys.Down ? 1 : -1);
            }
            else if (e.KeyCode == Keys.Escape)
                StopAdding();
        };
        addList.Activated += row => { if (row.Tag is int id) Add(id); };
        addList.Picked += row => { if (row.Tag is int id) Add(id); };
        addCancel = W.P("Never mind", PillKind.Link, (_, _) => StopAdding(), 14, 40);
        detailCard.Controls.AddRange([keepNote, info, howMany, minus, count, plus, one, ten, max, remove, addSearch, addList, addCancel]);
        detailCard.Layout += (_, _) => LayoutDetail();

        openSave = W.P("Open my save", PillKind.Accent, (_, _) => { Shell.Host.OpenSave(); Shell.UpdateBar(); }, 16, 48);
        Body.Controls.AddRange([pocketsCard, itemsCard, detailCard, message, openSave]);

        giveAll = Footer.AddLeft(W.P("Give me every item", PillKind.Dark, (_, _) => GiveAll(), 14, 40));
        sort = Footer.AddLeft(W.P("Sort A–Z", PillKind.Dark, (_, _) => Sort(), 14, 40));
        empty = Footer.AddLeft(W.P("Hold to empty this pocket", PillKind.Outline, null, 14, 40));
        empty.Hold = true;
        empty.HoldingText = "Keep holding…";
        empty.AccessibleName = "Empty this pocket";
        empty.Click += (_, _) => EmptyPocket(empty.Held);
        undo = Footer.AddRight(W.P("Undo changes", PillKind.Link, (_, _) => { ReadSave(); }, 15));
        save = Footer.AddRight(W.P("Save bag", PillKind.Accent, (_, _) => Save(), 16));
        ReadSave();
    }

    private Pocket? Now => current >= 0 && current < pockets.Count ? pockets[current] : null;

    private void ReadSave()
    {
        pockets.Clear();
        selected = null;
        adding = false;
        dirty = false;
        string? problem = null;
        try
        {
            bag = SAV.Inventory;
            if (bag.Pouches.Count == 0)
                problem = "This game's save has no bag.";
        }
        catch (Exception ex)
        {
            bag = null;
            problem = Shell.HasRealSave
                ? $"PKHeX couldn't read the bag in this save.\n\nWhat PKHeX said: {ex.Message}"
                : "No game save is open, and PKHeX's empty practice save for this game has no bag to show.\n\nOpen your game's save to see and change your bag.";
        }

        if (bag is not null && problem is null)
        {
            names = [.. GameInfo.Strings.GetItemStrings(SAV.Context, SAV.Version)];
            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(names[i]))
                    names[i] = $"(Item #{i:000})";
            }
            hasNew = bag.Pouches[0].Items.Length > 0 && bag.Pouches[0].Items[0] is IItemNewFlag;
            foreach (var pouch in bag.Pouches)
            {
                try { pouch.Sanitize(names.Length - 1, Shell.Host.HaX); }
                catch { }
                var pocket = new Pocket(pouch)
                {
                    Fixed = hasNew && pouch.Items.Length > 0 && pouch.Items.All(i => i.Index > 0),
                    Keeps = pouch is InventoryPouchGB && pouch.Type == InventoryType.TMHMs,
                };
                Rebuild(pocket);
                pockets.Add(pocket);
            }
        }

        bool ok = problem is null;
        message.Text = problem ?? "";
        message.Visible = !ok;
        openSave.Visible = !ok && !Shell.HasRealSave;
        pocketsCard.Visible = itemsCard.Visible = detailCard.Visible = ok;
        giveAll.Visible = sort.Visible = empty.Visible = save.Visible = ok;
        current = Math.Clamp(current, 0, Math.Max(0, pockets.Count - 1));
        if (ok)
        {
            FillPockets();
            ShowPocket(current);
        }
        UpdateButtons();
        Body.PerformLayout();
        Invalidate(true);
    }

    private static void Rebuild(Pocket pocket)
    {
        pocket.Entries = pocket.Pouch.Items.Select(i => new Entry { Id = i.Index, Count = i.Count, Source = i }).ToList();
    }

    public static string PocketName(InventoryType type) => type switch
    {
        InventoryType.Items => "Items",
        InventoryType.KeyItems => "Key items",
        InventoryType.TMHMs => "TMs and HMs",
        InventoryType.Medicine => "Medicine",
        InventoryType.Berries => "Berries",
        InventoryType.Balls => "Poké Balls",
        InventoryType.BattleItems => "Battle items",
        InventoryType.MailItems => "Mail",
        InventoryType.PCItems => "PC storage",
        InventoryType.FreeSpace => "Free space",
        InventoryType.ZCrystals => "Z-Crystals",
        InventoryType.Candy => "Candies",
        InventoryType.Treasure => "Treasures",
        InventoryType.Ingredients => "Ingredients",
        InventoryType.MegaStones => "Mega Stones",
        _ => type.ToString(),
    };

    private void FillPockets()
    {
        var rows = new List<ListRow>();
        for (int i = 0; i < pockets.Count; i++)
        {
            var p = pockets[i];
            int n = p.Held.Count();
            var type = p.Pouch.Type;
            rows.Add(new ListRow
            {
                Title = PocketName(type),
                Sub = n == 0 ? "empty" : n == 1 ? "1 item" : $"{n} items",
                IconLoader = () => Sprites.Bag(type),
                IconSize = 34,
                Tag = i,
            });
        }
        pocketList.SetRows(rows, r => r.Tag is int i && i == current, keepScroll: true);
    }

    private void ShowPocket(int index)
    {
        if (index < 0 || index >= pockets.Count)
            return;
        bool changed = index != current;
        current = index;
        adding = false;
        if (changed)
        {
            selected = null;
            search.Box.Text = "";
        }
        pocketList.Select(r => r.Tag is int i && i == current);
        var p = pockets[index];
        itemsCard.Title = PocketName(p.Pouch.Type);
        FillItems(keepScroll: !changed);
        if (selected is null && p.Held.FirstOrDefault() is { } first)
            Pick(first);
        else
            ShowDetail();
        empty.Visible = !p.Keeps;
        bool locked = p.Pouch.Type is InventoryType.PCItems or InventoryType.FreeSpace && SAV is not SAV8LA && !Shell.Host.HaX;
        giveAll.Visible = !locked;
        Footer.PerformLayout();
    }

    private string ItemName(int id) => (uint)id < names.Length ? names[id] : $"(Item #{id:000})";

    private void FillItems(bool keepScroll)
    {
        if (Now is not { } p)
            return;
        var q = search.Query;
        var held = p.Held.OrderBy(e => ItemName(e.Id), StringComparer.CurrentCultureIgnoreCase).ToList();
        var shown = q.Length == 0 ? held : held.Where(e => ItemName(e.Id).Contains(q, StringComparison.CurrentCultureIgnoreCase)).ToList();
        // In the bag's own order unless searching, so it matches the game.
        if (q.Length == 0)
            shown = [.. p.Held];
        var ctx = SAV.Context;
        var type = p.Pouch.Type;
        var rows = shown.Select(e =>
        {
            int modern = ItemIds.Modern(e.Id, ctx);
            return new ListRow
            {
                Title = ItemName(e.Id),
                Right = $"× {e.Count}",
                IconLoader = () => Sprites.Item(modern, ctx) ?? Sprites.Bag(type),
                Tag = e,
            };
        }).ToList();
        itemList.EmptyText = q.Length == 0 ? "Nothing in this pocket yet. Click \"+ Add an item\"." : "No item with that name in this pocket.";
        itemList.SetRows(rows, r => r.Tag == selected, keepScroll);
        itemsCard.RightText = held.Count == 1 ? "1 item" : $"{held.Count} items";
        itemsCard.Invalidate();
    }

    private void Pick(Entry e)
    {
        selected = e;
        adding = false;
        itemList.Select(r => r.Tag == e);
        ShowDetail();
    }

    private int MaxFor(int id) => bag is null ? 999 : Shell.Host.HaX ? bag.MaxQuantityHaX : Math.Max(1, SafeMax(id));

    private int SafeMax(int id)
    {
        try { return bag!.GetMaxCount(Now!.Pouch.Type, id); }
        catch { return Now?.Pouch.MaxCount ?? 999; }
    }

    private void ShowDetail()
    {
        bool item = !adding && selected is not null;
        info.Visible = item;
        foreach (var c in new Control[] { howMany, minus, count, plus, one, ten, max, remove, keepNote })
            c.Visible = item;
        addSearch.Visible = addList.Visible = addCancel.Visible = adding;
        if (adding)
        {
            detailCard.Title = $"Add to {PocketName(Now!.Pouch.Type)}";
        }
        else if (selected is { } e)
        {
            detailCard.Title = "This item";
            info.Set(e.Id, SAV.Context);
            loadingCount = true;
            int most = MaxFor(e.Id);
            count.Maximum = Math.Max(most, e.Count);
            count.Value = Math.Clamp(e.Count, 0, (int)count.Maximum);
            loadingCount = false;
            max.Text = $"Most ({most})";
            max.Fit();
            bool single = most <= 1;
            minus.Visible = plus.Visible = count.Visible = one.Visible = ten.Visible = max.Visible = howMany.Visible = !single;
            remove.Visible = !Now!.Keeps;
            keepNote.Visible = Now.Keeps;
        }
        else
        {
            detailCard.Title = "Pick an item";
        }
        detailCard.PerformLayout();
        detailCard.Invalidate(true);
    }

    private void Step(int delta) => SetCount((int)count.Value + delta);

    private void SetCount(int value)
    {
        value = Math.Clamp(value, 1, (int)count.Maximum);
        count.Value = value;
    }

    private void CountChanged()
    {
        if (loadingCount || selected is null)
            return;
        int value = (int)count.Value;
        if (value == 0)
        {
            loadingCount = true;
            count.Value = selected.Count;
            loadingCount = false;
            return; // taking an item out is the Hold button's job
        }
        if (value == selected.Count)
            return;
        selected.Count = value;
        Changed();
        FillItems(keepScroll: true);
    }

    private void RemoveSelected(bool confirmed)
    {
        if (selected is null || Now is not { } p || p.Keeps)
            return;
        if (!confirmed && !Shell.Ask($"Take {ItemName(selected.Id)} out of the bag?"))
            return;
        int index = p.Held.ToList().IndexOf(selected);
        selected.Count = 0;
        selected = null;
        Changed();
        FillItems(keepScroll: true);
        FillPockets();
        var left = p.Held.ToList();
        if (left.Count > 0)
            Pick(left[Math.Clamp(index, 0, left.Count - 1)]);
        else
            ShowDetail();
    }

    private void StartAdding()
    {
        if (Now is null)
            return;
        adding = true;
        addSearch.Box.Text = "";
        FillAdd();
        ShowDetail();
        addSearch.Box.Focus();
    }

    private void StopAdding()
    {
        adding = false;
        ShowDetail();
    }

    /// <summary>Items this pocket can take that aren't in it yet. In HaX, any item at all.</summary>
    private IEnumerable<int> Addable()
    {
        if (Now is not { } p)
            return [];
        var have = p.Held.Select(e => e.Id).ToHashSet();
        IEnumerable<int> all;
        if (p.Fixed)
            all = p.Entries.Where(e => e.Id > 0).Select(e => e.Id);
        // HaX: any item the game knows. Brilliant Diamond/Shining Pearl keep one space per item, so only their own.
        else if (Shell.Host.HaX && !p.Keeps && SAV is not SAV8BS)
            all = Enumerable.Range(1, Math.Max(0, Math.Min(names.Length - 1, SAV.MaxItemID))).Where(i => !names[i].StartsWith("(Item #"));
        else
        {
            try { all = p.Pouch.GetAllItems().ToArray().Select(i => (int)i); }
            catch { all = []; }
        }
        return all.Where(i => i > 0 && !have.Contains(i)).Distinct();
    }

    private void FillAdd()
    {
        var q = addSearch.Query;
        var ctx = SAV.Context;
        var type = Now?.Pouch.Type ?? InventoryType.Items;
        var list = Addable()
            .Where(i => q.Length == 0 || ItemName(i).Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(i => q.Length > 0 && !ItemName(i).StartsWith(q, StringComparison.CurrentCultureIgnoreCase))
            .ThenBy(i => ItemName(i), StringComparer.CurrentCultureIgnoreCase)
            .Select(i =>
            {
                int modern = ItemIds.Modern(i, ctx);
                return new ListRow { Title = ItemName(i), IconLoader = () => Sprites.Item(modern, ctx) ?? Sprites.Bag(type), Tag = i };
            }).ToList();
        addList.EmptyText = q.Length == 0 ? "Every item this pocket can hold is already in it." : "No item by that name fits in this pocket.";
        addList.SetRows(list, list.Count > 0 && q.Length > 0 ? r => r == list[0] : null);
    }

    private void Add(int id)
    {
        if (Now is not { } p)
            return;
        var e = p.Entries.FirstOrDefault(x => x.Id == id);
        if (e is null && hasNew)
        {
            e = p.Entries.FirstOrDefault(x => x.Id <= 0);
            if (e is not null)
                e.Id = id;
        }
        if (e is null)
        {
            // Games that keep a space for every item (Scarlet/Violet, Legends: Z-A) have no spare space for others.
            if (hasNew || p.Held.Count() >= p.Pouch.Items.Length)
            {
                Shell.Say($"The {PocketName(p.Pouch.Type)} pocket is full. Take something out first.", "Bag");
                return;
            }
            e = new Entry { Id = id };
            // Put it in the first empty space, so the game's order stays the same.
            int empty = p.Entries.FindIndex(x => x.Id <= 0 || x.Count <= 0);
            if (empty >= 0)
                p.Entries[empty] = e;
            else
                p.Entries.Add(e);
        }
        e.Count = Math.Max(1, e.Count);
        Changed();
        adding = false;
        FillItems(keepScroll: true);
        FillPockets();
        Pick(e);
        itemList.Pulse();
    }

    /// <summary>Writes this screen's list back into PKHeX's copy of the pocket, the way PKHeX's own bag window does.</summary>
    private void Commit(Pocket pocket)
    {
        if (bag is null)
            return;
        var p = pocket.Pouch;
        int ctr = 0;
        foreach (var e in pocket.Entries)
        {
            if (ctr >= p.Items.Length)
                break;
            if (e.Id <= 0 && !hasNew)
                continue;
            int n = e.Count;
            if (!bag.IsQuantitySane(p.Type, e.Id, ref n, hasNew, Shell.Host.HaX))
                continue;
            var item = p.GetEmpty(e.Id, n);
            CopyFlags(e.Source, item, e.Source?.Index == e.Id);
            p.Items[ctr++] = item;
        }
        for (int i = ctr; i < p.Items.Length; i++)
            p.Items[i] = p.GetEmpty();
    }

    private static void CopyFlags(InventoryItem? from, InventoryItem to, bool sameItem)
    {
        if (from is null || !sameItem)
            return;
        if (from is IItemFavorite a && to is IItemFavorite b)
            b.IsFavorite = a.IsFavorite;
        if (from is IItemNewFlag c && to is IItemNewFlag d)
            d.IsNew = c.IsNew;
        if (from is IItemNewShopFlag e && to is IItemNewShopFlag f)
            f.IsNewShop = e.IsNewShop;
        if (from is IItemHeldFlag g && to is IItemHeldFlag h)
            h.IsHeld = g.IsHeld;
        if (from is IItemFreeSpace i && to is IItemFreeSpace j)
            j.IsFreeSpace = i.IsFreeSpace;
        if (from is IItemFreeSpaceIndex k && to is IItemFreeSpaceIndex l)
            l.FreeSpaceIndex = k.FreeSpaceIndex;
    }

    /// <summary>Runs one of PKHeX's own whole-pocket tools, then shows the result.</summary>
    private void Modify(Action<InventoryPouch> change)
    {
        if (Now is not { } p || bag is null)
            return;
        Commit(p);
        try { change(p.Pouch); }
        catch (Exception ex)
        {
            Shell.Say($"That didn't work for this pocket: {ex.Message}", "Bag");
        }
        Rebuild(p);
        selected = null;
        Changed();
        FillPockets();
        ShowPocket(current);
        itemList.Pulse();
    }

    private void GiveAll()
    {
        if (Now is not { } p || bag is null)
            return;
        Modify(pouch => pouch.GiveAllItems(bag, Math.Max(1, pouch.MaxCount)));
    }

    private void Sort() => Modify(pouch => pouch.SortByName(names, false));

    private void EmptyPocket(bool confirmed)
    {
        if (Now is not { } p || p.Keeps)
            return;
        if (!confirmed && !Shell.Ask($"Take everything out of the {PocketName(p.Pouch.Type)} pocket?"))
            return;
        Modify(pouch => pouch.RemoveAll());
    }

    private void Changed()
    {
        dirty = true;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        undo.Visible = dirty;
        save.Text = dirty ? "Save bag" : "Saved";
        save.Enabled = dirty;
        save.Fit();
        Footer.PerformLayout();
    }

    public override bool CanLeave()
    {
        if (!dirty)
            return true;
        if (Shell.Ask("Keep the changes to your bag?\n\nYes saves them. No throws them away."))
            Save();
        return true;
    }

    public override void OnShown()
    {
        if (!dirty)
            ReadSave();
    }

    private void Save()
    {
        if (bag is null)
            return;
        try
        {
            foreach (var p in pockets)
                Commit(p);
            bag.CopyTo(SAV);
        }
        catch (Exception ex)
        {
            Shell.Say($"PKHeX couldn't save the bag: {ex.Message}", "Bag");
            return;
        }
        Shell.SaveChanged();
        var keepId = selected?.Id;
        ReadSave();
        if (keepId is { } id && Now?.Held.FirstOrDefault(e => e.Id == id) is { } again)
            Pick(again);
        itemsCard.Invalidate();
        save.Pulse();
    }

    protected override void LayoutBody()
    {
        var a = Area;
        if (message.Visible)
        {
            message.MaximumSize = new Size(Math.Min(620, a.Width), 0);
            message.Location = new Point(a.X + (a.Width - message.Width) / 2, a.Y + a.Height / 3 - message.Height);
            openSave.Location = new Point(a.X + (a.Width - openSave.Width) / 2, message.Bottom + 24);
            return;
        }
        int gap = 20;
        int left = Math.Min(250, a.Width * 22 / 100);
        int right = Math.Min(380, a.Width * 32 / 100);
        pocketsCard.SetBounds(a.X, a.Y, left, a.Height);
        detailCard.SetBounds(a.Right - right, a.Y, right, a.Height);
        itemsCard.SetBounds(pocketsCard.Right + gap, a.Y, detailCard.Left - gap - pocketsCard.Right - gap, a.Height);
    }

    private void LayoutDetail()
    {
        var r = detailCard.Inner;
        if (adding)
        {
            addSearch.SetBounds(r.X, r.Y, r.Width, 40);
            addCancel.Location = new Point(r.Right - addCancel.Width, r.Bottom - addCancel.Height);
            addList.SetBounds(r.X, addSearch.Bottom + 10, r.Width, addCancel.Top - 10 - addSearch.Bottom - 10);
            return;
        }
        info.SetBounds(r.X, r.Y, r.Width, Math.Min(220, Math.Max(120, r.Height - 230)));
        int y = info.Bottom + 10;
        if (count.Visible)
        {
            howMany.Location = new Point(r.X, y);
            y = howMany.Bottom + 6;
            minus.Location = new Point(r.X, y);
            int cw = Math.Max(80, r.Width - 2 * 44 - 2 * 10);
            count.SetBounds(minus.Right + 10, y + (44 - count.PreferredHeight) / 2, cw, count.PreferredHeight);
            plus.Location = new Point(count.Right + 10, y);
            y += 44 + 10;
            one.Location = new Point(r.X, y);
            ten.Location = new Point(one.Right + 8, y);
            max.Location = new Point(ten.Right + 8, y);
            y += 40 + 16;
        }
        remove.SetBounds(r.X, Math.Max(y, r.Bottom - 44), r.Width, 44);
        keepNote.MaximumSize = new Size(r.Width, 0);
        keepNote.Location = new Point(r.X, Math.Max(y, r.Bottom - keepNote.Height));
    }
}
