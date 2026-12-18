using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Which of PKHeX's editors have been rebuilt in the new look, and the small helpers they share.
/// Each group of games has its own file (ToolsCommon, ToolsMemories, ToolsGen345, ToolsGen67, ToolsGen89).
/// </summary>
internal static partial class Tools
{
    /// <summary>The new-look page for one of PKHeX's editor buttons, or null to use PKHeX's own window.</summary>
    public static ToolDef? Find(string id, SaveFile sav)
    {
        foreach (var f in new Func<string, SaveFile, ToolDef?>[] { Common, Memories, Gen345, Gen67, Gen89 })
        {
            try
            {
                if (f(id, sav) is { } d)
                    return d;
            }
            catch
            {
                // A group that can't describe this save: fall back to PKHeX's window.
            }
        }
        return null;
    }

    internal static GameStrings S => GameInfo.Strings;

    internal static string SpeciesName(int species) =>
        species > 0 && species < S.specieslist.Length ? S.specieslist[species] : $"Pokémon #{species}";

    /// <summary>An item's name. item is the save's own number for it.</summary>
    internal static string ItemName(int item, SaveFile sav) => ItemIds.Name(item, sav.Context);

    internal static Func<Image?> Mon(SaveFile sav, ushort species, byte form = 0, bool shiny = false) =>
        () => species == 0 ? null : Sprites.Pokemon(species, form, shiny, sav.Context);

    /// <summary>An item's picture. item is the save's own number for it.</summary>
    internal static Func<Image?> ItemIcon(SaveFile sav, int item) =>
        () => item <= 0 ? null : Sprites.Item(ItemIds.Modern(item, sav.Context), sav.Context);

    internal static Entry Toggle(string name, Func<bool> get, Action<bool> set, string on = "Yes", string off = "No", string? sub = null, string? group = null, Func<Image?>? icon = null) =>
        new() { Name = name, Sub = sub, Group = group, Icon = icon, Fields = [Field.Toggle(on == "Yes" ? name : on, get, set, on, off)] };

    internal static Entry Count(string name, Func<long> get, Action<long> set, long max, string? sub = null, string? group = null, Func<Image?>? icon = null) =>
        new() { Name = name, Sub = sub, Group = group, Icon = icon, Fields = [Field.Number("How many", get, set, max)] };

    internal static Act Do(string name, string help, Func<string?> run, string? confirm = null, bool repeat = false, bool changes = true) =>
        new() { Name = name, Help = help, Run = run, Confirm = confirm, Repeat = repeat, Changes = changes };

    /// <summary>A safe slice of a name list (lists from PKHeX can be shorter than expected).</summary>
    internal static string[] Names(IReadOnlyList<string> list, int start, int count) =>
        Enumerable.Range(start, count).Select(i => i < list.Count && !string.IsNullOrWhiteSpace(list[i]) ? list[i] : $"#{i - start + 1}").ToArray();
}
