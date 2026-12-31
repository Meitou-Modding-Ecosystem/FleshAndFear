using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Modding;
using Meitou.Simulation;

namespace FleshAndFear.Show;

/// <summary>
/// Darkens what covers a dead limb (items/shaders/frost.glsl); a frozen one only has its icon (<see cref="Gauge"/>). It reads the
/// view the gauges read, so a joined player sees it too. Display only.
/// </summary>
public sealed class FrostLook(CharacterSurface surface)
{
    /// <summary>
    /// The parts of a look that cover the limbs.
    /// </summary>
    static readonly AttachSlot[] Parts = [AttachSlot.Body, AttachSlot.Legs, AttachSlot.Shirt, AttachSlot.Boots, AttachSlot.Gloves];

    /// <summary>
    /// The seconds a limb takes from bare to covered when its state jumps; the ice itself grows over hours.
    /// </summary>
    const float CoverSeconds = 4;

    /// <summary>
    /// What each character shows now, a number a limb (<see cref="Weather.Frost.Cover"/>).
    /// </summary>
    readonly Dictionary<CharacterId, Vector4> _shown = [];

    int _world = -1;

    /// <summary>
    /// Draws the frost of every person, when the game can (<see cref="ModContext.CharacterSurface"/>).
    /// </summary>
    public static void Add(ModContext context)
    {
        if (context.CharacterSurface is not { } surface) return;

        surface.Mark(ask => ask.Part.Slot is not { } slot || Parts.Contains(slot));
        context.AddFrame(new FrostLook(surface).Frame);
    }

    static Vector4 Dead(Vector4 cover) => Vector4.Min(cover, Vector4.Zero);

    void Frame(ModFrame frame)
    {
        if (_world != frame.WorldNumber) _shown.Clear();
        _world = frame.WorldNumber;
        if (frame.Snapshot.Extra<NeedsView>() is not { } view) return;

        foreach (var (who, reading) in view.Readings)
            if (Dead(reading.Cover) != default) _shown.TryAdd(who, default);

        float step = (float)frame.Seconds / CoverSeconds;
        foreach (var (who, now) in _shown.ToArray())
        {
            var target = view.Readings.TryGetValue(who, out var reading) ? Dead(reading.Cover) : default;
            var next = now + Vector4.Clamp(target - now, new Vector4(-step), new Vector4(step));
            if (next == target && target == default) _shown.Remove(who);
            else _shown[who] = next;
            if (next != now)
                foreach (var part in Parts) surface.SetValue(who, part, next);
        }
    }
}
