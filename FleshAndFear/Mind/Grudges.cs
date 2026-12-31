using System.Text;
using Meitou.Simulation;

namespace FleshAndFear.Mind;

/// <summary>
/// What an NPC keeps of a deed it saw: who did it is the key (<see cref="Grudges"/>). <see cref="Killed"/>: a killing, else a beating.
/// </summary>
public sealed class Grudge
{
    public bool Killed;

    /// <summary>
    /// The witness's temper that day.
    /// </summary>
    public Temper Temper;

    /// <summary>
    /// Game hours until it is forgotten.
    /// </summary>
    public float Hours;

    /// <summary>
    /// Game hours until the witness minds meeting the culprit again.
    /// </summary>
    public float Quiet;
}

/// <summary>
/// Every <see cref="Grudge"/> by the witness's and the culprit's lasting ids, in that order so saves and the state hash come out the same everywhere.
/// </summary>
public sealed class Grudges
{
    /// <summary>
    /// The save layout's version.
    /// </summary>
    public const int SaveVersion = 1;

    /// <summary>
    /// The most kept; past it the one nearest to being forgotten goes.
    /// </summary>
    public const int Most = 400;

    readonly SortedDictionary<(ulong Witness, ulong Culprit), Grudge> _all = [];

    public int Count => _all.Count;

    public IEnumerable<KeyValuePair<(ulong Witness, ulong Culprit), Grudge>> All => _all;

    public Grudge? Find(LastingId witness, LastingId culprit) => _all.GetValueOrDefault((witness.Value, culprit.Value));

    /// <summary>
    /// The witness saw the culprit do it: a new grudge, or the old one kept longer and never made lighter.
    /// </summary>
    public void Add(LastingId witness, LastingId culprit, bool killed, Temper temper, float hours, float quiet)
    {
        if (Find(witness, culprit) is not { } grudge)
        {
            if (_all.Count >= Most) _all.Remove(_all.MinBy(g => g.Value.Hours).Key);
            _all[(witness.Value, culprit.Value)] = grudge = new Grudge { Temper = temper };
        }

        grudge.Killed |= killed;
        grudge.Hours = MathF.Max(grudge.Hours, hours);
        grudge.Quiet = quiet;
    }

    /// <summary>
    /// The dead remember nothing.
    /// </summary>
    public void Forget(LastingId witness)
    {
        foreach (var key in _all.Keys.Where(k => k.Witness == witness.Value).ToList()) _all.Remove(key);
    }

    /// <summary>
    /// Lets <paramref name="hours"/> pass and forgets what is over.
    /// </summary>
    public void Pass(float hours)
    {
        List<(ulong, ulong)>? over = null;
        foreach (var (key, grudge) in _all)
        {
            grudge.Quiet = MathF.Max(grudge.Quiet - hours, 0);
            if ((grudge.Hours -= hours) <= 0) (over ??= []).Add(key);
        }

        foreach (var key in over ?? []) _all.Remove(key);
    }

    /// <summary>
    /// Forgets the grudges of and against people gone for good.
    /// </summary>
    public void Keep(HashSet<LastingId> kept)
    {
        foreach (var key in _all.Keys.Where(k => !kept.Contains(new LastingId(k.Witness)) || !kept.Contains(new LastingId(k.Culprit))).ToList())
            _all.Remove(key);
    }

    public void Write(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveVersion);
        w.Write(_all.Count);
        foreach (var ((witness, culprit), grudge) in _all)
        {
            w.Write(witness);
            w.Write(culprit);
            w.Write(grudge.Killed);
            w.Write(grudge.Temper.Bold);
            w.Write(grudge.Temper.Warm);
            w.Write(grudge.Hours);
            w.Write(grudge.Quiet);
        }
    }

    /// <summary>
    /// Replaces the grudges with written ones; a layout newer than this build knows leaves none.
    /// </summary>
    public void Read(Stream stream)
    {
        _all.Clear();
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (r.ReadInt32() != SaveVersion) return;

        for (int k = r.ReadInt32(); k > 0; k--)
        {
            _all[(r.ReadUInt64(), r.ReadUInt64())] = new Grudge
            {
                Killed = r.ReadBoolean(),
                Temper = new Temper(r.ReadInt32(), r.ReadInt32()),
                Hours = r.ReadSingle(),
                Quiet = r.ReadSingle(),
            };
        }
    }

    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_all.Count);
        foreach (var ((witness, culprit), grudge) in _all)
        {
            hasher.Add(witness);
            hasher.Add(culprit);
            hasher.Add(grudge.Killed);
            hasher.Add(grudge.Temper.Bold);
            hasher.Add(grudge.Temper.Warm);
            hasher.Add(grudge.Hours);
            hasher.Add(grudge.Quiet);
        }
    }
}
