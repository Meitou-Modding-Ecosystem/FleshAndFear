using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Player;

namespace FleshAndFear.Weather;

/// <summary>
/// Lighting a fire (docs/flesh-and-fear.md "Life in the cold"). The game's campfire burns the moment it is placed; here whoever places it lights it
/// first, as the building work of any other site. Out in rain and wind they undo the work of whoever does not know how. A fire that burns stays the
/// game's own. <paramref name="lit"/> hears where one caught, and tells whether gas went up with it (<see cref="Flashes"/>).
/// </summary>
public sealed class Kindling(PeopleBook book, Voice voice, Func<BuildSite, bool> isFire, Func<World, int, Surroundings> feel,
    Func<World, System.Numerics.Vector3, bool>? lit = null)
{
    /// <summary>
    /// How far from the middle of a fire someone building it stands at most.
    /// </summary>
    const float Beside = 100;

    /// <summary>
    /// How foul the weather has to be to be worth a word when the fire burns.
    /// </summary>
    const float Foul = 0.3f;

    /// <summary>
    /// The one thing a fire is built of, already there: no item of the game, so taking the fire down gives none back.
    /// </summary>
    const string Tinder = "Tinder";

    /// <summary>
    /// The share of the work to light a fire that someone without Engineering does in a second.
    /// </summary>
    const float Pace = 0.05f;

    /// <summary>
    /// The Engineering work done in a second without the skill (the game's own number).
    /// </summary>
    const float Unskilled = 0.3f;

    /// <summary>
    /// The sites known at the last tick, or null before the first: those burn already.
    /// </summary>
    HashSet<string>? _known;

    /// <summary>
    /// How far each fire not yet lit was at the last tick, and who last worked on it in foul weather. Not saved: a world just loaded starts from
    /// what it finds.
    /// </summary>
    readonly SortedDictionary<string, (float Progress, CharacterId By)> _fires = new(StringComparer.Ordinal);

    /// <summary>
    /// How foul the weather around someone is for a fire: 0 fair or under a roof, 1 a storm.
    /// </summary>
    public static float FoulnessOf(in Surroundings around) => Math.Clamp(0.7f * around.Rain + 0.5f * around.Wind, 0, 1);

    /// <summary>
    /// The share of its work that lasts of someone with <paramref name="hands"/> (<see cref="ColdLife.Hands"/>).
    /// </summary>
    public static float Lasts(float foul, float hands) => Math.Clamp(1 - 2 * foul * (1 - hands), 0, 1);

    /// <summary>
    /// Forgets every site: another world was loaded.
    /// </summary>
    public void Clear()
    {
        _known = null;
        _fires.Clear();
    }

    /// <summary>
    /// Puts out the fires placed since the last tick, for whoever is selected then to light: the game gives that order itself for
    /// every site that needs work, and tells no mod of one placed while paused.
    /// </summary>
    void Lay(World world)
    {
        bool first = _known is null;
        if (!first && _known!.Count == world.Buildings.Count) return;

        var before = _known ?? [];
        _known = [.. world.Buildings.All.Select(site => site.Id)];
        BuildSite? laid = null;
        foreach (var site in world.Buildings.All)
        {
            // One saved before it burned has lost its tinder: the game knows it as built of nothing.
            if (site.Target > 0 || site.Destroyed || (first ? site.Complete : before.Contains(site.Id)) || !world.Players.Factions.Any(f => f.Index == site.Owner)
                || !isFire(site)) continue;

            site.Materials = [new MaterialSlot(Tinder, 1) { Delivered = 1 }];
            (site.Target, site.Rate, site.Progress, site.Complete) = (1, Pace / Unskilled, 0, false);
            if (!first) laid = site;
        }

        if (laid is not null && SelectedBy(world, laid) is { } seat)
            world.Defer(new BuildOrder([.. seat.Selection], laid.Id) { Tick = world.Tick + 1, Seat = seat.Id });
    }

    /// <summary>
    /// The player of the fire's owners whose selected people are nearest to it, as whoever placed it: null when nobody has any selected.
    /// </summary>
    static PlayerSeat? SelectedBy(World world, BuildSite site)
    {
        PlayerSeat? best = null;
        float nearest = float.MaxValue;
        foreach (var seat in world.Players.Seats)
        {
            if (seat.Faction.Index != site.Owner) continue;
            foreach (var id in seat.Selection)
            {
                if (!world.Characters.TryResolveNext(id, out int slot)) continue;
                float away = System.Numerics.Vector3.Distance(world.Characters.Next[slot].Position, site.Position);
                if (away < nearest) (best, nearest) = (seat, away);
            }
        }

        return best;
    }

    /// <summary>
    /// Undoes what the weather undoes of this tick's work.
    /// </summary>
    public void Update(World world)
    {
        Lay(world);
        if (!world.Buildings.AnyIncomplete && _fires.Count == 0) return;

        foreach (var site in world.Buildings.All)
        {
            if (site.Complete)
            {
                if (!_fires.Remove(site.Id, out var kept)) continue;

                // It burns: from here on it is the game's own again, built of nothing.
                if (site.Materials is [{ Item: Tinder }]) (site.Materials, site.Target, site.Progress) = ([], 0, 0);
                if (lit?.Invoke(world, site.Position) == true) continue;
                if (world.Characters.TryResolveNext(kept.By, out int by)) voice.Say(world, by, Voice.Topic.FireLit);
                continue;
            }

            if (!isFire(site)) continue;
            if (!_fires.TryGetValue(site.Id, out var before) || site.Progress <= before.Progress)
            {
                _fires[site.Id] = (site.Progress, before.By);
                continue;
            }

            var who = CharacterId.None;
            if (Best(world, site, out int slot) is { } hands)
            {
                float foul = FoulnessOf(feel(world, slot)), lasts = Lasts(foul, hands);
                site.Progress = before.Progress + (site.Progress - before.Progress) * lasts;
                if (foul >= Foul) who = world.Characters.IdOf(slot);
                // Told before it catches: whoever goes on knows what comes.
                if (Hazards.At(world, site.Position, Meitou.Data.World.WeatherAffecting.Gas) >= 1) voice.Say(world, slot, Voice.Topic.SmellsGas);
                else if (lasts == 0) voice.Say(world, slot, Voice.Topic.FireFails);
            }

            _fires[site.Id] = (site.Progress, who);
        }

        if (_fires.Count > 0)
            foreach (string gone in _fires.Keys.Where(id => world.Buildings.Find(id) is null).ToArray()) _fires.Remove(gone);
    }

    /// <summary>
    /// The best hands at work on the fire now, or null when no one with needs is: a fire of others is not judged.
    /// </summary>
    float? Best(World world, BuildSite site, out int slot)
    {
        var table = world.Characters;
        float? best = null;
        slot = -1;
        for (int k = 0; k < table.Next.Length; k++)
        {
            ref readonly var hot = ref table.Next[k];
            if (!hot.Alive || table.Cold(k) is not { } cold || cold.BuildWorkTick < 0 || cold.BuildWorkTick < world.Tick - 1) continue;
            if (System.Numerics.Vector3.Distance(hot.Position, site.Position) > Beside || !NeedsSystem.HasNeeds(cold)) continue;
            if (book.Find(cold.LastingId) is not { } person || ColdLife.Hands(person) is var hands && best >= hands) continue;

            (best, slot) = (hands, k);
        }

        return best;
    }
}
