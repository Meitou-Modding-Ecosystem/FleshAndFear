using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace FleshAndFear.Water;

/// <summary>
/// The buildings clean water comes from: every building whose work makes water (wells, rain collectors), of towns and the players' own bases.
/// </summary>
public sealed class Wells(PopulationData data)
{
    /// <summary>
    /// How near a well someone has to stand to drink from it.
    /// </summary>
    public const float Reach = 60;

    /// <summary>
    /// How far a town's buildings lie from its middle.
    /// </summary>
    const float TownReach = 6000;

    /// <summary>
    /// Whether each building record asked about so far makes water.
    /// </summary>
    readonly Dictionary<string, bool> _known = [];

    /// <summary>
    /// Whether a well stands within reach of <paramref name="at"/>.
    /// </summary>
    public bool Near(World world, Vector3 at) => Nearest(world, at, Reach) is not null;

    /// <summary>
    /// The nearest well within <paramref name="reach"/> of <paramref name="at"/>.
    /// </summary>
    public Vector3? Nearest(World world, Vector3 at, float reach)
    {
        Vector3? nearest = null;
        foreach (var site in world.Buildings.All)
            if (site is { Complete: true, Destroyed: false, Ruined: false } && Close(site.Position, at, reach) && MakesWater(site.Record)) Take(site.Position);

        foreach (var town in data.Sites)
        {
            if (!Close(town.Position, at, TownReach)) continue;
            foreach (var building in town.Buildings)
                if (Close(building.Position, at, reach) && MakesWater(building.BuildingId)) Take(building.Position);
        }

        return nearest;

        void Take(Vector3 well)
        {
            if (nearest is not { } best || Vector3.Distance(well, at) < Vector3.Distance(best, at)) nearest = well;
        }
    }

    /// <summary>
    /// Whether the BUILDING <paramref name="record"/>'s functionality produces the game's Water.
    /// </summary>
    public bool MakesWater(string record)
    {
        if (_known.TryGetValue(record, out bool makes)) return makes;

        makes = data.Db.Find(record)?.GetReferences("functionality")
            .Any(f => data.Db.Find(f.TargetStringId)?.GetReferences("produces").Any(p => p.TargetStringId == WaterItems.Barrel) == true) == true;
        return _known[record] = makes;
    }

    static bool Close(Vector3 a, Vector3 b, float reach) => Vector2.DistanceSquared(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) <= reach * reach;
}
