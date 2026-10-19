# M6 playtest: interactable shuffle

New seed needed (catalog `m6-1`); use a blank `Archipelago` profile.

## 1. Generate and host

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "interactable_shuffle: true"
```

Add the DLC options to test DLC interactables (Halcyon Shrines, drones, Access Nodes, the Ritual
Gong, the Ancient Sepulcher, Void Seeds).

## 2. What to test

**Blocking**

- [ ] At first, stages have only normal Chests (and the teleporter): no shrines, drones,
      printers, barrels, multishops, large or legendary chests, Newt Altars, ...
- [ ] `ap_interactables` shows what's unlocked and what's standing in the current stage. The
      line "seen but not shuffled" should only list things that are meant to stay (Chest,
      Teleporter, portals, ...). Tell me anything else that shows up there.
- [ ] Receiving an interactable (server window: `/send Player "Interactable: Shrine of Chance"`)
      makes it spawn from the next stage on.
- [ ] Guaranteed spots stay empty while locked: Newt Altars, the Ritual Gong, the Timed Security
      Chest on Rallypoint Delta, the Cauldrons in the Bazaar, Access Nodes, Fans.

**Locations**

- [ ] The first use of each kind gives `[AP] Interactable check: Use <kind>` (or Open / Repair).
      Multishop terminals count for their shop.
- [ ] Clearing a Void Seed's camp gives "Defeat a Void Seed".

**Logic**

- [ ] Nothing in logic asks for something you can't do. In particular, ending a run is only in
      logic once you have Large and Legendary Chests, the three Multishops and Equipment Barrels.

## 3. Questions while you play

- Locked kinds still use up the director's credits (nothing spawns in their place), so chest
  counts should look normal (the automated test had 7 on stage 1). Does the item flow feel right?
- Fans: does a locked fan cut off part of any map?

## 4. Report back

Anything odd, especially interactables that still spawn while locked, ones that never come back
after you receive them, and missing checks.

## Results (2026-10-18, played by the user)

All four DLCs, interactable shuffle on.

| Finding | Fix |
|---|---|
| Opening a normal Chest didn't send a check | It wasn't a location by design; now "Open Chest" is one (no item, the Chest is never locked) |
| The Ritual Gong still spawned in the Bazaar and Damp Caverns | The gong has no name token or purchase component, so the sweep never saw it. Kinds can now be matched by component class, and the sweep looks at every interactable object. Checked in game: the gong (and the Bazaar's Cauldron) were removed on both. |
| The custom survivor challenges were checks without the random starter (Clean Shot gave Damage Chests) | They only exist with `starting_survivors: random_single` now |
| Void Potentials never appeared in a Void Seed's camp (they did in Void Locus) | A camp only gets a few picks, and the locked Void Cradles and Stalks used them up. Camps now leave locked kinds out of their list. Not seen in game yet (no Void Seed spawned during the automated check). |
| Chest counts | Look right |
| Fans | Can cut off parts of a map, but only chests or a Newt Altar are there: no logic effect |

## Retest

New seed (the catalog changed). Same command as above.

- [ ] Opening the first normal Chest sends "Open Chest".
- [ ] No Ritual Gong in the Bazaar or Damp Caverns until you have it, and it appears once you do.
- [ ] Without `starting_survivors: random_single`, there's no Standard Issue, Clean Shot, etc.
- [ ] With Void Seed and Void Potential (but not Void Cradle or Stalk), a cleared Void Seed camp
      has Void Potentials in it.

**Retest result (2026-10-18, played by the user):** everything worked.
