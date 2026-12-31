using System.Reflection;
using Meitou.Simulation;

namespace FleshAndFear.Mind;

/// <summary>
/// What an NPC is like, -100 to 100 each: how bold, and how much it cares for others.
/// </summary>
public readonly record struct Temper(int Bold, int Warm)
{
    /// <summary>
    /// The temper of <paramref name="cold"/>: Living Voices' personality when that mod is loaded, else one that is always the same for the same
    /// lasting id. Serial phases only: Living Voices makes the personality of someone who has not spoken yet.
    /// </summary>
    public static Temper Of(World world, CharacterCold cold) =>
        LivingVoices.Read(world, cold) is { } theirs ? theirs : Own(cold.LastingId);

    /// <summary>
    /// The mod's own temper of <paramref name="id"/>; most people are near the middle.
    /// </summary>
    public static Temper Own(LastingId id)
    {
        ulong roll = Rng.Mix(id.Value ^ 0xF1E5_4FEAUL);
        return new Temper(Axis(roll), Axis(Rng.Mix(roll)));
    }

    static int Axis(ulong roll) => Rng.Int(roll, 101) + Rng.Int(Rng.Mix(roll ^ 1), 101) - 100;

    /// <summary>
    /// Living Voices (mod id <c>living_voices</c>), called by reflection so neither mod needs the other. <c>EnsurePersonality</c> (0.10.9) gives
    /// everyone's; before it the public API only knew people who had spoken, and the others go through the internal <c>EnsureProfile</c>. Whatever
    /// of this is missing or fails leaves the mod's own temper.
    /// </summary>
    static class LivingVoices
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static readonly Type? Api = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "LivingVoices")?.GetType("LivingVoices.LivingVoicesApi");

        static readonly MethodInfo? Ensure = Api?.GetMethod("EnsurePersonality", Any, [typeof(World), typeof(ulong)]);

        static readonly MethodInfo? Get = Api?.GetMethod("GetPersonality", Any, [typeof(World), typeof(ulong)]);

        static readonly MethodInfo? SystemOf = Api?.GetMethod("SystemOf", Any, [typeof(World)]);

        public static Temper? Read(World world, CharacterCold cold)
        {
            if (Ensure is null && Get is null) return null;

            try
            {
                ulong id = cold.LastingId.Value;
                var profile = Ensure is not null ? Ensure.Invoke(null, [world, id]) : Get!.Invoke(null, [world, id]) ?? Make(world, id, cold);
                return Axis(profile, "Boldness") is { } bold && Axis(profile, "Warmth") is { } warm ? new Temper(bold, warm) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static object? Make(World world, ulong id, CharacterCold cold) => SystemOf?.Invoke(null, [world]) is { } system
            ? system.GetType().GetMethod("EnsureProfile", Any, [typeof(World), typeof(ulong), typeof(CharacterCold)])?.Invoke(system, [world, id, cold])
            : null;

        static int? Axis(object? profile, string name) => profile?.GetType().GetProperty(name)?.GetValue(profile) as int?;
    }
}
