using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace FleshAndFear.Needs;

/// <summary>
/// Who swings the pickaxe in Excavation, when it is installed. That mod makes diggers hungry faster through the engine's need rates, so it is asked
/// what it makes of a plain rate. With its "Hunger while digging" at 1 it says nothing, and digging counts as standing.
/// </summary>
public static class Digging
{
    /// <summary>
    /// Whether the player's person in <paramref name="slot"/> digs now, from a serial phase.
    /// </summary>
    public static bool Is(World world, int slot, CharacterCold cold)
    {
        if (!cold.IsPlayer) return false;

        foreach (var filter in world.SystemsOf<INeedRateFilter>())
            if (filter.GetType().Assembly.GetName().Name == Weather.Caves.Mod && Speeds(world, filter, world.Characters.IdOf(slot))) return true;
        return false;
    }

    /// <summary>
    /// Whether <paramref name="filter"/> makes <paramref name="who"/> hungry faster. One that throws does not: the game reports its fault.
    /// </summary>
    public static bool Speeds(World world, INeedRateFilter filter, CharacterId who)
    {
        try
        {
            return filter.Rate(world, new NeedRateAsk(world.Tick, who, NeedKind.Hunger, 1)) > 1;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
