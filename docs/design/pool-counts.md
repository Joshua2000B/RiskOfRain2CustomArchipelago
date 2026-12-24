# Locations vs items

How many locations and items each option adds, to see how much room the item pool has for new
ideas. Counted 2026-12-24 with catalog `m14-12` (game 1.5.1). To recount after a catalog or option
change:

```
../Archipelago/.venv/Scripts/python.exe tools/pool_counts.py          # the summary below
../Archipelago/.venv/Scripts/python.exe tools/pool_counts.py --json   # per category and item kind
```

"Base game" means no DLC options; "All DLCs" means all four. Every location holds one item, so
**free slots = locations − items that must be placed**. Free slots hold skins (with `skins: fill`)
and then filler and traps.

## Summary

These counts are without item randomization; [item randomization](item-randomization.md#room-for-filler)
has its own table (`pool_counts.py` prints both).

| Option set | Locations | Items to place | Skins | Filler + traps |
|---|---:|---:|---:|---:|
| Default, base game | 172 | 126 | 0 | **46** |
| Default, all DLCs | 283 | 183 | 0 | **100** |
| Max, base game | 300 | 200 | 11 | **89** |
| Max, all DLCs | 568 | 320 | 62 | **186** |
| Max, all DLCs, `skins: start_with_all` | 568 | 320 | 0 | **248** |
| Max, all DLCs, Default Skill Shuffle without the Lock | 568 | 256 | 62 | **250** |

"Max" means every option that adds locations or items is at its largest:
- Starting Survivors `random_single`, Environment Shuffle, Interactable Shuffle;
- all five challenge categories, no excluded tags, Grind Challenges `normal`;
- all five kill checks, Visit Checks and Stage Complete Checks with Split Variants;
- Default Skill Lock and Shuffle, Skins `fill`.

At the default 25% traps, the max all-DLC seed has 46 traps and 140 filler.

Options that change no counts:
- Goal, stage-tier shuffle, next stage choice, difficulty, logic difficulty, music, DeathLink and
  Challenge Lunar Coins;
- the trap percentage, which only splits the filler slots.

## Locations

| Locations | Turned on by | Default | Base game | All DLCs |
|---|---|---|---:|---:|
| Win as each survivor | always | on | 11 | 20 |
| Item and equipment unlocks | Challenge Categories: `general` | on | 43 | 44 |
| Survivor unlocks | Challenge Categories: `survivor_unlocks` | on | 9 | 14 |
| Custom challenges for survivors that start unlocked | `survivor_unlocks` + Starting Survivors: `random_single` | off | 2 | 6 |
| Skill challenges | Challenge Categories: `skills` | on | 39 | 65 |
| Skin challenges | Challenge Categories: `skins` | off | 11 | 62 |
| Artifact trials | Challenge Categories: `artifacts` | on | 18 | 20 |
| Default-skill challenges | Default Skill Lock or Default Skill Shuffle | off | 41 | 73 |
| Defeat normal monsters | Kill Checks: `normal_monsters` | on | 21 | 43 |
| Defeat teleporter bosses | Kill Checks: `normal_bosses` | on | 11 | 16 |
| Defeat special monsters | Kill Checks: `special_monsters` | on | 3 | 16 |
| Defeat special bosses | Kill Checks: `special_bosses` | on | 5 | 13 |
| Defeat an elite of each type | Kill Checks: `elites` | on | 6 | 12 |
| Use each interactable kind | Interactable Shuffle | off | 47 | 81 |
| Visit each environment | Visit Checks | off | 18 | 41 |
| Extra visits for variants | Split Variants (with Visit Checks) | off | +2 | +11 |
| Complete each stage with a teleporter | Stage Complete Checks | on | 11 | 25 |
| Extra stages for variants | Split Variants (with Stage Complete Checks) | off | +2 | +6 |
| **Total with everything on** | | | **300** | **568** |
| **Total with the defaults** | | | **172** | **283** |

With all DLCs, Split Variants gives 52 visit checks: the 40 environments other than the Winnowings,
plus 12 variant visits (the three Winnowings among them). Without it there are 41, with one visit
for all three Winnowings.

**Tags remove challenges from the rows above.** All-DLC counts:

| Tag | Removed by | Default | Challenges | From |
|---|---|---|---:|---|
| `online` | Excluded Challenge Tags | excluded | 2 | 1 general, 1 skill |
| `dying` | Excluded Challenge Tags | excluded | 3 | general |
| `monsoon` | Excluded Challenge Tags, or a Forced Difficulty below Monsoon | kept | 22 | 20 skins, 2 general |
| `long_run` | Excluded Challenge Tags | kept | 10 | 5 skills, 4 general, 1 default skill |
| `luck` | Excluded Challenge Tags | kept | 7 | 4 general, 3 default skill |
| `grind` | Grind Challenges: `remove` | kept, filler only (`no_progression`) | 13 | 8 general, 4 skills, 1 survivor unlock |

The default's 283 locations are the all-DLC rows minus the 5 `online` and `dying` challenges.

## Items

| Items | Turned on by | Default | Base game | All DLCs |
|---|---|---|---:|---:|
| Environments | Environment Shuffle (you start with one stage-1 environment) | on | 17 | 40 |
| Survivors with an unlock challenge | always | on | 9 | 14 |
| Survivors that normally start unlocked | Starting Survivors: `random_single` (one is your starter) | off | +1 | +5 |
| Item unlocks | always | on | 30 | 30 |
| Equipment unlocks | always | on | 13 | 14 |
| Skills | always | on | 39 | 65 |
| Artifacts | always | on | 18 | 20 |
| Interactables | Interactable Shuffle | off | 38 | 67 |
| Default skills (with the Lock) | Default Skill Lock | off | +35 | +65 |
| Default skills (Shuffle only) | Default Skill Shuffle without the Lock | off | +0 | +1 |
| **Items to place with everything on** | | | **200** | **320** |
| Skins | Skins: `fill` (only into free slots) | off | 11 | 62 |

- **The Default Skill rows** count the regular and default skill items together. Each seed's
  random starting skills go to the starting inventory, so with the Lock the pool holds 74 (base)
  or 130 (all DLCs) skill items. The starting skills (about 12 in the base game, 22 with all DLCs)
  aren't counted.
- **The Shuffle only row:** each slot's random starting skill leaves the pool, about as many as the
  default skills that join it.
- **"Always" items can move to the start.** When there aren't enough locations, artifacts, then
  skills, item and equipment unlocks move to the starting inventory instead of failing the seed.
  So the always-on items cost room but never block a seed.

## Net room per option (all DLCs)

How each option changes the free slots, from the tables above:

| Option | Locations | Items | Net free slots |
|---|---:|---:|---:|
| Environment Shuffle | 0 | +40 | **−40** |
| Interactable Shuffle | +81 | +67 | **+14** |
| Visit Checks | +41 | 0 | **+41** |
| + Split Variants | +11 | 0 | **+11** |
| Stage Complete Checks | +25 | 0 | **+25** |
| + Split Variants | +6 | 0 | **+6** |
| Default Skill Lock (with or without Shuffle) | +73 | +65 | **+8** |
| Default Skill Shuffle alone | +73 | +1 | **+72** |
| Starting Survivors: `random_single` | +6 | +5 | **+1** |
| Skin challenges, Skins: `fill` | +62 | +62 | **0** |
| Skin challenges, Skins: `start_with_all` | +62 | 0 | **+62** |
| All five kill checks | +100 | 0 | **+100** |
| No excluded tags (adds `online` and `dying`) | +5 | 0 | **+5** |

**Takeaways for new ideas:**
- **Locations without items:** kill checks, visit checks, Stage Complete checks and skin challenges
  (with skins given at the start) are where the room comes from.
- **Options that pay for themselves:** Interactable Shuffle, random_single and the Default Skill
  Lock add about as many items as locations.
- **Largest room:** with every option on there are 186 free slots (248 with skins at the start).
  A default all-DLC seed has 100.
- **Base game only:** about half the room in every setup.
