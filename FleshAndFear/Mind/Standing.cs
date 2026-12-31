using System.Numerics;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;

namespace FleshAndFear.Mind;

/// <summary>
/// What courage and flight do to a person's name among its companions (docs/flesh-and-fear.md "Standing"). This mod only says what was seen;
/// Living Voices, when it is installed, keeps what they think of each other.
/// </summary>
public static class Standing
{
    /// <summary>
    /// The change in warmth, trust and respect toward someone who ran and left a companion lying, and toward someone who beat a fear.
    /// </summary>
    public static readonly (int Warmth, int Trust, int Respect) LeftBehind = (-3, -8, -6), BeatFear = (1, 3, 6);

    /// <summary>
    /// Where the opinions go, observer first; the tests listen here.
    /// </summary>
    internal static Action<World, LastingId, LastingId, (int Warmth, int Trust, int Respect)> Tell { get; set; } = LivingVoices.Record;

    /// <summary>
    /// The person in <paramref name="slot"/> runs in panic. If that leaves a companion lying, those who see it think less of it. Returns them,
    /// nearest first: nobody when no one was left or no one saw.
    /// </summary>
    public static IReadOnlyList<int> Fled(World world, int slot, Func<World, int, int, bool>? sees = null) =>
        LeavesOne(world, slot) ? Seen(world, slot, LeftBehind, sees) : [];

    /// <summary>
    /// The person in <paramref name="slot"/> beat a kind it feared: those who see it think more of it.
    /// </summary>
    public static void Overcame(World world, int slot, Func<World, int, int, bool>? sees = null) => Seen(world, slot, BeatFear, sees);

    static bool LeavesOne(World world, int slot)
    {
        var table = world.Characters;
        for (int other = 0; other < table.Next.Length; other++)
            if (Companion(table, slot, other) is { Medical: { Dead: false, Incapacitated: true }, InSomething: HeldState.None } cold && cold.CarriedBy.IsNone)
                return true;

        return false;
    }

    static List<int> Seen(World world, int slot, (int, int, int) change, Func<World, int, int, bool>? sees)
    {
        var table = world.Characters;
        var about = table.Cold(slot)!.LastingId;
        var saw = new List<(float Far, int Slot)>();
        for (int other = 0; other < table.Next.Length; other++)
        {
            if (Companion(table, slot, other) is not { } cold || !Witnesses.Awake(cold)) continue;
            float far = Vector3.Distance(table.Next[other].Position, table.Next[slot].Position);
            if (!(sees?.Invoke(world, other, slot) ?? Witnesses.Notices(world, other, slot, far))) continue;

            Tell(world, world.LastingIds.GetOrGive(table.IdOf(other)), about, change);
            saw.Add((far, other));
        }

        return [.. saw.Order().Select(w => w.Slot)];
    }

    /// <summary>
    /// The living companion of <paramref name="slot"/> in <paramref name="other"/>, no animal, near enough to see it; or null.
    /// </summary>
    static CharacterCold? Companion(CharacterTable table, int slot, int other)
    {
        ref readonly var hot = ref table.Next[other];
        if (other == slot || !hot.Alive || hot.Dormant || Vector3.Distance(hot.Position, table.Next[slot].Position) > Witnesses.Sight) return null;
        return table.Cold(other) is { IsPlayer: true } cold && cold.Faction == table.Cold(slot)!.Faction && !SquadRegistry.IsAnimal(cold) ? cold : null;
    }

    /// <summary>
    /// Living Voices' <c>RecordEventByName</c>, called by reflection so neither mod needs the other.
    /// </summary>
    static class LivingVoices
    {
        static MethodInfo? s_record = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "LivingVoices")?.GetType("LivingVoices.LivingVoicesApi")
            ?.GetMethod("RecordEventByName", [typeof(World), typeof(ulong), typeof(ulong), typeof(int), typeof(int), typeof(int), typeof(string), typeof(string), typeof(int)]);

        public static void Record(World world, LastingId observer, LastingId about, (int Warmth, int Trust, int Respect) change)
        {
            try
            {
                s_record?.Invoke(null, [world, observer.Value, about.Value, change.Warmth, change.Trust, change.Respect, "", "", 3]);
            }
            catch (Exception e)
            {
                FleshAndFearApi.Log?.Invoke($"Living Voices failed to take what people think of each other and is not told again: {e}");
                s_record = null;
            }
        }
    }
}
