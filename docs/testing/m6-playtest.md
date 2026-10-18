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

- With most kinds locked, the director spends its credits on normal Chests: the automated test
  had **17 Chests** on stage 1. Too generous? I can scale the director's credits down by the
  share of locked kinds instead.
- Fans: does a locked fan cut off part of any map?

## 4. Report back

Anything odd, especially interactables that still spawn while locked, ones that never come back
after you receive them, and missing checks.
