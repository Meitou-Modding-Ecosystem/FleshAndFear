using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace FleshAndFear.Tests;

/// <summary>
/// What companions think of who runs and who stands (<see cref="Standing"/>).
/// </summary>
public sealed class StandingTests : IDisposable
{
    readonly World _world = TestWorld.New().World;
    readonly List<(LastingId Observer, LastingId About, int Trust)> _told = [];
    readonly Action<World, LastingId, LastingId, (int, int, int)> _before = Standing.Tell;

    public StandingTests() => Standing.Tell = (world, observer, about, change) =>
    {
        if (world == _world) _told.Add((observer, about, change.Trust));
    };

    public void Dispose() => Standing.Tell = _before;

    CharacterId Put(float x, bool down = false, bool player = true, bool animal = false)
    {
        var id = TestWorld.Put(_world, player: player, animal: animal);
        _world.Characters.Next[id.Slot].Position = new Vector3(x, 0, 0);
        if (down) TestWorld.MedicalOf(_world, id).KnockOut(1000);
        _world.LastingIds.GetOrGive(id);
        return id;
    }

    LastingId Lasting(CharacterId id) => _world.LastingIds.GetOrGive(id);

    [Fact]
    public void Whoever_sees_someone_run_from_a_fallen_companion_trusts_it_less()
    {
        var (runner, near, far) = (Put(0), Put(200), Put(400));
        var fallen = Put(50, down: true);
        Assert.True(TestWorld.MedicalOf(_world, fallen).Incapacitated);

        Assert.Equal([near.Slot, far.Slot], Standing.Fled(_world, runner.Slot, (_, _, _) => true));

        Assert.Equal([Lasting(near), Lasting(far)], _told.Select(t => t.Observer));
        Assert.All(_told, t => Assert.True(t.About == Lasting(runner) && t.Trust < 0));
    }

    [Fact]
    public void Running_with_nobody_down_costs_nothing()
    {
        var runner = Put(0);
        Put(200);
        Put(100, down: true, player: false);
        Put(100, down: true, animal: true);

        Assert.Empty(Standing.Fled(_world, runner.Slot, (_, _, _) => true));
        Assert.Empty(_told);
    }

    [Fact]
    public void What_nobody_saw_changes_nothing()
    {
        var runner = Put(0);
        Put(50, down: true);
        Put(200);
        Put(Witnesses.Sight + 10);

        Assert.Empty(Standing.Fled(_world, runner.Slot, (_, _, _) => false));
        Assert.Empty(_told);
    }

    [Fact]
    public void Beating_a_fear_earns_trust_from_those_who_see_it()
    {
        var (brave, friend) = (Put(0), Put(100));
        Put(100, player: false);

        Standing.Overcame(_world, brave.Slot, (_, _, _) => true);

        var (observer, about, trust) = Assert.Single(_told);
        Assert.True(observer == Lasting(friend) && about == Lasting(brave) && trust > 0);
    }

    [Fact]
    public void Whoever_is_silent_says_it()
    {
        var (talking, silent) = (Put(0), Put(100));
        _world.Bark(talking, "Something else.");
        _world.RunTick();
        Assert.Contains(_world.Snapshot.Speech, line => line.Speaker == talking);

        new Voice(null).SayOne(_world, [talking.Slot, silent.Slot], Voice.Topic.LeftBehind);
        _world.RunTick();

        Assert.Contains(_world.Snapshot.Speech, line => line.Speaker == silent);
        Assert.Equal("Something else.", _world.Snapshot.Speech.Single(line => line.Speaker == talking).Text);
    }

    [Fact]
    public void The_blow_that_ends_a_fear_is_told_and_other_blows_are_not()
    {
        var system = new NeedsSystem(TestWorld.AllOn(), null, (_, _) => Danger.None, (_, _) => Weather.Surroundings.Mild);
        var (brave, friend) = (Put(0), Put(50));
        var (feared, other) = (Put(10, player: false, animal: true), Put(10, player: false, animal: true));
        _world.Characters.Cold(feared.Slot)!.Race = new Meitou.Data.Gameplay.Bodies.RaceData { StringId = "beak", Name = "Beak Thing" };
        _world.Characters.Cold(other.Slot)!.Race = new Meitou.Data.Gameplay.Bodies.RaceData { StringId = "goat", Name = "Goat" };
        system.SlowWorld(_world);
        Assert.True(system.RememberDefeat(_world, brave, feared));

        foreach (var foe in new[] { other, feared })
        {
            Assert.Empty(_told);
            TestWorld.MedicalOf(_world, foe).KnockOut(60, []);
            system.HitResolved(_world, new(0, CombatHitSource.Melee, brave, foe, 0, 0, 0, new HitDamage(40, 0, 0), default, default, default, 0, 0, false, true, true, false));
        }

        Assert.Equal((Lasting(friend), Lasting(brave)), (Assert.Single(_told).Observer, _told[0].About));
    }

    [Theory]
    [InlineData("unburied", false, true)]
    [InlineData("unburied", true, false)]
    [InlineData("smith", false, false)]
    [InlineData("headsman", false, false)]
    public void Only_a_fighters_own_title_steadies(string id, bool squad, bool steadies) =>
        Assert.Equal(steadies, WastelandLink.IsFighter([new Dictionary<string, object> { ["Id"] = id, ["Name"] = "", ["Squad"] = squad }]));

    [Fact]
    public void Beside_a_known_fighter_enemies_frighten_less()
    {
        var nerves = new Nerves(TestWorld.AllOn(), new PeopleBook(), null);
        float Fright(string? beside)
        {
            var person = new Person();
            nerves.Feel(person, new Danger(9, 1, true, default, [], false) { Steadying = beside }, 5, 0, false);
            return person.Stress;
        }

        Assert.True(Fright(null) > 1);
        Assert.Equal(Nerves.SteadiedShare, Fright("Mu") / Fright(null), 0.01f);
    }
}
