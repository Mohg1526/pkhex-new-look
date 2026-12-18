using PKHeX.Core;

namespace ShowdownPlus.NewLook;

// Memories: Hall of Fame (Gen 1, 3, 6, 7), Mailbox (Gen 2–5) and Mystery Gifts (Gen 4–7), in the new look.
// Each page follows PKHeX's own window for the same thing, and writes every change into the working copy
// straight away, so Save (and Undo) always see the latest state.
internal static partial class Tools
{
    private static ToolDef? Memories(string id, SaveFile sav) => id switch
    {
        "B_OpenHallofFame" => MemoriesPages.HallOfFame(sav),
        "B_MailBox" => MemoriesPages.Mailbox(sav),
        "B_OpenWondercards" => MemoriesPages.Gifts(sav),
        _ => null,
    };

    private static class MemoriesPages
    {
        // ───────────────────────── shared bits ─────────────────────────

        private static Func<Image?> Pic(Func<Image?> make) => () =>
        {
            try { return make(); }
            catch { return null; }
        };

        private static Image? MonPic(SaveFile w, ushort species, byte form = 0, bool shiny = false) =>
            species == 0 ? null : Mon(w, species, form, shiny)();

        private static string[] SpeciesOptions(int max)
        {
            var list = new string[max + 1];
            list[0] = "Nobody";
            for (int i = 1; i <= max; i++)
                list[i] = SpeciesName(i);
            return list;
        }

        private static string DefaultName(ushort species, int language, byte generation)
        {
            try { return PKHeX.Core.SpeciesName.GetSpeciesNameGeneration(species, language, generation); }
            catch { return ""; }
        }

        /// <summary>"Pikachu · Level 25", or "“SPARKY” the Pikachu · Level 25" when it has its own name.</summary>
        private static string Describe(ushort species, int level, string nickname, bool nicknamed)
        {
            var who = nicknamed && nickname.Trim().Length > 0 ? $"“{nickname.Trim()}” the {SpeciesName(species)}" : SpeciesName(species);
            return level > 0 ? $"{who} · Level {level}" : who;
        }

        private static string TeamName(int team, int count) =>
            count == 0 ? $"Team {team + 1} · Empty" : $"Team {team + 1} · {count} Pokémon";

        /// <summary>Hides a field (the kit leaves out fields that can't be read).</summary>
        private static string Hide() => throw new InvalidOperationException("Nothing here.");

        // ───────────────────────── Hall of Fame ─────────────────────────

        public static ToolDef? HallOfFame(SaveFile sav)
        {
            Func<SaveFile, List<Part>>? build = sav switch
            {
                SAV1 => w => Fame1((SAV1)w),
                SAV3 { IsMisconfiguredSize: false } => w => Fame3((SAV3)w),
                SAV6 and ISaveBlock6Main => w => Fame6((SAV6)w),
                SAV7 => w => Fame7((SAV7)w),
                _ => null,
            };
            if (build is null)
                return null;
            return new ToolDef
            {
                Id = "B_OpenHallofFame",
                Title = "Hall of Fame",
                Help = "The teams that beat the Champion. Pick a team to see who was in it.",
                Build = build,
            };
        }

        // Gen 1: 50 teams of species, level and nickname, plus how many times you've won.
        private static List<Part> Fame1(SAV1 w)
        {
            const int teamCount = HallOfFameReader1.TeamCount, slots = HallOfFameReader1.SlotsPerTeam;
            int lang = w.Language;
            var options = SpeciesOptions(151);

            bool Empty(int t, int s) => w.HallOfFame.GetEntity(t, s).IsEmpty;
            ushort Species(int t, int s) { var e = w.HallOfFame.GetEntity(t, s); return e.IsEmpty ? (ushort)0 : e.Species; }
            int Count(int t) => w.HallOfFame.GetTeamMemberCount(t);
            bool Nicknamed(ushort sp, string nick) => nick != DefaultName(sp, lang, 1);
            string Member(int t, int s)
            {
                var e = w.HallOfFame.GetEntity(t, s);
                if (e.IsEmpty)
                    return Hide();
                var sp = e.Species;
                var nick = e.Nickname;
                return Describe(sp, e.Level, nick, Nicknamed(sp, nick));
            }

            var teams = new List<Entry>();
            var members = new List<(Entry E, int T, int S)>();

            void Refresh()
            {
                for (int t = 0; t < teams.Count; t++)
                {
                    try
                    {
                        int n = Count(t);
                        teams[t].Name = TeamName(t, n);
                        teams[t].Sub = n == 0 ? null : string.Join(", ", Enumerable.Range(0, n).Select(s => SpeciesName(Species(t, s))));
                    }
                    catch { teams[t].Name = $"Team {t + 1}"; teams[t].Sub = null; }
                }
                foreach (var (e, t, s) in members)
                {
                    try
                    {
                        var m = w.HallOfFame.GetEntity(t, s);
                        if (m.IsEmpty)
                        {
                            e.Name = "Empty spot";
                            e.Sub = null;
                            continue;
                        }
                        var sp = m.Species;
                        var nick = m.Nickname;
                        e.Name = SpeciesName(sp);
                        e.Sub = Nicknamed(sp, nick) ? $"“{nick}” · Level {m.Level}" : $"Level {m.Level}";
                    }
                    catch { e.Name = $"Pokémon {s + 1}"; e.Sub = null; }
                }
            }

            void SetSpecies(int t, int s, int k)
            {
                var e = w.HallOfFame.GetEntity(t, s);
                if (k is <= 0 or > 151)
                {
                    e.Clear();
                    Refresh();
                    return;
                }
                bool wasEmpty = e.IsEmpty;
                bool keepNick = !wasEmpty && Nicknamed(e.Species, e.Nickname);
                e.Species = (ushort)k;
                if (e.Level == 0)
                    e.Level = 5;
                if (!keepNick)
                {
                    var name = DefaultName((ushort)k, lang, 1);
                    if (name.Length > 0 && e.Nickname != name) // keep the hidden bytes when nothing changes
                        e.Nickname = name;
                }
                Refresh();
            }

            for (int t0 = 0; t0 < teamCount; t0++)
            {
                int t = t0;
                var entry = new Entry
                {
                    Name = TeamName(t, 0),
                    Right = () => "",
                    Icon = Pic(() => MonPic(w, Species(t, 0))),
                };
                for (int s0 = 0; s0 < slots; s0++)
                {
                    int s = s0;
                    entry.Fields.Add(Field.Info($"Pokémon {s + 1}", () => Member(t, s)));
                }
                if (t > 0) // like PKHeX: the first team stays
                {
                    entry.Actions.Add(Do("Remove this team", "Teams after it move up one spot.", () =>
                    {
                        if (Count(t) == 0)
                            return "This team is already empty.";
                        w.HallOfFame.Delete(t);
                        Refresh();
                        return "Team removed.";
                    }, confirm: "Remove this team from the Hall of Fame?"));
                }
                teams.Add(entry);
            }

            var edit = new List<Entry>();
            for (int t0 = 0; t0 < teamCount; t0++)
            {
                int t = t0;
                if (Count(t) == 0)
                    continue;
                for (int s0 = 0; s0 < slots; s0++)
                {
                    int s = s0;
                    var e = new Entry
                    {
                        Name = "",
                        Group = $"Team {t + 1}",
                        Right = () => "",
                        Icon = Pic(() => MonPic(w, Species(t, s))),
                        Fields =
                        [
                            Field.Pick("Pokémon", () => Empty(t, s) ? 0 : Species(t, s) is var sp && sp is > 0 and <= 151 ? sp : -1,
                                k => SetSpecies(t, s, k), options, "Pick Nobody to leave this spot empty."),
                            Field.Number("Level", () => Empty(t, s) ? 0 : w.HallOfFame.GetEntity(t, s).Level, v =>
                            {
                                var m = w.HallOfFame.GetEntity(t, s);
                                if (m.IsEmpty)
                                    return;
                                m.Level = (byte)Math.Clamp(v, 1, 100);
                                Refresh();
                            }, 100, min: 1),
                            Field.Text("Nickname", () => Empty(t, s) ? "" : w.HallOfFame.GetEntity(t, s).Nickname, v =>
                            {
                                var m = w.HallOfFame.GetEntity(t, s);
                                if (m.IsEmpty || m.Nickname == v)
                                    return;
                                m.Nickname = v;
                                Refresh();
                            }, w.Japanese ? 5 : 10),
                        ],
                    };
                    members.Add((e, t, s));
                    edit.Add(e);
                }
            }
            Refresh();

            var parts = new List<Part>
            {
                new ListPart("Teams", teams,
                [
                    Do("Clear the whole Hall of Fame", "Every team is taken out.", () =>
                    {
                        w.HallOfFame.Clear();
                        w.HallOfFameCount = 0;
                        Refresh();
                        return "The Hall of Fame is empty now.";
                    }, confirm: "Take every team out of the Hall of Fame?"),
                ], "Find a team or Pokémon"),
            };
            if (edit.Count > 0)
                parts.Add(new ListPart("Change a Pokémon", edit, search: "Find a Pokémon"));
            parts.Add(new FieldsPart("Wins",
            [
                Field.Number("Times you've beaten the Champion", () => w.HallOfFameCount, v => w.HallOfFameCount = (byte)v, 255,
                    "The number the game shows in the Hall of Fame."),
            ]));
            return parts;
        }

        // Gen 3: 50 teams of species, level and nickname (each change is written back right away).
        private static List<Part> Fame3(SAV3 w)
        {
            const int teamCount = 50, slots = 6;
            int lang = w.Language;
            var options = SpeciesOptions(386);

            HallFame3Entry[] All() => HallFame3Entry.GetEntries(w);
            HallFame3PKM Get(int t, int s) => All()[t].GetMember(s);
            void Change(int t, int s, Action<HallFame3PKM> change)
            {
                var all = All();
                change(all[t].GetMember(s));
                HallFame3Entry.SetEntries(w, all);
            }
            int Count(HallFame3Entry team) => Enumerable.Range(0, slots).Count(s => team.GetMember(s).Species != 0);
            bool Nicknamed(HallFame3PKM m) => m.Nickname != DefaultName(m.Species, lang, 3);
            Image? Picture(HallFame3PKM m) => MonPic(w, m.Species, m.DisplayForm(w.Version), m.IsShiny);

            var teams = new List<Entry>();
            var members = new List<(Entry E, int T, int S)>();

            void Refresh()
            {
                HallFame3Entry[] all;
                try { all = All(); }
                catch { return; }
                for (int t = 0; t < teams.Count && t < all.Length; t++)
                {
                    try
                    {
                        var team = all[t];
                        var names = Enumerable.Range(0, slots).Select(team.GetMember).Where(m => m.Species != 0).Select(m => SpeciesName(m.Species)).ToList();
                        teams[t].Name = TeamName(t, names.Count);
                        teams[t].Sub = names.Count == 0 ? null : string.Join(", ", names);
                    }
                    catch { teams[t].Name = $"Team {t + 1}"; teams[t].Sub = null; }
                }
                foreach (var (e, t, s) in members)
                {
                    try
                    {
                        var m = all[t].GetMember(s);
                        e.Name = m.Species == 0 ? "Empty spot" : SpeciesName(m.Species);
                        e.Sub = m.Species == 0 ? null : Nicknamed(m) ? $"“{m.Nickname}” · Level {m.Level}" : $"Level {m.Level}";
                    }
                    catch { e.Name = $"Pokémon {s + 1}"; e.Sub = null; }
                }
            }

            void SetSpecies(int t, int s, int k) => Change(t, s, m =>
            {
                if (k is <= 0 or > 386)
                {
                    m.Data.Clear(); // like PKHeX's Clear button
                    return;
                }
                bool keepNick = m.Species != 0 && Nicknamed(m);
                m.Species = (ushort)k;
                if (m.Level == 0)
                    m.Level = 5;
                if (!keepNick)
                {
                    var name = DefaultName((ushort)k, lang, 3);
                    if (name.Length > 0 && m.Nickname != name)
                        m.Nickname = name;
                }
            });

            var start = All();
            for (int t0 = 0; t0 < teamCount && t0 < start.Length; t0++)
            {
                int t = t0;
                var entry = new Entry
                {
                    Name = TeamName(t, 0),
                    Right = () => "",
                    Icon = Pic(() =>
                    {
                        var team = All()[t];
                        for (int s = 0; s < slots; s++)
                            if (team.GetMember(s) is { Species: not 0 } m)
                                return Picture(m);
                        return null;
                    }),
                };
                for (int s0 = 0; s0 < slots; s0++)
                {
                    int s = s0;
                    entry.Fields.Add(Field.Info($"Pokémon {s + 1}", () => Get(t, s) is { Species: not 0 } m ? Describe(m.Species, m.Level, m.Nickname, Nicknamed(m)) : Hide()));
                }
                entry.Actions.Add(Do("Clear this team", "Everyone in this team is taken out.", () =>
                {
                    var all = All();
                    if (Count(all[t]) == 0)
                        return "This team is already empty.";
                    all[t].Data.Clear();
                    HallFame3Entry.SetEntries(w, all);
                    Refresh();
                    return "Team cleared.";
                }, confirm: "Take everyone out of this team?"));
                teams.Add(entry);
            }

            var edit = new List<Entry>();
            for (int t0 = 0; t0 < teamCount && t0 < start.Length; t0++)
            {
                int t = t0;
                if (Count(start[t]) == 0)
                    continue;
                for (int s0 = 0; s0 < slots; s0++)
                {
                    int s = s0;
                    var e = new Entry
                    {
                        Name = "",
                        Group = $"Team {t + 1}",
                        Right = () => "",
                        Icon = Pic(() => Get(t, s) is { Species: not 0 } m ? Picture(m) : null),
                        Fields =
                        [
                            Field.Pick("Pokémon", () => Get(t, s).Species is var sp && sp <= 386 ? sp : -1, k => { SetSpecies(t, s, k); Refresh(); }, options,
                                "Pick Nobody to leave this spot empty."),
                            Field.Number("Level", () => Get(t, s).Level, v =>
                            {
                                Change(t, s, m => { if (m.Species != 0) m.Level = (int)Math.Clamp(v, 1, 100); });
                                Refresh();
                            }, 100, min: 1),
                            Field.Text("Nickname", () => Get(t, s) is { Species: not 0 } m ? m.Nickname : "", v =>
                            {
                                Change(t, s, m => { if (m.Species != 0 && m.Nickname != v) m.Nickname = v; });
                                Refresh();
                            }, w.Japanese ? 5 : 10),
                        ],
                    };
                    members.Add((e, t, s));
                    edit.Add(e);
                }
            }
            Refresh();

            var parts = new List<Part> { new ListPart("Teams", teams, search: "Find a team or Pokémon") };
            if (edit.Count > 0)
                parts.Add(new ListPart("Change a Pokémon", edit, search: "Find a Pokémon"));
            return parts;
        }

        // Gen 6 (X/Y, Omega Ruby/Alpha Sapphire): 16 teams, shown as they are. Teams after the first can be cleared.
        private static List<Part> Fame6(SAV6 w)
        {
            const int teamCount = HallOfFame6.Entries;
            HallOfFame6 Fame() => ((ISaveBlock6Main)w).HallOfFame;
            bool HasData(int i) { var span = Fame().GetEntry(i); return new HallFame6Index(span[^4..]).HasData; }
            int Count(int i)
            {
                if (!HasData(i))
                    return 0;
                int n = 0;
                for (int k = 0; k < HallOfFame6.PokeCount; k++)
                    if (new HallFame6Entity(Fame().GetEntity(i, k), w.Language).Species != 0)
                        n++;
                return n;
            }
            ushort Species(int i, int k) => HasData(i) ? new HallFame6Entity(Fame().GetEntity(i, k), w.Language).Species : (ushort)0;
            string Move(int m) => m > 0 && m < S.movelist.Length ? S.movelist[m] : "";

            string Member(int i, int k)
            {
                if (!HasData(i))
                    return Hide();
                var e = new HallFame6Entity(Fame().GetEntity(i, k), w.Language);
                if (e.Species == 0)
                    return Hide();
                var text = Describe(e.Species, (int)e.Level, e.Nickname, e.IsNicknamed) + (e.IsShiny ? " · shiny ✨" : "");
                var moves = new[] { e.Move1, e.Move2, e.Move3, e.Move4 }.Select(m => Move(m)).Where(m => m.Length > 0).ToList();
                if (moves.Count > 0)
                    text += "\nKnows " + string.Join(", ", moves);
                if (e.HeldItem > 0)
                    text += "\nHolding " + ItemName(e.HeldItem, w);
                return text;
            }

            var teams = new List<Entry>();
            void Refresh()
            {
                for (int i = 0; i < teams.Count; i++)
                {
                    try
                    {
                        int n = Count(i);
                        teams[i].Name = TeamName(i, n);
                        teams[i].Sub = n == 0 ? null : string.Join(", ", Enumerable.Range(0, HallOfFame6.PokeCount).Select(k => Species(i, k)).Where(sp => sp != 0).Select(sp => SpeciesName(sp)));
                    }
                    catch { teams[i].Name = $"Team {i + 1}"; teams[i].Sub = null; }
                }
            }

            for (int i0 = 0; i0 < teamCount; i0++)
            {
                int i = i0;
                var entry = new Entry
                {
                    Name = TeamName(i, 0),
                    Group = i == 0 ? "Your very first win" : "Your latest wins",
                    Right = () => "",
                    Icon = Pic(() =>
                    {
                        for (int k = 0; k < HallOfFame6.PokeCount; k++)
                            if (Species(i, k) is var sp and not 0)
                            {
                                var e = new HallFame6Entity(Fame().GetEntity(i, k), w.Language);
                                return MonPic(w, sp, e.Form, e.IsShiny);
                            }
                        return null;
                    }),
                };
                entry.Fields.Add(Field.Info("Win number", () => HasData(i) ? new HallFame6Index(Fame().GetEntry(i)[^4..]).ClearIndex.ToString("N0") : Hide()));
                entry.Fields.Add(Field.Info("Date", () =>
                {
                    if (!HasData(i))
                        return Hide();
                    var v = new HallFame6Index(Fame().GetEntry(i)[^4..]);
                    return new DateTime((int)v.Year + 2000, (int)v.Month, (int)v.Day).ToString("MMMM d, yyyy");
                }));
                for (int k0 = 0; k0 < HallOfFame6.PokeCount; k0++)
                {
                    int k = k0;
                    entry.Fields.Add(Field.Info($"Pokémon {k + 1}", () => Member(i, k)));
                }
                if (i > 0) // like PKHeX: the first win can't be cleared
                {
                    entry.Actions.Add(Do("Clear this team", "Teams after it move up one spot.", () =>
                    {
                        if (!HasData(i))
                            return "This team is already empty.";
                        Fame().ClearEntry(i);
                        Refresh();
                        return "Team cleared.";
                    }, confirm: "Take this team out of the Hall of Fame?"));
                }
                teams.Add(entry);
            }
            Refresh();
            return [new ListPart("Teams", teams, search: "Find a team or Pokémon")];
        }

        // Gen 7 (Sun/Moon, Ultra Sun/Ultra Moon): the first team to win and the newest one, species only.
        private static List<Part> Fame7(SAV7 w)
        {
            var options = SpeciesOptions(w.MaxSpeciesID);
            ushort Get(int i) => w.EventWork.Fame.GetEntry(i);
            var list = new List<Entry>();
            void Refresh()
            {
                for (int i = 0; i < list.Count; i++)
                {
                    try { list[i].Name = Get(i) is var sp && sp != 0 ? SpeciesName(sp) : "Empty spot"; }
                    catch { list[i].Name = $"Pokémon {i % 6 + 1}"; }
                }
            }
            for (int i0 = 0; i0 < 12; i0++)
            {
                int i = i0;
                list.Add(new Entry
                {
                    Name = "",
                    Sub = $"Pokémon {i % 6 + 1}",
                    Group = i < 6 ? "Your first team to win" : "Your newest winning team",
                    Right = () => "",
                    Icon = Pic(() => MonPic(w, Get(i))),
                    Fields =
                    [
                        Field.Pick("Pokémon", () => Get(i) is var sp && sp < options.Length ? sp : -1, k =>
                        {
                            w.EventWork.Fame.SetEntry(i, (ushort)Math.Clamp(k, 0, options.Length - 1));
                            Refresh();
                        }, options, "Pick Nobody to leave this spot empty."),
                    ],
                });
            }
            Refresh();
            return [new ListPart("Teams", list, search: "Find a Pokémon")];
        }

        // ───────────────────────── Mailbox ─────────────────────────

        public static ToolDef? Mailbox(SaveFile sav)
        {
            if (sav is not (SAV2 or SAV3 or SAV4 or SAV5))
                return null; // Stadium 2 keeps PKHeX's own window
            return new ToolDef
            {
                Id = "B_MailBox",
                Title = "Mailbox",
                Help = "Letters your Pokémon are holding, and letters kept in the PC.",
                Build = MailParts,
            };
        }

        private sealed class Letter
        {
            public required MailDetail Mail;
            /// <summary>Which letter this is in PKHeX's list (party letters first).</summary>
            public int Index;
            public bool InParty;
            /// <summary>The spot in the PC mailbox (PC letters only).</summary>
            public int BoxSpot;
        }

        private static List<Part> MailParts(SaveFile w)
        {
            var ctx = w.Context;
            var party = w.PartyData;
            var letters = new List<Letter>();
            byte resetLang = 0, resetVer = 0;
            int[] mailItems;

            switch (w)
            {
                case SAV2 s2:
                {
                    int boxSize = Math.Min(10, (int)w.Data[Mail2.GetMailboxOffset(w.Language)]);
                    for (int i = 0; i < 6; i++)
                        letters.Add(new Letter { Mail = new Mail2(s2, i), Index = i, InParty = true });
                    for (int j = 0; j < boxSize; j++)
                        letters.Add(new Letter { Mail = new Mail2(s2, 6 + j), Index = 6 + j, BoxSpot = j });
                    mailItems = [0x9E, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xBB, 0xBC, 0xBD];
                    break;
                }
                case SAV3 s3:
                    for (int i = 0; i < 16; i++)
                        letters.Add(new Letter { Mail = s3.LargeBlock.GetMail(i), Index = i, InParty = i < 6, BoxSpot = i - 6 });
                    mailItems = [121, 122, 123, 124, 125, 126, 127, 128, 129, 130, 131, 132];
                    break;
                case SAV4 s4:
                {
                    for (int i = 0; i < party.Count; i++)
                        letters.Add(new Letter { Mail = new Mail4(((PK4)party[i]).HeldMail.ToArray()), Index = i, InParty = true });
                    for (int j = 0; j < 20; j++)
                        letters.Add(new Letter { Mail = s4.GetMail(j), Index = party.Count + j, BoxSpot = j });
                    var last = letters[^1].Mail;
                    resetVer = last.AuthorVersion;
                    resetLang = last.AuthorLanguage;
                    mailItems = [137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148];
                    break;
                }
                case SAV5 s5:
                {
                    for (int i = 0; i < party.Count; i++)
                        letters.Add(new Letter { Mail = new Mail5(((PK5)party[i]).HeldMail.ToArray()), Index = i, InParty = true });
                    for (int j = 0; j < 20; j++)
                        letters.Add(new Letter { Mail = s5.GetMail(j), Index = party.Count + j, BoxSpot = j });
                    var last = letters[^1].Mail;
                    resetVer = last.AuthorVersion;
                    resetLang = last.AuthorLanguage;
                    mailItems = [137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148];
                    break;
                }
                default:
                    return [];
            }

            bool IsMail(int item) => mailItems.Contains(item);
            int ItemOf(MailDetail m) => ctx is EntityContext.Gen2 or EntityContext.Gen3
                ? m.MailType
                : m.MailType is >= 0 and < 12 ? mailItems[m.MailType] : 0;
            // Gen 4/5 letters have no reliable "empty" mark (an all-zero letter reads as kind 0),
            // so there a letter only counts when someone wrote it or a Pokémon is holding it.
            bool Has(Letter l) => l.Mail.IsEmpty != true
                && (ctx is not (EntityContext.Gen4 or EntityContext.Gen5) || Author(l).Length > 0 || Holders(l).Count > 0);

            /// <summary>The party spots holding this letter (like PKHeX: the letter's own spot, or in Gen 3 the matching mail number).</summary>
            List<int> Holders(Letter l)
            {
                var result = new List<int>();
                if (!l.InParty)
                    return result;
                var now = w.PartyData;
                for (int j = 0; j < now.Count; j++)
                {
                    var pk = now[j];
                    bool match = ctx == EntityContext.Gen3 ? pk is PK3 p3 && p3.HeldMailID == l.Index : j == l.Index;
                    if (match && IsMail(pk.HeldItem))
                        result.Add(j);
                }
                return result;
            }

            string Where(Letter l)
            {
                if (!l.InParty)
                    return $"PC mailbox, spot {l.BoxSpot + 1}";
                var who = Holders(l);
                if (who.Count == 0)
                    return ctx == EntityContext.Gen3 || l.Index >= w.PartyCount ? "Not held by anyone right now" : $"Team spot {l.Index + 1}";
                var pk = w.GetPartySlotAtIndex(who[0]);
                return $"Held by {SpeciesName(pk.Species)} (team spot {who[0] + 1})";
            }

            string Author(Letter l) => l.Mail.AuthorName.Trim();

            void Name(Entry e, Letter l)
            {
                try
                {
                    e.Name = !Has(l) ? "Empty" : Author(l).Length > 0 ? $"Letter from {Author(l)}" : "A letter";
                    e.Sub = Where(l);
                }
                catch { e.Name = "Letter"; e.Sub = null; }
            }

            void WriteBack(Letter l)
            {
                switch (w)
                {
                    case SAV2:
                    {
                        l.Mail.CopyTo(w);
                        // The game keeps a second copy of the mail: update it like PKHeX does.
                        var data = w.Data;
                        int size = Mail2.GetMailSize(w.Language);
                        int ofs = 0x600;
                        int len = size * 6;
                        data.Slice(ofs, len).CopyTo(data.Slice(ofs + len, len));
                        ofs += len << 1;
                        data[ofs] = (byte)Math.Min(10, (int)data[ofs]);
                        len = (size * 10) + 1;
                        data.Slice(ofs, len).CopyTo(data.Slice(ofs + len, len));
                        break;
                    }
                    case SAV3:
                        l.Mail.CopyTo(w);
                        break;
                    case SAV4 when l.InParty:
                    {
                        var pk = (PK4)w.GetPartySlotAtIndex(l.Index);
                        l.Mail.CopyTo(pk);
                        w.SetPartySlotAtIndex(pk, l.Index);
                        break;
                    }
                    case SAV5 when l.InParty:
                    {
                        var pk = (PK5)w.GetPartySlotAtIndex(l.Index);
                        l.Mail.CopyTo(pk);
                        w.SetPartySlotAtIndex(pk, l.Index);
                        break;
                    }
                    default:
                        l.Mail.CopyTo(w);
                        break;
                }
            }

            var entries = new List<Entry>();
            foreach (var letter in letters)
            {
                var l = letter;
                var e = new Entry
                {
                    Name = "",
                    Group = l.InParty ? "Held by your Pokémon" : "PC mailbox",
                    Right = () => "",
                    Icon = Pic(() => Has(l) && ItemOf(l.Mail) is var item and > 0 ? ItemIcon(w, item)() : null),
                };
                e.Fields.Add(Field.Info("Letter", () => Has(l) ? Hide() : "There's no letter here."));
                e.Fields.Add(Field.Info("Kind of letter", () => Has(l) && ItemOf(l.Mail) is var item and > 0 ? ItemName(item, w) : Hide()));
                e.Fields.Add(Field.Info("From", () => Has(l) && Author(l).Length > 0 ? Author(l) : Hide()));
                if (ctx == EntityContext.Gen2)
                {
                    e.Fields.Add(Field.Info("Message", () =>
                    {
                        if (!Has(l))
                            return Hide();
                        var text = string.Join("\n", new[] { l.Mail.GetMessage(false).Trim(), l.Mail.GetMessage(true).Trim() }.Where(s => s.Length > 0));
                        return text.Length > 0 ? text : Hide();
                    }));
                }
                e.Fields.Add(Field.Info("Where it is", () => Where(l)));
                e.Actions.Add(Do("Throw this letter away", l.InParty ? "Your Pokémon stops holding it, too." : "It's gone from the PC mailbox.", () =>
                {
                    if (!Has(l))
                        return "There's no letter here to throw away.";
                    if (l.InParty)
                    {
                        foreach (var j in Holders(l))
                        {
                            var pk = w.GetPartySlotAtIndex(j);
                            pk.HeldItem = 0;
                            if (pk is PK3 p3)
                                p3.HeldMailID = -1;
                            w.SetPartySlotAtIndex(pk, j);
                        }
                    }
                    switch (l.Mail)
                    {
                        case Mail4 m4: BlankMail4(m4, resetLang, resetVer); break;
                        case Mail5 m5: m5.SetBlank(resetLang, resetVer); break;
                        default: l.Mail.SetBlank(); break;
                    }
                    WriteBack(l);
                    foreach (var x in entries)
                        Name(x, letters[entries.IndexOf(x)]);
                    return "The letter is gone.";
                }, confirm: "Throw this letter away? It can't be read again after you save."));
                Name(e, l);
                entries.Add(e);
            }
            return [new ListPart("Letters", entries, search: "Find a letter")];
        }

        /// <summary>
        /// An empty Gen 4 letter, the same as a brand-new one (<c>new Mail4(lang, version)</c>): "no letter" is kind 0xFF.
        /// (Mail4.SetBlank alone leaves kind 0, which reads back as a blank Grass Mail.)
        /// </summary>
        private static void BlankMail4(Mail4 m, byte lang, byte version)
        {
            m.SetBlank(lang, version);
            m.MailType = 0xFF;
            m.AuthorName = string.Empty;
            for (int i = 0; i < 3; i++)
                m.SetAppearSpecies(i, ushort.MaxValue);
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 4; x++)
                    m.SetMessage(y, x, x == 1 ? (ushort)0 : ushort.MaxValue);
        }

        // ───────────────────────── Mystery Gifts ─────────────────────────

        public static ToolDef? Gifts(SaveFile sav)
        {
            if (sav is not IMysteryGiftStorageProvider || sav.Generation is < 4 or > 7)
                return null; // PKHeX's own window only knows Gen 4–7 gift albums
            return new ToolDef
            {
                Id = "B_OpenWondercards",
                Title = "Mystery Gifts",
                Help = "Gifts waiting to be picked up, and the gifts you've already received.",
                Build = GiftParts,
            };
        }

        private static List<Part> GiftParts(SaveFile w)
        {
            var cards = ((IMysteryGiftStorageProvider)w).MysteryGiftStorage;
            var flags = cards as IMysteryGiftFlags;
            bool hgss = w is SAV4HGSS;
            bool gen4 = cards is MysteryBlock4;

            // Gen 5 keeps its gifts scrambled: every read or write unscrambles them, so scramble them again right after.
            T Use<T>(Func<T> f)
            {
                try { return f(); }
                finally { if (cards is MysteryBlock5 b5) b5.EndAccess(); }
            }
            void Do5(Action f) => Use(() => { f(); return 0; });

            int count = cards.GiftCountMax;
            var album = Use(() =>
            {
                var a = new DataMysteryGift[hgss ? count + 1 : count];
                for (int i = 0; i < count; i++)
                    a[i] = cards.GetMysteryGift(i);
                if (w is SAV4HGSS s4)
                    a[^1] = s4.LockCapsuleSlot;
                return a;
            });

            // Like PKHeX's Save button: writes the whole album (and Gen 4's extra bookkeeping) into the save.
            void Commit() => Do5(() =>
            {
                if (cards is MysteryBlock4 b4)
                {
                    b4.IsDeliveryManActive = album.Any(g => !g.IsEmpty);
                    MysteryBlock4.UpdateSlotPGT(album, hgss);
                    if (w is SAV4HGSS h)
                        h.LockCapsuleSlot = (PCD)album[^1];
                }
                for (int i = 0; i < count; i++)
                    cards.SetMysteryGift(i, album[i]);
            });

            // PKHeX can't tell what kind of gift this is (for example, the made-up data in PKHeX's empty practice saves).
            bool Unreadable(DataMysteryGift g)
            {
                try { return !g.IsEmpty && g.GetDescription().Any(l => l.Contains("Unknown Mystery Gift Type")); }
                catch { return true; }
            }

            string Title(DataMysteryGift g)
            {
                if (g.IsEmpty)
                    return "Empty";
                if (Unreadable(g))
                    return "Unreadable gift";
                string title = "";
                try { title = g.CardTitle.Replace('　', ' ').Trim(); }
                catch { }
                if (title.Length > 0)
                    return title;
                try
                {
                    if (g.IsEntity && g.Species != 0)
                        return SpeciesName(g.Species);
                    if (g.IsItem && g.ItemID > 0)
                        return ItemName(g.ItemID, w);
                }
                catch { }
                return "A gift";
            }

            string What(DataMysteryGift g)
            {
                if (g.IsEmpty)
                    return "Nothing here";
                if (Unreadable(g))
                    return "PKHeX can't read what's in this spot";
                string what = "A special gift";
                try
                {
                    if (g.IsEntity && g.Species != 0)
                        what = (g.IsEgg ? "An Egg: " : "A Pokémon: ") + SpeciesName(g.Species);
                    else if (g.IsItem && g.ItemID > 0)
                        what = "An item: " + ItemName(g.ItemID, w) + (g.Quantity > 1 ? $" ×{g.Quantity}" : "");
                }
                catch { }
                try
                {
                    if (g is not WR7 && g.GiftUsed)
                        what += " · already collected";
                }
                catch { }
                return what;
            }

            string? Group(int i) => !gen4 ? null : i < 8 ? "Gifts the delivery man will hand over" : i < 11 ? "Wonder Cards" : "Lock Capsule";

            Image? GiftPic(DataMysteryGift g)
            {
                if (g.IsEmpty)
                    return null;
                if (g.IsEntity && g.Species != 0)
                    return MonPic(w, g.Species, g.Form, g.IsShiny);
                if (g.IsItem && g.ItemID > 0)
                    return ItemIcon(w, g.ItemID)();
                return null;
            }

            var slots = new List<Entry>();
            var received = new List<Entry>();
            var receivedIds = new List<int>();

            string? CardWith(int id)
            {
                foreach (var g in album)
                {
                    try
                    {
                        if (!g.IsEmpty && g.CardID == id)
                            return Title(g);
                    }
                    catch { }
                }
                return null;
            }

            Entry ReceivedEntry(int id)
            {
                var e = Toggle($"Gift card {id}", () => Use(() => flags!.GetMysteryGiftReceivedFlag(id)), v => Do5(() => flags!.SetMysteryGiftReceivedFlag(id, v)),
                    on: "Received", off: "Not received");
                e.Sub = CardWith(id);
                e.Search = id.ToString();
                return e;
            }

            void AddReceived(int id)
            {
                if (receivedIds.Contains(id))
                    return;
                int at = receivedIds.FindIndex(x => x > id);
                if (at < 0)
                    at = receivedIds.Count;
                receivedIds.Insert(at, id);
                received.Insert(at, ReceivedEntry(id));
            }

            void Refresh()
            {
                for (int i = 0; i < slots.Count && i < album.Length; i++)
                {
                    try
                    {
                        slots[i].Name = Title(album[i]);
                        slots[i].Sub = What(album[i]);
                    }
                    catch { slots[i].Name = $"Spot {i + 1}"; slots[i].Sub = null; }
                }
                for (int i = 0; i < received.Count; i++)
                    received[i].Sub = CardWith(receivedIds[i]);
            }

            int FirstEmpty(DataMysteryGift gift, int end)
            {
                for (int i = 0; i < end; i++)
                {
                    if (album[i].IsEmpty && album[i].Type == gift.Type)
                        return i;
                }
                return -1;
            }

            string? AddFromFile()
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "Pick a Mystery Gift file",
                    Filter = (w.Generation switch
                    {
                        4 => "Gift files|*.pgt;*.pcd;*.wc4",
                        5 => "Gift files|*.pgf",
                        6 => "Gift files|*.wc6;*.wc6full",
                        _ => w is SAV7b ? "Gift files|*.wr7" : "Gift files|*.wc7;*.wc7full",
                    }) + "|All files|*.*",
                };
                if (dlg.ShowDialog() != DialogResult.OK)
                    return Act.Nothing;
                var path = dlg.FileName;
                var info = new FileInfo(path);
                if (!MysteryGift.IsMysteryGift(info.Length))
                    return "That file isn't a Mystery Gift.";
                var gift = MysteryGift.GetMysteryGift(File.ReadAllBytes(path), Path.GetExtension(path));
                if (gift is null)
                    return "That file isn't a Mystery Gift.";
                if (!gift.IsCardCompatible(w, out var why))
                    return "This gift doesn't fit this game." + (string.IsNullOrWhiteSpace(why) ? "" : $"\n\nWhat PKHeX said: {why}");

                int end = hgss ? album.Length - 1 : album.Length; // the Lock Capsule has its own spot
                int index;
                if (gift is PCD { IsLockCapsule: true })
                {
                    if (!hgss)
                        return "The Lock Capsule only works in HeartGold and SoulSilver.";
                    index = album.Length - 1;
                    if (!album[index].IsEmpty)
                        return "There's already a Lock Capsule here. Throw it away first.";
                }
                else
                {
                    index = FirstEmpty(gift, end);
                    if (index < 0 && gift is PCD { CanConvertToPGT: true } pcd)
                    {
                        // Like PKHeX: a Wonder Card can go in as just its gift when the card spots are full.
                        var inner = pcd.Gift;
                        index = FirstEmpty(inner, end);
                        if (index >= 0)
                            gift = inner;
                    }
                    if (index < 0)
                        return "There's no empty spot for this gift. Throw one away first.";
                }

                album[index] = gift.Clone();
                Commit();
                int id = gift.CardID;
                if (flags is not null && id > 0 && id < flags.MysteryGiftReceivedFlagMax)
                {
                    Do5(() => flags.SetMysteryGiftReceivedFlag(id, true));
                    AddReceived(id);
                }
                Refresh();
                return $"Added “{Title(album[index])}” to spot {index + 1}.";
            }

            for (int i0 = 0; i0 < album.Length; i0++)
            {
                int i = i0;
                var e = new Entry
                {
                    Name = "",
                    Group = Group(i),
                    Right = () => "",
                    Icon = Pic(() => GiftPic(album[i])),
                    Fields =
                    [
                        Field.Info("What's inside", () => album[i].IsEmpty ? "This spot is empty."
                            : Unreadable(album[i]) ? "PKHeX can't tell what kind of gift this is. Throwing it away makes room for a real one."
                            : string.Join("\n", album[i].GetDescription())),
                    ],
                };
                e.Actions.Add(Do("Throw this gift away", "Gifts after it move up one spot.", () =>
                {
                    if (album[i].IsEmpty)
                        return "This spot is already empty.";
                    album[i].Clear();
                    // Like PKHeX: move the empty spot down past the gifts of the same kind after it.
                    // (The Lock Capsule's own spot never takes part.)
                    int end = hgss ? album.Length - 1 : album.Length;
                    int k = i;
                    while (k < end - 1)
                    {
                        if (album[k + 1].IsEmpty || album[k + 1].Type != album[k].Type)
                            break;
                        (album[k], album[k + 1]) = (album[k + 1], album[k]);
                        k++;
                    }
                    Commit();
                    Refresh();
                    return "The gift is gone.";
                }, confirm: "Throw this gift away? It can't be picked up after you save."));
                slots.Add(e);
            }

            if (flags is not null)
            {
                Use(() =>
                {
                    for (int id = 1; id < flags.MysteryGiftReceivedFlagMax; id++)
                        if (flags.GetMysteryGiftReceivedFlag(id))
                            AddReceived(id);
                    return 0;
                });
            }
            Refresh();

            var parts = new List<Part>
            {
                new ListPart("Gifts", slots,
                [
                    Do("Add a gift from a file…", "Puts it in the first empty spot.", AddFromFile, repeat: true),
                ], "Find a gift"),
            };
            if (flags is not null)
            {
                parts.Add(new ListPart("Received", received,
                [
                    Do("Forget every received gift", "The game will let you get them again.", () =>
                    {
                        Do5(flags.ClearReceivedFlags);
                        if (gen4)
                            Commit(); // puts back the delivery man's own flag, like PKHeX
                        return "Every gift is marked as not received.";
                    }, confirm: "Mark every gift as not received?"),
                ], "Find a gift card"));
            }
            return parts;
        }
    }
}
