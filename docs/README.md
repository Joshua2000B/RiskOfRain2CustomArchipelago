# Developer docs

For playing, start with the [main README](../README.md), [what gets randomized](randomization.md) and
[every check and item](checks-and-items.md).

The rest of this folder is working notes from building the randomizer. The research and playtest notes are kept as
they were written, so older ones can describe things that changed later. The [roadmap](roadmap.md) says what was
built when, and what's next.

| Doc | What it covers |
|---|---|
| [Development guide](development.md) | Building, deploying, launching, dumping game data, and running Archipelago locally |
| [Roadmap](roadmap.md) | Milestones, unscheduled ideas, known issues, risks, decisions log |
| [Logic](../data/logic.txt) | Every location's, environment's and ending's requirements (the source of truth) |
| [Design: overview](design/overview.md) | The mode, the player experience, the architecture, and the key decisions |
| [Design: apworld](design/apworld.md) | Items, locations, logic, options, goal, slot data, IDs |
| [Design: client mod](design/client-mod.md) | The BepInEx plugin: profile strategy, hooks, checks, unlocks, stage gating, sync |
| [Design: data pipeline](design/data-pipeline.md) | Generating item and location tables from the game itself |
| [Design: default skills](design/skill-challenges.md) | Default skill lock and shuffle, one custom challenge per default skill |
| [Design: interactable shuffle](design/interactables.md) | Which interactables become items, how spawns are blocked, logic |
| [Design: item randomization](design/item-randomization.md) | Locked items, the starting pool, and its room for filler |
| [Design: which checks need items](design/item-logic-review.md) | Logic review for item randomization: every challenge sorted by the items it needs |
| [Design: music](design/music-randomizer.md), [traps](design/traps.md), [difficulty](design/difficulty.md) | The smaller features |
| [Design: locations vs items](design/pool-counts.md) | Location and item counts per option, and the room left for filler |
| [Proposals](design/proposals.md) and [their design](design/proposal-design.md) | Ideas for more checks, and how the picked ones were built |
| [Research: Archipelago](research/archipelago.md) | How Archipelago worlds, clients, the protocol, and `.apworld` packaging work |
| [Research: RoR2 modding](research/ror2-modding.md) | BepInEx, R2API, hooking, the toolchain, and how the game's achievement and unlock system works |
| [Research: existing RoR2 AP](research/existing-ror2-archipelago.md) | How the existing Risk of Rain 2 apworld and client mod work |
| [Playtest notes](testing/) | One file per milestone, and a code review |

## Repository layout

```
apworld/ror2_challenges/   The Archipelago world, in Python (zipped into the .apworld)
client/                    The BepInEx mod, in C#
data/                      Generated and hand-written data (game dump, logic.txt, logic overrides, ID registry)
docs/                      These docs
tools/                     Scripts: building the catalog, the .apworld and the check lists, testing seeds
```

[`data/achievements_snapshot.csv`](../data/achievements_snapshot.csv) was the first look at the challenges, extracted
from the installed game. The build now works from the full game dump instead.
