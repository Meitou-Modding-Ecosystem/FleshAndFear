using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Weather;

namespace FleshAndFear.Weather;

/// <summary>
/// A cave people can walk into: its entrance, a place on the floor of its last room, and whether strangers can shelter there.
/// </summary>
public readonly record struct Cave(Vector2 Mouth, Vector3 Inside, bool Open);

/// <summary>
/// The caves of Excavation, when it is installed. Found by reflection the first time they are asked for, once every mod is loaded; without it there
/// are none. Its rock already shelters from the weather as the game's own shelters do (<see cref="IShelterSource"/>).
/// </summary>
public static class Caves
{
    /// <summary>
    /// The name of its assembly.
    /// </summary>
    internal const string Mod = "Excavation";

    /// <summary>
    /// Ticks a list is kept, and how far from the entrance the rock evens out the weather in full.
    /// </summary>
    const int Kept = 300;

    /// <inheritdoc cref="Kept"/>
    public const float Deep = 250;

    /// <summary>
    /// How deep a tunnel no cave belongs to counts, and how far from every entrance that is.
    /// </summary>
    const float Tunnel = 0.5f, NoCave = 1500;

    static Lazy<Func<IReadOnlyList<IReadOnlyDictionary<string, object>>>?> s_ask = new(() => AppDomain.CurrentDomain.GetAssemblies()
        .FirstOrDefault(a => a.GetName().Name == Mod)
        ?.GetType("Excavation.ExcavationApi")?.GetMethod("Caves", [])?.CreateDelegate<Func<IReadOnlyList<IReadOnlyDictionary<string, object>>>>());

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, Known> Lists = [];

    sealed class Known
    {
        public long Turn = -1;

        public IReadOnlyList<Cave> All = [];
    }

    /// <summary>
    /// The caves of <paramref name="world"/>, from a serial phase.
    /// </summary>
    public static IReadOnlyList<Cave> Of(World world)
    {
        if (s_ask.Value is not { } ask) return [];

        var known = Lists.GetOrCreateValue(world);
        long turn = world.Tick / Kept;
        if (known.Turn == turn) return known.All;

        known.Turn = turn;
        try
        {
            return known.All = [.. ask().Select(Read)];
        }
        catch (Exception e)
        {
            FleshAndFearApi.Log?.Invoke($"Excavation failed to tell where its caves are and is not asked again: {e}");
            s_ask = new((Func<IReadOnlyList<IReadOnlyDictionary<string, object>>>?)null);
            return known.All = [];
        }
    }

    /// <summary>
    /// A row of <c>ExcavationApi.Caves</c>. A town takes strangers in; any other cave only while nobody lives there and no mod has it.
    /// </summary>
    public static Cave Read(IReadOnlyDictionary<string, object> row) => new(
        new((float)(double)row["X"], (float)(double)row["Z"]),
        new((float)(double)row["InsideX"], (float)(double)row["InsideY"], (float)(double)row["InsideZ"]),
        (string)row["Kind"] == "Town" || !(bool)row["Occupied"] && !(bool)row["Taken"]);

    /// <summary>
    /// Whether <paramref name="source"/> is Excavation's rock.
    /// </summary>
    public static bool Is(IShelterSource source) => source.GetType().Assembly.GetName().Name == Mod;

    /// <summary>
    /// Whether <paramref name="at"/> is under the rock and <paramref name="far"/> from every entrance.
    /// </summary>
    public static bool WellInside(World world, Vector3 at, float far) =>
        Of(world).All(c => Vector2.Distance(c.Mouth, new(at.X, at.Z)) >= far) && Surroundings.Covers(world, at) is { } over && Is(over);

    /// <summary>
    /// How deep under the rock <paramref name="at"/> is, 0 at an entrance to 1: 0 for anywhere <paramref name="source"/> is not Excavation's.
    /// </summary>
    public static float Depth(World world, Vector3 at, IShelterSource source) =>
        Is(source) ? Depth(Of(world), at) : 0;

    /// <inheritdoc cref="Depth(World, Vector3, IShelterSource)"/>
    public static float Depth(IReadOnlyList<Cave> caves, Vector3 at)
    {
        float far = caves.Count == 0 ? NoCave : caves.Min(c => Vector2.Distance(c.Mouth, new(at.X, at.Z)));
        // The last room of a big cave lies farther from the entrance than that.
        if (far >= NoCave && caves.Any(c => Vector2.Distance(new(c.Inside.X, c.Inside.Z), new(at.X, at.Z)) < NoCave)) return 1;
        return far >= NoCave ? Tunnel : MathF.Min(far / Deep, 1);
    }
}
