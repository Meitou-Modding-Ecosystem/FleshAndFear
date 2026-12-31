# Flesh and Fear

A survival mod where body and mind weigh the same: the world can kill you and it marks you. In development (0.8.0, stages 1 to 4: the base,
stress and memory, temperature, water; the first NPC behaviour, life in the cold, breath, and people and the weather). Sleep stays with KenZzz; neither mod needs the other. Animations still to be made: [flesh-and-fear-animations.md](flesh-and-fear-animations.md).

## Needs

Every 15 ticks, after every other system, for each of the players' people (no robots, animals or NPCs yet).

| Need | Changes | Tiers |
| --- | --- | --- |
| Thirst | 100 to 0 in 60 game hours; running x1.5, fighting and digging x2, bleeding x1.3, heat up to x2 | Thirsty at 25 and 10 |
| Temperature | goes to that of the surroundings by 40 % of the gap an hour, see [Temperature](#temperature); -95 freezing, 95 heatstroke | Cold at -40 and -75, Overheated at 40 and 75 |
| Stress | see [Stress](#stress) | Tense at 40, Afraid at 70 and 90 |

Freezing and heatstroke knock the person out for as long as they last; without water it collapses again at the start of every hour. From -95 or 95 on
the cold kills in 6 game hours, the heat in 3; time out of it wears those off twice as fast. Thirst kills in 12.

- **Difficulty:** Normal and Brutal have the same consequences, death included; Brutal is 1.5 times as fast. Light is 0.6 times as fast, and never kills or costs a limb.

## Water

| Holds | Water | |
| --- | --- | --- |
| Canteen (new, 2x2, worn in its own slot and seen on the right hip) | 100 | sold in bars, farm shops and general trade; stays when empty |
| Water Jug | 50 | drunk whole; what is too much goes into the canteens |
| Water (barrel) | 300 | keeps its rest |

- **By itself**, awake, unafraid and out of a fight, a person drinks at 40 from what it carries: canteens, then jugs, then barrels. Foul water only from 25.
- **Right click** drinks from a jug, a barrel or the worn canteen; when not thirsty, a jug or barrel tops the canteens up.
- **Wells** and other buildings that make water, within 60 units, standing: drink and fill the canteens, foul water poured out first.
- **By themselves** (`Water/WellTrips.cs`): with less than 5 points of good water on them, the player's people leave for the nearest well within 2000 units at 31 to 40
  points, each at its own so a base does not stop at once, then go back to their job, or to where they stood. An order under way, a fight, danger, Hold and Sneak keep them.
- **Open water**, feet or waist deep, standing: fills canteens that are nearly empty (25), and is drunk from 25 without good water at hand. It is foul.
  Where the region's water is acid there is none.
- **Foul water** spoils the canteen it goes into. One drink in three makes Sick for 12 hours: weaker, slower, thirst x1.5. A quarter hour standing by a
  fire, with no enemy near, makes it good.
- **Rain** fills carried canteens by up to 20 an hour, not under a roof; acid rain does not.
- **Companions** within 100 units give 25 to someone at 10 or less, also to someone who collapsed, unless they are that dry themselves.

- **Captives** are given clean water by whoever holds them, as the game feeds them: at 12 a cup brings them to 24, about every 7 hours. They stay Thirsty but
  do not die of it. This goes for slaves and for anyone caged or chained up, but not in a player's own cage. What they carry themselves they drink first.
  Whoever is in a cage gets a companion's water from 25 already: the cage takes the click, so there is no Give water.

- **Give water** (hold the right button on someone below 95): the first selected character walks over and gives what is missing, also to someone knocked out.

Every shop stocked with jugs or barrels gets at least a canteen, three teas and a cooling cloth. Skeletons show a worn canteen but never drink.

The canteen's model is ours (`ItemModels/canteen.glb`); without the deployed model it shows as the game's Water Jug. The inventory window's own button on the
slot hides it on the character.

## Temperature

What the surroundings pull a body to, on the scale of the need itself. The game has no temperatures, so they are the mod's.

- **Region and hour:** a day and a night value per region (`Weather/Climate.cs`), smoothly between 14:00 and 2:00. Unnamed regions: 20 and -25.
  Only the far north can freeze a dry person: rags and no fire lose a limb there in a night or two; some
  clothes put it off for days; a fire at night or clothes covering everything keep people whole.
- **Under a roof** (a building, or another mod's shelter): 40 % of it, and no rain or wind.
- **In a cave of Excavation:** the same at the entrance, down to 10 % from 250 units in: cool in the desert, mild in the snow.
- **Rain** up to -15, **wind** up to -10 (twice that when soaked), **soaked** -40.
- **Effort:** running +8, fighting +12, digging +20. **Metal armour** in the heat up to +25; a **hat** by day takes 15 % off the heat.
- **Clothes** covering the whole body halve the cold.
- **A bed** halves the cold once more.
- **A fire** within 40 units warms to 20 at most, less out to 100: campfires, cooking pits and the like, of towns, camps and bases. Not torches, and not
  through a wall. It also calms (15 stress an hour) and dries.
- **Tea** (right click, by a fire, 20 water of any kind): +15 when cold, -10 stress, and 25 of the surroundings' cold kept off for 4 hours.
- **Cooling cloth** (right click, when hot, 15 water, foul first, or free at a well or in water): -15 when hot, and 25 of the heat kept off for 3 hours.
  It is not used up.
- **Races:** Scorchlanders and Hivers feel 75 % of the heat and 115 % of the cold, Shek 85 % of the cold.

**Wet**, 0 to 100: deep water soaks at once (feet 25, waist 60), rain by up to 60 an hour (less in clothes that stop acid rain). Dries 20 an hour, faster in
warm air, 150 more at a fire. The Wet effect shows from 30.

**Freezing** also takes 4 flesh an hour off each arm and leg, never below 5.

### Frozen limbs

- **Frozen:** from -75 on, with the person still awake, each arm and leg has 1 % an hour to freeze through, rising to 8 % at -95 (half that in clothes covering
  everything). A frozen or dead leg limps, an arm hangs and holds nothing.
- **Thaw:** once the body is above -40 the limb comes back, or is dead: 25 % plus 10 % for each hour it was frozen, at most 90 %.
- **Dead:** never heals. After 12 hours it poisons the blood (weaker, slower), after 72 it kills.
- **Amputation:** hold the right button on the person, "Amputate left leg". The first selected character cuts, within 40 units, awake, with a working arm;
  it may be the same person. 30 blood lost at no Medic skill, 8 at 100, x1.3 on oneself; a first aid kit (20 charges) closes the wound. 30 stress. The
  stump takes the game's prosthetics.
- **How the player learns of it:** the hand and foot icons ("Icons"), a line the person says, and the game's own message when a limb of the player's people
  freezes or dies. Nothing is drawn on the body.

### Life in the cold

What the cold leaves in each person (`Weather/ColdLife.cs`). Its own setting; needs Temperature, and the fear needs Stress.

- **Learning:** 6 hours at -25 or below teach a day's worth once the person is warm again (above -10), at most one day a day. Fast at first:
  the body feels 6 % less cold after 3 days, 16 % after 10, 27 % after 30, never more than 30 %.
- **Forgetting:** after 10 days without cold, a quarter of a day each day, down to half of the most it knew.
- **Wear:** each hour at -75 or below wears a person 8 %, freezing 15 %, a limb lost to the cold 60 %. Less in company, for the bold, the
  confident and those used to the cold; more alone and for the gloomy. By a fire or in a bed 4 % an hour wears off, elsewhere 1 %, half as much
  again in company. From 50 % on it says so and shows Worn by the cold.
- **Fear:** at 100 % it fears the cold: stress rises in it, up to 65, it learns half as fast and its hands are half as good at a fire.
- **Getting over it:** a day of cold that stayed above -75 takes 12 % off the fear, 34 % in company, 16 % more when comforted in it. At the end
  it is more confident and has learned two days.
- **Lighting a fire** (`Weather/Kindling.cs`): the game's campfire burns once placed; here the selected people have to light it, about 5 seconds'
  work, and any other open fire burns when built. In rain and wind only a part of the work lasts, for the best hands at it: in a storm none of a
  newcomer's, 80 % after 30 days. Under a roof the weather does nothing. Fires of towns and those already burning are never touched. A campfire
  not yet lit is unfinished in the save: without the mod, take it down and place another.

## Breath

What hard effort in danger costs (`Strain/`), for everyone in the world by the same rules. Its own setting. A run without danger costs nothing.

- **Danger:** in combat, fleeing, in panic, or hunted by a fighter within 1000 that runs (200 when it does not); it lasts 5 seconds longer.
- **Breath:** a run for one's life lasts 20 seconds, 0.4 more a point of athletics. A blow costs 0.4 seconds of it and 0.06 a kilo of weapon, less for the
  strong; keeping one off costs half. 3 seconds after the last effort it comes back: all of it in 30 seconds standing, 60 walking, 120 running in peace.
- **Shorter:** thirsty x0.8, dehydrated x0.6; cold x0.85, x0.7; hot x0.8, x0.6; sick x0.8; blood lost down to x0.5; overburdened down to x0.5; with KenZzz
  under 40 stamina down to x0.6 (`KenZzzApi.Stamina`, by reflection).
- **From half of it on**, a stack of Out of breath each tenth: -10 % run and swim speed and -4 % melee skills. It is heard (Sound), and said.
- **Fear:** from 70 stress, in panic, or an NPC in flight: the first 6 seconds are free and 10 % faster (Adrenaline), the next 20 cost half as much again.
- **Races:** Shek x0.8, blows x0.7, first 4 seconds free. Hivers x1.3, blows x1.2. Scorchlanders lose half as much to heat. Animals by their size, x0.7 to x1.5.
- **Robots** heat instead: too hot after 75 seconds in a mild place, 38 in a desert's noon, 150 in cold and rain, and 180 seconds to cool, by the same measure, a third of it in
  water. Overheating: -10 % run speed, -6 % melee attack, dexterity and perception a stack. After 10 seconds of running at the most it shuts down for 8
  seconds, not on Light, and gets up without playing dead. Their gauge is the thermometer with an arrow up or down.
- **Why an effect:** the engine's speed caps end where combat begins; a run speed term does not, so it slows a hunter. A new speed reaches the legs only
  now and then, so `StrainSystem` calls `TopSpeedDelay.PeriodicTurn` two ticks after a change.

## Stress

Gains follow the difficulty's pace; those marked D are 1.25 times as high in the dark outside.

| Cause | Stress |
| --- | --- |
| A blow | 15 % of its damage, 1 to 8; x1.5 from a feared kind, x0.5 from prey |
| Beaten down / a friend within 600 beaten down / killed | 15 / 12 / 25 |
| A kind never met (D) | 5 |
| A feared kind within 800 (D) | 1 a second, to 75 |
| More than two enemies to each of its side (D) | 1 a second, to 85 |
| Chased (D) | 0.7 a second, to 80 |
| Water at 10, cold or heat at 75 | 11 an hour, to 70 |
| Four or more dead people within 200 (D) | 0.3 a second, to 50 |
| Beating an enemy down / ending a fear | -8 / -20 |
| Eating | -0.1 for each unit of food |
| A bottle of Grog, Sake, Cactus Rum or Bloodrum (right click, not in a fight) | -20, and -5 water |
| Time | -5 an hour with enemies about, -10 without, -15 by a fire, -20 in bed |

A bottle makes Drunk for 4 hours: 8 % clumsier and a shorter sight, up to three at once.

**Panic** at 90 with an enemy near: the person drops its fight and orders, runs from the enemies and takes no orders, until 6 seconds without sensing
an enemy, 40 seconds of running, or a fall. It ends at 80 stress or less. No single cause but blows and friends falling reaches 90. Nobody carried,
locked up, enslaved, in bed or at a turret panics. The run is a move order: the game's own flee system is for NPCs. The effect Panicking shows it.

**Comfort** (hold the right button on someone stressed from 40, anxious or gloomy): the first selected character walks over and takes off 25 stress (35 when
Confident) and 12 of anxiety and of gloom, and ends a panic. Once in 4 hours for each person; not by someone at 70 stress, and not to someone knocked out.
- **In a dark cave**, awake, without a light, a fire or a bed: 18 an hour up to 45, 30 % less among friends.

## Memory

Each person remembers each kind it met: an animal by race, a person by faction, or as themselves when another mod names them ([Other mods](#other-mods)). Score = 3 x friends killed + 2 x own defeats - enemies beaten down.

- **Feared** from 2: 10 % less damage to that kind; the stress icon's tooltip names the worst three.
- **Prey** from -10 down: 5 % to 15 % more damage.

A fall is blamed on whoever struck last, within a game hour; fainting of a need blames nobody.

## Standing

What courage and flight do to a name among the player's own people (`Mind/Standing.cs`). Only awake companions who see it, within 600, or hear it within 150
in the same place; not animals.

- **Left behind:** someone panics and runs while a companion lies there, not carried and not in a bed: -8 trust, -6 respect, -3 warmth toward the runner, and
  one of those who saw says so. Running with nobody down costs nothing.
- **A fear beaten:** +6 respect, +3 trust, +1 warmth toward who beat it.

[Living Voices](https://github.com/teppuM/Kenshi-Mods-by-Jame) keeps these opinions (`RecordEventByName`) and shapes them by personality. Without it only the
line remains: this mod has no reputation of its own, and nothing here enters the save.

### Beside a known fighter

With [The Wasteland Remembers](https://github.com/Meitou-Modding-Ecosystem/TheWastelandRemembers) (its interface from version 10 on, `TitlesOf`), enemies
frighten someone 30 % less while a standing companion within 300 holds a title of its own as a fighter (`Mind/WastelandLink.cs`): the Hard Hand, Bonepicker,
the Long Shadow, the Fist, the Breaker, the Veteran, the Old Hand, Old Brawler, Hard to Kill, the Unburied, Last One Standing or Champion-Breaker. Titles of
cruelty, trade and travel do not count, nor the whole squad's. Someone in danger says so by name, at most once in six hours. The fighter is not steadied by
its own title. Several do not add up, and a wound or a friend's fall frightens as before.

## Spoken lines

People say over their heads what they fear and feel (`Mind/Voice.cs`); *Spoken lines* in the settings turns all of it off. A crowd shares its room
(`Mind/Crowd.cs`): within 800 units and 10 seconds,

| | Calm | Near a fight |
| --- | --- | --- |
| Small talk, fears and weather too, is said while fewer lines than this were | 2 | 1 |
| The same small talk in 30 seconds | 2 | 1 |
| Panic and other urgent lines are said while fewer lines than this were | 4 | 2 |

- **Always heard:** answers to what the player asked of someone, and a dead limb.
- **No room:** the line is dropped, not kept for later, and that person makes no small talk for 1 to 2 minutes.

## People and the weather

`Weather/Refuges.cs`. Townspeople with nothing to do get out of what would harm or soak them, stay while it lasts (at least 30 seconds) and go back to what they were
doing. Looked at every 4 seconds, 60 people at most; the setting is "Weather and people".

| Element | From | Where to | Who does not mind |
| --- | --- | --- | --- |
| Acid rain | any | runs under a roof | races it does nothing to, whoever wears half protection |
| Dust storm, gale | 20 % dust, 90 % wind | runs under a roof | the same, and the bold (over 40) |
| Rain | 20 % | a roof | the bold, half rainproof clothes; robots, whom it cools |
| Cold | would pull it to -35 | an open fire outside, also the player's; else a roof | robots; Shek and the well dressed last longer |
| Heat | would pull it to 45 | one in three drinks at a well first; shade under a roof | robots; Scorchlanders and Hivers last longer |
| Dark, 21:00 to 5:00 | | a street torch or lamp within 600; else a roof | everyone but the timid (under -10) |

- **Roofs** within 1200: their own home's, else a building open to everyone, with an open door and not in ruins; else a cave.
- **Left alone:** the player's people, guards on duty, traders, slaves, animals, whoever fights, talks, lies in bed or has other work.
- **On the road:** the leader of a patrol or caravan takes its people into a cave of Excavation within 1200 when acid or dust comes; without that mod they walk on.
- **How:** the game's own walk order, and a filter on the game's goals that keeps loitering, patrols of the town and journeys at 0 meanwhile.

### Gas and flames

`Weather/Hazards.cs` finds the game's own local effects that harm whoever stands outside in them: drifting poison gas, burning beams and whirlwinds.

- **People run** out of them, 250 units past the edge: everyone on their feet but fighters, traders at a trade, animals and slaves, also from work and guard duty. Looked at
  every half second. The idle leave when it comes within 150. They go back once their place is clear, after 10 seconds at least and 5 minutes at most.
- **Not minded** by races it does nothing to and whoever wears full protection.
- **The player's people** stay where they are ordered and say so, every 20 seconds.
- **Refuges:** nobody goes to a fire or lamp that lies in either.
- **A fire lit in gas** (`Weather/Flashes.cs`) sets it off: within 200 units outside, fading with distance, it costs each part up to 25 flesh (the game's own burn, with its
  protection), adds up to 40 stress and 30 heat, and heats a robot by up to 50. Whoever lights it warns first. Only a campfire people light: torches, lamps and fires
  already burning do nothing, or whole regions would burn with no one there. Without "Life in the cold" fires burn when placed, and nothing goes up.
- **Drawn** with the game's `kenshi_explosion1`, through the published view, so joined players see it too.

## Witnesses

NPCs act on what they see a player's person do, and remember it (`Mind/Witnesses.cs`). Only walks and words: who fights and what guards do stays the game's.

- **Deeds:** beating someone down, and killing, also when the victim bleeds to death within a game hour of the last blow. Not minded: an animal, someone
  who struck first (the game's assault crime overrules that), an outlaw or enemy of the witness's faction.
- **Who:** free NPCs who see it within 600 or hear it within 150 in the same building or outside. Not guards, soldiers, bandits, slavers, slaves, nor enemies of
  the culprit. The 12 nearest act, a second later, and 3 speak; the others only remember. Whoever is drawn into the fight stops.
- **Temper:** boldness and warmth, -100 to 100. From [Living Voices](https://github.com/teppuM/Kenshi-Mods-by-Jame) when it is loaded, else fixed by lasting id
  (`Mind/Temper.cs`). It is found by reflection and optional. Its `EnsurePersonality` (0.10.9) gives everyone's;
  older versions go through the internal `EnsureProfile`. If both fail, the mod's own temper is used.

| Temper | A killing | A beating | Meeting again |
| --- | --- | --- | --- |
| Bold below -10 | runs 900 | backs off 250 | says so, steps away |
| Bold above 25, warmth below 0 | follows the culprit for 25 seconds | stares | speaks up |
| Warmth above 15 | goes to the body | goes to the body | speaks up |
| Bold above 10 | stares | stares | speaks up |
| Others | back off 250 | back off 250 | say so, step away |

- **Memory:** a killing 5 days, a beating 2; the one beaten down remembers it 5. A meeting is within 150, in sight, once in 4 hours for each. At most 400
  memories are kept. Traders never leave their place.

## Moods

What days leave in a person, 0 to 100 each and any at once (`Mind/Moods.cs`). Each adds less the fuller it is. Icon from 20, one stack from 40, two from 75.

| Mood | Grows | Fades | Each stack |
| --- | --- | --- | --- |
| Confident | 14 a win, 25 a fear ended | 3 a day; 25 a defeat, 15 a friend's death | +5 % melee attack and defence, 10 % less stress, -5 % sight |
| Anxious | up to 60 a day with stress from 40; 30 a defeat or panic | 4 a day calm, 8 by a fire or in bed | +5 % sight, 10 % more stress, calms 15 % slower |
| Gloomy | 55 a friend's death seen or a limb dead; 40 a day dried out, frozen, overheated or starving | 4 a day, 7 with friends near; 5 a win, 15 a fear ended, 0.02 a unit of food | -6 % at work skills, calms 15 % slower |

Two bad moods at their worst still leave 40 % of the calming, so nobody is stuck. `MoodTests` lives 300 people for a month: a quiet life leaves about
1 in 9 with a mood, a violent one 7 in 10, and 1 in 100 with a bad one at its worst.

## Icons

The selected character's needs, not on the medical panel (the game takes four bars from all mods together, and more rows than nine cut the names).
Each is a small shape (`items/ui`) that fills with colour from below; the pointer over it says the rest.

- **Drop:** water; brown from 25 down; the pointer also tells what the canteens hold.
- **Thermometer:** blue when cold, red when hot; the pointer also tells whether it is wet and where it is going.
- **Hand, foot:** arms and legs in the cold's grip: each fills with blue as the worst of its two freezes over 3 hours, dark red once one is dead; the pointer names them. The hand alone warns from -60, before any freezes. Hidden otherwise and on Light.
- **Bolt:** stress, and the worst fears.
- **Star, spiral, cloud:** confident, anxious, gloomy; hidden below 20.

On the game's own interface they stand above the squad panel; on the Meitou interface they are a dock to move, scale or hide (HUD Edit Mode).

## Sounds

People are heard breathing and shivering (`Sound/`), calm ones not at all. Stress from 40, anxiety from 30 and heat from 40 make the breath faster (17 to
48 a minute) and louder; cold from 40 makes it tremble and the teeth chatter. The four nearest the camera within 300 units are heard, not while paused
or down. *Breathing volume* in the settings turns it down or off.

Each race and sex has the voice the game gives it (`VO_Races`): human man and woman, Shek man and woman (their own heavy breath out, a deeper and slower
one), and Hive people, who rattle instead of chattering. Skeletons do not breathe. The breaths are cut from the player's own `VO_Bank.bnk` as the game
starts, so the mod ships no recording; only the teeth are made up. Each player's game makes the sound from the view the icons use.

## Other mods

`FleshAndFearApi` (`FleshAndFearApi.cs`) is what other mods may use, by reflection, from the simulation. `Version` goes up when something is added; nothing
is removed or changes meaning. A namer or listener that throws is logged and left out, and the needs go on.

| Member | What it does |
| --- | --- |
| `NameFoes(mod, namer)` | The namer gives a character a lasting key and a name, or null. Whoever it names is feared, remembered and beaten as themselves, not as one of their faction |
| `RememberDefeat(world, who, foe)` | Counts a defeat by a foe who got a name only after the fight |
| `Fears(world, who, foe)` | Whether `who` fears `foe` |
| `Frighten(world, who, stress)` | Adds stress at the pace set, to 85, so never a panic by itself; less than 0 calms |
| `Happened` | Event (world, who, what, about): `panicked`, `overcame` (about: the fear's name), and just before a death of a need `died-thirst`, `died-heat`, `died-cold`, `died-blood-poisoning` |

The ids of the status effects (`fleshandfear.<effect>`) stay as they are, as other mods read them.

**[The Wasteland Remembers](https://github.com/Meitou-Modding-Ecosystem/TheWastelandRemembers)** (optional): while a rival, a bounty crew or a reprisal is out
after the squad, stress wears off half as fast (`Mind/WastelandLink.cs`). It does not say which clan is hunted, so with several clans in a game this is off.
Its titles steady the companions of a known fighter (*Standing*).

**[Excavation](https://github.com/Meitou-Modding-Ecosystem/kenshi-excavation)** (optional, `Weather/Caves.cs`): its caves shelter, even out heat and cold, and are dark; NPCs shelter in its
towns and in caves nobody holds (`ExcavationApi.Caves`). Whoever swings the pickaxe there
works hard (`Needs/Digging.cs`): water x2 and +20 of heat; a robot heats instead, down to 30 % left and never to a shutdown (about 3.5 minutes at a mild place). It is told
by the hunger that mod adds, so with its "Hunger while digging" at 1 digging counts as standing. Neither mod needs the other.

## Saves and multiplayer

Needs are saved by lasting id (system `fleshandfear-needs`, layout 8; 1 to 7 still load) and enter the state hash; what witnesses remember likewise
(`fleshandfear-witnesses`, layout 1), and what everyone has left of its breath
(`fleshandfear-breath`, layout 1). A canteen's water is the item's
charges; foul water and a barrel's rest are the mod's tag on the item. The world's owner runs the system. A joined player's game gets the icons through the
snapshot extra `fleshandfear:needs`, and its orders reach the server as the commands `fleshandfear:amputate` and `fleshandfear:care`.
