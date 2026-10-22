# Risk of Rain 2 — Challenge Randomizer for Archipelago

> apworld: `ror2_challenges`. See the [decisions log](docs/roadmap.md#decisions-log).
>
> **Safety:** the mod only ever acts on an in-game profile named `Archipelago`. It never grants
> Steam achievements, and it backs up all profiles at startup.

A custom [Archipelago](https://archipelago.gg) integration for Risk of Rain 2. It
focuses on the game's **challenges** (achievements) instead of chest drops:

- **Locations (checks)** are the in-game challenges ("Pause.", "Warrior", "Huntress: Finishing
  Touch", …), the first kill of each boss, and winning a run with each survivor.
- **Items** are what those challenges normally unlock (survivors, skills, skins, item and
  equipment unlocks, artifacts), plus the **environments** you're allowed to travel to.
- **Goal:** win a run with *N* different survivors (configurable).
- Normal in-run item drops are **not** randomized. Chests, shrines and printers work as usual, but
  only items you've unlocked through Archipelago can drop.

Kindasneaki's [Archipelago.RiskOfRain2](https://github.com/kindasneaki/Archipelago.RiskOfRain2)
already has "Classic" and "Explore" modes. This project is a separate game in Archipelago with its
own apworld and its own BepInEx client mod.

## Status

Milestones M1–M4 are done and playtested: the full catalog generated from the game (205
challenges, 6 custom challenges, 86 first-kill checks and 20 survivor wins as locations;
survivors, skills, item unlocks, artifacts, skins and 41 environments as items), environment
gating, all four DLCs, a DLC check, and a random starting survivor. M5 (goal parts: survivor wins,
final bosses, exploration; optional visit checks) is done and playtested. M6 (interactable shuffle)
is done and playtested. M7 (stage-tier shuffle) is done and playtested. M8 (choosing your next stage) is done and
playtested. Next: M9, default skill lock and shuffle. The
[roadmap](docs/roadmap.md) lists the milestones after it.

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
| [Design: default skills](docs/design/skill-challenges.md) | M9 proposals: default skill lock and shuffle, one custom challenge per default skill |
| [Design: interactable shuffle](docs/design/interactables.md) | M6 draft: which interactables become items, how spawns are blocked, logic |
| [Roadmap](docs/roadmap.md) | Milestones, unscheduled ideas, known issues, risks, decisions log |
| [Development guide](docs/development.md) | Building, deploying, launching, dumping game data, and running Archipelago locally |

The challenge catalog in [`data/achievements_snapshot.csv`](data/achievements_snapshot.csv) was
extracted from the installed game (`RoR2.dll`, 2026-10-15): 205 challenges with their unlock
rewards and tracker metadata.

## Planned repository layout

```
apworld/ror2_challenges/   Python world package (zipped into .apworld)
client/                    C# BepInEx plugin (netstandard2.1)
tools/                     Data-pipeline scripts (game dump → apworld tables)
data/                      Generated and hand-curated data (catalogs, logic overrides, ID registry)
docs/                      Research and design docs
```
