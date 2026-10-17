# M4 playtest: DLCs, random starter, custom challenges

This build needs a new seed (catalog `m4-1`); M3 seeds are refused. Use a blank `Archipelago`
profile: delete and recreate it on the title screen, as before.

## 1. Generate and host

All DLCs, random starting survivor:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 2 -Options "starting_survivors: random_single; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

If your M3 server is still running on port 38281, stop it first or add `-Port 38282` (and
connect to that port).

## 2. Connect

`ap_connect localhost:38281 Player`. You receive one random survivor and one stage-1 environment.
`ap_survivors` shows which survivors are unlocked.

## 3. What to test

**Random starter**

- [ ] Character select only offers your starter. Commando, Huntress, Railgunner, Seeker, Operator
      and Enforcer show as locked unless one of them is your starter.
- [ ] The preselected survivor is one you can play (not a locked Commando).
- [ ] Receiving a default survivor (server window: `/send Player "Survivor: Huntress"`) unlocks
      it in character select.

**DLC check**

- [ ] With every DLC on in the lobby: no expansion warning at run start.
- [ ] Turn one off in the lobby: the run start says the seed expects it.

**Custom challenges** (`ap_challenges` lists them with progress)

- [ ] Standard Issue: defeat 100 enemies in one run.
- [ ] Marked Prey: defeat 10 elites in one run.
- [ ] Clean Shot: defeat a teleporter boss within 30 s of it appearing. The log line
      `Teleporter boss defeated after N s` shows the time it measured.
- [ ] Pilgrimage: use shrines 5 times in one run.
- [ ] Fleet Commander: 3 drones or turrets at once.
- [ ] Crowd Control: 10 kills within 5 s.

Each one should say `Challenge complete: <name>` and send its check. Also tell me whether each
feels fair for any survivor; the numbers are easy to change.

**DLC access paths** (from the game code, not yet seen in play)

- [ ] A Halcyon shrine on a stage-1/2/3 environment opens the storm portal to Reformed Altar /
      Treeborn Colony / Prime Meridian; on stage 4–5 it opens a Gilded Coast portal.
- [ ] Reformed Altar's teleporter opens the storm portal onward.
- [ ] Access Node on the third stage of a loop → Conduit Canyon; otherwise → Solutional Haunt.
- [ ] Celestial Portal on the third stage of the second loop.
- [ ] Anything about the Computational Exchange, Neural Sanctum or Soulbound Threshold you come
      across.

## 4. Report back

Anything odd, especially survivors that are selectable when they shouldn't be, custom challenges
that don't fire, and portals that lead somewhere other than this list says.
