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

## Results (2026-10-23, played by the user)

The lock worked in general. Fixed afterwards (details in
[skill-challenges.md](../design/skill-challenges.md#playtest-fixes-2026-10-23)): loadout screen
flashing and lag; Acrid started with Blight; Operator now starts with no drone under the lock;
shuffle-only Captain, MUL-T and Operator now get two different skills; challenge names now read
"Survivor: Challenge"; High Roller, Short Circuit, Toxic Waste and Highly Trained didn't count;
console spam as Captain; Multitool and Lockdown replaced by Toolbox and Hold the Fort.

## Retest

New seed needed (the start rules changed).

- [ ] Loadout screen: no flashing or lag.
- [ ] Lock only: Acrid starts with Poison; Operator with no drone (none follows you in the run),
      and a drone skill sent mid-run brings its drone.
- [ ] Shuffle only: Captain, MUL-T and Operator start with two different skills, one in each slot.
- [ ] Playing Captain: no "SupplyDrop1Skill's max stock" spam in the console.
- [ ] Challenges: High Roller (3 Chance wins in a row, any shrines), Short Circuit / Toxic Waste
      (spawned elites are fine), Highly Trained (any phase, both sniper secondaries), Toolbox, Hold
      the Fort.

Retest results (2026-10-23): everything else worked. Short Circuit counted after 3 or 4 kills and
Hold the Fort never counted; both fixed (see the design doc). For Short Circuit, the BepInEx log
now shows each counted kill ("Challenge progress: Loader: Short Circuit 3/5 ...").

- [ ] Short Circuit counts exactly 5 Overloading kills.
- [ ] Hold the Fort counts when you stay in the zone the whole event.

