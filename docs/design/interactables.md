# Design: interactable shuffle (M6)

Status: **done** (playtested 2026-10-18). Option `interactable_shuffle`, off by default. Since M11
the logic of every "Use/Open/Repair X" check, and of challenges that need interactables, is in
`data/logic.txt`.

## The idea

- Only the normal **Chest** spawns from the start. Every other interactable kind is an
  Archipelago item (`Interactable: Shrine of Chance`, …) and **never spawns** until received:
  not from the director, not from a guaranteed spot in a scene, not from a special event.
- The **first use** of each kind is a location (`Use Shrine of Chance`, `Open Large Chest`,
  `Repair Gunner Drone`, …). One item and one location per kind keeps the pool balanced, and
  interactables can land in other players' worlds.
- Some interactables stay out of it, and some special ones (lockboxes, Lunar Buds, the Glass Frog, ...)
  are never locked but still a check (your lists, below).
- **Void Seed** is special: it is an item, it stops spawning until received, and its location is
  *defeating* a Void Seed (clearing its camp), not touching it.

## Is it possible? Yes, in three layers

| Spawn path | Examples | How it's blocked |
|---|---|---|
| The scene director's random picks | chests, shrines, drones, printers, barrels | The director keeps locked kinds in its card list. It pays for a pick before it tries to spawn it, and the spawn guard below refuses the spawn, so a locked pick uses up the same credits the real interactable would have. Unlocked kinds keep their normal counts. (A first version removed locked cards from the list, and the director spent the freed credits on normal Chests: 17 on stage 1 instead of about 7.) |
| Everything through `DirectorCore.TrySpawnObject` | the director's picks, Halcyon Shrine, Void Seed contents (its own card list) | A guard on `TrySpawnObject` refuses spawn cards of locked kinds. |
| Objects placed in the scene | Newt Altars, the Ritual Gong, guaranteed Legendary Chests, Fans, the Timed Security Chest, Access Nodes, the Cauldrons | When a stage starts (after the director has populated it), and again when objects appear later, the mod finds interactables of locked kinds and removes them. Access Nodes are the exception: the Access Node mission keeps a reference to its nodes and switches them all off when a teleporter starts charging, and a destroyed node made that throw before the teleporter boss was set up (no boss on any stage with a removed node; fixed 2026-10-29). Locked Access Nodes are moved 10,000 units below the map and switched off instead, and come back where they stood if their item arrives during the stage. |

**Recognizing a kind.** Almost every interactable carries a display-name token
(`SHRINE_CHANCE_NAME`, `CHEST2_NAME`, `DRONE_GUNNER_INTERACTABLE_NAME`, …), shared by its themed
variants (sandy/snowy shrines) and by scene-placed copies. The new dump section
`interactables` lists all 153 spawn cards with their tokens. Where the token isn't unique
(the common and uncommon 3D Printers share `DUPLICATOR_NAME`) or missing (multishops), the spawn
card or prefab name decides. Scene-only interactables (Newt Altar, Access Node, Ritual Gong,
Fan, Timed Security Chest, Cauldron, Wandering CHEF) aren't spawn cards, so their tokens are
confirmed in game during implementation; the mod logs any interactable it can't classify.

**Location trigger.** A successful use: a purchase completing (`PurchaseInteraction`), a drone
repaired, a shrine activated, a barrel opened, the gong rung, an Access Node activated. Void Seed:
its camp reaching the `VoidCamp.Deactivate` state (all its monsters dead).

## Proposed items (one per kind)

Names are the game's. Variants share an item (Sandy/Snowy shrines, the trial versions of chests).

| Group | Items |
|---|---|
| Chests | Large Chest, Legendary Chest, Category Chests (see question 1), Multishop Terminal (Common), Multishop Terminal (Uncommon), Multishop Terminal (Equipment), Adaptive Chest, Equipment Barrel, Lunar Pod, Temporary Item Distributor, Concept Reliquary, Cloaked Chest, Void Cradle, Void Potential |
| Shrines | Shrine of Blood, Shrine of Combat, Shrine of the Mountain, Shrine of Chance, Shrine of the Woods, Cleansing Pool, Shrine of Order, Shrine of Compulsion, Shrine of Descent, Hallowed Shrine, Altar of Gold, Shrine of Shaping, Halcyon Shrine |
| Drones | Gunner Drone, Healing Drone, Gunner Turret, Transport Drone, Junk Drone, Missile Drone, Incinerator Drone, Equipment Drone, Emergency Drone, Cleanup Drone, Jailer Drone, Barrier Drone, TC-280 Prototype, Bombardment Drone, Freeze Drone, Triple Drone Shop (see question 2) |
| Printers | 3D Printer, 3D Printer (Uncommon), Mili-Tech Printer, Overgrown 3D Printer, Scrapper, Drone Scrapper, Drone Combiner Station |
| Misc | Barrel, Void Seed (special), Stalk (the Radio Scanner was removed on 2026-12-24, user) |
| Environment-specific | Newt Altar, Access Node, Ritual Gong, Fan, Timed Security Chest, Cauldron, Wandering CHEF |
| Hallowed Concepts | Ancient Sepulcher |

That's about 70 items and 70 locations, before question 3.

**Not shuffled** (your list): Aurelionite Fragment, Escape Pod, Pressure Plate, Broken REX, Alloy
Vulture Nest, Artifact Reliquary, Lunar Seer, Survivor Suspended in Time, Obelisk, Charity Shrine,
Shrine of Rebirth, Teleporter (and the Primordial Teleporter), the Pillars, Cell Vent, Deep Void
Signal, Assessment Focus, every portal, Quantum Tunnel, Beacon: Resupply.

**Never locked, but a check** (`always: true`, no item): the normal Chest, and since 2026-12-23 the
special ones below (user). They are in the seed with Interactable Shuffle on, like the rest.

| Check | Needs |
|---|---|
| Open Rusty Lockbox | Rusted Key, and a second stage for the box to appear on |
| Open Encrusted Lockbox | Rusted Key (its item also unlocks the Encrusted Cache), a Void Cradle or Void Seed to find one in, a second stage |
| Use Crashed Multishop Terminal | Shipping Request Form, a second stage |
| Open Scavenger's Sack | Scavenger (not the one behind Lurid Basilica's Ritual Sconces, which drops none) |
| Open Twisted Scavenger's Sack | Twisted Scavenger |
| Pet the Glass Frog | Mithrix |
| Open Lunar Bud, Use Lunar Shop Refresher | Bazaar Between Time |
| Rebuild Halcyon Beacon | Gilded Coast |
| Use Altar of N'kuhana | Soulbound Threshold |
| Crack Aurelionite Geode | Prime Meridian |
| Use Vending Machine | Remote Caffeinator and a place to find equipment, or Computational Exchange |
| Use Compound Generator | Sky Meadow or Helminth Hatchery |

## Logic

- **Winning a run** (every `Ending:` event) and **killing a final boss** need Large Chest,
  Legendary Chest, all three Multishop Terminals and Equipment Barrel.
- **Ways in that need an interactable:**
  - Gilded Coast: Altar of Gold, or Halcyon Shrine (it opens a gold portal on stages 4–5).
  - Conduit Canyon and Solutional Haunt: Access Node.
  - Soulbound Threshold: Shrine of Descent.
  - The Winnowings: Ritual Gong.
  - The Bazaar needs nothing: the blue portal still appears at random after the teleporter (the
    Newt Altar only guarantees it).
  - The Path of the Colossus needs nothing either: Golden Dieback is a normal stage 3, and its
    teleporter opens the storm portal. Halcyon Shrines only make it reachable earlier.
- **Void Seed:** the void monsters it spawns (Void Reaver, Void Jailer, Void Devastator, Void
  Barnacle, and Void Infestors) can also be met on normal stages once you have it, instead of only
  in the void realms. Stalks, Void Potentials and the camp's Void Cradles spawn inside its camp (and
  in Void Locus), so they need the Void Seed (or Void Locus) *and* their own item.
- **Challenges:** a challenge can need interactables (e.g. a Shrine of Chance challenge needs
  Shrine of Chance). Since M11 these are terms in `data/logic.txt`: the item (`Shrine of Chance`)
  or the check (`Use Shrine of Chance`, which also needs a place where it spawns).
- Kill checks and environments are unaffected otherwise.

## Defaults I'd use unless you say otherwise

- **Barrels** are shuffled like the rest. Early runs then have less gold until you receive
  them (their director credits are used up without spawning anything).
- **Fans** are shuffled. On some maps a fan is how you reach a ledge; until it arrives, that
  part of the map may be out of reach. (I'll check the affected maps during implementation.)
- **Not-yet-received kinds are removed silently**, with one line in the log per stage. An
  `ap_interactables` command lists what's unlocked.

## As built

- 67 kinds (the table above, with the decisions below), defined in `data/logic_overrides.yaml`
  under `interactables`; where they spawn, and the ones a win needs (the `Can Win` group), are in
  `data/logic.txt`. Items
  `Interactable: X` (ID block 3000), locations `<verb> X` such as `Use Shrine of Chance`,
  `Open Large Chest`, `Repair Gunner Drone`, `Defeat a Void Seed` (ID block 13500).
- Where a kind can be used comes from the game's interactable pools, like monster spawns.
  Scene-placed kinds use fixed environments (Ritual Gong, Timed Security Chest, Cauldron,
  Wandering CHEF) or "any stage" (Newt Altar, Access Node, Fan, Shrine of Descent, Hallowed Shrine,
  Ancient Sepulcher, which comes from a Hallowed Concepts stage-event table).
- An interactable's item is in the pool only when its location is in the seed.
- Kinds whose objects carry no name token are recognized by component class (`components`):
  the Ritual Gong (`TrialGongInteraction`), the Timed Security Chest, the Wandering CHEF and the
  Ancient Sepulcher. The scene sweep looks at every object that can be interacted with.
- Void Seed camps drop locked kinds from their card list instead of paying for them (they only
  get a few picks), so a camp fills with whichever void interactables you have.
- Client (`Interactables/InteractableGate.cs`): refuses locked spawn cards in
  `DirectorCore.TrySpawnObject` (the director's own picks included, so their credits are spent as
  if they had spawned), and sweeps the scene after the director runs and every 3 seconds. First uses come from the interaction event (multishop
  terminals count for their shop), the Ritual Gong ringing, an Ancient Sepulcher starting to
  charge, and a Void Seed camp being cleared. `ap_interactables` lists unlocked, locked and used
  kinds, interactables seen that aren't shuffled, and what's standing in the current stage.
- Checked in game (automated, 2026-10-18): on the first stage the director's picks of nine locked
  kinds were refused, a pre-placed Newt Altar was removed, and the stage held 7 Chests (a normal
  amount), the one Shrine of Chance from the starting inventory, and the teleporter.

## Decisions (2026-10-17)

1. Category chests: one item per category and size (6).
2. Drones: one item per drone (15, plus the Triple Drone Shop).
3. Of the interactables missing from the wiki list, only the **Ancient Sepulcher** is shuffled.
   The rest are unused, needed to prevent softlocks, or spawned by items and artifacts.
4. The "win a run" interactables are needed for the endings **and** the final-boss kills. Since
   M11 they are the `Can Win` group in `data/logic.txt` (normal logic: a Large Chest or both item
   multishops, a Legendary Chest, and an equipment multishop or barrel you can reach).
