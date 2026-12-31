using System.Reflection;
using FleshAndFear.Needs;
using FleshAndFear.Water;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;

namespace FleshAndFear.Tests;

/// <summary>
/// The water captors give (<see cref="Captivity"/>).
/// </summary>
public sealed class CaptivityTests
{
    static (World World, NeedsSystem System, CharacterCold Cold, Person Person) One(Pace pace = Pace.Normal)
    {
        var (world, system) = TestWorld.New(TestWorld.AllOn(pace));
        var who = TestWorld.Put(world);
        var cold = world.Characters.Cold(who.Slot)!;
        cold.Inventory = new Meitou.Simulation.Items.Inventory();
        return (world, system, cold, system.Book.Of(world.LastingIds.GetOrGive(who)));
    }

    static void Cage(World world, CharacterCold cold, int owner)
    {
        var cage = new Fixture { Id = "jail", Building = "jail", Kind = FixtureKind.Cage, RecordId = "cage", Owner = owner };
        var index = typeof(FixtureRegistry).GetMethod("IndexBuilding", BindingFlags.NonPublic | BindingFlags.Instance)!;
        index.Invoke(world.Fixtures, [cage.Building, new List<Fixture> { cage }]);
        (cold.InSomething, cold.InWhat) = (HeldState.Imprisoned, cage.Id);
    }

    static int Stranger(World world) => world.Players.Seats.Max(s => s.Faction.Index) + 2;

    [Theory]
    [InlineData(Pace.Normal)]
    [InlineData(Pace.Brutal)]
    public void A_prisoner_stays_thirsty_but_never_dies_of_it(Pace pace)
    {
        var (world, system, cold, person) = One(pace);
        Cage(world, cold, Stranger(world));

        person.Water = 25;
        for (int hour = 0; hour < 200; hour++)
        {
            TestWorld.Run(world, system, 1);
            Assert.InRange(person.Water, Captivity.RationAt - 0.1f, 25);
        }

        Assert.False(cold.Medical!.Dead);
        Assert.False(cold.Medical.Unconscious);
        Assert.Equal(0, person.SickHours);
    }

    [Fact]
    public void A_slave_is_given_water_too_and_a_free_or_escaped_one_is_not()
    {
        foreach (var (state, given) in new[] { (0, false), (1, true), (2, false) })
        {
            var (world, system, cold, person) = One();
            cold.SlaveState = (byte)state;
            person.Water = 5;
            TestWorld.Run(world, system, 0.005f);
            Assert.Equal(given, person.Water > 20);
        }
    }

    [Fact]
    public void Someone_who_fainted_of_thirst_is_given_water_as_well()
    {
        var (world, system, cold, person) = One();
        Cage(world, cold, Stranger(world));
        cold.Medical!.KnockOut(300, new List<MedicalEvent>());
        person.Water = 0;
        TestWorld.Run(world, system, 0.005f);
        Assert.Equal(Captivity.RationTo, person.Water, 0.5f);
        Assert.Equal(0, person.DryHours, 0.1f);
    }

    [Fact]
    public void Nobody_brings_water_to_a_players_own_cage()
    {
        var (world, system, cold, person) = One();
        world.Players.Seats[0].Faction.Index = 3;
        Cage(world, cold, 3);
        person.Water = 5;
        TestWorld.Run(world, system, 0.005f);
        Assert.True(person.Water <= 5);
    }

    [Fact]
    public void A_companion_by_the_cage_hands_water_through_the_bars_before_it_is_bad()
    {
        var (world, system, cold, person) = One();
        Cage(world, cold, Stranger(world));
        var friend = world.Characters.Cold(TestWorld.Put(world).Slot)!;
        friend.Inventory = new Meitou.Simulation.Items.Inventory();
        friend.Inventory.Items.Add(new Meitou.Simulation.Items.ItemInstance { Record = WaterItems.Jug, Type = Meitou.Data.Fcs.FcsRecordType.Item, Width = 2, Height = 3 });

        person.Water = 30;
        TestWorld.Run(world, system, 0.005f);
        Assert.Single(friend.Inventory.Items);

        person.Water = 24;
        TestWorld.Run(world, system, 0.005f);
        Assert.True(person.Water > 40);
        Assert.Empty(friend.Inventory.Items);
    }

    [Fact]
    public void A_captive_with_water_enough_gets_nothing()
    {
        var (world, system, cold, person) = One();
        cold.SlaveState = 1;
        person.Water = 95;
        TestWorld.Run(world, system, 1);
        Assert.True(person.Water < 95);
    }
}
