using System.Reflection;
using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>A dropdown entry: what to show and the value behind it.</summary>
public sealed record Choice(string Text, int Value)
{
    public override string ToString() => Text;
}

/// <summary>
/// Lists and names for the dropdowns, worked out for the loaded save so only things in that game show up.
/// </summary>
public sealed class TeamData
{
    public SaveFile SAV { get; }
    public bool HaX { get; }
    private readonly FilteredGameDataSource Source;
    private static GameStrings Strings => GameInfo.Strings;

    public IReadOnlyList<Choice> Species { get; }
    public IReadOnlyList<Choice> Items { get; }
    public IReadOnlyList<Choice> AllMoves { get; }
    public IReadOnlyList<Choice> AllAbilities { get; }
    public IReadOnlyList<Choice> Natures { get; }
    public IReadOnlyList<Choice> TeraTypes { get; }
    public bool HasTera { get; }

    public TeamData(SaveFile sav, bool hax)
    {
        SAV = sav;
        HaX = hax;
        Source = new FilteredGameDataSource(sav, GameInfo.Sources, hax);

        Species = Source.Species.Where(c => c.Value != 0 && Named(c)).Select(c => new Choice(c.Text, c.Value)).OrderBy(c => c.Text).ToList();
        Items = [new("(nothing)", 0), .. Source.Items.Where(c => c.Value != 0 && Named(c)).Select(c => new Choice(c.Text, c.Value)).OrderBy(c => c.Text)];
        AllMoves = Source.Moves.Where(c => c.Value != 0 && Named(c)).Select(c => new Choice(c.Text, c.Value)).OrderBy(c => c.Text).ToList();
        AllAbilities = Source.Abilities.Where(c => c.Value != 0 && Named(c)).Select(c => new Choice(c.Text, c.Value)).OrderBy(c => c.Text).ToList();

        Natures = [new("Doesn't matter", (int)Nature.Random), .. Enumerable.Range(0, 25).Select(n => new Choice(DescribeNature((Nature)n), n)).OrderBy(c => c.Text)];

        HasTera = sav.BlankPKM is ITeraType;
        TeraTypes = HasTera
            ? [new("Same as its main type", (int)MoveType.Any), .. Enumerable.Range(0, 18).Select(t => new Choice(Strings.types[t], t))]
            : [];
    }

    // HaX mode lists every ID, including ones with no name. Windows can't show blank entries in a dropdown.
    private static bool Named(ComboItem c) => !string.IsNullOrWhiteSpace(c.Text);

    private static readonly string[] NatureStats = ["Attack", "Defense", "Speed", "Sp. Atk", "Sp. Def"];

    /// <summary>"Adamant: more Attack, less Sp. Atk", or "Hardy: no effect".</summary>
    public static string DescribeNature(Nature nature)
    {
        int n = (int)nature;
        var name = Strings.natures[n];
        int up = n / 5, down = n % 5;
        return up == down ? $"{name}: no effect" : $"{name}: more {NatureStats[up]}, less {NatureStats[down]}";
    }

    /// <summary>The species' own abilities, with the hidden one labelled.</summary>
    public List<Choice> GetAbilities(ushort species, byte form)
    {
        var pi = SAV.Personal.GetFormEntry(species, form);
        var list = new List<Choice>();
        if (pi is not IPersonalAbility abilities)
            return list;
        for (int i = 0; i < abilities.AbilityCount; i++)
        {
            int id = abilities.GetAbilityAtIndex(i);
            if (id == 0 || list.Any(c => c.Value == id))
                continue;
            var name = Strings.abilitylist[id];
            list.Add(new(i == 2 ? $"{name} (hidden ability)" : name, id));
        }
        return list;
    }

    /// <summary>Forms that exist in this game, or a single entry if the species has no forms.</summary>
    public List<Choice> GetForms(ushort species)
    {
        var names = FormConverter.GetFormList(species, Strings.types, Strings.forms, SAV.Context);
        int count = SAV.Personal[species].FormCount;
        var list = new List<Choice>();
        for (byte f = 0; f < count && f < names.Length; f++)
        {
            if (f != 0 && !SAV.Personal.IsPresentInGame(species, f))
                continue;
            list.Add(new(string.IsNullOrWhiteSpace(names[f]) ? "Normal" : names[f], f));
        }
        if (list.Count == 0)
            list.Add(new("Normal", 0));
        return list;
    }

    /// <summary>Moves this species can learn in this game, alphabetical.</summary>
    public List<Choice> GetLearnableMoves(ushort species, byte form)
    {
        var pk = ShowdownImporter.CreateFresh(SAV);
        pk.Species = species;
        pk.Form = form;
        pk.CurrentLevel = 100;
        var info = new LegalMoveInfo();
        try { info.ReloadMoves(new LegalityAnalysis(pk)); }
        catch { return [.. AllMoves]; }
        var list = AllMoves.Where(m => info.CanLearn((ushort)m.Value)).ToList();
        return list.Count == 0 ? [.. AllMoves] : list;
    }

    public static string SpeciesName(ushort species) => ShowdownImporter.SpeciesName(species);
    public static string MoveName(int move) => (uint)move < Strings.movelist.Length ? Strings.movelist[move] : $"Move #{move}";
    public static string ItemName(int item) => (uint)item < Strings.itemlist.Length ? Strings.itemlist[item] : $"Item #{item}";

    // Sprites come from PKHeX's own sprite library, which is part of PKHeX.exe. If it can't be found
    // (for example when testing outside PKHeX), the windows just show no picture.
    private static readonly MethodInfo? SpriteMethod = FindSpriteMethod();

    private static MethodInfo? FindSpriteMethod()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "PKHeX.Drawing.PokeSprite");
            var type = asm?.GetType("PKHeX.Drawing.PokeSprite.SpriteUtil");
            return type?.GetMethod("GetSprite", BindingFlags.Public | BindingFlags.Static,
                [typeof(ushort), typeof(byte), typeof(byte), typeof(uint), typeof(int), typeof(bool), typeof(Shiny), typeof(EntityContext)]);
        }
        catch { return null; }
    }

    public static Image? GetSprite(ushort species, byte form, bool shiny, int item, EntityContext context)
    {
        if (SpriteMethod is null || species == 0)
            return null;
        try
        {
            return SpriteMethod.Invoke(null, [species, form, (byte)0, 0u, item, false, shiny ? Shiny.Always : Shiny.Never, context]) as Image;
        }
        catch { return null; }
    }
}
