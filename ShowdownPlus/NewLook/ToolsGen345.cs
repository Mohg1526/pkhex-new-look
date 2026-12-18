using PKHeX.Core;
using static System.Buffers.Binary.BinaryPrimitives;

namespace ShowdownPlus.NewLook;

// The new-look pages for PKHeX's Gen 2 to Gen 5 editors (Crystal, Ruby/Sapphire/Emerald, FireRed/LeafGreen,
// Diamond/Pearl/Platinum, HeartGold/SoulSilver, Battle Revolution, Black/White and Black 2/White 2).
// Each one reads and writes the working copy it's given; the kit saves it (or throws it away) for us.
internal static partial class Tools
{
    private static ToolDef? Gen345(string id, SaveFile sav) => (id, sav) switch
    {
        ("B_OpenMiscEditor", SAV2 { Version: GameVersion.C }) => Misc2(),
        ("B_OpenMiscEditor", SAV3) => Misc3(),
        ("B_OpenMiscEditor", SAV4) => Misc4(),
        ("B_OpenMiscEditor", SAV5) => Misc5(),
        ("B_OpenRTCEditor", SAV2) => Clock2(),
        ("B_OpenRTCEditor", SAV3 { SmallBlock: ISaveBlock3SmallHoenn }) => Clock3(),
        ("B_Roamer", SAV3) => Roamer3Page(),
        ("B_OpenHoneyTreeEditor", SAV4Sinnoh) => HoneyTrees(),
        ("B_OpenUGSEditor", SAV4Sinnoh) => Underground(),
        ("B_OpenGeonetEditor", SAV4) => Geonet(),
        ("B_OpenUnityTowerEditor", SAV5) => UnityTower(),
        ("B_OpenChatterEditor", SAV4 or SAV5) => Chatter(),
        ("B_OpenApricorn", SAV4HGSS) => Apricorns(),
        ("B_OpenPokeathlon", SAV4HGSS) => Pokeathlon(),
        ("B_OpenGear", SAV4BR) => Gear(),
        ("B_OpenBattlePass", SAV4BR) => BattlePasses(),
        ("B_OpenMedalsEditor", SAV5B2W2) => Medals5(),
        ("B_OpenJoinAvenueEditor", SAV5B2W2) => JoinAvenue(),
        ("B_OpenGlobalLink", SAV5) => GlobalLink(),
        _ => null, // B_DLC: only pictures, sounds and files to bring in or out, so PKHeX's window stays.
    };

    /// <summary>For a getter this save doesn't have: the kit hides the field.</summary>
    private static T NotHere<T>() => throw new NotSupportedException("This save doesn't have that.");

    private static string Lang => GameInfo.CurrentLanguage;

    /// <summary>A list from PKHeX's text files (empty if it can't be found).</summary>
    private static string[] TextList(string file)
    {
        try { return Util.GetStringList(file, Lang); }
        catch { return []; }
    }

    private static string At(IReadOnlyList<string> list, int i, string fallback) =>
        i >= 0 && i < list.Count && !string.IsNullOrWhiteSpace(list[i]) ? list[i] : fallback;

    private static List<Act> UnlockLock(List<Entry> entries, string all = "Unlock all", string none = "Lock all") =>
    [
        Do(all, "", () => { SetAll(entries, true); return null; }),
        Do(none, "", () => { SetAll(entries, false); return null; }),
    ];

    private static void SetAll(List<Entry> entries, bool on)
    {
        foreach (var e in entries)
            foreach (var f in e.Fields.Where(f => f.Kind == FieldKind.Toggle))
                f.SetOn!(on);
    }

    // ───────────────────────────── Gen 2 ─────────────────────────────

    private static ToolDef Misc2() => new()
    {
        Id = "B_OpenMiscEditor",
        Title = "Other game details",
        Help = "Extra things in Pokémon Crystal",
        Build = w =>
        {
            var s = (SAV2)w;
            return
            [
                new FieldsPart("GS Ball",
                [
                    Field.Info("GS Ball event", () => s.IsEnabledGSBallMobileEvent ? "On" : "Off",
                        "When it's on, a lady at the Goldenrod City Pokémon Center gives you the GS Ball after you beat the Elite Four."),
                ],
                [
                    Do("Turn on the GS Ball event", "Get the GS Ball and meet Celebi in Ilex Forest", () =>
                    {
                        if (s.IsEnabledGSBallMobileEvent)
                            return "It was already on.";
                        s.EnableGSBallMobileEvent();
                        return "The GS Ball event is on.";
                    }),
                ], "The GS Ball leads to Celebi. In most copies of Crystal you can only get it with this event."),
            ];
        },
    };

    private static ToolDef Clock2() => new()
    {
        Id = "B_OpenRTCEditor",
        Title = "Game clock",
        Help = "The clock that day, night and events run on",
        Build = w =>
        {
            var s = (SAV2)w;
            return
            [
                new FieldsPart("Clock",
                [
                    Field.Info("Clock password", () => s.Japanese ? NotHere<string>() : s.ResetKey.ToString("00000"),
                        "To set the clock in the game yourself: on the title screen, hold Down + Select + B, then type this password."),
                ],
                [
                    Do("Reset the clock", "Next time you play, the game asks you to set the time again", () =>
                    {
                        s.ResetRTC();
                        return "The game will ask for the time when you next play.";
                    }),
                ], "Is the time wrong in your game? Reset it here and set it again when you play."),
            ];
        },
    };

    // ───────────────────────────── Gen 3 ─────────────────────────────

    private static ToolDef Clock3() => new()
    {
        Id = "B_OpenRTCEditor",
        Title = "Game clock",
        Help = "The clock that berries and tides run on",
        Build = w =>
        {
            var h = (ISaveBlock3SmallHoenn)((SAV3)w).SmallBlock;
            void Change(bool elapsed, Action<RTC3> change)
            {
                var c = elapsed ? h.ClockElapsed : h.ClockInitial;
                change(c);
                if (elapsed)
                    h.ClockElapsed = c;
                else
                    h.ClockInitial = c;
            }
            return
            [
                new FieldsPart("Clock",
                [
                    Field.Number("Days the clock has run", () => h.ClockElapsed.Day, v => Change(true, c => c.Day = (ushort)v), ushort.MaxValue),
                    Field.Number("Hours", () => h.ClockElapsed.Hour, v => Change(true, c => c.Hour = (byte)v), 23),
                    Field.Number("Minutes", () => h.ClockElapsed.Minute, v => Change(true, c => c.Minute = (byte)v), 59),
                    Field.Info("Clock started at", () => { var c = h.ClockInitial; return $"Day {c.Day:N0}, {c.Hour:00}:{c.Minute:00}"; }),
                ],
                [
                    Do("Reset the clock", "Sets every part of the clock back to zero", () =>
                    {
                        Change(false, c => c.Day = c.Hour = c.Minute = c.Second = 0);
                        Change(true, c => c.Day = c.Hour = c.Minute = c.Second = 0);
                        return "The clock is back to zero.";
                    }),
                    Do("Fix berries that stopped growing", "Berries stop growing after a year. This moves the clock past that", () =>
                    {
                        Change(true, c => c.Day = Math.Max(2 * 366 + 2, c.Day));
                        return "Berries will grow again.";
                    }),
                ]),
            ];
        },
    };

    private static ToolDef Roamer3Page() => new()
    {
        Id = "B_Roamer",
        Title = "Roaming Pokémon",
        Help = "The legendary Pokémon that runs around the region",
        Build = w =>
        {
            var s = (SAV3)w;
            var r = new Roamer3(s.LargeBlock.RoamerData, s is not SAV3E);
            List<ushort> kinds = s is SAV3FRLG ? [243, 244, 245] : [380, 381];
            try
            {
                if (r.Species != 0 && !kinds.Contains(r.Species))
                    kinds.Add(r.Species);
            }
            catch { }
            var names = kinds.Select(k => SpeciesName(k)).ToList();
            string[] stat = ["HP", "Attack", "Defense", "Speed", "Sp. Atk", "Sp. Def"];
            int[] IVs() => [r.IV_HP, r.IV_ATK, r.IV_DEF, r.IV_SPE, r.IV_SPA, r.IV_SPD];
            void SetIV(int k, int v)
            {
                var all = IVs();
                all[k] = v;
                r.SetIVs(all);
            }
            return
            [
                new FieldsPart("Roaming Pokémon",
                [
                    Field.Pick("Which Pokémon", () => kinds.IndexOf(r.Species), i => r.Species = kinds[i], names),
                    Field.Toggle("Roaming now", () => r.IsActive, v => r.IsActive = v, "Roaming", "Not roaming",
                        "When it's roaming, you can find it in the tall grass."),
                    Field.Number("Level", () => r.CurrentLevel, v => r.CurrentLevel = (byte)v, 100),
                    Field.Number("HP left", () => r.HP_Current, v => r.HP_Current = (ushort)v, 999),
                    Field.Info("Shiny", () => Roamer3.IsShiny(r.PID, s) ? "Yes, it's shiny!" : "No"),
                ]),
                new FieldsPart("Hidden strengths",
                    [.. Enumerable.Range(0, 6).Select(k => Field.Number(stat[k], () => IVs()[k], v => SetIV(k, (int)v), 31))],
                    [Do("Best strengths", "Sets every hidden strength to 31", () => { r.SetIVs([31, 31, 31, 31, 31, 31]); return null; })],
                    "Each one goes from 0 to 31. 31 is the best."),
            ];
        },
    };

    private static readonly string[] Facilities3 = ["Battle Tower", "Battle Dome", "Battle Palace", "Battle Arena", "Battle Factory", "Battle Pike", "Battle Pyramid"];
    private static readonly string[] Symbols3 = ["Ability Symbol", "Tactics Symbol", "Spirits Symbol", "Guts Symbol", "Knowledge Symbol", "Luck Symbol", "Brave Symbol"];

    private static ToolDef Misc3() => new()
    {
        Id = "B_OpenMiscEditor",
        Title = "Other game details",
        Help = "Coins, records, mini-games and odds and ends",
        Build = w =>
        {
            var s = (SAV3)w;
            var parts = new List<Part>();

            var main = new List<Field>
            {
                Field.Number("Game Corner coins", () => s.Coin, v => s.Coin = (uint)v, s.MaxCoins),
                Field.Number("Battle Points", () => s is SAV3E e ? e.SmallBlock.BP : NotHere<long>(), v => ((SAV3E)s).SmallBlock.BP = (ushort)v, 9999,
                    "Spend them at the Battle Frontier."),
                Field.Number("Battle Points earned in all", () => s is SAV3E e ? e.SmallBlock.BPEarned : NotHere<long>(), v => ((SAV3E)s).SmallBlock.BPEarned = (ushort)v, ushort.MaxValue),
                Field.Text("Rival's name", () => s is SAV3FRLG f ? f.RivalName : NotHere<string>(), v => { var f = (SAV3FRLG)s; if (f.RivalName != v) f.RivalName = v; }, s.MaxStringLengthTrainer),
            };
            parts.Add(new FieldsPart("Coins and points", main));

            var records = new List<Entry>();
            try
            {
                foreach (var item in Record3.GetItems(s))
                {
                    int k = item.Value;
                    if (k == 1)
                        continue; // Hall of Fame time: hours, minutes and seconds packed together.
                    records.Add(Count(item.Text, () => s.GetRecord(k), v => s.SetRecord(k, (uint)v), 999_999));
                }
            }
            catch { }
            if (records.Count > 0)
                parts.Add(new ListPart("Records", records, search: "Search records"));

            if (s.SmallBlock is ISaveBlock3SmallExpansion j)
            {
                parts.Add(new FieldsPart("Joyful Game Corner",
                [
                    Field.Number("Pokémon Jump: most jumps in a row", () => j.JoyfulJumpInRow, v => j.JoyfulJumpInRow = (ushort)v, 9999),
                    Field.Number("Pokémon Jump: best score", () => j.JoyfulJumpScore, v => j.JoyfulJumpScore = (uint)v, 99990),
                    Field.Number("Pokémon Jump: all 5 jumped together", () => j.JoyfulJump5InRow, v => j.JoyfulJump5InRow = (ushort)v, 9999),
                    Field.Number("Pokémon Jump: most players", () => j.JoyfulJumpGamesMaxPlayers, v => j.JoyfulJumpGamesMaxPlayers = (ushort)v, 9999),
                    Field.Number("Dodrio Berry Picking: most berries in a row", () => j.JoyfulBerriesInRow, v => j.JoyfulBerriesInRow = (ushort)v, 9999),
                    Field.Number("Dodrio Berry Picking: best score", () => j.JoyfulBerriesScore, v => j.JoyfulBerriesScore = (uint)v, 99990),
                    Field.Number("Dodrio Berry Picking: all 5 picked together", () => j.JoyfulBerries5InRow, v => j.JoyfulBerries5InRow = (ushort)v, 9999),
                    Field.Number("Berry Powder", () => j.BerryPowder, v => j.BerryPowder = (uint)v, 99999, "Made by crushing berries with friends in the Berry Crusher."),
                ], intro: "Your best results in the wireless mini-games."));
            }

            if (s is SAV3E em)
            {
                (string Name, int Flag)[] places =
                [
                    ("Southern Island", 0x8B3), ("Birth Island", 0x8D5), ("Faraway Island", 0x8D6), ("Navel Rock", 0x8E0), ("Battle Frontier", 0x1D0),
                ];
                var islands = places.Select(p => Toggle(p.Name, () => em.GetEventFlag(p.Flag), v => em.SetEventFlag(p.Flag, v), "The ferry goes there", "Not yet")).ToList();
                var islandActs = new List<Act>
                {
                    Do("Get the event tickets", "", () => GiveTickets(em)),
                    Do("Open all islands", "", () => { SetAll(islands, true); return null; }),
                };
                parts.Add(new ListPart("Islands", islands, islandActs));

                var frontier = new List<Entry>();
                for (int i = 0; i < 7; i++)
                {
                    var f = (BattleFrontierFacility3)i;
                    frontier.Add(new Entry
                    {
                        Name = Facilities3[i],
                        Sub = Symbols3[i],
                        Fields =
                        [
                            Field.Pick("Symbol", () => em.GetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(f)) ? em.GetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(f)) ? 2 : 1 : 0,
                                v =>
                                {
                                    em.SetEventFlag(BattleFrontier3.GetSymbolSilverFlagIndex(f), v >= 1);
                                    em.SetEventFlag(BattleFrontier3.GetSymbolGoldFlagIndex(f), v == 2);
                                }, ["None", "Silver", "Gold"]),
                        ],
                    });
                }
                frontier.Add(Toggle("Frontier Pass", () => em.GetEventFlag(BattleFrontier3.FrontierPassFlagIndex), v => em.SetEventFlag(BattleFrontier3.FrontierPassFlagIndex, v), "Turned on", "Off", "The pass that holds your symbols"));
                var frontierActs = new List<Act>
                {
                    Do("Give all gold symbols", "", () => { foreach (var e in frontier.Take(7)) e.Fields[0].SetPick!(2); return null; }),
                    Do("Take away all symbols", "", () => { foreach (var e in frontier.Take(7)) e.Fields[0].SetPick!(0); return null; }),
                };
                parts.Add(new ListPart("Battle Frontier", frontier, frontierActs));
            }

            if (s.SmallBlock is ISaveBlock3SmallHoenn)
            {
                parts.Add(new ActsPart("Mirage Island",
                [
                    Do("Make Mirage Island appear", "It shows up on Route 130 today", () =>
                    {
                        if (s.PartyCount == 0)
                            throw new InvalidOperationException("You need a Pokémon in your team first.");
                        var pidLow = ReadUInt16LittleEndian(s.LargeBlock.PartyBuffer);
                        s.SetWork(0x24, pidLow);
                        return "Mirage Island will appear. It matches the first Pokémon in your team, so keep it there.";
                    }),
                ], "Mirage Island only appears on days that match a Pokémon in your team."));
            }
            return parts;
        },
    };

    private static readonly ushort[] Tickets3 = [0x109, 0x113, 0x172, 0x173, 0x178]; // S.S. Ticket, Eon, Mystic, Aurora, Old Sea Map

    /// <summary>Adds the missing ferry tickets to the Key Items pocket (like PKHeX's "Get Tickets").</summary>
    private static string GiveTickets(SAV3E s)
    {
        var bag = s.Inventory;
        var p = bag.GetPouch(InventoryType.KeyItems);
        // The Old Sea Map was only given out in Japan.
        var tickets = Tickets3.Where(t => t != 0x178 || s.Japanese || p.HasItem(t)).ToArray();
        var missing = tickets.Where(t => !p.HasItem(t)).ToArray();
        if (missing.Length == 0)
            return "You already have every ticket.";
        int end = p.FindIndexFirstEmptySlot();
        if (end == -1 || end + missing.Length >= p.Items.Length)
            throw new InvalidOperationException("Your Key Items pocket is full. Make some room in the bag first.");
        for (int i = 0; i < missing.Length; i++)
        {
            var item = p.Items[end + i];
            item.Index = missing[i];
            item.Count = 1;
        }
        bag.CopyTo(s);
        return "Added to your Key Items: " + string.Join(", ", missing.Select(m => ItemName(m, s))) + ".";
    }

    // ───────────────────────────── Gen 4 ─────────────────────────────

    private const int FlyFlagStart4 = 2480;
    private static readonly byte[] FlyFlagsSinnoh = [000, 001, 002, 003, 004, 005, 006, 007, 008, 009, 010, 011, 012, 013, 014, 015, 016, 017, 067, 068];
    private static readonly byte[] FlyPlacesSinnoh = [001, 002, 003, 004, 005, 082, 083, 006, 007, 008, 009, 010, 011, 012, 013, 014, 054, 081, 055, 015];
    private static readonly byte[] FlyFlagsHGSS = [000, 001, 002, 003, 004, 005, 006, 007, 008, 009, 010, 011, 012, 013, 014, 015, 016, 017, 018, 019, 020, 021, 022, 027, 030, 033, 035];
    private static readonly byte[] FlyPlacesHGSS = [138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 229, 227, 221, 225];

    private static ToolDef Misc4() => new()
    {
        Id = "B_OpenMiscEditor",
        Title = "Other game details",
        Help = "Places you can fly to, Pokétch apps, seals and more",
        Build = w =>
        {
            var s = (SAV4)w;
            var parts = new List<Part>();

            var main = new List<Field>
            {
                Field.Number("Game Corner coins", () => s.Coin, v => s.Coin = (uint)v, s.MaxCoins),
                Field.Number("Battle Points", () => s.BP, v => s.BP = (int)v, 9999, "Spend them at the Battle Frontier."),
            };
            if (s is SAV4HGSS hg)
            {
                main.Add(Field.Pick("Pokégear map", () => Math.Min(2, (int)hg.MapUnlockState), v => hg.MapUnlockState = (MapUnlockState4)v,
                    ["Johto", "Johto (upgraded)", "Johto and Kanto"]));
            }
            parts.Add(new FieldsPart("Coins and points", main));

            bool sinnoh = s is SAV4Sinnoh;
            var flags = sinnoh ? FlyFlagsSinnoh : FlyFlagsHGSS;
            var places = sinnoh ? FlyPlacesSinnoh : FlyPlacesHGSS;
            var met = SafeList(() => S.Gen4.Met0);
            var fly = new List<Entry>();
            for (int i = 0; i < flags.Length; i++)
            {
                int flag = FlyFlagStart4 + flags[i];
                fly.Add(Toggle(At(met, places[i], $"Place {i + 1}"), () => s.GetEventFlag(flag), v => s.SetEventFlag(flag, v), "Can fly there", "Not yet"));
            }
            parts.Add(new ListPart("Fly", fly, UnlockLock(fly, "Fly anywhere", "Forget all"), "Search places"));

            if (s is SAV4Sinnoh sn)
            {
                var appNames = SafeList(() => S.poketchapps);
                var apps = new List<Entry>();
                for (var a = (PoketchApp)0; a <= PoketchApp.Alarm_Clock; a++)
                {
                    var app = a;
                    apps.Add(Toggle(At(appNames, (int)app, app.ToString().Replace('_', ' ')), () => sn.GetPoketchAppUnlocked(app), v =>
                    {
                        sn.SetPoketchAppUnlocked(app, v);
                        int count = 0;
                        for (var b = (PoketchApp)0; b <= PoketchApp.Alarm_Clock; b++)
                            if (sn.GetPoketchAppUnlocked(b))
                                count++;
                        sn.PoketchUnlockedCount = (byte)count;
                    }, "Unlocked", "Locked"));
                }
                parts.Add(new ListPart("Pokétch apps", apps, UnlockLock(apps), "Search apps"));
            }

            if (s is SAV4HGSS hw)
            {
                var courseNames = SafeList(() => S.walkercourses);
                var courses = new List<Entry>();
                for (int i = 0; i < Math.Min(courseNames.Count, SAV4HGSS.PokewalkerCourseFlagCount); i++)
                {
                    int k = i;
                    courses.Add(Toggle(At(courseNames, k, $"Route {k + 1}"), () =>
                    {
                        Span<bool> c = stackalloc bool[SAV4HGSS.PokewalkerCourseFlagCount];
                        hw.GetPokewalkerCoursesUnlocked(c);
                        return c[k];
                    }, v =>
                    {
                        Span<bool> c = stackalloc bool[SAV4HGSS.PokewalkerCourseFlagCount];
                        hw.GetPokewalkerCoursesUnlocked(c);
                        c[k] = v;
                        hw.SetPokewalkerCoursesUnlocked(c);
                    }, "Unlocked", "Locked"));
                }
                parts.Add(new FieldsPart("Pokéwalker",
                [
                    Field.Number("Watts", () => hw.PokewalkerWatts, v => hw.PokewalkerWatts = (uint)v, 9_999_999, "Use Watts on the Pokéwalker to unlock new routes and play games."),
                    Field.Number("Steps", () => hw.PokewalkerSteps, v => hw.PokewalkerSteps = (uint)v, 9_999_999),
                ]));
                parts.Add(new ListPart("Pokéwalker routes", courses,
                [
                    Do("Unlock all", "", () => { hw.PokewalkerCoursesUnlockAll(); return null; }),
                    Do("Lock all", "", () => { hw.PokewalkerCoursesUnlockNone(); return null; }),
                ], "Search routes"));
            }

            var sealNames = SafeList(() => S.seals);
            var seals = new List<Entry>();
            for (int i = 0; i < (int)Seal4.MAX; i++)
            {
                var seal = (Seal4)i;
                var e = Count(At(sealNames, i, $"Seal {i + 1}"), () => s.GetSealCount(seal), v => s.SetSealCount(seal, (byte)v), SAV4.SealMaxCount);
                if (i >= (int)Seal4.MAXLEGAL)
                    e.Sub = "Never given out in the real game";
                seals.Add(e);
            }
            parts.Add(new ListPart("Seals", seals,
            [
                Do("Give 99 of each", "", () => { for (int i = 0; i < (int)Seal4.MAXLEGAL; i++) s.SetSealCount((Seal4)i, SAV4.SealMaxCount); return null; }),
                Do("Empty", "", () => { for (int i = 0; i < (int)Seal4.MAX; i++) s.SetSealCount((Seal4)i, 0); return null; }),
            ], "Search seals"));

            var accNames = SafeList(() => S.accessories);
            var accessories = new List<Entry>();
            for (int i = 0; i < AccessoryInfo.Count; i++)
            {
                var acc = (Accessory4)i;
                long max = i <= AccessoryInfo.MaxMulti ? AccessoryInfo.AccessoryMaxCount : 1;
                var e = Count(At(accNames, i, $"Accessory {i + 1}"), () => s.GetAccessoryOwnedCount(acc), v => s.SetAccessoryOwnedCount(acc, (byte)v), max);
                if (i > AccessoryInfo.MaxLegal)
                    e.Sub = "Never given out in the real game";
                accessories.Add(e);
            }
            parts.Add(new ListPart("Accessories", accessories,
            [
                Do("Give all", "", () =>
                {
                    for (int i = 0; i <= AccessoryInfo.MaxLegal; i++)
                        s.SetAccessoryOwnedCount((Accessory4)i, i <= AccessoryInfo.MaxMulti ? AccessoryInfo.AccessoryMaxCount : (byte)1);
                    return null;
                }),
                Do("Empty", "", () => { for (int i = 0; i < AccessoryInfo.Count; i++) s.SetAccessoryOwnedCount((Accessory4)i, 0); return null; }),
            ], "Search accessories"));

            var backNames = SafeList(() => S.backdrops);
            var backdrops = new List<Entry>();
            for (int i = 0; i < BackdropInfo.Count; i++)
            {
                var bd = (Backdrop4)i;
                var e = Toggle(At(backNames, i, $"Backdrop {i + 1}"), () => s.GetBackdropUnlocked(bd), v => SetBackdrop(s, bd, v), "Have it", "No");
                if (bd > BackdropInfo.MaxLegal)
                    e.Sub = "Never given out in the real game";
                backdrops.Add(e);
            }
            parts.Add(new ListPart("Backdrops", backdrops,
            [
                Do("Get all", "", () => { for (int i = 0; i <= (int)BackdropInfo.MaxLegal; i++) SetBackdrop(s, (Backdrop4)i, true); return null; }),
                Do("Remove all", "", () => { for (int i = 0; i < BackdropInfo.Count; i++) s.RemoveBackdrop((Backdrop4)i); return null; }),
            ], "Search backdrops"));

            return parts;
        },
    };

    /// <summary>Gives or takes a contest backdrop, keeping the others in order with no gaps.</summary>
    private static void SetBackdrop(SAV4 s, Backdrop4 backdrop, bool have)
    {
        var owned = Enumerable.Range(0, BackdropInfo.Count).Select(i => (Backdrop4)i)
            .Where(s.GetBackdropUnlocked).OrderBy(s.GetBackdropPosition).ToList();
        owned.Remove(backdrop);
        if (have)
            owned.Add(backdrop);
        for (int i = 0; i < BackdropInfo.Count; i++)
            s.RemoveBackdrop((Backdrop4)i);
        for (int i = 0; i < owned.Count; i++)
            s.SetBackdropPosition(owned[i], (byte)i);
    }

    private static IReadOnlyList<string> SafeList(Func<IReadOnlyList<string>> get)
    {
        try { return get() ?? []; }
        catch { return []; }
    }

    private static readonly string[] HoneyTreeNames =
    [
        "Route 205, Floaroma Town side", "Route 205, Eterna City side", "Route 206", "Route 207", "Route 208", "Route 209",
        "Route 210, Solaceon Town side", "Route 210, Celestic Town side", "Route 211", "Route 212, Hearthome City side",
        "Route 212, Pastoria City side", "Route 213", "Route 214", "Route 215", "Route 218", "Route 221", "Route 222",
        "Valley Windworks", "Eterna Forest", "Fuego Ironworks", "Floaroma Meadow",
    ];

    private static ToolDef HoneyTrees() => new()
    {
        Id = "B_OpenHoneyTreeEditor",
        Title = "Honey trees",
        Help = "Spread honey on these trees and Pokémon come to eat it",
        Build = w =>
        {
            var s = (SAV4Sinnoh)w;
            var munchlax = new byte[4];
            try { HoneyTreeUtil.CalculateMunchlaxTrees(s.ID32, munchlax); }
            catch { }

            // Every Pokémon a tree can have: (group, slot) → name.
            var choices = new List<(int Group, int Slot, ushort Species, string Name)> { (0, 0, 0, "Nothing yet") };
            string[] rarity = ["", "often", "sometimes", "rarely"];
            for (int g = 1; g <= 3; g++)
            {
                for (int slot = 0; slot < 6; slot++)
                {
                    ushort sp;
                    try { sp = s.GetHoneyTreeSpecies(g, slot); }
                    catch { continue; }
                    if (sp == 0 || choices.Any(c => c.Group == g && c.Species == sp))
                        continue;
                    choices.Add((g, slot, sp, $"{SpeciesName(sp)} (comes {rarity[g]})"));
                }
            }

            var trees = new List<Entry>();
            for (int i = 0; i < HoneyTreeNames.Length; i++)
            {
                int k = i;
                bool special = munchlax.Contains((byte)k);
                // Munchlax only comes to this save's own special trees (it's illegal anywhere else).
                var mine = choices.Where(c => special || c.Species != (ushort)Species.Munchlax).ToList();
                ushort Now() => s.GetHoneyTreeSpecies(s.GetHoneyTree(k).Group, s.GetHoneyTree(k).Slot);
                void Edit(Action<HoneyTreeValue> change)
                {
                    var t = s.GetHoneyTree(k);
                    change(t);
                    s.SetHoneyTree(t, k);
                }
                trees.Add(new Entry
                {
                    Name = HoneyTreeNames[k],
                    Sub = special ? "Munchlax can come to this tree" : null,
                    Icon = () => Mon(s, Now())(),
                    Right = () => Now() is var sp && sp != 0 ? SpeciesName(sp) : "Empty",
                    Fields =
                    [
                        Field.Pick("Pokémon in the tree", () =>
                        {
                            var t = s.GetHoneyTree(k);
                            int at = mine.FindIndex(c => c.Group == t.Group && c.Slot == t.Slot);
                            return at >= 0 ? at : mine.FindIndex(c => c.Group == t.Group && c.Species == Now());
                        }, v => Edit(t => { t.Group = mine[v].Group; t.Slot = mine[v].Slot; }), mine.Select(c => c.Name).ToList()),
                        Field.Number("Minutes left", () => s.GetHoneyTree(k).Time, v => Edit(t => t.Time = (uint)v), 1440,
                            "The Pokémon is there when this is 1,080 or less, and leaves at 0."),
                        Field.Number("How much it shakes", () => s.GetHoneyTree(k).Shake, v => Edit(t => t.Shake = (int)v), 3),
                    ],
                    Actions = [Do("Make it ready to catch", "The Pokémon will be waiting in the tree", () => { Edit(t => t.Time = 1080); return null; }, repeat: true)],
                });
            }
            return
            [
                new ListPart("Trees", trees,
                [
                    Do("Make all ready to catch", "", () =>
                    {
                        for (int i = 0; i < HoneyTreeNames.Length; i++)
                        {
                            var t = s.GetHoneyTree(i);
                            t.Time = 1080;
                            s.SetHoneyTree(t, i);
                        }
                        return null;
                    }, repeat: true),
                ], "Search trees"),
            ];
        },
    };

    private static ToolDef Underground() => new()
    {
        Id = "B_OpenUGSEditor",
        Title = "Underground",
        Help = "Your records from the Sinnoh Underground",
        Build = w =>
        {
            var s = (SAV4Sinnoh)w;
            const uint max = SAV4Sinnoh.UG_MAX;
            return
            [
                new FieldsPart("Records",
                [
                    Field.Number("People you met", () => s.UG_PeopleMet, v => s.UG_PeopleMet = (uint)v, max),
                    Field.Number("Gifts you gave", () => s.UG_GiftsGiven, v => s.UG_GiftsGiven = (uint)v, max),
                    Field.Number("Gifts you got", () => s.UG_GiftsReceived, v => s.UG_GiftsReceived = (uint)v, max),
                    Field.Number("Spheres dug up", () => s.UG_Spheres, v => s.UG_Spheres = (uint)v, max),
                    Field.Number("Fossils dug up", () => s.UG_Fossils, v => s.UG_Fossils = (uint)v, max),
                    Field.Number("Players caught in your traps", () => s.UG_TrapPlayers, v => s.UG_TrapPlayers = (uint)v, max),
                    Field.Number("Times you got caught in traps", () => s.UG_TrapSelf, v => s.UG_TrapSelf = (uint)v, max),
                    Field.Number("Times you moved your base", () => s.UG_MyBaseMoved, v => s.UG_MyBaseMoved = (uint)v, max),
                    Field.Number("Flags you took", () => s.UG_FlagsTaken, v => s.UG_FlagsTaken = (uint)v, max),
                    Field.Number("Times your flag was taken", () => s.UG_FlagsFromMe, v => s.UG_FlagsFromMe = (uint)v, max),
                    Field.Number("Times you got your flag back", () => s.UG_FlagsRecovered, v => s.UG_FlagsRecovered = (uint)v, max),
                    Field.Number("Flags captured", () => s.UG_FlagsCaptured, v => s.UG_FlagsCaptured = (uint)v, max),
                    Field.Number("Times you helped others", () => s.UG_HelpedOthers, v => s.UG_HelpedOthers = (uint)v, max),
                ], intro: "The items in your Underground bag are in PKHeX's own window."),
            ];
        },
    };

    private static ToolDef Geonet() => new()
    {
        Id = "B_OpenGeonetEditor",
        Title = "Geonet",
        Help = "Places you've traded with, shown on the globe",
        Build = w =>
        {
            var s = (SAV4)w;
            string Do4(Action<Geonet4> change)
            {
                // Like PKHeX's window: start clean, mark, add your own home, then write it back.
                var g = new Geonet4(s);
                g.ClearAll();
                change(g);
                g.SetSAVCountry();
                g.Save();
                return $"{Marked4(g):N0} places are marked on your globe.";
            }
            return
            [
                new FieldsPart("Globe",
                [
                    Field.Toggle("Globe turned on", () => s.GeonetGlobalFlag, v => s.GeonetGlobalFlag = v, "On", "Off"),
                    Field.Info("Places marked", () => Marked4(new Geonet4(s)).ToString("N0")),
                ],
                [
                    Do("Mark every place you could trade with", "Every country that had the game", () => Do4(g => g.SetAllLegal())),
                    Do("Mark every place in the world", "Even places the game was never sold", () => Do4(g => g.SetAll())),
                    Do("Clear the globe", "Only your home stays marked", () => Do4(_ => { })),
                ], "The globe in the Pokémon Center basement lights up places you've traded with. Each place is in PKHeX's own window."),
            ];
        },
    };

    private static int Marked4(Geonet4 g)
    {
        int n = 0;
        for (int c = 1; c <= LocaleNDS4.CountryCount; c++)
        {
            int subs = LocaleNDS4.GetSubregionCount((byte)c);
            for (int r = subs == 0 ? 0 : 1; r <= subs; r++)
                if (g.GetCountrySubregion((byte)c, (byte)r) != GeonetPoint.None)
                    n++;
        }
        return n;
    }

    private static ToolDef Chatter() => new()
    {
        Id = "B_OpenChatterEditor",
        Title = "Chatot's voice",
        Help = "The sound Chatot makes when it uses Chatter",
        Build = w =>
        {
            IChatter c = w is SAV5 s5 ? s5.Chatter : ((SAV4)w).Chatter;
            return
            [
                new FieldsPart("Chatter",
                [
                    Field.Toggle("Chatot knows a sound", () => c.Initialized, v => c.Initialized = v, "Yes", "No",
                        "Turn this off and Chatot forgets the sound you taught it."),
                    Field.Info("Chance that Chatter confuses", () => $"{c.ConfusionChance}%",
                        "A loud recording makes Chatter more likely to confuse the other Pokémon."),
                ], intro: "To listen to the sound or bring in a new one, use PKHeX's own window."),
            ];
        },
    };

    private static readonly int[] ApricornItems = [485, 487, 486, 488, 489, 490, 491]; // Red, Yellow, Blue, Green, Pink, White, Black

    private static ToolDef Apricorns() => new()
    {
        Id = "B_OpenApricorn",
        Title = "Apricorns",
        Help = "Apricorns for Kurt's special Poké Balls",
        Build = w =>
        {
            var s = (SAV4HGSS)w;
            var list = new List<Entry>();
            for (int i = 0; i < ApricornItems.Length; i++)
            {
                int k = i;
                list.Add(Count(ItemName(ApricornItems[k], s), () => s.GetApricornCount(k), v => s.SetApricornCount(k, (int)v), 99, icon: ItemIcon(s, ApricornItems[k])));
            }
            return
            [
                new ListPart("Apricorns", list,
                [
                    Do("Give 99 of each", "", () => { for (int i = 0; i < ApricornItems.Length; i++) s.SetApricornCount(i, 99); return null; }),
                    Do("Empty", "", () => { for (int i = 0; i < ApricornItems.Length; i++) s.SetApricornCount(i, 0); return null; }),
                ], "Search apricorns"),
            ];
        },
    };

    private static readonly string[] PokeathlonEvents =
        ["Hurdle Dash", "Pennant Capture", "Circle Push", "Block Smash", "Disc Catch", "Lamp Jump", "Relay Run", "Ring Drop", "Snow Throw", "Goal Roll"];

    private static ToolDef Pokeathlon() => new()
    {
        Id = "B_OpenPokeathlon",
        Title = "Pokéathlon",
        Help = "Pokéathlon points, medals and best scores",
        Build = w =>
        {
            var s = (SAV4HGSS)w;
            return
            [
                new FieldsPart("Points and medals",
                [
                    Field.Number("Pokéathlon points", () => s.Pokeathlon.Points, v => s.Pokeathlon.Points = (uint)v, Pokeathlon4.MaxPoints,
                        "Spend them at the Athlete Shop."),
                    Field.Info("Medals won", () => s.Pokeathlon.Medals.GetTotalCount().ToString("N0")),
                ],
                [
                    Do("Give every Pokémon every medal", "Gold medals for all five courses", () => { s.Pokeathlon.Medals.SetAllMedals(); return null; }),
                    Do("Take away all medals", "", () => { s.Pokeathlon.Medals.Clear(); return null; }),
                    Do("Collect every Data Card", "Fill your Data Card album", () => { s.Pokeathlon.FlagsDataCard = Pokeathlon4.DataCardAllObtained; return null; }),
                ]),
                new FieldsPart("Best scores",
                    [.. Enumerable.Range(0, PokeathlonEvents.Length).Select(i => Field.Number(PokeathlonEvents[i],
                        () => s.Pokeathlon.GetBestScore((PokeathlonEvent4)i), v => s.Pokeathlon.SetBestScore((PokeathlonEvent4)i, (ushort)v), ushort.MaxValue))],
                    intro: "Your best score in each event."),
            ];
        },
    };

    private static ToolDef Gear() => new()
    {
        Id = "B_OpenGear",
        Title = "Battle Revolution gear",
        Help = "Clothes and outfits for your Battle Revolution trainer",
        Build = w =>
        {
            var s = (SAV4BR)w;
            return
            [
                new FieldsPart("Gear",
                [
                    Field.Toggle("Shiny Groudon outfit", () => s.GearShinyGroudonOutfit, v => s.GearShinyGroudonOutfit = v, "Have it", "No"),
                    Field.Toggle("Shiny Kyogre outfit", () => s.GearShinyKyogreOutfit, v => s.GearShinyKyogreOutfit = v, "Have it", "No"),
                    Field.Toggle("Shiny Lucario outfit", () => s.GearShinyLucarioOutfit, v => s.GearShinyLucarioOutfit = v, "Have it", "No"),
                    Field.Toggle("Shiny Electivire outfit", () => s.GearShinyElectivireOutfit, v => s.GearShinyElectivireOutfit = v, "Have it", "No"),
                    Field.Toggle("Shiny Roserade outfit", () => s.GearShinyRoseradeOutfit, v => s.GearShinyRoseradeOutfit = v, "Have it", "No"),
                    Field.Toggle("Shiny Pachirisu outfit", () => s.GearShinyPachirisuOutfit, v => s.GearShinyPachirisuOutfit = v, "Have it", "No"),
                ],
                [
                    Do("Unlock all gear", "Every hat, top, bottom and badge for every trainer", () => { s.GearUnlock.UnlockAll(); return null; }),
                    Do("Reset gear", "Back to the clothes you start with", () => { s.GearUnlock.Clear(); return null; }),
                ], "Each piece of gear one by one is in PKHeX's own window."),
            ];
        },
    };

    private static ToolDef BattlePasses() => new()
    {
        Id = "B_OpenBattlePass",
        Title = "Battle passes",
        Help = "Battle Revolution passes and teams",
        Build = w =>
        {
            var s = (SAV4BR)w;
            return
            [
                new ActsPart("Passes",
                [
                    Do("Unlock all custom passes", "Passes you can fill with your own team", () => { s.BattlePasses.UnlockAllCustomPasses(); return null; }),
                    Do("Unlock all rental passes", "Ready-made teams you can borrow", () => { s.BattlePasses.UnlockAllRentalPasses(); return null; }),
                ], "To change the team on a pass, use PKHeX's own window. Press Save to keep these."),
            ];
        },
    };

    // ───────────────────────────── Gen 5 ─────────────────────────────

    private static readonly (string Name, int Bit)[] FlyBW =
    [
        ("Nuvema Town", 0), ("Accumula Town", 1), ("Striaton City", 2), ("Nacrene City", 3), ("Castelia City", 4), ("Nimbasa City", 5),
        ("Driftveil City", 6), ("Mistralton City", 7), ("Icirrus City", 8), ("Opelucid City", 9), ("Victory Road", 15), ("Pokémon League", 11),
        ("Lacunosa Town", 10), ("Undella Town", 13), ("Black City / White Forest", 12), ("Unity Tower", 14),
    ];

    private static readonly (string Name, int Bit)[] FlyB2W2 =
    [
        ("Aspertia City", 24), ("Floccesy Town", 27), ("Virbank City", 25), ("Nuvema Town", 8), ("Accumula Town", 9), ("Striaton City", 10),
        ("Nacrene City", 11), ("Castelia City", 12), ("Nimbasa City", 13), ("Driftveil City", 14), ("Mistralton City", 15), ("Icirrus City", 16),
        ("Opelucid City", 17), ("Lacunosa Town", 18), ("Undella Town", 21), ("Black City / White Forest", 20), ("Lentimas Town", 28),
        ("Humilau City", 26), ("Victory Road", 66), ("Pokémon League", 19), ("Pokéstar Studios", 5), ("Join Avenue", 6),
        ("Pokémon World Tournament", 7), ("Unity Tower", 22),
    ];

    private static readonly string[] KeyNames5 = ["Easy Mode", "Challenge Mode", "Black Tower / White Treehollow", "Iron Chamber", "Iceberg Chamber"];

    private static ToolDef Misc5() => new()
    {
        Id = "B_OpenMiscEditor",
        Title = "Other game details",
        Help = "Places you can fly to, keys, musical props and more",
        Build = w =>
        {
            var s = (SAV5)w;
            var parts = new List<Part>();
            bool b2w2 = s is SAV5B2W2;

            // Fly spots: one bit each, kept in the same place PKHeX's window reads them from.
            int ofs = b2w2 ? 0x20392 : 0x204B2;
            var fly = new List<Entry>();
            foreach (var (name, bit) in b2w2 ? FlyB2W2 : FlyBW)
            {
                int at = ofs + (bit >> 3), mask = 1 << (bit & 7);
                fly.Add(Toggle(name, () => (s.Data[at] & mask) != 0, v =>
                {
                    var data = s.Data;
                    data[at] = (byte)(v ? data[at] | mask : data[at] & ~mask);
                    s.State.Edited = true;
                }, "Can fly there", "Not yet"));
            }
            parts.Add(new ListPart("Fly", fly, UnlockLock(fly, "Fly anywhere", "Forget all"), "Search places"));

            if (s is SAV5B2W2 bk)
            {
                var keys = new List<Entry>();
                for (int i = 0; i < 5; i++)
                {
                    var key = (KeyType5)i;
                    keys.Add(Toggle(KeyNames5[i], () => bk.Keys.GetIsKeyObtained(key), v => bk.Keys.SetIsKeyObtained(key, v), "Have the key", "No", group: "Keys you have"));
                }
                for (int i = 0; i < 5; i++)
                {
                    var key = (KeyType5)i;
                    keys.Add(Toggle(KeyNames5[i], () => bk.Keys.GetIsKeyUnlocked(key), v => bk.Keys.SetIsKeyUnlocked(key, v), "Unlocked", "Locked", group: "Unlocked"));
                }
                parts.Add(new ListPart("Keys", keys, UnlockLock(keys), "Search keys"));
            }

            var extra = new List<Field>
            {
                Field.Number("Entralink level (Black City)", () => s.Entralink.BlackCityLevel, v => s.Entralink.BlackCityLevel = (ushort)v, 999),
                Field.Number("Entralink level (White Forest)", () => s.Entralink.WhiteForestLevel, v => s.Entralink.WhiteForestLevel = (ushort)v, 999),
                Field.Toggle("Liberty Pass", () => s is SAV5BW bw ? bw.Misc.IsLibertyTicketActivated : NotHere<bool>(), v =>
                {
                    var m = ((SAV5BW)s).Misc;
                    if (m.IsLibertyTicketActivated != v)
                        m.IsLibertyTicketActivated = v;
                }, "Turned on", "Off", "Take the boat from Castelia City to Liberty Garden to meet Victini."),
            };
            var extraActs = new List<Act>();
            if (s is SAV5B2W2 bf)
            {
                extra.Add(Field.Info("Funfest Missions", () => bf.Festa.IsFunfestMissionsUnlocked ? "Unlocked" : "Not unlocked yet"));
                extraActs.Add(Do("Unlock all Funfest Missions", "Every mission you can play in the Entralink", () => { bf.Festa.UnlockAllFunfestMissions(); return null; }));
            }
            parts.Add(new FieldsPart("Entralink and events", extra, extraActs));

            var propNames = TextList("props");
            var props = new List<Entry>();
            for (int i = 0; i < propNames.Length; i++)
            {
                int k = i;
                props.Add(Toggle(At(propNames, k, $"Prop {k + 1}"), () => s.Musical.GetHasProp(k), v => s.Musical.SetHasProp(k, v), "Have it", "No"));
            }
            if (props.Count > 0)
                parts.Add(new ListPart("Musical props", props, [Do("Get all props", "", () => { s.Musical.UnlockAllMusicalProps(); return null; })], "Search props"));

            return parts;
        },
    };

    private static ToolDef UnityTower() => new()
    {
        Id = "B_OpenUnityTowerEditor",
        Title = "Unity Tower",
        Help = "Countries on the Unity Tower globe and floors",
        Build = w =>
        {
            var s = (SAV5)w;
            var u = s.UnityTower;
            string Done()
            {
                u.SetSAVCountry();
                return $"{Marked5(u):N0} places are marked on your globe.";
            }
            var parts = new List<Part>
            {
                new FieldsPart("Globe",
                [
                    Field.Toggle("Globe turned on", () => u.GlobalFlag, v => u.GlobalFlag = v, "On", "Off"),
                    Field.Toggle("Unity Tower open", () => u.UnityTowerFlag, v => u.UnityTowerFlag = v, "Open", "Closed"),
                    Field.Info("Places marked", () => Marked5(u).ToString("N0")),
                ],
                [
                    Do("Mark every place you could trade with", "Every country that had the game", () => { u.ClearAll(); u.SetAllLegal(); return Done(); }),
                    Do("Mark every place in the world", "Even places the game was never sold", () => { u.ClearAll(); u.SetAll(); return Done(); }),
                    Do("Clear the globe", "Only your home stays marked", () => { u.ClearAll(); return Done(); }),
                ], "Trade with people around the world and their countries light up in Unity Tower. Each place is in PKHeX's own window."),
            };

            List<ComboItem> countries;
            try { countries = Util.GetCountryRegionList("gen5_countries", Lang); }
            catch { countries = []; }
            var floors = new List<Entry>();
            for (int i = 1; i <= LocaleNDS5.CountryCount && i < countries.Count; i++)
            {
                var c = (byte)countries[i].Value;
                floors.Add(Toggle(countries[i].Text, () => u.GetUnityTowerFloor(c), v => u.SetUnityTowerFloor(c, v), "Floor open", "No"));
            }
            if (floors.Count > 0)
                parts.Add(new ListPart("Tower floors", floors, UnlockLock(floors, "Open all floors", "Close all floors"), "Search countries"));
            return parts;
        },
    };

    private static int Marked5(UnityTower5 u)
    {
        int n = 0;
        for (int c = 1; c <= LocaleNDS5.CountryCount; c++)
        {
            int subs = UnityTower5.GetSubregionCount((byte)c);
            for (int r = subs == 0 ? 0 : 1; r <= subs; r++)
                if (u.GetCountrySubregion((byte)c, (byte)r) != GeonetPoint.None)
                    n++;
        }
        return n;
    }

    private static readonly string[] MedalRanks = ["No rank yet", "Rookie", "Elite", "Master", "Legend"];

    private static ToolDef Medals5() => new()
    {
        Id = "B_OpenMedalsEditor",
        Title = "Medals",
        Help = "The medals Mr. Medal gives you",
        Build = w =>
        {
            var s = (SAV5B2W2)w;
            var m = s.Medals;
            var names = TextList("medals");
            var types = TextList("medal_types");
            int count = MedalList5.LengthAllMedals / Medal5.SIZE;
            var list = new List<Entry>();
            for (int i = 0; i < count; i++)
            {
                int k = i;
                string? group = null;
                try { group = At(types, (int)MedalList5.GetMedalType(k), null!); }
                catch { }
                list.Add(Toggle(At(names, k, $"Medal {k + 1}"), () => m[k].IsObtained, v =>
                {
                    var medal = m[k];
                    if (v)
                        medal.Obtain(EncounterDate.GetDateNDS(), unread: true);
                    else
                        medal.Clear();
                }, "Collected", "Not yet", group: group));
            }
            return
            [
                new ListPart("Medals", list,
                [
                    Do("Give all medals", "", () => { m.GiveAll(EncounterDate.GetDateNDS(), unread: true); return null; }),
                    Do("Take away all", "", () => { SetAll(list, false); return null; }),
                ], "Search medals"),
                new FieldsPart("Rank",
                [
                    Field.Info("Medals collected", () => m.GetCountObtained().ToString("N0")),
                    Field.Pick("Medal rank", () => (int)m.Rank, v => m.Rank = (MedalRank5)v, MedalRanks),
                ],
                [
                    Do("Match the rank to your medals", "Rookie at 50, Elite at 100, Master at 150, Legend at 200", () => { m.Rank = m.CalculateRank(); return $"Your rank is {MedalRanks[(int)m.Rank]}."; }, repeat: true),
                    Do("Finish every Habitat List", "Every Pokémon in every area seen and caught", () => { m.HabitatList.CompleteAll(); return null; }),
                ]),
            ];
        },
    };

    private static ToolDef JoinAvenue() => new()
    {
        Id = "B_OpenJoinAvenueEditor",
        Title = "Join Avenue",
        Help = "Your avenue's visitors and fans",
        Build = w =>
        {
            var j = ((SAV5B2W2)w).JoinAvenue;
            return
            [
                new FieldsPart("Join Avenue",
                [
                    Field.Number("Visitors", () => j.CountVisitor, v => j.CountVisitor = (uint)v, 999_999, "Everyone who has come to your avenue."),
                    Field.Number("Fans", () => j.CountFan, v => j.CountFan = (uint)v, 999_999),
                ], intro: "The shops, visitors and helpers one by one are in PKHeX's own window."),
            ];
        },
    };

    private static ToolDef GlobalLink() => new()
    {
        Id = "B_OpenGlobalLink",
        Title = "Global Link",
        Help = "Pokémon Dream World visits and the items you brought back",
        Build = w =>
        {
            var s = (SAV5)w;
            var g = s.GlobalLink;
            var parts = new List<Part>
            {
                new FieldsPart("Dream World",
                [
                    Field.Toggle("Game signed up", () => g.IsRegistered, v => g.IsRegistered = v, "Signed up", "Not yet",
                        "Whether this game is signed up with the Global Link."),
                    Field.Toggle("A Pokémon is asleep in the Dream World", () => g.IsSlotPresent, v => g.IsSlotPresent = v, "Yes", "No"),
                    Field.Number("Times you visited the Dream World", () => g.UploadCount, v => g.UploadCount = (int)v, 999_999),
                ]),
            };

            // Every item, by name ("Nothing" first), for the item pickers.
            var all = new List<(int Id, string Name)>();
            try
            {
                var itemNames = S.GetItemStrings(s.Context, s.Version);
                for (int i = 1; i < itemNames.Length && i <= s.MaxItemID; i++)
                    if (!string.IsNullOrWhiteSpace(itemNames[i]) && itemNames[i] != "???")
                        all.Add((i, itemNames[i]));
                all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
            }
            catch { }
            all.Insert(0, (0, "Nothing"));
            var options = all.Select(a => a.Name).ToList();

            var items = new List<Entry>();
            for (int i = 0; i < GlobalLink5.CountItems; i++)
            {
                int k = i;
                items.Add(new Entry
                {
                    Name = $"Item {k + 1}",
                    Icon = () => ItemIcon(s, g.GetItem(k))(),
                    Right = () => g.GetItem(k) is var it && it != 0 ? $"{ItemName(it, s)} ×{g.GetItemQuantity(k)}" : "Empty",
                    Fields =
                    [
                        Field.Pick("Item", () => all.FindIndex(a => a.Id == g.GetItem(k)), v =>
                        {
                            g.SetItem(k, (ushort)all[v].Id);
                            if (all[v].Id == 0)
                                g.SetItemQuantity(k, 0);
                            else if (g.GetItemQuantity(k) == 0)
                                g.SetItemQuantity(k, 1);
                        }, options),
                        Field.Number("How many", () => g.GetItemQuantity(k), v => g.SetItemQuantity(k, (byte)v), 99),
                    ],
                });
            }
            parts.Add(new ListPart("Items", items,
            [
                Do("Empty", "", () =>
                {
                    for (int i = 0; i < GlobalLink5.CountItems; i++)
                    {
                        g.SetItem(i, 0);
                        g.SetItemQuantity(i, 0);
                    }
                    return null;
                }),
            ], "Search"));
            return parts;
        },
    };
}
