using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Weather;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Movement;

namespace FleshAndFear.Tests;

/// <summary>
/// Every element of nature in turn (<see cref="Refuges"/>): what drives an NPC off, who bears it, where it goes, and that it comes back.
/// </summary>
public sealed class ElementTests
{
    static readonly Vector3 Place = new(500, 0, 0);

    static Surroundings Of(Element element) => element switch
    {
        Element.Gas => Surroundings.Mild with { Gas = 1 },
        Element.Flames => Surroundings.Mild with { Flames = 1 },
        Element.Acid => new(0, 1, 0, 0, false, 1, 0) { AcidRain = true },
        Element.Dust => new(0, 0, 0.5f, 0, false, 1, 0) { Dust = 1 },
        Element.Rain => new(0, 0.6f, 0, 0, false, 1, 0),
        Element.Cold => new(-60, 0, 0, 0, false, 0, 0),
        Element.Heat => new(75, 0, 0, 0, false, 1, 0),
        _ => Surroundings.Mild,
    };

    public static TheoryData<Element> All => [.. Enum.GetValues<Element>()];

    sealed class Town
    {
        public Surroundings Around = Surroundings.Mild;

        public bool Idle = true;

        public Vector3? Refuge = Place;

        public readonly World World;

        public readonly Refuges System;

        public readonly CharacterId Npc;

        public Town(FleshAndFearSettings? settings = null, bool robot = false, bool player = false)
        {
            (World, _) = TestWorld.New();
            System = new Refuges(settings ?? new FleshAndFearSettings(), feel: (_, _) => Around, places: (_, _, _) => Refuge, idle: (_, _) => Idle);
            Npc = TestWorld.Put(World, player, robot);
        }

        public CharacterCold Cold => World.Characters.Cold(Npc.Slot)!;

        /// <summary>
        /// The world is not run, so its clock is moved by hand.
        /// </summary>
        public void Wait(int ticks) => typeof(World).GetProperty(nameof(World.Tick))!.SetValue(World, World.Tick + ticks);

        public void Look() => System.SlowWorld(World);

        public void Arrive()
        {
            Cold.OrderQueue.Clear();
            World.Characters.Next[Npc.Slot].Position = Place;
            Look();
        }
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Each_element_drives_someone_off(Element element)
    {
        var town = new Town();
        Assert.Equal(element, Refuges.Drives(Of(element), town.Cold, new Temper(-50, 0), element == Element.Dark ? 23 : 12));
    }

    [Fact]
    public void A_mild_day_drives_nobody_off() => Assert.Null(Refuges.Drives(Surroundings.Mild, new Town().Cold, new Temper(-90, 0), 12));

    [Fact]
    public void The_worst_comes_first()
    {
        var acid = Of(Element.Cold) with { Rain = 1, AcidRain = true, Dust = 1 };
        Assert.Equal(Element.Acid, Refuges.Drives(acid, new Town().Cold, default, 23));
        Assert.Equal(Element.Dust, Refuges.Drives(acid with { AcidRain = false }, new Town().Cold, default, 23));
    }

    [Theory]
    [InlineData(Element.Gas, true)]
    [InlineData(Element.Flames, true)]
    [InlineData(Element.Acid, true)]
    [InlineData(Element.Dust, false)]
    [InlineData(Element.Rain, false)]
    [InlineData(Element.Cold, true)]
    [InlineData(Element.Heat, true)]
    [InlineData(Element.Dark, false)]
    public void The_bold_stand_wind_rain_and_dark_but_not_what_harms(Element element, bool goes) =>
        Assert.Equal(goes, Refuges.Drives(Of(element), new Town().Cold, new Temper(80, 0), element == Element.Dark ? 23 : 12) is not null);

    [Theory]
    [InlineData(Element.Rain)]
    [InlineData(Element.Cold)]
    [InlineData(Element.Heat)]
    public void Machines_do_not_mind_water_cold_or_heat(Element element) =>
        Assert.Null(Refuges.Drives(Of(element), new Town(robot: true).Cold, default, 12));

    [Theory]
    [InlineData("Greenlander", -38, true)]
    [InlineData("Shek", -38, false)]
    [InlineData("Hive Worker Drone", -32, true)]
    [InlineData("Greenlander", -32, false)]
    [InlineData("Greenlander", 50, true)]
    [InlineData("Scorchlander", 50, false)]
    public void Races_bear_cold_and_heat_differently(string race, float air, bool goes)
    {
        var town = new Town();
        town.Cold.Race = town.Cold.Race! with { Name = race };
        Assert.Equal(goes, Refuges.Drives(new Surroundings(air, 0, 0, 0, false, 1, 0), town.Cold, default, 12) is not null);
    }

    [Fact]
    public void A_race_the_acid_does_nothing_to_stays_out()
    {
        var town = new Town();
        town.Cold.Race = town.Cold.Race! with { WeatherImmunity = [WeatherAffecting.Acid] };
        Assert.Null(Refuges.Drives(Of(Element.Acid), town.Cold, new Temper(80, 0), 12));
    }

    [Theory]
    [InlineData(Element.Gas)]
    [InlineData(Element.Flames)]
    [InlineData(Element.Acid)]
    [InlineData(Element.Dust)]
    [InlineData(Element.Rain)]
    [InlineData(Element.Cold)]
    [InlineData(Element.Heat)]
    public void It_walks_there_stays_while_it_lasts_and_goes_back(Element element)
    {
        var town = new Town { Around = Of(element) };
        town.Look();
        Assert.Equal(element, town.System.Of(town.Npc.Slot)!.Value.From);
        Assert.Equal(Place, town.System.Of(town.Npc.Slot)!.Value.Goal);
        Assert.Equal(0, Wish(town, TaskType.StayInHome));
        Assert.Equal(1, Wish(town, TaskType.UseBed));

        town.Arrive();
        Assert.True(town.System.Of(town.Npc.Slot)!.Value.There);
        Assert.NotEqual(SpeedMode.Free, town.Cold.RunSpeed);

        town.Wait(1200);
        town.Look();
        Assert.Equal(1, town.System.Count);

        town.Around = Surroundings.Mild;
        town.Look();
        Assert.Equal(0, town.System.Count);
        Assert.Equal(1, Wish(town, TaskType.StayInHome));
    }

    static float Wish(Town town, TaskType goal) =>
        town.System.Desire(town.World, new GoalDesireAsk(town.World.Tick, town.Npc, goal, GoalDesireKind.Goal, 1));

    [Fact]
    public void The_players_people_the_busy_and_the_mod_switched_off_are_left_alone()
    {
        foreach (var town in new[] { new Town(player: true), new Town { Idle = false }, new Town(new FleshAndFearSettings { Reactions = false }) })
        {
            town.Around = Of(Element.Acid);
            town.Look();
            Assert.Equal(0, town.System.Count);
        }
    }

    [Fact]
    public void Deep_rock_evens_out_heat_and_cold()
    {
        foreach (float air in new[] { 75f, -60f })
        {
            var outside = new Surroundings(air, 0, 0, 0, false, 0, 0);
            float Pull(Surroundings around) => MathF.Abs(Body.Pull(around, default, 0, Needs.Exertion.Light, null));
            var mouth = outside with { Sheltered = true, Cave = true };
            Assert.True(Pull(outside) > Pull(mouth));
            Assert.True(Pull(mouth) > Pull(mouth with { Deep = 0.5f }));
            Assert.True(Pull(mouth with { Deep = 1 }) < 10);
        }
    }

    [Fact]
    public void The_dark_under_the_rock_wears_on_the_mind_until_there_is_light_or_fire()
    {
        float After(bool dark, float fire, int friends = 0)
        {
            var (world, _) = TestWorld.New();
            var cave = Surroundings.Mild with { Sheltered = true, Cave = true, Deep = 1, Fire = fire };
            var system = new Needs.NeedsSystem(TestWorld.AllOn(), look: (_, _) => Danger.None with { Dark = dark, Friends = friends }, feel: (_, _) => cave);
            var id = TestWorld.Put(world);
            TestWorld.Run(world, system, 4);
            return system.Book.Of(world.LastingIds.GetOrGive(id)).Stress;
        }

        Assert.InRange(After(dark: true, fire: 0), 20, 45);
        Assert.InRange(After(dark: true, fire: 0, friends: 2), 1, After(dark: true, fire: 0) - 1);
        Assert.Equal(0, After(dark: false, fire: 0));
        Assert.Equal(0, After(dark: true, fire: 1));
    }

    [Fact]
    public void A_cave_is_deeper_the_farther_from_its_entrance()
    {
        Cave[] caves = [new(new(0, 0), default, true), new(new(5000, 0), default, true)];
        Assert.Equal(0, Caves.Depth(caves, Vector3.Zero));
        Assert.Equal(0.5f, Caves.Depth(caves, new(Caves.Deep / 2, -40, 0)));
        Assert.Equal(1, Caves.Depth(caves, new(4000, 0, 0)));
        Assert.Equal(0.5f, Caves.Depth([], Vector3.Zero));
        Assert.Equal(1, Caves.Depth([new(default, new(2300, -100, 0), true)], new(2200, -100, 0)));
    }

    [Theory]
    [InlineData("Town", true, false, true)]
    [InlineData("Den", false, false, true)]
    [InlineData("Den", true, false, false)]
    [InlineData("Empty", false, true, false)]
    public void Only_towns_and_empty_caves_take_strangers_in(string kind, bool occupied, bool taken, bool open)
    {
        // A row as ExcavationApi.Caves gives it.
        var row = new Dictionary<string, object>
        {
            ["Id"] = "c", ["Kind"] = kind, ["Name"] = "", ["X"] = 1.0, ["Z"] = 2.0, ["InsideX"] = 3.0, ["InsideY"] = 4.0, ["InsideZ"] = 5.0,
            ["Occupied"] = occupied, ["Taken"] = taken,
        };
        Assert.Equal(new Cave(new(1, 2), new(3, 4, 5), open), Caves.Read(row));
    }

    [Fact]
    public void Without_Excavation_there_are_no_caves() => Assert.Empty(Caves.Of(new Town().World));

    [Fact]
    public void Whoever_is_on_the_way_turns_round_when_it_passes()
    {
        var town = new Town { Around = Of(Element.Acid) };
        town.Look();
        town.Around = Surroundings.Mild;
        town.Look();
        Assert.Equal(0, town.System.Count);
    }

    [Fact]
    public void A_fight_ends_it()
    {
        var town = new Town { Around = Of(Element.Acid) };
        town.Look();
        town.Cold.InCombat = true;
        town.Look();
        Assert.Equal(0, town.System.Count);
        Assert.Equal(1, Wish(town, TaskType.StayInHome));
    }

    [Fact]
    public void Without_a_refuge_nobody_wanders_off_or_asks_again_at_once()
    {
        var town = new Town { Around = Of(Element.Acid), Refuge = null };
        town.Look();
        town.Refuge = Place;
        town.Look();
        Assert.Equal(0, town.System.Count);
    }

    [Fact]
    public void Switching_it_off_lets_everyone_go()
    {
        var settings = new FleshAndFearSettings();
        var town = new Town(settings) { Around = Of(Element.Acid) };
        town.Look();
        Assert.Equal(1, town.System.Count);
        settings.Reactions = false;
        town.Look();
        Assert.Equal(0, town.System.Count);
        Assert.Null(town.Cold.OrderQueue.Front);
    }
}
