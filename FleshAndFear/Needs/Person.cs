using FleshAndFear.Mind;

namespace FleshAndFear.Needs;

/// <summary>
/// One person's needs.
/// </summary>
public sealed class Person
{
    /// <summary>
    /// 100 (had enough to drink) to 0 (dried out).
    /// </summary>
    public float Water { get; set; } = Rates.Full;

    /// <summary>
    /// -100 (freezing) through 0 (well) to 100 (heatstroke).
    /// </summary>
    public float Heat { get; set; }

    /// <summary>
    /// 0 (dry) to 100 (soaked).
    /// </summary>
    public float Wet { get; set; }

    /// <summary>
    /// Game hours it is still ill from foul water.
    /// </summary>
    public float SickHours { get; set; }

    /// <summary>
    /// Game hours it is still drunk (<see cref="Liquor"/>).
    /// </summary>
    public float DrunkHours { get; set; }

    /// <summary>
    /// Whether many dead lay around it at the last update; found again at each, so not saved.
    /// </summary>
    public bool AmongDead { get; set; }

    /// <summary>
    /// Game hours its canteen has stood at a fire with foul water.
    /// </summary>
    public float BoilHours { get; set; }

    /// <summary>
    /// The temperature the surroundings pulled it to at the last update; found again at each, so not saved.
    /// </summary>
    public float Around { get; set; }

    /// <summary>
    /// 0 (calm) to 100 (panic).
    /// </summary>
    public float Stress { get; set; }

    /// <summary>
    /// Game hours spent at no water; at <see cref="Rates.DeadlyHours"/> it kills.
    /// </summary>
    public float DryHours { get; set; }

    /// <summary>
    /// Game hours spent at either end of <see cref="Heat"/>; at <see cref="Rates.DeadlyHours"/> it kills.
    /// </summary>
    public float ExtremeHours { get; set; }

    /// <summary>
    /// What it remembers of each <see cref="Kind"/>, by key, in key order so saves and the state hash come out the same on every machine.
    /// </summary>
    public SortedDictionary<string, Memory> Memories { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The key of the kind that struck it last, or null when nobody did lately, and the game hours since.
    /// </summary>
    public string? LastFoe { get; set; }

    /// <inheritdoc cref="LastFoe"/>
    public float BlowHours { get; set; }

    /// <summary>
    /// Whether it was down at the last update.
    /// </summary>
    public bool WasDown { get; set; }

    /// <summary>
    /// Whether the log told of this spell of collapses already (<see cref="Journal"/>). Changes nothing else, so not saved.
    /// </summary>
    public bool Told { get; set; }

    /// <summary>
    /// Whether it runs in panic (<see cref="Panic"/>), and for how many seconds.
    /// </summary>
    public bool Panicking { get; set; }

    /// <inheritdoc cref="Panicking"/>
    public float PanicSeconds { get; set; }

    /// <summary>
    /// Seconds of the panic since it last sensed an enemy.
    /// </summary>
    public float SafeSeconds { get; set; }

    /// <summary>
    /// How many ways it tried in a row that led nowhere.
    /// </summary>
    public int Blocked { get; set; }

    /// <summary>
    /// The run speed the player had set before the panic, given back after it.
    /// </summary>
    public byte SpeedBefore { get; set; }

    /// <summary>
    /// The hours each limb has been frozen through, 0 for a sound one (<see cref="Weather.Frost"/>).
    /// </summary>
    public float[] Frozen { get; } = new float[Weather.Frost.Limbs];

    /// <summary>
    /// The hours each limb has been dead, 0 for a living one.
    /// </summary>
    public float[] Dead { get; } = new float[Weather.Frost.Limbs];

    /// <summary>
    /// Game hours the last tea still warms, the wet cloth still cools, and until comfort helps again.
    /// </summary>
    public float TeaHours { get; set; }

    /// <inheritdoc cref="TeaHours"/>
    public float CoolHours { get; set; }

    /// <inheritdoc cref="TeaHours"/>
    public float ComfortHours { get; set; }

    /// <summary>
    /// The slow moods, 0 to 100 each (<see cref="Mind.Moods"/>).
    /// </summary>
    public float[] Moods { get; } = new float[Mind.Moods.Count];

    /// <summary>
    /// How out of breath it is, 0 to 100, for the ears only: kept, saved and hashed by <see cref="Strain.StrainSystem"/>.
    /// </summary>
    public float Winded { get; set; }

    /// <summary>
    /// The days of cold it lived and learned from (<see cref="Weather.ColdLife"/>), the most it ever had, and how much of a day it can still learn now.
    /// </summary>
    public float ColdDays { get; set; }

    /// <inheritdoc cref="ColdDays"/>
    public float ColdBest { get; set; }

    /// <inheritdoc cref="ColdDays"/>
    public float ColdRoom { get; set; } = 1;

    /// <summary>
    /// The hours since the cold, those of the cold spell it is in, those of it in company, the worst temperature of it, and whether someone comforted it.
    /// </summary>
    public float ColdAway { get; set; }

    /// <inheritdoc cref="ColdAway"/>
    public float ColdSpell { get; set; }

    /// <inheritdoc cref="ColdAway"/>
    public float ColdCompany { get; set; }

    /// <inheritdoc cref="ColdAway"/>
    public float ColdWorst { get; set; }

    /// <inheritdoc cref="ColdAway"/>
    public bool ColdComforted { get; set; }

    /// <summary>
    /// How worn down by the cold it is, 0 to 1, and how much it fears it, 0 to 1.
    /// </summary>
    public float ColdWorn { get; set; }

    /// <inheritdoc cref="ColdWorn"/>
    public float ColdFear { get; set; }

    /// <summary>
    /// What the cold left in it, as saved and hashed.
    /// </summary>
    public float[] ColdLife
    {
        get => [ColdDays, ColdBest, ColdRoom, ColdAway, ColdSpell, ColdCompany, ColdWorst, ColdComforted ? 1 : 0, ColdWorn, ColdFear];
        set => (ColdDays, ColdBest, ColdRoom, ColdAway, ColdSpell, ColdCompany, ColdWorst, ColdComforted, ColdWorn, ColdFear) =
            (value[0], value[1], value[2], value[3], value[4], value[5], value[6], value[7] > 0, value[8], value[9]);
    }

    /// <summary>
    /// The memory of <paramref name="kind"/>, made the first time.
    /// </summary>
    public Memory Remember(Kind kind)
    {
        if (!Memories.TryGetValue(kind.Key, out var memory)) Memories[kind.Key] = memory = new Memory();
        (memory.Name, memory.IsOne) = (kind.Name, kind.IsOne);
        return memory;
    }
}
