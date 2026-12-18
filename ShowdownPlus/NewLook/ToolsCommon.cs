using PKHeX.Core;

namespace ShowdownPlus.NewLook;

// The editors most games share: the Pokédex, story progress, and box names and wallpapers.
internal static partial class Tools
{
    private static ToolDef? Common(string id, SaveFile sav) => id switch
    {
        "B_OpenPokedex" when Dex.For(sav) is not null => new ToolDef
        {
            Id = id,
            Title = "Pokédex",
            Help = "Which Pokémon you've seen and caught. Pick one to change it, or fill in the whole Pokédex at once.",
            Build = w => Dex.Build(w),
        },
        "B_OpenEventFlags" when sav is IEventFlagProvider37 or IEventFlag37 or SAV2 => new ToolDef
        {
            Id = id,
            Title = "Story progress",
            Help = "Things that happened in your story: gifts, special Pokémon, trainers and places. Changing these can skip or replay parts of the game, so change only what you're sure about.",
            Build = Story,
        },
        "B_OpenBoxLayout" when sav is IBoxDetailNameRead or IBoxDetailWallpaper => new ToolDef
        {
            Id = id,
            Title = "Box names and pictures",
            Help = "Rename your boxes and pick the picture behind each one.",
            Build = Boxes,
        },
        _ => null,
    };

    // ---------- Pokédex ----------

    /// <summary>How one game's Pokédex is read and changed.</summary>
    private sealed class Dex
    {
        public required Func<ushort, int> Get;          // 0 not seen, 1 seen, 2 caught
        public required Action<ushort, int> Set;
        public bool HasSeen = true;                     // can a Pokémon be "seen" without being caught?
        public required Action CatchAll;
        public Action? CatchAllShiny;
        public required Action SeeAll;
        public required Action Clear;
        public required Func<ushort, bool> InGame;

        private static int State(SaveFile s, ushort sp) => s.GetCaught(sp) ? 2 : s.GetSeen(sp) ? 1 : 0;

        private static Func<ushort, bool> Present(SaveFile s) => sp =>
        {
            if (sp == 0 || sp > s.MaxSpeciesID)
                return false;
            if (s.Generation < 8)
                return true;
            try { return s.Personal.IsPresentInGame(sp, 0); }
            catch { return true; }
        };

        /// <summary>The Pokédex of the save s (the working copy), or null when the new look can't edit it.</summary>
        public static Dex? For(SaveFile s)
        {
            var inGame = Present(s);
            void Loop(Action<ushort> a)
            {
                for (ushort sp = 1; sp <= s.MaxSpeciesID; sp++)
                    if (inGame(sp))
                        a(sp);
            }
            switch (s)
            {
                case SAV1 or SAV2 or SAV3:
                    return new Dex
                    {
                        Get = sp => State(s, sp),
                        Set = (sp, v) => { s.SetSeen(sp, v >= 1); s.SetCaught(sp, v == 2); },
                        CatchAll = () => Loop(sp => { s.SetSeen(sp, true); s.SetCaught(sp, true); }),
                        SeeAll = () => Loop(sp => s.SetSeen(sp, true)),
                        Clear = () => Loop(sp => { s.SetCaught(sp, false); s.SetSeen(sp, false); }),
                        InGame = inGame,
                    };
                case SAV4 s4:
                {
                    var z = s4.Dex;
                    return new Dex
                    {
                        Get = sp => State(s, sp),
                        Set = (sp, v) =>
                        {
                            if (v == 2) { z.SetDexEntryAll(sp, false); return; }
                            z.ClearDexEntryAll(sp);
                            if (v == 1) z.SetSeen(sp, true);
                        },
                        CatchAll = () => z.CompleteDex(false),
                        CatchAllShiny = () => z.CompleteDex(true),
                        SeeAll = () => z.SeenAll(false),
                        Clear = () => { z.CaughtNone(); z.SeenNone(); },
                        InGame = inGame,
                    };
                }
                case SAV5 s5:
                    return Gen56(s, s5.Zukan.GiveAll, sp => { s5.Zukan.SetCaught(sp, false); s5.Zukan.ClearSeen(sp); s5.Zukan.ClearDisplayed(sp); },
                        s5.Zukan.SetCaught, s5.Zukan.SeenAll, s5.Zukan.CaughtAll, s5.Zukan.SeenNone, s5.Zukan.CaughtNone, inGame);
                case SAV6XY or SAV6AO:
                {
                    Zukan6 z = s is SAV6XY xy ? xy.Zukan : ((SAV6AO)s).Zukan;
                    return Gen56(s, z.GiveAll, sp => { z.SetCaught(sp, false); z.ClearSeen(sp); z.ClearDisplayed(sp); },
                        z.SetCaught, z.SeenAll, z.CaughtAll, z.SeenNone, z.CaughtNone, inGame);
                }
                case SAV7 s7:
                    return Family(s, s7.Zukan, inGame, seen: sp => s7.Zukan.SetSeen(sp, true));
                case SAV7b s7b:
                    return Family(s, s7b.Zukan, inGame, seen: sp => s7b.Zukan.SetSeen(sp, true));
                case SAV8SWSH swsh:
                    return Family(s, swsh.Zukan, inGame);
                case SAV8BS bs:
                    return Family(s, bs.Zukan, inGame, seen: sp => bs.Zukan.SetState(sp, ZukanState8b.Seen));
                case SAV9SV sv:
                    return Family(s, sv.Zukan, inGame);
                case SAV9ZA za:
                    return Family(s, za.Zukan, inGame);
                default:
                    return null;
            }
        }

        private static Dex Gen56(SaveFile s, Action<ushort, bool, bool, LanguageID, bool> giveAll, Action<ushort> clear, Action<ushort, bool> setCaught,
            Action<bool> seenAll, Action<LanguageID, bool> caughtAll, Action seenNone, Action caughtNone, Func<ushort, bool> inGame)
        {
            var lang = (LanguageID)s.Language;
            return new Dex
            {
                Get = sp => State(s, sp),
                Set = (sp, v) =>
                {
                    if (v == 0) { clear(sp); return; }
                    giveAll(sp, true, false, lang, false);
                    if (v == 1) setCaught(sp, false);
                },
                CatchAll = () => { seenAll(false); caughtAll(lang, false); },
                CatchAllShiny = () => { seenAll(true); caughtAll(lang, false); },
                SeeAll = () => seenAll(false),
                Clear = () => { caughtNone(); seenNone(); },
                InGame = inGame,
            };
        }

        /// <summary>The newer games, which all share PKHeX's ZukanBase (one entry at a time, or all at once).</summary>
        private static Dex Family(SaveFile s, dynamic z, Func<ushort, bool> inGame, Action<ushort>? seen = null) => new()
        {
            Get = sp => State(s, sp),
            Set = (sp, v) =>
            {
                if (v == 2) { z.SetDexEntryAll(sp, false); return; }
                z.ClearDexEntryAll(sp);
                if (v == 1) seen?.Invoke(sp);
            },
            HasSeen = seen is not null,
            CatchAll = () => z.CompleteDex(false),
            CatchAllShiny = () => z.CompleteDex(true),
            SeeAll = () => z.SeenAll(false),
            Clear = () => { z.CaughtNone(); z.SeenNone(); },
            InGame = inGame,
        };

        private static readonly string[] Words = ["Not seen", "Seen", "Caught"];

        public static List<Part> Build(SaveFile w)
        {
            var dex = For(w)!;
            var entries = new List<Entry>();
            string[] options = dex.HasSeen ? ["Not seen yet", "Seen", "Caught"] : ["Not caught", "Caught"];
            for (ushort sp = 1; sp <= w.MaxSpeciesID; sp++)
            {
                if (!dex.InGame(sp))
                    continue;
                ushort s = sp;
                entries.Add(new Entry
                {
                    Name = SpeciesName(s),
                    Sub = $"No. {s:000}",
                    Search = s.ToString(),
                    Icon = Mon(w, s),
                    Right = () => Words[Math.Clamp(dex.Get(s), 0, 2)],
                    Fields =
                    [
                        Field.Pick("In your Pokédex", () => dex.HasSeen ? dex.Get(s) : dex.Get(s) == 2 ? 1 : 0,
                            v => dex.Set(s, dex.HasSeen ? v : v == 1 ? 2 : 0), options,
                            dex.HasSeen ? null : "This game counts a Pokémon once it's caught."),
                    ],
                });
            }
            string Count()
            {
                int seen = 0, caught = 0;
                foreach (var e in entries)
                {
                    var v = dex.Get(ushort.Parse(e.Search!));
                    if (v >= 1) seen++;
                    if (v == 2) caught++;
                }
                return $"Seen {seen:N0}, caught {caught:N0} of {entries.Count:N0}.";
            }
            var bulk = new List<Act>
            {
                Do("Catch them all", "Every Pokémon seen and caught", () => { dex.CatchAll(); return Count(); }, repeat: true),
                Do("See them all", "Every Pokémon seen (caught ones stay caught)", () => { dex.SeeAll(); return Count(); }, repeat: true),
                Do("Empty it", "Back to an empty Pokédex", () => { dex.Clear(); return Count(); },
                    "Empty the whole Pokédex? Every Pokémon goes back to not seen.", repeat: true),
            };
            if (dex.CatchAllShiny is { } shiny)
                bulk.Insert(1, Do("Catch them all, shiny too", "Also fills in the shiny pictures", () => { shiny(); return Count(); }, repeat: true));
            return [new ListPart("Pokémon", entries, bulk, "Find a Pokémon")];
        }
    }

    // ---------- Story progress ----------

    private static readonly Dictionary<NamedEventType, string> StoryGroups = new()
    {
        [NamedEventType.StoryProgress] = "Story",
        [NamedEventType.GiftAvailable] = "Gifts you can get",
        [NamedEventType.EventEncounter] = "Special Pokémon",
        [NamedEventType.Rebattle] = "Battles you can do again",
        [NamedEventType.TrainerToggle] = "Trainers",
        [NamedEventType.HiddenItem] = "Hidden items",
        [NamedEventType.FlyToggle] = "Places you can fly to",
        [NamedEventType.UsefulFeature] = "Handy features",
        [NamedEventType.Achievement] = "Achievements",
        [NamedEventType.Statistic] = "Records",
        [NamedEventType.Misc] = "Other",
        [NamedEventType.None] = "Other",
    };

    private static string StoryGroup(NamedEventType t) => StoryGroups.TryGetValue(t, out var g) ? g : "Other";

    private static int StoryOrder(NamedEventType t) => t switch
    {
        NamedEventType.StoryProgress => 0,
        NamedEventType.GiftAvailable => 1,
        NamedEventType.EventEncounter => 2,
        NamedEventType.Rebattle => 3,
        NamedEventType.FlyToggle => 4,
        NamedEventType.UsefulFeature => 5,
        NamedEventType.Achievement => 6,
        NamedEventType.TrainerToggle => 7,
        NamedEventType.HiddenItem => 8,
        NamedEventType.Statistic => 9,
        _ => 10,
    };

    private static List<Part> Story(SaveFile w)
    {
        EventLabelCollection labels;
        Func<int, bool> getFlag;
        Action<int, bool> setFlag;
        Func<int, long> getWork;
        Action<int, long> setWork;
        int flagCount, workCount;
        long workMax;
        if (w is SAV2 s2)
        {
            labels = new EventWorkspace<SAV2, byte>(s2, s2.Version).Labels;
            getFlag = s2.GetEventFlag;
            setFlag = s2.SetEventFlag;
            getWork = i => s2.GetWork(i);
            setWork = (i, v) => s2.SetWork(i, (byte)v);
            flagCount = s2.EventFlagCount;
            workCount = s2.EventWorkCount;
            workMax = byte.MaxValue;
        }
        else
        {
            var e = w is IEventFlagProvider37 p ? p.EventWork : (IEventFlag37)w;
            labels = new EventWorkspace<IEventFlag37, ushort>(e, w.Version).Labels;
            getFlag = e.GetEventFlag;
            setFlag = e.SetEventFlag;
            getWork = i => e.GetWork(i);
            setWork = (i, v) => e.SetWork(i, (ushort)v);
            flagCount = e.EventFlagCount;
            workCount = e.EventWorkCount;
            workMax = ushort.MaxValue;
        }

        var flags = labels.Flag.Where(f => f.Index >= 0 && f.Index < flagCount && !string.IsNullOrWhiteSpace(f.Name))
            .OrderBy(f => StoryOrder(f.Type)).ThenBy(f => f.Index)
            .Select(f =>
            {
                int i = f.Index;
                return Toggle(f.Name, () => getFlag(i), v => setFlag(i, v), group: StoryGroup(f.Type));
            }).ToList();

        var values = labels.Work.Where(f => f.Index >= 0 && f.Index < workCount && !string.IsNullOrWhiteSpace(f.Name))
            .OrderBy(f => StoryOrder(f.Type)).ThenBy(f => f.Index)
            .Select(f =>
            {
                int i = f.Index;
                var known = f.PredefinedValues.Where(c => !c.IsCustom).ToList();
                var entry = new Entry { Name = f.Name, Group = StoryGroup(f.Type) };
                if (known.Count > 0)
                {
                    entry.Fields.Add(Field.Pick("Where it's up to", () => known.FindIndex(c => c.Value == getWork(i)),
                        k => setWork(i, known[k].Value), known.Select(c => c.Name).ToList()));
                    entry.Right = () => known.Find(c => c.Value == getWork(i))?.Name ?? getWork(i).ToString();
                }
                entry.Fields.Add(Field.Number("Number", () => getWork(i), v => setWork(i, v), workMax,
                    known.Count > 0 ? "The same thing as a number, for values the list doesn't have." : null));
                return entry;
            }).ToList();

        var parts = new List<Part>();
        if (flags.Count > 0)
        {
            var bulk = new List<Act>();
            if (labels.Flag.Any(f => f.Type == NamedEventType.HiddenItem))
                bulk.Add(Do("Put hidden items back", "Hidden items come back so you can pick them up again",
                    () => Hidden(false), "Put every hidden item back for you to find again?", repeat: true));
            parts.Add(new ListPart("Things that happened", flags, bulk, "Find something in your story"));
        }
        if (values.Count > 0)
            parts.Add(new ListPart("Progress numbers", values, search: "Find a progress number"));
        return parts;

        string Hidden(bool on)
        {
            int n = 0;
            foreach (var f in labels.Flag.Where(f => f.Type == NamedEventType.HiddenItem && f.Index < flagCount))
            {
                setFlag(f.Index, on);
                n++;
            }
            return $"{n:N0} hidden items are back.";
        }
    }

    // ---------- Box names and wallpapers ----------

    private static int BoxNameLength(SaveFile s) => s.Generation switch
    {
        2 when s is SAV2 { Japanese: false, Korean: false } => 8 * 2,
        3 when s is SAV3RSBox => 8 + SAV3RSBox.BoxNamePrefix,
        6 or 7 => 14,
        >= 8 => 16,
        _ => 8,
    };

    private static IReadOnlyList<string>? Wallpapers(SaveFile s)
    {
        if (s is not IBoxDetailWallpaper)
            return null;
        var names = S.wallpapernames;
        static string[] Numbered(int n) => Enumerable.Range(1, n).Select(i => $"Picture {i}").ToArray();
        return s.Generation switch
        {
            3 when s is SAV3 or SAV3RSBox => Names(names, 0, 16),
            4 or 5 or 6 => Names(names, 0, 24),
            7 => Names(names, 0, 16),
            8 when s is SAV8BS => Names(names, 0, 32),
            8 => Numbered(19),
            9 => Numbered(20),
            _ => null,
        };
    }

    private static List<Part> Boxes(SaveFile w)
    {
        var read = w as IBoxDetailNameRead;
        var names = w as IBoxDetailName;
        var walls = Wallpapers(w);
        var wp = w as IBoxDetailWallpaper;
        var entries = new List<Entry>();
        for (int i = 0; i < w.BoxCount; i++)
        {
            int box = i;
            string Name() { try { return read?.GetBoxName(box) is { Length: > 0 } n ? n : $"Box {box + 1}"; } catch { return $"Box {box + 1}"; } }
            var e = new Entry { Name = $"Box {box + 1}", Sub = Name() };
            if (names is not null)
                e.Fields.Add(Field.Text("Box name", () => read!.GetBoxName(box), v => { names.SetBoxName(box, v); e.Sub = Name(); }, BoxNameLength(w)));
            else if (read is not null)
                e.Fields.Add(Field.Info("Box name", Name, "This game doesn't let the name change."));
            if (walls is not null && wp is not null)
                e.Fields.Add(Field.Pick("Picture", () => Math.Clamp(wp.GetBoxWallpaper(box), 0, walls.Count - 1), v => wp.SetBoxWallpaper(box, v), walls));
            e.Right = () => walls is not null && wp is not null ? walls[Math.Clamp(wp.GetBoxWallpaper(box), 0, walls.Count - 1)] : "";
            entries.Add(e);
        }
        var bulk = new List<Act>();
        if (names is not null)
            bulk.Add(Do("Number them", "Names every box Box 1, Box 2…", () =>
            {
                for (int i = 0; i < w.BoxCount; i++)
                {
                    names.SetBoxName(i, $"Box {i + 1}");
                    entries[i].Sub = $"Box {i + 1}";
                }
                return "Every box is named by its number.";
            }, "Rename every box to Box 1, Box 2 and so on?", repeat: true));
        return [new ListPart("Boxes", entries, bulk, "Find a box")];
    }
}
