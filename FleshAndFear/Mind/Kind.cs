using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Factions;

namespace FleshAndFear.Mind;

/// <summary>
/// What someone remembers an enemy as: an animal by its race, a person by its faction. <paramref name="Key"/> is saved, <paramref name="Name"/> shown.
/// </summary>
public readonly record struct Kind(string Key, string Name)
{
    /// <summary>
    /// How the key of a single person another mod named starts (<see cref="FleshAndFearApi.NameFoes"/>).
    /// </summary>
    public const string One = "foe:";

    /// <summary>
    /// Whether this is one person rather than a faction or a race.
    /// </summary>
    public bool IsOne => Key.StartsWith(One, StringComparison.Ordinal);

    /// <summary>
    /// The kind of the character <paramref name="id"/>: themselves when another mod named them, else as <see cref="Of(CharacterCold, FactionRelations?)"/>.
    /// </summary>
    public static Kind? Of(World world, CharacterId id, CharacterCold cold, FactionRelations? relations) =>
        FleshAndFearApi.Named(world, id) ?? Of(cold, relations);

    /// <summary>
    /// The kind of the character with <paramref name="cold"/> data, or null for one that is nothing to remember (no race or no known faction).
    /// </summary>
    public static Kind? Of(CharacterCold cold, FactionRelations? relations)
    {
        if (SquadRegistry.IsAnimal(cold))
            return cold.Race is { StringId.Length: > 0 } race ? new Kind("race:" + race.StringId, race.Name) : null;

        return relations is not null && relations.Contains(cold.Faction) && relations.Factions[cold.Faction] is { Id.Length: > 0 } faction
            ? new Kind("faction:" + faction.Id, faction.Name)
            : null;
    }
}
