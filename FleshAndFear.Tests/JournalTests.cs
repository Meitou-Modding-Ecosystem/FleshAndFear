using FleshAndFear.Needs;
using FleshAndFear.Weather;

namespace FleshAndFear.Tests;

public sealed class JournalTests
{
    [Fact]
    public void A_death_is_explained_in_a_few_lines_and_quiet_hours_in_none()
    {
        var lines = new List<string>();
        var before = FleshAndFearApi.Log;
        try
        {
            var (world, system) = TestWorld.New(feel: (_, _) => Surroundings.Mild);
            var id = TestWorld.Put(world);
            world.Characters.Cold(id.Slot)!.Name = "Journal Harp";
            FleshAndFearApi.Log = line => { lock (lines) if (line.Contains("Journal Harp")) lines.Add(line); };

            TestWorld.Run(world, system, 59);
            Assert.Empty(lines);

            TestWorld.Run(world, system, 15);
            Assert.True(TestWorld.MedicalOf(world, id).Dead);
            Assert.Contains("collapses (water 0,", lines[0]);
            Assert.Contains("died-thirst (water 0, dry 12", lines[^1]);
            Assert.Equal(2, lines.Count);
        }
        finally
        {
            FleshAndFearApi.Log = before;
        }
    }
}
