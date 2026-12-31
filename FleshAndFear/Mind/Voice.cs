using Meitou.Simulation;
using Meitou.Simulation.Dialogue;

namespace FleshAndFear.Mind;

/// <summary>
/// Short lines people say when fear takes them or leaves them, when the weather gets to them, and about water. In a crowd only a few of them
/// (<see cref="Crowd"/>); none with "Spoken lines" off. Display only: nothing here enters a save or the state hash.
/// </summary>
public sealed class Voice(FleshAndFearSettings? settings = null)
{
    /// <summary>
    /// Ticks between two lines of one person, so nobody chatters.
    /// </summary>
    const long Quiet = 1800;

    static readonly string[] Panicking = ["No. No, no, no!", "I can't. I can't!", "Run! Just run!", "I'm not dying here!"];

    static readonly string[] Dreading = ["Not the {0} again...", "{0}. I remember what they did.", "Keep the {0} away from me."];

    static readonly string[] Steadied = ["{0}'s with us. Breathe.", "Stay close to {0} and we live.", "They don't know who they're facing. {0} is here."];

    static readonly string[] Overcoming = ["That's the last time I fear the {0}.", "So the {0} can bleed.", "I'm not afraid of you anymore."];

    /// <summary>
    /// The same of one person by name.
    /// </summary>
    static readonly string[] DreadingOne = ["{0}. Not again...", "That's {0}. I remember.", "Keep {0} away from me."],
        OvercomingOne = ["That's the last time I fear {0}.", "So {0} can bleed.", "I'm not afraid of you anymore, {0}."];

    static readonly string[] Chilling = ["It's getting cold. We need a fire.", "I can see my breath.", "I need something warmer to wear."];

    static readonly string[] Freezing = ["I can't feel my hands...", "So cold... I just want to sleep.", "We'll freeze out here."];

    static readonly string[] Heating = ["This heat is unbearable.", "Is there any shade out here?", "I'm sweating like a pack bull."];

    static readonly string[] Burning = ["Everything's spinning...", "I have to get out of this sun.", "The ground is moving..."];

    static readonly string[] Soaked = ["I'm wet to the bone.", "Great. Soaked.", "These clothes will never dry."];

    /// <summary>
    /// Small talk: never said over another line of the same person, whichever mod's or the game's.
    /// </summary>
    static readonly HashSet<Topic> Small = [Topic.AcidWater, Topic.ManyDead, Topic.Confident, Topic.Anxious, Topic.Gloomy, Topic.Ration,
        Topic.SawFlee, Topic.SawBack, Topic.SawFollow, Topic.SawMourn, Topic.SawStare, Topic.SawBeating, Topic.MeetAfraid, Topic.MeetGrieving, Topic.MeetBold, Topic.ColdUsed, Topic.LosingThem,
        Topic.FleeAcid, Topic.FleeDust, Topic.FleeRain, Topic.FleeCold, Topic.FleeHeat, Topic.FleeDark, Topic.AtWell, Topic.RobotRain];

    /// <summary>
    /// What a person says when the player asks something of it, or needs the player: heard in any crowd.
    /// </summary>
    static readonly HashSet<Topic> Answers = [Topic.Tea, Topic.TeaNeedsFire, Topic.TeaEnough, Topic.Cooled, Topic.NotHot, Topic.NeedsWater, Topic.Drunk, Topic.LimbDead, Topic.LeftBehind, Topic.ArmFrozen, Topic.LegFrozen,
        Topic.SmellsGas, Topic.FireFails];

    /// <summary>
    /// When each person last said something, and until when it lets its turn pass after finding no room in a crowd.
    /// </summary>
    readonly Dictionary<CharacterId, long> _last = [], _passes = [];

    /// <summary>
    /// Someone breaks and runs.
    /// </summary>
    public void Panic(World world, CharacterId who) => Say(world, who, Panicking, "", always: true, small: false);

    /// <summary>
    /// Someone sees a kind it fears.
    /// </summary>
    public void Dread(World world, CharacterId who, string kind, bool one = false) => Say(world, who, one ? DreadingOne : Dreading, kind, always: false, small: true);

    /// <summary>
    /// How long someone does not name again who steadies it: about six game hours.
    /// </summary>
    const long SteadyAgain = 20000;

    readonly Dictionary<CharacterId, long> _steadied = [];

    /// <summary>
    /// Someone in danger takes heart from <paramref name="name"/> beside it.
    /// </summary>
    public void Steady(World world, CharacterId who, string name)
    {
        if (_steadied.TryGetValue(who, out long last) && world.Tick - last < SteadyAgain || Busy(world, who)) return;
        if (Say(world, who, Steadied, name, always: false, small: true)) _steadied[who] = world.Tick;
    }

    /// <summary>
    /// Someone beat a fear.
    /// </summary>
    public void Overcome(World world, CharacterId who, string kind, bool one = false) => Say(world, who, one ? OvercomingOne : Overcoming, kind, always: true, small: false);

    /// <summary>
    /// Someone's heat or wetness went past the point where it hurts.
    /// </summary>
    public void Weather(World world, CharacterId who, float heatBefore, float heat, float wetBefore, float wet)
    {
        string[]? lines = heat <= -75 && heatBefore > -75 ? Freezing : heat >= 75 && heatBefore < 75 ? Burning
            : heat <= -40 && heatBefore > -40 ? Chilling : heat >= 40 && heatBefore < 40 ? Heating
            : wet >= 60 && wetBefore < 60 ? Soaked : null;
        if (lines is not null) Say(world, who, lines, "", always: false, small: true);
    }

    /// <summary>
    /// What people say about water, drink, the dead and their frozen limbs.
    /// </summary>
    public enum Topic
    {
        /// <summary>
        /// Thirsty in acid water.
        /// </summary>
        AcidWater,

        /// <summary>
        /// The water at the fire is good now.
        /// </summary>
        Boiled,

        /// <summary>
        /// Foul water strikes.
        /// </summary>
        Sick,

        /// <summary>
        /// Giving water to someone drying out.
        /// </summary>
        Giving,

        /// <summary>
        /// An arm froze through.
        /// </summary>
        ArmFrozen,

        /// <summary>
        /// A leg froze through.
        /// </summary>
        LegFrozen,

        /// <summary>
        /// A frozen limb came back.
        /// </summary>
        LimbSaved,

        /// <summary>
        /// A frozen limb is dead.
        /// </summary>
        LimbDead,

        /// <summary>
        /// Out of breath, running or fighting; the same of a hunter; a machine getting hot, and shutting down.
        /// </summary>
        Winded,

        /// <inheritdoc cref="Winded"/>
        LosingThem,

        /// <inheritdoc cref="Winded"/>
        Overheating,

        /// <inheritdoc cref="Winded"/>
        ShutDown,

        /// <summary>
        /// Many dead lie around.
        /// </summary>
        ManyDead,

        /// <summary>
        /// Someone ran in panic and left a companion lying.
        /// </summary>
        LeftBehind,

        /// <summary>
        /// A bottle emptied.
        /// </summary>
        Drunk,

        /// <summary>
        /// A mood takes hold, in the order of <see cref="Moods"/>.
        /// </summary>
        Confident,

        /// <inheritdoc cref="Confident"/>
        Anxious,

        /// <inheritdoc cref="Confident"/>
        Gloomy,

        /// <summary>
        /// A hot cup of tea, and why not: no fire, or one not long ago.
        /// </summary>
        Tea,

        /// <inheritdoc cref="Tea"/>
        TeaNeedsFire,

        /// <inheritdoc cref="Tea"/>
        TeaEnough,

        /// <summary>
        /// A wet cloth around the neck, and why not: it is not hot.
        /// </summary>
        Cooled,

        /// <inheritdoc cref="Cooled"/>
        NotHot,

        /// <summary>
        /// Tea or a cloth without water.
        /// </summary>
        NeedsWater,

        /// <summary>
        /// Comforting someone.
        /// </summary>
        Comforting,

        /// <summary>
        /// The captors' cup of water.
        /// </summary>
        Ration,

        /// <summary>
        /// An NPC saw a killing, in the order of <see cref="Witnesses.Act"/>.
        /// </summary>
        SawFlee,

        /// <inheritdoc cref="SawFlee"/>
        SawBack,

        /// <inheritdoc cref="SawFlee"/>
        SawFollow,

        /// <inheritdoc cref="SawFlee"/>
        SawMourn,

        /// <inheritdoc cref="SawFlee"/>
        SawStare,

        /// <summary>
        /// An NPC saw someone beaten down.
        /// </summary>
        SawBeating,

        /// <summary>
        /// A witness meets the culprit again.
        /// </summary>
        MeetAfraid,

        /// <inheritdoc cref="MeetAfraid"/>
        MeetGrieving,

        /// <inheritdoc cref="MeetAfraid"/>
        MeetBold,

        /// <summary>
        /// The cold taught something, wore someone down, left a fear, comes back over someone who fears it, and lost its hold (<see cref="Weather.ColdLife"/>).
        /// </summary>
        ColdUsed,

        /// <inheritdoc cref="ColdUsed"/>
        ColdWorn,

        /// <inheritdoc cref="ColdUsed"/>
        ColdMarked,

        /// <inheritdoc cref="ColdUsed"/>
        ColdDread,

        /// <inheritdoc cref="ColdUsed"/>
        ColdOvercome,

        /// <summary>
        /// A fire in foul weather will not light, and does (<see cref="Weather.Kindling"/>).
        /// </summary>
        FireFails,

        /// <inheritdoc cref="FireFails"/>
        FireLit,

        /// <summary>
        /// Someone lights a fire in poison gas (<see cref="Weather.Flashes"/>).
        /// </summary>
        SmellsGas,

        /// <summary>
        /// An NPC gets out of the weather, in the order of <see cref="Weather.Element"/>.
        /// </summary>
        FleeGas,

        /// <inheritdoc cref="FleeGas"/>
        FleeFlames,

        /// <inheritdoc cref="FleeGas"/>
        FleeAcid,

        /// <inheritdoc cref="FleeGas"/>
        FleeDust,

        /// <inheritdoc cref="FleeGas"/>
        FleeRain,

        /// <inheritdoc cref="FleeGas"/>
        FleeCold,

        /// <inheritdoc cref="FleeGas"/>
        FleeHeat,

        /// <inheritdoc cref="FleeGas"/>
        FleeDark,

        /// <summary>
        /// An NPC drinks at the well in the heat, and a machine stands in the rain.
        /// </summary>
        AtWell,

        /// <inheritdoc cref="AtWell"/>
        RobotRain,
    }

    static readonly Dictionary<Topic, string[]> About = new()
    {
        [Topic.AcidWater] = ["Drink that and it eats you from inside.", "Water everywhere, and all of it acid."],
        [Topic.Boiled] = ["That should be safe to drink now.", "Boiled. Tastes of smoke, but it won't kill me."],
        [Topic.Sick] = ["Ugh... that water was bad.", "My stomach... I should have boiled it."],
        [Topic.Giving] = ["Here. Small sips.", "Drink. Don't you die on me.", "Take mine."],
        [Topic.ArmFrozen] = ["My arm... I can't feel it. I can't move it.", "My fingers won't close. I need a fire, now."],
        [Topic.LegFrozen] = ["My leg's gone numb. I can't walk on it.", "I can't feel my foot. Get me to a fire."],
        [Topic.LimbSaved] = ["It burns... good. It's still alive.", "I can move it again."],
        [Topic.LimbDead] = ["It never woke up. I can't feel a thing.", "It's dead. Somebody has to take it off."],
        [Topic.LeftBehind] = ["They ran. They just left them lying there.", "Come back! You can't leave them like that!", "So that's who you are when it counts."],
        [Topic.ManyDead] = ["So many dead...", "What happened here?", "Let's not stay among them."],
        [Topic.Confident] = ["Let them come.", "We're getting good at this."],
        [Topic.Anxious] = ["I keep looking over my shoulder.", "I can't sleep. Something's coming."],
        [Topic.Gloomy] = ["What's the point of any of this?", "I just want to sit down for a while."],
        [Topic.Tea] = ["Hot. I can feel my hands again.", "Tea by a fire. Almost like home."],
        [Topic.TeaNeedsFire] = ["I need a fire to brew this.", "Cold tea? Not that desperate. I need a fire."],
        [Topic.TeaEnough] = ["Still warm from the last cup."],
        [Topic.Cooled] = ["Ahh... that's cool.", "Worth the water."],
        [Topic.NotHot] = ["It's not hot enough to waste water on."],
        [Topic.NeedsWater] = ["I'd need some water for that."],
        [Topic.Comforting] = ["Breathe. I'm right here.", "Look at me. We get through this.", "You're not alone in this."],
        [Topic.Ration] = ["One cup. That's all they give us.", "Warm and stale. Still water.", "They want me alive. Barely."],
        [Topic.SawFlee] = ["Don't look at me. Don't look at me.", "They killed them! They just killed them!", "I have to get out of here."],
        [Topic.SawBack] = ["I saw nothing.", "I want no part of this.", "Easy. I'm leaving."],
        [Topic.SawFollow] = ["You did that without blinking.", "I'll remember your face.", "Interesting."],
        [Topic.SawMourn] = ["They had a name, you know.", "Oh no. No, no...", "Somebody has to close their eyes."],
        [Topic.SawStare] = ["I saw that.", "Was that worth it?"],
        [Topic.SawBeating] = ["Are they still breathing?", "That's enough, isn't it?", "Leave them be."],
        [Topic.MeetAfraid] = ["It's them. Keep walking.", "Please. I didn't tell anyone.", "Not you again..."],
        [Topic.MeetGrieving] = ["I still see it when I close my eyes.", "How do you sleep?"],
        [Topic.MeetBold] = ["I know what you did.", "I'm watching you.", "Try that with me."],
        [Topic.ColdUsed] = ["The cold doesn't bite like it used to.", "I'm starting to know this cold."],
        [Topic.ColdWorn] = ["One more night like that and I'm done.", "I can't get warm anymore. Not inside."],
        [Topic.ColdMarked] = ["I can still feel it. I'll always feel it.", "Don't make me go back out in that."],
        [Topic.ColdDread] = ["No. Not the cold again...", "It's starting. Stay close to me."],
        [Topic.ColdOvercome] = ["I'm cold. That's all. Just cold.", "It didn't take me. It won't."],
        [Topic.FireFails] = ["The wind keeps killing it.", "It won't catch. Everything's wet."],
        [Topic.FireLit] = ["There. Back to the wind, small sticks first.", "It holds. Come closer, all of you."],
        [Topic.SmellsGas] = ["Not here. One spark and all of this burns.", "Smell that? Light it and we all go up.", "This is gas. Somewhere else, please."],
        [Topic.FleeGas] = ["*cough* Gas! Get out of it!", "*cough* Can't... breathe...", "Don't breathe it! Run!"],
        [Topic.FleeFlames] = ["Fire! Get back!", "It's burning! Run!", "Away from the flames!"],
        [Topic.FleeAcid] = ["It burns! Get inside!", "Acid! Under a roof, now!", "My skin... run!"],
        [Topic.FleeDust] = ["Can't see a thing. Inside.", "Sand in my teeth. I'm not standing in this.", "Here it comes. Get to a wall."],
        [Topic.FleeRain] = ["Not getting soaked today.", "Rain. Finally. From in there, though.", "Come on, in, before it gets worse."],
        [Topic.FleeCold] = ["Is that a fire? Make room.", "Just until my hands work again.", "I'm not dying of cold a few steps from a fire."],
        [Topic.FleeHeat] = ["Shade. I need shade.", "Only fools stand in this sun.", "Wake me when it cools down."],
        [Topic.FleeDark] = ["I'm staying by the light.", "You don't know what walks out there at night.", "Too dark. Closer to the lamp."],
        [Topic.AtWell] = ["Water first. Then shade.", "One long drink. That's all I ask of this day."],
        [Topic.RobotRain] = ["Good. My plates are cooling.", "They run from this. I never understood it."],
        [Topic.Winded] = ["Can't... catch... my breath...", "My legs... won't...", "Just... a moment..."],
        [Topic.LosingThem] = ["Get back... here...", "They're... too fast...", "I can't... keep this up..."],
        [Topic.Overheating] = ["Heat warning. Reducing speed.", "Core temperature rising.", "My joints are burning."],
        [Topic.ShutDown] = ["Thermal limit. Shutting do-", "Too hot. I have to st-"],
        [Topic.Drunk] = ["Ahh. That's better.", "That burns. Good.", "To those who didn't make it."],
    };

    /// <summary>
    /// The character in <paramref name="slot"/> says something about <paramref name="topic"/>; <paramref name="line"/> picks the line, so people
    /// who speak at once say different ones.
    /// </summary>
    public void Say(World world, int slot, Topic topic, int? line = null) =>
        Say(world, world.Characters.IdOf(slot), About[topic], "", always: topic is not (Topic.AcidWater or Topic.ManyDead or Topic.FireFails or Topic.SmellsGas or Topic.Winded or Topic.LosingThem or Topic.Overheating), small: Small.Contains(topic), line,
            answer: Answers.Contains(topic));

    /// <summary>
    /// The first of <paramref name="slots"/> with no line over its head says something about <paramref name="topic"/>; the first of all when each has one.
    /// </summary>
    public void SayOne(World world, IReadOnlyList<int> slots, Topic topic)
    {
        if (slots.Count > 0) Say(world, slots.Cast<int?>().FirstOrDefault(slot => !Busy(world, world.Characters.IdOf(slot!.Value))) ?? slots[0], topic);
    }

    /// <summary>
    /// Whether the line was said.
    /// </summary>
    bool Say(World world, CharacterId who, string[] lines, string kind, bool always, bool small, int? line = null, bool answer = false)
    {
        if (settings is { SpokenLines: false }) return false;
        if (small && Busy(world, who)) return false;
        if (!always && _last.TryGetValue(who, out long last) && world.Tick - last < Quiet) return false;
        if (!always && !answer && _passes.TryGetValue(who, out long until) && world.Tick < until) return false;

        if (!Crowd.Of(world).Hears(world, who.Slot, lines, answer ? Crowd.Weight.Answer : small || !always ? Crowd.Weight.Small : Crowd.Weight.Urgent))
        {
            // Lets the moment pass instead of waiting for room, and not all until the same tick, or the same few would speak each time.
            if (!always) _passes[who] = world.Tick + Quiet + (who.Slot * 397L + world.Tick) % Quiet;
            return false;
        }

        _last[who] = world.Tick;
        int pick = (int)((ulong)(world.Tick + (line ?? who.Slot)) % (ulong)lines.Length);
        var texts = lines.Select(l => string.Format(System.Globalization.CultureInfo.InvariantCulture, l, kind)).ToList();
        world.Bark(who, Crowd.Of(world).Fresh(world, who.Slot, texts, pick));
        return true;
    }

    /// <summary>
    /// Whether <paramref name="who"/> has a line over its head or is in a conversation. The snapshot has every line, <see cref="World.Bark"/>'s too, but
    /// is a tick old: a line of this tick is only known when it is one of these.
    /// </summary>
    bool Busy(World world, CharacterId who) => _last.TryGetValue(who, out long last) && last == world.Tick
        || world.Snapshot.Speech.Any(line => line.Speaker == who)
        || world.SystemOf<DialogueSystem>() is { } talk && (talk.IsSpeaking(who) || talk.IsInConversation(who));
}
