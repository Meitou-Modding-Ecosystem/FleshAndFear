using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using FleshAndFear.Water;
using FleshAndFear.Weather;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;

namespace FleshAndFear.Tests;

public sealed class WellTripTests
{
    static readonly Vector3 Well = new(500, 0, 0);

    static (World World, NeedsSystem System, CharacterId Who, CharacterCold Cold, Person Person) One(bool danger = false, bool well = true)
    {
        TestWorld.New();
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0));
        var system = new NeedsSystem(TestWorld.AllOn(), null, (_, _) => danger ? Danger.None with { Enemies = 1 } : Danger.None,
            (w, slot) => Surroundings.Mild with { Well = Vector3.Distance(w.Characters.Next[slot].Position, Well) <= Wells.Reach },
            well: (_, at, reach) => well && Vector3.Distance(at, Well) <= reach ? Well : null);
        var who = TestWorld.Put(world);
        var cold = world.Characters.Cold(who.Slot)!;
        cold.Inventory = new Inventory();
        system.SlowWorld(world);
        return (world, system, who, cold, system.Book.Find(cold.LastingId)!);
    }

    static void Move(World world, CharacterId who, Vector3 to) => world.Characters.Next[who.Slot].Position = to;

    static ItemInstance Canteen(float water)
    {
        var item = new ItemInstance { Record = WaterItems.Canteen, Type = FcsRecordType.Item, Width = 2, Height = 3, MaxCharges = 100, Section = "main" };
        WaterItems.Fill(item, water, false);
        return item;
    }

    [Fact]
    public void Someone_thirsty_walks_to_the_well_drinks_and_fills_the_canteen()
    {
        var (world, system, who, cold, person) = One();
        // A last drop is no reason to stay thirsty.
        var canteen = Canteen(1);
        cold.Inventory!.Items.Add(canteen);
        system.SlowWorld(world);
        Assert.Null(system.Trips.Of(who.Slot));

        person.Water = 30;
        system.SlowWorld(world);
        var goal = Assert.NotNull(system.Trips.Of(who.Slot));
        Assert.InRange(Vector3.Distance(goal, Well), 1, Wells.Reach);

        Move(world, who, goal);
        // Still walking when it gets there: a job calls it back at once.
        world.Characters.Next[who.Slot].Velocity = new Vector3(20, 0, 0);
        system.SlowWorld(world);
        Assert.True(person.Water > 99);
        Assert.Equal(100, WaterItems.Left(canteen), 0.1f);
        Assert.Null(system.Trips.Of(who.Slot));
    }

    [Theory]
    [InlineData("water")]
    [InlineData("danger")]
    [InlineData("hold")]
    [InlineData("sneak")]
    [InlineData("fight")]
    [InlineData("far")]
    [InlineData("none")]
    public void Who_has_water_or_a_reason_to_stay_stays(string why)
    {
        var (world, system, who, cold, person) = One(danger: why == "danger", well: why != "none");
        person.Water = 30;
        if (why == "water") cold.Inventory!.Items.Add(Canteen(80));
        if (why == "hold") cold.Orders |= CharacterOrders.Hold;
        if (why == "sneak") cold.Orders |= CharacterOrders.Sneak;
        if (why == "fight") cold.InCombat = true;
        if (why == "far") Move(world, who, new Vector3(-WellTrips.Reach, 0, 0));
        system.SlowWorld(world);
        Assert.Null(system.Trips.Of(who.Slot));
    }

    [Fact]
    public void A_base_does_not_leave_all_at_once()
    {
        var set = Enumerable.Range(1, 20).Select(k => WellTrips.GoesAt((ulong)k)).ToList();
        Assert.Equal(10, set.Distinct().Count());
        Assert.All(set, at => Assert.InRange(at, 31, Thirst.DrinksAt));
    }

    [Fact]
    public void A_loaded_world_forgets_the_walks()
    {
        var (world, system, who, _, person) = One();
        person.Water = 30;
        system.SlowWorld(world);
        Assert.NotNull(system.Trips.Of(who.Slot));
        using var stream = new MemoryStream();
        system.Write(stream);
        stream.Position = 0;
        system.Read(stream);
        Assert.Null(system.Trips.Of(who.Slot));
    }
}
