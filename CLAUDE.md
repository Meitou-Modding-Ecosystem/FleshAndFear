# Agent instructions

A [MeitouClient](https://github.com/Meitou-Modding-Ecosystem/MeitouClient) code mod repo in the Meitou-Modding-Ecosystem org. GPL-3.0-or-later.
`CLAUDE.md` is canonical; keep `AGENTS.md` identical. Everything above `## This repo

- Flesh and Fear (`FleshAndFear/`, mod id `fleshandfear`, slug `flesh-and-fear`; docs `docs/flesh-and-fear.md`): survival of body and mind. No
  frameworks: `engine` follows the newest upstream tag (`engine-update.yml`). Sleep belongs to KenZzz; neither mod needs the other.
- Boundless Thirst is an inspiration only: never copy its text, numbers or files. No game recording is shipped: the breaths are cut from the
  player's own `VO_Bank.bnk` at run time.
- Animations are optional files dropped into `FleshAndFear/items/animations/<name>/` (`docs/flesh-and-fear-animations.md`); the rules work without them.
- Texts are English only until the mod is ready; translations (`Locale/`) come last.
- Status effects follow the shared convention (MeitouClient `docs/modding-status-effects.md`): ids `fleshandfear.<effect>`, amounts in `Terms` only.
