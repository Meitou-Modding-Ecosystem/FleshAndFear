using Meitou.Simulation;

namespace FleshAndFear.Mind;

/// <summary>
/// The Wasteland Remembers, when it is installed: it knows whether a rival, a bounty crew or a reprisal is on the way, and the titles each of the
/// squad earned. Found by reflection the first
/// time it is asked, once every mod is loaded; without it nobody is ever hunted. It knows of one squad only, so with several clans in a game it is not asked.
/// </summary>
public static class WastelandLink
{
    /// <summary>
    /// How much of the usual stress wears off while someone is after them.
    /// </summary>
    public const float HuntedCalm = 0.5f;

    static Lazy<Func<bool>?> s_underway = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "LivingWastelandMeitou")
        ?.GetType("LivingWasteland.MeitouMod.WastelandApi")?.GetMethod("HuntUnderway")?.CreateDelegate<Func<bool>>());

    /// <summary>
    /// Whether someone is hunting the players' people now.
    /// </summary>
    public static bool Hunted()
    {
        try
        {
            return s_underway.Value?.Invoke() == true;
        }
        catch (Exception e)
        {
            FleshAndFearApi.Log?.Invoke($"The Wasteland Remembers failed to say who is hunted and is not asked again: {e}");
            s_underway = new((Func<bool>?)null);
            return false;
        }
    }

    /// <summary>
    /// The titles of its people who fight, stand and do not stay down: companions take heart beside them. Not those of cruelty, trade or travel.
    /// </summary>
    static readonly HashSet<string> Fighters = new(StringComparer.Ordinal)
    {
        "hardhand", "bonepicker", "longshadow", "fist", "breaker", "veteran", "oldhand", "brawler", "hardtokill", "unburied", "laststand", "championbreaker",
    };

    static Lazy<Func<ulong, IReadOnlyList<IReadOnlyDictionary<string, object>>>?> s_titles = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "LivingWastelandMeitou")
        ?.GetType("LivingWasteland.MeitouMod.WastelandApi")?.GetMethod("TitlesOf", [typeof(ulong)])
        ?.CreateDelegate<Func<ulong, IReadOnlyList<IReadOnlyDictionary<string, object>>>>());

    /// <summary>
    /// Whether <paramref name="cold"/> holds a title of its own as a fighter (that mod's interface from version 10 on).
    /// </summary>
    public static bool Renowned(CharacterCold cold)
    {
        if (s_titles.Value is not { } titles || cold.LastingId.IsNone) return false;

        try
        {
            return IsFighter(titles(cold.LastingId.Value));
        }
        catch (Exception e)
        {
            FleshAndFearApi.Log?.Invoke($"The Wasteland Remembers failed to tell people's titles and is not asked again: {e}");
            s_titles = new((Func<ulong, IReadOnlyList<IReadOnlyDictionary<string, object>>>?)null);
            return false;
        }
    }

    /// <summary>
    /// Whether one of <paramref name="titles"/>, not the whole squad's, is a fighter's.
    /// </summary>
    internal static bool IsFighter(IEnumerable<IReadOnlyDictionary<string, object>> titles) =>
        titles.Any(t => t.GetValueOrDefault("Squad") is false && t.GetValueOrDefault("Id") is string id && Fighters.Contains(id));
}
