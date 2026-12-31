using System.Numerics;
using FleshAndFear.Effects;
using FleshAndFear.Needs;
using FleshAndFear.Show;
using FleshAndFear.Sound;
using FleshAndFear.Strain;
using FleshAndFear.Weather;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace FleshAndFear.Tests;

/// <summary>
/// What danger costs people and machines (<see cref="Exhaustion"/>) and whom it reaches (<see cref="StrainSystem"/>).
/// </summary>
public sealed class BreathTests
{
    static readonly Build Greenlander = Build.Of(new RaceData { Name = "Greenlander" }), Robot = new(true, 1, 1, 0, 1);

    /// <summary>
    /// The seconds someone runs in danger until nothing is left.
    /// </summary>
    static float RunsFor(Build build, float lasts, bool afraid = false)
    {
        var effort = new Effort();
        for (float t = 0; t < 1000; t += 0.5f)
        {
            Exhaustion.Alarm(effort, build, afraid);
            Exhaustion.Pass(effort, build, 0.5f, true, true, lasts);
            if (effort.Left <= 0) return t + 0.5f;
        }

        return 1000;
    }

    static float Lasts(Build build, float athletics = 20, float load = 1, float blood = 1, float? rested = null, Person? person = null) =>
        Exhaustion.Lasts(build, athletics, load, blood, rested, person);

    static float RecoversIn(Build build, float cooling = 1)
    {
        var effort = new Effort { Left = 0 };
        float t = 0;
        for (; effort.Left < 100 && t < 1000; t += 0.5f) Exhaustion.Pass(effort, build, 0.5f, false, false, 20, cooling);
        return t;
    }

    [Fact]
    public void A_quiet_run_costs_nothing()
    {
        var effort = new Effort();
        for (int k = 0; k < 2000; k++) Exhaustion.Pass(effort, Greenlander, 0.5f, true, true, 20);

        Assert.Equal(100, effort.Left);
        Assert.True(effort.Rested);
    }

    [Fact]
    public void Training_makes_a_runner_last()
    {
        Assert.Equal(20, RunsFor(Greenlander, Lasts(Greenlander, 0)), 1f);
        Assert.Equal(60, RunsFor(Greenlander, Lasts(Greenlander, 100)), 1f);
    }

    [Fact]
    public void Everything_that_weighs_on_a_body_shortens_the_breath()
    {
        float well = Lasts(Greenlander);

        Assert.True(Lasts(Greenlander, load: 0.6f) < well);
        Assert.True(Lasts(Greenlander, blood: 0.4f) < well);
        Assert.Equal(well, Lasts(Greenlander, rested: 60));
        Assert.True(Lasts(Greenlander, rested: 10) < well);
        Assert.Equal(well, Lasts(Greenlander, person: new Person()));
        foreach (var bad in new[] { new Person { Water = 5 }, new Person { Heat = -80 }, new Person { Heat = 80 }, new Person { SickHours = 3 } })
            Assert.True(Lasts(Greenlander, person: bad) < well);
    }

    [Fact]
    public void Races_differ()
    {
        Build shek = Build.Of(new RaceData { Name = "Shek" }), hiver = Build.Of(new RaceData { Name = "Hive Worker Drone" }),
            scorchlander = Build.Of(new RaceData { Name = "Scorchlander" });
        var hot = new Person { Heat = 80 };

        Assert.True(Lasts(shek) < Lasts(Greenlander) && Lasts(Greenlander) < Lasts(hiver));
        Assert.True(shek.Sprint > 0 && shek.Blow < hiver.Blow);
        Assert.True(Lasts(scorchlander, person: hot) > Lasts(Greenlander, person: hot));
        Assert.True(Build.Of(new CharacterCold { Race = new RaceData { Name = "Skeleton", IsRobot = true } }).Machine);
    }

    [Fact]
    public void Fear_carries_at_first_and_is_paid_for()
    {
        var effort = new Effort();
        Exhaustion.Alarm(effort, Greenlander, afraid: true);
        Exhaustion.Pass(effort, Greenlander, 5, true, true, 20);
        Assert.Equal(100, effort.Left);

        Assert.InRange(RunsFor(Greenlander, 20, afraid: true), 19, 20.5f);
        Assert.InRange(RunsFor(Greenlander, 60, afraid: true), 55, 57);
    }

    [Fact]
    public void The_breath_comes_back_soon_and_a_machine_cools_slowly()
    {
        Assert.InRange(RecoversIn(Greenlander), 32, 35);
        Assert.InRange(RecoversIn(Robot), 178, 182);
        Assert.InRange(RecoversIn(Robot, 3), 58, 62);
    }

    [Fact]
    public void A_machine_lasts_longer_in_rain_and_cold_than_in_the_desert_sun()
    {
        float Runs(Surroundings around) => RunsFor(Robot, Exhaustion.LastsMachine(Exhaustion.Cool(around), 1));
        var mild = Surroundings.Mild;

        Assert.Equal(75, Runs(mild), 1f);
        Assert.InRange(Runs(mild with { Air = 80 }), 20, 40);
        Assert.True(Runs(mild with { Rain = 1 }) > 110);
        Assert.True(Runs(mild with { Air = -60 }) > 110);
        Assert.True(Exhaustion.Cool(mild with { Air = 80, Water = 3 }) == 3);
    }

    [Fact]
    public void A_machine_that_runs_on_shuts_down_and_wakes_cooler_and_a_person_never_does()
    {
        Effort hot = new() { Left = 0 }, winded = new() { Left = 0 };
        float shut = 0;
        for (float t = 0.5f; t <= 30 && shut == 0; t += 0.5f)
        {
            Exhaustion.Alarm(hot, Robot, false);
            Exhaustion.Alarm(winded, Greenlander, false);
            if (Exhaustion.Pass(hot, Robot, 0.5f, true, true, 75)) shut = t;
            Assert.False(Exhaustion.Pass(winded, Greenlander, 0.5f, true, true, 20));
        }

        Assert.Equal(Exhaustion.ShutsAfter, shut);
        Assert.Equal(Exhaustion.WakesWith, hot.Left);
    }

    [Fact]
    public void Heavy_weapons_and_weak_arms_tire()
    {
        float Cost(float kilos, float strength, bool kept = false)
        {
            var effort = new Effort();
            Exhaustion.Blow(effort, Greenlander, kilos, strength, 20, kept);
            return 100 - effort.Left;
        }

        Assert.True(Cost(30, 20) > 2 * Cost(3, 20));
        Assert.True(Cost(30, 90) < Cost(30, 5));
        Assert.Equal(Cost(5, 20) / 2, Cost(5, 20, kept: true), 0.01f);
    }

    /// <summary>
    /// A world where the slot <paramref name="hunter"/> is after slot 0.
    /// </summary>
    static (World World, StrainSystem System) Chase(FleshAndFearSettings? settings = null, int hunter = 1)
    {
        var (world, _) = TestWorld.New();
        return (world, new StrainSystem(settings ?? TestWorld.AllOn(), null, (_, _) => Surroundings.Mild, (_, slot) => slot == hunter ? 0 : -1, (_, _) => null));
    }

    static void Go(World world, CharacterId who, float speed) => world.Characters.Next[who.Slot].Velocity = new Vector3(speed, 0, 0);

    static void Pass(World world, StrainSystem system, float seconds)
    {
        for (int k = (int)(seconds / (NeedsSystem.UpdateTicks * world.TickSeconds)); k > 0; k--) system.SlowWorld(world);
    }

    [Fact]
    public void Hunter_and_prey_both_tire_and_a_traveller_does_not()
    {
        var (world, system) = Chase();
        CharacterId prey = TestWorld.Put(world), hunter = TestWorld.Put(world, player: false), traveller = TestWorld.Put(world);
        world.Characters.Cold(hunter.Slot)!.InCombat = true;
        foreach (var who in new[] { prey, hunter, traveller }) Go(world, who, 60);

        Pass(world, system, 30);

        foreach (var who in new[] { prey, hunter }) Assert.Equal(Exhaustion.Tiers, NeedEffects.Winded.On(world, who)?.Stacks);
        Assert.Null(NeedEffects.Winded.On(world, traveller));
        Assert.Null(system.Find(world.Characters.Cold(traveller.Slot)!.LastingId));
    }

    [Fact]
    public void A_far_hunter_or_one_that_stopped_is_no_danger()
    {
        foreach (var (away, speed) in new[] { (StrainSystem.Near + 50, 60f), (StrainSystem.Close + 50, 0f) }) IsNoDanger(away, speed);
    }

    static void IsNoDanger(float away, float speed)
    {
        var (world, system) = Chase();
        CharacterId prey = TestWorld.Put(world), hunter = TestWorld.Put(world, player: false);
        world.Characters.Cold(hunter.Slot)!.InCombat = true;
        world.Characters.Next[hunter.Slot].Position = new Vector3(away, 0, 0);
        Go(world, hunter, speed);
        Go(world, prey, 60);

        Pass(world, system, 30);

        Assert.Null(NeedEffects.Winded.On(world, prey));
    }

    [Fact]
    public void A_robot_overheats_and_shuts_down_but_not_on_light()
    {
        foreach (var pace in new[] { Pace.Normal, Pace.Light })
        {
            var (world, system) = Chase(TestWorld.AllOn(pace));
            TestWorld.Put(world);
            var robot = TestWorld.Put(world, player: false, robot: true);
            world.Characters.Cold(robot.Slot)!.InCombat = true;
            Go(world, robot, 60);

            Pass(world, system, 70);
            Assert.True(NeedEffects.Overheating.On(world, robot)?.Stacks >= 4);
            Assert.Null(NeedEffects.Winded.On(world, robot));
            Assert.False(TestWorld.MedicalOf(world, robot).Unconscious);

            Pass(world, system, 17);
            var medical = TestWorld.MedicalOf(world, robot);
            Assert.Equal(pace == Pace.Normal, medical.Unconscious);

            medical.WakeUp();
            Pass(world, system, 1);
            Assert.False(system.Find(world.Characters.Cold(robot.Slot)!.LastingId)!.Shut);
        }
    }

    [Fact]
    public void Rest_or_the_setting_takes_it_all_off()
    {
        var settings = TestWorld.AllOn();
        var (world, system) = Chase(settings);
        CharacterId prey = TestWorld.Put(world), hunter = TestWorld.Put(world, player: false);
        var cold = world.Characters.Cold(hunter.Slot)!;
        cold.InCombat = true;
        foreach (var who in new[] { prey, hunter }) Go(world, who, 60);
        Pass(world, system, 30);
        cold.InCombat = false;
        foreach (var who in new[] { prey, hunter }) Go(world, who, 0);
        Pass(world, system, 45);
        Assert.Null(NeedEffects.Winded.On(world, prey));
        Assert.Null(system.Find(cold.LastingId));

        cold.InCombat = true;
        Go(world, hunter, 60);
        Pass(world, system, 30);
        settings.Breath = false;
        Pass(world, system, 2);
        Assert.Null(NeedEffects.Winded.On(world, hunter));
    }

    [Fact]
    public void Blows_cost_the_fighters_breath()
    {
        var (world, system) = Chase();
        CharacterId one = TestWorld.Put(world), other = TestWorld.Put(world, player: false);
        foreach (var who in new[] { one, other }) world.Characters.Cold(who.Slot)!.InCombat = true;
        Pass(world, system, 1);

        for (int k = 0; k < 10; k++) system.Defended(world, new CombatDefence(0, other, one, k, 0, default, false, true));

        float Left(CharacterId who) => system.Find(world.Characters.Cold(who.Slot)!.LastingId)!.Left;
        Assert.True(Left(other) < Left(one) && Left(one) < 100);
    }

    [Fact]
    public void It_is_saved_and_hashed()
    {
        var (world, system) = Chase();
        CharacterId prey = TestWorld.Put(world), hunter = TestWorld.Put(world, player: false);
        world.Characters.Cold(hunter.Slot)!.InCombat = true;
        Go(world, prey, 60);
        Pass(world, system, 6);
        using var stream = new MemoryStream();
        system.Write(stream);
        stream.Position = 0;
        var (_, loaded) = Chase();
        loaded.Read(stream);

        ulong HashOf(StrainSystem s)
        {
            var hasher = new StateHasher();
            s.Hash(ref hasher);
            return hasher.Value;
        }

        Assert.Equal(HashOf(system), HashOf(loaded));
        Assert.NotEqual(HashOf(Chase().System), HashOf(loaded));
        Assert.InRange(loaded.Find(world.Characters.Cold(prey.Slot)!.LastingId)!.Left, 1, 99);
    }

    [Fact]
    public void A_robots_icon_points_where_its_heat_goes()
    {
        var effort = new Effort();
        Gauge Icon() => Assert.Single(Gauge.Of(NeedsReading.OfMachine(effort)));
        Assert.Null(Icon().Pointer);

        Exhaustion.Alarm(effort, Robot, false);
        Exhaustion.Pass(effort, Robot, 40, true, true, 75);
        var rising = Icon();
        Assert.Contains("up", rising.Pointer!.Value.Picture);
        Assert.Contains("Rising", rising.Tooltip);

        Exhaustion.Pass(effort, Robot, 10, false, false, 75);
        var falling = Icon();
        Assert.Contains("down", falling.Pointer!.Value.Picture);
        Assert.True(falling.Level < rising.Level);
        Assert.False(Breath.Of(NeedsReading.OfMachine(effort)).Heard);
        Assert.Null(Gauge.Of(new NeedsReading(100, 50, 0, Trend: Trend.Warming)).First(g => g.Id == "heat").Pointer);
    }

    [Fact]
    public void Lost_breath_is_heard_and_crosses_the_network()
    {
        Assert.False(Breath.Of(new NeedsReading(100, 0, 0, Winded: 20)).Heard);
        Assert.True(Breath.Of(new NeedsReading(100, 0, 0, Winded: 90)).Effort > Breath.Of(new NeedsReading(100, 0, 0, Winded: 40)).Effort);

        var view = new NeedsView(new Dictionary<CharacterId, NeedsReading> { [new CharacterId(3, 1)] = new(50, 0, 0, Winded: 77), [new CharacterId(4, 1)] = NeedsReading.OfMachine(null) });
        using var stream = new MemoryStream();
        var codec = new NeedsViewCodec();
        codec.Write(new BinaryWriter(stream), view);
        stream.Position = 0;
        var read = codec.Read(new BinaryReader(stream)).Readings;
        Assert.Equal(77, read[new CharacterId(3, 1)].Winded);
        Assert.Equal(NeedsReading.OfMachine(null), read[new CharacterId(4, 1)]);
    }
}
