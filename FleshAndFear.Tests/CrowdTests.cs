using System.Numerics;
using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Simulation;

namespace FleshAndFear.Tests;

/// <summary>
/// A crowd does not all speak at once (<see cref="Crowd"/>).
/// </summary>
public sealed class CrowdTests
{
    static readonly Kind Slavers = new("faction:slavers", "Slavers");

    /// <summary>
    /// A hundred and twenty of the player's people with slavers in sight, ten units apart.
    /// </summary>
    static (World World, NeedsSystem System, List<CharacterId> People) Camp(FleshAndFearSettings? settings = null)
    {
        TestWorld.New();
        var system = new NeedsSystem(settings ?? TestWorld.AllOn(), null, (_, _) => new Danger(5, 100, false, new Vector3(400, 0, 0), [Slavers], false),
            (_, _) => Weather.Surroundings.Mild);
        var world = new World(new WorldSettings(), new OpenGroundWalkability((_, _) => 0), [system]);
        var people = new List<CharacterId>();
        for (int k = 0; k < 120; k++)
        {
            people.Add(TestWorld.Put(world));
            world.Characters.Next[people[^1].Slot].Position = new Vector3(k % 12 * 10, 0, k / 12 * 10);
        }

        world.RunTicks(NeedsSystem.UpdateTicks + 1);
        return (world, system, people);
    }

    static Person PersonOf(World world, NeedsSystem system, CharacterId id) => system.Book.Of(world.LastingIds.GetOrGive(id));

    /// <summary>
    /// Everything said in <paramref name="seconds"/>, and the most lines over heads at one time.
    /// </summary>
    static (List<(CharacterId Who, long Tick)> Said, int Most) Listen(World world, int seconds)
    {
        var said = new List<(CharacterId Who, long Tick)>();
        var speaking = new HashSet<CharacterId>();
        int most = 0;
        for (int tick = 0; tick < seconds * 30; tick++)
        {
            world.RunTick();
            var now = world.Snapshot.Speech.Select(line => line.Speaker).ToHashSet();
            foreach (var who in now.Order(Comparer<CharacterId>.Create((a, b) => a.Slot - b.Slot)))
                if (!speaking.Contains(who)) said.Add((who, world.Tick));
            speaking = now;
            most = Math.Max(most, now.Count);
        }

        return (said, most);
    }

    static (World World, List<CharacterId> People) Afraid(FleshAndFearSettings? settings = null, bool fighting = false)
    {
        var (world, system, people) = Camp(settings);
        foreach (var who in people) PersonOf(world, system, who).Remember(Slavers).Lost = 1;
        if (fighting) world.Characters.Cold(people[60].Slot)!.InCombat = true;
        return (world, people);
    }

    [Fact]
    public void A_hundred_people_who_fear_the_same_slavers_do_not_all_say_so()
    {
        var (world, _) = Afraid();
        var (said, most) = Listen(world, 300);
        Assert.InRange(most, 1, Crowd.Small);
        // Twice in half a minute at most; not the same few each time.
        Assert.InRange(said.Count, 5, 22);
        Assert.InRange(said.Select(line => line.Who).Distinct().Count(), 5, 22);
    }

    [Fact]
    public void Near_a_fight_fewer_speak()
    {
        var (world, _) = Afraid(fighting: true);
        var (said, most) = Listen(world, 300);
        Assert.Equal(1, most);
        Assert.InRange(said.Count, 3, 11);
    }

    [Fact]
    public void With_spoken_lines_off_nobody_speaks()
    {
        var settings = TestWorld.AllOn();
        settings.SpokenLines = false;
        var (world, people) = Afraid(settings);
        new Voice(settings).Panic(world, people[0]);
        new Voice(settings).Say(world, people[1].Slot, Voice.Topic.NeedsWater);
        Assert.Empty(Listen(world, 120).Said);
    }

    [Fact]
    public void Who_speaks_is_the_same_each_time_and_worlds_do_not_share_it()
    {
        var first = Listen(Afraid().World, 90).Said;
        Assert.Equal(first, Listen(Afraid().World, 90).Said);
    }

    [Fact]
    public void Small_talk_leaves_room_for_the_urgent_and_answers_are_always_heard()
    {
        var (world, _, people) = Camp();
        // Two of the systems that speak: they share the limit.
        Voice one = new(), other = new();
        for (int k = 0; k < 20; k++) (k % 2 == 0 ? one : other).Say(world, people[k].Slot, Voice.Topic.Gloomy);
        Assert.Equal(Crowd.Small, Speakers(world));
        for (int k = 20; k < 60; k++) (k % 2 == 0 ? one : other).Panic(world, people[k]);
        Assert.Equal(Crowd.Urgent, Speakers(world));
        for (int k = 60; k < 63; k++) one.Say(world, people[k].Slot, Voice.Topic.NeedsWater);
        Assert.Equal(Crowd.Urgent + 3, Speakers(world));
    }

    [Fact]
    public void People_far_away_speak_for_themselves()
    {
        var (world, _, people) = Camp();
        var voice = new Voice();
        for (int k = 0; k < 10; k++) voice.Say(world, people[k].Slot, Voice.Topic.Gloomy);
        world.Characters.Next[people[50].Slot].Position = new Vector3(Crowd.Range + 200, 0, 0);
        voice.Say(world, people[50].Slot, Voice.Topic.Gloomy);
        Assert.Equal(Crowd.Small + 1, Speakers(world));
    }

    /// <summary>
    /// What a player with over a hundred people reported: one death, and everyone fears the slavers.
    /// </summary>
    [Fact]
    public void One_death_leaves_its_fear_in_everyone_who_saw_it()
    {
        var (world, system, people) = Camp();
        PersonOf(world, system, people[0]).Remember(Slavers);
        PersonOf(world, system, people[0]).LastFoe = Slavers.Key;
        world.Characters.Cold(people[0].Slot)!.Medical!.Kill();
        world.RunTicks(NeedsSystem.UpdateTicks * 2);
        Assert.Equal(119, people.Skip(1).Count(who => PersonOf(world, system, who).Memories[Slavers.Key].Feared));
        Assert.InRange(Speakers(world), 1, Crowd.Urgent);
    }

    static int Speakers(World world)
    {
        world.RunTick();
        return world.Snapshot.Speech.Count;
    }

    [Fact]
    public void Two_people_near_each_other_do_not_say_the_same_words()
    {
        var (world, _, people) = Camp();
        string[] lines = ["one", "two"];
        string Said(int who) => Crowd.Of(world).Fresh(world, people[who].Slot, lines, 0);
        Assert.Equal(["one", "two"], [Said(0), Said(1)]);
        // Nothing new left to say, and somebody far away who heard none of it.
        Assert.Equal("one", Said(2));
        world.Characters.Next[people[3].Slot].Position = new Vector3(5000, 0, 0);
        Assert.Equal("one", Said(3));
        world.RunTicks(Crowd.Again);
        Assert.Equal("one", Said(4));
    }
}
