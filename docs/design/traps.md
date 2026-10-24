# Design: traps (M10b)

Status: **proposals for review** (2026-10-23). Nothing is built yet. Mark up the tables (keep, cut,
change) and add your own; questions at the end.

## How traps would work

- **Items:** traps are Archipelago items with the "trap" classification (no logic effect). They
  take slots that would otherwise hold filler.
- **Pool room:** spare slots are filled with Lunar Coins today, and skins when the `skins` option is
  `fill`. A default all-DLC seed has only about 2 Lunar Coins (the skins take the rest); a base-game
  seed has about 22. So traps need a share of the spare slots, not only of the Lunar Coins (see
  question 1).
- **Firing:** a trap received during a run fires a few seconds later, with a chat warning naming
  the trap and who sent it. A trap received outside a run, or in a place where it makes no sense
  (see each trap), waits in a queue and fires 10 seconds into your next stage.
- **Once only:** each trap fires once, even when the item list is replayed on reconnecting (like
  Lunar Coins).
- **Scope:** traps act on the host's run (single player is the target, like everything else).
- **Effects "for this stage"** end when you leave the stage.

## Proposals

### Fights

| Trap | Effect | Notes |
|---|---|---|
| **Mountain Call** | The teleporter gets one more Shrine of the Mountain stack: a tougher boss, and one more item for beating it. | Waits for the next stage once the teleporter has started (the stack has to be added before). The extra item makes it half a reward; say if you want the boss without the item. |
| **Ambush** | A group of monsters spawns near you, as a Shrine of Combat would (monsters picked from this stage's pool, scaled to the difficulty). | Uses the stage's own combat director, so it fits every stage. Waits in the Bazaar and similar quiet places. |
| **Wurm Sign** | A Magma Worm spawns near you (an Overloading Worm after the first loop). | |
| **Pest Control** | A swarm of 8 Blind Pests spawns around you (Lesser Wisps without Survivors of the Void). | Annoying rather than deadly. |

### Artifacts for this stage

| Trap | Effect | Notes |
|---|---|---|
| **Weak Knees** | Artifact of Frailty: fall damage is doubled and can kill. | |
| **Glass Cannon** | Artifact of Glass: you deal 500% damage but have 10% health. | Can be a blessing; a real trap at low level. |
| **Swarm** | Artifact of Swarms: monsters come in pairs with half health. | |
| **Spiteful** | Artifact of Spite: monsters drop exploding bombs when they die. | |

None of these turns on if you already have that artifact enabled, and none of them is ever
recorded as an artifact unlock.

### Resources

| Trap | Effect | Notes |
|---|---|---|
| **Tax Day** | You lose half your gold. | Half rather than all, so a trap received right after an expensive chest isn't wasted. |
| **Shrine of Order** | Your items get shuffled within each tier, as the Shrine of Order does. | Very swingy; possibly the most dreaded trap. |
| **Time Warp** | The difficulty timer jumps forward 3 minutes. | Permanent for the run. |
| **Equipment Jam** | Your equipment goes on full cooldown. | Mild. |

### Status

| Trap | Effect | Notes |
|---|---|---|
| **Heresy** | Your primary skill becomes Visions of Heresy (as from the Lunar item) for this stage. | Uses the game's temporary-item system, so it wears off by itself. |
| **Cold Snap** | You are frozen in place for 2 seconds. | Harmless alone, nasty in a fight. |
| **Tar Pit** | You are covered in tar (slowed, as by Clay enemies) for 10 seconds. | |

## Questions

1. **Pool room:** a `trap_percentage` option (0–100, default 0 or something small) that turns that
   share of the spare slots (Lunar Coins and fill skins) into traps? Or should traps only replace
   Lunar Coins?
2. **Weights:** one option per trap (`trap_weights`, as many Archipelago games have) so players can
   switch single traps off or make some more common, or just one on/off list?
3. **Fights in the Bazaar and the like:** queue until the next stage (my proposal), or fire anyway
   when the trap makes sense there (Tax Day, Shrine of Order, Time Warp do)?
4. **Timing:** a few seconds after receiving (my proposal), or right away?
5. Which of these do you want, and what are yours?
