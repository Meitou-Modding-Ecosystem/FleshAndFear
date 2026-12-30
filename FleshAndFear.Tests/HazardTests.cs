using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using FleshAndFear.Show;
using FleshAndFear.Strain;
using FleshAndFear.Weather;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Movement;

namespace FleshAndFear.Tests;

/// <summary>
/// Poison gas and flames (<see cref="Hazards"/>), the gas that goes up (<see cref="Flashes"/>) and digging (<see cref="Digging"/>).
/// </summary>
public sealed class HazardTests
{
    sealed class Sky(params WeatherAffectZone[] zones) : IWeatherSource
    {
        public List<WeatherAffectZone> All = [.. zones];

        public WeatherHere? At(float x, float z) => null;

        public IReadOnlyList<WeatherAffectZone> Zones => All;
    }

    /// <summary>
    /// The ground, above the sea: nobody walks under water.
    /// </summary>
    const float Ground = 300;

    static Vector3 On(float x) => new(x, Ground, 0);

    static WeatherAffectZone Gas(float x = 0, float radius = 100) => new(On(x), radius, WeatherAffecting.Gas, 1);

    static (World World, Refuges System, CharacterId Npc, Sky Sky) Town(Vector3 at, bool idle = true, bool player = false, bool robot = false, params WeatherAffectZone[] zones)
    {
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => Ground));
        var sky = new Sky(zones);
        world.Weather = sky;
        var npc = TestWorld.Put(world, player, robot);
        world.Characters.Next[npc.Slot].Position = at;
        return (world, new Refuges(new FleshAndFearSettings(), idle: (_, _) => idle), npc, sky);
    }

    static void Wait(World world, int ticks) => typeof(World).GetProperty(nameof(World.Tick))!.SetValue(world, world.Tick + ticks);

    [Fact]
    public void Gas_is_felt_inside_and_seen_coming_from_near()
    {
        var (world, _, _, _) = Town(On(0), zones: Gas());
        Assert.Equal(1, Hazards.At(world, On(90), WeatherAffecting.Gas));
        Assert.InRange(Hazards.At(world, On(150), WeatherAffecting.Gas), 0.1f, 0.9f);
        Assert.Equal(0, Hazards.At(world, On(260), WeatherAffecting.Gas));
        Assert.Equal(0, Hazards.At(world, On(0), WeatherAffecting.Burning));
    }

    [Theory]
    [InlineData(WeatherAffecting.Gas, Element.Gas)]
    [InlineData(WeatherAffecting.Burning, Element.Flames)]
    public void Whoever_stands_in_it_runs_even_from_work(WeatherAffecting kind, Element element)
    {
        var (world, system, npc, _) = Town(On(50), idle: false, zones: Gas() with { Affect = kind });
        system.SlowWorld(world);
        var stay = system.Of(npc.Slot)!.Value;
        Assert.Equal(element, stay.From);
        Assert.True(Hazards.Safe(world, stay.Goal));
        Assert.True(stay.Goal.X > 100);
        Assert.Equal(SpeedMode.Free, world.Characters.Cold(npc.Slot)!.RunSpeed);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Only_the_idle_leave_when_they_see_it_come(bool idle, int gone)
    {
        var (world, system, _, _) = Town(On(180), idle, zones: Gas());
        system.SlowWorld(world);
        Assert.Equal(gone, system.Count);
    }

    [Fact]
    public void Two_clouds_leave_a_way_round()
    {
        var (world, _, _, _) = Town(On(0), zones: [Gas(), Gas(350)]);
        Assert.True(Hazards.Safe(world, Hazards.Out(world, On(50))!.Value));
    }

    [Fact]
    public void The_players_people_stay_and_the_immune_do_not_mind()
    {
        var mine = Town(On(0), player: true, zones: Gas());
        mine.System.SlowWorld(mine.World);
        Assert.Equal(0, mine.System.Count);

        var immune = Town(On(0), zones: Gas());
        var cold = immune.World.Characters.Cold(immune.Npc.Slot)!;
        cold.Race = cold.Race! with { WeatherImmunity = [WeatherAffecting.Gas] };
        immune.System.SlowWorld(immune.World);
        Assert.Equal(0, immune.System.Count);
    }

    [Fact]
    public void It_waits_until_its_place_is_clear_and_moves_on_when_the_gas_follows()
    {
        var (world, system, npc, sky) = Town(On(50), zones: Gas());
        void Arrive()
        {
            world.Characters.Cold(npc.Slot)!.OrderQueue.Clear();
            world.Characters.Next[npc.Slot].Position = system.Of(npc.Slot)!.Value.Goal;
            system.SlowWorld(world);
        }

        system.SlowWorld(world);
        Arrive();
        Assert.True(system.Of(npc.Slot)!.Value.There);
        Wait(world, 1500);
        system.SlowWorld(world);
        Assert.Equal(1, system.Count);

        sky.All = [Gas(350)];
        system.SlowWorld(world);
        Assert.False(system.Of(npc.Slot)!.Value.There);
        Assert.True(Hazards.Safe(world, system.Of(npc.Slot)!.Value.Goal));

        Arrive();
        sky.All = [];
        Wait(world, 600);
        system.SlowWorld(world);
        Assert.Equal(0, system.Count);
    }

    static (World World, NeedsSystem Needs, CharacterId Near, CharacterId Far, CharacterId Robot) Camp(params WeatherAffectZone[] zones)
    {
        var (world, needs) = TestWorld.New();
        world.Weather = new Sky(zones);
        CharacterId Put(float x, bool robot = false)
        {
            var id = TestWorld.Put(world, robot: robot);
            world.Characters.Next[id.Slot].Position = On(x);
            if (!robot) needs.Book.Of(world.LastingIds.GetOrGive(id));
            return id;
        }

        return (world, needs, Put(20), Put(500), Put(30, robot: true));
    }

    [Fact]
    public void A_fire_lit_in_gas_goes_up_and_frightens_only_who_is_near()
    {
        var (world, needs, near, far, _) = Camp(Gas());
        Assert.True(needs.Flashes.Lit(world, On(0)));
        Assert.Single(needs.Flashes.Latest(world));
        var hurt = needs.Book.Of(world.LastingIds.GetOrGive(near));
        Assert.InRange(hurt.Stress, 20, Flashes.Frightens);
        Assert.True(hurt.Heat > 20);
        Assert.Equal(0, needs.Book.Of(world.LastingIds.GetOrGive(far)).Stress);
    }

    [Fact]
    public void A_fire_in_clean_air_or_beside_the_gas_only_burns()
    {
        var (world, needs, _, _, _) = Camp(Gas());
        Assert.False(needs.Flashes.Lit(world, On(180)));
        Assert.Empty(needs.Flashes.Latest(world));
    }

    [Fact]
    public void A_flash_crosses_the_network_and_is_drawn_once()
    {
        var flash = new Flash(90, new(1, 2, 3));
        var stream = new MemoryStream();
        new NeedsViewCodec().Write(new BinaryWriter(stream), new NeedsView(new Dictionary<CharacterId, NeedsReading>()) { Flashes = [flash] });
        stream.Position = 0;
        var read = new NeedsViewCodec().Read(new BinaryReader(stream));
        Assert.Equal([flash], read.Flashes);

        var look = new FlashLook(null!);
        Assert.Single(look.New(read.Flashes));
        Assert.Empty(look.New(read.Flashes));
        Assert.Empty(look.New([]));
    }

    [Fact]
    public void Digging_costs_water_and_heats()
    {
        Assert.Equal(2, Rates.WaterUse(Exertion.Digging, 0, false));
        float Pull(Exertion how) => Body.Pull(Surroundings.Mild with { Air = 30 }, default, 0, how, null);
        Assert.True(Pull(Exertion.Digging) > Pull(Exertion.Running) && Pull(Exertion.Running) > Pull(Exertion.Light));
    }

    [Fact]
    public void A_machine_that_digs_heats_but_never_shuts_down()
    {
        var effort = new Effort();
        for (int k = 0; k < 120; k++) Exhaustion.Labour(effort, 0.5f, 1);
        Assert.InRange(effort.Left, 75, 85);
        for (int k = 0; k < 5000; k++) Exhaustion.Labour(effort, 0.5f, 1);
        Assert.Equal(Exhaustion.LabourStop, effort.Left, 1f);

        effort.Left = 0;
        for (int k = 0; k < 5000; k++) Exhaustion.Labour(effort, 0.5f, 1);
        Assert.InRange(effort.Left, Exhaustion.LabourStop - 1, Exhaustion.LabourStop);
    }

    sealed class Hunger(float times) : INeedRateFilter
    {
        public float Rate(World world, in NeedRateAsk ask) => times < 0 ? throw new InvalidOperationException() : ask.Rate * times;
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    public void Whoever_gets_hungry_faster_by_Excavation_digs(float times, bool digs)
    {
        var (world, _) = TestWorld.New();
        Assert.Equal(digs, Digging.Speeds(world, new Hunger(times), TestWorld.Put(world)));
    }

    [Fact]
    public void Without_Excavation_nobody_digs()
    {
        var (world, _) = TestWorld.New();
        var id = TestWorld.Put(world);
        Assert.False(Digging.Is(world, id.Slot, world.Characters.Cold(id.Slot)!));
    }
}
