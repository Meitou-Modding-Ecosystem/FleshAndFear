using FleshAndFear.Mind;
using FleshAndFear.Needs;

namespace FleshAndFear.Weather;

/// <summary>
/// What living in the cold leaves in someone (docs/flesh-and-fear.md "Life in the cold"): days of it harden the body and teach the hands, but cold
/// at its worst, again and again without rest, wears a person down until it fears the cold. Company and good nights end that fear.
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
    /// The cold that wears someone down.
    /// </summary>
    public const float WearsAt = -75;

    /// <summary>
    /// How worn an hour of it leaves someone, an hour of freezing, and a limb lost to it; at 1 it is afraid of the cold.
    /// </summary>
    const float Wears = 0.08f, WearsFreezing = 0.15f, WearsLimb = 0.6f;

    /// <summary>
    /// How worn someone is when it says so.
    /// </summary>
    public const float Worn = 0.5f;

    /// <summary>
    /// What an hour takes off that anywhere, and by a fire or in a bed; company makes it faster.
    /// </summary>
    const float Rests = 0.01f, RestsWell = 0.04f, RestsInCompany = 1.5f;

    /// <summary>
    /// How much of the fear a good day of cold ends: alone, in company, and more when comforted.
    /// </summary>
    const float Alone = 0.12f, InCompany = 0.34f, Comforted = 0.16f;

    /// <summary>
    /// The days that beating the fear teaches at once.
    /// </summary>
    const float Overcoming = 2;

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
    /// How well the person lights a fire in foul weather, 0 to 1; fear makes its hands shake.
    /// </summary>
    public static float Hands(Person person) => Known(person.ColdDays) * (1 - person.ColdFear / 2);

    /// <summary>
    /// 0 for someone new to the cold, to 4 for its veteran.
    /// </summary>
    public static int Stage(float days) => Stages.Count(from => days >= from);

    /// <summary>
    /// Lets the cold teach, wear down or let go over <paramref name="hours"/>; what the person would say of it, or null.
    /// <paramref name="toll"/> is how hard the cold takes this person (<see cref="Toll"/>).
    /// </summary>
    public static Voice.Topic? Pass(Person person, float hours, bool resting, bool company, float toll)
    {
        int stage = Stage(person.ColdDays);
        float worn = person.ColdWorn;
        bool feared = person.ColdFear > 0, began = false;

        person.ColdRoom = MathF.Min(person.ColdRoom + hours / 24, 1);
        if (person.Heat <= TeachesAt)
        {
            began = person.ColdSpell == 0;
            person.ColdSpell += hours;
            person.ColdAway = 0;
            if (company) person.ColdCompany += hours;
            person.ColdWorst = MathF.Min(person.ColdWorst, person.Heat);
            person.ColdComforted |= person.ComfortHours > 0;
        }
        else
        {
            person.ColdAway += hours;
            if (person.Heat > OverAt && person.ColdSpell > 0) End(person);
            if (person.ColdAway > FadesAfter)
                person.ColdDays = MathF.Max(person.ColdDays - FadesADay * hours / 24, MathF.Min(person.ColdDays, person.ColdBest * Stays));
        }

        if (person.Heat <= WearsAt) Wear(person, (person.Heat <= -Rates.Extreme ? WearsFreezing : Wears) * hours * toll);
        else if (person.Heat > TeachesAt) person.ColdWorn = MathF.Max(person.ColdWorn - (resting ? RestsWell : Rests) * (company ? RestsInCompany : 1) * hours, 0);

        if (!feared && person.ColdFear > 0) return Voice.Topic.ColdMarked;
        if (feared && person.ColdFear == 0) return Voice.Topic.ColdOvercome;
        if (worn < Worn && person.ColdWorn >= Worn) return Voice.Topic.ColdWorn;
        if (began && feared) return Voice.Topic.ColdDread;
        return Stage(person.ColdDays) > stage ? Voice.Topic.ColdUsed : null;
    }

    /// <summary>
    /// How hard the cold takes the person: easier in company, on the bold, the confident and those used to it, harder on the gloomy.
    /// </summary>
    public static float Toll(Person person, bool company, int bold) => (company ? 0.8f : 1.3f) * (1 - bold / 400f) * (1 - Known(person.ColdDays) / 2)
        * (1 + 0.15f * (Moods.Tier(person, Moods.Gloom) - Moods.Tier(person, Moods.Confidence)));

    /// <summary>
    /// The cold took a limb of the person.
    /// </summary>
    public static void Maim(Person person) => Wear(person, WearsLimb);

    /// <summary>
    /// Forgets how worn and afraid the person is: the settings turned that off.
    /// </summary>
    public static void Calm(Person person) => (person.ColdWorn, person.ColdFear) = (0, 0);

    static void Wear(Person person, float amount)
    {
        person.ColdWorn += amount;
        if (person.ColdWorn < 1) return;

        (person.ColdWorn, person.ColdFear) = (0, 1);
        Moods.Panicked(person);
    }

    /// <summary>
    /// The person is warm again: it learned of the cold spell, and one it got through well ends some of its fear.
    /// </summary>
    static void End(Person person)
    {
        float day = MathF.Min(person.ColdSpell / HoursADay, person.ColdRoom);
        person.ColdRoom -= day;
        person.ColdDays += person.ColdFear > 0 ? day / 2 : day;
        if (person.ColdFear > 0 && person.ColdWorst > WearsAt)
        {
            bool company = person.ColdCompany >= person.ColdSpell / 2;
            person.ColdFear -= day * ((company ? InCompany : Alone) + (person.ColdComforted ? Comforted : 0));
            if (person.ColdFear <= 0.01f)
            {
                person.ColdFear = 0;
                person.ColdDays += Overcoming;
                Moods.Won(person, overcame: true);
            }
        }

        person.ColdBest = MathF.Max(person.ColdBest, person.ColdDays);
        (person.ColdSpell, person.ColdCompany, person.ColdWorst, person.ColdComforted) = (0, 0, 0, false);
    }
}
