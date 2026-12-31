using FleshAndFear.Mind;
using FleshAndFear.Needs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace FleshAndFear.Weather;

/// <summary>
/// Limbs lost to the cold (docs/flesh-and-fear.md "Frozen limbs"): hours of great cold can freeze an arm or a leg through. Once the body warms up the
/// limb comes back or is dead. A dead one never heals and poisons the blood until someone cuts it off (<see cref="AmputateCommand"/>).
/// Limbs go by the game's slots: left arm, right arm, left leg, right leg.
/// </summary>
public static class Frost
{
    /// <summary>
    /// How many limbs a body has.
    /// </summary>
    public const int Limbs = 4;

    /// <summary>
    /// The body's cold from which a bare limb can freeze through, long before the body itself gives in; the chance of it an hour there, and at
    /// <see cref="Rates.Extreme"/>. Clothes halve it.
    /// </summary>
    public const float FreezesAt = -75, FreezeChance = 0.01f, FreezeChanceAtWorst = 0.08f;

    /// <summary>
    /// The temperature from which a frozen limb thaws.
    /// </summary>
    public const float ThawsAt = -40;

    /// <summary>
    /// The chance that a limb thawed at once is dead, what each hour frozen adds, and the most it gets to.
    /// </summary>
    public const float DeadAtOnce = 0.25f, DeadAnHour = 0.1f, DeadAtMost = 0.9f;

    /// <summary>
    /// The hours after which a dead limb poisons the blood, and those after which that kills.
    /// </summary>
    public const float PoisonsAfter = 12, KillsAfter = 72;

    /// <summary>
    /// The names of the limbs by slot.
    /// </summary>
    public static readonly string[] Names = ["left arm", "right arm", "left leg", "right leg"];

    /// <summary>
    /// The chance that a limb frozen for <paramref name="hours"/> is dead when it thaws.
    /// </summary>
    public static float DeathChance(float hours) => MathF.Min(DeadAtOnce + DeadAnHour * hours, DeadAtMost);

    /// <summary>
    /// The chance an hour that a bare limb of someone at <paramref name="heat"/> freezes.
    /// </summary>
    public static float FreezeChanceAt(float heat) => heat > FreezesAt ? 0
        : float.Lerp(FreezeChance, FreezeChanceAtWorst, MathF.Min((FreezesAt - heat) / (Rates.Extreme + FreezesAt), 1));

    /// <summary>
    /// The cold from which hands and feet go numb, before anything freezes; and the hours the cold and the rot take to have the whole limb.
    /// </summary>
    const float FrostsAt = -60, IceGrows = 3, RotGrows = PoisonsAfter;

    /// <summary>
    /// How much of a limb its icon warns of before it freezes (<see cref="Show.Gauge"/>), and how much a frozen or dead one starts with.
    /// </summary>
    const float Hint = 0.24f, Start = 0.3f;

    /// <summary>
    /// How far the cold has a limb: up to 1 numb and frozen, less as the body warms up; down to -1 dead.
    /// </summary>
    public static float Cover(Person person, int limb)
    {
        if (person.Dead[limb] > 0) return -Grown(person.Dead[limb] / RotGrows);
        if (person.Frozen[limb] > 0) return Grown(person.Frozen[limb] / IceGrows) * Math.Clamp((ThawsAt - person.Heat) / 30, 0.1f, 1);
        return Hint * Math.Clamp((FrostsAt - person.Heat) / (Rates.Extreme + FrostsAt), 0, 1);
    }

    static float Grown(float part) => Start + (1 - Start) * MathF.Min(part, 1);

    /// <summary>
    /// Freezes, thaws and rots the limbs over <paramref name="hours"/>; what someone would say of it, or null.
    /// </summary>
    public static Voice.Topic? Update(World world, ulong who, Person person, MedicalState medical, float covered, float hours)
    {
        Voice.Topic? news = null;
        for (int limb = 0; limb < Limbs; limb++)
        {
            if (medical.LimbPart(limb) is not { Limb: LimbState.Original } part)
            {
                person.Frozen[limb] = person.Dead[limb] = 0;
                continue;
            }

            float roll = Rng.Float(Rng.Hash(world.Seed, who ^ (ulong)(limb + 1) << 56, RngPurpose.Body, (ulong)world.Tick));
            if (person.Dead[limb] > 0) person.Dead[limb] += hours;
            else if (person.Frozen[limb] > 0 && person.Heat > ThawsAt)
            {
                bool dead = roll < DeathChance(person.Frozen[limb]);
                (person.Frozen[limb], person.Dead[limb]) = (0, dead ? hours : 0);
                news = dead ? Voice.Topic.LimbDead : news is Voice.Topic.LimbDead ? news : Voice.Topic.LimbSaved;
            }
            else if (person.Frozen[limb] > 0) person.Frozen[limb] += hours;
            else if (roll < FreezeChanceAt(person.Heat) * (1 - covered / 2) * hours)
            {
                person.Frozen[limb] = hours;
                news ??= limb < 2 ? Voice.Topic.ArmFrozen : Voice.Topic.LegFrozen;
            }

            if (person.Frozen[limb] > 0 || person.Dead[limb] > 0) Numb(part, limb < 2 ? ArmFlesh : 0);
        }

        return news;
    }

    /// <summary>
    /// What the game tells the player of <paramref name="name"/> when the limbs frozen or dead (<see cref="Mask"/>) went from what they were to what they are.
    /// </summary>
    public static IEnumerable<string> Notices(string name, byte frozenBefore, byte frozen, byte deadBefore, byte dead)
    {
        byte freezes = (byte)(frozen & ~frozenBefore), dies = (byte)(dead & ~deadBefore);
        if (freezes != 0) yield return $"{name}: {string.Join(", ", Named(freezes))} frozen. Get warm soon to save it.";
        if (dies != 0) yield return $"{name}: {string.Join(", ", Named(dies))} dead. Amputate before it poisons the blood.";
    }

    /// <summary>
    /// Gives the person sound limbs: the settings turned the danger off.
    /// </summary>
    public static void Clear(Person person)
    {
        Array.Clear(person.Frozen);
        Array.Clear(person.Dead);
    }

    /// <summary>
    /// The flesh of a numb arm: the game lets an arm hang below 0, but makes a leg limp at 0 already.
    /// </summary>
    const float ArmFlesh = -5;

    /// <summary>
    /// Keeps a frozen or dead limb useless. What it loses counts as bandaged, so nobody wastes kits on it.
    /// </summary>
    static void Numb(HealthPart part, float flesh)
    {
        if (part.Flesh <= flesh) return;

        part.Bandage += part.Flesh - flesh;
        part.Flesh = flesh;
    }

    /// <summary>
    /// The longest a limb of the person has been dead, in hours.
    /// </summary>
    public static float Rot(Person person) => person.Dead.Max();

    /// <summary>
    /// The limbs with hours in <paramref name="hours"/>, one bit each.
    /// </summary>
    public static byte Mask(float[] hours)
    {
        int mask = 0;
        for (int limb = 0; limb < Limbs; limb++)
            if (hours[limb] > 0) mask |= 1 << limb;
        return (byte)mask;
    }

    /// <summary>
    /// The names of the limbs in <paramref name="mask"/>.
    /// </summary>
    public static IEnumerable<string> Named(byte mask) => Enumerable.Range(0, Limbs).Where(k => (mask & 1 << k) != 0).Select(k => Names[k]);
}
