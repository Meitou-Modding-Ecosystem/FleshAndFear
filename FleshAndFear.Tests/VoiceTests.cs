using FleshAndFear.Mind;
using Meitou.Simulation;

namespace FleshAndFear.Tests;

/// <summary>
/// Small talk waits its turn (<see cref="Voice"/>).
/// </summary>
public sealed class VoiceTests
{
    static string? LineOver(World world, CharacterId who)
    {
        world.RunTick();
        return world.Snapshot.Speech.FirstOrDefault(line => line.Speaker == who)?.Text;
    }

    [Fact]
    public void Small_talk_never_cuts_off_another_line_but_a_panic_does()
    {
        var (world, _) = TestWorld.New();
        var who = TestWorld.Put(world);
        var voice = new Voice();
        world.Bark(who, "Another mod's line.");
        Assert.Equal("Another mod's line.", LineOver(world, who));

        voice.Weather(world, who, -30, -50, 0, 0);
        voice.Say(world, who.Slot, Voice.Topic.ManyDead);
        voice.Say(world, who.Slot, Voice.Topic.Gloomy);
        voice.Say(world, who.Slot, Voice.Topic.Ration);
        voice.Dread(world, who, "Dust Bandits");
        Assert.Equal("Another mod's line.", LineOver(world, who));

        voice.Panic(world, who);
        Assert.NotEqual("Another mod's line.", LineOver(world, who));
    }

    [Fact]
    public void Small_talk_never_cuts_off_a_line_of_the_same_tick_and_is_said_once_free()
    {
        var (world, _) = TestWorld.New();
        var who = TestWorld.Put(world);
        var voice = new Voice();
        world.RunTick();
        voice.Say(world, who.Slot, Voice.Topic.TeaEnough);
        voice.Say(world, who.Slot, Voice.Topic.Gloomy);
        Assert.Equal("Still warm from the last cup.", LineOver(world, who));

        world.RunTicks(600);
        Assert.Null(LineOver(world, who));
        voice.Say(world, who.Slot, Voice.Topic.Gloomy);
        Assert.NotNull(LineOver(world, who));
    }
}
