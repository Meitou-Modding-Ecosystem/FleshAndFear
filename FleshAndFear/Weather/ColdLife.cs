using FleshAndFear.Needs;

namespace FleshAndFear.Weather;

/// <summary>
/// What living in the cold leaves in someone (docs/flesh-and-fear.md "Life in the cold"): days of it harden the body and teach the hands,
/// and some of that fades far from it.
/// </summary>
public static class ColdLife
{
    /// <summary>
    /// The temperature down from which the cold teaches, and up from which a cold spell is over.
    /// </summary>
    public const float TeachesAt = -25, OverAt = -10;

    /// <summary>
    /// The hours of cold that teach a day's worth; a day never teaches more.
    /// </summary>
    public const float HoursADay = 6;

    /// <summary>
    /// The days that teach about two thirds of all there is to know, and the share of the cold a veteran no longer feels.
    /// </summary>
    const float Scale = 13, MostHardy = 0.3f;

    /// <summary>
    /// The hours away from the cold after which its lessons fade, by how much a day, and the share that always stays.
    /// </summary>
    public const float FadesAfter = 240;

    /// <inheritdoc cref="FadesAfter"/>
    const float FadesADay = 0.25f, Stays = 0.5f;

    /// <summary>
    /// The days from which each stage is reached.
    /// </summary>
    static readonly float[] Stages = [3, 10, 30, 60];

    /// <summary>
    /// How far someone with <paramref name="days"/> of cold is on the way to knowing all of it, 0 to 1: fast at first, then slow.
    /// </summary>
    static float Known(float days) => 1 - MathF.Exp(-days / Scale);

    /// <summary>
    /// The share of the cold the person feels.
    /// </summary>
    public static float Felt(Person person) => 1 - MostHardy * Known(person.ColdDays);

    /// <summary>
    /// How well the person lights a fire in foul weather, 0 to 1.
    /// </summary>
    public static float Hands(Person person) => Known(person.ColdDays);

    /// <summary>
    /// 0 for someone new to the cold, to 4 for its veteran.
    /// </summary>
    public static int Stage(float days) => Stages.Count(from => days >= from);

    /// <summary>
    /// Lets the cold teach or its lessons fade over <paramref name="hours"/>; whether the person reached a new stage.
    /// </summary>
    public static bool Pass(Person person, float hours)
    {
        int stage = Stage(person.ColdDays);
        person.ColdRoom = MathF.Min(person.ColdRoom + hours / 24, 1);
        if (person.Heat <= TeachesAt)
        {
            person.ColdSpell += hours;
            person.ColdAway = 0;
        }
        else
        {
            person.ColdAway += hours;
            if (person.Heat > OverAt && person.ColdSpell > 0) End(person);
            if (person.ColdAway > FadesAfter)
                person.ColdDays = MathF.Max(person.ColdDays - FadesADay * hours / 24, MathF.Min(person.ColdDays, person.ColdBest * Stays));
        }

        return Stage(person.ColdDays) > stage;
    }

    /// <summary>
    /// The person is warm again: it learned of the cold spell.
    /// </summary>
    static void End(Person person)
    {
        float day = MathF.Min(person.ColdSpell / HoursADay, person.ColdRoom);
        person.ColdRoom -= day;
        person.ColdDays += day;
        person.ColdBest = MathF.Max(person.ColdBest, person.ColdDays);
        person.ColdSpell = 0;
    }
}
