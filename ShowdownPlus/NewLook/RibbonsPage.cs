using System.Drawing;
using System.Windows.Forms;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Ribbons and marks: give or take them away, and (Sword/Shield and later) pick the one shown as its title when it's sent out, like "Garchomp the Peckish".
/// </summary>
internal sealed class RibbonsPage : EditorPage
{
    private readonly Card titleCard = new("Title shown when it's sent out in battle");
    private readonly Label titleText = W.L("", 26, 2, Color.White);
    private readonly Label titleNote = W.L("", 13, 1, Theme.Muted);
    private readonly Pill hideTitle;
    private readonly SearchBox search = new("Search ribbons and marks");
    private readonly Pill fAll, fHas, fMarks, fRibbons;
    private readonly RowList list = new();
    private readonly Card detailCard = new("About it");
    private readonly RibbonInfoView detail = new();
    private readonly Pill toggle, show, giveAll, removeAll;
    private int filter; // 0 all, 1 has it, 2 marks, 3 ribbons
    private string? picked;

    public static bool Supported(PKM pk) => pk.Format >= 3 && SafeList(pk).Count != 0;

    private static List<RibbonInfo> SafeList(PKM pk)
    {
        try { return RibbonInfo.GetRibbonInfo(pk); }
        catch { return []; }
    }

    private bool HasTitles => Pk is IRibbonSetAffixed;

    public RibbonsPage(EditorScreen ed) : base(ed)
    {
        hideTitle = W.P("No title", PillKind.Outline, (_, _) => SetAffixed(AffixedRibbon.None), 14, 40);
        titleCard.Controls.AddRange([titleText, titleNote, hideTitle]);
        titleCard.Layout += (_, _) =>
        {
            var r = titleCard.Inner;
            hideTitle.Location = new Point(r.Right - hideTitle.Width, r.Y + 4);
            titleText.Location = new Point(r.X, r.Y);
            titleNote.MaximumSize = new Size(Math.Max(100, hideTitle.Left - r.X - 12), 0);
            titleNote.Location = new Point(r.X, titleText.Bottom + 2);
        };
        titleCard.Visible = HasTitles;

        search.Box.TextChanged += (_, _) => Fill(false);
        search.Box.KeyDown += (_, e) => MovesPage.SearchKeys(e, list, () => { if (list.Selected?.Tag is string n) Toggle(n); });
        fAll = W.P("All", PillKind.Dark, (_, _) => SetFilter(0), 14, 40);
        fHas = W.P("It has", PillKind.Dark, (_, _) => SetFilter(1), 14, 40);
        fMarks = W.P("Marks", PillKind.Dark, (_, _) => SetFilter(2), 14, 40);
        fRibbons = W.P("Ribbons", PillKind.Dark, (_, _) => SetFilter(3), 14, 40);
        fMarks.Visible = fRibbons.Visible = SafeList(Pk).Any(r => IsMark(r.Name));

        list.Picked += row => { picked = row.Tag as string; ShowDetail(); };
        list.Activated += row => { if (row.Tag is string n) Toggle(n); };

        toggle = W.P("Give it", PillKind.Accent, (_, _) => { if (picked is not null) Toggle(picked); }, 16, 48);
        show = W.P("Show it as its title", PillKind.Dark, (_, _) => { if (picked is not null) ShowAsTitle(picked); }, 15, 48);
        show.Visible = HasTitles;
        giveAll = W.P("Give every one it could really have", PillKind.Outline, (_, _) => Bulk(true), 13, 40);
        removeAll = W.P("Take them all away", PillKind.Outline, (_, _) => Bulk(false), 13, 40);
        detailCard.Controls.AddRange([detail, toggle, show]);
        detailCard.Layout += (_, _) =>
        {
            var r = detailCard.Inner;
            int bottom = r.Bottom;
            if (show.Visible)
            {
                show.SetBounds(r.X, bottom - 48, r.Width, 48);
                bottom = show.Top - 10;
            }
            toggle.SetBounds(r.X, bottom - 48, r.Width, 48);
            detail.SetBounds(r.X, r.Y, r.Width, toggle.Top - 12 - r.Y);
        };
        Controls.AddRange([titleCard, search, fAll, fHas, fMarks, fRibbons, list, detailCard, giveAll, removeAll]);
        SetFilter(0);
    }

    private static bool IsMark(string name) => name.StartsWith("RibbonMark", StringComparison.Ordinal);
    private static string Display(string name) => GameInfo.Strings.Ribbons.GetName(name);
    private static string? Title(string name) => Titles.GetValueOrDefault(name);

    private string? TitleFor(string name)
    {
        if (name == "RibbonPartner")
            return $"{Pk.OriginalTrainerName}'s partner (uses its trainer's name)";
        return Title(name);
    }

    private static int Index(string name)
    {
        var key = name.StartsWith("Ribbon", StringComparison.Ordinal) ? name[6..] : name;
        return Enum.TryParse<RibbonIndex>(key, out var i) ? (int)i : -1;
    }

    private void SetFilter(int f)
    {
        filter = f;
        fAll.Selected = f == 0;
        fHas.Selected = f == 1;
        fMarks.Selected = f == 2;
        fRibbons.Selected = f == 3;
        Fill(false);
    }

    public override void Reload() => Fill(true);

    private void Fill(bool keepScroll)
    {
        var infos = SafeList(Pk);
        var query = search.Query;
        int affixed = HasTitles ? ((IRibbonSetAffixed)Pk).AffixedRibbon : -1;
        bool Matches(RibbonInfo r)
        {
            if (filter == 1 && !r.HasRibbon) return false;
            if (filter == 2 && !IsMark(r.Name)) return false;
            if (filter == 3 && IsMark(r.Name)) return false;
            if (query.Length == 0) return true;
            return Display(r.Name).Contains(query, StringComparison.OrdinalIgnoreCase)
                || (Title(r.Name)?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false);
        }
        var rows = new List<ListRow>();
        void Section(string head, IEnumerable<RibbonInfo> part)
        {
            var items = part.Where(Matches).ToList();
            if (items.Count == 0) return;
            rows.Add(new ListRow { Header = true, Title = head, Sub = $"has {items.Count(r => r.HasRibbon)} of {items.Count}" });
            foreach (var r in items)
            {
                var name = r.Name;
                bool count = r.Type == RibbonValueType.Byte;
                int value = r.RibbonCount;
                int max = count ? r.MaxCount : 1;
                string? title = TitleFor(name);
                bool shown = affixed >= 0 && affixed == Index(name);
                rows.Add(new ListRow
                {
                    Title = Display(name) + (r.HasRibbon ? "   ✓ has it" : ""),
                    Sub = HasTitles && title is not null ? (shown ? "★ Its title now: " : "Title: ") + title : null,
                    Right = count ? $"{value} / {max}" : null,
                    IconLoader = () => Sprites.Ribbon(name, max, r.HasRibbon ? Math.Max(1, value) : 0),
                    Tag = name,
                });
            }
        }
        Section("Marks", infos.Where(r => IsMark(r.Name)));
        Section("Ribbons", infos.Where(r => !IsMark(r.Name)));
        if (rows.Count == 0)
            rows.Add(new ListRow { Header = true, Title = filter == 1 ? "It has no ribbons or marks yet" : "Nothing matches" });
        list.SetRows(rows, r => r.Tag is string n && n == picked, keepScroll);
        if (list.Selected is null)
            list.MoveSelection(1);
        picked = list.Selected?.Tag as string;
        UpdateTitle(infos);
        ShowDetail();
    }

    private void UpdateTitle(List<RibbonInfo> infos)
    {
        if (!HasTitles)
            return;
        int affixed = ((IRibbonSetAffixed)Pk).AffixedRibbon;
        var current = affixed < 0 ? null : infos.FirstOrDefault(r => Index(r.Name) == affixed);
        if (current is null)
        {
            titleText.Text = SpeciesName;
            titleNote.Text = "No title. Pick a ribbon or mark below and press \"Show it as its title\".";
        }
        else
        {
            titleText.Text = $"{SpeciesName} {TitleFor(current.Name) ?? ""}".TrimEnd();
            titleNote.Text = $"From its {Display(current.Name)}." + (current.HasRibbon ? "" : " (It doesn't have this one, so the game won't allow it.)");
        }
        hideTitle.Visible = current is not null;
        titleCard.PerformLayout();
    }

    private void ShowDetail()
    {
        var info = picked is null ? null : SafeList(Pk).FirstOrDefault(r => r.Name == picked);
        if (info is null)
        {
            detail.Set(null, "", "", "");
            toggle.Enabled = show.Enabled = false;
            return;
        }
        bool count = info.Type == RibbonValueType.Byte;
        string kind = IsMark(info.Name) ? "Mark" : count ? $"Ribbon · it has {info.RibbonCount} of {info.MaxCount}" : "Ribbon";
        string? title = TitleFor(info.Name);
        string body = info.HasRibbon ? "It has this one." : "It doesn't have this one.";
        if (HasTitles && title is not null)
            body += $" As its title: {SpeciesName} {title}.";
        if (!Ed.HaX && IsMark(info.Name) && !info.HasRibbon)
            body += " Marks come from how it was caught, so adding one can make it not legal.";
        detail.Set(Sprites.Ribbon(info.Name, count ? info.MaxCount : 1, info.HasRibbon ? Math.Max(1, (int)info.RibbonCount) : 1), Display(info.Name), kind, body);
        toggle.Enabled = true;
        toggle.Text = info.HasRibbon ? "Take it away" : count ? $"Give it (all {info.MaxCount})" : "Give it";
        toggle.Kind = info.HasRibbon ? PillKind.Outline : PillKind.Accent;
        int affixed = HasTitles ? ((IRibbonSetAffixed)Pk).AffixedRibbon : -1;
        bool shownNow = affixed >= 0 && affixed == Index(info.Name);
        show.Enabled = HasTitles && Index(info.Name) >= 0 && !shownNow;
        show.Text = shownNow ? "★ This is its title now" : info.HasRibbon ? "Show it as its title" : "Give it and show it as its title";
    }

    private void Set(string name, bool on)
    {
        var info = SafeList(Pk).FirstOrDefault(r => r.Name == name);
        var prop = Pk.GetType().GetProperty(name);
        if (info is null || prop is null || !prop.CanWrite)
            return;
        if (info.Type == RibbonValueType.Byte)
            prop.SetValue(Pk, Convert.ChangeType(on ? info.MaxCount : 0, prop.PropertyType));
        else
            prop.SetValue(Pk, on);
        if (!on && HasTitles && ((IRibbonSetAffixed)Pk).AffixedRibbon == Index(name))
            ((IRibbonSetAffixed)Pk).AffixedRibbon = AffixedRibbon.None;
    }

    private void Toggle(string name)
    {
        var info = SafeList(Pk).FirstOrDefault(r => r.Name == name);
        if (info is null)
            return;
        picked = name;
        Set(name, !info.HasRibbon);
        Ed.Changed();
    }

    private void ShowAsTitle(string name)
    {
        int index = Index(name);
        if (index < 0 || !HasTitles)
            return;
        var info = SafeList(Pk).FirstOrDefault(r => r.Name == name);
        if (info is { HasRibbon: false })
            Set(name, true);
        SetAffixed((sbyte)index);
    }

    private void SetAffixed(sbyte index)
    {
        if (!HasTitles)
            return;
        ((IRibbonSetAffixed)Pk).AffixedRibbon = index;
        Ed.Changed();
    }

    private void Bulk(bool give)
    {
        try
        {
            if (give)
                RibbonApplicator.SetAllValidRibbons(Pk);
            else
            {
                foreach (var r in SafeList(Pk).Where(r => r.HasRibbon))
                    Set(r.Name, false);
                if (HasTitles)
                    ((IRibbonSetAffixed)Pk).AffixedRibbon = AffixedRibbon.None;
            }
        }
        catch (Exception ex)
        {
            Shell.Say("That didn't work: " + ex.Message);
        }
        Ed.Changed();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int right = Math.Min(400, Width * 34 / 100);
        int leftW = Width - right - 20;
        int y = 0;
        if (titleCard.Visible)
        {
            titleCard.SetBounds(0, 0, Width, Card.Head + 78);
            y = titleCard.Bottom + 14;
        }
        int x = leftW;
        foreach (var p in new[] { fRibbons, fMarks, fHas, fAll })
        {
            if (!p.Visible) continue;
            x -= p.Width;
            p.Location = new Point(x, y);
            x -= 6;
        }
        search.SetBounds(0, y, Math.Max(160, x - 6), 40);
        int listTop = y + 52;
        list.SetBounds(0, listTop, leftW, Math.Max(80, Height - listTop));
        int cardH = Math.Max(200, Math.Min(Height - y - 110, show.Visible ? 380 : 320));
        detailCard.SetBounds(leftW + 20, y, right, cardH);
        giveAll.SetBounds(leftW + 20, detailCard.Bottom + 12, right, 40);
        removeAll.SetBounds(leftW + 20, giveAll.Bottom + 8, right, 40);
    }

    /// <summary>The words added after its name (Sword/Shield, Brilliant Diamond/Shining Pearl, Scarlet/Violet). From Serebii's ribbon and mark lists.</summary>
    private static readonly Dictionary<string, string> Titles = new()
    {
        ["RibbonChampionKalos"] = "the Kalos Champion",
        ["RibbonChampionG3"] = "the Champion",
        ["RibbonChampionSinnoh"] = "the Sinnoh Champion",
        ["RibbonBestFriends"] = "the Great Friend",
        ["RibbonTraining"] = "the Tried and True",
        ["RibbonBattlerSkillful"] = "the Veteran",
        ["RibbonBattlerExpert"] = "the Master",
        ["RibbonEffort"] = "the Once Well-Trained",
        ["RibbonAlert"] = "the Once Vigilant",
        ["RibbonShock"] = "the Once Cowardly",
        ["RibbonDowncast"] = "the Once Shaken",
        ["RibbonCareless"] = "the Once Imperfect",
        ["RibbonRelax"] = "the Once Well-Rested",
        ["RibbonSnooze"] = "the Once Sleepy",
        ["RibbonSmile"] = "the Once Cheery",
        ["RibbonGorgeous"] = "the Gorgeous",
        ["RibbonRoyal"] = "the Royal",
        ["RibbonGorgeousRoyal"] = "the Gorgeous Royal",
        ["RibbonArtist"] = "the Model for Paintings",
        ["RibbonFootprint"] = "the Strutter",
        ["RibbonRecord"] = "the Record Holder",
        ["RibbonLegend"] = "the Living Legend",
        ["RibbonCountry"] = "the Victor",
        ["RibbonNational"] = "the Triumphant",
        ["RibbonEarth"] = "the 100× Victorious",
        ["RibbonWorld"] = "the World Conqueror",
        ["RibbonClassic"] = "the Pokémon Fan",
        ["RibbonPremier"] = "the Celebratory",
        ["RibbonEvent"] = "the Festive",
        ["RibbonBirthday"] = "the Best Buddy",
        ["RibbonSpecial"] = "the Premium",
        ["RibbonSouvenir"] = "the Cherished",
        ["RibbonWishing"] = "the Wish Granter",
        ["RibbonChampionBattle"] = "the Battle Champion",
        ["RibbonChampionRegional"] = "the Regional Champion",
        ["RibbonChampionNational"] = "the National Champion",
        ["RibbonChampionWorld"] = "the World Champion",
        ["RibbonChampionG6Hoenn"] = "the Hoenn Champion",
        ["RibbonContestStar"] = "the Shining Star",
        ["RibbonMasterCoolness"] = "the Former Star",
        ["RibbonMasterBeauty"] = "the Vintage Beauty",
        ["RibbonMasterCuteness"] = "the Former Idol",
        ["RibbonMasterCleverness"] = "the Historic Genius",
        ["RibbonMasterToughness"] = "the Formerly Buff",
        ["RibbonChampionAlola"] = "the Alola Champion",
        ["RibbonBattleRoyale"] = "the Royal Master",
        ["RibbonBattleTreeGreat"] = "the Tree Victor",
        ["RibbonBattleTreeMaster"] = "the Tree Master",
        ["RibbonChampionGalar"] = "the Galar Champion",
        ["RibbonTowerMaster"] = "the Tower Master",
        ["RibbonMasterRank"] = "the Rank Master",
        ["RibbonMarkLunchtime"] = "the Peckish",
        ["RibbonMarkSleepyTime"] = "the Sleepy",
        ["RibbonMarkDusk"] = "the Dozy",
        ["RibbonMarkDawn"] = "the Early Riser",
        ["RibbonMarkCloudy"] = "the Cloud Watcher",
        ["RibbonMarkRainy"] = "the Sodden",
        ["RibbonMarkStormy"] = "the Thunderstruck",
        ["RibbonMarkSnowy"] = "the Snow Frolicker",
        ["RibbonMarkBlizzard"] = "the Shivering",
        ["RibbonMarkDry"] = "the Parched",
        ["RibbonMarkSandstorm"] = "the Sandswept",
        ["RibbonCountMemoryContest"] = "the Treasured Memory",
        ["RibbonCountMemoryBattle"] = "the Exciting Memory",
        ["RibbonMarkMisty"] = "the Mist Drifter",
        ["RibbonMarkDestiny"] = "the Chosen One",
        ["RibbonMarkFishing"] = "the Catch of the Day",
        ["RibbonMarkCurry"] = "the Curry Connoisseur",
        ["RibbonMarkUncommon"] = "the Sociable",
        ["RibbonMarkRare"] = "the Recluse",
        ["RibbonMarkRowdy"] = "the Rowdy",
        ["RibbonMarkAbsentMinded"] = "the Spacey",
        ["RibbonMarkJittery"] = "the Anxious",
        ["RibbonMarkExcited"] = "the Giddy",
        ["RibbonMarkCharismatic"] = "the Radiant",
        ["RibbonMarkCalmness"] = "the Serene",
        ["RibbonMarkIntense"] = "the Feisty",
        ["RibbonMarkZonedOut"] = "the Daydreamer",
        ["RibbonMarkJoyful"] = "the Joyful",
        ["RibbonMarkAngry"] = "the Furious",
        ["RibbonMarkSmiley"] = "the Beaming",
        ["RibbonMarkTeary"] = "the Teary-Eyed",
        ["RibbonMarkUpbeat"] = "the Chipper",
        ["RibbonMarkPeeved"] = "the Grumpy",
        ["RibbonMarkIntellectual"] = "the Scholar",
        ["RibbonMarkFerocious"] = "the Rampaging",
        ["RibbonMarkCrafty"] = "the Opportunist",
        ["RibbonMarkScowling"] = "the Stern",
        ["RibbonMarkKindly"] = "the Kindhearted",
        ["RibbonMarkFlustered"] = "the Easily Flustered",
        ["RibbonMarkPumpedUp"] = "the Driven",
        ["RibbonMarkZeroEnergy"] = "the Apathetic",
        ["RibbonMarkPrideful"] = "the Arrogant",
        ["RibbonMarkUnsure"] = "the Reluctant",
        ["RibbonMarkHumble"] = "the Humble",
        ["RibbonMarkThorny"] = "the Pompous",
        ["RibbonMarkVigor"] = "the Lively",
        ["RibbonMarkSlump"] = "the Worn-Out",
        ["RibbonHisui"] = "of the Distant Past",
        ["RibbonTwinklingStar"] = "the Twinkling Star",
        ["RibbonChampionPaldea"] = "the Paldea Champion",
        ["RibbonMarkJumbo"] = "the Great",
        ["RibbonMarkMini"] = "the Teeny",
        ["RibbonMarkItemfinder"] = "the Treasure Hunter",
        ["RibbonMarkPartner"] = "the Reliable Partner",
        ["RibbonMarkGourmand"] = "the Gourmet",
        ["RibbonOnceInALifetime"] = "the One-in-a-Million",
        ["RibbonMarkAlpha"] = "the Former Alpha",
        ["RibbonMarkMightiest"] = "the Unrivaled",
        ["RibbonMarkTitan"] = "the Former Titan",
    };
}

internal sealed class RibbonInfoView : Drawn
{
    private Image? icon;
    private string name = "", kind = "", text = "";

    public void Set(Image? picture, string ribbonName, string ribbonKind, string body)
    {
        icon = picture;
        name = ribbonName;
        kind = ribbonKind;
        text = body;
        Invalidate();
    }

    protected override void Draw(Graphics g)
    {
        if (name.Length == 0)
        {
            Theme.Text(g, "Click a ribbon or mark in the list.", Theme.F(15, 1), Theme.Muted, new RectangleF(0, 0, Width, 60), StringAlignment.Near, StringAlignment.Near, true);
            return;
        }
        float x = 0;
        if (icon is not null)
        {
            Theme.SpriteFit(g, icon, new RectangleF(0, 0, 64, 64), 2);
            x = 74;
        }
        Theme.Text(g, name, Theme.F(21, 2), Color.White, new RectangleF(x, 4, Width - x, 32), StringAlignment.Near);
        Theme.Text(g, kind, Theme.F(13, 1), Theme.Muted, new RectangleF(x, 36, Width - x, 22), StringAlignment.Near);
        float y = icon is null ? 66 : 74;
        Theme.Text(g, text, Theme.F(15, 0), Color.White, new RectangleF(0, y, Width, Height - y), StringAlignment.Near, StringAlignment.Near, true);
    }
}
