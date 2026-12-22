# Code review (2026-12-21)

A full read-through of the apworld, the build tools and the client before using the mod in real
playthroughs, looking for incidental bugs and logic errors. Catalog `m14-6`. After the fixes: 316
apworld tests pass and 20 fuzz seeds generate; the client builds. An automated run in game
afterwards (teleporter seers seed) showed the Archipelago tab, all four seer labels and the item
pool filter still working.

## Fixed

### Logic and generation

1. **Loop-only variants were in logic before looping.** The visit checks for Viscous Falls,
   Disturbed Impact, Golden Dieback and Iron Auroras only asked for their environment. The game only
   offers these variants once a run has looped, so with `split_variants` and `visit_checks` they
   could be expected (and hold progression) long before they can happen. They now also need
   `Loop`. Test: `TestLoopVariantVisits`. Checked in play by the user (2026-12-22) on a seed
   starting with Verdant Falls only: finishing the stage looped back to Verdant Falls, never
   Viscous Falls, and the Celestial Portal only appeared once the run could really loop.
2. **Interactable items outside their own check.** Ten Interactable items are also used elsewhere in
   logic, mostly as ways into environments: the Halcyon Shrine for Reformed Altar, the Cauldron,
   the Newt Altar for the Bazaar, and so on. Such an item is only in the pool when its "Use" check
   is in the seed, but logic counted it as possible whenever its DLC was on. If its "Use" check
   ever dropped out, the seed would include an environment or check it can never reach. Current
   data doesn't trigger this; now `possible()` asks whether the "Use" check is in the seed (with
   interactable shuffle). Test: `TestInteractableItemsInPool`.

### Client

3. **Locked-item cache at run start.** The set of items kept out of the drop lists was cached and
   cleared at `onRunStartGlobal`. But `Run.Start` builds the drop lists before that event, so the
   first build used the set left over from before, for example after switching between two
   profiles named Archipelago. The set is now rebuilt for every drop-list build and on profile
   changes.
4. **Acolyte: Unbroken kept its timer through a death.** "Go 5 minutes without dropping below 50%
   health" kept counting after a death and a revive (Dio's Best Friend) if no poll saw the low
   health. A death now starts the timer over.
5. **A blank profile was bound before the catalog check.** Connecting with an incompatible seed
   bound the blank profile to that seed, then refused it. The catalog version is now checked first.
6. **Character select tab cost.** It searched the whole scene for the character select screen every
   half second, during runs too, and a failed tab build was retried every frame (a warning each
   time). It now only searches outside runs and tries once per screen.
7. **Seer labels cost.** They searched the scene for seers every second; seers are now registered
   when they start.
8. A line in `world.py` that had lost its line break (worked, but read badly).

## Noted, not changed

- **Interactable sweep.** Interactable shuffle sweeps the stage every 3 seconds with a search over
  every MonoBehaviour. That could show as a small hitch every 3 seconds on slower machines. A
  narrower search could miss kinds found only by component (the Ritual Gong). Worth a look if
  stutter shows up in play.
- **Multiplayer.** Kills, wins, interactable uses, traps, gifts, DeathLink and the custom challenges
  are tracked on the host. A player who joins someone else's lobby gets none of those checks. Wins
  in particular: `Run.BeginGameOver` only runs on the host.
- **Profile backups.** The newest 30 launches are kept. A profile deleted by mistake drops out of the
  backups after 30 more launches.
- **Acolyte: Hallowed** counts any exit from a Winnowing. That assumes the exit only opens once the
  trial is done (not confirmed in play).
- **Exploration goal with split variants.** The goal only asks to reach each environment, not each
  variant. That holds up: visiting every environment means reaching tier 5, so a loop, which is
  all the loop-only variants need.
