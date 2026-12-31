using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;

namespace FleshAndFear.Strain;

/// <summary>
/// How a race takes hard effort: whether it is a machine, which heats instead of losing its breath, how long it runs and how tired a blow makes it
/// beside a Greenlander, the seconds of a first sprint that cost it nothing, and how much of the harm of heat it feels.
/// </summary>
public readonly record struct Build(bool Machine, float Run, float Blow, float Sprint, float Heat)
{
    /// <summary>
    /// The size of an animal, held to these, is how long it lasts beside a person.
    /// </summary>
    const float SmallestAnimal = 0.7f, LargestAnimal = 1.5f;

    /// <summary>
    /// The build of the character with <paramref name="cold"/> data.
    /// </summary>
    public static Build Of(CharacterCold cold)
    {
        if (cold.Race is { IsRobot: true }) return new Build(true, 1, 1, 0, 1);
        if (SquadRegistry.IsAnimal(cold)) return new Build(false, Math.Clamp(cold.Stats?.Scale ?? 1, SmallestAnimal, LargestAnimal), 0.7f, 0, 1);

        return Of(cold.Race);
    }

    /// <summary>
    /// The build of a race of people: Shek leap off and tire sooner, but swing with ease; Hivers are light and last, but have little behind a blow;
    /// Scorchlanders mind the heat half as much.
    /// </summary>
    public static Build Of(RaceData? race) => race?.Name switch
    {
        "Shek" => new Build(false, 0.8f, 0.7f, 4, 1),
        "Scorchlander" => new Build(false, 1, 1, 0, 0.5f),
        { } name when name.Contains("Hive", StringComparison.OrdinalIgnoreCase) => new Build(false, 1.3f, 1.2f, 0, 0.75f),
        _ => new Build(false, 1, 1, 0, 1),
    };
}
