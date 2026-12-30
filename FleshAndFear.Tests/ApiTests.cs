using FleshAndFear.Effects;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Movement;

namespace FleshAndFear.Tests;

/// <summary>
/// What other mods can do through <see cref="FleshAndFearApi"/>.
/// </summary>
public sealed class ApiTests
{
    readonly World _world = TestWorld.New().World;

    readonly NeedsSystem _system = new(TestWorld.AllOn(), null, (_, _) => Danger.None, (_, _) => Weather.Surroundings.Mild);

    readonly List<(CharacterId Who, string What, string About)> _heard = [];

    CharacterId _mine, _kell, _other;

    /// <summary>
    /// One of mine and two beak things, the first of them named Kell by another mod.
    /// </summary>
    void Begin()
    {
        (_mine, _kell, _other) = (TestWorld.Put(_world), Beast(), Beast());
        FleshAndFearApi.NameFoes("test", (world, id) => world == _world && id == _kell ? ("kell-1", "Kell") : null);
        FleshAndFearApi.Happened += (world, who, what, about) =>
        {
            if (world == _world) _heard.Add((who, what, about));
        };
        _system.SlowWorld(_world);
    }

    CharacterId Beast()
    {
        var id = TestWorld.Put(_world, player: false, animal: true);
        _world.Characters.Cold(id.Slot)!.Race = new RaceData { StringId = "beak", Name = "Beak Thing" };
        return id;
    }

    Person Mine => _system.Book.Of(_world.LastingIds.GetOrGive(_mine));

    static CombatHit Hit(CharacterId from, CharacterId to) => new(0, CombatHitSource.Melee, from, to, 0, 0, 0,
        new HitDamage(40, 0, 0), default, default, default, 0, 0, false, true, true, false);

    [Fact]
    public void A_named_foe_is_feared_alone_until_beaten()
    {
        Begin();
        Assert.True(_system.RememberDefeat(_world, _mine, _kell));

        Assert.True(_system.Fears(_world, _mine, _kell));
        Assert.False(_system.Fears(_world, _mine, _other));

        TestWorld.MedicalOf(_world, _kell).KnockOut(60, []);
        _system.HitResolved(_world, Hit(_mine, _kell));

        Assert.False(_system.Fears(_world, _mine, _kell));
        Assert.Equal((_mine, FleshAndFearApi.Overcame, "Kell"), Assert.Single(_heard));
    }

    [Fact]
    public void A_named_foe_is_remembered_through_a_save()
    {
        Begin();
        _system.RememberDefeat(_world, _mine, _kell);
        using var file = new MemoryStream();
        _system.Write(file);
        file.Position = 0;

        _system.Read(file);

        Assert.True(_system.Fears(_world, _mine, _kell));
        Assert.True(Mine.Memories["foe:test:kell-1"].IsOne);
    }

    [Fact]
    public void Another_mod_frightens_and_calms_but_never_to_panic()
    {
        Begin();

        Assert.True(_system.Frighten(_world, _mine, 500));
        Assert.InRange(Mine.Stress, 1, Panic.From - 1);
        Assert.True(_system.Frighten(_world, _mine, -500));
        Assert.Equal(0, Mine.Stress);
        Assert.False(_system.Frighten(_world, _kell, 10));
    }

    [Theory]
    [InlineData(0, 0, FleshAndFearApi.DiedOfThirst)]
    [InlineData(100, 1, FleshAndFearApi.DiedOfHeat)]
    [InlineData(-100, 1, FleshAndFearApi.DiedOfCold)]
    [InlineData(0, 2, FleshAndFearApi.DiedOfRot)]
    public void A_death_of_a_need_is_told_with_its_cause(float heat, int how, string cause)
    {
        Begin();
        if (how == 0) (Mine.Water, Mine.DryHours) = (0, Rates.DeadlyHours);
        if (how == 1) (Mine.Heat, Mine.ExtremeHours) = (heat, Rates.ColdKills);
        if (how == 2)
        {
            _world.Characters.Cold(_mine.Slot)!.Medical = FrostTests.Limbed();
            Mine.Dead[0] = Weather.Frost.KillsAfter;
        }

        _system.SlowWorld(_world);

        Assert.True(TestWorld.MedicalOf(_world, _mine).Dead);
        Assert.Equal((_mine, cause, ""), Assert.Single(_heard));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void Stress_that_is_no_number_is_refused(float stress)
    {
        Begin();
        Mine.Stress = 30;

        Assert.False(_system.Frighten(_world, _mine, stress));
        Assert.Equal(30, Mine.Stress);
    }

    [Fact]
    public void A_mod_that_fails_to_name_a_foe_is_left_out_and_the_others_still_name_theirs()
    {
        Begin();
        int asked = 0;
        FleshAndFearApi.NameFoes("broken", (world, _) => world != _world ? null : throw new InvalidOperationException($"asked {++asked}"));

        Assert.True(_system.RememberDefeat(_world, _mine, _kell));
        Assert.True(_system.Fears(_world, _mine, _kell));
        Assert.Equal(1, asked);
    }

    [Fact]
    public void A_foe_named_without_a_name_counts_as_its_race()
    {
        Begin();
        FleshAndFearApi.NameFoes("nameless", (world, id) => world == _world && id == _other ? ("someone", "") : null);

        _system.RememberDefeat(_world, _mine, _other);

        Assert.True(Mine.Memories.ContainsKey("race:beak"));
    }

    [Fact]
    public void A_mod_that_fails_to_listen_stops_nobodys_death_and_no_other_listener()
    {
        Begin();
        int told = 0;
        FleshAndFearApi.Happened += (world, _, _, _) =>
        {
            if (world == _world) throw new InvalidOperationException($"told {++told}");
        };
        int after = 0;
        FleshAndFearApi.Happened += (world, _, _, _) => after += world == _world ? 1 : 0;

        FleshAndFearApi.Tell(_world, _mine, FleshAndFearApi.Panicked);
        (Mine.Water, Mine.DryHours) = (0, Rates.DeadlyHours);
        _system.SlowWorld(_world);

        Assert.True(TestWorld.MedicalOf(_world, _mine).Dead);
        Assert.Equal((1, 2), (told, after));
        Assert.Equal(2, _heard.Count);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, WastelandLink.HuntedCalm)]
    public void Stress_wears_off_slower_while_someone_hunts_the_squad(bool hunted, float share)
    {
        var system = new NeedsSystem(TestWorld.AllOn(), null, (_, _) => Danger.None, (_, _) => Weather.Surroundings.Mild, () => hunted);
        _mine = TestWorld.Put(_world);
        system.SlowWorld(_world);
        var person = system.Book.Of(_world.LastingIds.GetOrGive(_mine));
        person.Stress = 50;

        system.SlowWorld(_world);

        float hours = (float)(NeedsSystem.UpdateTicks * _world.TickSeconds / World.SecondsPerGameHour);
        Assert.Equal(Nerves.CalmingSafe * hours * share, 50 - person.Stress, 0.001f);
    }

    [Fact]
    public void Nobody_is_hunted_without_the_wasteland_remembers() => Assert.False(WastelandLink.Hunted());

    [Fact]
    public void Someone_in_panic_shows_it()
    {
        Begin();
        Mine.Panicking = true;

        NeedEffects.Show(_world, _mine, Mine);
        Assert.NotNull(NeedEffects.Panicking.On(_world, _mine));
        Assert.All(NeedEffects.All.Where(e => e != NeedEffects.Panicking), e => Assert.True(e.Priority < NeedEffects.Panicking.Priority));

        Mine.Panicking = false;
        NeedEffects.Show(_world, _mine, Mine);
        Assert.Null(NeedEffects.Panicking.On(_world, _mine));
    }
}
