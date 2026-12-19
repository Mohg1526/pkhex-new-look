using System.Text.RegularExpressions;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

internal enum ItemKind { MegaZ, Berry, TypeBoost, Evolution, Training, Mail, Battle, Other, Nothing }

/// <summary>
/// Sorts held items into groups, and spots the ones that do nothing when a Pokémon holds them
/// (Poké Balls, potions, TMs, treasures, evolution stones, fossils...).
/// </summary>
internal static class ItemCatalog
{
    private static readonly string[] English = GameInfo.GetStrings("en").itemlist;

    public static readonly (ItemKind Kind, string Label, string Help)[] Groups =
    [
        (ItemKind.MegaZ, "Mega & Z", "Mega Stones, Z-Crystals and other items that change a Pokémon in battle"),
        (ItemKind.Battle, "Battle", "Items that help in battle"),
        (ItemKind.Berry, "Berries", "Berries it eats in battle"),
        (ItemKind.TypeBoost, "Type boosts", "Make one type of attack stronger (incenses, plates, gems and more)"),
        (ItemKind.Evolution, "Evolution", "Hold it while trading or levelling up to evolve"),
        (ItemKind.Training, "Training", "Help outside battle: more EXP, money, friendship, breeding, stopping evolution"),
        (ItemKind.Mail, "Mail", "Letters it can carry (Gen 2 to 5)"),
        (ItemKind.Other, "Other", "Older items"),
    ];

    // Items with an effect outside battle (Showdown has no text for most of these).
    private static readonly HashSet<string> TrainingNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Lucky Egg", "Amulet Coin", "Luck Incense", "Exp. Share", "Soothe Bell", "Everstone", "Destiny Knot",
        "Macho Brace", "Power Weight", "Power Bracer", "Power Belt", "Power Lens", "Power Band", "Power Anklet",
        "Smoke Ball", "Cleanse Tag", "Pure Incense",
    };

    private static readonly HashSet<string> EvolutionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "King's Rock", "Metal Coat", "Dragon Scale", "Up-Grade", "Dubious Disc", "Protector", "Electirizer", "Magmarizer",
        "Reaper Cloth", "Prism Scale", "Whipped Dream", "Sachet", "Oval Stone", "Razor Claw", "Razor Fang",
        "Deep Sea Tooth", "Deep Sea Scale", "DeepSeaTooth", "DeepSeaScale",
    };

    private static readonly Regex TypeAttack = new(@"\b(Normal|Fire|Water|Electric|Grass|Ice|Fighting|Poison|Ground|Flying|Psychic|Bug|Rock|Ghost|Dragon|Dark|Steel|Fairy)-type (attacks|attack|moves)", RegexOptions.Compiled);

    private static readonly Dictionary<(int, EntityContext), ItemKind[]> Cache = [];

    /// <summary>The groups an item belongs to; the first is where it's listed under "All". Just <see cref="ItemKind.Nothing"/> if holding it does nothing.</summary>
    public static ItemKind[] Kinds(int local, EntityContext context)
    {
        if (Cache.TryGetValue((local, context), out var k))
            return k;
        return Cache[(local, context)] = Work(local, context);
    }

    public static ItemKind Primary(int local, EntityContext context) => Kinds(local, context)[0];

    private static ItemKind[] Work(int local, EntityContext context)
    {
        int modern = ItemIds.Modern(local, context);
        if (modern <= 0 || modern >= English.Length)
            return [ItemKind.Other]; // an old item we can't look up: keep it
        string name = English[modern];
        string? text = BattleData.Item(modern);
        if (name.EndsWith(" Mail", StringComparison.OrdinalIgnoreCase))
            return context is EntityContext.Gen2 or EntityContext.Gen3 or EntityContext.Gen4 or EntityContext.Gen5 ? [ItemKind.Mail] : [ItemKind.Nothing];

        var list = new List<ItemKind>();
        if (text is not null && !DoesNothing(text) && modern != 581) // 581: Big Nugget
        {
            if (text.Contains("Mega Evolve") || text.Contains("Z-Move") || text.Contains("Primal Reversion") || text.Contains("Z-Crystal"))
                list.Add(ItemKind.MegaZ);
            else if (name.EndsWith(" Berry", StringComparison.OrdinalIgnoreCase))
                list.Add(ItemKind.Berry);
            else if (TypeAttack.IsMatch(text) || text.Contains("Judgment") || text.Contains("Multi-Attack") || text.Contains("Techno Blast"))
                list.Add(ItemKind.TypeBoost);
            else if (text.StartsWith("Evolves", StringComparison.Ordinal))
                list.Add(ItemKind.Evolution);
            else
                list.Add(ItemKind.Battle);
        }
        if (TrainingNames.Contains(name))
            list.Insert(0, ItemKind.Training);
        if (EvolutionNames.Contains(name) && !list.Contains(ItemKind.Evolution))
            list.Add(ItemKind.Evolution);
        return list.Count != 0 ? [.. list] : [ItemKind.Nothing];
    }

    private static readonly Dictionary<string, string> OutsideText = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Lucky Egg"] = "Gets 50% more EXP from battles.",
        ["Amulet Coin"] = "Doubles the prize money from a battle it takes part in.",
        ["Luck Incense"] = "Doubles the prize money from a battle it takes part in.",
        ["Exp. Share"] = "Gets a share of the EXP from battles, even ones it didn't fight in (Gen 2 to 5 as a held item).",
        ["Soothe Bell"] = "It becomes friendly with you faster.",
        ["Everstone"] = "Stops it from evolving. When breeding, the baby gets this parent's nature.",
        ["Destiny Knot"] = "When breeding, the baby gets 5 of its IVs from the parents.",
        ["Macho Brace"] = "Doubles the EVs it gets from battles.",
        ["Power Weight"] = "Gives extra HP EVs from every battle.",
        ["Power Bracer"] = "Gives extra Attack EVs from every battle.",
        ["Power Belt"] = "Gives extra Defense EVs from every battle.",
        ["Power Lens"] = "Gives extra Sp. Atk EVs from every battle.",
        ["Power Band"] = "Gives extra Sp. Def EVs from every battle.",
        ["Power Anklet"] = "Gives extra Speed EVs from every battle.",
        ["Smoke Ball"] = "It can always run away from wild Pokémon.",
        ["Cleanse Tag"] = "Fewer wild Pokémon appear while it leads your party.",
        ["Pure Incense"] = "Fewer wild Pokémon appear while it leads your party.",
    };

    /// <summary>What it does outside battle (training, breeding, money), when it does something there.</summary>
    public static string? Outside(int modern) =>
        modern > 0 && modern < English.Length && OutsideText.TryGetValue(English[modern], out var t) ? t
        : modern > 0 && modern < English.Length && English[modern].EndsWith(" Mail", StringComparison.OrdinalIgnoreCase) ? "A letter it carries. It does nothing in battle." : null;

    public static string Label(ItemKind kind) => kind == ItemKind.Nothing ? "Does nothing when held" : Groups.First(g => g.Kind == kind).Label;

    private static bool DoesNothing(string text) =>
        text.Contains("Poke Ball") || text.Contains("catch", StringComparison.OrdinalIgnoreCase)
        || text.Contains("when used") || text.StartsWith("Teaches certain Pokemon", StringComparison.Ordinal)
        || text.Contains("revived into") || text.Contains("no effect") || text.StartsWith("No competitive use", StringComparison.Ordinal)
        || text.StartsWith("Placeholder", StringComparison.Ordinal) || text.StartsWith("Cannot be eaten", StringComparison.Ordinal);
}
