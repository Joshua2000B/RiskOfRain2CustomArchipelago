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

## Results (2026-10-17, played by the user)

| Finding | Fix |
|---|---|
| Clean Shot never completed (bosses died fast) | It timed from stage start (the boss group exists from then; the log said 108 s and 159 s). It now times from the first boss spawning. |
| Crowd Control works but is close to "Multikill!" | 20 enemies within 5 s for now; revisit later |
| Standard Issue, Marked Prey work and feel good | — |
| Pilgrimage works; dying and reviving would be nicer but less consistent | Now 5 **different kinds** of shrines in a run |
| Fleet Commander too easy | Now 10 drones or turrets at once |
| The Eye portal after the Solus Wing is the only way out of Solutional Haunt, and was refused without the Computational Exchange | A locked portal that is the only way forward now takes you to the next stage |
| The Ritual portal after a Shrine of Descent (the teleporter burns out) had the same softlock | Same fix (a burned-out teleporter doesn't count as a way out) |
| The Anima portal from a Ritual Gong wasn't gated | The three Winnowings are one item, **Environment: Winnowings**, like Bulwark's Ambry |

## Retest

New seed needed (the catalog changed). Same command as above.

- [ ] Clean Shot: kill a teleporter boss within 30 s of it spawning. The log shows
      `Teleporter boss defeated N s after it appeared`.
- [ ] Pilgrimage counts kinds: two Shrines of Chance count once. `ap_challenges` shows the count.
- [ ] Fleet Commander at 10, Crowd Control at 20.
- [ ] Without the Computational Exchange: beat the Solus Wing, take the Eye portal. Chat says it
      takes you to the next stage instead, and it does.
- [ ] Without Soulbound Threshold: do a Shrine of Descent event, take the Ritual portal. Same.
- [ ] Without Winnowings: a Ritual Gong's Anima portal is refused (the teleporter still works).
      With `/send Player "Environment: Winnowings"` it works.
- [ ] Where did you find the Ritual Gong? Logic assumes any stage; tell me if it needs something.

**Retest result (2026-10-17, played by the user):** Clean Shot worked (lowered to 10 s afterwards
to make it harder). The Eye and Ritual portal softlocks are fixed, and the Anima portal is gated
behind Environment: Winnowings. The Ritual Gong has fixed spots: Damp Caverns, Tenebrous Quagmire,
Lurid Basilica, Bazaar Between Time, Wetland Aspect, Aphelian Sanctuary, Scorched Acres, Abyssal
Depths, Sundered Grove and Helminth Hatchery; logic now uses those. Noticed: a monster dying by any
cause (e.g. at a Void Seed) gives its kill check; noted for later review in the roadmap.
