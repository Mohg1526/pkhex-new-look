using PKHeX.Core;

namespace ShowdownPlus.NewLook;

// The new-look pages for the X/Y, Omega Ruby/Alpha Sapphire, Sun/Moon and Ultra Sun/Ultra Moon editors.
// Each Build gets the working copy of the save; everything reads and writes that copy only.
internal static partial class Tools
{
    private static ToolDef? Gen67(string id, SaveFile sav) => (id, sav) switch
    {
        ("B_Roamer", SAV6XY) => Roamer6Page(id),
        ("B_OpenFriendSafari", SAV6XY) => FriendSafariPage(id),
        ("B_OpenOPowers", ISaveBlock6Main) => OPowerPage(id),
        ("B_OpenPokepuffs", ISaveBlock6Main) => PuffPage(id),
        ("B_OpenPokeBeans", SAV7) => BeanPage(id),
        ("B_OpenPokeblocks", SAV6AO) => PokeblockPage(id),
        ("B_OpenSecretBase", SAV6AO) => SecretBase6Page(id),
        ("B_OpenSuperTraining", ISaveBlock6Main) => SuperTrainingPage(id),
        ("B_OpenLinkInfo" or "B_LinkInfo", ISaveBlock6Main) => LinkPage(id),
        ("B_OUTPasserby", SAV6) => PasserbyPage(id),
        ("B_JPEG", SAV6) => PhotoPage(id),
        ("B_FestivalPlaza", SAV7) => FestaPage(id, sav is SAV7USUM),
        ("B_CellsStickers", SAV7) => ZygardePage(id, sav is SAV7USUM),
        _ => null,
    };

    // ---------- Roaming Pokémon (X/Y) ----------

    private static ToolDef Roamer6Page(string id) => new()
    {
        Id = id,
        Title = "Roaming Pokémon",
        Help = "The legendary bird that flies around Kalos after you become Champion.",
        Build = s =>
        {
            var w = (SAV6XY)s;
            Roamer6 R() => w.Encount.Roamer;
            const int first = (int)Species.Articuno;
            string[] birds = [SpeciesName(first), SpeciesName(first + 1), SpeciesName(first + 2)];
            return
            [
                new FieldsPart("Roaming Pokémon",
                [
                    Field.Pick("Which bird", () =>
                    {
                        var r = R();
                        // Before you beat the League the bird isn't picked yet: the game uses your starter choice.
                        int i = r.Species != 0 ? r.Species - first : w.EventWork.GetWork(48);
                        return i is >= 0 and < 3 ? i : -1;
                    }, v => R().Species = (ushort)(first + v), birds),
                    Field.Pick("Where it is", () => (int)R().RoamStatus, v => R().RoamStatus = (Roamer6State)v,
                        ["Not out yet", "Flying around", "Waiting in one place", "Defeated", "Caught"]),
                    Field.Number("Times you've met it", () => R().TimesEncountered, v => R().TimesEncountered = (uint)v, 11,
                        "After enough meetings it stops running and waits for you."),
                ]),
            ];
        },
    };

    // ---------- Friend Safari (X/Y) ----------

    private static ToolDef FriendSafariPage(string id) => new()
    {
        Id = id,
        Title = "Friend Safari",
        Help = "The Friend Safari has a spot for each friend, with three Pokémon in it.",
        Classic = false,
        Build = s =>
        {
            var w = (SAV6XY)s;
            return
            [
                new ActsPart("Friend Safari",
                [
                    Do("Show all three Pokémon for every friend",
                        "Normally the second and third Pokémon only show up after you and that friend meet online.",
                        () => { w.UnlockAllFriendSafariSlots(); return "Every friend's spot now has all three Pokémon."; }),
                ]),
            ];
        },
    };

    // ---------- O-Powers ----------

    /// <summary>A plain name for an O-Power from its enum name, like "Hatching Power Lv. 2".</summary>
    private static (string Name, string Group) OPowerName(OPower6Index i)
    {
        var raw = i.ToString();
        if (raw == nameof(OPower6Index.FullRecovery))
            return ("Full Recovery Power", "Full Recovery Power");
        string level = raw.EndsWith("MAX") ? "MAX" : raw[^1..];
        string stem = raw.EndsWith("MAX") ? raw[..^3] : raw[..^1];
        string kind = stem switch
        {
            "PrizeMoney" => "Prize Money",
            "Experience" => "Exp. Point",
            "HPRestoring" => "HP Restoring",
            "PPRestoring" => "PP Restoring",
            "SpecialAttack" => "Sp. Atk",
            "SpecialDefense" => "Sp. Def",
            _ => stem,
        };
        return ($"{kind} Power Lv. {level}", $"{kind} Power");
    }

    private static ToolDef OPowerPage(string id) => new()
    {
        Id = id,
        Title = "O-Powers",
        Help = "Boosts you can use yourself or share with other players. Pick which ones you have.",
        Build = s =>
        {
            OPower6 O() => ((ISaveBlock6Main)s).OPower;
            var powers = new List<Entry>();
            for (int i = 1; i < (int)OPower6Index.Count; i++)
            {
                var idx = (OPower6Index)i;
                var (name, group) = OPowerName(idx);
                powers.Add(Toggle(name, () => O().GetState(idx) == OPowerFlagState.Unlocked,
                    v => O().SetState(idx, v ? OPowerFlagState.Unlocked : OPowerFlagState.Locked), "Unlocked", "Locked", group: group));
            }
            return
            [
                new ListPart("Powers", powers,
                [
                    Do("Unlock all", "Every O-Power at its best level", () => { O().UnlockAll(); return "You have every O-Power now."; }),
                    Do("Lock all", "Take every O-Power away", () =>
                    {
                        var o = O();
                        for (int i = 1; i < (int)OPower6Index.Count; i++)
                            o.SetState((OPower6Index)i, OPowerFlagState.Locked);
                        return "Every O-Power is locked.";
                    }),
                ], "Search O-Powers"),
                new FieldsPart("Points",
                [
                    Field.Toggle("O-Powers", () => O().GetState(OPower6Index.Enable) == OPowerFlagState.Unlocked,
                        v => O().SetState(OPower6Index.Enable, v ? OPowerFlagState.Unlocked : OPowerFlagState.Locked), "Turned on", "Not yet",
                        "\"Not yet\" means the game hasn't given you O-Powers yet."),
                    Field.Number("O-Power points", () => O().Points, v => O().Points = (byte)v, 255,
                        "The energy you spend to use an O-Power. It fills back up over time."),
                ]),
            ];
        },
    };

    // ---------- Poké Puffs ----------

    private const int PuffSlots = 100;

    private static ToolDef PuffPage(string id) => new()
    {
        Id = id,
        Title = "Poké Puffs",
        Help = "Treats you feed Pokémon in Pokémon-Amie. Your case holds up to 100.",
        Build = s =>
        {
            Puff6 P() => ((ISaveBlock6Main)s).Puff;
            var names = S.puffs;
            int Valid(byte b) => b > 0 && b < names.Length ? b : 0;
            List<byte> Have() => [.. P().GetPuffs().ToArray().Where(b => b != 0)];
            void Write(List<byte> list)
            {
                var data = new byte[PuffSlots];
                for (int i = 0; i < Math.Min(PuffSlots, list.Count); i++)
                    data[i] = list[i];
                var p = P();
                p.SetPuffs(data);
                p.PuffCount = Math.Min(PuffSlots, list.Count);
            }
            void SetCount(byte type, long n)
            {
                var list = Have();
                int now = list.Count(b => b == type);
                if (n < now)
                {
                    for (int k = now - (int)n; k > 0; k--)
                        list.RemoveAt(list.LastIndexOf(type));
                }
                else
                {
                    int add = (int)Math.Min(n - now, PuffSlots - list.Count);
                    for (int k = 0; k < add; k++)
                        list.Add(type);
                }
                Write(list);
            }
            var entries = new List<Entry>();
            for (int t = 1; t < names.Length; t++)
            {
                byte type = (byte)t;
                if (string.IsNullOrWhiteSpace(names[t]))
                    continue;
                entries.Add(Count(names[t], () => Have().Count(b => Valid(b) == type), v => SetCount(type, v), PuffSlots));
            }
            return
            [
                new ListPart("Poké Puffs", entries,
                [
                    Do("Fill with a mix", "100 puffs of every kind", () => { P().MaxCheat(false); return "Your case is full of every kind of puff."; }),
                    Do("Fill with the best", "100 of the very best puffs", () => { P().MaxCheat(true); return "Your case is full of the best puffs."; }),
                    Do("Start over", "Just the 5 puffs you begin with", () => { P().Reset(); return "You're back to the 5 puffs you start with."; }),
                ], "Search puffs"),
            ];
        },
    };

    // ---------- Poké Beans (Sun/Moon) ----------

    private static ToolDef BeanPage(string id) => new()
    {
        Id = id,
        Title = "Poké Beans",
        Help = "Beans you give the Pokémon in Poké Pelago.",
        Build = s =>
        {
            var w = (SAV7)s;
            var names = ResortSave7.GetBeanIndexNames().Select(n => n.Replace("LightBlue", "Light Blue")).ToArray();
            var entries = new List<Entry>();
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                entries.Add(Count(names[k], () => w.ResortSave.GetBeans()[k], v => w.ResortSave.GetBeans()[k] = (byte)v, byte.MaxValue,
                    group: k == names.Length - 1 ? "Rainbow" : k >= names.Length / 2 ? "Patterned beans" : "Plain beans"));
            }
            return
            [
                new ListPart("Poké Beans", entries,
                [
                    Do("Give 255 of each", "Fill up every kind of bean", () => { w.ResortSave.FillBeans(); return "You have 255 of every bean."; }),
                    Do("Empty", "No beans at all", () => { w.ResortSave.ClearBeans(); return "All your beans are gone."; }),
                ], "Search beans"),
            ];
        },
    };

    // ---------- Pokéblocks (Omega Ruby/Alpha Sapphire) ----------

    private static ToolDef PokeblockPage(string id) => new()
    {
        Id = id,
        Title = "Pokéblocks",
        Help = "Treats that make your Pokémon better at contests.",
        Build = s =>
        {
            var w = (SAV6AO)s;
            var names = Names(S.pokeblocks, 94, Contest6.CountBlock);
            var entries = new List<Entry>();
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                entries.Add(Count(names[k], () => w.Contest.GetBlockCount(k), v => w.Contest.SetBlockCount(k, (uint)v), Contest6.MaxBlock,
                    group: k < 6 ? "Pokéblocks" : "Pokéblock + (stronger)"));
            }
            return
            [
                new ListPart("Pokéblocks", entries,
                [
                    Do("Give 999 of each", "Fill up every kind", () =>
                    {
                        for (int i = 0; i < Contest6.CountBlock; i++)
                            w.Contest.SetBlockCount(i, Contest6.MaxBlock);
                        return "You have 999 of every Pokéblock.";
                    }),
                    Do("Empty", "No Pokéblocks at all", () =>
                    {
                        for (int i = 0; i < Contest6.CountBlock; i++)
                            w.Contest.SetBlockCount(i, 0);
                        return "All your Pokéblocks are gone.";
                    }),
                ], "Search Pokéblocks"),
                new ActsPart("Berry fields",
                [
                    Do("Plant new berries everywhere", "Every berry field gets a random berry, ready to pick", () =>
                    {
                        w.BerryField.ResetAndRandomize(Util.Rand, ItemStorage6XY.Berry);
                        return "Every berry field has a new berry, ready to pick.";
                    }, repeat: true),
                ], "Berries for making Pokéblocks grow in fields around Hoenn."),
            ];
        },
    };

    // ---------- Secret base (Omega Ruby/Alpha Sapphire) ----------

    private static ToolDef SecretBase6Page(string id) => new()
    {
        Id = id,
        Title = "Secret bases",
        Help = "Your secret base and its decorations. The bases of other players, and where things sit, are in PKHeX's own window.",
        Build = s =>
        {
            var w = (SAV6AO)s;
            return
            [
                new FieldsPart("Secret base",
                [
                    Field.Number("Flags you've captured", () => w.Records.GetRecord(80), v => w.Records.SetRecord(80, (int)v), 999_999,
                        "Flags you've taken from other players' secret bases."),
                ],
                [
                    Do("Get every decoration", "25 of each decoration for your base", () =>
                    {
                        w.Blocks.SecretBase.GiveAllGoods();
                        return "You have 25 of every decoration.";
                    }),
                ]),
            ];
        },
    };

    // ---------- Super Training ----------

    private const int TrainingBagSlots = 12;

    private static ToolDef SuperTrainingPage(string id) => new()
    {
        Id = id,
        Title = "Super Training",
        Help = "Training bags you've collected (you can keep 12) and the Super Training stages.",
        Build = s =>
        {
            SuperTrainBlock T() => ((ISaveBlock6Main)s).SuperTrain;
            var bagNames = S.trainingbags;
            List<byte> Bags()
            {
                var t = T();
                var list = new List<byte>();
                for (int i = 0; i < TrainingBagSlots; i++)
                    if (t.GetBag(i) is var b and not 0)
                        list.Add(b);
                return list;
            }
            void WriteBags(List<byte> list)
            {
                var t = T();
                for (int i = 0; i < TrainingBagSlots; i++)
                    t.SetBag(i, i < list.Count ? list[i] : (byte)0);
            }
            void SetBags(byte type, long n)
            {
                var list = Bags();
                int now = list.Count(b => b == type);
                if (n < now)
                {
                    for (int k = now - (int)n; k > 0; k--)
                        list.RemoveAt(list.LastIndexOf(type));
                }
                else
                {
                    int add = (int)Math.Min(n - now, TrainingBagSlots - list.Count);
                    for (int k = 0; k < add; k++)
                        list.Add(type);
                }
                WriteBags(list);
            }
            var bags = new List<Entry>();
            for (int i = 1; i < bagNames.Length; i++)
            {
                byte type = (byte)i;
                if (string.IsNullOrWhiteSpace(bagNames[i]))
                    continue;
                bags.Add(Count(bagNames[i], () => Bags().Count(b => b == type), v => SetBags(type, v), TrainingBagSlots));
            }

            var stageNames = Names(S.trainingstage, 0, 32);
            string Record(float time, SuperTrainingSpeciesRecord who) =>
                time <= 0 ? "None yet" : who.Species == 0 ? $"{time:0.00} seconds" : $"{time:0.00} seconds, by {SpeciesName(who.Species)}";
            var stages = new List<Entry>();
            for (int i = 0; i < 32; i++)
            {
                int k = i;
                stages.Add(new Entry
                {
                    Name = stageNames[k],
                    Sub = $"Stage {k + 1}",
                    Fields =
                    [
                        Field.Toggle("Unlocked", () => T().GetIsRegimenUnlocked(k), v => T().SetIsRegimenUnlocked(k, v), "Unlocked", "Locked"),
                        Field.Info("Record 1", () => Record(T().GetTime1(k), T().GetHolder1(k))),
                        Field.Info("Record 2", () => Record(T().GetTime2(k), T().GetHolder2(k))),
                    ],
                });
            }
            return
            [
                new ListPart("Training bags", bags,
                [
                    Do("Empty", "No training bags at all", () => { WriteBags([]); return "All your training bags are gone."; }),
                ], "Search bags"),
                new ListPart("Stages", stages,
                [
                    Do("Unlock all", "Every Super Training stage", () => { T().UnlockAllStages(false); return "Every stage is unlocked."; }),
                    Do("Lock all", "Lock every stage", () =>
                    {
                        var t = T();
                        for (int i = 0; i < 32; i++)
                            t.SetIsRegimenUnlocked(i, false);
                        return "Every stage is locked.";
                    }),
                ], "Search stages"),
            ];
        },
    };

    // ---------- Pokémon Link ----------

    private static ToolDef LinkPage(string id) => new()
    {
        Id = id,
        Title = "Pokémon Link",
        Help = "Gifts sent to your game from other Pokémon games (like Pokémon Bank or Battle Trozei).",
        Build = s =>
        {
            var link = () => ((ISaveBlock6Main)s).Link;
            PL6 G() => link().Gifts;
            void Edit(Action<PL6> change)
            {
                var l = link();
                change(l.Gifts);
                l.RefreshChecksum();
            }

            // Items by number; 0 is "nothing".
            var itemNames = S.itemlist;
            int maxItem = Math.Min(itemNames.Length - 1, s.MaxItemID);
            var ids = Enumerable.Range(0, maxItem + 1).Where(i => i == 0 || !string.IsNullOrWhiteSpace(itemNames[i]) && itemNames[i] != "???").ToArray();
            var options = ids.Select(i => i == 0 ? "Nothing" : itemNames[i]).ToArray();
            Func<PL6, ushort>[] getItem = [g => g.Item1, g => g.Item2, g => g.Item3, g => g.Item4, g => g.Item5, g => g.Item6];
            Action<PL6, ushort>[] setItem = [(g, v) => g.Item1 = v, (g, v) => g.Item2 = v, (g, v) => g.Item3 = v, (g, v) => g.Item4 = v, (g, v) => g.Item5 = v, (g, v) => g.Item6 = v];
            Func<PL6, ushort>[] getCount = [g => g.Quantity1, g => g.Quantity2, g => g.Quantity3, g => g.Quantity4, g => g.Quantity5, g => g.Quantity6];
            Action<PL6, ushort>[] setCount = [(g, v) => g.Quantity1 = v, (g, v) => g.Quantity2 = v, (g, v) => g.Quantity3 = v, (g, v) => g.Quantity4 = v, (g, v) => g.Quantity5 = v, (g, v) => g.Quantity6 = v];
            var items = new List<Entry>();
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                items.Add(new Entry
                {
                    Name = $"Gift item {k + 1}",
                    Icon = () => ItemIcon(s, getItem[k](G()))(),
                    Fields =
                    [
                        Field.Pick("Item", () => Array.IndexOf(ids, (int)getItem[k](G())), v => Edit(g => setItem[k](g, (ushort)ids[v])), options),
                        Field.Number("How many", () => getCount[k](G()), v => Edit(g => setCount[k](g, (ushort)v)), byte.MaxValue),
                    ],
                });
            }

            Func<PL6, LinkEntity6>[] getMon = [g => g.Entity1, g => g.Entity2, g => g.Entity3, g => g.Entity4, g => g.Entity5, g => g.Entity6];
            var mons = new List<Entry>();
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                ushort species = 0;
                try { species = getMon[k](G()).Species; }
                catch { }
                mons.Add(new Entry
                {
                    Name = species == 0 ? $"Gift Pokémon {k + 1}" : SpeciesName(species),
                    Sub = $"Gift Pokémon {k + 1}",
                    Icon = Mon(s, species),
                    Fields = [Field.Info("Pokémon", () => getMon[k](G()).Species is var sp and not 0 ? SpeciesName(sp) : "None")],
                });
            }

            return
            [
                new FieldsPart("Pokémon Link",
                [
                    Field.Toggle("Pokémon Link", () => G().Enabled, v => Edit(g => g.Enabled = v), "Waiting for you", "Off",
                        "\"Waiting for you\" means there are gifts to pick up in the game."),
                    Field.Text("Where the gifts came from", () => G().Origin, v => Edit(g => g.Origin = v), 54),
                    Field.Number("Battle Points (BP)", () => G().BattlePoints, v => Edit(g => g.BattlePoints = (ushort)v), 9999),
                    Field.Number("Poké Miles", () => G().Pokemiles, v => Edit(g => g.Pokemiles = (ushort)v), ushort.MaxValue),
                ]),
                new ListPart("Gift items", items, search: "Search gift items"),
                new ListPart("Gift Pokémon", mons, search: "Search gift Pokémon"),
            ];
        },
    };

    // ---------- Passersby (Player Search System) ----------

    private static ToolDef PasserbyPage(string id) => new()
    {
        Id = id,
        Title = "Passersby",
        Help = "Players your game has met: friends, acquaintances and people you passed by.",
        Classic = false,
        Build = s =>
        {
            var w = (SAV6)s;
            List<string> lines;
            try { lines = PSS6.GetPSSParse(w); }
            catch { lines = []; }

            var people = new List<Entry>();
            string group = "Players";
            Entry? person = null;
            foreach (var line in lines)
            {
                if (line.StartsWith("PSS Data - "))
                {
                    group = line["PSS Data - ".Length..] switch
                    {
                        "Friends" => "Friends",
                        "Acquaintances" => "Acquaintances",
                        _ => "Passersby",
                    };
                    continue;
                }
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon < 0)
                    continue;
                string key = line[..colon], value = line[(colon + 2)..];
                if (key == "OT")
                {
                    person = new Entry { Name = string.IsNullOrWhiteSpace(value) ? "(no name)" : value, Group = group };
                    people.Add(person);
                    continue;
                }
                if (person is null)
                    continue;
                string label = key switch
                {
                    "Message" => "Their message",
                    "Game" => "Game",
                    "Country" => "Country",
                    "Region" => "Region",
                    "Favorite" => "Favorite Pokémon",
                    _ => key,
                };
                person.Fields.Add(Field.Info(label, () => value));
                if (key == "Country")
                    person.Sub = value;
                if (key == "Favorite" && Array.IndexOf(S.specieslist, value) is > 0 and var sp)
                    person.Icon = Mon(s, (ushort)sp);
            }

            string text = string.Join(Environment.NewLine, lines);
            return
            [
                new ListPart("Passersby", people,
                [
                    Do("Copy the list", "Copy everyone here as text", () =>
                    {
                        if (people.Count == 0)
                            throw new InvalidOperationException("There's nobody on the list yet.");
                        Clipboard.SetText(text);
                        return "The list is copied. Paste it anywhere you like.";
                    }, repeat: true, changes: false),
                ], "Search players"),
            ];
        },
    };

    // ---------- The last photo (X/Y, Omega Ruby/Alpha Sapphire) ----------

    private static ToolDef PhotoPage(string id) => new()
    {
        Id = id,
        Title = "Save the last photo",
        Help = "Your game keeps the last photo you took. Save it to your computer as a picture.",
        Classic = false,
        Build = s =>
        {
            var w = (SAV6)s;
            return
            [
                new FieldsPart("Photo",
                [
                    Field.Info("Photo", () => w.GetJPEGData().Length == 0 ? "There's no photo in this save yet." : $"Yes, a photo from {w.JPEGTitle}"),
                ],
                [
                    Do("Save the photo to a file", "Pick where to keep it on your computer", () =>
                    {
                        var jpeg = w.GetJPEGData().ToArray();
                        if (jpeg.Length == 0)
                            throw new InvalidOperationException("There's no photo in this save yet. Take one in the game first.");
                        using var sfd = new SaveFileDialog { FileName = $"{w.JPEGTitle}'s picture", Filter = "JPEG picture|*.jpeg" };
                        if (sfd.ShowDialog() != DialogResult.OK)
                            return Act.Nothing;
                        File.WriteAllBytes(sfd.FileName, jpeg);
                        return $"The photo is saved as {Path.GetFileName(sfd.FileName)}.";
                    }, repeat: true, changes: false),
                ]),
            ];
        },
    };

    // ---------- Festival Plaza (Sun/Moon, Ultra Sun/Ultra Moon) ----------

    // From PKHeX's Festival Plaza window: the phrases (English), in the game's order, with the place each is from.
    private static readonly (string Group, string[] Phrases)[] FestaPhrases =
    [
        ("Pokémon House", ["There's nothing funny about Nuggets.", "The Power of science is awesome.", "1, 2, and... Ta-da!", "How's the future Champ today?", "Why, you!", "There! All happy and healthy!", "Your Pokémon seems to be very happy!", "No thanks!", "Would you like to use Cut?", "Saving..."]),
        ("Kanto Tent", ["Well, I better get going!", "Bonjour!", "Smell ya later!", "Sorry! Bad call!", "You better have Burn Heal!", "Hoo hah!", "Pokémon are for battling!", "Slowbro took a snooze...", "Shades of your journey await!", "You're 10,000 light-years from facing Brock!", "Hey! Wait! Don't go out!", "Hiya! I'm a Pokémon...", "What do you want?", "WHAT! This can't be!", "Mew!", "Be gone... Intruders..."]),
        ("Johto Tent", ["Dragonite, Hymer Beam.", "Spread the fun around.", "I bought an adorable doll with your money.", "What are you staring at?", "I just don't understand.", "Everyone is into Pokémon.", "I'm going to train 24 hours a day!", "I'm the real deal!", "With a jolt of electricity...", "For 10 years I chased Suicune.", "I am just so deeply moved!", "We have finally made it!", "...But selling Slowpoke Tails?", "Shaoooh!", "Gyaaas!", "you've taken your first step!"]),
        ("Hoenn Tent", ["I'm just the strongest there is right now.", "And confoundedly elegant!", "You guys need some imagination.", "You made a much bigger splash!", "You ended up giving me a thrill!", "So what am I talking about...", "I'm not buying any Dolls.", "Take your time and rest up!", "Have a blast, Pokémon Trainers!", "I got ashes in my eyelashes!", "You're sharp!", "Number of collisions: 5 times!", "Please! Help me out!", "I can't see Mirage Island today...", "Hyahhn!", "Shwahhn!"]),
        ("Sinnoh Tent", ["Your will is overwhelming me!", "This is it! My trump card!", "Trying to monopolize Pokémon just isn't...", "See? Just as analyzed.", "Gagyagyaah!", "Gugyugubah!", "It's a ₽10 million fine if you're late!", "I'm going to get tougher...", "You'll never be able to stem the flow of time!", "Please come!", "Your team! I sense your strong aura!", "What do you think you're doing?!", "The ring is my rolling sea. ♪", "I was just thinking out loud.", "My code name, it is Looker.", "It's not possible that I lose!"]),
        ("Unova Tent", ["Knock it off!", "Bravo! Excellent!!", "I'll defeat the Champion.", "You're about to feel my rage!", "Nimbasa's Pokémon can dance a nimble bossa!", "Use Bug-type Pokémon!", "Stop!", "People call me Mr. Medal!", "Trainer, do your best, too!", "See who's stronger!", "Plasbad, for short!", "I won't allow anyone to stop me!", "I was expecting exactly that kind of move!", "Bazzazzazzash!", "Preeeeaah!", "Haaahraaan!"]),
        ("Kalos Tent", ["We'll become friends. ♪", "I'll see you all later!", "These people have a few screws loose...", "I want to know what a \"Trainer\" is.", "When I lose, I go out in style!", "Let's give it all we've got!", "Fantastic! Just fantastic!", "Outstanding!", "Try as hard as possible!", "Stop right there!", "That really hit me right here...", "But this is adieu to you all.", "You're just too much, you know?", "Fool! You silly, unseeing child!", "Xsaaaaaah!", "Yvaaaaaar!"]),
    ];

    private const int FestaRank100Phrase = 106;

    private static readonly string[] FestaRewards =
    [
        "Rank 4: missions", "Rank 8: a new facility", "Rank 10: clothes", "Rank 20: rename your plaza", "Rank 30: special menu",
        "Rank 40: music", "Rank 50: Glitz theme", "Rank 60: Fairy theme", "Rank 70: Tone theme", "Rank 100: a special phrase",
    ];

    /// <summary>Festival Coins you need in all to reach a rank (from PKHeX's Festival Plaza window).</summary>
    private static string FestaRankCoins(int rank)
    {
        if (rank < 1) return "—";
        if (rank == 1) return "0 - 5";
        if (rank == 2) return "6 - 15";
        if (rank == 3) return "16 - 30";
        if (rank <= 10)
        {
            int i = ((rank - 1) * (rank - 2) * 5) + 1;
            return $"{i:N0} - {i + ((rank - 1) * 10) - 1:N0}";
        }
        if (rank <= 20)
        {
            int i = (rank * 100) - 649;
            return $"{i:N0} - {i + 99:N0}";
        }
        if (rank <= 70)
        {
            int j = (rank - 1) / 10;
            int i = (rank * ((j * 30) + 60)) - ((j * j * 150) + (j * 180) + 109);
            return $"{i:N0} - {i + (j * 30) + 59:N0}";
        }
        if (rank <= 100)
        {
            int i = (rank * 270) - 8719;
            return $"{i:N0} - {i + 269:N0}";
        }
        if (rank <= 998)
        {
            int i = (rank * 300) - 11749;
            return $"{i:N0} - {i + 299:N0}";
        }
        return rank == 999 ? "287,951 or more" : "—";
    }

    private static ToolDef FestaPage(string id, bool usum) => new()
    {
        Id = id,
        Title = "Festival Plaza",
        Help = "Your plaza's name, rank and coins, the phrases you can say, and the rewards for ranking up. Shops and visitors are in PKHeX's own window.",
        Build = s =>
        {
            var w = (SAV7)s;
            const int maxCoins = 9_999_999;
            var plaza = new List<Field>
            {
                Field.Text("Plaza name", () => w.Festa.FestivalPlazaName, v => w.Festa.FestivalPlazaName = v, 20),
                Field.Number("Rank", () => w.Festa.FestaRank, v => w.Festa.FestaRank = (ushort)v, 999, min: 1),
                Field.Info("Coins for this rank", () => FestaRankCoins(w.Festa.FestaRank) + " Festival Coins collected in all"),
                Field.Number("Festival Coins", () => w.Festa.FestaCoins, v => w.Festa.FestaCoins = (int)v, maxCoins, "Coins you have to spend."),
                Field.Number("Coins you've spent", () => w.GetRecord(38), v =>
                {
                    w.SetRecord(38, (int)v);
                    w.Festa.FestaCoins = w.Festa.FestaCoins; // updates the "collected in all" total
                }, maxCoins),
                Field.Info("Coins collected in all", () => ((long)w.Festa.FestaCoins + w.GetRecord(38)).ToString("N0")),
            };

            var phrases = new List<Entry>
            {
                Toggle("I reached Festival Plaza Rank 100!", () => w.Festa.GetFestaPhraseUnlocked(FestaRank100Phrase),
                    v => w.Festa.SetFestaPhraseUnlocked(FestaRank100Phrase, v), "Unlocked", "Locked", group: "Rank 100"),
            };
            int index = 0;
            foreach (var (group, list) in FestaPhrases)
            {
                foreach (var text in list)
                {
                    int k = index++;
                    phrases.Add(Toggle(text, () => w.Festa.GetFestaPhraseUnlocked(k), v => w.Festa.SetFestaPhraseUnlocked(k, v), "Unlocked", "Locked", group: group));
                }
            }

            string[] states = ["Not yet", "Ready to pick up", "Picked up"];
            var rewards = new List<Entry>();
            void Reward(int k, string name) => rewards.Add(new Entry
            {
                Name = name,
                Fields = [Field.Pick("Reward", () => w.Festa.GetFestPrizeReceived(k), v => w.Festa.SetFestaPrizeReceived(k, (byte)v), states)],
            });
            Reward(10, "Reward for your current rank");
            for (int i = 0; i < FestaRewards.Length; i++)
                Reward(i, FestaRewards[i]);
            void AllRewards(byte state)
            {
                for (int i = 0; i <= FestaRewards.Length; i++)
                    w.Festa.SetFestaPrizeReceived(i, state);
            }

            var parts = new List<Part>
            {
                new FieldsPart("Plaza", plaza),
                new ListPart("Phrases", phrases,
                [
                    Do("Unlock all", "Every phrase", () =>
                    {
                        w.Festa.SetFestaPhraseUnlocked(FestaRank100Phrase, true);
                        for (int i = 0; i < index; i++)
                            w.Festa.SetFestaPhraseUnlocked(i, true);
                        return "You can say every phrase now.";
                    }),
                    Do("Lock all", "No phrases", () =>
                    {
                        w.Festa.SetFestaPhraseUnlocked(FestaRank100Phrase, false);
                        for (int i = 0; i < index; i++)
                            w.Festa.SetFestaPhraseUnlocked(i, false);
                        return "Every phrase is locked.";
                    }),
                ], "Search phrases"),
                new ListPart("Rank rewards", rewards,
                [
                    Do("All picked up", "Mark every reward as picked up", () => { AllRewards(2); return "Every reward is picked up."; }),
                    Do("All ready to pick up", "Every reward waits for you at the front desk", () => { AllRewards(1); return "Every reward is ready to pick up."; }),
                ], "Search rewards"),
            };
            if (usum)
            {
                parts.Add(new ActsPart("Extras",
                [
                    Do("Get the agent sunglasses", "The Battle Agency's prize for reaching grade 30", () =>
                    {
                        w.Fashion.GiveAgentSunglasses();
                        return "The agent sunglasses are in your wardrobe.";
                    }),
                ]));
            }
            return parts;
        },
    };

    // ---------- Zygarde Cells (Sun/Moon, Ultra Sun/Ultra Moon) ----------

    private static ToolDef ZygardePage(string id, bool usum) => new()
    {
        Id = id,
        Title = "Zygarde Cells",
        Help = "The little green Zygarde Cells hidden all over Alola.",
        Build = s =>
        {
            var w = (SAV7)s;
            var ew = w.EventWork;
            var places = usum ? ZygardeCellsUSUM : ZygardeCellsSM;
            int total = ew.TotalZygardeCellCount;
            const int maxCount = 100;

            void SetCollected(int value)
            {
                ew.ZygardeCellCount = (ushort)Math.Clamp(value, 0, ushort.MaxValue);
                if (usum)
                    w.SetRecord(72, ew.ZygardeCellCount);
            }
            // Like PKHeX's "Collect All": collecting a cell adds it to your counts.
            void Collect(int added)
            {
                if (added == 0)
                    return;
                SetCollected(ew.ZygardeCellCount + added);
                if (!usum)
                    ew.ZygardeCellTotal = (ushort)Math.Clamp(ew.ZygardeCellTotal + added, 0, ushort.MaxValue);
            }

            string[] states = ["Not there yet", "Waiting to be found", "Collected"];
            var cells = new List<Entry>();
            for (int i = 0; i < total; i++)
            {
                int k = i;
                cells.Add(new Entry
                {
                    Name = k < places.Length ? places[k] : $"Cell {k + 1}",
                    Sub = $"Cell {k + 1}",
                    Fields =
                    [
                        Field.Pick("This cell", () => ew.GetZygardeCell(k) is var c && c <= 2 ? c : -1, v =>
                        {
                            bool was = ew.GetZygardeCell(k) == 2;
                            ew.SetZygardeCell(k, (ushort)v);
                            Collect((v == 2 ? 1 : 0) - (was ? 1 : 0));
                        }, states),
                    ],
                });
            }
            return
            [
                new ListPart("Cells", cells,
                [
                    Do("Collect them all", "Every cell, added to your counts", () =>
                    {
                        int added = 0;
                        for (int i = 0; i < total; i++)
                        {
                            if (ew.GetZygardeCell(i) != 2)
                                added++;
                            ew.SetZygardeCell(i, 2);
                        }
                        Collect(added);
                        return added == 0 ? "You already had every cell." : $"You collected {added} more cells.";
                    }),
                ], "Search places"),
                new FieldsPart("Counts",
                [
                    Field.Number("Cells collected", () => ew.ZygardeCellCount, v => SetCollected((int)v), maxCount),
                    Field.Number("Cells in your Zygarde Cube", () => ew.ZygardeCellTotal, v => ew.ZygardeCellTotal = (ushort)v, maxCount,
                        "Cells you can still use to make Zygarde stronger."),
                ]),
            ];
        },
    };

    // From PKHeX's Zygarde Cell window: where each cell is, in the game's order.
    private static readonly string[] ZygardeCellsSM =
    [
        "Verdant Cave - Trial Site", "Ruins of Conflict - Outside", "Route 1 (Day)", "Route 3", "Route 3 (Day)", "Kala'e Bay", "Hau'oli Cemetery", "Route 2",
        "Route 1 - Trainer School (Night)", "Hau'oli City - Shopping District", "Route 1 - Outskirts", "Hau'oli City - Shopping District (Night)", "Route 1",
        "Iki Town (Night)", "Route 4", "Paniola Ranch (Night)", "Paniola Ranch (Day)", "Wela Volcano Park - Top", "Lush Jungle - Cave", "Route 7",
        "Akala Outskirts", "Royal Avenue (Day)", "Royal Avenue (Night)", "Konikoni City (Night)", "Heahea City (Night)", "Route 8", "Route 8 (Day)", "Route 5",
        "Hano Beach (Day)", "Heahea City", "Diglett's Tunnel", "Hano Beach", "Malie Garden", "Malie City - Community Center (Night)", "Malie City (Day)",
        "Malie City - Outer Cape (Day)", "Route 11 (Night)", "Route 12 (Day)", "Route 12", "Secluded Shore (Night)", "Blush Mountain", "Route 13", "Haina Desert",
        "Ruins of Abundance - Outside", "Route 14", "Route 14 (Night)", "Tapu Village", "Route 15", "Aether House (Day)", "Ula'ula Meadow - Boardwalk",
        "Route 16 (Day)", "Ula'ula Meadow - Grass", "Route 17 - Building", "Route 17 - Ledge", "Po Town (Night)", "Route 10 (Day)", "Hokulani Observatory (Night)",
        "Mount Lanakila - Mountainside", "Mount Lanakila - High Mountainside", "Secluded Shore (Day)", "Route 13 (Night)", "Po Town (Day)",
        "Seafolk Village - Blue Food Boat", "Seafolk Village - Unbuilt House", "Poni Wilds (Day)", "Poni Wilds (Night)", "Poni Wilds",
        "Ancient Poni Path - Near Well (Day)", "Ancient Poni Path (Night)", "Poni Breaker Coast (Day)", "Ruins of Hope", "Poni Grove - Mountain Corner",
        "Poni Grove - Near a Bush", "Poni Plains (Day)", "Poni Plains (Night)", "Poni Plains", "Poni Meadow", "Poni Coast (Night)", "Poni Coast",
        "Poni Gauntlet - On Bridge", "Poni Gauntlet - Island w/ Trainer", "Resolution Cave - 1F (Day)", "Resolution Cave - B1F (Night)", "Vast Poni Canyon - 3F",
        "Vast Poni Canyon - 2F", "Vast Poni Canyon - Top", "Vast Poni Canyon - Inside", "Ancient Poni Path - Brickwall (Day)", "Poni Breaker Coast (Night)",
        "Resolution Cave - B1F", "Aether Foundation B2F - Right Hallway", "Aether Foundation 1F - Outside - Right Side", "Aether Foundation 1F - Outside (Day)",
        "Aether Foundation 1F - Entrance (Night)", "Aether Foundation 1F - Main Building",
    ];

    private static readonly string[] ZygardeCellsUSUM =
    [
        "Hau'oli City (Shopping) - Salon (Outside)", "Hau'oli City (Shopping) - Malasada Shop (Outside)", "Hau'oli City (Shopping) - Ilima's House (2F)",
        "Malie City - Library (1F)", "Hau'oli City (Marina) - Pier", "Route 2 - Southeast House", "Hau'oli City (Shopping) - Ilima's House (Outside)",
        "Hau'oli City (Shopping) - City Hall", "Heahea City - Hotel (3F)", "Route 2 - Berry Fields House", "Route 2 - Berry Fields House (Outside)",
        "Royal Avenue - Northeast", "Hau'oli City (Shopping) - Pokemon Center (Outside)", "Royal Avenue - South", "Hokulani Observatory - Room",
        "Hokulani Observatory - Reception", "Hau'oli City (Shopping) - City Hall (Outside)", "Konikoni City - Olivia's Jewelry Shop (2F)",
        "Heahea City - Surfboard (Outside)", "Po Town - Southwest", "Hano Resort Lobby - Southwest Water", "Hau'oli City (Shopping) - Northwest of Police Station",
        "Hau'oli City (Marina) - Ferry Terminal (Outside)", "Route 2 - Southeast House (Outside)", "Route 2 - Pokemon Center (Outside)", "Heahea City - West",
        "Heahea City - Hotel West (Outside)", "Heahea City - Hotel East (Outside)", "Heahea City - Research Lab East (Outside)",
        "Heahea City - Research Lab South (Outside)", "Heahea City - Game Freak", "Hokulani Observatory - Dead End", "Heahea City - Game Freak Building (3F)",
        "Heahea City - Research Lab", "Heahea City - Hotel (1F)", "Battle Royal Dome - 2F", "Paniola Town - West", "Paniola Town - Kiawe's House (1F)",
        "Paniola Town - Kiawe's House (2F)", "Paniola Ranch - Northwest", "Paniola Ranch - Southeast", "Hano Beach", "Hano Resort - South", "Hano Resort - North",
        "Konikoni City Lighthouse (Through Diglett's Tunnel)", "Battle Royal Dome - 1F", "Route 8 - Aether Base (Outside)",
        "Route 8 - Fossil Restoration Center (Outside)", "Konikoni City - West", "Konikoni City - Restaurant (1F)", "Iki Town - Southwest",
        "Hau'oli City (Shopping) - Ilima's House Pool", "Wela Volcano Park - Rocks Behind Sign", "Route 5 - South of Pokemon Center", "Hano Beach - Below Sandygast",
        "Malie City (Outer Cape) - Recycling Plant (Outside)", "Malie City - Ferry Terminal (Outside)", "Malie City - Apparel Shop (Outside)",
        "Malie City - Salon (Outside)", "Route 16 - Aether Base (Outside)", "Blush Mountain - Power Plant (Outside)", "Malie City - Library (2F)",
        "Malie Garden - Northeast", "Malie City - CommunityCenter", "Hokulani Observatory - Outside", "Mount Hokulani", "Blush Mountain - Power Plant", "Route 13",
        "Route 14 - Front of Abandoned Megamart", "Route 14 - North", "Route 15 - Islet Surfboard (Outside)", "Route 17 - Police Station (Outside)",
        "Route 17 - Police Station", "Po Town - Pokemon Center (Outside)", "Exeggutor Island - Under Rock", "Po Town - Shady House East (Outside)",
        "Po Town - Pokemon Center", "Po Town - Shady House (1F)", "Route 13 - Motel (Outside)", "Po Town - Shady House 2F (Outside)", "Route 17 - South of Po Town",
        "Ula'ula Meadow", "Po Town - Shady House West Rocks (Outside) 1", "Po Town - Shady House West Rocks (Outside) 2",
        "Po Town - Shady House West Rocks (Outside) 3", "Seafolk Village - Southeast Whiscash (Mina's Ship) (Outside)", "Seafolk Village - Southwest Huntail",
        "Seafolk Village - Southwest Huntail (Outside)", "Seafolk Village - Southeast Whiscash (Mina's Ship)", "Seafolk Village - West Wailord (Restaurant)",
        "Seafolk Village - East Steelix", "Poni Wilds - Southeast", "Ancient Poni Path - Hapu's House (Kitchen)", "Seafolk Village - Northeast",
        "Ancient Poni Path - Hapu's House (Bedroom)", "Ancient Poni Path - Southwest", "Ancient Poni Path - Hapu's House (Courtyard)",
        "Ancient Poni Path - Hapu's House (Outside Behind Well)", "Ancient Poni Path - Northeast", "Battle Tree - Entrance",
    ];
}
