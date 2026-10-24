# M10b playtest: traps

New seed needed (catalog `m10-2`). A high trap share makes them come quickly.

## 1. Generate and host

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "trap_percentage: 100; environment_shuffle: false; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

Traps come from the multiworld, so in a solo seed you'll find them in your own checks. To test one
trap on demand, use `ap_dev_trap <id>` in the console (`mountain`, `combat`, `pest_control`,
`artifact`, `order`, `time_warp`, `heresy`, `hex`, `invalidation`).

## 2. What to test

- [ ] A trap received in a run springs 3 seconds later, with no warning first; a chat line after
      it fires says what it did.
- [ ] A trap received outside a run (or in the Bazaar / Computational Exchange): it waits, then
      springs about 10 seconds into your next normal stage. `ap_traps` lists waiting traps.
- [ ] Mountain Trap: the teleporter shows an extra Mountain stack; after the teleporter started it
      waits for the next stage.
- [ ] Combat Trap: a group of one monster kind spawns near you.
- [ ] Pest Control: a swarm of Blind Pests.
- [ ] Artifact Trap: an artifact turns on for this stage and is off again on the next.
- [ ] Order Trap, Time Warp, Hex Trap, Invalidation Trap do what they say.
- [ ] Heresy Trap: a Heresy item for this stage only.
- [ ] Reconnecting doesn't fire traps again.

## 3. Report back

Traps that feel too weak or too strong, and anything that misfires.

## Results (2026-10-23, played by the user)

Everything worked. Feedback, all applied: no in-game warning before a trap springs (the delay
gives the sender a moment to warn you instead), the Invalidation Trap lasts 10 seconds, and the
default weights changed (Combat, Time Warp, Pest Control 15; Heresy 12; Mountain, Artifact 10;
Hex, Invalidation 8; Order 3).

