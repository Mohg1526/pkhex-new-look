using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// More: everything else PKHeX can change in this game's save (Pokédex, story progress, Hall of Fame, mini-games…),
/// with plain names and a line saying what each one is. Each opens PKHeX's own window, dressed in the new look.
/// </summary>
internal sealed class ToolsScreen : Screen
{
    internal readonly record struct Info(string Title, string Text, int Group);

    private static readonly string[] Groups = ["Your adventure", "Mini-games and extras", "For experts"];

    // PKHeX's button name → a plain name, what it's for, and which group it goes in.
    internal static readonly Dictionary<string, Info> Known = new()
    {
        ["B_OpenPokedex"] = new("Pokédex", "Which Pokémon you've seen and caught", 0),
        ["B_OpenEventFlags"] = new("Story progress", "Events, gifts and choices in the story", 0),
        ["B_OpenHallofFame"] = new("Hall of Fame", "The teams that beat the champion", 0),
        ["B_OpenBoxLayout"] = new("Box names and pictures", "Rename boxes, change their wallpaper", 0),
        ["B_OpenWondercards"] = new("Mystery Gifts", "Gifts waiting for you or already received", 0),
        ["B_Roamer"] = new("Roaming Pokémon", "Legendaries that wander the region", 0),
        ["B_OpenMiscEditor"] = new("Other game details", "Places visited, records and odds and ends", 0),
        ["B_OpenRTCEditor"] = new("Game clock", "The clock berries and events run on", 0),
        ["B_Raids"] = new("Raid dens", "Raid battles out in the world", 0),
        ["B_RaidsSevenStar"] = new("7-star raids", "Special seven-star Tera Raid battles", 0),
        ["B_RaidsDLC1"] = new("Raid dens: first expansion", "Raids in the first DLC area", 0),
        ["B_RaidsDLC2"] = new("Raid dens: second expansion", "Raids in the second DLC area", 0),
        ["B_OpenFashion"] = new("Clothes", "The outfits your trainer owns", 0),
        ["B_OpenSecretBase"] = new("Secret bases", "Your secret base and its decorations", 0),
        ["B_OpenFriendSafari"] = new("Friend Safari", "Which Pokémon show up in the Friend Safari", 0),
        ["B_OpenOPowers"] = new("O-Powers", "Boosts you can share with other players", 0),
        ["B_MailBox"] = new("Mailbox", "Letters you've kept", 0),
        ["B_OpenPokepuffs"] = new("Poké Puffs", "Treats for Pokémon-Amie", 1),
        ["B_OpenPokeBeans"] = new("Poké Beans", "Beans for Poké Pelago", 1),
        ["B_OpenBerryField"] = new("Berry fields", "Berries growing in your fields", 1),
        ["B_OpenPokeblocks"] = new("Pokéblocks", "Treats for contests", 1),
        ["B_OpenSuperTraining"] = new("Super Training", "Training records and bags", 1),
        ["B_OpenHoneyTreeEditor"] = new("Honey trees", "Which Pokémon come to the honey trees", 1),
        ["B_OpenGeonetEditor"] = new("Geonet", "Places you've traded with on the globe", 1),
        ["B_OpenUnityTowerEditor"] = new("Unity Tower", "Countries on the Unity Tower globe", 1),
        ["B_OpenJoinAvenueEditor"] = new("Join Avenue", "Your avenue's shops and visitors", 1),
        ["B_OpenMedalsEditor"] = new("Medals", "The medals you've earned", 1),
        ["B_OpenGlobalLink"] = new("Global Link", "Pokémon Dream World items and visits", 1),
        ["B_OpenChatterEditor"] = new("Chatot's voice", "The sound Chatot's Chatter makes", 1),
        ["B_OpenGear"] = new("Battle Revolution gear", "Outfits for your Battle Revolution trainer", 1),
        ["B_OpenBattlePass"] = new("Battle passes", "Battle Revolution passes and teams", 1),
        ["B_OpenApricorn"] = new("Apricorns", "Apricorns for Kurt's special Poké Balls", 1),
        ["B_OpenPokeathlon"] = new("Pokéathlon", "Pokéathlon points and records", 1),
        ["B_FestivalPlaza"] = new("Festival Plaza", "Your plaza, its rank and facilities", 1),
        ["B_CellsStickers"] = new("Zygarde Cells", "Cells and stickers you've collected", 1),
        ["B_Poffins"] = new("Poffins", "Treats for contests", 1),
        ["B_OpenSealStickers"] = new("Ball stickers", "Stickers for Poké Ball capsules", 1),
        ["B_OpenUGSEditor"] = new("Underground", "Underground records and items", 1),
        ["B_Donuts"] = new("Donuts", "Donuts you've made", 1),
        ["B_DLC"] = new("Musicals and C-Gear", "Downloaded skins and musicals", 1),
        ["B_OpenLinkInfo"] = new("Pokémon Link", "Gifts from Pokémon Link", 1),
        ["B_LinkInfo"] = new("Pokémon Link", "Gifts from Pokémon Link", 1),
        ["B_OUTPasserby"] = new("Passersby", "Players you passed in the street", 1),
        ["B_JPEG"] = new("Save the last photo", "Keep the picture from your game", 1),
        ["B_OpenTrainerInfo"] = new("PKHeX's trainer window", "Badges, records and everything else", 2),
        ["B_OpenItemPouch"] = new("PKHeX's bag window", "The bag as a table, with every option", 2),
        ["B_Blocks"] = new("All save data", "Every piece of the save, raw", 2),
        ["B_VerifyCHK"] = new("Check this save", "Look for damage in the save file", 2),
        ["B_OtherSlots"] = new("Other Pokémon slots", "Pokémon kept outside the boxes", 2),
        ["B_ConvertKorean"] = new("Korean save", "Convert between Korean and other saves", 2),
    };

    /// <summary>Whether a tool belongs on this screen (everything does, but PKHeX might add buttons later).</summary>
    public static bool Listed(string id) => id.StartsWith("B_");

    /// <summary>
    /// Whether PKHeX offers this editor for this save: the same rules PKHeX itself uses to show its buttons.
    /// (PKHeX's own buttons can't be asked: they sit on a tab hidden behind the new look.)
    /// </summary>
    public static bool Shows(string id, SaveFile sav)
    {
        bool real = sav.State.Exportable && sav is not BulkStorage;
        return id switch
        {
            "B_OpenTrainerInfo" => sav.HasParty || sav is SAV7b,
            "B_OpenItemPouch" => (sav.HasParty && sav is not SAV4BR) || sav is SAV7b,
            "B_VerifyCHK" => sav.State.Exportable,
            _ when !real => false,
            "B_ConvertKorean" => sav is SAV4,
            "B_OpenPokeblocks" => sav is SAV6AO,
            "B_OpenSecretBase" => sav is SAV6AO or SAV3 { LargeBlock: ISaveBlock3LargeHoenn },
            "B_OpenPokepuffs" or "B_JPEG" or "B_OpenLinkInfo" or "B_OpenSuperTraining" or "B_OUTPasserby" or "B_OpenOPowers" => sav is ISaveBlock6Main,
            "B_OpenBoxLayout" => sav is IBoxDetailName,
            "B_OpenWondercards" => sav is IMysteryGiftStorageProvider,
            "B_OpenHallofFame" => sav is ISaveBlock6Main or SAV7 or SAV3 { IsMisconfiguredSize: false } or SAV1,
            "B_OpenPokedex" => sav.HasPokeDex,
            "B_OpenBerryField" or "B_OpenFriendSafari" => sav is SAV6XY,
            "B_OpenEventFlags" => sav is IEventFlag37 or IEventFlagProvider37 or SAV1 or SAV2 or SAV8BS or SAV7b or SAV9ZA,
            "B_DLC" => sav.Generation == 5,
            "B_OpenPokeBeans" or "B_CellsStickers" or "B_FestivalPlaza" => sav is SAV7,
            "B_OtherSlots" => sav is SAV1StadiumJ or SAV1Stadium or SAV2Stadium,
            "B_OpenMiscEditor" => sav is SAV2 { Version: GameVersion.C } or SAV3 or SAV4 or SAV5 or SAV8BS,
            "B_Roamer" => sav is SAV3 or SAV6XY,
            "B_OpenHoneyTreeEditor" => sav is SAV4Sinnoh,
            "B_OpenUGSEditor" => sav is SAV4Sinnoh or SAV8BS,
            "B_OpenGeonetEditor" => sav is SAV4,
            "B_OpenGlobalLink" or "B_OpenUnityTowerEditor" => sav is SAV5,
            "B_OpenJoinAvenueEditor" or "B_OpenMedalsEditor" => sav is SAV5B2W2,
            "B_OpenChatterEditor" => sav is SAV4 or SAV5,
            "B_OpenBattlePass" or "B_OpenGear" => sav is SAV4BR,
            "B_OpenSealStickers" or "B_Poffins" => sav is SAV8BS,
            "B_OpenApricorn" or "B_OpenPokeathlon" => sav is SAV4HGSS,
            "B_OpenRTCEditor" => (sav.Generation == 2 && sav is not SAV2Stadium) || sav is SAV3 { SmallBlock: ISaveBlock3SmallHoenn },
            "B_MailBox" => sav is SAV2 or SAV2Stadium or SAV3 or SAV4 or SAV5,
            "B_Raids" => sav is SAV8SWSH or SAV9SV,
            "B_RaidsSevenStar" => sav is SAV9SV,
            "B_RaidsDLC1" => sav is SAV8SWSH { SaveRevision: >= 1 } or SAV9SV { SaveRevision: >= 1 },
            "B_RaidsDLC2" => sav is SAV8SWSH { SaveRevision: >= 2 } or SAV9SV { SaveRevision: >= 2 },
            "B_Blocks" => true,
            "B_OpenFashion" => sav is SAV9SV or SAV9ZA,
            "B_Donuts" => sav is SAV9ZA { SaveRevision: >= 1 },
            _ => false,
        };
    }

    private readonly List<(GameTool Tool, Info Info, Pill Pill)> tiles = [];
    private readonly Label[] heads = Groups.Select(g => W.L(g, 15, 2, Theme.Muted)).ToArray();
    private readonly Label intro = W.L("", 14, 1, Theme.Muted);

    public override string Section => "more";

    public ToolsScreen(Shell shell) : base(shell)
    {
        intro.Text = Shell.HasRealSave
            ? "Everything else in this game's save. Pick one to see it and change it. Changes go into your save when you press \"Save to my game\"."
            : "No game save is open, so there's only a little here. Open your game's save (\"Open my save\" at the top right) to see its Pokédex, story progress, Hall of Fame and more.";
        Body.Controls.Add(intro);
        Body.Controls.AddRange(heads);
        Build();
    }

    private void Build()
    {
        foreach (var t in tiles)
        {
            Body.Controls.Remove(t.Pill);
            t.Pill.Dispose();
        }
        tiles.Clear();
        foreach (var tool in Shell.Host.GameTools().Where(t => Listed(t.Id)))
        {
            var info = Known.TryGetValue(tool.Id, out var k) ? k : new Info(Clean(tool.Text), "Opens PKHeX's window for this", 2);
            if (tiles.Any(x => x.Info.Title == info.Title))
                continue;
            var pill = new Pill(info.Title, PillKind.Light)
            {
                Sub = info.Text,
                FontPx = 16,
                Align = StringAlignment.Near,
                Radius = 14,
                Height = 66,
                AccessibleName = $"{info.Title}: {info.Text}",
            };
            var id = tool.Id;
            var name = info.Title;
            pill.Click += (_, _) =>
            {
                if (Tools.Find(id, SAV) is { } page)
                {
                    pill.Pulse();
                    Shell.Go(new KitScreen(Shell, page), pill.RectangleToScreen(pill.ClientRectangle));
                }
                else if (Shell.OpenTool(id, name))
                    pill.Pulse();
            };
            tiles.Add((tool, info, pill));
            Body.Controls.Add(pill);
        }
        Body.PerformLayout();
    }

    private static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? "Other" : text.Replace("\r", " ").Replace("\n", " ").Trim();

    public IReadOnlyList<string> TileTitles => tiles.Select(t => t.Info.Title).ToList();

    public override void OnShown() => Body.Invalidate(true);

    protected override void LayoutBody()
    {
        var a = Area;
        intro.MaximumSize = new Size(Math.Min(a.Width, 900), 0);
        intro.Location = new Point(a.X, a.Y);
        int y = intro.Bottom + 18, gap = 14;
        int cols = a.Width >= 1100 ? 4 : a.Width >= 760 ? 3 : 2;
        int rowsNeeded = 0;
        for (int g = 0; g < Groups.Length; g++)
            rowsNeeded += (tiles.Count(t => t.Info.Group == g) + cols - 1) / cols;
        int h = rowsNeeded == 0 ? 66 : Math.Clamp((a.Bottom - y - Groups.Length * 40) / Math.Max(1, rowsNeeded) - gap, 52, 66);
        int w = (a.Width - (cols - 1) * gap) / cols;
        for (int g = 0; g < Groups.Length; g++)
        {
            var group = tiles.Where(t => t.Info.Group == g).ToList();
            heads[g].Visible = group.Count > 0;
            if (group.Count == 0)
                continue;
            heads[g].Location = new Point(a.X + 2, y);
            y = heads[g].Bottom + 8;
            for (int i = 0; i < group.Count; i++)
            {
                int c = i % cols, r = i / cols;
                group[i].Pill.SetBounds(a.X + c * (w + gap), y + r * (h + gap), w, h);
            }
            y += (group.Count + cols - 1) / cols * (h + gap) + 8;
        }
    }
}
