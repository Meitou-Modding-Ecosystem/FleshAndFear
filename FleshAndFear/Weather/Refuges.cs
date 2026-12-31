using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using FleshAndFear.Water;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Weather;

namespace FleshAndFear.Weather;

/// <summary>
/// What of nature drives someone off the street, the worst first.
/// </summary>
public enum Element
{
    /// <summary>
    /// Poison gas.
    /// </summary>
    Gas,

    /// <summary>
    /// Flames: a burning beam or whirlwind.
    /// </summary>
    Flames,

    /// <summary>
    /// Acid rain.
    /// </summary>
    Acid,

    /// <summary>
    /// A dust storm or a gale.
    /// </summary>
    Dust,

    /// <summary>
    /// Rain.
    /// </summary>
    Rain,

    /// <summary>
    /// Cold that would chill it.
    /// </summary>
    Cold,

    /// <summary>
    /// Heat that would wear it out.
    /// </summary>
    Heat,

    /// <summary>
    /// The dark, for the timid.
    /// </summary>
    Dark,
}

/// <summary>
/// Idle townspeople who get out of the weather (docs/flesh-and-fear.md "People and the weather"): under a roof, to a fire, to a well and shade, to a
/// lamp. Only who has nothing to do: guards, shops, patrols and fights go on. Out of gas and flames everyone runs who is not fighting. The game walks them; a filter on what they want keeps them there.
/// <paramref name="feel"/>, <paramref name="places"/> and <paramref name="idle"/> stand in for the world in tests.
/// </summary>
public sealed class Refuges(
    FleshAndFearSettings settings, PopulationData? data = null, Func<World, int, Surroundings>? feel = null, Func<World, int, Element, Vector3?>? places = null,
    Func<World, int, bool>? idle = null) : ITickSystem, IStateHashed, IChooserOwner, IGoalDesireFilter
{
    /// <summary>
    /// How far someone goes for a refuge, and for a lamp.
    /// </summary>
    public const float Reach = 1200, LampReach = 600;

    /// <summary>
    /// The pull (<see cref="Body.Pull"/>) at which cold and heat drive someone off, and how much milder it has to get to let it go back.
    /// </summary>
    public const float ColdFrom = -35, HeatFrom = 45, Milder = 10;

    /// <summary>
    /// How much rain, dust and wind drive someone off.
    /// </summary>
    const float RainFrom = 0.2f, DustFrom = 0.2f, WindFrom = 0.9f;

    /// <summary>
    /// How much worn protection makes dust, rain or acid bearable.
    /// </summary>
    const float Covered = 0.5f;

    /// <summary>
    /// How much worn protection makes gas and flames harmless.
    /// </summary>
    const float Proof = 0.95f;

    /// <summary>
    /// The least and the most ticks someone keeps out of the way of gas or flames, and between two words of a player's person in them.
    /// </summary>
    const int Wary = 300, Waits = 9000, Warns = 600;

    /// <summary>
    /// How bold someone is who stays out in rain and dust, and how timid who fears the dark.
    /// </summary>
    const int Hardy = 40, Timid = -10;

    /// <summary>
    /// Ticks between two looks at one character, the least time in a refuge, the longest walk, a rest at the well, and before another try.
    /// </summary>
    public const int LookTicks = 120, Least = 900, LongestWalk = 2700, WellTicks = 300, Again = 1800;

    /// <summary>
    /// The most people away at once, and how many set out in one update.
    /// </summary>
    public const int Most = 60, AtOnce = 4;

    /// <summary>
    /// How far past a cave's entrance people go.
    /// </summary>
    const float CaveIn = 120;

    /// <summary>
    /// How near the entrance someone turns in, and how far from it someone not under the rock has missed it.
    /// </summary>
    const float AtMouth = 60, Strays = 300;

    /// <summary>
    /// How far from a fire, a lamp or a well people stand.
    /// </summary>
    const float Beside = 45;

    readonly Voice _voice = new(settings);

    readonly Fires? _fires = data is null ? null : new Fires(data);

    readonly Wells? _wells = data is null ? null : new Wells(data);

    sealed class Stay(CharacterId who, Element from, long since)
    {
        public readonly CharacterId Who = who;

        public readonly Element From = from;

        /// <summary>
        /// When it set out, or arrived.
        /// </summary>
        public long Since = since;

        public Vector3 Goal;

        public bool There, AtWell, Ran;

        /// <summary>
        /// Where it was when it set out: it goes back when that is clear.
        /// </summary>
        public Vector3 Origin;

        /// <summary>
        /// The cave it goes into: to the entrance first, or the walk may lead over the rock to above the last room.
        /// </summary>
        public Cave? Cave;

        /// <summary>
        /// Whether it is past the entrance of <see cref="Cave"/>.
        /// </summary>
        public bool Entered;
    }

    /// <summary>
    /// Who is in or on the way to a refuge, by slot. Only the serial step changes it; the filter reads it in the parallel think.
    /// </summary>
    readonly SortedDictionary<int, Stay> _stays = [];

    /// <summary>
    /// When each one who found no refuge, or came back from one, may look again.
    /// </summary>
    readonly SortedDictionary<int, (CharacterId Who, long Tick, bool Stuck)> _again = [];

    /// <summary>
    /// What <paramref name="slot"/>'s character is getting away from, and whether it is there; null when it is not.
    /// </summary>
    public (Element From, bool There, Vector3 Goal)? Of(int slot) => _stays.TryGetValue(slot, out var stay) ? (stay.From, stay.There, stay.Goal) : null;

    /// <summary>
    /// How many people are away from the weather now.
    /// </summary>
    public int Count => _stays.Count;

    #region Who minds what

    /// <summary>
    /// What of <paramref name="around"/>, as it is outside, drives the character off; null for nothing. <paramref name="now"/> is what it is getting
    /// away from already.
    /// </summary>
    public static Element? Drives(in Surroundings around, CharacterCold cold, Temper temper, float hour, Element? now = null)
    {
        bool robot = cold.Race is { IsRobot: true };
        var worn = Clothing.Of(cold);
        bool Proofed(WeatherAffecting kind) => cold.Race?.ImmuneTo(kind) == true || WeatherSystem.Protection(cold, kind) >= Proof;
        bool Bears(WeatherAffecting kind) => cold.Race?.ImmuneTo(kind) == true || WeatherSystem.Protection(cold, kind) >= Covered;

        if (around.Gas > 0 && !Proofed(WeatherAffecting.Gas)) return Element.Gas;
        if (around.Flames > 0 && !Proofed(WeatherAffecting.Burning)) return Element.Flames;
        if (around.AcidRain && !Bears(WeatherAffecting.Acid)) return Element.Acid;
        if (temper.Bold <= Hardy)
        {
            if ((around.Dust >= DustFrom || around.Wind >= WindFrom) && !Bears(WeatherAffecting.DustStorm)) return Element.Dust;
            // Machines like it: it cools them.
            if (around.Rain >= RainFrom && !around.AcidRain && !robot && worn.RainProof < Covered) return Element.Rain;
        }

        if (!robot)
        {
            float pull = Body.Pull(around, worn, 0, Exertion.Light, cold.Race);
            if (pull <= ColdFrom + (now == Element.Cold ? Milder : 0)) return Element.Cold;
            if (pull >= HeatFrom - (now == Element.Heat ? Milder : 0)) return Element.Heat;
        }

        return temper.Bold < Timid && (hour is >= 21 or < 5) ? Element.Dark : null;
    }

    /// <summary>
    /// Whether a goal is only passing the time: the ones that leave someone in the street with nothing to do.
    /// </summary>
    static bool Loiters(TaskType goal) =>
        goal is TaskType.StayInHome or TaskType.RelaxInTownPackage or TaskType.WanderTown or TaskType.Wanderer or TaskType.SitAround or TaskType.Idle;

    /// <summary>
    /// Whether a goal is a journey: its squad's leader looks for a cave when acid or dust would hurt them on the road.
    /// </summary>
    static bool Travels(TaskType goal) =>
        goal is TaskType.Patrol or TaskType.WanderingTrader or TaskType.TravelToTargetTown or TaskType.TravelToTargetTownFast;

    /// <summary>
    /// Whether a goal would only take someone out of a refuge again: loitering, and what the game falls back on when there is none of that.
    /// </summary>
    static bool Drifts(TaskType goal) => Loiters(goal) || goal is TaskType.PatrolTown or TaskType.StandAtGuardNodeHomebuilding
        or TaskType.StandAtGuardNodeHomebuildingIndoorsOnly or TaskType.StandAtGuardNodeHometownOutside or TaskType.StandAtGeneralNode || Travels(goal);

    /// <summary>
    /// Whether a goal is work someone leaves for gas or flames, and would go back to in the middle of them.
    /// </summary>
    static bool Works(TaskType goal) => goal is TaskType.OperateMachinery or TaskType.PretendToOperateMachinery or TaskType.OperateAutomaticMachinery or TaskType.DeliverResources or TaskType.StandAtShopkeeperNode or TaskType.StandAtDefensiveNode
        or TaskType.StandAtBuildingGuardNode or TaskType.StandAtBuildingDefensiveNode or TaskType.StandAtNode or TaskType.ManTheGate or TaskType.ManATurret or TaskType.ManATurretOnBuilding
        or TaskType.SlaveWatching or TaskType.AutoLabouringMines or TaskType.AutoLabouringMinesPretend or TaskType.GoHomebuilding or TaskType.GoToTheBarAndDrink or TaskType.RunAroundTownLookingForPeople or TaskType.FollowSquadleader;

    static bool Deadly(Element from) => from is Element.Gas or Element.Flames;

    /// <summary>
    /// Whether the character is an NPC with nothing to do who can walk.
    /// </summary>
    bool Free(World world, int slot, CharacterCold cold)
    {
        if (cold.NpcClass == FundamentalType.Trader || !Able(world, slot, cold)) return false;
        if (idle is not null) return idle(world, slot);

        // Someone kept from loitering may want nothing at all.
        if (cold.Ai?.Goal is not { } goal) return _stays.ContainsKey(slot);
        return _stays.ContainsKey(slot) ? Drifts(goal.Task.Type) : Loiters(goal.Task.Type) || Leads(world, slot, cold);
    }

    /// <summary>
    /// Whether the character is an NPC on its feet that neither fights nor talks; <paramref name="hurried"/>: talk does not hold it, only a trade does.
    /// </summary>
    static bool Able(World world, int slot, CharacterCold cold, bool hurried = false)
    {
        if (cold.IsPlayer || SquadRegistry.IsAnimal(cold) || cold.SlaveState is 1 or 2 || cold.IsImprisoned || cold.InCombat) return false;
        if (cold is not { Medical: { Dead: false, Incapacitated: false }, InSomething: HeldState.None, Gunning: null }) return false;
        if (!cold.CarriedBy.IsNone) return false;

        var who = world.Characters.IdOf(slot);
        return world.SystemOf<DialogueSystem>() is not { } talk || !(!hurried && (talk.IsSpeaking(who) || talk.IsInConversation(who)) || talk.Trades(world, slot));
    }

    /// <summary>
    /// Whether the character leads a squad on the road. Its people follow it as they always do.
    /// </summary>
    static bool Leads(World world, int slot, CharacterCold cold) =>
        cold.Ai?.Goal is { } goal && Travels(goal.Task.Type) && world.Squads.Find(cold.SquadId)?.Leader == world.Characters.IdOf(slot);

    #endregion

    #region The world's turn

    public void SlowWorld(World world)
    {
        if (world.Tick % NeedsSystem.UpdateTicks != 0) return;

        if (!settings.Reactions)
        {
            foreach (var (slot, stay) in _stays.ToList()) End(world, slot, stay);
            _again.Clear();
            return;
        }

        foreach (var (slot, stay) in _stays.ToList())
            if (!Keep(world, slot, stay)) End(world, slot, stay);

        if (feel is not null || Hazards.Any(world)) Escape(world);

        // Everyone gets a look in turn, so a full town costs little in any one tick.
        var table = world.Characters;
        int turns = LookTicks / NeedsSystem.UpdateTicks, turn = (int)(world.Tick / NeedsSystem.UpdateTicks % turns), left = AtOnce;
        for (int slot = turn; slot < table.Next.Length && left > 0 && _stays.Count < Most; slot += turns)
        {
            if (!table.Next[slot].Alive || table.Next[slot].Dormant || _stays.ContainsKey(slot) || table.Cold(slot) is not { } cold) continue;
            if (_again.TryGetValue(slot, out var again))
            {
                if (again.Who == table.IdOf(slot) && world.Tick < again.Tick) continue;
                _again.Remove(slot);
            }

            if (!Free(world, slot, cold)) continue;
            if (feel is null && world.Sight.Inside(slot)) continue;
            if (SetOut(world, slot, cold)) left--;
        }
    }

    /// <summary>
    /// Sends everyone out of gas and flames who stands in them, and the idle who see them come: looked at each time, for they harm within seconds.
    /// </summary>
    void Escape(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.Next.Length; slot++)
        {
            if (!table.Next[slot].Alive || table.Next[slot].Dormant || table.Cold(slot) is not { } cold) continue;
            if (_stays.TryGetValue(slot, out var stay) && Deadly(stay.From) || feel is null && world.Sight.Inside(slot)) continue;

            var around = Outside(world, slot);
            float close = MathF.Max(around.Gas, around.Flames);
            if (close <= 0 || Drives(around, cold, default, 12) is not { } from || !Deadly(from)) continue;

            var who = table.IdOf(slot);
            if (_again.TryGetValue(slot, out var again) && again.Who == who && world.Tick < again.Tick && (cold.IsPlayer || again.Stuck)) continue;
            if (cold.IsPlayer)
            {
                // The player's people wait for the player, but say so.
                if (close < 1 || cold.Medical is not { Dead: false, Incapacitated: false }) continue;
                _again[slot] = (who, world.Tick + Warns, false);
                _voice.Say(world, slot, Voice.Topic.FleeGas + (int)from);
                continue;
            }

            if (close >= 1 ? !Able(world, slot, cold, hurried: true) : stay is null && !Free(world, slot, cold)) continue;

            var at = table.Next[slot].Position;
            if ((places is null ? Hazards.Out(world, at) : places(world, slot, from)) is not { } to)
            {
                _again[slot] = (who, world.Tick + LookTicks, true);
                continue;
            }

            _stays[slot] = stay = new Stay(who, from, world.Tick) { Ran = true, Origin = at };
            cold.RunSpeed = SpeedMode.Free;
            _voice.Say(world, slot, Voice.Topic.FleeGas + (int)from);
            Send(world, stay, to);
        }
    }

    /// <summary>
    /// Keeps someone out of the way of gas or flames, which drift; false when they are gone from where it was.
    /// </summary>
    bool KeepAway(World world, int slot, Stay stay, CharacterCold cold)
    {
        var front = cold.OrderQueue.Front;
        bool walking = front is { IsMove: true };
        if (walking ? Flat(front!.Point, stay.Goal) > 1 : front is not null) return false;
        if (!Able(world, slot, cold, hurried: true)) return false;
        if (!walking && cold.Ai?.Goal is { } goal && !Drifts(goal.Task.Type) && !Works(goal.Task.Type)) return false;

        var here = world.Characters.Next[slot].Position;
        bool near = Near(world, slot);
        if (!walking && !stay.There)
        {
            (stay.There, stay.Since) = (true, world.Tick);
            Slow(cold, stay);
        }

        // It came after them, or lies where they are going.
        if (places is null && (stay.There ? near : !Hazards.Safe(world, stay.Goal)))
        {
            if (Hazards.Out(world, here) is not { } to) return true;
            (stay.There, stay.Since, stay.Ran) = (false, world.Tick, true);
            cold.RunSpeed = SpeedMode.Free;
            Send(world, stay, to);
            return true;
        }

        long age = world.Tick - stay.Since;
        if (!stay.There) return age < LongestWalk;
        return age < Wary || age < Waits && (places is null ? !Hazards.Safe(world, stay.Origin) : near);
    }

    bool Near(World world, int slot) => Outside(world, slot) is var around && (around.Gas > 0 || around.Flames > 0);

    /// <summary>
    /// Sends the character off if something outside drives it; false when nothing does.
    /// </summary>
    bool SetOut(World world, int slot, CharacterCold cold)
    {
        var around = Outside(world, slot);
        var who = world.Characters.IdOf(slot);
        // Its temper goes by its lasting id, given only to those the weather could drive off at all.
        if (Drives(around, cold, new Temper(-100, 0), HourOf(world)) is not null) world.LastingIds.GetOrGive(who);
        if (Drives(around, cold, Temper.Of(world, cold), HourOf(world)) is not { } from || Deadly(from))
        {
            if (around.Rain < RainFrom || cold.Race is not { IsRobot: true }) return false;

            _again[slot] = (who, world.Tick + Again, false);
            _voice.Say(world, slot, Voice.Topic.RobotRain);
            return false;
        }

        bool travels = Leads(world, slot, cold);
        if (travels && from is not (Element.Acid or Element.Dust)) return false;

        // In the heat every third person drinks at the well first.
        var well = from == Element.Heat && who.Slot % 3 == 0 ? Well(world, slot) : null;
        var known = travels ? null : well ?? Place(world, slot, from);
        var cave = known is null && places is null ? Cave(world, slot) : null;
        if ((known ?? Entrance(world, cave)) is not { } to)
        {
            _again[slot] = (who, world.Tick + Again, false);
            return true;
        }

        var stay = new Stay(who, from, world.Tick) { AtWell = well is not null, Cave = cave, Ran = from is Element.Acid or Element.Dust };
        _stays[slot] = stay;
        if (stay.Ran) cold.RunSpeed = SpeedMode.Free;
        if (from == Element.Acid || who.Slot % 2 == 0) _voice.Say(world, slot, Voice.Topic.FleeGas + (int)from);
        Send(world, stay, to);
        return true;
    }

    /// <summary>
    /// Steers someone on the way or in its refuge; false when it is over.
    /// </summary>
    bool Keep(World world, int slot, Stay stay)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(stay.Who, out int now) || now != slot || table.Cold(slot) is not { } cold) return false;

        if (Deadly(stay.From)) return KeepAway(world, slot, stay, cold);

        var front = cold.OrderQueue.Front;
        bool walking = front is { IsMove: true };
        // Anything else it does, a fight, a talk, its bed or another order, comes first.
        if (walking ? Vector2.Distance(new(front!.Point.X, front.Point.Z), new(stay.Goal.X, stay.Goal.Z)) > 1 || cold.InCombat : front is not null || !Free(world, slot, cold))
            return false;

        long age = world.Tick - stay.Since;
        // It passed: whoever is still on the way turns round, whoever sits there takes a while to come out.
        bool lasts = Drives(Outside(world, slot), cold, Temper.Of(world, cold), HourOf(world), stay.From) is not null;
        if (!stay.There)
        {
            if (!lasts) return false;
            var here = table.Next[slot].Position;
            if (stay.Cave is { } cave)
            {
                float far = Flat(here, new(cave.Mouth.X, 0, cave.Mouth.Y));
                if (stay.Entered ? !walking || far > Strays && !Caves.WellInside(world, here, 0) : !walking && far > AtMouth || age >= LongestWalk) return false;
                if (!stay.Entered)
                {
                    if (far > AtMouth) return true;
                    (stay.Entered, stay.Since) = (true, world.Tick);
                    Send(world, stay, cave.Inside);
                    return true;
                }

                // The last room may be far; past the entrance is dry enough, and leaves room for whoever comes after.
                if (!Caves.WellInside(world, here, CaveIn + slot % 5 * 20)) return true;
                PlayerOrders.Stop(world, slot, cold);
                stay.Goal = here;
            }
            else if (walking) return age < LongestWalk;
            else if (Vector3.Distance(here, stay.Goal) > 60) return false;

            stay.There = true;
            stay.Since = world.Tick;
            Slow(cold, stay);
            if (stay.AtWell) _voice.Say(world, slot, Voice.Topic.AtWell);
            return true;
        }

        if (stay.AtWell)
        {
            if (age < WellTicks) return true;
            if (Place(world, slot, stay.From) is not { } shade) return false;

            (stay.AtWell, stay.There, stay.Since) = (false, false, world.Tick);
            Send(world, stay, shade);
            return true;
        }

        return age < Least || lasts;
    }

    void End(World world, int slot, Stay stay)
    {
        _stays.Remove(slot);
        _again[slot] = (stay.Who, world.Tick + Again / 3, false);
        if (!world.Characters.TryResolveNext(stay.Who, out int now) || world.Characters.Cold(now) is not { } cold) return;

        Slow(cold, stay);
        if (cold.OrderQueue.Front is { IsMove: true } front && Vector2.Distance(new(front.Point.X, front.Point.Z), new(stay.Goal.X, stay.Goal.Z)) <= 1)
            PlayerOrders.Stop(world, now, cold);
    }

    static void Slow(CharacterCold cold, Stay stay)
    {
        if (!stay.Ran) return;
        cold.RunSpeed = SpeedMode.Walk;
        stay.Ran = false;
    }

    static void Send(World world, Stay stay, Vector3 to)
    {
        stay.Goal = to;
        world.GiveOrder(stay.Who, TaskType.MoveCusOrdered, point: to);
    }

    Surroundings Outside(World world, int slot) => feel?.Invoke(world, slot) ?? Surroundings.Look(world, slot, data, null, null, outside: true);

    static float HourOf(World world) => (float)(((world.GameHours % 24) + 24) % 24);

    #endregion

    #region Where to

    Vector3? Place(World world, int slot, Element from)
    {
        if (places is not null) return places(world, slot, from);

        return from switch
        {
            Element.Cold => Fire(world, slot) ?? Roof(world, slot),
            Element.Dark => Lamp(world, slot) ?? Roof(world, slot),
            _ => Roof(world, slot),
        };
    }

    /// <summary>
    /// A free spot under the nearest roof: its own home's, or a building open to everyone, neither shut nor in ruins.
    /// </summary>
    Vector3? Roof(World world, int slot)
    {
        if (data?.Sight is not { } sight) return null;

        var at = world.Characters.Next[slot].Position;
        var home = world.Squads.Find(world.Characters.Cold(slot)!.SquadId)?.HomeBuilding?.Key;
        var taken = _stays.Values.Select(s => s.Goal).ToHashSet();
        foreach (var building in data.Sites.Where(t => Vector3.Distance(t.Position, at) < Reach + 6000).SelectMany(t => t.Buildings)
                     .Where(b => b.Spots.Count > 0 && Flat(b.Position, at) <= Reach)
                     .OrderBy(b => b.Key == home ? 0 : Flat(b.Position, at)).ThenBy(b => b.Key, StringComparer.Ordinal))
        {
            string key = building.Key;
            if (key != home && !world.Fixtures.IsPublic(key) || world.Fixtures.IsDestroyed(building) || world.Fixtures.IsShut(key)) continue;
            if (sight.Room(building) is null || !DestinationAccess.OpenTo(world, slot, key)) continue;

            foreach (var spot in building.Spots.Where(s => s.Kind is HomeSpotKind.General or HomeSpotKind.Chair).OrderBy(s => s.Kind == HomeSpotKind.General ? 0 : 1))
                if (!taken.Contains(spot.Position) && world.Sight.PlaceAt(spot.Position + Vector3.UnitY) is var room and >= 0 && world.Sight.PlaceKey(room) == key)
                    return spot.Position;
        }

        return null;
    }

    /// <summary>
    /// The nearest of Excavation's caves that takes strangers in.
    /// </summary>
    static Cave? Cave(World world, int slot)
    {
        var at = world.Characters.Next[slot].Position;
        return Caves.Of(world).Where(c => c.Open).Select(c => ((Cave? It, float Far))(c, Flat(at, new(c.Mouth.X, 0, c.Mouth.Y))))
            .Where(c => c.Far <= Reach).OrderBy(c => c.Far).FirstOrDefault().It;
    }

    static Vector3? Entrance(World world, Cave? cave) =>
        cave is { } c ? new Vector3(c.Mouth.X, world.Walkability.GroundHeight(c.Mouth.X, c.Mouth.Y), c.Mouth.Y) : null;

    Vector3? Fire(World world, int slot)
    {
        var at = world.Characters.Next[slot].Position;
        return Nearest(world, slot, _fires?.Within(world, at, Reach).Where(f => world.Sight.PlaceAt(f + Vector3.UnitY) < 0 && Hazards.Safe(world, f)), at);
    }

    Vector3? Lamp(World world, int slot)
    {
        var at = world.Characters.Next[slot].Position;
        return Nearest(world, slot, _fires?.Lamps(at, LampReach).Where(l => Hazards.Safe(world, l)), at);
    }

    Vector3? Well(World world, int slot)
    {
        if (places is not null) return null;

        var at = world.Characters.Next[slot].Position;
        return _wells?.Nearest(world, at, Reach) is { } well ? BesideOf(world, slot, well) : null;
    }

    static Vector3? Nearest(World world, int slot, IEnumerable<Vector3>? found, Vector3 at)
    {
        Vector3? best = null;
        foreach (var place in found ?? [])
            if (best is not { } b || Vector3.Distance(place, at) < Vector3.Distance(b, at)) best = place;
        return best is { } to ? BesideOf(world, slot, to) : null;
    }

    /// <summary>
    /// A place beside <paramref name="to"/>, each character on its own side of it.
    /// </summary>
    static Vector3 BesideOf(World world, int slot, Vector3 to)
    {
        var (sin, cos) = MathF.SinCos(slot * 2.4f);
        var place = to + new Vector3(sin, 0, cos) * Beside;
        return place with { Y = world.Walkability.GroundHeight(place.X, place.Z) };
    }

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    #endregion

    #region Staying there

    public void Register(ChooserRegistry chooser) => chooser.DesireFilter(this);

    /// <summary>
    /// Whoever is getting out of the weather does not want to loiter elsewhere; everything else it may want comes as it is.
    /// </summary>
    public float Desire(World world, in GoalDesireAsk ask) =>
        ask.Kind is GoalDesireKind.Goal or GoalDesireKind.HeldScore && ask.Type != TaskType.Idle && (Drifts(ask.Type) || Works(ask.Type))
        && _stays.TryGetValue(ask.Character.Slot, out var stay) && stay.Who == ask.Character && (Drifts(ask.Type) || Deadly(stay.From)) ? 0 : ask.Desire;

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_stays.Count);
        foreach (var stay in _stays.Values)
        {
            hasher.Add(stay.Who);
            hasher.Add((int)stay.From);
            hasher.Add(stay.Since);
            hasher.Add(stay.Goal);
            hasher.Add(stay.There);
            hasher.Add(stay.AtWell);
            hasher.Add(stay.Ran);
            hasher.Add(stay.Cave?.Inside ?? default);
            hasher.Add(stay.Entered);
            hasher.Add(stay.Origin);
        }

        hasher.Add(_again.Count);
        foreach (var (who, tick, stuck) in _again.Values)
        {
            hasher.Add(who);
            hasher.Add(tick);
            hasher.Add(stuck);
        }
    }

    #endregion
}
