# Risk of Rain 2 — Challenge Randomizer for Archipelago

> apworld: `ror2_challenges`. See the [decisions log](docs/roadmap.md#decisions-log).
>
> **Safety:** the mod only ever acts on an in-game profile named `Archipelago`. It never grants
> Steam achievements, and it backs up all profiles at startup.

A custom [Archipelago](https://archipelago.gg) integration for Risk of Rain 2. It
focuses on the game's **challenges** (achievements) instead of chest drops:

- **Locations (checks)** are the in-game challenges ("Pause.", "Warrior", "Huntress: Finishing
  Touch", …), the first kill of each monster and elite type, winning a run with each survivor,
  completing each stage's teleporter event,
  and optionally first visits and first interactable uses.
- **Items** are what those challenges normally unlock (survivors, skills, skins, item and
  equipment unlocks, artifacts), plus the **environments** you're allowed to travel to, and
  optionally interactables, default skills and traps.
- **Goal:** any combination of winning runs with *N* different survivors, killing *X* final
  bosses, and visiting every environment.
- Normal in-run item drops are **not** randomized. Chests, shrines and printers work as usual, but
  only items you've unlocked through Archipelago can drop. With **item randomization** (optional),
  that covers almost every item: each run starts with a small random pool, and the rest arrive as
  Archipelago items ([details](docs/design/item-randomization.md)).

Kindasneaki's [Archipelago.RiskOfRain2](https://github.com/kindasneaki/Archipelago.RiskOfRain2)
already has "Classic" and "Explore" modes. This project is a separate game in Archipelago with its
own apworld and its own BepInEx client mod.

## Status

Milestones M1–M13 are done and playtested: the full catalog generated from the game, environment
gating, all four DLCs, random starting survivors, three goal parts with visit checks,
interactable shuffle, stage-tier shuffle, next-stage choice, default skill lock and shuffle, music
randomization, traps and difficulty options. All logic comes from the hand-reviewed
[`data/logic.txt`](data/logic.txt) (M11). M12 added the Archipelago side (notifications, an
in-game tracker and check counts, a connect panel, DeathLink, chat) and M13 item randomization.
Next: M14, polish and release. The [roadmap](docs/roadmap.md) has the details.

To play, see the [setup guide](apworld/ror2_challenges/docs/setup_en.md) and the
[game page](<apworld/ror2_challenges/docs/en_Risk of Rain 2 Challenges.md>).

## Documentation

| Doc | What it covers |
|---|---|
| [Research: Archipelago](docs/research/archipelago.md) | How Archipelago worlds, clients, the protocol, and `.apworld` packaging work |
| [Research: RoR2 modding](docs/research/ror2-modding.md) | BepInEx, R2API, hooking, the toolchain, and how RoR2's achievement and unlock system works internally |
| [Research: existing RoR2 AP](docs/research/existing-ror2-archipelago.md) | How the current RoR2 apworld and client mod work, and what we can learn from them |
| [Design: overview](docs/design/overview.md) | The mode, the player experience, the architecture, and the key decisions |
| [Design: apworld](docs/design/apworld.md) | Items, locations, logic, options, goal, slot data, IDs |
| [Design: client mod](docs/design/client-mod.md) | The BepInEx plugin: profile strategy, hooks, checks, unlocks, stage gating, sync |
| [Design: data pipeline](docs/design/data-pipeline.md) | Generating item and location tables from the game itself |
| [Design: default skills](docs/design/skill-challenges.md) | M9: default skill lock and shuffle, one custom challenge per default skill |
| [Design: interactable shuffle](docs/design/interactables.md) | M6: which interactables become items, how spawns are blocked, logic |
| [Design: music](docs/design/music-randomizer.md), [traps](docs/design/traps.md), [difficulty](docs/design/difficulty.md) | M10a–c |
| [Design: locations vs items](docs/design/pool-counts.md) | Location and item counts per option, and the room left for filler |
| [Design: item randomization](docs/design/item-randomization.md) | Locked items, the starting pool, and its room for filler (M13) |
| [Design: which checks need items](docs/design/item-logic-review.md) | Logic review for item randomization: every challenge sorted by the items it needs |
| [Logic](data/logic.txt) | Every location's, environment's and ending's requirements (source of truth since M11) |
| [Roadmap](docs/roadmap.md) | Milestones, unscheduled ideas, known issues, risks, decisions log |
| [Development guide](docs/development.md) | Building, deploying, launching, dumping game data, and running Archipelago locally |

[`data/achievements_snapshot.csv`](data/achievements_snapshot.csv) was the first look at the
challenges, extracted from the installed game (`RoR2.dll`, 2026-10-15): 205 challenges with their
unlock rewards and tracker metadata. The build now works from the full game dump instead.

## Repository layout

```
apworld/ror2_challenges/   Python world package (zipped into .apworld)
client/                    C# BepInEx plugin (netstandard2.1)
tools/                     Data-pipeline scripts (game dump → apworld tables)
data/                      Generated and hand-curated data (game dump, logic.txt, logic overrides, ID registry)
docs/                      Research and design docs
```
