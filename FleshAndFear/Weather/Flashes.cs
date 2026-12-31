using System.Numerics;
using FleshAndFear.Needs;
using FleshAndFear.Strain;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Weather;

namespace FleshAndFear.Weather;

/// <summary>
/// A flash of burning gas, for the eyes: when and where.
/// </summary>
public readonly record struct Flash(long Tick, Vector3 At);

/// <summary>
/// A fire someone lights in poison gas sets it off (docs/flesh-and-fear.md "Gas and flames"): one flash that burns and frightens everybody near,
/// friend and foe. Only a fire lit by hand does: torches and lamps would burn whole regions with no one there. <paramref name="frighten"/> adds stress.
/// </summary>
public sealed class Flashes(FleshAndFearSettings settings, PeopleBook book, Action<Person, float> frighten)
{
    /// <summary>
    /// How far a flash reaches, the flesh each part loses at its middle, and the stress and heat it leaves there.
    /// </summary>
    public const float Reach = 200, Burns = 25, Frightens = 40, Heats = 30;

    /// <summary>
    /// How much of what a machine has left before it is too hot goes at the middle.
    /// </summary>
    public const float HeatsMachine = 50;

    /// <summary>
    /// The ticks a flash is told to the interface for.
    /// </summary>
    const int Told = 60;

    readonly List<Flash> _latest = [];

    /// <summary>
    /// The latest flashes. Only for the eyes, so neither saved nor hashed.
    /// </summary>
    public IReadOnlyList<Flash> Latest(World world)
    {
        _latest.RemoveAll(f => world.Tick - f.Tick > Told || f.Tick > world.Tick);
        return [.. _latest];
    }

    /// <summary>
    /// Forgets them all: another world was loaded.
    /// </summary>
    public void Clear() => _latest.Clear();

    /// <summary>
    /// A fire caught at <paramref name="at"/>; true when gas there went up with it.
    /// </summary>
    public bool Lit(World world, Vector3 at)
    {
        if (Hazards.At(world, at, WeatherAffecting.Gas) < 1) return false;

        _latest.Add(new(world.Tick, at));
        var table = world.Characters;
        var strain = world.SystemOf<StrainSystem>();
        for (int slot = 0; slot < table.Next.Length; slot++)
        {
            ref readonly var hot = ref table.Next[slot];
            if (!hot.Alive || table.Cold(slot) is not { Medical: { Dead: false } medical } cold || world.Sight.Inside(slot)) continue;

            float share = 1 - Vector3.Distance(hot.Position, at) / Reach;
            if (share <= 0) continue;

            if (cold.Race is { IsRobot: true }) strain?.Scorch(world, slot, HeatsMachine * share);
            // The game's own burn, ten flesh for each unit of it.
            if (cold.Race?.ImmuneTo(WeatherAffecting.Burning) != true)
                medical.Burning(Burns / 10 * share, Math.Clamp(WeatherSystem.Protection(cold, WeatherAffecting.Burning), 0, 1));
            if (book.Find(cold.LastingId) is not { } person || !NeedsSystem.HasNeeds(cold)) continue;

            if (settings.Stress) frighten(person, Frightens * share);
            if (settings.Temperature) person.Heat = MathF.Min(person.Heat + Heats * share, MathF.Max(person.Heat, Rates.Extreme - 1));
        }

        return true;
    }
}
