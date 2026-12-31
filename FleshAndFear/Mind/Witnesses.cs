using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;

namespace FleshAndFear.Mind;

/// <summary>
/// NPCs who see a player's person beat down or kill someone act by their <see cref="Temper"/> and remember it (docs/flesh-and-fear.md "Witnesses").
/// Only walks and words: whether anyone fights, and what the guards do, stays the game's. <paramref name="sees"/> stands in for sight in tests.
/// </summary>
public sealed class Witnesses(FleshAndFearSettings settings, FactionRelations? relations = null, Func<World, int, int, bool>? sees = null)
    : IStateHashed, IModSaveData, ICombatHitObserver, ICharacterDeathObserver, ICrimeObserver
{
    /// <summary>
    /// What a witness does.
    /// </summary>
    public enum Act
    {
        /// <summary>
        /// Runs far off.
        /// </summary>
        Flee,

        /// <summary>
        /// Moves out of the way.
        /// </summary>
        Back,

        /// <summary>
        /// Goes after the culprit and watches it.
        /// </summary>
        Follow,

        /// <summary>
        /// Goes to the one who fell.
        /// </summary>
        Mourn,

        /// <summary>
        /// Stands and looks.
        /// </summary>
        Stare,
    }

    /// <summary>
    /// How far a deed is seen, how far it is heard by someone looking away, and how near a meeting is.
    /// </summary>
    public const float Sight = 600, Hearing = 150, Meeting = 150;

    /// <summary>
    /// Game hours a killing and a beating are remembered, and between two meetings that matter.
    /// </summary>
    public const float KillingHours = 120, BeatingHours = 48, MeetingHours = 4;

    /// <summary>
    /// Ticks between a deed and what its witnesses do, so the game's own fighters come first; a follower's walk; the longest act.
    /// </summary>
    public const int Shock = 30, FollowFor = 750, Longest = 1200;

    /// <summary>
    /// Ticks a blow counts for: a victim that falls or bleeds to death within it fell to whoever struck it last.
    /// </summary>
    const int BlowLasts = 3300;

    /// <summary>
    /// How far someone runs and backs off, and how many ways it tries.
    /// </summary>
    const float Run = 900, Step = 250;

    /// <inheritdoc cref="Run"/>
    const int Ways = 6;

    /// <summary>
    /// The most witnesses who walk, and who speak, for one deed; the nearest come first.
    /// </summary>
    const int Walkers = 12, Speakers = 3;

    readonly Voice _voice = new(settings);

    sealed class Blow
    {
        public CharacterId Culprit;
        public long Tick;
        public bool Down;
    }

    sealed record Doing(CharacterId Who, Act Act, CharacterId Culprit, Vector3 Body, bool Killed, int Speaks, long From)
    {
        public Vector3 Goal, Start;

        /// <summary>
        /// Ways away from the culprit that led nowhere: each turns the next an eighth farther, right and left in turn.
        /// </summary>
        public int Blocked;
    }

    /// <summary>
    /// The last blow of a player's person on each NPC, by victim.
    /// </summary>
    readonly SortedDictionary<int, (CharacterId Victim, Blow Blow)> _blows = [];

    /// <summary>
    /// NPCs in a fight with a player's person who struck, or were wronged, before any blow on them: beating down one that began it is self-defence.
    /// </summary>
    readonly SortedDictionary<int, (CharacterId Who, long Tick, bool Began)> _fights = [];

    readonly List<Doing> _doing = [];

    /// <summary>
    /// Who remembers what about whom.
    /// </summary>
    public Grudges Grudges { get; } = new();

    /// <summary>
    /// How many witnesses are acting on what they saw, for tests.
    /// </summary>
    public int Acting => _doing.Count;

    /// <summary>
    /// What someone of <paramref name="temper"/> does on seeing a killing or a beating.
    /// </summary>
    public static Act Reaction(Temper temper, bool killed) => temper switch
    {
        { Bold: < -10 } => killed ? Act.Flee : Act.Back,
        { Bold: > 25, Warm: < 0 } => killed ? Act.Follow : Act.Stare,
        { Warm: > 15 } => Act.Mourn,
        { Bold: > 10 } => Act.Stare,
        _ => Act.Back,
    };

    #region What happens

    public void HitResolved(World world, in CombatHit hit)
    {
        if (!settings.Reactions || !hit.VictimWasAlive || hit.Attacker == hit.Victim) return;
        if (ColdOf(world, hit.Attacker) is not { } attacker || ColdOf(world, hit.Victim) is not { } victim || attacker.IsPlayer == victim.IsPlayer) return;

        if (victim.IsPlayer)
        {
            bool known = _fights.TryGetValue(hit.Attacker.Slot, out var fight) && fight.Who == hit.Attacker;
            _fights[hit.Attacker.Slot] = (hit.Attacker, world.Tick, known ? fight.Began : !Struck(hit.Attacker));
            return;
        }

        // The one who was already down and gets another blow is a killing in the making, not a second beating.
        bool down = hit.VictimWasIncapacitated || Struck(hit.Victim) && _blows[hit.Victim.Slot].Blow.Down;
        _blows[hit.Victim.Slot] = (hit.Victim, new Blow { Culprit = hit.Attacker, Tick = world.Tick, Down = down });
    }

    /// <summary>
    /// A death blow the hits do not tell of: an execution.
    /// </summary>
    public void Died(World world, in CharacterDeath death)
    {
        if (!settings.Reactions || death.Site != DeathSite.Execution || ColdOf(world, death.Killer) is not { IsPlayer: true }) return;
        if (ColdOf(world, death.Victim) is { IsPlayer: false }) _blows[death.Victim.Slot] = (death.Victim, new Blow { Culprit = death.Killer, Tick = world.Tick });
    }

    /// <summary>
    /// The law calls it the players' person's crime, so the victim did not begin it: the first blow may have been blocked, which is no hit.
    /// </summary>
    public void CrimeNoted(World world, in CrimeEvent crime)
    {
        if (crime.Kind == CrimeEventKind.Pending && !crime.Victim.IsNone && ColdOf(world, crime.Culprit) is { IsPlayer: true })
            _fights[crime.Victim.Slot] = (crime.Victim, world.Tick, false);
    }

    bool Struck(CharacterId npc) => _blows.TryGetValue(npc.Slot, out var known) && known.Victim == npc;

    #endregion

    #region The world's turn

    public void SlowWorld(World world)
    {
        if (world.Tick % Needs.NeedsSystem.UpdateTicks != 0) return;

        if (!settings.Reactions)
        {
            foreach (var doing in _doing) Stop(world, doing);
            _doing.Clear();
            _blows.Clear();
            _fights.Clear();
            return;
        }

        Judge(world);
        for (int k = _doing.Count - 1; k >= 0; k--)
            if (!Go(world, _doing[k])) _doing.RemoveAt(k);
        if (Grudges.Count == 0) return;

        Grudges.Pass((float)(Needs.NeedsSystem.UpdateTicks * world.TickSeconds / World.SecondsPerGameHour));
        Meet(world);
        if (world.Tick % 72000 == 0) Grudges.Keep(world.LastingIds.KeptIds());
    }

    /// <summary>
    /// Finds who fell to the blows struck.
    /// </summary>
    void Judge(World world)
    {
        foreach (int slot in _fights.Where(f => world.Tick - f.Value.Tick > BlowLasts).Select(f => f.Key).ToList()) _fights.Remove(slot);
        foreach (var (slot, (victim, blow)) in _blows.ToList())
        {
            if (world.Tick - blow.Tick > BlowLasts || ColdOf(world, victim) is not { Medical: { } medical } cold)
            {
                _blows.Remove(slot);
                continue;
            }

            if (medical.Dead)
            {
                _blows.Remove(slot);
                Grudges.Forget(cold.LastingId);
                Done(world, slot, cold, blow.Culprit, killed: true);
            }
            else if (medical.Incapacitated && !blow.Down)
            {
                blow.Down = true;
                Done(world, slot, cold, blow.Culprit, killed: false);
            }
        }
    }

    /// <summary>
    /// <paramref name="culprit"/> beat down or killed the character in <paramref name="victim"/>: whoever sees it and is not on the culprit's side of
    /// it takes note. Nobody minds an animal, an outlaw's or enemy's fall, or self-defence.
    /// </summary>
    void Done(World world, int victim, CharacterCold fallen, CharacterId culprit, bool killed)
    {
        var table = world.Characters;
        var id = table.IdOf(victim);
        if (_fights.TryGetValue(victim, out var fight) && fight.Who == id && fight.Began || SquadRegistry.IsAnimal(fallen)) return;
        if (!table.TryResolveNext(culprit, out int by) || table.Cold(by) is not { IsPlayer: true } doer) return;

        var body = table.Next[victim].Position;
        var near = new List<(float Far, int Slot)>();
        for (int slot = 0; slot < table.Next.Length; slot++)
        {
            float far = Vector3.Distance(table.Next[slot].Position, body);
            if (slot == victim || far > Sight || !table.Next[slot].Alive || table.Next[slot].Dormant || table.Cold(slot) is not { } cold) continue;
            if (Minds(cold, fallen.Faction, doer.Faction) && Awake(cold) && (sees?.Invoke(world, slot, by) ?? Notices(world, slot, by, far))) near.Add((far, slot));
        }

        var doing = world.LastingIds.GetOrGive(culprit);
        int walkers = 0, speakers = 0;
        foreach (var (_, slot) in near.OrderBy(n => n.Far).ThenBy(n => n.Slot))
        {
            var who = table.IdOf(slot);
            var witness = world.LastingIds.GetOrGive(who);
            var temper = Temper.Of(world, table.Cold(slot)!);
            Grudges.Add(witness, doing, killed, temper, killed ? KillingHours : BeatingHours, MeetingHours);
            // Whoever is still on the way for the beating thinks again when it ends in a killing.
            int busy = _doing.FindIndex(d => d.Who == who);
            if (walkers >= Walkers || busy >= 0 && (_doing[busy].Killed || !killed)) continue;
            if (busy >= 0) _doing.RemoveAt(busy);

            walkers++;
            _doing.Add(new Doing(who, Reaction(temper, killed), culprit, body, killed, speakers < Speakers ? speakers++ : -1, world.Tick + Shock));
        }

        // Whoever was beaten down and lives remembers it as well.
        if (!killed && Minds(fallen, -1, doer.Faction))
            Grudges.Add(world.LastingIds.GetOrGive(id), doing, killed, Temper.Of(world, fallen), KillingHours, MeetingHours);
    }

    /// <summary>
    /// Whether the character is one to mind what a member of <paramref name="culprit"/> did to one of <paramref name="victim"/>: a free NPC who is no
    /// guard, soldier or bandit, not an enemy of the victim's, and not one of the culprit's, whom the game has flee or fight.
    /// </summary>
    bool Minds(CharacterCold cold, int victim, int culprit)
    {
        if (cold.IsPlayer || SquadRegistry.IsAnimal(cold) || cold.SlaveState is 1 or 2 || cold.IsImprisoned) return false;
        if (cold.NpcClass is FundamentalType.LawEnforcement or FundamentalType.Military or FundamentalType.Bandit or FundamentalType.Slaver) return false;

        return relations is null || (victim < 0 || !relations.IsHostile(cold.Faction, victim)) && !relations.IsHostile(cold.Faction, culprit);
    }

    internal static bool Awake(CharacterCold cold) => cold is { Medical: { Dead: false, Incapacitated: false }, InSomething: not HeldState.Bed };

    /// <summary>
    /// Whether <paramref name="looker"/> hears <paramref name="culprit"/> close by or sees it.
    /// </summary>
    internal static bool Notices(World world, int looker, int culprit, float far)
    {
        var next = world.Characters.Next;
        return far <= Hearing && world.Sight.LocationOf(looker) == world.Sight.LocationOf(culprit)
            || world.Sight.Sees(looker, culprit, next[looker].Position, next[culprit].Position, Sight) > 0;
    }

    #endregion

    #region What they do

    /// <summary>
    /// Starts, steers or ends what a witness does; false when it is over.
    /// </summary>
    bool Go(World world, Doing doing)
    {
        long age = world.Tick - doing.From;
        if (age < 0) return true;

        var table = world.Characters;
        if (!table.TryResolveNext(doing.Who, out int slot) || table.Cold(slot) is not { } cold) return false;
        if (!Awake(cold) || cold.InCombat || !cold.CarriedBy.IsNone || cold.InSomething != HeldState.None || age > Longest)
        {
            Stop(world, doing);
            return false;
        }

        var here = table.Next[slot].Position;
        var from = table.TryResolveNext(doing.Culprit, out int by) ? table.Next[by].Position : doing.Body;
        if (age < Needs.NeedsSystem.UpdateTicks)
        {
            if (doing.Speaks >= 0)
                _voice.Say(world, slot, doing.Killed || doing.Act == Act.Back ? Voice.Topic.SawFlee + (int)doing.Act : Voice.Topic.SawBeating, doing.Speaks);
            if (doing.Act == Act.Stare || !Walks(world, slot, cold)) return false;

            doing.Start = here;
            if (doing.Act == Act.Flee) cold.RunSpeed = SpeedMode.Free;
            if (doing.Act is Act.Flee or Act.Back) Leave(world, doing, here, from);
            else Send(world, doing, doing.Act == Act.Mourn ? doing.Body + Away(here, doing.Body) * 15 : from + Away(here, from) * 90);
            return true;
        }

        if (doing.Act != Act.Follow)
        {
            // Far enough is far enough: the way there may lead round the whole town.
            float far = doing.Act == Act.Flee ? Run : Step, gone = Vector3.Distance(here, doing.Start);
            bool walking = cold.OrderQueue.Front is { IsMove: true };
            if (walking && (doing.Act == Act.Mourn || gone < far)) return true;

            // The walk is over, or the game found no way there.
            if (doing.Act == Act.Mourn || gone > far / 2 || ++doing.Blocked >= Ways)
            {
                Stop(world, doing);
                return false;
            }

            Leave(world, doing, here, from);
            return true;
        }

        if (age > FollowFor)
        {
            Stop(world, doing);
            return false;
        }

        // The game refuses an NPC the player's follow order, so it is sent on whenever the culprit moved.
        if (age % 60 < Needs.NeedsSystem.UpdateTicks && Vector3.Distance(here, from) > 120) Send(world, doing, from + Away(here, from) * 90);
        return true;
    }

    /// <summary>
    /// Witnesses who meet the culprit again: the fearful step away, all say what they think, one at a time.
    /// </summary>
    void Meet(World world)
    {
        var table = world.Characters;
        foreach (var ((witness, culprit), grudge) in Grudges.All)
        {
            if (grudge.Quiet > 0 || !table.TryResolveNext(world.LastingIds.Find(new LastingId(witness)), out int slot)) continue;
            if (!table.TryResolveNext(world.LastingIds.Find(new LastingId(culprit)), out int by)) continue;

            float far = Vector3.Distance(table.Next[slot].Position, table.Next[by].Position);
            if (far > Meeting || table.Cold(slot) is not { InCombat: false } cold || table.Cold(by) is not { IsPlayer: true } doer || !Awake(cold)) continue;
            if (!Minds(cold, -1, doer.Faction) || doer.Medical is { Incapacitated: true } || !Notices(world, slot, by, far)) continue;

            var who = table.IdOf(slot);
            if (Talking(world, who) || _doing.Any(d => d.Who == who)) continue;

            grudge.Quiet = MeetingHours;
            var act = Reaction(grudge.Temper, grudge.Killed);
            _voice.Say(world, slot, act switch
            {
                Act.Flee or Act.Back => Voice.Topic.MeetAfraid,
                Act.Mourn => Voice.Topic.MeetGrieving,
                _ => Voice.Topic.MeetBold,
            });
            if (act is not (Act.Flee or Act.Back) || !Walks(world, slot, cold)) return;

            var here = table.Next[slot].Position;
            var doing = new Doing(who, Act.Back, table.IdOf(by), here, grudge.Killed, -1, world.Tick - Needs.NeedsSystem.UpdateTicks) { Start = here };
            _doing.Add(doing);
            Leave(world, doing, here, table.Next[by].Position);
            return;
        }
    }

    /// <summary>
    /// Whether it may leave its place: a trader keeps the shop open.
    /// </summary>
    static bool Walks(World world, int slot, CharacterCold cold) =>
        cold is { NpcClass: not FundamentalType.Trader, InSomething: HeldState.None, Gunning: null }
        && world.SystemOf<DialogueSystem>()?.Trades(world, slot) != true;

    static bool Talking(World world, CharacterId who) =>
        world.SystemOf<DialogueSystem>() is { } talk && (talk.IsSpeaking(who) || talk.IsInConversation(who));

    static Vector3 Away(Vector3 here, Vector3 from)
    {
        var way = here - from;
        way.Y = 0;
        return way.LengthSquared() > 1 ? Vector3.Normalize(way) : Vector3.UnitX;
    }

    static void Leave(World world, Doing doing, Vector3 here, Vector3 from)
    {
        float turn = (doing.Blocked + 1) / 2 * (doing.Blocked % 2 == 0 ? -1 : 1) * MathF.PI / 4;
        var way = Vector3.Transform(Away(here, from), Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn));
        Send(world, doing, here + way * (doing.Act == Act.Flee ? Run : Step));
    }

    static void Send(World world, Doing doing, Vector3 to)
    {
        doing.Goal = to with { Y = world.Walkability.GroundHeight(to.X, to.Z) };
        world.GiveOrder(doing.Who, TaskType.MoveCusOrdered, point: doing.Goal);
    }

    /// <summary>
    /// Takes back the walk this gave and the run, so the NPC's own mind has it again.
    /// </summary>
    static void Stop(World world, Doing doing)
    {
        if (doing.Goal == default || !world.Characters.TryResolveNext(doing.Who, out int slot) || world.Characters.Cold(slot) is not { } cold) return;

        if (doing.Act == Act.Flee) cold.RunSpeed = SpeedMode.Walk;
        if (cold.OrderQueue.Front is { IsMove: true }) PlayerOrders.Stop(world, slot, cold);
    }

    static CharacterCold? ColdOf(World world, CharacterId id) => world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Cold(slot) : null;

    #endregion

    #region Saves

    public void Write(Stream stream) => Grudges.Write(stream);

    public void Read(Stream stream) => Grudges.Read(stream);

    public void Hash(ref StateHasher hasher)
    {
        Grudges.Hash(ref hasher);
        hasher.Add(_blows.Count);
        foreach (var (victim, blow) in _blows.Values)
        {
            hasher.Add(victim);
            hasher.Add(blow.Culprit);
            hasher.Add(blow.Tick);
            hasher.Add(blow.Down);
        }

        hasher.Add(_fights.Count);
        foreach (var (who, tick, began) in _fights.Values)
        {
            hasher.Add(who);
            hasher.Add(tick);
            hasher.Add(began);
        }

        hasher.Add(_doing.Count);
        foreach (var doing in _doing)
        {
            hasher.Add(doing.Who);
            hasher.Add((int)doing.Act);
            hasher.Add(doing.Culprit);
            hasher.Add(doing.From);
            hasher.Add(doing.Goal);
            hasher.Add(doing.Start);
            hasher.Add(doing.Blocked);
        }
    }

    #endregion
}
