using FleshAndFear.Needs;
using FleshAndFear.Weather;

namespace FleshAndFear.Strain;

/// <summary>
/// What someone in danger has left to give: breath for the living, for a machine how far it is from too hot. Saved and hashed by lasting id.
/// </summary>
public sealed class Effort
{
    /// <summary>
    /// What is left, 100 to 0.
    /// </summary>
    public float Left { get; set; } = 100;

    /// <summary>
    /// The seconds of the first sprint left, those fear must be paid for afterwards, and those since the last effort.
    /// </summary>
    public float Sprint { get; set; }

    /// <inheritdoc cref="Sprint"/>
    public float Debt { get; set; }

    /// <inheritdoc cref="Sprint"/>
    public float Still { get; set; }

    /// <summary>
    /// The seconds until the danger is over (0: none), and those a machine ran on while too hot.
    /// </summary>
    public float Danger { get; set; }

    /// <inheritdoc cref="Danger"/>
    public float Over { get; set; }

    /// <summary>
    /// Whether it lies shut down by its heat.
    /// </summary>
    public bool Shut { get; set; }

    /// <summary>
    /// The tiers put on last, and whether the first sprint was: a change must reach the legs (<see cref="StrainSystem"/>).
    /// </summary>
    public int Tier { get; set; }

    /// <inheritdoc cref="Tier"/>
    public bool Rushing { get; set; }

    /// <summary>
    /// The ticks until the new speed is handed to the legs; 0: nothing to hand.
    /// </summary>
    public int Due { get; set; }

    /// <summary>
    /// Whether the last update cost something; found again at each, so not saved.
    /// </summary>
    public bool Spending { get; private set; }

    /// <summary>
    /// Gives back or takes <paramref name="points"/>, within 0 and 100.
    /// </summary>
    public void Move(float points)
    {
        Spending = points < 0;
        Left = Math.Clamp(Left + points, 0, 100);
    }

    /// <summary>
    /// Whether there is nothing to keep.
    /// </summary>
    public bool Rested => Left >= 100 && Danger <= 0 && Tier == 0 && !Rushing && Due == 0 && !Shut;

    /// <summary>
    /// All of it, as saved and hashed.
    /// </summary>
    public float[] All
    {
        get => [Left, Sprint, Debt, Still, Danger, Over, Tier, Rushing ? 1 : 0, Due, Shut ? 1 : 0];
        set => (Left, Sprint, Debt, Still, Danger, Over, Tier, Rushing, Due, Shut) =
            (value[0], value[1], value[2], value[3], value[4], value[5], (int)value[6], value[7] > 0, (int)value[8], value[9] > 0);
    }

    /// <summary>
    /// How many numbers <see cref="All"/> has.
    /// </summary>
    public const int Count = 10;
}

/// <summary>
/// The rules of effort (docs/flesh-and-fear.md "Breath"): only danger costs any, so a quiet road is free.
/// </summary>
public static class Exhaustion
{
    /// <summary>
    /// The seconds a person without training runs for its life, what each point of athletics adds, and what a machine runs before it is too hot.
    /// </summary>
    public const float Untrained = 20, PerAthletics = 0.4f, Machine = 75;

    /// <summary>
    /// The seconds to get all of it back: a person standing, a person walking, a machine.
    /// </summary>
    public const float Rest = 30, Walk = 60, Cooling = 180;

    /// <summary>
    /// The seconds without effort before the breath comes back.
    /// </summary>
    public const float Pause = 3;

    /// <summary>
    /// The seconds fear carries someone for free, those it is paid for afterwards, and how much dearer they are.
    /// </summary>
    public const float FearSprint = 6, FearDebt = 20, DebtCost = 1.5f;

    /// <summary>
    /// The stress from which fear carries someone.
    /// </summary>
    public const float FearFrom = 70;

    /// <summary>
    /// The seconds danger lasts after the last sign of it.
    /// </summary>
    public const float Lingers = 5;

    /// <summary>
    /// The seconds a machine runs on while too hot before it shuts down, how long for, and what it wakes with.
    /// </summary>
    public const float ShutsAfter = 10, ShutFor = 8, WakesWith = 40;

    /// <summary>
    /// What is left when it starts to show, and in how many tiers.
    /// </summary>
    public const float ShowsFrom = 50;

    /// <inheritdoc cref="ShowsFrom"/>
    public const int Tiers = 5;

    /// <summary>
    /// How spent someone is: 0 up to <see cref="ShowsFrom"/>, then a tier each tenth, <see cref="Tiers"/> at nothing left.
    /// </summary>
    public static int Tier(float left) => left >= ShowsFrom ? 0 : (int)MathF.Ceiling((ShowsFrom - left) / ShowsFrom * Tiers);

    /// <summary>
    /// Danger is near: a new one gives the race's first sprint, or the one of fear, to be paid for.
    /// </summary>
    public static void Alarm(Effort effort, Build build, bool afraid)
    {
        if (effort.Danger <= 0)
        {
            bool fear = afraid && !build.Machine;
            effort.Sprint = MathF.Max(build.Sprint, fear ? FearSprint : 0);
            effort.Debt = fear ? FearDebt : 0;
        }

        effort.Danger = Lingers;
    }

    /// <summary>
    /// Passes <paramref name="seconds"/>, running or not. <paramref name="lasts"/> is how long this body runs now, <paramref name="cooling"/> how much
    /// faster than usual a machine cools; true when a machine shuts down.
    /// </summary>
    public static bool Pass(Effort effort, Build build, float seconds, bool running, bool moving, float lasts, float cooling = 1)
    {
        bool danger = effort.Danger > 0;
        effort.Danger = MathF.Max(effort.Danger - seconds, 0);
        if (!danger) (effort.Sprint, effort.Debt) = (0, 0);

        if (!danger || !running)
        {
            effort.Over = 0;
            effort.Still += seconds;
            // A quiet run is no rest, but costs nothing.
            effort.Move(seconds * (build.Machine ? 100 / Cooling * cooling * (running ? 0.5f : 1)
                : effort.Still <= Pause ? 0 : 100 / (running ? 2 * Walk : moving ? Walk : Rest)));
            return false;
        }

        effort.Still = 0;
        if (effort.Sprint > 0)
        {
            effort.Sprint = MathF.Max(effort.Sprint - seconds, 0);
            return false;
        }

        effort.Move(-100 / lasts * (effort.Debt > 0 ? DebtCost : 1) * seconds);
        effort.Debt = MathF.Max(effort.Debt - seconds, 0);
        if (!build.Machine || effort.Left > 0) return false;

        effort.Over += seconds;
        if (effort.Over < ShutsAfter) return false;

        (effort.Left, effort.Over) = (WakesWith, 0);
        return true;
    }

    /// <summary>
    /// A machine labours (<see cref="Digging"/>) for <paramref name="seconds"/> out of danger: it heats slowly, and holds at <see cref="LabourStop"/>, so
    /// work alone never shuts it down but leaves it little for a fight.
    /// </summary>
    public static void Labour(Effort effort, float seconds, float cooling)
    {
        effort.Still = effort.Over = 0;
        effort.Move(effort.Left > LabourStop ? -MathF.Min(100 / (LabourLasts * cooling) * seconds, effort.Left - LabourStop)
            : 100 / Cooling * cooling * seconds is var back && effort.Left + back < LabourStop ? back : 0);
    }

    /// <summary>
    /// The seconds of labour that would heat a machine all the way, and what labour leaves it.
    /// </summary>
    public const float LabourLasts = 300, LabourStop = 30;

    /// <summary>
    /// A blow given, or one kept off (<paramref name="kept"/>, half as dear), in seconds of running: the weight of the weapon against the strength behind
    /// it. A machine hardly heats by it.
    /// </summary>
    public static void Blow(Effort effort, Build build, float kilos, float strength, float lasts, bool kept)
    {
        float cost = (0.4f + 0.06f * MathF.Min(kilos, 40)) * (1.3f - 0.6f * Math.Clamp(strength, 0, 100) / 100) * build.Blow * (kept ? 0.5f : 1);
        effort.Move(-100 * (build.Machine ? 0.5f : 1) * cost / lasts);
        effort.Still = 0;
    }

    /// <summary>
    /// The seconds a living body runs: training, then what weighs on it. <paramref name="load"/> is 1 unburdened, <paramref name="blood"/> the share it
    /// has left, <paramref name="rested"/> KenZzz's stamina, null without it.
    /// </summary>
    public static float Lasts(Build build, float athletics, float load, float blood, float? rested, Person? person)
    {
        float seconds = (Untrained + PerAthletics * Math.Clamp(athletics, 0, 100)) * build.Run * Math.Clamp(load, 0.5f, 1);
        seconds *= 0.5f + 0.5f * Math.Clamp((blood - 0.3f) / 0.4f, 0, 1);
        if (rested is { } stamina) seconds *= 0.6f + 0.4f * Math.Clamp(stamina / 40, 0, 1);
        if (person is null) return seconds;

        seconds *= person.Water <= 10 ? 0.6f : person.Water <= 25 ? 0.8f : 1;
        seconds *= person.Heat <= -75 ? 0.7f : person.Heat <= -40 ? 0.85f : 1;
        seconds *= 1 - build.Heat * (person.Heat >= 75 ? 0.4f : person.Heat >= 40 ? 0.2f : 0);
        return person.SickHours > 0 ? seconds * 0.8f : seconds;
    }

    /// <summary>
    /// How well the surroundings cool a machine, 1 at a mild place: down to 0.5 in a desert's noon, up to 2 in the cold and the rain, 3 in the water.
    /// </summary>
    public static float Cool(in Surroundings around)
    {
        float air = around.Sheltered ? around.Air * 0.4f : around.Air;
        float cool = Math.Clamp(1 - air / 120 + 0.6f * around.Rain + 0.2f * around.Wind, 0.5f, 2);
        return around.Water >= 2 ? 3 : cool;
    }

    /// <summary>
    /// The seconds a machine runs before it is too hot, where it cools <paramref name="cool"/> times as well as usual.
    /// </summary>
    public static float LastsMachine(float cool, float load) => Machine * Math.Clamp(cool, 0.5f, 2) * Math.Clamp(load, 0.5f, 1);
}
