using FleshAndFear.Effects;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using FleshAndFear.Show;
using FleshAndFear.Weather;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Construction;

namespace FleshAndFear.Tests;

public sealed class ColdLifeTests
{
    /// <summary>
    /// One day: <paramref name="cold"/> hours at <paramref name="heat"/>, the rest warm.
    /// </summary>
    static void Day(Person person, float cold = 7, float heat = -50)
    {
        for (float hour = 0; hour < 24; hour += 0.25f)
        {
            person.Heat = hour < cold ? heat : 10;
            ColdLife.Pass(person, 0.25f);
        }
    }

    static Person After(int days)
    {
        var person = new Person();
        for (int k = 0; k < days; k++) Day(person);
        return person;
    }

    [Fact]
    public void Days_of_cold_teach_fast_at_first_then_slowly_and_never_all()
    {
        float week = ColdLife.Felt(After(7)), month = ColdLife.Felt(After(30)), ages = ColdLife.Felt(After(400));

        Assert.Equal(1, ColdLife.Felt(new Person()));
        Assert.InRange(week, 0.86f, 0.9f);
        Assert.InRange(month, 0.71f, 0.75f);
        Assert.InRange(ages, 0.7f, month);
        Assert.Equal([0, 1, 2, 3, 4], new[] { 0, 3, 10, 30, 60 }.Select(days => ColdLife.Stage(After(days).ColdDays + 0.01f)));
    }

    [Fact]
    public void A_day_teaches_a_day_however_often_someone_goes_out()
    {
        var person = new Person();
        for (int hour = 0; hour < 10 * 24; hour++)
        {
            person.Heat = hour % 2 == 0 ? -50 : 10;
            ColdLife.Pass(person, 1);
        }

        Assert.InRange(person.ColdDays, 9, 11.01f);
        Assert.Equal(0, After(0).ColdDays);
        var warm = new Person();
        for (int k = 0; k < 30; k++) Day(warm, heat: -15);
        Assert.Equal(0, warm.ColdDays);
    }

    [Fact]
    public void Away_from_the_cold_the_lessons_fade_to_half()
    {
        var person = After(30);
        float before = person.ColdDays;
        for (int k = 0; k < 9; k++) Day(person, cold: 0);
        Assert.Equal(before, person.ColdDays);
        for (int k = 0; k < 400; k++) Day(person, cold: 0);
        Assert.Equal(before / 2, person.ColdDays, 0.01f);
    }

    [Theory]
    [InlineData(0, 1, 0, 0)]
    [InlineData(0, 0.2f, 0.59f, 0.61f)]
    [InlineData(10, 1, 0, 0.15f)]
    [InlineData(30, 1, 0.75f, 0.9f)]
    [InlineData(0, 0, 1, 1)]
    public void A_storm_undoes_the_fire_of_whoever_is_new_to_it(int days, float foul, float least, float most) =>
        Assert.InRange(Kindling.Lasts(foul, ColdLife.Hands(After(days))), least, most);

    static (World World, NeedsSystem System, BuildSite Site, Person Person) Build(Surroundings around, float days, bool isFire = true, bool on = true)
    {
        var (world, _) = TestWorld.New();
        var settings = TestWorld.AllOn();
        settings.Temperature = on;
        var system = new NeedsSystem(settings, null, null, (_, _) => around, isFire: _ => isFire);
        var who = TestWorld.Put(world);
        var person = system.Book.Of(world.LastingIds.GetOrGive(who));
        person.ColdDays = person.ColdBest = days;
        world.Characters.Cold(who.Slot)!.BuildWorkTick = 0;
        var site = new BuildSite { Id = "fire", Record = "fire", Materials = [], Target = 100 };
        world.Buildings.Add(site);
        return (world, system, site, person);
    }

    static float Work((World World, NeedsSystem System, BuildSite Site, Person) at, int ticks = 50)
    {
        at.System.SlowWorld(at.World);
        for (int k = 0; k < ticks; k++)
        {
            at.Site.Progress += 1;
            at.System.SlowWorld(at.World);
        }

        return at.Site.Progress;
    }

    static readonly Surroundings Storm = Surroundings.Mild with { Rain = 1, Wind = 1 };

    [Fact]
    public void A_campfire_grows_in_a_storm_only_under_hands_that_know()
    {
        Assert.Equal(0, Work(Build(Storm, 0)));
        Assert.InRange(Work(Build(Storm, 30)), 35, 49);
        Assert.Equal(50, Work(Build(Surroundings.Mild, 0)));
        Assert.Equal(50, Work(Build(Storm, 0, isFire: false)));
        Assert.Equal(50, Work(Build(Storm, 0, on: false)));
    }

    [Fact]
    public void A_fire_nobody_with_needs_works_on_is_left_alone()
    {
        var at = Build(Storm, 0);
        at.World.Characters.Cold(0)!.BuildWorkTick = -1;
        Assert.Equal(50, Work(at));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_new_campfire_has_to_be_lit_and_an_old_one_burns_on(bool isFire, bool on)
    {
        var (world, system, _, _) = Build(Surroundings.Mild, 0, isFire, on);
        BuildSite Placed(string id) => new() { Id = id, Record = "campfire", Materials = [], Complete = true, Owner = world.Players.Factions[0].Index };
        var old = Placed("old");
        world.Buildings.Add(old);
        system.SlowWorld(world);
        var laid = Placed("new");
        world.Buildings.Add(laid);
        system.SlowWorld(world);

        Assert.True(old.Complete);
        Assert.Equal(!(isFire && on), laid.Complete);
        if (laid.Complete) return;

        Assert.True(laid is { NeedsWork: true, Stalled: false, Target: 1, Rate: > 0 });
        laid.Complete = true;
        system.SlowWorld(world);
        Assert.True(laid.Complete, "it stays lit");
    }

    [Fact]
    public void What_the_cold_left_is_saved_hashed_and_sent()
    {
        var (world, system) = TestWorld.New();
        var who = TestWorld.Put(world);
        var person = system.Book.Of(world.LastingIds.GetOrGive(who));
        ulong before = TestWorld.HashOf(system);
        person.ColdLife = [12, 14, 0.5f, 3, 2];
        Assert.NotEqual(before, TestWorld.HashOf(system));

        var saved = new MemoryStream();
        system.Write(saved);
        saved.Position = 0;
        var (_, again) = TestWorld.New();
        again.Read(saved);
        Assert.Equal(person.ColdLife, again.Book.People.Single().ColdLife);
        Assert.Equal(TestWorld.HashOf(system), TestWorld.HashOf(again));

        var reading = NeedsReading.Of(person, TestWorld.AllOn());
        Assert.Equal(2, reading.ColdStage);
        var sent = new MemoryStream();
        new NeedsViewCodec().Write(new BinaryWriter(sent), new NeedsView(new Dictionary<CharacterId, NeedsReading> { [who] = reading }));
        sent.Position = 0;
        Assert.Equal(reading, new NeedsViewCodec().Read(new BinaryReader(sent)).Readings[who]);
        Assert.Contains("Used to the cold", Gauge.Of(reading).Single(g => g.Id == "heat").Tooltip);
    }

    [Fact]
    public void Habit_keeps_warmer()
    {
        static float Night(float days)
        {
            var (world, system) = TestWorld.New(TestWorld.AllOn(), (_, _) => Surroundings.Mild with { Air = -60 });
            var person = system.Book.Of(world.LastingIds.GetOrGive(TestWorld.Put(world)));
            (person.ColdDays, person.ColdBest) = (days, days);
            TestWorld.Run(world, system, 6);
            return person.Heat;
        }

        Assert.True(Night(30) > Night(0) + 10);
    }

    [Fact]
    public void A_save_from_when_people_feared_the_cold_still_loads()
    {
        var (world, system) = TestWorld.New();
        foreach (float water in new[] { 40f, 70f })
        {
            var person = system.Book.Of(world.LastingIds.GetOrGive(TestWorld.Put(world)));
            (person.Water, person.ColdLife) = (water, [12, 14, 0.5f, 3, 2]);
        }

        var saved = new MemoryStream();
        system.Write(saved);
        // The same in layout 8: five more numbers at the end of each person.
        byte[] now = saved.ToArray();
        int each = (now.Length - 8) / 2;
        byte[] old = [8, 0, 0, 0, .. now[4..(8 + each)], .. new byte[20], .. now[(8 + each)..], .. new byte[20]];
        var (_, again) = TestWorld.New();
        again.Read(new MemoryStream(old));
        Assert.Equal([40f, 70f], again.Book.People.Select(p => p.Water).Order());
        Assert.All(again.Book.People, p => Assert.Equal([12, 14, 0.5f, 3, 2], p.ColdLife));
    }
}
