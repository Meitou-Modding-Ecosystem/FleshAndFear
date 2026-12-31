using Meitou.Simulation;

namespace FleshAndFear.Water;

/// <summary>
/// The water captors give: enough to live, never enough to stop being thirsty (docs/flesh-and-fear.md "Water").
/// </summary>
public static class Captivity
{
    /// <summary>
    /// The water at which a captive gets a cup, and what the cup brings it to: always Thirsty, never at the worst of it.
    /// </summary>
    public const float RationAt = 12, RationTo = 24;

    /// <summary>
    /// The water at which a companion by the cage hands some through the bars.
    /// </summary>
    public const float HandedAt = 25;

    /// <summary>
    /// Whether someone else keeps this character alive: a slave, or one in a cage or restraint that is no player's. The game feeds the same people.
    /// </summary>
    public static bool Kept(World world, CharacterCold cold)
    {
        if (cold.SlaveState == 1) return true;
        if (!cold.IsImprisoned) return false;

        var cage = cold.InWhat is { } id ? world.Fixtures.Find(id) : null;
        return cage is not { Owner: >= 0 } || world.Players.Of(cage.Owner) is null;
    }
}
