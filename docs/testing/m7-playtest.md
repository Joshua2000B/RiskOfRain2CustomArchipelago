# M7 playtest: stage-tier shuffle

New seed needed (catalog `m7-1`); use a blank `Archipelago` profile.

## 1. Generate and host

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "stage_tier_shuffle: true; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

The tiers are in the spoiler (inside the seed zip, `AP_*_Spoiler.txt`, section "Stage tiers").

## 2. What to test

**Layout**

- [ ] Runs start on a tier-1 environment of the spoiler (your starting environment).
- [ ] Each teleporter leads to an unlocked environment of the next tier in the spoiler (or loops
      back when none is unlocked). Looped variants still show up after a loop (e.g. Iron Auroras).
- [ ] Environments on tier 5 have the Primordial Teleporter (to Commencement); Sky Meadow on
      another tier has a normal one.
- [ ] Reformed Altar, Treeborn Colony / Golden Dieback and Conduit Canyon stay at their usual tiers.

**Tier-based rules (in every seed)**

- [ ] The Celestial Portal only opens on tier-3 environments, after the first loop.
- [ ] An Access Node on tiers 1-3 opens Conduit Canyon, on tiers 4-5 Solutional Haunt.

**Logic**

- [ ] Monsters, interactables and challenges that need a certain stage show up as logic expects
      with the new layout (for example a stage-4 monster appearing on a moved tier-4 environment).

## 3. Report back

Anything odd, especially a teleporter going to the wrong tier or the wrong teleporter type.

## Results (2026-10-18, played by the user)

Environment shuffle off, so every stage was open. Everything worked except one route:

| Finding | Fix |
|---|---|
| Sulfur Pools (tier 2) → Access Node → Conduit Canyon (third stage) → Celestial Portal → A Moment, Fractured → its exit led to Helminth Hatchery, a tier-2 stage | Conduit Canyon's exit was picked from its vanilla destinations (Sky Meadow, Helminth Hatchery), not by tier, and hidden realms keep the pick made before them. Now Conduit Canyon counts as the stage after the one you came from (from tier 2 it acts as tier 3, so the next stage is tier 4), and every exit to "the next stage" is checked against the tier after the last normal-path stage. |

## Retest

- [ ] The same kind of route: tier-2 stage → Access Node → Conduit Canyon → (Celestial Portal →
      A Moment, Fractured →) a tier-4 environment. The log says "next stage after tier 3 corrected"
      if the game picked something else.
- [ ] From a tier-3 stage, Conduit Canyon leads to tier 5 (as in vanilla).

**Retest result (2026-10-18, played by the user):** fixed. (No Access Node spawned on stage 2, so the Conduit Canyon portal was spawned with `spawn_interactable iscHardwareProgPortal`; the Access Node has no spawn card.)
