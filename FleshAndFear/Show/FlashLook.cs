using FleshAndFear.Weather;
using Meitou.Modding;

namespace FleshAndFear.Show;

/// <summary>
/// Draws the flashes of burning gas (<see cref="Flashes"/>) with the game's own explosion.
/// </summary>
public sealed class FlashLook(ModContext context)
{
    /// <summary>
    /// The game's particle system, and the seconds it emits.
    /// </summary>
    const string Explosion = "kenshi_explosion1";

    /// <inheritdoc cref="Explosion"/>
    const float Seconds = 0.6f;

    /// <summary>
    /// How many times larger than the game's it is drawn, to reach as far as it burns.
    /// </summary>
    const float Size = 3;

    HashSet<Flash> _seen = [];

    /// <summary>
    /// Draws the flashes of <paramref name="view"/> not drawn yet.
    /// </summary>
    public void Show(NeedsView? view)
    {
        if (view is null || view.Flashes.Count == 0 && _seen.Count == 0) return;

        foreach (var flash in New(view.Flashes))
            if (context.HasEffect(Explosion)) context.PlayEffect(Explosion, EffectAnchor.At(flash.At).Sized(Size), Seconds);
    }

    /// <summary>
    /// Those of <paramref name="flashes"/> not among the last ones given.
    /// </summary>
    public IReadOnlyList<Flash> New(IReadOnlyList<Flash> flashes)
    {
        Flash[] fresh = [.. flashes.Where(f => !_seen.Contains(f))];
        _seen = [.. flashes];
        return fresh;
    }
}
