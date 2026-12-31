using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Player;

namespace FleshAndFear.Water;

/// <summary>
/// The players' people who get thirsty with nothing left to drink and walk to a well by themselves (docs/flesh-and-fear.md "Water"): they leave
/// their job for it, drink, fill their canteens and go back to it. An order, a fight, Hold and Sneak all keep them where they are.
/// <paramref name="find"/> gives the nearest well to a place within a reach. A walk under way is not saved: after a load it is a plain order.
/// </summary>
public sealed class WellTrips(Func<World, Vector3, float, Vector3?> find)
{
    /// <summary>
    /// How far someone goes for water.
    /// </summary>
    public const float Reach = 2000;

    /// <summary>
    /// How far from the well people stand, each on its own side, and how near that place counts as there.
    /// </summary>
    const float Beside = 45, Arrives = 15;

    /// <summary>
    /// The longest walk in ticks, and the ticks before another try when there is no well or no way to it.
    /// </summary>
    const int LongestWalk = 9000, Again = 1800;

    /// <summary>
    /// How many points of water earlier than the last some go, so a whole base does not down tools at once.
    /// </summary>
    const int Spread = 10;

    sealed record Trip(CharacterId Who, Vector3 Goal, Vector3 Origin, long Since);

    readonly SortedDictionary<int, Trip> _trips = [];

    readonly SortedDictionary<int, (CharacterId Who, long Tick)> _again = [];

    /// <summary>
    /// Where the character in <paramref name="slot"/> is walking for water; null when it is not.
    /// </summary>
    public Vector3? Of(int slot) => _trips.TryGetValue(slot, out var trip) ? trip.Goal : null;

    /// <summary>
    /// The water at which the person with <paramref name="lastingId"/> sets out.
    /// </summary>
    public static float GoesAt(ulong lastingId) => Thirst.DrinksAt - lastingId % Spread;

    /// <summary>
    /// Sends the person off or sees it on its way; true when it has just got to the well, to drink there.
    /// </summary>
    public bool Update(World world, int slot, CharacterCold cold, Person person, bool danger)
    {
        var who = world.Characters.IdOf(slot);
        if (_trips.TryGetValue(slot, out var trip))
        {
            if (trip.Who == who) return Walk(world, slot, cold, person, trip, danger);
            _trips.Remove(slot);
        }

        if (person.Water > GoesAt(cold.LastingId.Value) || danger || cold.OrderQueue.Count > 0 || !Free(cold, person)) return false;
        // A few drops in the canteen are not water to rely on.
        if (cold.Inventory is { } bag && bag.All().Where(i => !WaterItems.Dirty(i)).Sum(WaterItems.Left) >= Thirst.Sip) return false;
        if (_again.TryGetValue(slot, out var again) && again.Who == who && world.Tick < again.Tick) return false;

        _again.Remove(slot);
        var here = world.Characters.Next[slot].Position;
        if (find(world, here, Reach) is not { } well)
        {
            _again[slot] = (who, world.Tick + Again);
            return false;
        }

        var (sin, cos) = MathF.SinCos(slot * 2.4f);
        var goal = well + new Vector3(sin, 0, cos) * Beside;
        goal.Y = world.Walkability.GroundHeight(goal.X, goal.Z);
        _trips[slot] = new Trip(who, goal, here, world.Tick);
        world.GiveOrder(who, TaskType.MoveCusOrdered, point: goal);
        return false;
    }

    /// <summary>
    /// Follows a walk: true at its end by the well. Another order, a fight or danger ends it without a word.
    /// </summary>
    bool Walk(World world, int slot, CharacterCold cold, Person person, Trip trip, bool danger)
    {
        var front = cold.OrderQueue.Front;
        bool walking = front is { IsMove: true } && Flat(front.Point, trip.Goal) <= 1;
        if (front is not null && !walking)
        {
            _trips.Remove(slot);
            return false;
        }

        bool there = Flat(world.Characters.Next[slot].Position, trip.Goal) <= Arrives;
        if (!danger && Free(cold, person) && !there && walking && world.Tick - trip.Since < LongestWalk) return false;

        _trips.Remove(slot);
        if (walking) PlayerOrders.Stop(world, slot, cold);
        if (!there || danger || !Free(cold, person))
        {
            _again[slot] = (trip.Who, world.Tick + Again);
            return false;
        }

        // Whoever has a job goes back to it unasked; the others to where the player left them.
        if (cold.Jobs.Count == 0 || (cold.Orders & CharacterOrders.Jobs) == 0) world.GiveOrder(trip.Who, TaskType.MoveCusOrdered, point: trip.Origin);
        return true;
    }

    /// <summary>
    /// Whether the person may leave where it is.
    /// </summary>
    static bool Free(CharacterCold cold, Person person) =>
        cold is { InCombat: false, Fleeing: false, Gunning: null, InSomething: HeldState.None, IsImprisoned: false, Medical: { Dead: false, Incapacitated: false } }
        && cold.SlaveState is not (1 or 2) && cold.CarriedBy.IsNone && !person.Panicking
        && (cold.Orders & (CharacterOrders.Hold | CharacterOrders.Sneak)) == 0;

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    /// <summary>
    /// Forgets every walk, for a world just loaded.
    /// </summary>
    public void Clear()
    {
        _trips.Clear();
        _again.Clear();
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_trips.Count);
        foreach (var trip in _trips.Values)
        {
            hasher.Add(trip.Who);
            hasher.Add(trip.Goal);
            hasher.Add(trip.Origin);
            hasher.Add(trip.Since);
        }

        hasher.Add(_again.Count);
        foreach (var (who, tick) in _again.Values)
        {
            hasher.Add(who);
            hasher.Add(tick);
        }
    }
}
