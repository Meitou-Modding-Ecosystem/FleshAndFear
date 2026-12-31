using System.Numerics;
using FleshAndFear.Effects;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using FleshAndFear.Weather;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace FleshAndFear.Strain;

/// <summary>
/// The breath of everyone who fights, flees or hunts, the players' people and all others by the same rules (<see cref="Exhaustion"/>). The speed cap
/// the engine gives mods ends where a fight begins, so the loss is a status effect, which slows a hunter too. <paramref name="hunts"/> tells whom a
/// character is after and <paramref name="rested"/> stands in for <see cref="KenZzzLink"/> in tests.
/// </summary>
public sealed class StrainSystem(FleshAndFearSettings settings, PopulationData? data = null, Func<World, int, Surroundings>? feel = null,
    Func<World, int, int>? hunts = null, Func<World, CharacterId, float?>? rested = null)
    : IStateHashed, IModSaveData, ICombatHitObserver, ICombatDefenceObserver
{
    /// <summary>
    /// How near a hunter must be to be a danger, in units: one that runs, and one that stands or walks.
    /// </summary>
    public const float Near = 1000, Close = 200;

    /// <summary>
    /// The share of the walk speed above which someone runs, and above which it moves.
    /// </summary>
    const float RunningShare = 1.3f, MovingShare = 0.1f;

    /// <summary>
    /// The ticks a new speed needs to be worked out by the body before it can be handed on.
    /// </summary>
    const int HandedAfter = 2;

    const int Version = 1;

    readonly Voice _voice = new(settings);

    readonly Func<World, int, Surroundings> _feel = feel ?? ((world, slot) => Surroundings.Look(world, slot, data, null));

    readonly SortedDictionary<ulong, Effort> _efforts = [];

    /// <summary>
    /// The slots someone near is after; found again at each update.
    /// </summary>
    readonly HashSet<int> _hunted = [];

    /// <summary>
    /// What <paramref name="id"/> has left, or null for someone rested.
    /// </summary>
    public Effort? Find(LastingId id) => _efforts.GetValueOrDefault(id.Value);

    public void SlowWorld(World world)
    {
        if (_efforts.Count > 0) HandOn(world);
        if (world.Tick % NeedsSystem.UpdateTicks != 0) return;

        var table = world.Characters;
        if (settings.Breath) FindHunted(world);
        else if (_efforts.Count == 0) return;

        float seconds = (float)(NeedsSystem.UpdateTicks * world.TickSeconds);
        var book = world.SystemOf<NeedsSystem>()?.Book;
        for (int slot = 0; slot < table.Next.Length; slot++) Update(world, slot, seconds, book);
        if (world.Tick % 9000 == 0) Forget(world);
    }

    /// <summary>
    /// Finds everyone a fighter near is after: whoever runs has its hunter behind its back, where it does not sense it.
    /// </summary>
    void FindHunted(World world)
    {
        _hunted.Clear();
        var table = world.Characters;
        var combat = world.SystemOf<CombatSystem>();
        for (int slot = 0; slot < table.Next.Length; slot++)
        {
            if (!table.Next[slot].Alive || table.Cold(slot) is not { InCombat: true } cold) continue;

            int prey = hunts?.Invoke(world, slot) ?? combat?.TargetOf(slot, table.Next[slot].Generation).Slot ?? -1;
            if ((uint)prey >= (uint)table.Next.Length) continue;

            ref readonly var hunter = ref table.Next[slot];
            float reach = SpeedOf(hunter) > WalkOf(cold) * RunningShare ? Near : Close;
            if (Vector3.DistanceSquared(table.Next[prey].Position, hunter.Position) < reach * reach) _hunted.Add(prey);
        }
    }

    static float SpeedOf(in CharacterHot hot) => new Vector2(hot.Velocity.X, hot.Velocity.Z).Length();

    static float WalkOf(CharacterCold cold) => cold.Race?.WalkSpeed is > 0 and var walk ? walk : 15;

    void Update(World world, int slot, float seconds, PeopleBook? book)
    {
        var table = world.Characters;
        ref readonly var hot = ref table.Next[slot];
        if (!hot.Alive || hot.Dormant || table.Cold(slot) is not { Medical: { } medical, Stats: { } stats } cold) return;

        var effort = Find(cold.LastingId);
        var person = book?.Find(cold.LastingId);
        bool danger = settings.Breath && !medical.Incapacitated && (cold.InCombat || cold.Fleeing || person is { Panicking: true } || _hunted.Contains(slot));
        bool labours = settings.Breath && cold.Race is { IsRobot: true } && !medical.Incapacitated && Digging.Is(world, slot, cold);
        if (effort is null && !danger && !labours) return;

        var who = table.IdOf(slot);
        if (medical.Dead)
        {
            _efforts.Remove(cold.LastingId.Value);
            return;
        }

        if (effort is null) _efforts[world.LastingIds.GetOrGive(who).Value] = effort = new Effort();
        if (!settings.Breath) (effort.Left, effort.Danger, effort.Sprint) = (100, 0, 0);

        var build = Build.Of(cold);
        if (danger) Exhaustion.Alarm(effort, build, cold.Fleeing || person is { Panicking: true } or { Stress: >= Exhaustion.FearFrom });

        float walk = WalkOf(cold), speed = SpeedOf(hot);
        bool running = !medical.Incapacitated && cold.CarriedBy.IsNone && speed > walk * RunningShare;
        float cool = build.Machine ? Exhaustion.Cool(_feel(world, slot)) : 1;
        int before = Exhaustion.Tier(effort.Left);
        bool shut = false;
        if (labours && effort.Danger <= 0) Exhaustion.Labour(effort, seconds, cool);
        else shut = Exhaustion.Pass(effort, build, seconds, running, speed > walk * MovingShare, LastsOf(world, who, cold, stats, medical, build, person, cool), cool);
        if (shut && settings.Deadly)
        {
            _voice.Say(world, slot, Voice.Topic.ShutDown);
            NeedsSystem.Faint(table, slot, medical, Exhaustion.ShutFor);
            effort.Shut = true;
        }
        else if (effort.Shut)
        {
            // Among enemies the game has whoever comes to lie on and play dead; a machine that cooled gets up.
            if (medical.PlayingDead) medical.WakeUp();
            effort.Shut = medical.Unconscious;
        }

        int tier = Exhaustion.Tier(effort.Left);
        if (tier >= 3 && before < 3 && !SquadRegistry.IsAnimal(cold))
            _voice.Say(world, slot, build.Machine ? Voice.Topic.Overheating : cold.InCombat && !cold.IsPlayer && running ? Voice.Topic.LosingThem : Voice.Topic.Winded);
        Show(world, who, effort, build, tier);
        if (person is not null) person.Winded = 100 - effort.Left;
        if (effort.Rested) _efforts.Remove(cold.LastingId.Value);
    }

    /// <summary>
    /// Puts the tiers on; a change is handed to the legs a little later.
    /// </summary>
    static void Show(World world, CharacterId who, Effort effort, Build build, int tier)
    {
        bool rushing = effort is { Sprint: > 0, Danger: > 0 };
        NeedEffects.Tier(world, who, build.Machine ? NeedEffects.Overheating : NeedEffects.Winded, tier);
        NeedEffects.Tier(world, who, NeedEffects.Rush, rushing ? 1 : 0);
        if (tier == effort.Tier && rushing == effort.Rushing) return;

        (effort.Tier, effort.Rushing, effort.Due) = (tier, rushing, HandedAfter);
    }

    /// <summary>
    /// The game hands a new top speed to the legs only now and then, twelve seconds late in a busy place; here it goes at once, as the breath does.
    /// </summary>
    void HandOn(World world)
    {
        foreach (var (id, effort) in _efforts)
        {
            if (effort.Due == 0 || --effort.Due > 0) continue;
            if (!world.Characters.TryResolveNext(world.LastingIds.Find(new LastingId(id)), out int slot) || world.Characters.Cold(slot) is not { } cold) continue;

            // Once to work it out and once to hand it on.
            TopSpeedDelay.PeriodicTurn(cold);
            TopSpeedDelay.PeriodicTurn(cold);
        }
    }

    float LastsOf(World world, CharacterId who, CharacterCold cold, CharacterStats stats, MedicalState medical, Build build, Person? person, float cool)
    {
        float load = cold.Fighter?.EncumbranceFactor ?? 1;
        if (build.Machine) return Exhaustion.LastsMachine(cool, load);

        float capacity = cold.Race is { } race ? MedicalState.BloodCapacity(race, stats.Strength, true, medical.ScaleK) : 0;
        return Exhaustion.Lasts(build, stats.Athletics, load, capacity > 0 ? medical.Blood / capacity : 1,
            cold.IsPlayer ? (rested ?? KenZzzLink.Stamina)(world, who) : null, person);
    }

    /// <summary>
    /// Heats the machine in <paramref name="slot"/> at once, by <paramref name="points"/> of what it has left.
    /// </summary>
    public void Scorch(World world, int slot, float points)
    {
        if (!settings.Breath || world.Characters.Cold(slot) is not { Race.IsRobot: true }) return;

        ulong id = world.LastingIds.GetOrGive(world.Characters.IdOf(slot)).Value;
        if (!_efforts.TryGetValue(id, out var effort)) _efforts[id] = effort = new Effort();
        effort.Move(-points);
    }

    /// <summary>
    /// A blow landed: it cost the one who gave it.
    /// </summary>
    public void HitResolved(World world, in CombatHit hit)
    {
        if (hit.Source == CombatHitSource.Melee && hit.Attacker != hit.Victim) Spend(world, hit.Attacker, kept: false);
    }

    /// <summary>
    /// A blow kept off: it cost both.
    /// </summary>
    public void Defended(World world, in CombatDefence defence)
    {
        Spend(world, defence.Attacker, kept: false);
        Spend(world, defence.Defender, kept: true);
    }

    void Spend(World world, CharacterId who, bool kept)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(who, out int slot) || table.Cold(slot) is not { Stats: { } stats, Medical: { } medical } cold) return;
        if (Find(cold.LastingId) is not { } effort) return;

        var build = Build.Of(cold);
        var person = world.SystemOf<NeedsSystem>()?.Book.Find(cold.LastingId);
        Exhaustion.Blow(effort, build, cold.Fighter?.Weapon?.Data.WeightKg ?? 0, stats.Strength, LastsOf(world, who, cold, stats, medical, build, person, 1), kept);
    }

    /// <summary>
    /// Forgets those who left the world for good.
    /// </summary>
    void Forget(World world)
    {
        foreach (ulong id in _efforts.Keys.Where(id => !world.Characters.TryResolveNext(world.LastingIds.Find(new LastingId(id)), out _)).ToArray())
            _efforts.Remove(id);
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(_efforts.Count);
        foreach (var (id, effort) in _efforts)
        {
            writer.Write(id);
            foreach (float value in effort.All) writer.Write(value);
        }
    }

    public void Read(Stream stream)
    {
        _efforts.Clear();
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (reader.ReadInt32() != Version) return;

        for (int k = reader.ReadInt32(); k > 0; k--)
        {
            ulong id = reader.ReadUInt64();
            var all = new float[Effort.Count];
            for (int n = 0; n < all.Length; n++) all[n] = reader.ReadSingle();
            _efforts[id] = new Effort { All = all };
        }
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_efforts.Count);
        foreach (var (id, effort) in _efforts)
        {
            hasher.Add(id);
            foreach (float value in effort.All) hasher.Add(value);
        }
    }
}
