# Item randomization (M13)

Option `item_randomization` (off by default). Items and equipment are locked until you receive
them. Every run starts with a small random **starting pool**, and every other item is an
Archipelago item. Designed with the user on 2026-12-21. The groupings and exclusions are theirs.

## What is randomized

Counts are from the game dump (1.5.1, all DLCs). The **AP items** column counts the Archipelago
items each tier ends up with, after the groups below.

| Tier | Game items | Randomized | AP items | Notes |
|---|---:|---:|---:|---|
| Common | 35 | 35 | 35 | 5 come with their void item |
| Uncommon | 41 | 41 | 40 | Kjaro's + Runald's Band are one item |
| Legendary | 35 | 34 | 34 | Defensive Microbots can't drop (Captain only) |
| Lunar | 20 | 20 | 17 | the four Heresy items are one item |
| Void (common / uncommon / legendary) | 5 / 6 / 2 | 13 | 0 | each rides with what it corrupts |
| Hallowed (game tier `Cursed`) | 11 | 11 | 11 | Hallowed Concepts |
| Hex | 14 | 14 | 14 | Hallowed Concepts |
| Page | 8 | 6 | 6 | not Reincarnation (cauldron only) or the Shredded Page (can't drop) |
| Equipment | 27 | 27 | 27 | every equipment that can drop |
| Lunar equipment | 5 | 5 | 5 | |
| **Total** | | **206** | **189** | **103** in the base game |

**Not randomized:** boss items, the void boss item (Newly Hatched Zoea, treated like the boss
items), planet items (Pearl, keys, ...), meal items, scrap, and elite aspects. Items that can't drop
at random (WorldUnique) are left out too. Elite aspects aren't randomized, so the Elite Aspect
filler keeps giving any aspect.

**Groups** (one Archipelago item, named after its non-void items):
- each void item with the item it corrupts: Tougher Times, Lens-Maker's Glasses, Bustling Fungus,
  Rusted Key, Tri-Tip Dagger, Fuel Cell, AtG Missile Mk. 1, Ukulele, Chronobauble,
  Will-o'-the-wisp, 57 Leaf Clover, Dio's Best Friend;
- Kjaro's Band + Runald's Band + Singularity Band;
- Strides + Essence + Visions + Hooks of Heresy.

The 30 item and 14 equipment unlocks that challenges already give (`Unlock: Crowbar`, ...) keep their
names and IDs, and take on their group's other items. With the option off, they work as before.
With it on, 145 more items join them (`Unlock: Soldier's Syringe`, ...). The groups, tiers and
exclusions are in `data/logic_overrides.yaml` (`item_randomization`).

Your counts differed from the dump in three places:
- Void Common has 5 items, not 4: Encrusted Key is one.
- Legendary has 34 droppable items, not 35: Defensive Microbots can't drop.
- Equipment has 27 droppable items, not 28.

## Starting pool

Option `starting_item_pool`, the smallest count of each kind:

| Kind | Default |
|---|---:|
| Common | 12 |
| Uncommon | 8 |
| Legendary | 3 |
| Lunar | 3 |
| Hallowed | 2 |
| Hex | 1 |
| Page | 1 |
| Equipment | 2 |
| Lunar equipment | 1 |
| **Total** | **33** (29 in the base game) |

Every kind has a minimum of 1, so no tier is ever empty (user, 2026-12-21).

- **Void pairs:** with Survivors of the Void, the common, uncommon and legendary picks each include
  one item that comes with its void item.
- **Room:** if the seed has too few locations, the pool grows. Random items of any kind move to the
  start before artifacts or skills would.

## Room for filler

From `tools/pool_counts.py` (seed 1). "Filler + traps" are the slots left over. "Start pool" is
the item-randomization items given at the start.

| Option set | Without item randomization: filler + traps | With it: filler + traps | Start pool |
|---|---:|---:|---:|
| Default, base game | 33 | 15 | 42 |
| Default, all DLCs | 73 | 15 | 87 |
| Max, base game | 66 | 35 | 29 |
| Max, all DLCs | 140 | **28** | 33 |
| Max, all DLCs, skins at the start | 202 | **90** | 33 |

The default seeds can't hold every item, so their pool grows: from 29 to 42 in the base game, and
from 33 to 87 with all DLCs. It grows until there is room for one of every filler kind and the
traps' share (15 slots by default).

The max seeds keep the minimum pool and still have filler. Every option on with all DLCs gives
28 filler slots, or 90 with skins given at the start. The groups save 17 slots; without them, max
all DLCs would have 11.

## In the game (client, `Unlocks/ItemPoolGate.cs`)

- **Locked items** are taken out of the run's drop lists. Chests, shrines, printers, bosses, gifts
  and monster inventories all draw from those lists. Locked items are also left out of:
  - the Artifact of Command choices and the Recycler;
  - the Artifact of Enigma's equipment.

  A source that names its item can still give a locked one (a Wandering CHEF recipe, an explicit
  drop table). The Hex and Heresy traps still give any hex or Heresy item.
- **Mid-run unlocks:** receiving an item during a run rebuilds the drop lists and every drop table
  at once, without waiting for the next stage. Chests and printers that already rolled keep their
  item. Anything that rolls later (shrines, the teleporter boss, the next stage) can give the new one.
  - Items that need an unlockable are only in the run if they were unlocked in the lobby. The
    client now adds them when they're unlocked mid-run, so this also applies to the existing 30
    item unlocks with the option off.
- Checked 2026-12-21, unattended, with all DLCs:
  - 206 items gated, 118 locked at the start;
  - 20,100 draws from all 67 loaded drop tables gave no locked item;
  - killing a Beetle sent `Unlock: Monster Tooth`, and the common list and its Command group grew
    from 18 to 19 at once.

## Open

- **Logic:** reviewed in [which checks need items](item-logic-review.md) (2026-12-21), and the
  changes are in (catalog `m14-2`). The user still reviews the item groups.
- Not checked in play yet: printers.

Settled 2026-12-22, from the user's playtest:

- **Hexes are filler** for the multiworld: they have uses, but nothing needs them. They are still
  items of the pool, so they get their places before gifts and Lunar Coins do.
- The Bazaar, Void Fields and Eulogy Zero work with a locked pool.
