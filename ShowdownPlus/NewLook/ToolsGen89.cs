using System.Globalization;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

// Sword/Shield, Brilliant Diamond/Shining Pearl, Scarlet/Violet and Legends: Z-A editors, in the new look.
// Every page reads and writes the working copy its Build is given (never the real save).
internal static partial class Tools
{
    private static ToolDef? Gen89(string id, SaveFile sav) => (id, sav) switch
    {
        ("B_Raids", SAV8SWSH) => G89.Raids8(id, MaxRaidOrigin.Galar, "Raid dens", "Max Raid Battle dens around the Wild Area. Pick a den to change its raid."),
        ("B_RaidsDLC1", SAV8SWSH) => G89.Raids8(id, MaxRaidOrigin.IsleOfArmor, "Raid dens: Isle of Armor", "Max Raid Battle dens on the Isle of Armor. Pick a den to change its raid."),
        ("B_RaidsDLC2", SAV8SWSH) => G89.Raids8(id, MaxRaidOrigin.CrownTundra, "Raid dens: Crown Tundra", "Max Raid Battle dens in the Crown Tundra. Pick a den to change its raid."),
        ("B_Raids", SAV9SV) => G89.Raids9(id, TeraRaidOrigin.Paldea, "Tera Raids: Paldea", "Tera Raid crystals around Paldea. Pick one to change it."),
        ("B_RaidsDLC1", SAV9SV) => G89.Raids9(id, TeraRaidOrigin.Kitakami, "Tera Raids: Kitakami", "Tera Raid crystals around Kitakami. Pick one to change it."),
        ("B_RaidsDLC2", SAV9SV) => G89.Raids9(id, TeraRaidOrigin.BlueberryAcademy, "Tera Raids: Blueberry Academy", "Tera Raid crystals in the Terarium. Pick one to change it."),
        ("B_RaidsSevenStar", SAV9SV) => G89.SevenStar(id),
        ("B_OpenSealStickers", SAV8BS) => G89.Stickers(id),
        ("B_Poffins", SAV8BS) => G89.Poffins(id),
        ("B_OpenUGSEditor", SAV8BS) => G89.Underground(id),
        ("B_OpenMiscEditor", SAV8BS) => G89.Misc8b(id, sav),
        ("B_OpenFashion", SAV9ZA) => G89.FashionZA(id),
        ("B_OpenFashion", SAV9SV) => G89.FashionSV(id),
        ("B_Donuts", SAV9ZA) => G89.Donuts(id),
        _ => null,
    };

    /// <summary>The Gen 8–9 pages (kept in their own class so their helpers don't clash with the other groups).</summary>
    private static class G89
    {
        // ───────────────────────── shared helpers ─────────────────────────

        /// <summary>Build never fails: if this save is missing the data, the page just says so.</summary>
        private static Func<SaveFile, List<Part>> Safe(string title, Func<SaveFile, List<Part>> build) => w =>
        {
            try { return build(w); }
            catch { return [new FieldsPart(title, [])]; }
        };

        private static T? Try<T>(Func<T> get) where T : class
        {
            try { return get(); }
            catch { return null; }
        }

        private static string StarText(int n) => n <= 0 ? "no stars" : new string('★', Math.Min(n, 7));

        private static string[] StarOptions(int count) => Enumerable.Range(1, count).Select(i => new string('★', i)).ToArray();

        private static string Many(int n, string one, string many) => $"{n:N0} {(n == 1 ? one : many)}";

        /// <summary>A seed or code in hexadecimal, for experts. Half-typed or wrong text is simply not stored.</summary>
        private static Field Hex(string label, Func<ulong> get, Action<ulong> set, int digits, string help) =>
            Field.Text(label, () => get().ToString("X" + digits), t =>
            {
                var s = t.Trim();
                if (s.Length is 0 || s.Length > digits || !ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
                    return;
                set(v);
            }, digits, help);

        /// <summary>A copy of one of PKHeX's name lists (PKHeX caches them, so they mustn't be changed).</summary>
        private static string[] Strings(string file)
        {
            try { return Util.GetStringList(file, GameInfo.CurrentLanguage).ToArray(); }
            catch { return []; }
        }

        private static string NameAt(string[] names, int i, string fallback) =>
            i >= 0 && i < names.Length && !string.IsNullOrWhiteSpace(names[i]) ? names[i].Trim() : fallback;

        // ───────────────────────── Sword & Shield: Max Raid dens ─────────────────────────

        private static readonly string[] DenKinds = ["No raid", "Normal", "Rare", "Wishing Piece", "Rare Wishing Piece", "Event", "Dynamax Crystal"];

        public static ToolDef Raids8(string id, MaxRaidOrigin origin, string title, string help) => new()
        {
            Id = id,
            Title = title,
            Help = help,
            Build = Safe(title, w =>
            {
                var s = (SAV8SWSH)w;
                var list = Try(() => origin switch
                {
                    MaxRaidOrigin.Galar => s.RaidGalar,
                    MaxRaidOrigin.IsleOfArmor => s.RaidArmor,
                    _ => s.RaidCrown,
                });
                int count = 0;
                try { count = list is null ? 0 : Math.Min(list.CountUsed, list.CountAll); } catch { }
                var entries = new List<Entry>();
                for (int i = 0; i < count; i++)
                {
                    int k = i;
                    RaidSpawnDetail R() => list!.GetRaid(k);
                    entries.Add(new Entry
                    {
                        Name = $"Den {k + 1:000}",
                        Right = () =>
                        {
                            var r = R();
                            if (!r.IsActive)
                                return "Empty";
                            var kind = r.DenType switch
                            {
                                RaidType.Rare or RaidType.RareWish => " · Rare",
                                RaidType.Event => " · Event",
                                _ => "",
                            };
                            return $"Active {StarText(r.Stars + 1)}{kind}";
                        },
                        Fields =
                        [
                            Field.Pick("Raid", () => (int)R().DenType, v => R().DenType = (RaidType)v, DenKinds,
                                "What's in this den. Rare raids shine with a purple beam of light."),
                            Field.Pick("Stars", () => R().Stars, v => R().Stars = (byte)v, StarOptions(5),
                                "How strong the raid Pokémon is."),
                            Field.Toggle("Watts", () => R().WattsHarvested, v => R().WattsHarvested = v, "Collected", "Not collected yet",
                                "Whether you already picked up the Watts from this den."),
                            Field.Number("Which Pokémon", () => R().RandRoll, v => R().RandRoll = (byte)v, 100,
                                "A roll from 1 to 100 that picks the Pokémon from this den's list."),
                            Hex("Raid seed (expert)", () => R().Seed, v => R().Seed = v, 16,
                                "Decides the raid Pokémon's stats and looks. Only change it if you know the seed you want."),
                        ],
                    });
                }
                List<Act> bulk = list is null || count == 0 ? [] :
                [
                    Tools.Do("Fill every den", "A raid in every den, with random stars.", () =>
                    {
                        list.ActivateAllRaids(false, false);
                        return "Every den has a raid now, with random stars and Pokémon.";
                    }, "Put a raid in every den? Each one gets random stars and a random Pokémon from its den's list.", repeat: true),
                    Tools.Do("Empty every den", "No raids anywhere.", () =>
                    {
                        list.DectivateAllRaids();
                        return "Every den is empty now.";
                    }, "Empty every den? They'll fill up again as you play.", repeat: true),
                ];
                return [new ListPart("Dens", entries, bulk, "Search dens")];
            }),
        };

        // ───────────────────────── Scarlet & Violet: Tera Raids ─────────────────────────

        private static readonly string[] TeraKinds = ["Normal (1 to 5 stars)", "Black crystal (6 stars)", "Event raid", "Mightiest Mark (7 stars)"];
        private static readonly string[] TeraShort = ["1–5★", "6★ black crystal", "Event", "7★ Mightiest Mark"];

        public static ToolDef Raids9(string id, TeraRaidOrigin origin, string title, string help) => new()
        {
            Id = id,
            Title = title,
            Help = help,
            Build = Safe(title, w =>
            {
                var s = (SAV9SV)w;
                var list = Try(() => origin switch
                {
                    TeraRaidOrigin.Paldea => s.RaidPaldea,
                    TeraRaidOrigin.Kitakami => s.RaidKitakami,
                    _ => s.RaidBlueberry,
                });
                int count = 0;
                try { count = list is null ? 0 : Math.Min(list.CountUsed, list.CountAll); } catch { }
                var entries = new List<Entry>();
                for (int i = 0; i < count; i++)
                {
                    int k = i;
                    TeraRaidDetail R() => list!.GetRaid(k);
                    string? sub = null;
                    try { if (R().AreaID == 0) sub = "No spot on the map"; } catch { }
                    entries.Add(new Entry
                    {
                        Name = $"Raid {k + 1:000}",
                        Sub = sub,
                        Right = () =>
                        {
                            var r = R();
                            if (!r.IsEnabled)
                                return "Off";
                            int c = (int)r.Content;
                            return "Active · " + (c >= 0 && c < TeraShort.Length ? TeraShort[c] : "Raid");
                        },
                        Fields =
                        [
                            Field.Toggle("Raid crystal", () => R().IsEnabled, v => R().IsEnabled = v, "Active", "Off",
                                "Whether there's a glowing crystal here to battle."),
                            Field.Pick("Kind", () => (int)R().Content, v => R().Content = (TeraRaidContentType)v, TeraKinds,
                                "Which kind of raid this is."),
                            Field.Toggle("League Points", () => R().IsClaimedLeaguePoints, v => R().IsClaimedLeaguePoints = v, "Collected", "Not collected yet",
                                "Whether you already got the League Points for this raid."),
                            Field.Info("Place (expert)", () => { var r = R(); return $"Area {r.AreaID}, group {r.LotteryGroup}, spot {r.SpawnPointID}"; }),
                            Hex("Raid seed (expert)", () => R().Seed, v => R().Seed = (uint)v, 8,
                                "Decides which Pokémon is in the raid and its stats."),
                        ],
                        Actions =
                        [
                            Tools.Do("Copy this to every other raid", "Every other raid gets this one's crystal, kind and League Points. Their Pokémon stay different.", () =>
                            {
                                list!.Propagate(k, seedToo: false);
                                return "Copied to every other raid.";
                            }, repeat: true),
                        ],
                    });
                }
                List<Act> bulk = list is null || count == 0 ? [] :
                [
                    Tools.Do("Turn on every crystal", "Every raid spot gets a crystal.", () =>
                    {
                        int n = SetAll(list, count, true);
                        return $"Turned on {Many(n, "crystal", "crystals")}.";
                    }, repeat: true),
                    Tools.Do("Turn off every crystal", "No raids anywhere.", () =>
                    {
                        int n = SetAll(list, count, false);
                        return $"Turned off {Many(n, "crystal", "crystals")}.";
                    }, "Turn off every raid crystal? New ones show up as days go by in the game.", repeat: true),
                ];
                var parts = new List<Part> { new ListPart("Raids", entries, bulk, "Search raids") };
                if (list is { HasSeeds: true })
                {
                    parts.Add(new FieldsPart("Today and tomorrow (expert)",
                    [
                        Hex("Today's raid seed", () => list.CurrentSeed, v => list.CurrentSeed = v, 16, "Decides which raids are out today."),
                        Hex("Tomorrow's raid seed", () => list.TomorrowSeed, v => list.TomorrowSeed = v, 16, "Decides which raids come out tomorrow."),
                    ], intro: "These numbers decide which raids appear. Only change them if you know the seed you want."));
                }
                return parts;
            }),
        };

        private static int SetAll(RaidSpawnList9 list, int count, bool on)
        {
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                var r = list.GetRaid(i);
                if (r.AreaID == 0 || r.IsEnabled == on)
                    continue;
                r.IsEnabled = on;
                n++;
            }
            return n;
        }

        // ───────────────────────── Scarlet & Violet: 7-star raids ─────────────────────────

        public static ToolDef SevenStar(string id) => new()
        {
            Id = id,
            Title = "7-star raids",
            Help = "The special seven-star Tera Raid events you've joined. Mark them beaten or caught, or let yourself try again.",
            Build = Safe("7-star raids", w =>
            {
                var s = (SAV9SV)w;
                var raids = Try(() => s.RaidSevenStar);
                int count = 0;
                try { count = raids?.CountAll ?? 0; } catch { }
                var entries = new List<Entry>();
                var used = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    int k = i;
                    SevenStarRaidDetail R() => raids!.GetRaid(k);
                    uint idNum;
                    try { idNum = R().Identifier; } catch { continue; }
                    if (idNum == 0)
                        continue;
                    used.Add(k);
                    entries.Add(new Entry
                    {
                        Name = $"7-star raid {entries.Count + 1:000}",
                        Sub = SevenStarDate(idNum),
                        Right = () => { var r = R(); return r.Captured ? "Caught" : r.Defeated ? "Beaten" : "Not beaten"; },
                        Fields =
                        [
                            Field.Toggle("Beaten", () => R().Defeated, v => R().Defeated = v, "Beaten", "Not yet",
                                "Whether you've won this raid at least once."),
                            Field.Toggle("Caught", () => R().Captured, v => R().Captured = v, "Caught", "Not yet",
                                "Whether you caught this raid's Pokémon. Each one can only be caught once."),
                            Field.Number("Raid number (expert)", () => R().Identifier, v => R().Identifier = (uint)v, uint.MaxValue,
                                "Which event this is (the date it first came out)."),
                        ],
                    });
                }
                List<Act> bulk = used.Count == 0 ? [] :
                [
                    Tools.Do("Try them all again", "Every raid is not beaten and not caught.", () =>
                    {
                        foreach (var k in used)
                        {
                            var r = raids!.GetRaid(k);
                            r.Captured = false;
                            r.Defeated = false;
                        }
                        return "Every 7-star raid can be battled and caught again.";
                    }, "Mark every 7-star raid as not beaten and not caught?", repeat: true),
                    Tools.Do("Mark all as caught", "Every raid is beaten and caught.", () =>
                    {
                        foreach (var k in used)
                        {
                            var r = raids!.GetRaid(k);
                            r.Defeated = true;
                            r.Captured = true;
                        }
                        return "Every 7-star raid is marked as beaten and caught.";
                    }, repeat: true),
                ];
                return [new ListPart("7-star raids", entries, bulk, "Search raids")];
            }),
        };

        private static string SevenStarDate(uint id) =>
            DateTime.TryParseExact(id.ToString(CultureInfo.InvariantCulture), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? $"First came out {d:d MMMM yyyy}"
                : $"Raid number {id}";

        // ───────────────────────── Brilliant Diamond & Shining Pearl: ball stickers ─────────────────────────

        public static ToolDef Stickers(string id) => new()
        {
            Id = id,
            Title = "Ball stickers",
            Help = "Stickers that decorate your Poké Ball capsules. Change how many you have of each.",
            Build = Safe("Ball stickers", w =>
            {
                var s = (SAV8BS)w;
                var names = Strings("stickers");
                var items = Try(() => s.SealList.ReadItems());
                var entries = new List<Entry>();
                if (items is not null)
                {
                    void Write() => s.SealList.WriteItems(items);
                    foreach (var item in items)
                    {
                        var st = item;
                        if (st.Index >= names.Length || string.IsNullOrWhiteSpace(names[st.Index]))
                            continue;
                        var name = names[st.Index].Trim();
                        entries.Add(new Entry
                        {
                            Name = name,
                            Group = StickerGroup(name),
                            Right = () => st.Count > 0 ? $"× {st.Count:N0}" : st.IsGet ? "Collected" : "Not yet",
                            Fields =
                            [
                                Field.Number("How many", () => st.Count, v => { st.Count = (int)v; Write(); }, SealSticker8b.MaxValue,
                                    "How many of this sticker you have now."),
                                Field.Toggle("Collected", () => st.IsGet, v => { st.IsGet = v; Write(); }, "Collected", "Not yet",
                                    "Whether you've ever had this sticker."),
                                Field.Number("Collected in all", () => st.TotalCount, v => { st.TotalCount = (int)v; Write(); }, SealSticker8b.MaxValue,
                                    "How many you've ever had, counting ones you've used."),
                            ],
                        });
                    }
                }
                List<Act> bulk = items is null ? [] :
                [
                    Tools.Do("Collect them all", "The most of every sticker.", () =>
                    {
                        const int max = SealSticker8b.MaxValue;
                        foreach (var st in items)
                        {
                            st.Count += max - st.TotalCount;
                            st.TotalCount = max;
                            st.IsGet = true;
                        }
                        s.SealList.WriteItems(items);
                        return "You have every sticker now.";
                    }, repeat: true),
                    Tools.Do("Remove them all", "No stickers at all.", () =>
                    {
                        foreach (var st in items)
                        {
                            st.Count = st.TotalCount = 0;
                            st.IsGet = false;
                        }
                        s.SealList.WriteItems(items);
                        return "Every sticker is gone.";
                    }, "Remove every sticker?", repeat: true),
                ];
                return [new ListPart("Stickers", entries, bulk, "Search stickers")];
            }),
        };

        /// <summary>"Heart Sticker A" → "Heart Stickers".</summary>
        private static string StickerGroup(string name)
        {
            int space = name.LastIndexOf(' ');
            return space > 0 && name.Length - space <= 2 ? name[..space] + "s" : "Other stickers";
        }

        // ───────────────────────── Brilliant Diamond & Shining Pearl: Poffins ─────────────────────────

        public static ToolDef Poffins(string id) => new()
        {
            Id = id,
            Title = "Poffins",
            Help = "Treats you bake for your Pokémon to make them better at contests.",
            Build = Safe("Poffins", w =>
            {
                var s = (SAV8BS)w;
                var raw = Strings("poffin8b");
                // Kinds: 0 = empty slot, then the save's own numbers + 1 (as PKHeX does it).
                var kinds = new List<string> { "Empty" };
                for (int i = 1; i < raw.Length; i++)
                    kinds.Add(NameAt(raw, i, $"Poffin #{i}"));
                var poffins = Try(() => s.Poffins.GetPoffins());
                var entries = new List<Entry>();
                if (poffins is not null)
                {
                    void Write() => s.Poffins.SetPoffins(poffins);
                    string Kind(Poffin8b p) => p.IsNull ? "Empty" : p.MstID + 1 < kinds.Count ? kinds[p.MstID + 1] : "Poffin";
                    for (int i = 0; i < poffins.Length; i++)
                    {
                        var p = poffins[i];
                        entries.Add(new Entry
                        {
                            Name = $"Poffin {i + 1:000}",
                            Right = () => p.IsNull ? "Empty" : $"{Kind(p)} · Lv. {p.Level}",
                            Fields =
                            [
                                Field.Pick("Kind", () => p.IsNull ? 0 : p.MstID + 1 < kinds.Count ? p.MstID + 1 : -1,
                                    v => { p.MstID = v <= 0 ? (byte)0xFF : (byte)(v - 1); Write(); }, kinds,
                                    "Pick Empty to throw this Poffin away."),
                                Field.Number("Level", () => p.Level, v => { p.Level = (byte)v; Write(); }, byte.MaxValue,
                                    "How tasty it is. The higher, the more it helps."),
                                Field.Number("Smoothness", () => p.Taste, v => { p.Taste = (byte)v; Write(); }, byte.MaxValue,
                                    "Smoother Poffins make a Pokémon's coat shine more."),
                                Field.Info("Flavors", () => $"Spicy {p.FlavorSpicy} · Dry {p.FlavorDry} · Sweet {p.FlavorSweet} · Bitter {p.FlavorBitter} · Sour {p.FlavorSour}"),
                            ],
                        });
                    }
                }
                List<Act> bulk = poffins is null ? [] :
                [
                    Tools.Do("Fill with the best Poffins", "100 Mild Poffins, level 60, with every flavor at full.", () =>
                    {
                        foreach (var p in poffins)
                        {
                            p.MstID = 0x1C;
                            p.Level = 60;
                            p.Taste = 0xFF;
                            p.FlavorSpicy = p.FlavorBitter = p.FlavorDry = p.FlavorSour = p.FlavorSweet = 0xFF;
                        }
                        s.Poffins.SetPoffins(poffins);
                        return "Your Poffin case is full of the best Poffins.";
                    }, "Replace every Poffin with the best Mild Poffins?", repeat: true),
                    Tools.Do("Throw away every Poffin", "An empty Poffin case.", () =>
                    {
                        foreach (var p in poffins)
                            p.ToNull();
                        s.Poffins.SetPoffins(poffins);
                        return "Your Poffin case is empty.";
                    }, "Throw away every Poffin?", repeat: true),
                ];
                return [new ListPart("Poffins", entries, bulk, "Search Poffins")];
            }),
        };

        // ───────────────────────── Brilliant Diamond & Shining Pearl: Underground ─────────────────────────

        public static ToolDef Underground(string id) => new()
        {
            Id = id,
            Title = "Underground",
            Help = "Spheres, treasures and statues you've dug up in the Grand Underground.",
            Build = Safe("Underground", w =>
            {
                var s = (SAV8BS)w;
                var names = Strings("ug_item");
                var items = Try(() => s.Underground.ReadItems());
                var entries = new List<Entry>();
                if (items is not null)
                {
                    void Write() => s.Underground.WriteItems(items);
                    var itemIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    var itemList = S.itemlist;
                    for (int i = 1; i < itemList.Length; i++)
                        if (!string.IsNullOrWhiteSpace(itemList[i]))
                            itemIds.TryAdd(itemList[i].Trim(), i);
                    var speciesIds = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
                    var species = S.specieslist;
                    for (int i = 1; i < species.Length; i++)
                        if (!string.IsNullOrWhiteSpace(species[i]))
                            speciesIds.TryAdd(species[i].Trim(), (ushort)i);

                    foreach (var type in new[] { UgItemType.Sphere, UgItemType.Item, UgItemType.Statue, UgItemType.Pedestal })
                    {
                        foreach (var item in items)
                        {
                            var it = item;
                            if (it.Type != type)
                                continue;
                            var name = NameAt(names, it.Index, $"Underground thing #{it.Index}");
                            Func<Image?>? icon = null;
                            if (type == UgItemType.Item && itemIds.TryGetValue(name, out var itemId))
                                icon = Tools.ItemIcon(s, itemId);
                            else if (type == UgItemType.Statue && name.IndexOf(" Statue", StringComparison.OrdinalIgnoreCase) is > 0 and var at
                                     && speciesIds.TryGetValue(name[..at], out var sp))
                                icon = Tools.Mon(s, sp);
                            entries.Add(new Entry
                            {
                                Name = name,
                                Group = type switch
                                {
                                    UgItemType.Sphere => "Spheres",
                                    UgItemType.Item => "Treasures and items",
                                    UgItemType.Statue => "Statues",
                                    _ => "Statue stands",
                                },
                                Icon = icon,
                                Fields =
                                [
                                    Field.Number("How many", () => it.Count, v => { it.Count = (int)v; Write(); }, it.MaxValue),
                                    Field.Toggle("Favorite", () => it.IsFavoriteFlag, v => { it.IsFavoriteFlag = v; Write(); }, "Favorite", "No",
                                        "Favorites show first in your Underground bag."),
                                ],
                            });
                        }
                    }
                }
                List<Act> bulk = items is null ? [] :
                [
                    Tools.Do("The most of everything", "The most of every sphere, treasure and statue.", () =>
                    {
                        foreach (var it in items)
                            if (it.Type != UgItemType.None)
                                it.Count = it.MaxValue;
                        s.Underground.WriteItems(items);
                        return "You have the most of everything now.";
                    }, repeat: true),
                    Tools.Do("Remove everything", "An empty Underground bag.", () =>
                    {
                        foreach (var it in items)
                        {
                            if (it.Type == UgItemType.None)
                                continue;
                            it.Count = 0;
                            it.HideNewFlag = false;
                            it.IsFavoriteFlag = false;
                        }
                        s.Underground.WriteItems(items);
                        return "Your Underground bag is empty.";
                    }, "Remove every sphere, treasure and statue?", repeat: true),
                ];
                return [new ListPart("Your things", entries, bulk, "Search")];
            }),
        };

        // ───────────────────────── Brilliant Diamond & Shining Pearl: other game details ─────────────────────────

        public static ToolDef Misc8b(string id, SaveFile sav)
        {
            var legend = sav.Version == GameVersion.SP ? "Palkia" : "Dialga";
            return new ToolDef
            {
                Id = id,
                Title = "Other game details",
                Help = "Bring back legendary Pokémon, unlock places and outfits, and reset trainer battles.",
                Build = Safe("Other game details", w =>
                {
                    var s = (SAV8BS)w;
                    var u = new EventUnlocker8b(s);
                    Act Unlock(string name, string help, Func<bool> ready, Action run, string did, string already)
                    {
                        bool Ready()
                        {
                            try { return ready(); }
                            catch { return true; }
                        }
                        return Tools.Do(name, Ready() ? help : already, () =>
                        {
                            if (!Ready())
                                return already;
                            run();
                            return did;
                        });
                    }
                    var acts = new List<Act>
                    {
                        Unlock("Make Spiritomb appear", "Counts all 32 Underground explorers as talked to, so Spiritomb can appear at the Hallowed Tower.",
                            () => u.UnlockReadySpiritomb, u.UnlockSpiritomb, "Spiritomb can appear at the Hallowed Tower now.", "Spiritomb can already appear."),
                        Unlock("Let you catch Darkrai", "Gives you the Member Card and the National Pokédex, so you can meet Darkrai on Newmoon Island.",
                            () => u.UnlockReadyDarkrai, u.UnlockDarkrai, "Darkrai is waiting on Newmoon Island.", "Darkrai is already waiting for you."),
                        Unlock("Let you catch Shaymin", "Gives you Oak's Letter and the National Pokédex, so you can meet Shaymin at Flower Paradise.",
                            () => u.UnlockReadyShaymin, u.UnlockShaymin, "Shaymin is waiting at Flower Paradise.", "Shaymin is already waiting for you."),
                        Unlock("Let you catch Arceus", "Gives you the Azure Flute and the National Pokédex, so you can climb to the Hall of Origin.",
                            () => u.UnlockReadyArceus, u.UnlockArceus, "Arceus is waiting at the Hall of Origin.", "Arceus is already waiting for you."),
                        Unlock($"Battle {legend} again", $"After you've caught {legend}, this lets you battle it again at Spear Pillar.",
                            () => u.UnlockReadyBoxLegend, u.UnlockBoxLegend, $"{legend} is back at Spear Pillar.", $"{legend} is already waiting at Spear Pillar."),
                        Unlock("Bring back Mesprit and Cresselia", "Lets you meet them again, so they start roaming around Sinnoh once more.",
                            () => u.ResetReadyRoamerMesprit || u.ResetReadyRoamerCresselia, u.RespawnRoamer,
                            "Mesprit and Cresselia can be met again.", "Mesprit and Cresselia haven't been met yet."),
                        Tools.Do("Visit every place", "Marks every town and route as visited, so you can fly anywhere, and opens the hidden islands.", () =>
                        {
                            u.UnlockZones();
                            return "Every place is visited.";
                        }),
                        Tools.Do("Unlock every outfit", "Every outfit your trainer can change into.", () =>
                        {
                            u.UnlockFashion();
                            return "Every outfit is unlocked.";
                        }),
                        Tools.Do("Beat every trainer", "Marks every trainer as beaten, so they won't stop you to battle.", () =>
                        {
                            s.BattleTrainer.DefeatAll();
                            return "Every trainer is beaten.";
                        }, repeat: true),
                        Tools.Do("Battle every trainer again", "Every trainer is ready for a rematch.", () =>
                        {
                            s.BattleTrainer.RebattleAll();
                            return "Every trainer wants to battle again.";
                        }, repeat: true),
                    };
                    return [new ActsPart("Unlock", acts)];
                }),
            };
        }

        // ───────────────────────── Legends: Z-A clothes ─────────────────────────

        private static readonly (uint Key, string Name)[] ZaFashion =
        [
            (SaveBlockAccessor9ZA.KFashionTops, "Tops"),
            (SaveBlockAccessor9ZA.KFashionBottoms, "Bottoms"),
            (SaveBlockAccessor9ZA.KFashionAllInOne, "Outfits"),
            (SaveBlockAccessor9ZA.KFashionHeadwear, "Hats"),
            (SaveBlockAccessor9ZA.KFashionEyewear, "Glasses"),
            (SaveBlockAccessor9ZA.KFashionGloves, "Gloves"),
            (SaveBlockAccessor9ZA.KFashionLegwear, "Socks and tights"),
            (SaveBlockAccessor9ZA.KFashionFootwear, "Shoes"),
            (SaveBlockAccessor9ZA.KFashionSatchels, "Bags"),
            (SaveBlockAccessor9ZA.KFashionEarrings, "Earrings"),
        ];

        public static ToolDef FashionZA(string id) => new()
        {
            Id = id,
            Title = "Clothes",
            Help = "The clothes your trainer owns. Own everything to wear anything you like.",
            Build = Safe("Clothes", w =>
            {
                var s = (SAV9ZA)w;
                var blocks = new List<(SCBlock Block, string Name)>();
                foreach (var (key, name) in ZaFashion)
                {
                    try
                    {
                        if (s.Accessor.TryGetBlock(key, out var b) && b.Type != SCTypeCode.None)
                            blocks.Add((b, name));
                    }
                    catch { }
                }
                var entries = new List<Entry>();
                foreach (var (block, name) in blocks)
                {
                    var b = block;
                    string Owned() { var (own, all) = CountZA(b); return $"{own:N0} of {all:N0}"; }
                    entries.Add(new Entry
                    {
                        Name = name,
                        Right = () => Owned() + " owned",
                        Fields = [Field.Info("Owned", Owned)],
                        Actions =
                        [
                            Tools.Do("Own everything here", $"Every one of the {name.ToLowerInvariant()}.", () =>
                            {
                                OwnZA(b, true);
                                return $"You own all the {name.ToLowerInvariant()}.";
                            }, repeat: true),
                            Tools.Do("Own nothing here", "Keeps what you're wearing.", () =>
                            {
                                OwnZA(b, false);
                                return $"You own none of the {name.ToLowerInvariant()} (except what you're wearing).";
                            }, repeat: true),
                        ],
                    });
                }
                List<Act> bulk = blocks.Count == 0 ? [] :
                [
                    Tools.Do("Own every piece", "Every piece of clothing in the game.", () =>
                    {
                        foreach (var (b, _) in blocks)
                            OwnZA(b, true);
                        return "You own every piece of clothing.";
                    }, repeat: true),
                    Tools.Do("Own nothing", "Keeps what you're wearing.", () =>
                    {
                        foreach (var (b, _) in blocks)
                            OwnZA(b, false);
                        return "You own nothing but what you're wearing.";
                    }, "Take away every piece of clothing (except what you're wearing)?", repeat: true),
                ];
                return [new ListPart("Clothes", entries, bulk, "Search")];
            }),
        };

        private static (int Owned, int All) CountZA(SCBlock b)
        {
            var items = FashionItem9a.GetArray(b.Data);
            int all = 0, owned = 0;
            foreach (var z in items)
            {
                if (z.Value == FashionItem9a.None)
                    continue;
                all++;
                if (z.IsOwned)
                    owned++;
            }
            return (owned, all);
        }

        private static void OwnZA(SCBlock b, bool own) => FashionItem9a.ModifyAll(b.Data, z =>
        {
            if (!own && z.IsEquipped)
                return; // never take away what the trainer is wearing
            z.IsOwned = own;
        });

        // ───────────────────────── Scarlet & Violet: clothes ─────────────────────────

        private static readonly (uint Key, string Name)[] SvFashion =
        [
            (SaveBlockAccessor9SV.KFashionUnlockedHeadwear, "Hats"),
            (SaveBlockAccessor9SV.KFashionUnlockedEyewear, "Glasses"),
            (SaveBlockAccessor9SV.KFashionUnlockedClothing, "Uniforms"),
            (SaveBlockAccessor9SV.KFashionUnlockedGloves, "Gloves"),
            (SaveBlockAccessor9SV.KFashionUnlockedLegwear, "Socks"),
            (SaveBlockAccessor9SV.KFashionUnlockedFootwear, "Shoes"),
            (SaveBlockAccessor9SV.KFashionUnlockedBag, "Bags"),
            (SaveBlockAccessor9SV.KFashionUnlockedPhoneCase, "Phone cases"),
        ];

        public static ToolDef FashionSV(string id) => new()
        {
            Id = id,
            Title = "Clothes",
            Help = "How many clothes your trainer has unlocked of each kind.",
            Build = Safe("Clothes", w =>
            {
                var s = (SAV9SV)w;
                var fields = new List<Field>();
                foreach (var (key, name) in SvFashion)
                {
                    var k = key;
                    fields.Add(Field.Info(name, () =>
                    {
                        // The list ends at the first empty spot (as PKHeX reads it).
                        int n = 0;
                        foreach (var z in FashionItem9.GetArray(s.Accessor.GetBlock(k).Data))
                        {
                            if (z.Value == FashionItem9.None)
                                break;
                            if (z.Value != 0)
                                n++;
                        }
                        return $"{n:N0} unlocked";
                    }));
                }
                var acts = new List<Act>
                {
                    Tools.Do("Unlock the shop clothes", "The clothes, bags and hats sold in shops, for your trainer.", () =>
                    {
                        int n = PlayerFashionUnlock9.UnlockBase(s.Accessor, s.Gender);
                        return n == 0 ? "Nothing new to unlock." : $"Unlocked {Many(n, "piece of clothing", "pieces of clothing")}.";
                    }),
                };
                return [new FieldsPart("Clothes", fields, acts)];
            }),
        };

        // ───────────────────────── Legends: Z-A donuts ─────────────────────────

        public static ToolDef Donuts(string id) => new()
        {
            Id = id,
            Title = "Donuts",
            Help = "Donuts you've made at Hotel Z. Each one gives your Pokémon special powers for a while.",
            Build = Safe("Donuts", w =>
            {
                var s = (SAV9ZA)w;
                var pocket = Try(() => s.Donuts);
                var entries = new List<Entry>();
                void Fill()
                {
                    entries.Clear();
                    if (pocket is null)
                        return;
                    for (int i = 0; i < DonutPocket9a.MaxCount; i++)
                    {
                        Donut9a d;
                        try { d = pocket.GetDonut(i); } catch { break; }
                        if (d.MillisecondsSince1970 == 0 && d.Flavor0 == 0 && d.Berry1 == 0)
                            continue; // an empty slot
                        entries.Add(DonutEntry(s, pocket, i, d, Fill));
                    }
                }
                Fill();
                List<Act> bulk = pocket is null ? [] :
                [
                    Tools.Do("Fill with 3-star donuts", "Every slot gets a donut with three random level-3 powers.", () =>
                    {
                        pocket.SetAllRandomLv3();
                        Fill();
                        return $"You have {DonutPocket9a.MaxCount:N0} donuts with random level-3 powers.";
                    }, $"Replace all your donuts with {DonutPocket9a.MaxCount:N0} new ones with random powers?", repeat: true),
                    Tools.Do("Fill with Sparkling Power donuts", "Every slot gets a donut with Sparkling Power (more shiny Pokémon) and Catching Power for one type.", () =>
                    {
                        pocket.SetAllAsShinyTemplate();
                        Fill();
                        return $"You have {DonutPocket9a.MaxCount:N0} donuts with Sparkling Power, Catching Power, and a size or Alpha power. Each one boosts a random type.";
                    }, $"Replace all your donuts with {DonutPocket9a.MaxCount:N0} Sparkling Power donuts?", repeat: true),
                    Tools.Do("Throw away every donut", "An empty donut box.", () =>
                    {
                        for (int i = 0; i < DonutPocket9a.MaxCount; i++)
                            pocket.GetDonut(i).Clear();
                        Fill();
                        return "Every donut is gone.";
                    }, "Throw away every donut?", repeat: true),
                ];
                return [new ListPart("Donuts", entries, bulk, "Search donuts")];
            }),
        };

        private static Entry DonutEntry(SAV9ZA s, DonutPocket9a pocket, int i, Donut9a d, Action refill)
        {
            var name = d.Donut < S.donutName.Length && !string.IsNullOrWhiteSpace(S.donutName[d.Donut]) ? S.donutName[d.Donut] : "Donut";
            var berry = d.BerryName;
            return new Entry
            {
                Name = name,
                Sub = $"Slot {i + 1:000}",
                Icon = berry == 0 ? null : Tools.ItemIcon(s, berry),
                Search = DonutPowers(d),
                Right = () => { var x = pocket.GetDonut(i); return $"{(x.Stars == 0 ? "0★" : new string('★', Math.Min((int)x.Stars, 7)))} · {x.Calories:N0} cal"; },
                Fields =
                [
                    Field.Info("Powers", () => DonutPowers(pocket.GetDonut(i)) is { Length: > 0 } p ? p : "No powers"),
                    Field.Info("Berries", () => DonutBerries(s, pocket.GetDonut(i))),
                    Field.Info("Made on", () =>
                    {
                        var ms = pocket.GetDonut(i).MillisecondsSince1970;
                        return ms == 0 ? "Unknown" : Donut9a.Epoch.AddMilliseconds(ms).ToString("d MMMM yyyy, h:mm tt", CultureInfo.CurrentCulture);
                    }),
                ],
                Actions =
                [
                    Tools.Do("Copy this donut into every slot", $"All {DonutPocket9a.MaxCount:N0} slots get a donut just like this one.", () =>
                    {
                        pocket.CloneAllFromIndex(i);
                        refill();
                        return $"You have {DonutPocket9a.MaxCount:N0} of this donut now.";
                    }, "Replace all your other donuts with copies of this one?"),
                ],
            };
        }

        private static string DonutPowers(Donut9a d)
        {
            var names = new List<string>();
            var all = DonutInfo.Flavors;
            foreach (var hash in d.GetFlavors())
            {
                if (hash == 0)
                    continue;
                int at = -1;
                for (int k = 0; k < all.Count; k++)
                    if (all[k].Hash == hash) { at = k; break; }
                names.Add(at >= 0 && at < S.donutFlavor.Length && !string.IsNullOrWhiteSpace(S.donutFlavor[at]) ? S.donutFlavor[at] : at >= 0 ? all[at].Name : "Unknown power");
            }
            return string.Join("\n", names);
        }

        private static string DonutBerries(SAV9ZA s, Donut9a d)
        {
            var counts = new List<(ushort Berry, int Count)>();
            foreach (var b in d.GetBerries())
            {
                if (b == 0)
                    continue;
                int at = counts.FindIndex(z => z.Berry == b);
                if (at < 0)
                    counts.Add((b, 1));
                else
                    counts[at] = (b, counts[at].Count + 1);
            }
            return counts.Count == 0 ? "None" : string.Join("\n", counts.Select(z => z.Count == 1 ? Tools.ItemName(z.Berry, s) : $"{Tools.ItemName(z.Berry, s)} × {z.Count}"));
        }
    }
}
