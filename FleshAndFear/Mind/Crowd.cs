using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Simulation;

namespace FleshAndFear.Mind;

/// <summary>
/// How many of the mod's lines one area hears: a hundred people who see the same thing do not all say so. One for each world, shared by every
/// <see cref="Voice"/>. Display only: nothing here enters a save or the state hash.
/// </summary>
public sealed class Crowd
{
    /// <summary>
    /// How much a line needs to be heard.
    /// </summary>
    public enum Weight
    {
        /// <summary>
        /// Small talk: the first to go.
        /// </summary>
        Small,

        /// <summary>
        /// A person breaks, chokes, beats a fear: room is kept for these.
        /// </summary>
        Urgent,

        /// <summary>
        /// The answer to something the player asked of this one person: always heard.
        /// </summary>
        Answer,
    }

    /// <summary>
    /// How far a line counts, and a fight.
    /// </summary>
    public const float Range = 800;

    /// <summary>
    /// The ticks in which lines count together, and in which the same thing is not said again.
    /// </summary>
    public const int Together = 300, Again = 900;

    /// <summary>
    /// The most lines in an area within <see cref="Together"/> for small talk to be said, and for urgent lines; near a fight; and the most times
    /// small talk about the same thing is said within <see cref="Again"/>, and near a fight.
    /// </summary>
    public const int Small = 2, Urgent = 4, SmallInFight = 1, UrgentInFight = 2, Same = 2, SameInFight = 1;

    static readonly ConditionalWeakTable<World, Crowd> Worlds = [];

    readonly List<(long Tick, Vector3 At, object About)> _said = [];

    readonly List<(long Tick, Vector3 At, string Text)> _words = [];

    /// <summary>
    /// The one of <paramref name="world"/>.
    /// </summary>
    public static Crowd Of(World world) => Worlds.GetValue(world, _ => new Crowd());

    /// <summary>
    /// Whether the area of the character in <paramref name="slot"/> has room for a line about <paramref name="about"/>; the line counts if so.
    /// </summary>
    public bool Hears(World world, int slot, object about, Weight weight)
    {
        long now = world.Tick;
        var at = world.Characters.Next[slot].Position;
        _said.RemoveAll(line => now - line.Tick >= Again || line.Tick > now);
        if (weight != Weight.Answer && !HasRoom(world, at, about, weight == Weight.Small)) return false;

        _said.Add((now, at, about));
        return true;
    }

    /// <summary>
    /// The first of <paramref name="texts"/>, from <paramref name="from"/> on, that nobody within <see cref="Range"/> of <paramref name="slot"/> said
    /// within <see cref="Again"/>: two people do not say the same words at once. The one at <paramref name="from"/> when all were said.
    /// </summary>
    public string Fresh(World world, int slot, IReadOnlyList<string> texts, int from)
    {
        var at = world.Characters.Next[slot].Position;
        _words.RemoveAll(said => world.Tick - said.Tick >= Again || said.Tick > world.Tick);
        string text = Enumerable.Range(from, texts.Count).Select(k => texts[k % texts.Count])
            .FirstOrDefault(t => !_words.Any(said => said.Text == t && Vector3.DistanceSquared(said.At, at) <= Range * Range)) ?? texts[from];
        _words.Add((world.Tick, at, text));
        return text;
    }

    bool HasRoom(World world, Vector3 at, object about, bool small)
    {
        int lines = 0, same = 0;
        foreach (var line in _said)
        {
            if (Vector3.DistanceSquared(line.At, at) > Range * Range) continue;
            if (world.Tick - line.Tick < Together) lines++;
            if (line.About == about) same++;
        }

        if (lines >= (small ? Small : Urgent) || (small && same >= Same)) return false;
        // Only looks for a fight where it matters.
        if (lines < (small ? SmallInFight : UrgentInFight) && (!small || same < SameInFight)) return true;
        return !Fighting(world, at);
    }

    static bool Fighting(World world, Vector3 at)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.Next.Length; slot++)
        {
            ref readonly var hot = ref table.Next[slot];
            if (hot.Alive && !hot.Dormant && Vector3.DistanceSquared(hot.Position, at) <= Range * Range && table.Cold(slot) is { InCombat: true }) return true;
        }

        return false;
    }
}
