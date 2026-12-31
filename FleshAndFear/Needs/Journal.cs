using System.Globalization;
using Meitou.Simulation;

namespace FleshAndFear.Needs;

/// <summary>
/// Writes to the game's log what befell the players' people and why, so a report of a sudden death explains itself. Only turning points: a line
/// for a death, a collapse, a dead limb, a panic, an illness, never one for the hours between.
/// </summary>
static class Journal
{
    /// <summary>
    /// Notes <paramref name="what"/> happened to the character, with its needs as they stand.
    /// </summary>
    public static void Note(World world, CharacterCold cold, Person person, FleshAndFearSettings settings, string what)
    {
        if (FleshAndFearApi.Log is not { } log) return;

        int day = (int)(world.GameHours / 24) + 1;
        double hour = (world.GameHours % 24 + 24) % 24;
        log(string.Create(CultureInfo.InvariantCulture,
            $"day {day} {(int)hour:00}:{(int)(hour % 1 * 60):00} {cold.Name} {what} (water {person.Water:0}, dry {person.DryHours:0.0} h, heat {person.Heat:0}, around {person.Around:0}, extreme {person.ExtremeHours:0.0} h, wet {person.Wet:0}, stress {person.Stress:0}, {settings.Pace})"));
    }
}
