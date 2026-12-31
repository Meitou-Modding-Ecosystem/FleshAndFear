using FleshAndFear.Needs;
using Meitou.Simulation;

namespace FleshAndFear;

/// <summary>
/// What other mods may use. They find it by reflection, so neither mod needs the other: only the game's types and plain ones appear here.
/// Nothing is removed and nothing changes meaning; <see cref="Version"/> goes up when something is added. Call it from the simulation, as
/// what it changes is saved and hashed.
/// </summary>
public static class FleshAndFearApi
{
    /// <summary>
    /// Goes up when something is added.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// What <see cref="Happened"/> tells of: someone breaks and runs, beats a fear, or dies of a need.
    /// </summary>
    public const string Panicked = "panicked", Overcame = "overcame", DiedOfThirst = "died-thirst", DiedOfHeat = "died-heat",
        DiedOfCold = "died-cold", DiedOfRot = "died-blood-poisoning";

    /// <summary>
    /// Another mod's names for single people worth remembering, by that mod's id.
    /// </summary>
    static readonly SortedDictionary<string, Func<World, CharacterId, (string Key, string Name)?>> Namers = new(StringComparer.Ordinal);

    /// <summary>
    /// Something happened to someone: the world, who, one of the words above, and what it was about (the fear beaten) or "". A death is told just
    /// before it happens. A listener that throws is told nothing more.
    /// </summary>
    public static event Action<World, CharacterId, string, string>? Happened;

    /// <summary>
    /// Lets a mod single people out: whoever <paramref name="namer"/> gives a key and a name is remembered and feared as themselves, not as one of
    /// their faction. The key must stay the same through saves, and the answer must be the same on every machine. Called often: keep it quick.
    /// One that throws is not asked again.
    /// </summary>
    public static void NameFoes(string mod, Func<World, CharacterId, (string Key, string Name)?> namer) => Namers[mod] = namer;

    /// <summary>
    /// <paramref name="who"/> remembers <paramref name="foe"/> beating them down, for a foe who got a name only after the fight. False when
    /// <paramref name="who"/> has no needs or the foe is nothing to remember.
    /// </summary>
    public static bool RememberDefeat(World world, CharacterId who, CharacterId foe) => world.SystemOf<NeedsSystem>()?.RememberDefeat(world, who, foe) == true;

    /// <summary>
    /// Whether <paramref name="who"/> fears <paramref name="foe"/>.
    /// </summary>
    public static bool Fears(World world, CharacterId who, CharacterId foe) => world.SystemOf<NeedsSystem>()?.Fears(world, who, foe) == true;

    /// <summary>
    /// Adds stress at the player's pace, or calms with less than 0. It never makes anyone panic by itself. False when <paramref name="who"/> has no
    /// needs or Stress is off.
    /// </summary>
    public static bool Frighten(World world, CharacterId who, float stress) => world.SystemOf<NeedsSystem>()?.Frighten(world, who, stress) == true;

    /// <summary>
    /// Writes to the game's log.
    /// </summary>
    internal static Action<string>? Log { get; set; }

    /// <summary>
    /// The name another mod gave the character, or null.
    /// </summary>
    internal static Mind.Kind? Named(World world, CharacterId id)
    {
        foreach (var (mod, namer) in Namers)
        {
            try
            {
                if (namer(world, id) is { Key.Length: > 0, Name.Length: > 0 } one) return new Mind.Kind($"{Mind.Kind.One}{mod}:{one.Key}", one.Name);
            }
            catch (Exception e)
            {
                Log?.Invoke($"{mod} failed to name a foe and is not asked again: {e}");
                Namers.Remove(mod);
                return Named(world, id);
            }
        }

        return null;
    }

    /// <summary>
    /// Tells whoever listens. What goes wrong in another mod stays there: an error here would stop everyone's needs.
    /// </summary>
    internal static void Tell(World world, CharacterId who, string what, string about = "")
    {
        if (Happened is not { } listeners) return;

        foreach (var listener in listeners.GetInvocationList().Cast<Action<World, CharacterId, string, string>>())
        {
            try
            {
                listener(world, who, what, about);
            }
            catch (Exception e)
            {
                Log?.Invoke($"{listener.Method.DeclaringType?.Assembly.GetName().Name} failed on \"{what}\" and is told nothing more: {e}");
                Happened -= listener;
            }
        }
    }
}
