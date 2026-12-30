namespace FleshAndFear.Mind;

/// <summary>
/// The Wasteland Remembers, when it is installed: it knows whether a rival, a bounty crew or a reprisal is on the way. Found by reflection the first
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
}
