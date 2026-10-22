# M8 playtest: choosing your next stage

New seed needed (catalog `m8-1`). Environment shuffle off makes it quick to see many seers.

## 1. Generate and host

Teleporter seers:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "next_stage_choice: teleporter_seers; environment_shuffle: false; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

Bazaar seers: the same with `next_stage_choice: bazaar_seers`.

## 2. What to test

**Teleporter seers**

- [ ] When the teleporter finishes charging, chat says seers appeared, and there is one free
      Lunar Seer per environment of the next tier around it. They stand on the ground and can be
      reached (tell me if any end up in a wall or floating).
- [ ] Buying a seer, then using the teleporter, takes you to that environment.
- [ ] Not buying one: the teleporter takes you to a random environment of the next tier.
- [ ] Only one environment on the next tier: no seers.
- [ ] Primordial Teleporter (tier 5): no seers.
- [ ] The Bazaar's two seers can't be used.
- [ ] Titanic Plains / Distant Roost layouts vary; after a loop, night variants (Viscous Falls,
      Disturbed Impact, Iron Auroras, ...) are offered as the game normally would.

**Bazaar seers**

- [ ] The Bazaar's seers are free, one per environment of the next tier, plus Gilded Coast (and
      Commencement after a tier-5 stage) when unlocked. Extra seers stand in a row beside the
      usual two.
- [ ] Buying one and taking the Bazaar's exit portal goes there.
- [ ] Teleporters elsewhere don't get seers.

## 3. Report back

Anything odd, especially seer placement.

## Results (2026-10-21, played by the user)

With environment shuffle off, everything worked (seers also appear around the Primordial Teleporter
when it is set to the planet, not the moon). Stage-tier shuffle worked too. With environment
shuffle on:

| Finding | Fix |
|---|---|
| Two stage-1 environments but no stage 2: no seers | Seers only offered the next tier. When none is unlocked, they now offer the stage-1 environments the run loops back to (and say so). |
| An environment unlocked during the stage: no seers | Seers were placed once, when the teleporter charged, and only when there were at least two choices. Now an environment received after charging rebuilds them, and a single choice also gets a seer. |

Checked in game (automated): with only Titanic Plains unlocked, one loop-back seer; after the
server sent Abandoned Aqueduct mid-stage, the seers were rebuilt for it.

## Retest

- [ ] Only stage-1 environments unlocked: seers for them, with the loop-back message.
- [ ] Receive a next-stage environment after the teleporter charged: the seers update.

**Retest result (2026-10-21, played by the user):** everything works as expected.
