using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>Where a team import should put its Pokémon.</summary>
public enum ImportDestination { Party, Box }

/// <summary>One line of feedback about an imported set.</summary>
/// <param name="Text">What happened.</param>
/// <param name="IsProblem">True if something was dropped or couldn't be done as written.</param>
public sealed record ImportNote(string Text, bool IsProblem);

/// <summary>The outcome of importing one Showdown set.</summary>
public sealed class SetImportResult
{
    public required string Name { get; init; }
    public PKM? Entity { get; set; }
    public bool Imported { get; set; }
    public string Location { get; set; } = string.Empty;
    public List<ImportNote> Notes { get; } = [];
    public bool HasProblems => !Imported || Notes.Any(n => n.IsProblem);
}

/// <summary>
/// Showdown import logic that doesn't depend on the PKHeX window, so it can be tested on its own.
/// </summary>
public static class ShowdownImporter
{
    /// <summary>
    /// Reads every set from pasted text, a Pokémon Showdown team link or a Pokepaste link.
    /// </summary>
    /// <param name="text">The pasted text or link.</param>
    /// <param name="unreadable">How many blocks of text couldn't be read as a Pokémon.</param>
    public static List<ShowdownSet> ParseTeam(string text, out int unreadable)
    {
        var sets = BattleTemplateTeams.TryGetSets(text).ToList();
        var good = sets.Where(s => s.Species != 0).ToList();
        unreadable = sets.Count - good.Count;
        return good;
    }

    /// <summary>
    /// Makes a brand-new Pokémon for this save, filled in with the save's trainer details,
    /// so nothing carries over from whatever was open in the editor before.
    /// </summary>
    public static PKM CreateFresh(SaveFile sav)
    {
        var pk = sav.BlankPKM;
        EntityTemplates.TemplateFields(pk, sav);
        return pk;
    }

    /// <summary>
    /// Builds a fresh Pokémon from a set. Returns null (with a note saying why) if the species can't exist in this save.
    /// </summary>
    public static PKM? Build(SaveFile sav, IBattleTemplate set, bool hax, List<ImportNote> notes, bool includeParseErrors, string language, bool legalize = false)
    {
        var pk = CreateFresh(sav);
        if (set.Species > pk.MaxSpeciesID)
        {
            notes.Add(new($"{SpeciesName(set.Species)} doesn't exist in this game, so it was skipped.", true));
            return null;
        }
        Apply(pk, set, hax, notes, includeParseErrors, language);
        if (!sav.Personal.IsPresentInGame(set.Species, set.Form))
            notes.Add(new($"{SpeciesName(set.Species)} (in this form) isn't normally in this game.", true));
        return legalize ? Legalizer.TryLegalSameSet(sav, pk, genderChosen: set.Gender is 0 or 1) ?? pk : pk;
    }

    /// <summary>
    /// Applies a set to a Pokémon using PKHeX's own logic, then fixes the parts that act oddly:
    /// abilities the species can't normally have, and the nature on Switch-era games.
    /// </summary>
    public static void Apply(PKM pk, IBattleTemplate set, bool hax, List<ImportNote> notes, bool includeParseErrors, string language)
    {
        if (includeParseErrors && set is ShowdownSet sd && sd.InvalidLines.Count != 0)
        {
            var loc = BattleTemplateParseErrorLocalization.Get(language);
            foreach (var err in sd.InvalidLines)
                notes.Add(new($"Left out a line it couldn't understand ({err.Humanize(loc)})", true));
        }

        pk.ApplySetDetails(set);

        if (pk.Format >= 3)
            FixAbility(pk, set.Ability, hax, notes);

        // PKHeX only writes the "stat nature" (the one mints change) on Gen 8+ games and leaves the
        // real nature alone. Set both so the Pokémon has the nature the set asked for.
        if (pk.Format >= 8 && set.Nature.IsFixed)
        {
            pk.Nature = set.Nature;
            pk.StatAlignment = set.Nature;
        }

        pk.ResetPartyStats();
        pk.RefreshChecksum();
    }

    private static void FixAbility(PKM pk, int requested, bool hax, List<ImportNote> notes)
    {
        if (requested <= 0)
            return; // the set didn't name an ability
        if (pk.PersonalInfo.GetIndexOfAbility(requested) >= 0)
            return; // a normal ability for this species: PKHeX already set it

        var species = SpeciesName(pk.Species);
        var wanted = AbilityName(requested);

        if (requested > pk.MaxAbilityID)
        {
            notes.Add(new($"{wanted} doesn't exist in this game, so the ability is {AbilityName(pk.Ability)}.", true));
            return;
        }

        if (hax)
        {
            pk.Ability = requested;
            if (pk.Ability == requested)
                notes.Add(new($"HaX: gave {species} {wanted}, which it can't normally have.", false));
            else
                notes.Add(new($"This game's save format works the ability out from the Pokémon itself, so {wanted} can't be forced. It has {AbilityName(pk.Ability)}.", true));
            return;
        }

        // Without HaX, PKHeX leaves the old ability in place. Use the species' first ability instead,
        // so it's at least one the species can have. (Gen 3-5 tie the ability to the PID, which PKHeX already set.)
        if (pk.Format >= 6)
            pk.RefreshAbility(0);
        notes.Add(new($"{species} can't normally have {wanted}, so it has {AbilityName(pk.Ability)}. Turn on HaX mode to force {wanted}.", true));
    }

    /// <summary>
    /// Imports a whole team into the party or into empty box slots, starting at <paramref name="startBox"/>.
    /// Never overwrites an occupied or locked slot.
    /// </summary>
    public static List<SetImportResult> ImportTeam(SaveFile sav, IReadOnlyList<IBattleTemplate> sets, ImportDestination destination, int startBox, bool hax, string language)
    {
        var results = new List<SetImportResult>();
        int box = Math.Max(0, startBox), slot = 0;

        foreach (var set in sets)
        {
            var result = new SetImportResult { Name = DisplayName(set) };
            results.Add(result);

            var pk = Build(sav, set, hax, result.Notes, includeParseErrors: true, language, legalize: true);
            if (pk is null)
                continue;
            result.Entity = pk;

            if (destination == ImportDestination.Party)
            {
                int index = sav.PartyCount;
                if (index >= 6)
                {
                    result.Notes.Add(new("Your party is full, so it wasn't added.", true));
                    continue;
                }
                sav.SetPartySlotAtIndex(pk, index, EntityImportSettings.All);
                result.Imported = true;
                result.Location = $"Party, space {index + 1}";
                continue;
            }

            if (!FindEmptyBoxSlot(sav, ref box, ref slot))
            {
                result.Notes.Add(new("No empty box slots left, so it wasn't added.", true));
                continue;
            }
            sav.SetBoxSlotAtIndex(pk, box, slot, EntityImportSettings.All);
            result.Imported = true;
            result.Location = $"{BoxName(sav, box)}, space {slot + 1}";
        }

        if (results.Any(r => r.Imported))
            sav.State.Edited = true;
        return results;
    }

    /// <summary>
    /// Adds Pokémon that are already built (for example, a saved team) to the party or to empty box slots.
    /// Never overwrites an occupied or locked slot. Each one is copied, so the originals stay as they are.
    /// </summary>
    /// <param name="progress">Told (index, count) before each Pokémon, for a progress bar.</param>
    public static List<SetImportResult> ImportEntities(SaveFile sav, IReadOnlyList<PKM> team, ImportDestination destination, int startBox, Action<int, int>? progress = null)
    {
        var results = new List<SetImportResult>();
        int box = Math.Max(0, startBox), slot = 0;
        for (int n = 0; n < team.Count; n++)
        {
            var original = team[n];
            progress?.Invoke(n, team.Count);
            var pk = (Legalizer.TryLegalSameSet(sav, original) ?? original).Clone();
            var result = new SetImportResult { Name = pk.IsNicknamed ? pk.Nickname : SpeciesName(pk.Species), Entity = pk };
            results.Add(result);
            if (destination == ImportDestination.Party)
            {
                int index = sav.PartyCount;
                if (index >= 6)
                {
                    result.Notes.Add(new("Your party is full, so it wasn't added.", true));
                    continue;
                }
                sav.SetPartySlotAtIndex(pk, index, EntityImportSettings.All);
                result.Imported = true;
                result.Location = $"Party, space {index + 1}";
                continue;
            }
            if (!FindEmptyBoxSlot(sav, ref box, ref slot))
            {
                result.Notes.Add(new("No empty box slots left, so it wasn't added.", true));
                continue;
            }
            sav.SetBoxSlotAtIndex(pk, box, slot, EntityImportSettings.All);
            result.Imported = true;
            result.Location = $"{BoxName(sav, box)}, space {slot + 1}";
        }
        if (results.Any(r => r.Imported))
            sav.State.Edited = true;
        return results;
    }

    /// <summary>
    /// Works out what each set would become, without touching the save. Used for the preview cards.
    /// </summary>
    public static List<SetImportResult> Preview(SaveFile sav, IReadOnlyList<IBattleTemplate> sets, bool hax, string language)
    {
        var results = new List<SetImportResult>();
        foreach (var set in sets)
        {
            var result = new SetImportResult { Name = DisplayName(set) };
            result.Entity = Build(sav, set, hax, result.Notes, includeParseErrors: true, language);
            result.Imported = result.Entity is not null;
            results.Add(result);
        }
        return results;
    }

    /// <summary>How many Pokémon fit starting at this box (this box and every box after it).</summary>
    public static int FreeBoxSlotsFrom(SaveFile sav, int startBox)
    {
        int free = 0;
        for (int b = startBox; b < sav.BoxCount; b++)
        {
            for (int s = 0; s < sav.BoxSlotCount; s++)
            {
                if (!sav.IsBoxSlotOverwriteProtected(b, s) && sav.GetBoxSlotAtIndex(b, s).Species == 0)
                    free++;
            }
        }
        return free;
    }

    /// <summary>Moves (box, slot) forward to the next empty, unlocked box slot. False if there are none left.</summary>
    private static bool FindEmptyBoxSlot(SaveFile sav, ref int box, ref int slot)
    {
        for (; box < sav.BoxCount; box++, slot = 0)
        {
            for (; slot < sav.BoxSlotCount; slot++)
            {
                if (sav.IsBoxSlotOverwriteProtected(box, slot))
                    continue;
                if (sav.GetBoxSlotAtIndex(box, slot).Species != 0)
                    continue;
                return true;
            }
        }
        return false;
    }

    public static string BoxName(SaveFile sav, int box)
    {
        if (sav is IBoxDetailNameRead named)
        {
            var name = named.GetBoxName(box);
            if (!string.IsNullOrWhiteSpace(name))
                return name;
        }
        return $"Box {box + 1}";
    }

    public static string DisplayName(IBattleTemplate set)
    {
        var species = SpeciesName(set.Species);
        if (set.Form != 0)
        {
            var forms = FormConverter.GetFormList(set.Species, GameInfo.Strings.types, GameInfo.Strings.forms, set.Context);
            if (set.Form < forms.Length && !string.IsNullOrWhiteSpace(forms[set.Form]))
                species = $"{species} ({forms[set.Form]})";
        }
        return string.IsNullOrWhiteSpace(set.Nickname) || set.Nickname == species ? species : $"{set.Nickname} ({species})";
    }

    public static string SpeciesName(ushort species)
    {
        var list = GameInfo.Strings.specieslist;
        return species < list.Length ? list[species] : $"Species #{species}";
    }

    public static string AbilityName(int ability)
    {
        var list = GameInfo.Strings.abilitylist;
        return (uint)ability < list.Length ? list[ability] : $"Ability #{ability}";
    }
}
