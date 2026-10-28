# Design: traps (M10b)

Status: **done** (playtested 2026-10-23). Reviewed once; the first proposals and what changed are
at the end.

## How traps work

- **Items:** traps are Archipelago items with the "trap" classification (no logic effect).
- **Pool room:** the `skins` option now defaults to `start_with_all`, which frees the slots skins
  used to fill. Option `trap_percentage` turns that share of the filler (Lunar Coins) into traps.
- **Which trap:** option `trap_weights` gives every trap a weight (0 switches it off). Traps of a
  DLC that isn't enabled are never picked.
- **Firing:** a trap received during a run fires 3 seconds later, without any warning in game
  (so the sender has a moment to warn you; decided 2026-10-23). After it fires, a chat line says
  what it did. A trap received outside a run, in the Bazaar Between Time or in the
  Computational Exchange waits in a queue and fires 10 seconds into your next stage.
- **Once only:** each trap fires once, even when the item list is replayed on reconnecting (like
  Lunar Coins). Queued traps are kept in the progress file.
- **Scope:** traps act on the host's run (single player is the target, like everything else).
  Effects "for this stage" end when you leave the stage.

## The traps

| Trap | Effect | Needs |
|---|---|---|
| **Mountain Trap** | The teleporter gets one more Shrine of the Mountain stack: a tougher boss, and one more item for beating it. Once the teleporter has started, the trap waits for the next stage. | |
| **Combat Trap** | A group of monsters spawns near you, as a Shrine of Combat would (monsters from this stage's pool, scaled to the difficulty). | |
| **Pest Control** | A swarm of 8 Blind Pests spawns around you. | Survivors of the Void |
| **Artifact Trap** | A random artifact you don't have on turns on for this stage. Picked from the artifacts that act right away: Frailty, Glass, Swarms, Spite, Honor, Soul, Chaos, Enigma. Never recorded as an artifact unlock. | |
| **Order Trap** | Your items get shuffled within each tier, as the Shrine of Order does. | |
| **Time Warp** | The difficulty timer jumps forward 3 minutes (for the rest of the run). | |
| **Heresy Trap** | One random Heresy item (Visions, Hooks, Strides or Essence of Heresy) replaces that skill for this stage. With the default skill lock it only picks slots you can use (at the start, only the primary), since a disabled slot would stay disabled. | |
| **Hex Trap** | You get three random hexes (Hallowed Concepts' curse items), as from the Hallowed Cauldron. | Hallowed Concepts |
| **Invalidation Trap** | Your items are disabled for 10 seconds, as by a Solus Invalidator's blast. | Alloyed Collective |

## As built

- Items `trap:<id>` (ID block 3400), defined in `data/logic_overrides.yaml` (`traps:`). Catalog
  `m10-2`. Options `trap_percentage` (default 25) and `trap_weights`. Default weights: Combat, Time Warp and
  Pest Control 15, Heresy 12, Mountain and Artifact 10, Hex and Invalidation 8, Order 3.
- Client `Traps/TrapGate.cs`. The queue is kept in the progress file. `ap_traps` lists waiting
  traps; `ap_dev_trap <id>` queues one without a server.
- Combat Trap uses the stage's own combat director with a Shrine of Combat's monster credit, so
  the monsters spawn around you as usual. Pest Control retries placements until 8 Blind Pests are
  out (up to 16 tries). Heresy and Artifact Traps are undone when you leave the stage.
- Checked in game (automated, all DLCs): all nine traps fired one after another, each 3 seconds
  after being armed, with no errors (Combat Trap sent Stone Golems, the Artifact Trap picked Soul,
  the Hex Trap gave Leaping and two Loss).

## Review (2026-10-23)

First proposals: Mountain Call, Ambush, Wurm Sign, Pest Control, four single artifacts (Weak Knees,
Glass Cannon, Swarm, Spiteful), Tax Day, Shrine of Order, Time Warp, Equipment Jam, Heresy, Cold
Snap, Tar Pit. Decisions:

- Kept and renamed: Mountain Trap, Combat Trap, Order Trap, Heresy Trap (now a random Heresy item).
- Pest Control is only in the pool with Survivors of the Void (no Lesser Wisp stand-in).
- The four artifact traps became one Artifact Trap with a random artifact.
- Cut: Wurm Sign, Tax Day, Equipment Jam, Cold Snap, Tar Pit.
- Added by the user: Hex Trap and Invalidation Trap.
- Skins start unlocked by default; traps fire after a few seconds' warning; the Bazaar and the
  Computational Exchange never fire traps; every trap has its own weight.
