using System.Reflection;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Trainer: everything about your trainer, in tabs like the Pokémon editor.
/// Trainer card (name, boy or girl, ID numbers, money, play time), Badges, Points (BP, coins, League Points and the like)
/// and Extras (one-click unlocks). Each tab only shows what this game's save has, and anything PKHeX can't read is
/// left out, so this screen never crashes on a save. Nothing changes until "Save trainer".
/// </summary>
internal sealed class TrainerScreen : Screen
{
    private readonly TabStrip tabs = new();
    private readonly List<(string Id, Pill Pill)> tabPills = [];
    private string tab = "card";
    private readonly HashSet<string> hasTab = ["card"];

    // Trainer card
    private readonly Card card = new("Trainer card");
    private readonly Card moreCard = new("Everything else");
    private readonly FieldBox name = new("Name");
    private readonly Pill boy, girl;
    private readonly FieldBox tid = new("Trainer ID"), sid = new("Secret ID");
    private readonly FieldBox money = new("Money");
    private readonly FieldBox hours = new("Hours played"), minutes = new("Minutes"), seconds = new("Seconds");
    private readonly Label idNote = W.L("", 13, 1, Theme.Muted), note = W.L("", 13, 1, Theme.Warn);
    private readonly Label moreText = W.L("", 14, 1, Theme.Muted);
    private readonly Pill openFull;

    // Scarlet/Violet's trainer card pictures (in the save, so they change in the game)
    private readonly TrainerPhotoView photoView = new() { EmptyText = "No card photo", AccessibleName = "Card photo" };
    private readonly TrainerPhotoView iconView = new() { EmptyText = "No icon", AccessibleName = "Icon" };
    private readonly Card picCard = new("Trainer card pictures");
    private readonly Label photoNote = W.L("These change the real pictures in your game. Pick a picture from your computer or drop it on a frame. Other players can see your icon online.", 13, 1, Theme.Muted);
    private readonly Label photoCap = W.L("Card photo", 13, 2, Color.White), iconCap = W.L("Icon", 13, 2, Color.White);
    private readonly Pill photoPick, iconPick, photoBack, iconBack;
    private byte[]? newPhoto, newIcon;
    private Size? photoSize, iconSize;
    private bool PhotoOn => SAV is SAV9SV && (photoSize is not null || iconSize is not null);

    // Badges, Points, Extras
    private readonly Card badgeCard = new("Badges");
    private readonly Pill allBadges, noBadges;
    private readonly List<BadgeSet> badgeSets = [];
    private readonly Card pointsCard = new("Points and coins");
    private readonly List<Counter> counters = [];
    private readonly Card extrasCard = new("Extras");
    private readonly Label extrasIntro = W.L("Pick any of these, then press Save trainer. Once saved they can't be taken back.", 14, 1, Theme.Muted);
    private readonly List<Extra> extras = [];

    private readonly Pill save, undo;

    private string? oName;
    private int oGender = -1, gender = -1;
    private uint? oTid, oSid, oMoney;
    private int? oHours, oMinutes, oSeconds;
    private bool sixDigit, hasSid;
    private readonly List<string> missing = [];

    public override string Section => "trainer";

    public TrainerScreen(Shell shell) : base(shell)
    {
        foreach (var (id, text) in new[] { ("card", "Trainer card"), ("badges", "Badges"), ("points", "Points"), ("extras", "Extras") })
        {
            var p = new Pill(text, PillKind.Dark) { FontPx = 15, Height = 40 };
            p.Fit();
            p.Click += (_, _) => ShowTab(id);
            tabPills.Add((id, p));
            tabs.AddTab(p);
        }

        boy = W.P("♂ Boy", PillKind.Dark, (_, _) => SetGender(0), 15, 44);
        girl = W.P("♀ Girl", PillKind.Dark, (_, _) => SetGender(1), 15, 44);
        boy.Width = girl.Width = Math.Max(boy.Width, girl.Width) + 12;
        foreach (var f in new[] { tid, sid, money, hours, minutes, seconds })
            Numbers(f);
        foreach (var f in new[] { name, tid, sid, money, hours, minutes, seconds })
            f.Box.TextChanged += (_, _) => UpdateButtons();
        photoPick = W.P("Choose a picture…", PillKind.Light, (_, _) => PickPicture(SVPictures.Photo), 13, 34);
        iconPick = W.P("Choose…", PillKind.Light, (_, _) => PickPicture(SVPictures.Icon), 13, 34);
        photoBack = W.P("Use the first one again", PillKind.Dark, (_, _) => FirstPicture(SVPictures.Photo), 13, 34);
        iconBack = W.P("First one", PillKind.Dark, (_, _) => FirstPicture(SVPictures.Icon), 13, 34);
        photoView.Click += (_, _) => PickPicture(SVPictures.Photo);
        iconView.Click += (_, _) => PickPicture(SVPictures.Icon);
        photoView.Dropped += file => UsePicture(SVPictures.Photo, file);
        iconView.Dropped += file => UsePicture(SVPictures.Icon, file);
        picCard.Controls.AddRange([photoNote, photoCap, iconCap, photoView, iconView, photoPick, iconPick, photoBack, iconBack]);
        picCard.Layout += (_, _) => LayoutPictures();
        card.Controls.AddRange([name, boy, girl, tid, sid, idNote, money, hours, minutes, seconds, note]);
        card.Layout += (_, _) => LayoutCard();

        openFull = W.P("Open PKHeX's trainer window", PillKind.Light, (_, _) => OpenFull(), 15, 48);
        moreText.Text = "Map position, dates, records and anything else not in these tabs are in PKHeX's own trainer window, in these colors.";
        moreCard.Controls.AddRange([moreText, openFull]);
        moreCard.Layout += (_, _) =>
        {
            var r = moreCard.Inner;
            moreText.MaximumSize = new Size(r.Width, 0);
            moreText.Location = new Point(r.X, r.Y);
            openFull.SetBounds(r.X, moreText.Bottom + 16, r.Width, 48);
            Fit(moreCard, openFull.Bottom);
        };

        allBadges = W.P("Get every badge", PillKind.Light, (_, _) => SetAllBadges(true), 15, 44);
        noBadges = W.P("Take them all away", PillKind.Dark, (_, _) => SetAllBadges(false), 15, 44);
        badgeCard.Controls.AddRange([allBadges, noBadges]);
        badgeCard.Layout += (_, _) => LayoutBadges();
        pointsCard.Layout += (_, _) => LayoutPoints();
        extrasCard.Controls.Add(extrasIntro);
        extrasCard.Layout += (_, _) => LayoutExtras();

        Body.Controls.AddRange([tabs, card, moreCard, picCard, badgeCard, pointsCard, extrasCard]);

        undo = Footer.AddRight(W.P("Undo changes", PillKind.Link, (_, _) => ReadSave(), 15));
        save = Footer.AddRight(W.P("Save trainer", PillKind.Accent, (_, _) => Save(), 16));
        ReadSave();
    }

    public override void OnShown()
    {
        if (!Dirty)
            ReadSave();
    }

    private static void Numbers(FieldBox f)
    {
        f.Box.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        };
        f.Box.MaxLength = 10;
    }

    /// <summary>Reads one detail, or null when this save doesn't have it.</summary>
    private T? Read<T>(string what, Func<T> get) where T : struct
    {
        try { return get(); }
        catch
        {
            missing.Add(what);
            return null;
        }
    }

    private void ReadSave()
    {
        missing.Clear();
        try { oName = SAV.OT; }
        catch { oName = null; missing.Add("name"); }
        name.Box.Text = oName ?? "";
        name.Box.MaxLength = Math.Max(1, SAV.MaxStringLengthTrainer);
        name.Visible = oName is not null;

        bool hasGender = SAV is not (SAV1 or SAV3Colosseum or SAV3XD) && (SAV is not SAV2 || SAV.Version == GameVersion.C);
        oGender = hasGender ? Read("gender", () => (int)SAV.Gender) ?? -1 : -1;
        gender = oGender;
        boy.Visible = girl.Visible = oGender >= 0;

        sixDigit = SAV.TrainerIDDisplayFormat == TrainerIDFormat.SixDigit;
        hasSid = SAV.Generation >= 3;
        oTid = Read("trainer ID", () => sixDigit ? SAV.DisplayTID : SAV.TID16);
        oSid = hasSid ? Read("secret ID", () => sixDigit ? SAV.DisplaySID : SAV.SID16) : null;
        Show(tid, oTid);
        Show(sid, oSid);
        idNote.Text = oTid is null ? "" : "Pokémon you catch get these numbers. Changing them doesn't change Pokémon you already have.";
        idNote.Visible = oTid is not null;

        oMoney = Read("money", () => SAV.Money);
        Show(money, oMoney);
        oHours = Read("play time", () => SAV.PlayedHours);
        oMinutes = oHours is null ? null : Read("play time", () => SAV.PlayedMinutes);
        oSeconds = oHours is null ? null : Read("play time", () => SAV.PlayedSeconds);
        Show(hours, oHours is { } h ? (uint)Math.Max(0, h) : null);
        Show(minutes, oMinutes is { } m ? (uint)Math.Max(0, m) : null);
        Show(seconds, oSeconds is { } s ? (uint)Math.Max(0, s) : null);

        var gone = missing.Distinct().ToList();
        note.Text = gone.Count == 0 ? "" : Shell.HasRealSave
            ? $"This save doesn't keep: {string.Join(", ", gone)}."
            : $"Not in PKHeX's empty practice save: {string.Join(", ", gone)}. Open your game's save to see your own details.";
        note.Visible = gone.Count > 0;

        card.Title = string.IsNullOrWhiteSpace(oName) ? "Trainer card" : $"{oName}'s trainer card";
        LoadPhoto();

        ReadBadges();
        ReadCounters();
        ReadExtras();
        SetTabVisible("badges", badgeSets.Count > 0);
        SetTabVisible("points", counters.Count > 0);
        SetTabVisible("extras", extras.Count > 0);

        UpdateGender();
        ShowTab(hasTab.Contains(tab) ? tab : "card");
    }

    private void SetTabVisible(string id, bool on)
    {
        if (on)
            hasTab.Add(id);
        else
            hasTab.Remove(id);
        tabPills.First(t => t.Id == id).Pill.Visible = on;
    }

    private void ShowTab(string id)
    {
        tab = id;
        card.Visible = id == "card";
        moreCard.Visible = id == "card" && Shell.Host.GameTools().Any(t => t.Id == "B_OpenTrainerInfo");
        picCard.Visible = id == "card" && PhotoOn;
        badgeCard.Visible = id == "badges";
        pointsCard.Visible = id == "points";
        extrasCard.Visible = id == "extras";
        tabs.PerformLayout();
        tabs.Glide.MoveTo(tabPills.First(t => t.Id == id).Pill);
        UpdateButtons();
        Body.PerformLayout();
        foreach (var c in new Control[] { card, moreCard, picCard, badgeCard, pointsCard, extrasCard })
            if (c.Visible)
                c.PerformLayout();
        Invalidate(true);
    }

    private static void Show(FieldBox f, uint? value)
    {
        f.Visible = value is not null;
        f.Box.Text = value?.ToString() ?? "";
    }

    private void SetGender(int value)
    {
        if (oGender < 0)
            return;
        gender = value;
        UpdateGender();
        UpdateButtons();
    }

    private void UpdateGender()
    {
        boy.Selected = gender == 0;
        girl.Selected = gender == 1;
    }

    private static uint? Number(FieldBox f) => f.Visible && uint.TryParse(f.Box.Text.Trim(), out var v) ? v : null;

    private bool CardDirty =>
        (oName is not null && name.Box.Text != oName)
        || gender != oGender
        || Changed(tid, oTid) || Changed(sid, oSid) || Changed(money, oMoney)
        || Changed(hours, Wide(oHours)) || Changed(minutes, Wide(oMinutes)) || Changed(seconds, Wide(oSeconds));

    private bool Dirty => CardDirty || newPhoto is not null || newIcon is not null
        || badgeSets.Any(b => b.Now != b.Was)
        || counters.Any(c => c.Changed)
        || extras.Any(e => e.Picked);

    private static uint? Wide(int? v) => v is { } x ? (uint)Math.Max(0, x) : null;

    private static bool Changed(FieldBox f, uint? original) => f.Visible && f.Box.Text.Trim() != (original?.ToString() ?? "");

    private void UpdateButtons()
    {
        bool dirty = Dirty;
        save.Enabled = dirty;
        undo.Visible = dirty;
        save.Text = dirty ? "Save trainer" : "Saved";
        save.Fit();
        Footer.PerformLayout();
    }

    public override bool CanLeave()
    {
        if (!Dirty)
            return true;
        if (Shell.Ask("Keep the changes to your trainer?\n\nYes saves them. No throws them away."))
            return Save();
        return true;
    }

    private bool Save()
    {
        uint maxTid = sixDigit ? 999_999u : 65_535u, maxSid = sixDigit ? 4_294u : 65_535u;
        var problems = new List<string>();
        if (name.Visible && string.IsNullOrWhiteSpace(name.Box.Text))
            problems.Add("Your trainer needs a name.");
        Check(tid, "Trainer ID", maxTid, problems);
        Check(sid, "Secret ID", maxSid, problems);
        Check(money, "Money", (uint)Math.Max(0, SAV.MaxMoney), problems);
        Check(hours, "Hours played", 65_535, problems);
        Check(minutes, "Minutes", 59, problems);
        Check(seconds, "Seconds", 59, problems);
        foreach (var c in counters)
            Check(c.Box, c.Name, (uint)Math.Min(uint.MaxValue, c.Max), problems);
        if (problems.Count > 0)
        {
            Shell.Say(string.Join("\n", problems), "Trainer");
            return false;
        }

        var failed = new List<string>();
        void Try(string what, Action set)
        {
            try { set(); }
            catch { failed.Add(what); }
        }
        if (oName is not null && name.Box.Text != oName)
            Try("name", () => SAV.OT = name.Box.Text.Trim());
        if (gender != oGender && gender >= 0)
            Try("boy or girl", () =>
            {
                SAV.Gender = (byte)gender;
                if (SAV is SAV9ZA za)
                    za.PlayerFashion.Reset(); // PKHeX does this too: the old outfit belongs to the other look
            });
        if (Changed(tid, oTid) || Changed(sid, oSid))
        {
            uint t = Number(tid) ?? oTid ?? 0, s = Number(sid) ?? oSid ?? 0;
            Try("ID numbers", () =>
            {
                if (sixDigit && SAV is ITrainerID32 id)
                    id.SetDisplayID(t, s);
                else
                {
                    SAV.TID16 = (ushort)t;
                    if (hasSid)
                        SAV.SID16 = (ushort)s;
                }
            });
        }
        if (Changed(money, oMoney) && Number(money) is { } cash)
            Try("money", () => SAV.Money = cash);
        if (Changed(hours, Wide(oHours)) && Number(hours) is { } h)
            Try("play time", () => SAV.PlayedHours = (int)h);
        if (Changed(minutes, Wide(oMinutes)) && Number(minutes) is { } m)
            Try("play time", () => SAV.PlayedMinutes = (int)m);
        if (Changed(seconds, Wide(oSeconds)) && Number(seconds) is { } sec)
            Try("play time", () => SAV.PlayedSeconds = (int)sec);

        foreach (var b in badgeSets.Where(b => b.Now != b.Was))
            Try(b.Title + " badges", () => b.Set(b.Now));
        foreach (var c in counters.Where(c => c.Changed))
            if (Number(c.Box) is { } v)
                Try(c.Name, () =>
                {
                    c.Set(v);
                    if (c.Get() != v) // some saves have the spot for it but don't keep what's written there
                        throw new InvalidOperationException("didn't stick");
                });

        if (SAV is SAV9SV sv)
        {
            if (newPhoto is { } np)
                Try("card photo", () => SVPictures.Write(sv, SVPictures.Photo, np));
            if (newIcon is { } ni)
                Try("icon", () => SVPictures.Write(sv, SVPictures.Icon, ni));
        }

        var did = new List<string>();
        foreach (var e in extras.Where(e => e.Picked))
        {
            try { did.Add(e.Did(e.Run(SAV))); }
            catch { failed.Add(e.Name.ToLowerInvariant()); }
        }

        Shell.SaveChanged();
        ReadSave();
        var told = new List<string>();
        if (did.Count > 0)
            told.Add("Done:\n• " + string.Join("\n• ", did));
        if (failed.Count > 0)
            told.Add($"Saved, except: {string.Join(", ", failed.Distinct())}. This save wouldn't take that change.");
        if (told.Count > 0)
            Shell.Say(string.Join("\n\n", told), "Trainer");
        else
            save.Pulse();
        return true;
    }

    private static void Check(FieldBox f, string what, uint max, List<string> problems)
    {
        if (!f.Visible)
            return;
        var text = f.Box.Text.Trim();
        if (text.Length > 0 && text.All(char.IsDigit) && !uint.TryParse(text, out _))
            problems.Add($"{what}: the highest this game allows is {max:N0}.");
        else if (!uint.TryParse(text, out var v))
            problems.Add($"{what}: type a number.");
        else if (v > max)
            problems.Add($"{what}: the highest this game allows is {max:N0}.");
    }

    private void OpenFull()
    {
        if (Dirty && !CanLeave())
            return;
        Shell.OpenTool("B_OpenTrainerInfo", "trainer");
        ReadSave();
    }

    // ───────────── Badges ─────────────

    private sealed class BadgeSet
    {
        public required string Title;
        public required string[] Names; // "Leader|Badge"
        public required Action<int> Set;
        public int Was, Now;
        public Label Head = null!;
        public readonly List<Pill> Pills = [];
    }

    private static readonly string[] Kanto1 = ["Brock|Boulder Badge", "Misty|Cascade Badge", "Lt. Surge|Thunder Badge", "Erika|Rainbow Badge", "Koga|Soul Badge", "Sabrina|Marsh Badge", "Blaine|Volcano Badge", "Giovanni|Earth Badge"];
    private static readonly string[] Kanto2 = ["Brock|Boulder Badge", "Misty|Cascade Badge", "Lt. Surge|Thunder Badge", "Erika|Rainbow Badge", "Janine|Soul Badge", "Sabrina|Marsh Badge", "Blaine|Volcano Badge", "Blue|Earth Badge"];
    private static readonly string[] Johto = ["Falkner|Zephyr Badge", "Bugsy|Hive Badge", "Whitney|Plain Badge", "Morty|Fog Badge", "Chuck|Storm Badge", "Jasmine|Mineral Badge", "Pryce|Glacier Badge", "Clair|Rising Badge"];
    private static readonly string[] Sinnoh = ["Roark|Coal Badge", "Gardenia|Forest Badge", "Maylene|Cobble Badge", "Crasher Wake|Fen Badge", "Fantina|Relic Badge", "Byron|Mine Badge", "Candice|Icicle Badge", "Volkner|Beacon Badge"];
    private static readonly string[] Kalos = ["Viola|Bug Badge", "Grant|Cliff Badge", "Korrina|Rumble Badge", "Ramos|Plant Badge", "Clemont|Voltage Badge", "Valerie|Fairy Badge", "Olympia|Psychic Badge", "Wulfric|Iceberg Badge"];

    private static string[] Hoenn(bool emerald) => ["Roxanne|Stone Badge", "Brawly|Knuckle Badge", "Wattson|Dynamo Badge", "Flannery|Heat Badge", "Norman|Balance Badge", "Winona|Feather Badge", "Tate & Liza|Mind Badge", emerald ? "Juan|Rain Badge" : "Wallace|Rain Badge"];

    private static string[] Galar(bool shield) => ["Milo|Grass Badge", "Nessa|Water Badge", "Kabu|Fire Badge", shield ? "Allister|Ghost Badge" : "Bea|Fighting Badge",
        "Opal|Fairy Badge", shield ? "Melony|Ice Badge" : "Gordie|Rock Badge", "Piers|Dark Badge", "Raihan|Dragon Badge"];

    /// <summary>The badges this game keeps, region by region.</summary>
    private IEnumerable<(string Title, string[] Names, Func<int> Get, Action<int> Set)> BadgeDefs()
    {
        var p = Prop(SAV, "Badges");
        if (p is null)
            yield break;
        int Get() => Convert.ToInt32(p.GetValue(SAV));
        void Set(int v) => p.SetValue(SAV, Convert.ChangeType(v, p.PropertyType));
        switch (SAV)
        {
            case SAV1:
                yield return ("Kanto", Kanto1, Get, Set);
                break;
            case SAV2:
                yield return ("Johto", Johto, () => Get() & 0xFF, v => Set((Get() & ~0xFF) | v));
                yield return ("Kanto", Kanto2, () => (Get() >> 8) & 0xFF, v => Set((Get() & 0xFF) | (v << 8)));
                break;
            case SAV3FRLG:
                yield return ("Kanto", Kanto1, Get, Set);
                break;
            case SAV3:
                yield return ("Hoenn", Hoenn(SAV.Version == GameVersion.E), Get, Set);
                break;
            case SAV4HGSS:
                yield return ("Johto", Johto, Get, Set);
                if (Prop(SAV, "Badges16") is { } k)
                    yield return ("Kanto", Kanto2, () => Convert.ToInt32(k.GetValue(SAV)), v => k.SetValue(SAV, Convert.ChangeType(v, k.PropertyType)));
                break;
            case SAV4:
                yield return ("Sinnoh", Sinnoh, Get, Set);
                break;
            case SAV6XY:
                yield return ("Kalos", Kalos, Get, Set);
                break;
            case SAV6AO:
                yield return ("Hoenn", Hoenn(false), Get, Set);
                break;
            case SAV8SWSH:
                yield return ("Galar", Galar(SAV.Version == GameVersion.SH), Get, Set);
                break;
        }
    }

    private void ReadBadges()
    {
        foreach (var b in badgeSets)
        {
            b.Head.Dispose();
            foreach (var p in b.Pills)
                p.Dispose();
        }
        badgeSets.Clear();
        foreach (var (title, names, get, set) in BadgeDefs())
        {
            int now;
            try { now = get() & 0xFF; }
            catch { continue; }
            var b = new BadgeSet { Title = title, Names = names, Set = set, Was = now, Now = now };
            b.Head = W.L(title, 16, 2);
            badgeCard.Controls.Add(b.Head);
            for (int i = 0; i < names.Length; i++)
            {
                int bit = i;
                var parts = names[i].Split('|');
                var pill = new Pill(parts[0], PillKind.Dark) { FontPx = 15, Height = 58, Sub = parts[1] };
                pill.Click += (_, _) =>
                {
                    b.Now ^= 1 << bit;
                    UpdateBadges();
                    UpdateButtons();
                };
                b.Pills.Add(pill);
                badgeCard.Controls.Add(pill);
            }
            badgeSets.Add(b);
        }
        UpdateBadges();
    }

    private void SetAllBadges(bool on)
    {
        foreach (var b in badgeSets)
            b.Now = on ? (1 << b.Names.Length) - 1 : 0;
        UpdateBadges();
        UpdateButtons();
    }

    private void UpdateBadges()
    {
        int have = 0, all = 0;
        foreach (var b in badgeSets)
        {
            int n = 0;
            for (int i = 0; i < b.Pills.Count; i++)
            {
                bool on = (b.Now & (1 << i)) != 0;
                b.Pills[i].Selected = on;
                n += on ? 1 : 0;
            }
            have += n;
            all += b.Pills.Count;
            b.Head.Text = badgeSets.Count > 1 ? $"{b.Title}  ·  {n} of {b.Pills.Count}" : $"{n} of {b.Pills.Count} badges";
        }
        badgeCard.Title = badgeSets.Count > 1 ? $"Badges  ·  {have} of {all}" : badgeSets.Count == 1 ? $"{badgeSets[0].Title} badges" : "Badges";
        allBadges.Enabled = have < all;
        noBadges.Enabled = have > 0;
    }

    private void LayoutBadges()
    {
        var r = badgeCard.Inner;
        int y = r.Y, gap = 10, cols = r.Width >= 560 ? 4 : 2;
        int w = (r.Width - (cols - 1) * gap) / cols;
        foreach (var b in badgeSets)
        {
            b.Head.Location = new Point(r.X + 2, y);
            y = b.Head.Bottom + 10;
            for (int i = 0; i < b.Pills.Count; i++)
                b.Pills[i].SetBounds(r.X + i % cols * (w + gap), y + i / cols * (58 + gap), w, 58);
            y += (b.Pills.Count + cols - 1) / cols * (58 + gap) + 12;
        }
        allBadges.Location = new Point(r.X, y);
        noBadges.Location = new Point(allBadges.Right + 10, y);
        Fit(badgeCard, allBadges.Bottom);
    }

    // ───────────── Points ─────────────

    private sealed class Counter
    {
        public required string Name;
        public required long Max;
        public required Func<long> Get;
        public required Action<long> Set;
        public long Was;
        public FieldBox Box = null!;
        public Pill MaxPill = null!;
        public Label HelpLabel = null!;
        public bool Changed => Box.Box.Text.Trim() != Was.ToString();
    }

    private static PropertyInfo? Prop(object? o, string name)
    {
        var p = o?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        return p is { CanRead: true, CanWrite: true } && p.GetIndexParameters().Length == 0 ? p : null;
    }

    private static object? Part(object o, string name)
    {
        try { return o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(o); }
        catch { return null; }
    }

    /// <summary>The points, coins and the like this game keeps.</summary>
    private IEnumerable<(string Name, string Help, long Max, Func<long> Get, Action<long> Set)> CounterDefs()
    {
        static (string, string, long, Func<long>, Action<long>)? Of(object? o, string prop, string name, string help, long max)
        {
            if (o is null || Prop(o, prop) is not { } p)
                return null;
            return (name, help, max, () => Convert.ToInt64(p.GetValue(o)), v => p.SetValue(o, Convert.ChangeType(v, p.PropertyType)));
        }

        var list = new List<(string, string, long, Func<long>, Action<long>)?>();
        switch (SAV)
        {
            case SAV9ZA za:
                list.Add(("Z-A Royale ticket points", "Earned in Z-A Royale battles. They move you up the ranks.", 310_000, () => za.TicketPointsRoyale, v => za.TicketPointsRoyale = (uint)v));
                list.Add(("Infinite Royale ticket points", "Earned in the Infinite Royale.", 50_000, () => za.TicketPointsRoyaleInfinite, v => za.TicketPointsRoyaleInfinite = (uint)v));
                if (za.SaveRevision > 0 && za.Accessor.TryGetBlock(SaveBlockAccessor9ZA.KHyperspaceSurveyPoints, out var hp) && hp.Type != SCTypeCode.None)
                    list.Add(("Hyperspace survey points", "Earned in Hyperspace Lumiose (Mega Dimension).", 100_000,
                        () => za.GetValue<uint>(SaveBlockAccessor9ZA.KHyperspaceSurveyPoints), v => za.SetValue(SaveBlockAccessor9ZA.KHyperspaceSurveyPoints, (uint)v)));
                break;
            case SAV9SV sv:
                list.Add(("League Points (LP)", "Spent on TM making and at some shops.", SAV.MaxMoney, () => sv.LeaguePoints, v => sv.LeaguePoints = (uint)v));
                if (sv.SaveRevision >= 2)
                    list.Add(("Blueberry Points (BP)", "Earned from Blueberry Quests at Blueberry Academy.", SAV.MaxMoney, () => sv.BlueberryPoints, v =>
                    {
                        sv.BlueberryPoints = (uint)v;
                        if (sv.Blocks.TryGetBlock(SaveBlockAccessor9SV.KBlueberryPoints, out var block))
                            block.SetValue((uint)v); // PKHeX writes both
                    }));
                break;
            case SAV8SWSH:
                list.Add(Of(Part(SAV, "MyStatus"), "Watt", "Watts", "From Wishing Pieces and Pokémon Dens. Spent in the Wild Area.", 9_999_999));
                list.Add(Of(Part(SAV, "Misc"), "BP", "Battle Points (BP)", "Earned at the Battle Tower.", 9_999));
                break;
            case SAV7:
                list.Add(Of(Part(SAV, "Misc"), "BP", "Battle Points (BP)", "Earned at the Battle Tree.", 9_999));
                list.Add(Of(Part(SAV, "Festa"), "FestaCoins", "Festival Coins (FC)", "Spent in Festival Plaza.", 9_999_999));
                break;
            case SAV6:
                list.Add(Of(SAV, "BP", "Battle Points (BP)", "Earned at the Battle Maison.", 9_999));
                break;
            case SAV4:
                list.Add(Of(SAV, "BP", "Battle Points (BP)", SAV is SAV4DP ? "Earned at the Battle Tower." : "Earned at the Battle Frontier.", 9_999));
                list.Add(Of(SAV, "Coin", "Game Corner coins", "For the Game Corner.", SAV.MaxCoins));
                break;
            case SAV1 or SAV2 or SAV3:
                list.Add(Of(SAV, "Coin", "Game Corner coins", "For the Game Corner.", SAV.MaxCoins));
                break;
        }
        foreach (var c in list)
            if (c is { } x)
                yield return x;
    }

    private void ReadCounters()
    {
        foreach (var c in counters)
        {
            c.Box.Dispose();
            c.MaxPill.Dispose();
            c.HelpLabel.Dispose();
        }
        counters.Clear();
        foreach (var (title, help, max, get, set) in CounterDefs())
        {
            long now;
            try { now = get(); }
            catch { continue; }
            var c = new Counter { Name = title, Max = max, Get = get, Set = set, Was = now };
            c.Box = new FieldBox(title);
            Numbers(c.Box);
            c.Box.Box.Text = now.ToString();
            c.Box.Box.TextChanged += (_, _) => UpdateButtons();
            c.MaxPill = W.P("Max", PillKind.Dark, (_, _) => c.Box.Box.Text = c.Max.ToString(), 15, 44);
            c.MaxPill.Width += 16;
            c.HelpLabel = W.L(help + $"  The most is {max:N0}.", 13, 1, Theme.Muted);
            pointsCard.Controls.AddRange([c.Box, c.MaxPill, c.HelpLabel]);
            counters.Add(c);
        }
    }

    private void LayoutPoints()
    {
        var r = pointsCard.Inner;
        int y = r.Y;
        foreach (var c in counters)
        {
            c.Box.SetBounds(r.X, y, r.Width - c.MaxPill.Width - 12, 58);
            c.MaxPill.Location = new Point(r.Right - c.MaxPill.Width, y + 7);
            c.HelpLabel.MaximumSize = new Size(r.Width, 0);
            c.HelpLabel.Location = new Point(r.X + 4, c.Box.Bottom + 6);
            y = c.HelpLabel.Bottom + 18;
        }
        Fit(pointsCard, y - 18);
    }

    // ───────────── Extras ─────────────

    private sealed class Extra
    {
        public required string Name, Help;
        /// <summary>Does it to a save. Returns how many things it changed, or null if it can't tell.</summary>
        public required Func<SaveFile, int?> Run;
        public required Func<int?, string> Did;
        public string Done = "Already done in this save.";
        public bool Picked;
        public Pill Pill = null!;
    }

    private static int SetTrue(SCBlockAccessor a, IEnumerable<uint> keys)
    {
        int found = 0, changed = 0;
        foreach (var k in keys)
        {
            if (!a.TryGetBlock(k, out var b))
                continue;
            found++;
            if (b.Type != SCTypeCode.Bool2)
            {
                b.ChangeBooleanType(SCTypeCode.Bool2);
                changed++;
            }
        }
        if (found == 0)
            throw new KeyNotFoundException("not in this save");
        return changed;
    }

    private static IEnumerable<uint> FlyKeys() => typeof(SaveBlockAccessor9SV)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(uint) && (f.Name.StartsWith("FSYS_YMAP_FLY_") || f.Name.StartsWith("FSYS_YMAP_POKECEN_")
            || f.Name is "FSYS_YMAP_MAGATAMA" or "FSYS_YMAP_MOKKAN" or "FSYS_YMAP_TSURUGI" or "FSYS_YMAP_UTSUWA" or "FSYS_YMAP_SU1MAP_CHANGE" or "FSYS_YMAP_S2_MAPCHANGE_ENABLE"))
        .Select(f => (uint)f.GetRawConstantValue()!);

    private static IEnumerable<uint> RideKeys(SCBlockAccessor a)
    {
        foreach (var n in new[] { "FSYS_RIDE_DASH_ENABLE", "FSYS_RIDE_SWIM_ENABLE", "FSYS_RIDE_HIJUMP_ENABLE", "FSYS_RIDE_GLIDE_ENABLE", "FSYS_RIDE_CLIMB_ENABLE", "FSYS_RIDE_FLIGHT_ENABLE" })
            if (a.TryGetBlock(n, out var b))
                yield return b.Key;
    }

    private static string Many(int? n, string one, string many) => n is { } x ? $"{x:N0} {(x == 1 ? one : many)}" : many;

    private IEnumerable<Extra> ExtraDefs()
    {
        switch (SAV)
        {
            case SAV9ZA:
                yield return new Extra
                {
                    Name = "Collect every TM", Help = "Puts every TM you haven't found yet in your bag.",
                    Run = s => TechnicalMachine9a.SetAllTechnicalMachines((SAV9ZA)s, true), Did = n => $"Collected {Many(n, "TM", "TMs")}.",
                    Done = "You already have every TM.",
                };
                yield return new Extra
                {
                    Name = "Collect every Colorful Screw", Help = "Picks up every Colorful Screw still lying around Lumiose City.",
                    Run = s => ColorfulScrew9a.CollectScrews((SAV9ZA)s), Did = n => $"Collected {Many(n, "Colorful Screw", "Colorful Screws")}.",
                    Done = "Every Colorful Screw is already collected.",
                };
                break;
            case SAV9SV:
                yield return new Extra
                {
                    Name = "Unlock every fly spot", Help = "Every place you can fly to in Paldea, Kitakami and Blueberry Academy.",
                    Run = s => SetTrue(((SAV9SV)s).Accessor, FlyKeys()), Did = _ => "Unlocked every fly spot.",
                    Done = "Every fly spot is already unlocked.",
                };
                yield return new Extra
                {
                    Name = "Unlock every ride upgrade", Help = "Koraidon or Miraidon can dash, swim, jump high, glide, climb and fly.",
                    Run = s => SetTrue(((SAV9SV)s).Accessor, RideKeys(((SAV9SV)s).Accessor).ToList()), Did = _ => "Unlocked every ride upgrade.",
                    Done = "Every ride upgrade is already unlocked.",
                };
                yield return new Extra
                {
                    Name = "Pull every stake", Help = "Pulls all the stakes for the four Treasures of Ruin shrines.",
                    Run = s => { ((SAV9SV)s).CollectAllStakes(); return null; }, Did = _ => "Pulled every stake.",
                };
                yield return new Extra
                {
                    Name = "Unlock every TM recipe", Help = "Every TM can be made at a Pokémon Center.",
                    Run = s => { ((SAV9SV)s).UnlockAllTMRecipes(); return null; }, Did = _ => "Unlocked every TM recipe.",
                };
                yield return new Extra
                {
                    Name = "Unlock the shop clothes", Help = "The clothes, bags and hats sold in shops, for your trainer.",
                    Run = s => PlayerFashionUnlock9.UnlockBase(((SAV9SV)s).Accessor, s.Gender), Did = n => $"Unlocked {Many(n, "piece of clothing", "pieces of clothing")}.",
                    Done = "All the shop clothes are already unlocked.",
                };
                yield return new Extra
                {
                    Name = "Unlock every throw style", Help = "Every way your trainer can throw a Poké Ball.",
                    Run = s => { ((SAV9SV)s).UnlockAllThrowStyles(); return null; }, Did = _ => "Unlocked every throw style.",
                };
                yield return new Extra
                {
                    Name = "Unlock every League Club coach", Help = "Every coach you can invite to the League Club room at Blueberry Academy.",
                    Run = s => { ((SAV9SV)s).UnlockAllCoaches(); return null; }, Did = _ => "Unlocked every League Club coach.",
                };
                yield return new Extra
                {
                    Name = "Wake Snacksworth's legendaries", Help = "The legendary Pokémon from Snacksworth's treats show up in the Terarium.",
                    Run = s => { ((SAV9SV)s).ActivateSnacksworthLegendaries(); return null; }, Did = _ => "Snacksworth's legendaries are waiting in the Terarium.",
                };
                break;
        }
    }

    private void ReadExtras()
    {
        foreach (var e in extras)
            e.Pill.Dispose();
        extras.Clear();
        var defs = ExtraDefs().ToList();
        if (defs.Count == 0)
            return;
        // Try each one on a copy first: ones this save can't do are left out, and ones already done say so.
        SaveFile copy;
        try { copy = SAV.Clone(); }
        catch { return; }
        foreach (var e in defs)
        {
            int? n;
            try { n = e.Run(copy); }
            catch { continue; }
            var x = e;
            x.Pill = new Pill(x.Name, PillKind.Dark) { FontPx = 16, Weight = 2, Height = 64, Sub = x.Help, Align = StringAlignment.Near };
            if (n == 0)
            {
                x.Pill.Sub = Shell.HasRealSave ? x.Done : "Nothing to do in PKHeX's empty practice save.";
                x.Pill.Enabled = false;
            }
            x.Pill.Click += (_, _) =>
            {
                x.Picked = !x.Picked;
                UpdateExtras();
                UpdateButtons();
            };
            extrasCard.Controls.Add(x.Pill);
            extras.Add(x);
        }
        UpdateExtras();
    }

    private void UpdateExtras()
    {
        foreach (var e in extras)
        {
            e.Pill.Selected = e.Picked;
            e.Pill.Text = (e.Picked ? "✓  " : "") + e.Name;
        }
        int n = extras.Count(e => e.Picked);
        extrasCard.RightText = n == 0 ? null : $"{n} picked";
    }

    private void LayoutExtras()
    {
        var r = extrasCard.Inner;
        extrasIntro.MaximumSize = new Size(r.Width, 0);
        extrasIntro.Location = new Point(r.X + 2, r.Y);
        int y = extrasIntro.Bottom + 14, gap = 10, cols = r.Width >= 700 && extras.Count > 3 ? 2 : 1;
        int w = (r.Width - (cols - 1) * gap) / cols;
        for (int i = 0; i < extras.Count; i++)
            extras[i].Pill.SetBounds(r.X + i % cols * (w + gap), y + i / cols * (64 + gap), w, 64);
        int rows = (extras.Count + cols - 1) / cols;
        Fit(extrasCard, y + rows * (64 + gap) - gap);
    }

    // ───────────── Layout ─────────────

    /// <summary>Makes a card only as tall as what's on it.</summary>
    private static void Fit(Card c, int bottom)
    {
        int need = bottom + c.Padding.Bottom + 4;
        if (need > 0 && Math.Abs(c.Height - need) > 2)
            c.Height = need;
    }

    protected override void LayoutBody()
    {
        var a = Area;
        int gap = 20, top = a.Y;
        tabs.Visible = hasTab.Count > 1;
        if (tabs.Visible)
        {
            var size = tabs.GetPreferredSize(new Size(a.Width, 0));
            tabs.AutoSize = false;
            tabs.SetBounds(a.X, a.Y, Math.Min(a.Width, size.Width), size.Height);
            top = tabs.Bottom + 16;
        }
        bool more = moreCard.Visible, pics = picCard.Visible;
        int right = more || pics ? Math.Min(400, a.Width * 34 / 100) : 0;
        int left = Math.Min(680, a.Width - (right > 0 ? right + gap : 0));
        card.SetBounds(a.X, top, left, card.Height > 100 ? card.Height : 470);
        int ry = top;
        if (more)
        {
            moreCard.SetBounds(card.Right + gap, ry, right, moreCard.Height > 100 ? moreCard.Height : 220);
            ry = moreCard.Bottom + gap;
        }
        if (pics)
            picCard.SetBounds(card.Right + gap, ry, right, picCard.Height > 100 ? picCard.Height : 330);
        badgeCard.SetBounds(a.X, top, Math.Min(900, a.Width), badgeCard.Height > 100 ? badgeCard.Height : 400);
        pointsCard.SetBounds(a.X, top, Math.Min(680, a.Width), pointsCard.Height > 100 ? pointsCard.Height : 300);
        extrasCard.SetBounds(a.X, top, Math.Min(1000, a.Width), extrasCard.Height > 100 ? extrasCard.Height : 400);
    }

    private void LoadPhoto()
    {
        newPhoto = newIcon = null;
        photoSize = iconSize = null;
        if (SAV is SAV9SV sv)
        {
            photoSize = SVPictures.SizeOf(sv, SVPictures.Photo);
            iconSize = SVPictures.SizeOf(sv, SVPictures.Icon);
            photoView.Image = photoSize is { } ps ? SVPictures.Decode(SVPictures.Read(sv, SVPictures.Photo), ps) : null;
            iconView.Image = iconSize is { } isz ? SVPictures.Decode(SVPictures.Read(sv, SVPictures.Icon), isz) : null;
        }
        bool on = PhotoOn;
        photoCap.Visible = photoView.Visible = photoPick.Visible = photoBack.Visible = on && photoSize is not null;
        iconCap.Visible = iconView.Visible = iconPick.Visible = iconBack.Visible = on && iconSize is not null;
        picCard.PerformLayout();
    }

    private void PickPicture(SVPictures.Kind kind)
    {
        using var ofd = new OpenFileDialog { Title = $"Pick a picture for your {kind.Name}", Filter = SVPictures.Filter };
        if (ofd.ShowDialog(FindForm()) == DialogResult.OK)
            UsePicture(kind, ofd.FileName);
    }

    private void UsePicture(SVPictures.Kind kind, string file)
    {
        var size = kind == SVPictures.Photo ? photoSize : iconSize;
        if (size is not { } sz)
            return;
        byte[] data;
        try { data = SVPictures.FromFile(file, sz); }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            Shell.Say("That file isn't a picture PKHeX can read. Try a PNG or JPG.", "Trainer");
            return;
        }
        catch (Exception ex)
        {
            Shell.Say("Couldn't use that picture: " + ex.Message, "Trainer");
            return;
        }
        SetPending(kind, data, sz);
    }

    private void FirstPicture(SVPictures.Kind kind)
    {
        var size = kind == SVPictures.Photo ? photoSize : iconSize;
        if (size is not { } sz || SAV is not SAV9SV sv || SVPictures.Read(sv, kind, initial: true) is not { } first || first.Length != sz.Width * sz.Height / 2)
            return;
        SetPending(kind, first, sz);
    }

    private void SetPending(SVPictures.Kind kind, byte[] data, Size size)
    {
        var view = kind == SVPictures.Photo ? photoView : iconView;
        if (kind == SVPictures.Photo)
            newPhoto = data;
        else
            newIcon = data;
        view.Image = SVPictures.Decode(data, size); // exactly what the game will show
        view.Pulse();
        UpdateButtons();
    }

    private void LayoutPictures()
    {
        var r = picCard.Inner;
        photoNote.MaximumSize = new Size(r.Width, 0);
        photoNote.Location = new Point(r.X, r.Y);
        int top = photoNote.Bottom + 12, x = r.X, bottom = top;
        int frameH = 112;
        int need = 0;
        foreach (var sz in new[] { photoSize, iconSize })
            if (sz is { } z)
                need += (int)Math.Round(frameH * (double)z.Width / z.Height) + 16;
        if (need - 16 > r.Width && need > 0)
            frameH = (int)(frameH * (double)(r.Width - 16) / (need - 16));
        void Column(Label cap, TrainerPhotoView view, Pill pick, Pill back, Size? size)
        {
            if (!view.Visible || size is not { } sz)
                return;
            int w = (int)Math.Round(frameH * (double)sz.Width / sz.Height);
            cap.Location = new Point(x, top);
            view.SetBounds(x, cap.Bottom + 4, w, frameH);
            pick.SetBounds(x, view.Bottom + 8, w, 34);
            back.SetBounds(x, pick.Bottom + 6, w, 34);
            x += w + 16;
            bottom = Math.Max(bottom, back.Bottom);
        }
        Column(photoCap, photoView, photoPick, photoBack, photoSize);
        Column(iconCap, iconView, iconPick, iconBack, iconSize);
        Fit(picCard, bottom);
    }

    private void LayoutCard()
    {
        var r = card.Inner;
        int y = r.Y, gap = 12;
        if (name.Visible)
        {
            int nw = boy.Visible ? r.Width - boy.Width - girl.Width - 2 * gap : r.Width;
            name.SetBounds(r.X, y, nw, 58);
        }
        if (boy.Visible)
        {
            girl.Location = new Point(r.Right - girl.Width, y + 7);
            boy.Location = new Point(girl.Left - gap - boy.Width, y + 7);
        }
        if (name.Visible || boy.Visible)
            y += 58 + 16;
        int half = (r.Width - gap) / 2;
        if (tid.Visible)
        {
            tid.SetBounds(r.X, y, sid.Visible ? half : r.Width, 58);
            sid.SetBounds(r.X + half + gap, y, r.Width - half - gap, 58);
            y += 58 + 6;
            idNote.MaximumSize = new Size(r.Width, 0);
            idNote.Location = new Point(r.X + 4, y);
            y = idNote.Bottom + 16;
        }
        if (money.Visible)
        {
            money.SetBounds(r.X, y, half, 58);
            y += 58 + 16;
        }
        if (hours.Visible)
        {
            int third = (r.Width - 2 * gap) / 3;
            hours.SetBounds(r.X, y, third, 58);
            minutes.SetBounds(r.X + third + gap, y, third, 58);
            seconds.SetBounds(r.X + 2 * (third + gap), y, r.Width - 2 * (third + gap), 58);
            y += 58 + 16;
        }
        note.MaximumSize = new Size(r.Width, 0);
        note.Location = new Point(r.X + 4, y);
        Fit(card, note.Visible ? note.Bottom : y - 16);
    }
}
