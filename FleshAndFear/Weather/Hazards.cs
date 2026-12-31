using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Weather;

namespace FleshAndFear.Weather;

/// <summary>
/// The poison gas and the flames that drift over the world (docs/flesh-and-fear.md "Gas and flames"): the game's own local effects, which harm
/// whoever stands outside in them. From a serial phase only.
/// </summary>
public static class Hazards
{
    /// <summary>
    /// How far from the edge people already see it coming, and how far past the edge they get away to.
    /// </summary>
    public const float Near = 150, Clear = 250;

    static bool Is(WeatherAffecting kind) => kind is WeatherAffecting.Gas or WeatherAffecting.Burning;

    /// <summary>
    /// Whether there is any in the world now.
    /// </summary>
    public static bool Any(World world)
    {
        if (world.Weather is not { } weather) return false;
        foreach (var zone in weather.Zones)
            if (Is(zone.Affect)) return true;
        return false;
    }

    /// <summary>
    /// How near the gas or the flames (<paramref name="kind"/>) are to <paramref name="at"/>: 1 in them, 0 from <see cref="Near"/> outside their edge.
    /// </summary>
    public static float At(World world, Vector3 at, WeatherAffecting kind)
    {
        float most = 0;
        if (world.Weather is not { } weather) return most;
        foreach (var zone in weather.Zones)
            if (zone.Affect == kind && zone.Strength > 0) most = MathF.Max(most, Closeness(zone, at));
        return most;
    }

    static float Closeness(in WeatherAffectZone zone, Vector3 at) => Math.Clamp(1 - (Vector3.Distance(zone.Position, at) - zone.Radius) / Near, 0, 1);

    /// <summary>
    /// Whether neither gas nor flames are at or near <paramref name="at"/>.
    /// </summary>
    public static bool Safe(World world, Vector3 at) => At(world, at, WeatherAffecting.Gas) <= 0 && At(world, at, WeatherAffecting.Burning) <= 0;

    /// <summary>
    /// The nearest way out for someone at <paramref name="at"/>: straight away from the middle, or round to the sides where no one can stand or
    /// more of it lies; null when there is none.
    /// </summary>
    public static Vector3? Out(World world, Vector3 at)
    {
        WeatherAffectZone? worst = null;
        foreach (var zone in world.Weather?.Zones ?? [])
            if (Is(zone.Affect) && (worst is not { } w || Closeness(zone, at) > Closeness(w, at))) worst = zone;
        if (worst is not { } from) return null;

        float away = MathF.Atan2(at.Z - from.Position.Z, at.X - from.Position.X);
        for (int k = 0; k < 8; k++)
        {
            // 0, 45, -45, 90, -90... degrees from straight away.
            var (sin, cos) = MathF.SinCos(away + (k % 2 == 0 ? -1 : 1) * ((k + 1) / 2) * MathF.PI / 4);
            float x = from.Position.X + cos * (from.Radius + Clear), z = from.Position.Z + sin * (from.Radius + Clear);
            if (!world.Walkability.IsWalkable(x, z)) continue;

            var to = new Vector3(x, world.Walkability.GroundHeight(x, z), z);
            if (Safe(world, to)) return to;
        }

        return null;
    }
}
