# M3 playtest: full catalog and environment gating

This build replaces the M2 test seed format, so an M2 seed won't connect any more (the mod
reports an incompatible catalog). Each seed needs its own blank profile.

## 1. Fresh `Archipelago` profile

As in M2: launch with the **ROR2Challenges-Dev** r2modman profile, open **Profile** on the
title screen, delete the current `Archipelago` profile (it's bound to the M2 seed), and create a
new one named exactly `Archipelago`. Backups of every profile are made at each launch.

## 2. Generate and host

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 2
```

This is a base-game seed with default options: environment shuffle on, boss checks on, every
challenge category except skins, and grind challenges holding no progression.

## 3. Connect

`ap_connect localhost:38281 Player` in the console (Ctrl+Alt+`). You start with one stage-1
environment. `ap_envs` lists what's unlocked and what's locked.

## 4. What to test

**Environment gating (the main new feature)**

- [ ] Every run starts on your one unlocked stage-1 environment.
- [ ] After the first teleporter, if no stage-2 environment is unlocked, chat says so and you
      **loop back** to stage 1. Normally you go to an unlocked stage-2 environment.
- [ ] A Bazaar (blue) portal: if Bazaar Between Time is locked, entering it says *"This portal
      leads to …, which you haven't unlocked yet"* and nothing happens. The teleporter still works.
- [ ] Once you receive an environment (`[AP] Received Environment: …`), it becomes reachable.
- [ ] If you reach Sky Meadow without Commencement, the Primordial Teleporter should send you to
      stage 1 instead (*"Commencement is locked; heading to …"*).
- [ ] If you get to the Bazaar, its seers only show unlocked environments.

**Bosses**

- [ ] A teleporter boss gives `[AP] Boss check: Defeat <boss>` the first time.
- [ ] Mithrix gives **one** boss check, after the last phase, not three.

**Wins and goal**

- [ ] A win with an accepted ending sends "Win as <survivor>". Defaults accept Mithrix,
      Obliteration and the Twisted Scavenger in the base game.

**General**

- [ ] Received skills, items and survivors still apply as in M2.
- [ ] Challenges outside the seed (skins by default) complete without giving anything.

## 5. Helpful commands

| Command | Use |
|---|---|
| `ap_status` | Connection, progress, environment count |
| `ap_envs` | Unlocked and locked environments |
| Server window: `/send Player "Environment: Abandoned Aqueduct"` | Hand yourself an environment to test gating |

## 6. Report back

Anything odd, especially stuck runs, portals that should or shouldn't open, and wrong boss
checks. "Read the log" works too.
