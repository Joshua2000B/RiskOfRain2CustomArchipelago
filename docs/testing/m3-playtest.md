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

## Results (2026-10-16, played by the user)

| Finding | Cause | Fixed in M3.1 |
|---|---|---|
| 5 checks at the start (artifact trials), plus Distant Roost from one of them | Artifact trials count *owning* the artifact, and precollected artifacts were granted | Trials now count only when the game hands out the artifact |
| "Looping back to Distant Roost" but went to Titanic Plains | The game picks the next stage several times per stage, and the message came from an early pick | The message fires when leaving, with the real destination |
| Wetland Aspect received mid-stage, but the teleporter still looped back | The next stage was picked at stage start | Re-picked as soon as an environment arrives |
| "No stage 3" message right after arriving on stage 2 | Same early pick | Same fix |
| N'kuhana altar had no skeleton | The game hides challenge objects once their reward is unlocked, and the reward had arrived as an item | Hidden only once the challenge is done |
| MUL-T: Gotcha! in logic before any stage-3 environment | "Reached Stage 3" meant "finished stage 2", and Imp Overlord spawns from stage 3 | Event meaning fixed, and Gotcha! now depends on an Imp Overlord being meetable |
| Defeat Grandparent was needed for Sky Meadow | Same event bug | Kill logic now comes from spawn data |
| Virtual portal said "Solutional Haunt" | That portal really goes there: there are two access-node portal versions | Message was right; recorded for DLC3 logic |
| Boss kills only from teleporters? | The tracker counted any champion death; logic assumed teleporter bosses | Kill checks count any enemy, anywhere; logic uses all spawn sources |

## Retest after M3.1

Use a **new** seed and the blank `Archipelago` profile (it was reset after automated testing).

- [x] No checks fire at connect. Receiving `Artifact: X` doesn't complete "Trial of X".
- [x] `[AP] Kill check: Defeat <monster>` on the first kill of each monster type, including
      non-boss enemies and bosses killed away from the teleporter.
- [x] Mithrix gives one kill check (after the last phase).
- [x] Receive a stage-2 environment mid-stage (use `/send` from the server window). The
      teleporter goes there instead of looping, with no wrong message.
- [x] Loop-back message only when you actually loop, naming the stage you arrive on.
- [x] Challenge objects still appear after their reward arrives: Altar to N'kuhana (Her
      Concepts), Artificer's cell (Pause.), the broken robot (Power Plant).
- [ ] If you reach Bulwark's Ambry, completing a trial sends "Trial of X".

**Retest result (2026-10-17, played by the user):** everything enabled worked. No checks at
connect, monsters gave kill checks, only Mithrix's final phase counted, an environment received
mid-stage was used, loop-back messages were correct, and challenge objects appeared after their
rewards arrived. A real artifact trial in Bulwark's Ambry is still untested.
