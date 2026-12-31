![Flesh and Fear: your body can break, so can your mind](docs/images/cover.jpg)

# Flesh and Fear

A survival mod for Kenshi where body and mind weigh the same. The world can kill you, and it marks you.

**[Subscribe on Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=3866101203)** · [Download from GitHub](https://github.com/Meitou-Modding-Ecosystem/FleshAndFear/releases/latest) ·
[How it works, with the numbers](docs/flesh-and-fear.md) · [Report a problem](https://github.com/Meitou-Modding-Ecosystem/FleshAndFear/issues)

> Still growing: numbers may change with what players tell us. English only for now.

## The body

- **Thirst.** Carry a canteen on your hip. Fill it at wells, in the rain or from open water, which is foul until you boil it by a fire. With nothing to drink, people walk to a well near them by themselves.
- **Cold and heat.** Each region has its own days and nights. Wet clothes, wind, shelter, fires, armour and hats all count.
- **Frozen limbs.** The cold takes an arm or a leg little by little, and icons, words and a message warn you. It may thaw. It may die, and then someone has to cut it off.
- **Small comforts.** Hot tea by the fire, a wet cloth round the neck.

| | |
| --- | --- |
| ![A frozen leg: the person says so, a message names it and a foot icon fills](docs/images/frozen.jpg) | ![The canteen worn on the hip](docs/images/canteen.jpg) |
| Told at once when a limb freezes | The canteen is worn, and seen |
| ![Tea and a cooling cloth in the inventory](docs/images/tea-and-cloth.jpg) | |
| Tea against the cold, a wet cloth against the heat | |

## The mind

- **Stress** from fights, darkness, thirst, bodies and being chased. Too much of it, with an enemy near, and a person **panics** and runs.
- **Memory.** People remember what beat them and who killed their friends. They fear it, or learn to hunt it.
- **Moods** that take days to build and may add up: confident, anxious, gloomy.
- **Breath.** Fleeing, chasing and fighting wear everyone out, friend or foe; robots overheat instead. Travel in peace is free.
- **People and the weather.** Townspeople run from acid, dust, poison gas and flames, gather at fires, look for shade and keep to the light. With Excavation, caves shelter them too.
- **Gas burns.** Light a campfire in poison gas and it goes up in a flash that burns everybody near, friend and foe.
- **Life in the cold.** People get used to the cold they live through and learn to light a fire in a storm.
- **Witnesses.** NPCs who see you beat down or kill someone run, back off, follow you or go to the body, each by their nature, and remember it for days.
  With [Living Voices](https://github.com/teppuM/Kenshi-Mods-by-Jame) installed, its personalities decide who does what, and companions think less of whoever runs and leaves one of them lying.
- **Care.** Comfort a companion who is breaking down, or hold water to the mouth of one who has collapsed.

| | |
| --- | --- |
| ![Someone running away in panic](docs/images/panic.jpg) | ![One person comforting another](docs/images/comfort.jpg) |
| Panic takes over | "Breathe. I'm right here." |

Small icons fill with colour as people change, and the pointer over one explains it. You can also hear people breathe harder and shiver.
They say what they fear and feel, a few at a time in a crowd; a setting turns that off.

![The icons above the squad](docs/images/icons.jpg)

## Install

1. Install [MeitouClient](https://github.com/VlcekM/MeitouClient) 0.57.0 or newer.
2. [Subscribe on Steam](https://steamcommunity.com/sharedfiles/filedetails/?id=3866101203), or download the zip from the [latest release](https://github.com/Meitou-Modding-Ecosystem/FleshAndFear/releases/latest) and extract it into `Kenshi/mods/`, so the files sit in
   `Kenshi/mods/FleshAndFear/`. Not both: coming from the zip to Steam, delete that folder first. Saves carry over.
3. Enable the mod in the launcher.

New things come first in the [test build](https://github.com/Meitou-Modding-Ecosystem/FleshAndFear/releases/tag/flesh-and-fear-beta).

It works in single player and on a server with several players.

## Better together

Flesh and Fear needs no other mod. It works with these when they are installed, and we recommend all three:

| Mod | What it adds here |
| --- | --- |
| [Excavation](https://steamcommunity.com/sharedfiles/filedetails/?id=3859655142), by the same author | Caves shelter you and the townspeople from cold, heat and storms, but they are dark, and digging is hard work. |
| [Living Voices](https://steamcommunity.com/sharedfiles/filedetails/?id=3853166507) | Personalities decide how people react to what they see. Companions remember who ran and who stood. |
| [The Wasteland Remembers](https://steamcommunity.com/sharedfiles/filedetails/?id=3839368189) | Rivals are feared by name, and a companion with a fighter's title gives heart to the others. While someone hunts your squad, it is harder to calm down. |

## Difficulty

| | Pace | Death and lost limbs |
| --- | --- | --- |
| Light | 0.6 times | No |
| Normal | 1 | Yes |
| Brutal | 1.5 times | Yes |

## Not there yet

- Only the players' own characters have needs. NPCs react to what they see, but do not thirst, freeze or panic yet.
- No animations of its own yet. [Fourteen are wanted](docs/flesh-and-fear-animations.md), each with a folder and a short brief ready.

## Helping

Play it and tell us whether the pace feels right and what annoys you. To build the mod or change it, see [docs/development.md](docs/development.md).

## Numbers

Task types (`AddGoalType`, `AddJobType`) and dialogue codes (`AddDialogueCondition`, `AddDialogueEffect`) are shared by every loaded mod, and the
game refuses a mod that claims one already taken. Each mod claims numbers only inside its own block of 100
([mod number blocks](https://github.com/TheIvoryDisaster/GutenStructure/blob/beta/docs/numbers.md)) and lists them here; `NumbersTests` checks
the list against the block. Flesh and Fear claims none.

| Number | Pool | Use |
| --- | --- | --- |

## Licence

GPL-3.0-or-later. Not affiliated with Lo-Fi Games, the makers of Kenshi.
