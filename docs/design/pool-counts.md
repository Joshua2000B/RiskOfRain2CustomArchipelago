# Locations vs items

How many locations and items each option adds, to see how much room the item pool has for new
ideas. Counted 2026-12-24 with catalog `m15-6` (game 1.5.1; `m15-7` and `m15-8` only change logic). To recount after a catalog or option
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
| Default, base game | 176 | 126 | 0 | **50** |
| Default, all DLCs | 295 | 183 | 0 | **112** |
| Max, base game | 331 | 199 | 11 | **121** |
| Max, all DLCs | 632 | 319 | 62 | **251** |
| Max, all DLCs, `skins: start_with_all` | 632 | 319 | 0 | **313** |
| Max, all DLCs, Default Skill Shuffle without the Lock | 632 | 255 | 62 | **315** |

"Max" means every option that adds locations or items is at its largest:
- Starting Survivors `random_single`, Environment Shuffle, Interactable Shuffle;
- all five challenge categories, no excluded tags, Grind Challenges `normal`;
- all five kill checks, Visit Checks and Stage Complete Checks with Split Variants;
- Newt Altar Checks `per_environment`, Artifact Code Checks, the Newt Shop;
- Default Skill Lock and Shuffle, Skins `fill`.

At the default 25% traps, the max all-DLC seed has 63 traps and 188 filler.

Options that change no counts:
- Goal, stage-tier shuffle, monster shuffle, next stage choice, difficulty, logic difficulty, music, DeathLink and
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
| Use each interactable kind | Interactable Shuffle | off | 45 | 79 |
| Use a Newt Altar anywhere | Interactable Shuffle, with Newt Altar Checks `single` | off | (1) | (1) |
| Use a Newt Altar in each environment | Newt Altar Checks: `per_environment` | off | 11 | 24 |
| Extra Newt Altars for variants | Split Variants (with `per_environment`) | off | +2 | +6 |
| Visit each environment | Visit Checks | off | 18 | 43 |
| Extra visits for variants | Split Variants (with Visit Checks) | off | +2 | +9 |
| Complete each stage | Stage Complete Checks | on | 12 | 30 |
| Extra stages for variants | Split Variants (with Stage Complete Checks) | off | +2 | +6 |
| Reach each accepted ending | always | on | 3 | 7 |
| Enter each artifact code | Artifact Code Checks | off | 13 | 15 |
| Buy from each Newt Shop stand | Newt Shop | off | 3 | 9 |
| **Total with everything on** | | | **331** | **632** |
| **Total with the defaults** | | | **176** | **295** |

With all DLCs, Visit Checks gives 43 checks: 40 environments and the three Winnowings, each with a visit of its own.
Split Variants adds 9 for the other variants.

**Tags remove challenges from the rows above.** All-DLC counts:

| Tag | Removed by | Default | Challenges | From |
|---|---|---|---:|---|
| `online` | Excluded Challenge Tags | excluded | 2 | 1 general, 1 skill |
| `dying` | Excluded Challenge Tags | excluded | 3 | general |
| `monsoon` | Excluded Challenge Tags, or a Forced Difficulty below Monsoon | kept | 22 | 20 skins, 2 general |
| `long_run` | Excluded Challenge Tags | kept | 10 | 5 skills, 4 general, 1 default skill |
| `luck` | Excluded Challenge Tags | kept | 7 | 4 general, 3 default skill |
| `grind` | Grind Challenges: `remove` | kept, filler only (`no_progression`) | 13 | 8 general, 4 skills, 1 survivor unlock |

The default's 295 locations are the all-DLC rows minus the 5 `online` and `dying` challenges.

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
| Interactables | Interactable Shuffle | off | 37 | 66 |
| Default skills (with the Lock) | Default Skill Lock | off | +35 | +65 |
| Default skills (Shuffle only) | Default Skill Shuffle without the Lock | off | +0 | +1 |
| **Items to place with everything on** | | | **199** | **319** |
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
| Interactable Shuffle | +80 | +66 | **+14** |
| Visit Checks | +43 | 0 | **+43** |
| + Split Variants | +9 | 0 | **+9** |
| Stage Complete Checks | +30 | 0 | **+30** |
| + Split Variants | +6 | 0 | **+6** |
| Newt Altar Checks: `per_environment` (one less with Interactable Shuffle) | +24 | 0 | **+24** |
| + Split Variants | +6 | 0 | **+6** |
| Artifact Code Checks | +15 | 0 | **+15** |
| Newt Shop | +9 | 0 | **+9** |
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
- **Largest room:** with every option on there are 251 free slots (313 with skins at the start).
  A default all-DLC seed has 112.
- **Base game only:** about half the room in every setup.
