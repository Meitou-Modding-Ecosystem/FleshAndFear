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
    /// One day: <paramref name="cold"/> hours at <paramref name="heat"/>, the rest warm by a fire.
    /// </summary>
    static List<Voice.Topic> Day(Person person, float cold = 7, float heat = -50, bool company = true, float toll = 1, bool resting = true)
    {
        var said = new List<Voice.Topic>();
        for (float hour = 0; hour < 24; hour += 0.25f)
        {
            person.Heat = hour < cold ? heat : 10;
            if (ColdLife.Pass(person, 0.25f, resting && hour >= cold, company, toll) is { } topic) said.Add(topic);
        }

        return said;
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
            ColdLife.Pass(person, 1, false, true, 1);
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

    [Fact]
    public void Bad_nights_without_rest_leave_a_fear_and_warn_first()
    {
        var person = new Person();
        var said = new List<Voice.Topic>();
        int nights = 0;
        for (; person.ColdFear == 0 && nights < 20; nights++) said.AddRange(Day(person, heat: -80, company: false, toll: 1.3f, resting: false));

        Assert.InRange(nights, 2, 3);
        Assert.True(said.IndexOf(Voice.Topic.ColdWorn) is >= 0 and var warned && warned < said.IndexOf(Voice.Topic.ColdMarked));
        Assert.True(person.Moods[Moods.Anxiety] > 0);
    }

    [Fact]
    public void Rest_by_a_fire_in_company_keeps_most_people_whole()
    {
        var person = new Person();
        for (int k = 0; k < 20; k++) Day(person, cold: 6, heat: -80, toll: ColdLife.Toll(person, company: true, bold: 0));

        Assert.Equal(0, person.ColdFear);
    }

    [Fact]
    public void Company_boldness_and_habit_ease_the_toll_and_gloom_adds_to_it()
    {
        float plain = ColdLife.Toll(new Person(), false, 0);
        var gloomy = new Person();
        gloomy.Moods[Moods.Gloom] = 80;

        Assert.True(ColdLife.Toll(new Person(), true, 0) < plain);
        Assert.True(ColdLife.Toll(new Person(), false, 80) < plain);
        Assert.True(ColdLife.Toll(After(20), false, 0) < plain);
        Assert.True(ColdLife.Toll(gloomy, false, 0) > plain);
    }

    [Fact]
    public void Good_days_of_cold_end_the_fear_sooner_with_friends_and_kind_words()
    {
        static int Days(bool company, bool comforted)
        {
            var person = new Person { ColdFear = 1 };
            int days = 0;
            for (; person.ColdFear > 0 && days < 50; days++)
            {
                person.ComfortHours = comforted ? 1 : 0;
                bool over = Day(person, company: company).Contains(Voice.Topic.ColdOvercome);
                Assert.Equal(person.ColdFear == 0, over);
            }

            Assert.True(person.Moods[Moods.Confidence] > 0);
            return days;
        }

        Assert.Equal((9, 3, 2), (Days(false, false), Days(true, false), Days(true, true)));

        var bad = new Person { ColdFear = 1 };
        Day(bad, heat: -80, toll: 0);
        Assert.Equal(1, bad.ColdFear);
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
        settings.ColdLife = on;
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
        person.ColdLife = [12, 14, 0.5f, 3, 2, 1, -60, 1, 0.6f, 0.4f];
        Assert.NotEqual(before, TestWorld.HashOf(system));

        var saved = new MemoryStream();
        system.Write(saved);
        saved.Position = 0;
        var (_, again) = TestWorld.New();
        again.Read(saved);
        Assert.Equal(person.ColdLife, again.Book.People.Single().ColdLife);
        Assert.Equal(TestWorld.HashOf(system), TestWorld.HashOf(again));

        var reading = NeedsReading.Of(person, TestWorld.AllOn());
        Assert.Equal((2, true, 40), (reading.ColdStage, reading.ColdWorn, reading.ColdFear));
        var sent = new MemoryStream();
        new NeedsViewCodec().Write(new BinaryWriter(sent), new NeedsView(new Dictionary<CharacterId, NeedsReading> { [who] = reading }));
        sent.Position = 0;
        Assert.Equal(reading, new NeedsViewCodec().Read(new BinaryReader(sent)).Readings[who]);
        Assert.Contains("Fears the cold (40 %)", Gauge.Of(reading).Single(g => g.Id == "heat").Tooltip);
    }

    [Fact]
    public void Habit_keeps_warmer_and_fear_makes_the_cold_stressful()
    {
        static (float Heat, float Stress) Night(float days, float fear, bool stress = true)
        {
            var settings = TestWorld.AllOn();
            settings.Stress = stress;
            var (world, system) = TestWorld.New(settings, (_, _) => Surroundings.Mild with { Air = -60 });
            var who = TestWorld.Put(world);
            var person = system.Book.Of(world.LastingIds.GetOrGive(who));
            (person.ColdDays, person.ColdBest, person.ColdFear) = (days, days, fear);
            TestWorld.Run(world, system, 6);
            Assert.Equal(stress && fear > 0, NeedEffects.ColdFear.On(world, who) is not null);
            return (person.Heat, person.Stress);
        }

        Assert.True(Night(30, 0).Heat > Night(0, 0).Heat + 10);
        Assert.Equal(0, Night(0, 0).Stress);
        Assert.InRange(Night(0, 1).Stress, 30, Nerves.ColdFearedStop);
        Assert.Equal(0, Night(0, 1, stress: false).Stress);
    }
}
