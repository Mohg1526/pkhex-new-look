using System.Reflection;
using System.Text.Json;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>Power, accuracy and a short description for a move (from Pokémon Showdown's data).</summary>
internal sealed record MoveDetail(int Category, int Power, int Accuracy, int Priority, bool Contact, string Text)
{
    public string Kind => Category switch { 0 => "Physical", 1 => "Special", _ => "Status" };
    public string PowerText => Power > 0 ? Power.ToString() : "—";
    public string AccuracyText => Accuracy > 0 ? $"{Accuracy}%" : "Never misses";
}

/// <summary>How often players use each move, item and ability on one Pokémon (percent of teams).</summary>
internal sealed record UsageInfo(IReadOnlyList<(int Id, double Pct)> Moves, IReadOnlyList<(int Id, double Pct)> Items, IReadOnlyList<(int Id, double Pct)> Abilities, string Source);

/// <summary>
/// Reads the battle data file built into the plugin (Data/battle-data.json): Smogon usage stats and
/// Pokémon Showdown move/item data, already matched to PKHeX's numbering. PKHeX never goes online for it.
/// </summary>
internal static class BattleData
{
    private static Dictionary<int, MoveDetail>? MovesById;
    private static Dictionary<int, string>? ItemText;
    private static Dictionary<int, string>? AbilityText;
    private static Dictionary<string, Dictionary<string, UsageInfo>>? Usage;
    private static readonly object Gate = new();

    private static void Load()
    {
        if (MovesById is not null)
            return;
        lock (Gate)
        {
            if (MovesById is not null)
                return;
            var moves = new Dictionary<int, MoveDetail>();
            var items = new Dictionary<int, string>();
            var abilities = new Dictionary<int, string>();
            var usage = new Dictionary<string, Dictionary<string, UsageInfo>>();
            try
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShowdownPlus.battle-data.json");
                if (stream is not null)
                {
                    using var doc = JsonDocument.Parse(stream);
                    var root = doc.RootElement;
                    foreach (var m in root.GetProperty("moves").EnumerateObject())
                    {
                        var a = m.Value;
                        moves[int.Parse(m.Name)] = new(a[0].GetInt32(), a[1].GetInt32(), a[2].GetInt32(), a[3].GetInt32(), a[4].GetInt32() == 1, a[5].GetString() ?? "");
                    }
                    foreach (var i in root.GetProperty("items").EnumerateObject())
                        items[int.Parse(i.Name)] = i.Value.GetString() ?? "";
                    if (root.TryGetProperty("abilities", out var abs))
                        foreach (var a in abs.EnumerateObject())
                            abilities[int.Parse(a.Name)] = a.Value.GetString() ?? "";
                    var sources = root.GetProperty("usageSource");
                    foreach (var gen in root.GetProperty("usage").EnumerateObject())
                    {
                        var source = sources.TryGetProperty(gen.Name, out var s) ? s.GetString() ?? "" : "";
                        var map = new Dictionary<string, UsageInfo>();
                        foreach (var mon in gen.Value.EnumerateObject())
                            map[mon.Name] = new(List(mon.Value, "m"), List(mon.Value, "i"), List(mon.Value, "a"), source);
                        usage[gen.Name] = map;
                    }
                }
            }
            catch
            {
                // A broken data file only means no "most used" lists; everything else still works.
            }
            ItemText = items;
            AbilityText = abilities;
            Usage = usage;
            MovesById = moves;
        }
    }

    private static List<(int, double)> List(JsonElement mon, string key)
    {
        var list = new List<(int, double)>();
        if (mon.TryGetProperty(key, out var arr))
            foreach (var e in arr.EnumerateArray())
                list.Add((e[0].GetInt32(), e[1].GetDouble()));
        return list;
    }

    public static MoveDetail? Move(int move)
    {
        Load();
        return MovesById!.GetValueOrDefault(move);
    }

    /// <summary>
    /// 0 = Physical, 1 = Special, 2 = Status, as the game itself treats the move, or -1 if unknown.
    /// Up to Gen 3 a damaging move's type decides it (Fire Punch is special there), not the move.
    /// </summary>
    // The most-used Pokémon in each generation's main Smogon format (OU), November 2026 stats; for Z-A the
    // Pokémon Champions format, for BDSP its doubles format. Forms are folded into the species.
    private static readonly Dictionary<string, string> PopularNames = new()
    {
        ["1"] = "Tauros|Snorlax|Chansey|Exeggutor|Starmie|Alakazam|Gengar|Jynx|Rhydon|Zapdos|Cloyster|Golem|Jolteon|Slowbro|Lapras|Dragonite|Persian|Charizard|Victreebel|Hypno|Venusaur|Blastoise|Gyarados|Articuno|Porygon|Poliwrath|Sandslash|Kangaskhan|Raichu|Ninetales",
        ["2"] = "Snorlax|Zapdos|Cloyster|Tyranitar|Raikou|Starmie|Gengar|Exeggutor|Skarmory|Nidoking|Forretress|Machamp|Steelix|Golem|Marowak|Blissey|Jolteon|Misdreavus|Vaporeon|Jynx|Umbreon|Alakazam|Espeon|Smeargle|Miltank|Charizard|Scizor|Quagsire|Heracross|Tentacruel",
        ["3"] = "Tyranitar|Metagross|Swampert|Skarmory|Salamence|Gengar|Blissey|Zapdos|Celebi|Snorlax|Suicune|Dugtrio|Magneton|Starmie|Aerodactyl|Claydol|Jirachi|Forretress|Charizard|Heracross|Jolteon|Flygon|Raikou|Registeel|Gyarados|Medicham|Breloom|Moltres|Milotic|Cloyster",
        ["4"] = "Tyranitar|Latias|Jirachi|Gyarados|Metagross|Starmie|Scizor|Heatran|Infernape|Dragonite|Gengar|Flygon|Skarmory|Azelf|Magnezone|Swampert|Empoleon|Lucario|Bronzong|Rotom|Zapdos|Clefable|Gliscor|Kingdra|Suicune|Aerodactyl|Celebi|Breloom|Forretress",
        ["5"] = "Latios|Ferrothorn|Tyranitar|Starmie|Garchomp|Landorus|Jirachi|Politoed|Scizor|Dragonite|Excadrill|Keldeo|Rotom|Alakazam|Volcarona|Skarmory|Tentacruel|Thundurus|Jellicent|Gliscor|Reuniclus|Heatran|Forretress|Kyurem|Conkeldurr|Magnezone|Breloom|Gengar|Terrakion|Latias",
        ["6"] = "Excadrill|Landorus|Garchomp|Serperior|Ferrothorn|Clefable|Rotom|Weavile|Keldeo|Heatran|Bisharp|Zapdos|Tyranitar|Tornadus|Metagross|Dragonite|Lopunny|Talonflame|Scizor|Slowbro|Thundurus|Latios|Volcanion|Latias|Gliscor|Volcarona|Magnezone|Skarmory|Manaphy|Charizard",
        ["7"] = "Landorus|Greninja|Magearna|Ferrothorn|Kartana|Heatran|Tapu Koko|Tornadus|Toxapex|Serperior|Tapu Lele|Tapu Fini|Excadrill|Rotom|Volcarona|Gliscor|Garchomp|Clefable|Pelipper|Hawlucha|Victini|Kyurem|Zapdos|Swampert|Medicham|Kommo-o|Chansey|Scizor|Charizard|Celesteela",
        ["8"] = "Landorus|Dragapult|Ferrothorn|Heatran|Garchomp|Urshifu|Zapdos|Tapu Lele|Weavile|Tornadus|Rillaboom|Corviknight|Toxapex|Clefable|Melmetal|Slowbro|Tapu Fini|Kartana|Blissey|Excadrill|Tapu Koko|Tyranitar|Blacephalon|Slowking|Volcarona|Rotom|Dragonite|Pelipper|Zeraora|Buzzwole",
        ["9"] = "Great Tusk|Gholdengo|Kingambit|Ogerpon|Dragonite|Roaring Moon|Zamazenta|Iron Valiant|Gliscor|Raging Bolt|Hatterene|Corviknight|Slowking|Cinderace|Dragapult|Glimmora|Landorus|Iron Treads|Kyurem|Alomomola|Samurott|Darkrai|Ceruledge|Ting-Lu|Iron Moth|Walking Wake|Pecharunt|Rillaboom|Zapdos|Primarina",
        ["c"] = "Corviknight|Garchomp|Samurott|Slowking|Glimmora|Excadrill|Dragapult|Kingambit|Primarina|Rillaboom|Golisopod|Rotom|Hatterene|Clefable|Volcarona|Cinderace|Pawmot|Ceruledge|Aegislash|Annihilape|Meowscarada|Archaludon|Absol|Blaziken|Toxapex|Araquanid|Pelipper|Hydreigon|Quaquaval",
        ["bd"] = "Scizor|Cresselia|Arcanine|Garchomp|Tyranitar|Hitmontop|Togekiss|Raikou|Latios|Gastrodon|Heatran|Rotom|Gardevoir|Tangrowth|Hariyama|Ludicolo|Torkoal|Zapdos|Infernape|Politoed|Suicune|Mamoswine|Breloom|Abomasnow|Pelipper|Gyarados|Azumarill|Glaceon|Salamence|Weavile",
    };

    private static readonly Dictionary<string, List<ushort>> PopularCache = [];

    /// <summary>The Pokémon players use most in battles for this game's generation, most-used first.</summary>
    public static IReadOnlyList<ushort> Popular(EntityContext context)
    {
        string key = context switch
        {
            EntityContext.Gen7b => "1", // Let's Go: the first 151
            EntityContext.Gen8b => "bd",
            EntityContext.Gen8a => "8",
            EntityContext.Gen9a => "c",
            _ => ((int)context.Generation).ToString(),
        };
        lock (PopularCache)
        {
            if (PopularCache.TryGetValue(key, out var cached))
                return cached;
            var list = new List<ushort>();
            if (PopularNames.TryGetValue(key, out var names))
            {
                var english = GameInfo.GetStrings("en").specieslist;
                foreach (var name in names.Split('|'))
                {
                    int id = Array.FindIndex(english, s => s.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (id > 0 && !list.Contains((ushort)id))
                        list.Add((ushort)id);
                }
            }
            PopularCache[key] = list;
            return list;
        }
    }

    public static int Category(int move, EntityContext context)
    {
        var d = Move(move);
        if (d is null)
            return -1;
        if (d.Category == 2 || context.Generation > 3)
            return d.Category;
        int type = MoveInfo.GetType((ushort)move, context);
        return type is >= 0 and <= 8 ? 0 : 1; // Normal…Steel physical; Fire, Water, Grass, Electric, Psychic, Ice, Dragon, Dark special
    }

    public static string CategoryName(int category) => category switch { 0 => "Physical", 1 => "Special", 2 => "Status", _ => "" };

    public static string? Item(int item)
    {
        Load();
        return ItemText!.TryGetValue(item, out var t) && t.Length != 0 ? t : null;
    }

    /// <summary>What an ability does, in one line (Pokémon Showdown's short description).</summary>
    public static string? Ability(int ability)
    {
        Load();
        return AbilityText!.TryGetValue(ability, out var t) && t.Length != 0 ? t : null;
    }

    /// <summary>Usage for this Pokémon: from its own game's era when there is any, otherwise the other one.</summary>
    public static UsageInfo? For(EntityContext context, ushort species, byte form)
    {
        Load();
        string[] order = context is EntityContext.Gen8 or EntityContext.Gen8b ? ["8", "9"] : ["9", "8"];
        foreach (var gen in order)
        {
            if (!Usage!.TryGetValue(gen, out var map))
                continue;
            if (map.TryGetValue($"{species}-{form}", out var u) || map.TryGetValue($"{species}-0", out u))
                return u;
        }
        return null;
    }
}

/// <summary>
/// Gen 2 and Gen 3 number their items differently from later games (Leftovers is 146 in Crystal, 200 in Emerald,
/// 234 from Gen 4 on). PKHeX keeps each game's own numbers; pictures, descriptions and usage stats use modern ones.
/// </summary>
internal static class ItemIds
{
    private static bool Old(EntityContext context) => context is EntityContext.Gen1 or EntityContext.Gen2 or EntityContext.Gen3;

    public static string Name(int item, EntityContext context)
    {
        string[] list;
        try { list = GameInfo.Strings.GetItemStrings(context, GameVersion.Any); }
        catch { list = GameInfo.Strings.itemlist; }
        return (uint)item < list.Length ? list[item] : $"Item #{item}";
    }

    /// <summary>This game's item number → the modern number.</summary>
    public static int Modern(int item, EntityContext context)
    {
        if (item <= 0 || !Old(context))
            return item;
        try { return ItemConverter.GetItemForFormat(item, context, EntityContext.Gen9); }
        catch { return 0; }
    }

    /// <summary>A modern item number → this game's number (0 if the game doesn't have it).</summary>
    public static int Local(int modern, EntityContext context)
    {
        if (modern <= 0 || !Old(context))
            return modern;
        try { return ItemConverter.GetItemForFormat(modern, EntityContext.Gen9, context); }
        catch { return 0; }
    }
}

/// <summary>Pictures from PKHeX's own sprite library (inside PKHeX.exe). Without it, things just show no picture.</summary>
internal static class Sprites
{
    private static readonly Type? SpriteUtil = Find("PKHeX.Drawing.PokeSprite.SpriteUtil");
    private static readonly Type? TypeSpriteUtil = Find("PKHeX.Drawing.PokeSprite.TypeSpriteUtil");
    private static readonly MethodInfo? PokemonMethod = SpriteUtil?.GetMethod("GetSprite", BindingFlags.Public | BindingFlags.Static,
        [typeof(ushort), typeof(byte), typeof(byte), typeof(uint), typeof(int), typeof(bool), typeof(Shiny), typeof(EntityContext)]);
    private static readonly MethodInfo? ItemMethod = SpriteUtil?.GetMethod("GetItemSprite", BindingFlags.Public | BindingFlags.Static, [typeof(int)]);
    private static readonly MethodInfo? TypeMethod = TypeSpriteUtil?.GetMethod("GetTypeSpriteIcon", BindingFlags.Public | BindingFlags.Static, [typeof(byte), typeof(byte)]);
    private static readonly Dictionary<(ushort, byte, byte, bool, bool, int), Image?> Cache = [];
    private static readonly Dictionary<int, Image?> TypeCache = [];
    private static readonly Type? RibbonSpriteUtil = Find("PKHeX.Drawing.Misc.RibbonSpriteUtil");
    private static readonly MethodInfo? RibbonMethod = RibbonSpriteUtil?.GetMethod("GetRibbonSprite", BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(int), typeof(int)]);
    private static readonly MethodInfo? RibbonMethod1 = RibbonSpriteUtil?.GetMethod("GetRibbonSprite", BindingFlags.Public | BindingFlags.Static, [typeof(string)]);
    private static readonly Dictionary<(string, int), Image?> RibbonCache = [];

    /// <summary>PKHeX's picture of a ribbon or mark (by its property name, like RibbonMarkLunchtime). Counted ribbons pick the picture for that count.</summary>
    public static Image? Ribbon(string name, int max, int value)
    {
        int key = max > 1 ? value : 0;
        if (RibbonCache.TryGetValue((name, key), out var img))
            return img;
        try
        {
            img = max > 1 && RibbonMethod is not null
                ? RibbonMethod.Invoke(null, [name, max, Math.Max(1, value)]) as Image
                : RibbonMethod1?.Invoke(null, [name]) as Image;
        }
        catch { img = null; }
        return RibbonCache[(name, key)] = img;
    }

    private static Type? Find(string name)
    {
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                if (asm.GetType(name) is { } t)
                    return t;
        }
        catch { }
        return null;
    }

    public static Image? Pokemon(ushort species, byte form, bool shiny, EntityContext context, byte gender = 0, bool egg = false)
    {
        if (PokemonMethod is null || (species == 0 && !egg))
            return null;
        var key = (species, form, gender, shiny, egg, (int)context);
        if (Cache.TryGetValue(key, out var img))
            return img;
        try { img = PokemonMethod.Invoke(null, [species, form, gender, 0u, 0, egg, shiny ? Shiny.Always : Shiny.Never, context]) as Image; }
        catch { img = null; }
        if (Cache.Count > 1500)
            Cache.Clear();
        return Cache[key] = img;
    }

    public static Image? Pokemon(PKM pk) => pk.Species == 0 ? null
        : Pokemon(pk.Species, pk.Form, pk.IsShiny, pk.Context, pk.Gender, pk.IsEgg);

    private static readonly PropertyInfo? SpriterProp = SpriteUtil?.GetProperty("Spriter", BindingFlags.Public | BindingFlags.Static);
    private static readonly Dictionary<(int, EntityContext), Image?> ItemCache = [];
    private static readonly Dictionary<EntityContext, Bitmap?> UnknownCache = [];

    /// <summary>
    /// An item's picture (item is its number in today's games, see <see cref="ItemIds.Modern"/>). Uses the same pictures
    /// as PKHeX's own bag: that game's style, or the newer artwork when that game's set has none. Null if PKHeX has no
    /// picture for it at all (not PKHeX's "?" picture).
    /// </summary>
    public static Image? Item(int item, EntityContext context = EntityContext.Gen9)
    {
        if (item <= 0)
            return null;
        var key = (item, context);
        if (ItemCache.TryGetValue(key, out var img))
            return img;
        img = Known(FromBuilder(item, context), context);
        if (img is null && context != EntityContext.Gen9)
            img = Known(FromBuilder(item, EntityContext.Gen9), EntityContext.Gen9);
        if (img is null && ItemMethod is not null)
        {
            try { img = ItemMethod.Invoke(null, [item]) as Image; }
            catch { img = null; }
        }
        if (ItemCache.Count > 4000)
            ItemCache.Clear();
        return ItemCache[key] = img;
    }

    private static Image? FromBuilder(int item, EntityContext context)
    {
        try
        {
            var spriter = SpriterProp?.GetValue(null);
            var method = spriter?.GetType().GetMethod("GetItemSprite", BindingFlags.Public | BindingFlags.Instance, [typeof(int), typeof(EntityContext)]);
            return method?.Invoke(spriter, [item, context]) as Image;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The picture, or null if it's PKHeX's "no picture" stand-in.</summary>
    private static Image? Known(Image? img, EntityContext context)
    {
        if (img is not Bitmap bmp)
            return img;
        if (!UnknownCache.TryGetValue(context, out var unknown))
            UnknownCache[context] = unknown = FromBuilder(29999, context) as Bitmap;
        return unknown is not null && Same(bmp, unknown) ? null : img;
    }

    private static bool Same(Bitmap a, Bitmap b)
    {
        if (a.Width != b.Width || a.Height != b.Height)
            return false;
        try
        {
            for (int y = 0; y < a.Height; y += 2)
                for (int x = 0; x < a.Width; x += 2)
                    if (a.GetPixel(x, y) != b.GetPixel(x, y))
                        return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static readonly Type? Resources = Find("PKHeX.WinForms.Properties.Resources");
    private static readonly Dictionary<InventoryType, Image?> BagCache = [];

    /// <summary>PKHeX's own picture for a bag pocket.</summary>
    public static Image? Bag(InventoryType type)
    {
        if (BagCache.TryGetValue(type, out var img))
            return img;
        var name = type switch
        {
            InventoryType.Items => "bag_items",
            InventoryType.KeyItems => "bag_key",
            InventoryType.TMHMs => "bag_tech",
            InventoryType.Medicine => "bag_medicine",
            InventoryType.Berries => "bag_berries",
            InventoryType.Balls => "bag_balls",
            InventoryType.BattleItems => "bag_battle",
            InventoryType.MailItems => "bag_mail",
            InventoryType.PCItems => "bag_pcitems",
            InventoryType.FreeSpace => "bag_free",
            InventoryType.ZCrystals => "bag_z",
            InventoryType.Candy => "bag_candy",
            InventoryType.Treasure => "bag_treasure",
            InventoryType.Ingredients => "bag_ingredient",
            InventoryType.MegaStones => "bag_mega",
            _ => "",
        };
        try { img = Resources?.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as Image; }
        catch { img = null; }
        return BagCache[type] = img;
    }

    public static Image? Type(int type)
    {
        if (TypeMethod is null || type < 0)
            return null;
        if (TypeCache.TryGetValue(type, out var img))
            return img;
        try { img = TypeMethod.Invoke(null, [(byte)type, (byte)9]) as Image; }
        catch { img = null; }
        return TypeCache[type] = img;
    }
}
