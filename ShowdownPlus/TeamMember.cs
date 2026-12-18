using PKHeX.Core;

namespace ShowdownPlus;

/// <summary>
/// One Pokémon on a team, as edited in the Team Builder. It's a Showdown-style set (<see cref="IBattleTemplate"/>),
/// so it goes through exactly the same import logic as pasted text.
/// </summary>
public sealed class TeamMember : IBattleTemplate
{
    // Stat order PKHeX uses for EV and IV arrays.
    public const int HP = 0, Atk = 1, Def = 2, Spe = 3, SpA = 4, SpD = 5;

    public EntityContext Context { get; set; }
    public ushort Species { get; set; }
    public byte Form { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public byte? Gender { get; set; }
    public int HeldItem { get; set; }
    public int Ability { get; set; } = -1;
    public byte Level { get; set; } = 100;
    public bool Shiny { get; set; }
    public byte Friendship { get; set; } = 255;
    public string FormName => string.Empty;
    public sbyte HiddenPowerType { get; set; } = -1;
    public int[] EVs { get; set; } = new int[6];
    public int[] IVs { get; set; } = [31, 31, 31, 31, 31, 31];
    public ushort[] Moves { get; set; } = new ushort[4];
    public bool IsChampions => false;
    public bool CanGigantamax { get; set; }
    public byte DynamaxLevel { get; set; } = 10;
    public Nature Nature { get; set; } = Nature.Random;
    public MoveType TeraType { get; set; } = MoveType.Any;

    public static TeamMember Create(SaveFile sav, ushort species) => new() { Context = sav.Context, Species = species };

    /// <summary>Copies a pasted Showdown set so it can be edited.</summary>
    public static TeamMember From(IBattleTemplate s, EntityContext context) => new()
    {
        Context = context,
        Species = s.Species,
        Form = s.Form,
        Nickname = s.Nickname,
        Gender = s.Gender,
        HeldItem = ItemConverter.GetItemForFormat(s.HeldItem, s.Context, context),
        Ability = s.Ability,
        Level = s.Level,
        Shiny = s.Shiny,
        Friendship = s.Friendship,
        HiddenPowerType = s.HiddenPowerType,
        EVs = [.. s.EVs],
        IVs = [.. s.IVs],
        Moves = [.. s.Moves],
        CanGigantamax = s.CanGigantamax,
        DynamaxLevel = s.DynamaxLevel,
        Nature = s.Nature,
        TeraType = s.TeraType,
    };

    /// <summary>PKHeX ignores all moves if the first slot is empty, so shift moves to the front.</summary>
    public void CompactMoves()
    {
        var list = Moves.Where(m => m != 0).Distinct().ToList();
        while (list.Count < 4)
            list.Add(0);
        Moves = [.. list.Take(4)];
    }

    /// <summary>Text for Pokémon Showdown's Import/Export box.</summary>
    public string ToShowdownText(SaveFile sav, bool hax)
    {
        CompactMoves();
        var pk = ShowdownImporter.Build(sav, this, hax, [], includeParseErrors: false, "en");
        return pk is null ? string.Empty : ShowdownParsing.GetShowdownText(pk);
    }
}

/// <summary>
/// A plain-English EV spread to choose from instead of typing numbers.
/// </summary>
public sealed record TrainingPreset(string Name, string Hint, int[] EVs)
{
    public override string ToString() => Name;

    public static readonly TrainingPreset Custom = new("Custom (type your own numbers)", "Spread up to 510 points, max 252 in one stat.", []);

    public static readonly TrainingPreset[] All =
    [
        new("No training", "All stats stay at their natural values.", Spread()),
        new("Fast hitter (Attack + Speed)", "Moves first and hits hard with physical moves.", Spread(atk: 252, spe: 252, hp: 4)),
        new("Fast special hitter (Sp. Atk + Speed)", "Moves first and hits hard with special moves.", Spread(spa: 252, spe: 252, hp: 4)),
        new("Strong and sturdy (HP + Attack)", "Hits hard with physical moves and takes hits well.", Spread(hp: 252, atk: 252, spd: 4)),
        new("Special and sturdy (HP + Sp. Atk)", "Hits hard with special moves and takes hits well.", Spread(hp: 252, spa: 252, spd: 4)),
        new("Physical wall (HP + Defense)", "Takes physical hits (punches, bites, tackles).", Spread(hp: 252, def: 252, spd: 4)),
        new("Special wall (HP + Sp. Def)", "Takes special hits (beams, fire, water, etc.).", Spread(hp: 252, spd: 252, def: 4)),
        Custom,
    ];

    private static int[] Spread(int hp = 0, int atk = 0, int def = 0, int spe = 0, int spa = 0, int spd = 0) => [hp, atk, def, spe, spa, spd];

    /// <summary>The preset matching these EVs, or <see cref="Custom"/>.</summary>
    public static TrainingPreset Match(int[] evs) =>
        All.FirstOrDefault(p => p != Custom && p.EVs.SequenceEqual(evs)) ?? Custom;
}
