using System.Diagnostics;
using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>
/// Gives a built Pokémon a real origin (where and how it was caught), so PKHeX's legality check passes.
/// It asks PKHeX.Core for encounters that can have the Pokémon's species, form and moves, makes the Pokémon
/// from the first one that works, then puts the set (moves, item, ability, nature, EVs...) back on top.
/// </summary>
internal static class Legalizer
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(3);
    private const int MaxTries = 40;

    /// <summary>For tests: told what was tried and why it didn't work.</summary>
    internal static Action<string>? Trace;

    /// <summary>Returns a legal copy of <paramref name="pk"/>, or null when none could be found quickly.</summary>
    public static PKM? TryLegal(SaveFile sav, PKM pk, Func<PKM, string?>? differs = null)
    {
        try
        {
            if (new LegalityAnalysis(pk).Valid)
                return pk;

            var clock = Stopwatch.StartNew();
            var set = new ShowdownSet(pk);
            var allowed = EncounterMutationUtil.GetSuggested(pk.Context, (byte)pk.CurrentLevel);
            // First ask for the set's nature/ability/IVs; if nothing fits, take any encounter and keep the moves.
            foreach (var criteria in new[] { EncounterCriteria.GetCriteria(set, pk.PersonalInfo, allowed), EncounterCriteria.Unrestricted })
            {
                var made = TryWith(sav, pk, criteria, clock, differs);
                if (made is not null)
                    return made;
            }
        }
        catch (Exception ex)
        {
            // PKHeX.Core couldn't find an origin: keep the Pokémon as it was.
            Trace?.Invoke("error: " + ex.Message);
        }
        return null;
    }

    /// <summary>
    /// For imported sets: a legal copy only if it is still exactly what was pasted (same nature, ability,
    /// IVs, moves, item, shininess and gender). Otherwise null, and the Pokémon is used as it was.
    /// </summary>
    public static PKM? TryLegalSameSet(SaveFile sav, PKM pk, bool genderChosen = true)
    {
        if (pk.Format >= 3 && pk.PersonalInfo.GetIndexOfAbility(pk.Ability) < 0)
            return null; // an ability this species can't have (HaX): it can never be legal, so don't spend time on it
        return TryLegal(sav, pk, made => Difference(pk, made, genderChosen));
    }

    /// <summary>What differs between the pasted Pokémon and the legal one, or null if nothing that matters.</summary>
    private static string? Difference(PKM a, PKM b, bool genderChosen)
    {
        if (a.Species != b.Species || a.Form != b.Form) return "species";
        if (a.HeldItem != b.HeldItem) return "item";
        if (a.Ability != b.Ability) return "ability";
        if (a.IsShiny != b.IsShiny) return "shiny";
        if (genderChosen && a.Gender != b.Gender) return "gender";
        if (a.CurrentLevel != b.CurrentLevel) return "level";
        if ((a.Format >= 8 ? a.StatAlignment : a.Nature) != (b.Format >= 8 ? b.StatAlignment : b.Nature)) return "nature";
        Span<int> x = stackalloc int[6], y = stackalloc int[6];
        a.GetIVs(x); b.GetIVs(y);
        if (!x.SequenceEqual(y)) return "IVs";
        a.GetEVs(x); b.GetEVs(y);
        if (!x.SequenceEqual(y)) return "EVs";
        if (!a.Moves.Order().SequenceEqual(b.Moves.Order())) return "moves";
        return null;
    }

    private static PKM? TryWith(SaveFile sav, PKM pk, EncounterCriteria criteria, Stopwatch clock, Func<PKM, string?>? differs)
    {
        var moves = pk.Moves.Where(m => m != 0).ToArray();
        var template = sav.BlankPKM;
        template.Species = pk.Species;
        template.Form = pk.Form;
        template.Gender = pk.Gender;
        Trace?.Invoke($"start {pk.Species}/{pk.Form} moves={string.Join(",", moves)} {template.GetType().Name}");

        // This game's own encounters first, then its event gifts (they keep the event's trainer name),
        // and Pokémon brought in from other games last.
        var native = GameUtil.GameVersions.Where(v => v.Context == sav.Context).ToArray();
        IEnumerable<IEncounterable> Native() => EncounterMovesetGenerator.GenerateEncounters(template, sav, moves, native);
        var candidates = Native().Where(e => e is not MysteryGift)
            .Concat(Native().Where(e => e is MysteryGift))
            .Concat(EncounterMovesetGenerator.GenerateEncounters(template, sav, moves)
                .Where(e => e.Context != sav.Context));

        int tries = 0;
        foreach (var enc in candidates)
        {
            if (clock.Elapsed > Budget || ++tries > MaxTries)
                break;
            if (enc is not IEncounterConvertible convertible || enc.LevelMin > pk.CurrentLevel)
                continue;

            PKM made;
            try { made = convertible.ConvertToPKM(sav, criteria); }
            catch { continue; }

            var result = EntityConverter.ConvertToType(made, sav.PKMType, out _);
            if (result is null)
                continue;

            var plain = result.Clone();
            CopySet(pk, result, keepAbility: true);
            var la = new LegalityAnalysis(result);
            if (la.Valid && Accept(result))
                return result;
            if (result.Ability != plain.Ability || result.AbilityNumber != plain.AbilityNumber)
            {
                // The chosen ability can't be had this way: keep the one the encounter gives.
                CopySet(pk, plain, keepAbility: false);
                if (new LegalityAnalysis(plain).Valid && Accept(plain))
                    return plain;
            }
            Trace?.Invoke($"{enc.GetType().Name} L{enc.LevelMin}: " + la.Report().Replace("\n", " | "));
        }
        return null;

        bool Accept(PKM made)
        {
            var why = differs?.Invoke(made);
            if (why is not null)
                Trace?.Invoke("legal but different: " + why);
            return why is null;
        }
    }

    /// <summary>Puts what the player chose back on the Pokémon made from the encounter.</summary>
    private static void CopySet(PKM from, PKM to, bool keepAbility)
    {
        // The encounter may be an earlier evolution (a Gabite for a Garchomp): evolve it.
        if (to.Species != from.Species || to.Form != from.Form)
        {
            to.Species = from.Species;
            to.Form = from.Form;
            if (!to.IsNicknamed)
                to.ClearNickname();
            if (to.Format >= 3)
                to.RefreshAbility(to.AbilityNumber >> 1);
            if (to is IScaledSizeValue size)
            {
                size.ResetHeight();
                size.ResetWeight();
            }
        }

        if (to.CurrentLevel < from.CurrentLevel)
        {
            to.CurrentLevel = from.CurrentLevel;
            to.EXP = Experience.GetEXP(from.CurrentLevel, to.PersonalInfo.EXPGrowth);
        }

        Span<ushort> moves = stackalloc ushort[4];
        from.GetMoves(moves);
        to.SetMoves(moves);
        to.HealPP();

        // Newer games also remember how each move was learned (TMs, the move shop, "plus" moves).
        var la = new LegalityAnalysis(to);
        to.SetRelearnMoves(la);
        if (to is ITechRecord records && to is not PA8) // Legends: Arceus uses the move shop instead
            records.SetRecordFlags(moves);
        if (to is IMoveShop8Mastery shop)
            shop.SetMoveShopFlags(moves, to);
        if (to is IPlusRecord plus && to.PersonalInfo is IPermitPlus permit)
            plus.SetPlusFlags(permit, PlusRecordApplicatorOption.LegalCurrent, new LegalityAnalysis(to));

        if (to.Format >= 2)
            to.HeldItem = from.HeldItem;
        if (from.IsNicknamed)
        {
            to.IsNicknamed = true;
            to.Nickname = from.Nickname;
        }

        Span<int> evs = stackalloc int[6];
        from.GetEVs(evs);
        to.SetEVs(evs);

        // The nature came from the encounter, which was asked for the set's nature where it allows one.

        // Keep the chosen ability when the game has a way to get it: Ability Capsule (the two normal ones)
        // or Ability Patch (the hidden one). The legality check afterwards has the final say.
        if (keepAbility && to.Format >= 8 && to.Ability != from.Ability)
        {
            var allowed = EncounterMutationUtil.GetSuggested(to.Context, (byte)to.CurrentLevel);
            int index = to.PersonalInfo.GetIndexOfAbility(from.Ability);
            bool ok = index switch
            {
                0 or 1 => to.AbilityNumber is 1 or 2 && allowed.HasFlag(EncounterMutation.CanAbilityCapsule),
                2 => allowed.HasFlag(EncounterMutation.CanAbilityPatch),
                _ => false,
            };
            if (ok)
            {
                to.Ability = from.Ability;
                to.AbilityNumber = 1 << index;
            }
        }

        if (to is IHyperTrain ht && from is IHyperTrain fh)
            ht.HyperTrainFlags = fh.HyperTrainFlags;
        if (to is ITeraType tt && from is ITeraType ft)
            tt.TeraTypeOverride = ft.TeraTypeOverride;

        // Let's Go: awakening values have a minimum for the level, and CP/size follow from the stats.
        if (to is IAwakened awakened)
            awakened.SetSuggestedAwakenedValues(to);

        to.ResetPartyStats();
        if (to is PB7 lgpe)
            lgpe.ResetCalculatedValues();
        to.RefreshChecksum();
    }
}
