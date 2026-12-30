using Meitou.Simulation;

namespace FleshAndFear.Strain;

/// <summary>
/// KenZzz, when it is installed: it knows how rested the players' people are. Found by reflection the first time it is asked, once every mod is
/// loaded, as its docs ask; without it nobody is ever tired here.
/// </summary>
public static class KenZzzLink
{
    static Lazy<Func<World, CharacterId, float?>?> s_stamina = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == "KenZzz")
        ?.GetType("KenZzz.KenZzzApi")?.GetMethod("Stamina", [typeof(World), typeof(CharacterId)])?.CreateDelegate<Func<World, CharacterId, float?>>());

    /// <summary>
    /// How rested <paramref name="who"/> is, 0 to 100; null when nobody knows.
    /// </summary>
    public static float? Stamina(World world, CharacterId who)
    {
        try
        {
            return s_stamina.Value?.Invoke(world, who);
        }
        catch (Exception e)
        {
            FleshAndFearApi.Log?.Invoke($"KenZzz failed to say who is tired and is not asked again: {e}");
            s_stamina = new((Func<World, CharacterId, float?>?)null);
            return null;
        }
    }
}
