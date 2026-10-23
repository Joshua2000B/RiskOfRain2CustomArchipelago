# M9 playtest: default skills

New seed needed (catalog `m9-1`). Use a new blank profile named "Archipelago". The challenge
list, decisions and how each tracker reads its task are in
[skill-challenges.md](../design/skill-challenges.md).

## 1. Generate and host

Lock only:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "default_skill_lock: true; environment_shuffle: false; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

Then shuffle (`default_skill_shuffle: true`) and both together, if you have time.

## 2. What to test

**Loadout**

- [ ] Character select: each survivor has only its starting skills; the others show the lock
      icon and "Received from Archipelago". `ap_skills` lists the same.
- [ ] Acrid starts with Poison or Blight, Acolyte with Grace or Favor, Operator with one drone
      (the same in both drone slots).
- [ ] Captain: all four beacons locked, and the Orbital Supply Beacon can't be used in a run.
- [ ] MUL-T: both primary slots hold the same primary until a second one arrives.
- [ ] Your main profile still has everything unlocked (just look at a survivor's loadout).

**In a run**

- [ ] Locked skills show the "lost connection" icon and do nothing.
- [ ] A skill received mid-run works at once (send one with `/send Player "Skill: Commando - Phase Round"`).
- [ ] After receiving a skill, you can pick it in the loadout for the next run.

**Challenges** (try a handful; each only counts as its survivor; `ap_challenges` shows progress)

- [ ] Easy ones: Line Them Up (Commando, 4 kills in 0.5 s), If You Want Something Done...
      (Engineer, a stage without turrets), Hold the Line (Enforcer, a stage without damage),
      Strategic Strike (Captain, teleporter boss from 50 m).
- [ ] The `verify` ones if you get the chance: Buckshot (pot or fuel cell kill), Recurse,
      Hallowed (leave a Winnowing through its exit), Need a Lift? (Transport Drones).

## 3. Report back

Anything that looked locked or unlocked when it shouldn't, and any challenge that didn't count
(or counted too early).
