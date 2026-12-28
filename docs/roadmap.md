# Roadmap

Following the Archipelago dev FAQ: prove the client side first, then a trivial apworld, then
end-to-end, then iterate.

## M0: Environment setup

- [x] Archipelago checked out from source (Python 3.11.9–3.13 venv,
      `pip install -r requirements.txt`). Link `apworld/ror2_challenges` into its `worlds/`
      folder.
- [x] A new r2modman **dev profile** (for example `ROR2Challenges-Dev`), separate from your
      existing r2modman `Archipelago` profile, because our mod is incompatible with the existing
      Archipelago mod. Note that this r2modman *mod profile* is a different thing from the
      in-game *player profile* named `Archipelago` that the mod requires.
- [x] Client project scaffold (`netstandard2.1`, the NuGet packages in the
      [client design](design/client-mod.md#basics)), with a post-build copy into the dev
      profile's `BepInEx/plugins/`.

## M1: Client spike (biggest risk first)

Prove each mechanism with hard-coded IDs and no Archipelago connection:

- [x] **Profile safety first:** name gate, timestamped startup backup of every profile, Steam
      achievement guard. *Implemented. Backups and the name gate are verified in game. Still to
      verify: playing on a non-`Archipelago` profile, and seeing the Steam guard block a call.*
- [x] Detect an achievement grant on a fresh profile, store it in the sidecar, and suppress its
      unlock reward. *Implemented (`ChallengeInterceptor`). Passed in game ([results](testing/m1-checklist.md#results-2026-10-15-played-by-the-user)).*
- [x] Grant an unlockable at runtime: a survivor in the lobby, a skill, and an item mid-run.
      Confirm they show up in character select and in drops. *Implemented (`UnlockGate`, `ap_grant`).
      Passed in game: survivors appear immediately, and skills appear after reselecting the survivor.*
- [x] Detect a boss kill and a winning ending with the survivor used, for all 7 win types.
      *Implemented (`BossKillTracker`, `RunOutcomeTracker`). Boss kills and an Obliteration win passed in game; the other 6 win types are still untested.*
- [x] Block one environment from stage selection. *Dev blocklist (`ap_dev_block`). Passed in game.*
- [x] `ap_dump` writes `game_dump.json` (first dump committed: 205 challenges, 623 unlockables, 21 survivors, 76 scenes).

## M2: Trivial end-to-end

- [x] apworld with 10 hand-written challenges, 5 survivors (2 free + 3 items) and the goal "N
      survivor wins" (`apworld/ror2_challenges`). Its own tests pass, and Archipelago's general
      suite passes for it.
- [x] Client connects with MultiClient.Net, binds the profile to the seed, sends checks
      (live and on reconnect), receives unlocks and lunar coins, and sends the goal.
- [x] Generated locally, hosted with `MultiServer.py`, and verified end to end (2026-10-15,
      automated): checks sent and items received, the goal completed, and a reconnect after a
      restart resent progress without duplicating lunar coins. A real playthrough by you
      (2026-10-16) reached the goal (Commando via Mithrix, Huntress via Obliteration) with no
      problems except the multi-phase boss issue listed under M3.

## M3: Full data and logic (base game)

- [x] `build_catalog.py`, `logic_overrides.yaml`, `id_registry.json`.
- [x] All challenges, bosses and survivor wins (all DLCs in the catalog; DLC3/DLC4 logic is
      experimental). Environment regions. Options. Tests. Generation fuzzed with 20 random-option
      seeds.
- [x] Bosses as encounters, not bodies: only the final phase body counts (Mithrix fired 3 times
      in the M2 playtest). See the [boss table](design/data-pipeline.md#boss-table-one-entry-per-encounter).
- [x] Profile binding, persistence and offline outbox, resync (done in M2).
- [x] Client environment gate: stage selection, a fallback loop when nothing is unlocked, locked
      portals refuse to open, teleporter redirect, Bazaar seers, and a stage-advance safety net.
      **Not yet tested in game.**
- [x] UI: chat feedback. (The connect panel and challenge-menu reward labels moved to M12.)

## M3.1: Playtest fixes and kill checks (2026-10-16)

- [x] Artifact trials completed instantly when the artifact arrived as an item, and real trials
      were never detected. They now count when the game hands out the artifact (Bulwark's Ambry
      pickup, Shrine of Rebirth).
- [x] Challenge objects (N'kuhana's altar skeleton, and likely Artificer's cell and the broken REX)
      were hidden once their reward arrived as an item. Hiding now waits for the challenge itself.
- [x] Next stage is re-picked when an environment arrives mid-stage. The loop-back message now
      fires when you leave and names the real destination.
- [x] "Reached Stage N" logic meant one stage too early (MUL-T: Gotcha! / Imp Overlord, Grandparent).
- [x] First-kill checks for every monster (86), with logic generated from the game's spawn
      pools. They count wherever the kill happens.
- [x] `ap_dump` exports spawn pools, spawn tables and portal destinations. The access-node
      portal has two versions: Conduit Canyon, or Solutional Haunt.
- [x] Playtest again ([m3-playtest.md](testing/m3-playtest.md#retest-after-m31)): passed 2026-10-17. Still untested: completing a real artifact trial.

## M4: DLCs and starters

- [x] SotV, SotS, Alloyed Collective, Hallowed Concepts: access paths from the game code and the
      new `portal_spawners` dump section. Halcyon shrines open the storm portal (tier 1 → Reformed
      Altar, 2 → Treeborn Colony, 3 → Prime Meridian) or a Gilded Coast portal (tiers 4–5). Celestial
      Portal: third stage of every loop after the first. Access Node: Conduit Canyon on the third
      stage of a loop, Solutional Haunt otherwise, the Computational Exchange once the Solus Wing
      is beaten. Neural Sanctum: the Solus Wing's core handed to the Exchange vendor. Soulbound
      Threshold: Shrine of Catastrophe after collecting Pages. Alloyed Collective and
      Hallowed Concepts checked by the user with Debug Toolkit (noted 2026-12-22), not yet in a
      real run.
- [x] DLC check: the seed lists its expansions; at run start the mod warns when the run's
      expansions differ or one isn't owned. (Ownership isn't known reliably at sign-in, so it isn't
      checked on connect.)
- [x] `starting_survivors: random_single`: one random starter, every other survivor is an item.
      Custom challenges for the six default survivors, in every seed (proposals; see the
      [apworld design](design/apworld.md#starting-state)). Verified automatically: the starter
      arrives, the other default survivors are locked, a custom check reaches the server.
- [x] Playtest ([m4-playtest.md](testing/m4-playtest.md), 2026-10-17). Fixed after it: Clean Shot
      timed from stage start instead of the boss's arrival; a locked Eye portal (after the Solus
      Wing) or Ritual portal (after a Shrine of Descent burns out the teleporter) was a softlock and
      now leads to the next stage; the three Winnowings are one environment item; custom challenge
      numbers retuned.
- [x] Retest the fixes (2026-10-17): Clean Shot works (now 10 s), the softlocks are fixed, the
      Winnowings are gated. Winnowings logic now uses the Ritual Gong's fixed spots.

## M5: Extra win conditions

Three goal parts, each switched on independently; the goal is reached when **every enabled part**
is complete (at least one must be enabled).

Decided 2026-10-17: the final bosses are Mithrix, the Twisted Scavenger, the Voidling, the False
Son, the Solus Heart and the Echo of Providence. Exploration covers every environment in the seed,
optionally with variants counted separately. First visits are optional checks.

- [x] **Survivor wins** (the current goal): win a run with *N* different survivors (0 = off).
- [x] **Boss hunt**: kill *X* of the final bosses (*X* capped by the bosses the enabled DLCs have).
- [x] **Exploration**: visit every environment in the seed, across any number of runs; option to
      count variants separately (`split_variants`).
- [x] Visit checks ("Visit <environment>", or per variant), optional.
- [x] Options, logic, slot data, client goal tracking, tests (80), fuzz (30 seeds), automated
      end-to-end check (all three parts; the goal completed only once the last one did).
- [x] Playtest ([m5-playtest.md](testing/m5-playtest.md), 2026-10-17): all four DLCs, all six
      final bosses, every environment, then a win. Passed.

## M6: Interactable shuffle

Optional (off by default). Draft design: [interactables.md](design/interactables.md).

- [x] Every interactable except default chests, the teleporter and your exclusions is an item
      (67 kinds): it can't spawn until received, including pre-placed ones.
- [x] The first use of each interactable is a location; the Void Seed's is defeating it.
- [x] Logic: ways in that need an interactable (Gilded Coast, Conduit Canyon, Solutional Haunt,
      Soulbound Threshold, the Winnowings), the win and final-boss requirement, the Void Seed as a
      way to meet void monsters, and the obvious challenges. Full pass in M11.
- [x] Tests (92), fuzz (30 seeds), automated in-game check of the blocking.
- [x] Playtest ([m6-playtest.md](testing/m6-playtest.md), 2026-10-18). Fixed after it: the
      Ritual Gong still spawned (it has no name token; now matched by component); Void Seed camps
      rarely spawned unlocked Void Potentials; the normal Chest now has an "Open Chest" check;
      custom survivor challenges only exist with a random starter. Fans cut off only chests or a
      Newt Altar, so they have no logic effect.
- [x] Retest the fixes (2026-10-18): everything worked.

## M7: Stage-tier shuffle

Decided 2026-10-18: Reformed Altar, Treeborn Colony / Golden Dieback and Conduit Canyon stay at
their tiers; everything else on the normal path (Helminth Hatchery included) is shuffled; each
tier keeps its vanilla number of environments. The Celestial Portal opens on tier-3 environments
(once looped), and the Access Node opens Conduit Canyon on tiers 1-3 and Solutional Haunt on 4-5,
in every seed.

- [x] Option `stage_tier_shuffle`: the apworld deals the movable environments' tiers out again
      (counts kept), and logic follows the new layout: region connections, the starting
      environment, and which spawns need the loop (spawn data now keeps the raw stage count).
      The spoiler lists the tiers.
- [x] Client (`Stages/StageTierGate.cs`): for a run, moved scenes take their assigned
      `stageOrder`; the first and next stages come from the game's own destination lists filtered
      to the assigned tier; tier 5 gets the Primordial Teleporter, other tiers a normal one.
- [x] Stage counter vs tier: the Celestial Portal and the Access Node follow the environment's
      tier in every seed.
- [x] Tests (105), fuzz (30 seeds), automated in-game check: the run started on the one unlocked
      tier-1 environment, Sky Meadow on tier 3 got a normal teleporter, Verdant Falls on tier 5 the
      Primordial Teleporter.
- [x] Playtest ([m7-playtest.md](testing/m7-playtest.md), 2026-10-18): one wrong route
      (Conduit Canyon, then A Moment, Fractured, led back to a tier-2 stage). Fixed: Conduit Canyon
      counts as the stage after the one you came from, and exits to the next stage are checked
      against the tier.
- [x] Retest the fix (2026-10-18): worked (tested with a spawned Conduit Canyon portal on a tier-2 stage).

## M8: Choosing your next stage

Option `next_stage_choice` with three modes. Decided 2026-10-18: one seer per environment
(Titanic Plains and Distant Roost layouts stay random; day/night variants follow the loop, as the
game's own destination lists do); leaving through the teleporter without picking a seer goes to a
random unlocked environment; Bazaar seers are free; the Bazaar's extras are Gilded Coast and
Commencement.

- [x] **default**: the game picks the next stage, as now.
- [x] **teleporter_seers**: when the teleporter is charged, a free Lunar Seer appears around it for
      each unlocked environment of the next tier (or of stage 1 when the run would loop back).
      Bazaar seers are off in this mode.
- [x] **bazaar_seers**: the Bazaar's seers are free and offer every unlocked environment of the
      next tier, plus Gilded Coast and (after a tier-5 stage) Commencement when unlocked. Extra
      seers are placed in a row beside the Bazaar's own two.
- [x] Client (`Stages/NextStageChoice.cs`), `ap_dev_seers`, tests (106). Automated in-game check:
      both modes set up their seers without errors (four teleporter seers; five Bazaar seers
      including Gilded Coast).
- [x] Playtest ([m8-playtest.md](testing/m8-playtest.md), 2026-10-21). Fixed after it: with no
      next-stage environment unlocked, seers now offer the stage-1 loop-back choices; an environment
      received after the teleporter charged rebuilds the seers; one choice also gets a seer.
- [x] Retest the fixes (2026-10-21): everything worked as expected.

## M9: Default skills (lock and shuffle)

Added 2026-10-21. Two options that can be combined. Design, decisions and as-built notes:
[skill-challenges.md](design/skill-challenges.md).

- [x] **Default skill lock**: a survivor starts with only its default primary. Its default
      secondary, utility and special become items (`Skill: <survivor> - <skill>`), like the
      unlockable skills already are. The client locks them the way it locks default survivors.
- [x] **Default skill shuffle**: each skill slot starts with a random one of that slot's skills
      instead of the default; the others (default included) are items.
- [x] **Both together**: a survivor starts with one random primary (for survivors with several),
      and the rest of its skills are items.
- [x] A new custom challenge per newly shuffled skill, so every new item has a location. I
      propose them first (per survivor, per skill, doable with that survivor); you review them and
      add your own. Built on the custom-challenge trackers from M4, with new tracker types as
      needed.
- [x] Logic: a challenge that needs a skill needs its item (most skill challenges already need
      the survivor; some need a specific skill). Base-game skill challenges that need a default
      skill are left for the M11 logic pass.
- [x] Catalog `m9-1`, client `Unlocks/SkillGate.cs` and `Challenges/SkillTrackers.cs`,
      `ap_skills`, tests (130), fuzz (30 seeds). Automated in-game check: with the lock on, the
      loadout shows the right skills locked (Acrid started with Poison, Operator with the Healing
      Drone in both slots, all Captain beacons locked); in a run Commando's locked skills were
      disabled, and receiving Phase Round mid-run enabled it.
- [x] Playtest ([m9-playtest.md](testing/m9-playtest.md), 2026-10-23). Fixed after it: loadout screen
      flashing, Acrid/Operator/Captain/MUL-T starts, survivor-prefixed names, High Roller, elite-kill
      and weak-point trackers, Captain's console spam; Multitool and Lockdown replaced (Toolbox,
      Hold the Fort). Automated in-game check: 2 loadout checks in 25 s of character select (was a
      loop); lock-only and shuffle-only starts as intended.
- [x] Retest the fixes (2026-10-23): worked, after Short Circuit (10 kills, not 5) and Core Fusion
      (combine a drone to Tier 3, as agreed) were corrected. M9 done.

## M10: Extra stuff

- [x] **M10a Music randomization** ([music-randomizer.md](design/music-randomizer.md)): option
      `music_randomization` (off / per_seed / every_stage). Stage and boss songs shuffled
      separately across every environment; special fights, Prime Meridian and Neural Sanctum keep
      theirs; the Soul-binding trial joins the boss songs. Catalog `m10-1`, tests (145), fuzz (30
      seeds), automated in-game check of both modes. The teleporter "music" turned out to be part of
      each song (the music system feeds it the teleporter's distance and direction), so it travels
      with the song.
- [x] Playtest M10a ([m10a-playtest.md](testing/m10a-playtest.md), 2026-10-23): everything worked.
      A stage can keep its own song now and then (the shuffle allows it; kept on purpose). M10a done.
- [x] **M10b Traps** ([traps.md](design/traps.md)): nine traps (Mountain, Combat, Pest Control,
      Artifact, Order, Time Warp, Heresy, Hex, Invalidation), options `trap_percentage` and
      `trap_weights`; skins now start unlocked by default to leave room. Catalog `m10-2`, tests
      (160), fuzz (30 seeds), automated in-game check of all nine.
- [x] Playtest M10b ([m10b-playtest.md](testing/m10b-playtest.md), 2026-10-23): everything worked.
      Changed after it: no in-game warning before a trap springs (the 3-second delay stays), the
      Invalidation Trap lasts 10 seconds, and new default weights (Order rarest; Combat, Time Warp
      and Pest Control most common). M10b done.
- [x] **M10c Difficulty** ([difficulty.md](design/difficulty.md)): options `default_difficulty`,
      `eclipse_difficulties` and `forced_difficulty` (Eclipse levels in normal runs, without
      Eclipse mode's rules). Below Monsoon, the `monsoon` challenges (20 skins, The Calm, Deicide)
      aren't checks. Karma stays the player's choice. Catalog `m10-3`, tests (173), automated
      in-game check (forced Eclipse 3; Monsoon default with Eclipse offered).
- [x] Playtest M10c ([m10c-playtest.md](testing/m10c-playtest.md), 2026-10-24): the difficulty selection
      worked. M10c done.
- [x] Everything under [For later review](#for-later-review) (2026-10-24).
- [x] Follow-up (2026-10-27): with the default skill lock, the Heresy Trap only replaces skills
      you can use (at the start of a run, only the primary), since a disabled slot stays disabled.

## M11: Logic check

Process (agreed 2026-10-25): the user reviews every location in a plain AND/OR notation, written at
its strictest (generation relaxes what a seed doesn't randomize); the file is then read back in and
becomes the source of truth for logic.

- [x] Export the current logic to `data/logic.txt` (`tools/export_logic.py`): environments' entry
      logic, endings, all 511 locations, explicit spawn lists for monsters and interactables with a
      rarity estimate from the game's pool weights, and tags.
- [x] Review pass (user), first round (2026-10-26), with fixes and cleanups from its review:
      `N OF` counts, `Any` groups (`=== Define: Any X ===`), `@ tier a-b` for Access Node portals,
      kill checks as `Kill: X`, location names instead of bare interactables.
- [x] Read `data/logic.txt` back in (2026-10-27): `tools/logic_file.py` parses and checks every name
      (the catalog build fails on unknown names), the compiled trees go into `catalog.json` with the
      file's tags, and `apworld/ror2_challenges/logic.py` evaluates them both as "possible in this
      seed" (what's included) and as access rules. Environments' ways in, endings, kill checks and
      final bosses all come from the file now. Catalog `m10-5`.
- [x] Wins need one skill of every family (2026-10-27): every `Win as X` block needs a secondary,
      utility, special and the extra family (Captain's beacons, Operator's drones), any variant. The
      goal's wins use the same blocks. When a seed has more required items than locations, skills
      logic needs can now go to the starting inventory instead of failing generation.
- [x] Elite kill checks (2026-10-27): "Defeat a <type> Elite" for the 12 elite types, logic from
      the user (`kill_checks: elites`, on by default; catalog `m10-6`). Seen working in game.
- [x] `logic_difficulty` option (2026-10-27): `normal` / `hard`, from `requires (hard):` lines in
      `data/logic.txt` (hard: wins with starting skills and normal chests only). The win
      interactables moved from `logic_overrides.yaml` into `data/logic.txt` as the `Can Win` group.
      The user then made normal `Can Win` require *reaching* a Large Chest (or both item
      multishops), a Legendary Chest and an equipment source, so a red item is available before a
      final boss. Legendary Chests reliably spawn only on a few stage-4 environments, so wins come
      late in logic on purpose; the stage-4 combat puzzles may become an alternative later.
- [x] Cosmic Explorer (2026-10-27): it counts lifetime visits to 8 scenes (Bazaar, A Moment,
      Fractured, Gilded Coast, Void Fields, Bulwark's Ambry, Conduit Canyon, Computational Exchange,
      Neural Sanctum); its block is now `3 OF` those, and the `Hidden Realms: N` term is gone.
- [x] Docs brought up to date (2026-10-27); the generation fuzz is now `tools/fuzz_generate.py`.
- [x] The old rules removed (2026-10-27): `logic_overrides.yaml` no longer holds requirements or
      tags (the `achievements`, `base_class_rules`, `suffix_rules` and `void_camp_monsters`
      sections and the rule keys elsewhere), the catalog's locations no longer carry `rules`, and
      `tools/export_logic.py` is gone. The catalog is otherwise unchanged.
- [x] Green-portal stages (2026-10-28): the teleporter's fallback could take you to Reformed Altar
      (it's flagged valid for random selection, but no teleporter leads there); the fallback now
      only picks stages in a destination list. Treeborn Colony's logic now needs the Halcyon
      Shrine, like Reformed Altar's (`Reformed Altar OR (Stage 2 AND Halcyon Shrine)`), and Prime
      Meridian is also reached from any stage 3 with one (`Treeborn Colony OR (Stage 3 AND Halcyon
      Shrine)`).
- [x] Clear the remaining `verify` and `experimental` tags (user, done 2026-10-27):
      the custom challenges, the kill checks, the DLC paths.

## M12: Archipelago interactions

Added 2026-10-27 (replacing item randomization, now [M13](#m13-item-randomization)).
Everything about how the game talks to the multiworld. Specifics come when we get there, probably
as sub-milestones like M10.

- [x] **In-game hints**: closed 2026-12-22 (user), nothing more to build. `!hint` in the game's chat
      asks for hints and the Archipelago log shows them; no better way to show them came up.
- [x] **Better notifications** (2026-10-27): an Archipelago log panel of its own (F6 opens the
      scrollable history of 300 lines; closed, new lines show for 10 seconds), which also shows
      the server's messages (items you send and receive, hints, chat, goals; `UI.ServerMessages`).
      Received items get the game's own challenge popup with the item's icon, at most four
      waiting, then "And N more". Checks that find someone else's item get a "Sent" popup with the
      Archipelago logo. Completed challenges get their popup back (the game never showed it,
      since they don't reach the profile), with the game logo instead of the reward's picture.
      Wins read "REX via Fealty Ending" (survivor names and readable ending names). The mod's messages no longer go to the game's chat
      (`UI.AlsoInChat` brings them back); check lines gave way to the server's "found"/"sent" lines.
- [x] **Universal Tracker support** (2026-10-28): the apworld regenerates a player's world from
      the slot data alone (`ut_can_gen_without_yaml`; slot data `ut` holds the options, the tier
      assignment, the starting environment and survivor, and the default-skill starting picks), so
      Universal Tracker shows the locations in logic from the real logic. A PopTracker pack was
      considered and dropped: RoR2 has no map to pin locations on, and it would need a second copy
      of the logic in Lua. Works for seeds generated from now on.
- [x] **Location tracker in the game** (2026-10-29): hold TAB and a panel lists the checks you can
      do at this moment, not everything in logic: "This stage" (kills, interactables and
      challenges of the environment you're on; special bosses on their stage) and "This run" (the
      rest, for the survivor you're playing), each challenge with its description and, where it
      counts up, its progress ("7/20"). Slot data `tracker` carries the seed's simplified logic;
      the client evaluates it against the moment (survivor, stage, stages cleared, items
      received). New `run` group tag (Can Win, Halcyon Seed): looked for over the run, not on the
      stage. Universal Tracker stays for "what's in logic"; it can't show requirements, since
      Archipelago locations have no description. Needs a new seed.
- [x] **Check counts for choosing what to play** (2026-12-21, user's idea instead of explicit
      hints): an "Archipelago" tab on the character select screen lists the checks you can do this
      run as that survivor, and each playable survivor's icon shows its count; above every Lunar
      Seer, how many checks wait on the stage it points to (styled like the price over a chest).
      Same logic as the TAB tracker. Checked in game in unattended runs; clicking the tab is for
      the user to try.
- [x] **Challenge-menu labels** (which item each challenge holds, and which challenges aren't in the
      seed): decided against, 2026-12-22 (user). Showing the rewards defeats part of the point of
      randomizing them, and the check counts already tell you what you can do.
- [x] **Connect panel** (2026-10-29): on the title screen (bottom right) with an Archipelago
      profile signed in: Server, Slot, optional Password; Connect, Reconnect (the profile's slot on
      its last server) and Disconnect, a status line and the last attempt's result. Logging in no
      longer blocks the game (background thread).
- [x] **DeathLink** (2026-10-27, option `death_link`): a run that ends on a Defeat screen sends a
      death (with the killer and stage as the cause); a revive, a win or N'kuhana's sacrifice
      sends nothing. A received death kills you at once, with a death quote naming who you
      followed (seven variations, on the game-over screen and in chat); a revive still saves you,
      and a run lost that way sends nothing back. `ap_dev_deathlink` simulates one.
- [x] **Goal progress on the HUD** (2026-10-28): one line per enabled goal part in the
      objective panel ("Goal: Win as different survivors (1/2)"), below the game's own objectives
      and checked off when done; they glitch along with the Solus Wing's "YOU WILL NOT LEAVE
      ALIVE". Only while connected. `ap_dev_glitch` fakes the glitch for testing.
- [x] Drone and turret interactables pop up with their in-game picture (2026-10-28). Found on the
      way: the client never read the seed's `spawn_cards` for interactable kinds (the JSON name
      didn't match), so kinds were only recognized by prefab, component or name token; now the
      spawn cards are used too. Takes effect on the next connect.
- [x] No teleporter boss with interactable shuffle and Alloyed Collective (2026-10-29, found in a
      playthrough on Tenebrous Quagmire): the mod destroyed locked Access Nodes, and the Access
      Node mission then threw when the teleporter started charging, before the boss was set up.
      Locked Access Nodes are now moved below the map and switched off, and come back if unlocked
      mid-stage. Early on a stage moved to a low tier, the game then falls back to a Horde of Many
      when it can't afford the stage's champions (Tenebrous Quagmire's cost 700-800; the boss gets
      600 at the start of a run).
- [x] Triple Drone Shop in logic (2026-10-29): it sells common and uncommon drones (not the
      Equipment Drone) on any stage, so `Any Drone` and the challenges that need such a drone
      (Better With Friends, Minefield, Overwatch, Firing Line, Need a Lift?, Med Team) also accept
      `Use Triple Drone Shop`. Repair locations, turret, Equipment Drone and legendary-drone
      challenges, and Patched Up (repairing broken Healing Drones) are unchanged.
- [x] Stage counter follows the normal path (2026-10-29, found in a playtest: a Clay Templar and
      Clay Apothecary on a starting Abandoned Aqueduct that the run kept looping back to, out of
      logic). An early loop-back no longer advances the counter, so it stops at the highest tier
      reached − 1 until the run really loops; difficulty still grows every stage. Logic matches:
      *N* stages cleared needs a tier-(*N*+1) environment reached. Also fixed: 27 spawn lines that
      only come from loop-only variants (Iron Auroras, Viscous Falls, Disturbed Impact, Golden
      Dieback) had no loop condition; they are now `(after looping)`, the new spawn condition
      (it also replaces `after 5 stages`). The early loop-back could also land on Disturbed Impact
      or Viscous Falls before any loop (seen in the automated test); loop-only variants now wait
      for 4 stages cleared, as in the game's own lists. New dev command `ap_stage`.
- [x] Drop pod on the run's first stage only (2026-10-29, playtest): the game uses it while no stage
      is cleared, so with the counter held at 0 every loop-back to a stage 1 used it.
- [x] `dying` challenge tag, excluded by default (2026-10-29): Learning Process, I Love Dying! and
      Warm For Life (5, 20 and 3 burning deaths). Seeker: Enlightenment isn't one: it's her revive.
- [x] **More filler** (2026-10-31): besides Lunar Coins, filler can be 5 Common Items, 2 Uncommon
      Items, a Legendary Item, a Boss Item, Gold (3 small chests at the current price), Experience
      (two levels) or a Drone Buddy (a random common drone you could buy joins you), weighted by `filler_weights`.
      Gifts arrive in a run, 2 seconds into a stage at the earliest; outside a run they wait.
      `ap_dev_gift` queues one without a server. Catalog `m10-7`.
- [x] **Filler as a lasting reward** (2026-12-20, after real attempts: runs are long, and in a big
      group that delays everyone). Every gift received so far is handed out again at the start of
      each run, as in the original randomizer; Lunar Coins and traps stay once. Item gifts are one
      item each (Common Item, Uncommon Item, ...; ids kept). New gifts: Lunar Item, Equipment and
      Elite Aspect, weighted low (Equipment 6, Elite Aspect 2, Lunar Item 4 like Legendary Item).
      Drops wait 2 seconds after you first move, or 5 seconds out of the drop pod. Catalog `m10-9`.
- [x] **Chat link** (2026-12-20): what you type in the game's chat also goes to the server as your
      slot's chat (`Chat.SendToArchipelago`, on by default); the server's chat already showed in
      the Archipelago log. Lines starting with `!` are Archipelago commands (`!hint`, `!status`,
      ...): server only, answers in the log. So hints can be asked for from the game. Checked against a local
      server: chat arrived, `!status` and `!hint` answered, own chat not shown twice.
- [x] DeathLink cause is the game's own death quote (2026-12-20): the other players read the
      third-person twin of your Defeat screen's quote ("Choose a new character?" → "Tester should
      select a different character."); killer and stage only as a fallback. Received deaths keep
      the mod's own quotes.
- [x] TrapLink (trading traps with other games): decided against, 2026-12-20. It's a community
      convention (a `TrapLink` Bounce with `trap_name`), not core Archipelago, and too niche for us.

## M13: Item randomization

Numbered M14 until 2026-12-22 (it went ahead of polish and release), so its catalog versions are
`m14-*`. Noted 2026-12-20: the game has 232 items and 46 equipment, but only 30 items and 14
equipment were challenge unlocks; the rest were always available. Design and numbers:
[item randomization](design/item-randomization.md).

- [x] Mode (user, 2026-12-21): a **small starting pool**. Each run starts with random items, at
      least `starting_item_pool` of each kind (12 common, 8 uncommon, 3 legendary, 3 lunar,
      2 hallowed, 1 hex, 1 page, 2 equipment, 1 lunar equipment). Each of common, uncommon and
      legendary includes one void pair. The pool grows when the seed has too few locations.
      Every other item is an Archipelago item.
- [x] Which items (user): boss, planet and meal items, scrap, elite aspects, Reincarnation and the
      Shredded Page stay out. Void items ride with what they corrupt; the Bands and the Heresy
      items are one item each. That leaves 206 game items in 189 Archipelago items (103 in the base
      game), and 145 of those are new.
- [x] Room: with every option on and all DLCs, the minimum pool still leaves 28 filler slots, or
      90 with skins at the start. The default seeds grow their pool (82 with all DLCs) and keep
      filler only in the grind challenges.
- [x] Done (2026-12-21):
  - **apworld:** options `item_randomization` and `starting_item_pool`; catalog `m14-1`
    (`item_randomization` in `logic_overrides.yaml`; dump format 5 adds items and equipment).
    Slot data `item_pool`. Universal Tracker keeps the starting pool. Tests: 281. Fuzz: 20 seeds.
  - **client:** `Unlocks/ItemPoolGate.cs` keeps locked items out of every drop list, the Command
    and Recycler groups and Enigma. A source that names its item can still give it (the Wandering
    CHEF). A mid-run unlock rebuilds the drop lists and tables at once, for the existing 30 item
    unlocks too. Checked unattended:
    - no locked item in 20,100 draws;
    - an item received mid-run joined the lists at once.
- [x] Logic review (2026-12-21): [which checks need items](design/item-logic-review.md).
      25 challenges definitely need items and 25 likely do; 85 need a strong build; 149 don't.
      A Moment, Whole needs Beads of Fealty.
- [x] Logic changes (2026-12-21, catalog `m14-2`; details in the review):
      - item groups by kind, tier and game tag;
      - wins need 20/15/5 common/uncommon/legendary items and 10 healing, damage and utility items;
      - the definitely-affected checks ask for their items, the likely-affected ones too, but only
        at the normal level;
      - Beads of Fealty is its own item for A Moment, Whole;
      - the starting pool has at least 1 of each kind.
- [x] The user reviewed the item groups in `data/logic.txt` (2026-12-22): all correct.
- [x] Playtest (user, 2026-12-22): printers, the Bazaar, Void Fields and Eulogy Zero work with a
      locked pool.
      From it: hexes are filler, though placed before other filler; every filler kind comes at least
      once; survivor control settings are open from the start; the Archipelago tab on character
      select takes the survivor's color. The last two checked in unattended runs.

## M14: Polish and release

- [x] Code review before real playthroughs (2026-12-21, catalog `m14-6`): 8 fixes, among them the
      loop-only variant visits now needing a loop; the list and what was left alone are in
      [the review](testing/code-review-2026-12-21.md).
- [x] Game-info and setup docs for the apworld (2026-12-22, in `apworld/ror2_challenges/docs/`):
      the game page now covers the next-stage choice, filler as gifts, and where to find your next
      checks (TAB panel, character select, Lunar Seers). The setup guide covers installing the
      world and the mod without Thunderstore, the options file, the connect panel, the console
      commands and profile backups.
- [x] YAML template notes (2026-12-22): Logic Difficulty lists what item randomization adds at each
      level (hard asks for no items for the "likely affected" checks;
      [logic review](design/item-logic-review.md)). Logic Difficulty and Interactable Shuffle now
      describe the win rule as logic has it: a Large Chest or the common and uncommon Multishop
      Terminals, a Legendary Chest, and an Equipment Barrel or the equipment Multishop Terminal.
- [x] From the user's first quick playthrough (2026-12-22): Drone Buddy only gives drones that are
      unlocked and on a stage in reach (otherwise nothing), and the spoiler log lists "Item totals"
      (unlocks, filler and traps, by item).
- [x] Stage Complete checks (user idea, 2026-12-22): charging the teleporter and beating its boss is
      a check once per environment, on by default. 25 more locations with all DLCs, for more filler
      or, with only item randomization on, a smaller forced starting pool.
- [x] From the user's 3.5-hour playthrough (2026-12-23, catalog `m14-8`):
      - *Logic, challenges:* Bandit's Hemorrhage, Acrid's Patient Zero and Artificer's Firestorm need
        a skill or item that does it; Annihilator needs one of Railgunner's rifles; Bloodbath and Hit
        List need Sacrifice; The Demons And The Crabs works on Titanic Plains after one stage.
      - *Logic, kills:* summoned monsters count where their summoner is (Beetle Guards, the three
        Lynxes, Alpha Constructs); Void Cradles give Void Infestors and Voidtouched elites; Stygian
        elites come from any page, the Shrine of Descent or the Soulbound Threshold. The Shrine of
        Descent needs any page source, the Discarded Pages' environments included.
      - *New check:* Defeat Flying Beetle, the beetles the Beetle Queen summons.
      - *Client:* F6 works while other keys are held; the Potential after a Winnowing, N'kuhana's
        Endowment and other hand-made tables no longer give locked items ([details](design/item-randomization.md#in-the-game-client-unlocksitempoolgatecs)).
- [x] Special interactables (user, 2026-12-23): 13 checks that are never locked, such as Pet the Glass
      Frog, lockboxes, Lunar Buds and Halcyon Beacons ([list](design/interactables.md)).
- [x] Monster checks (user, 2026-12-24, catalog `m14-11`): Mimics need their hex and a way to get it
      (Concept Reliquary or Hallowed Shrine), or the Winnowings; Poltergeists need theirs, the
      Winnowings no longer count. New check: Defeat Wisp Disciple, the Grovetender's homing wisps.
      Catalog `m14-12`: Against All Odds uses the same two hex sources, and the Hallowed Shrine counts
      every page source.
- [x] Ready to show (user, 2026-12-28): a README for players with the from-source install,
      [what gets randomized](randomization.md) in detail, [every check and item](checks-and-items.md)
      (`tools/build_lists.py`), credits, and no machine-specific paths.
- [ ] Playtest balance: defaults, presets, logic difficulty levels (the user's real playthroughs).
- [ ] Thunderstore package: after the user's real playthroughs. `.apworld` release on GitHub (the
      user): `tools/build_apworld.py` writes `build/ror2_challenges.apworld`.

## M15: The picked proposals

The user's picks from [the proposals](design/proposals.md), built in the order of
[the design](design/proposal-design.md) (approved 2026-12-24), one commit per step.

- [x] Corrections (catalog `m15-1`): Halcyon Shrines count for Stone Golems; the Scavenger behind Lurid
      Basilica's Ritual Sconces counts as a Scavenger, before looping too, but drops no sack; no Radio
      Scanner check or item; Use Wandering CHEF counts when something is crafted.
- [x] Small checks (catalog `m15-2`): one per accepted ending; Stage Complete for the Void Fields, the Void
      Locus and each Winnowing; three Winnowing visits; the option `newt_altar_checks: per_environment`.
- [x] Traps (catalog `m15-3`): Umbra, Evolution, Lemurian ([traps.md](design/traps.md)).
- [x] Artifact codes (catalog `m15-4`): the option `artifact_code_checks`, 15 checks; the tracker remembers the codes
      you've seen.
- [x] Boss and monster shuffle (catalog `m15-5`): the option `monster_shuffle`; minions follow their parent in logic.
- [x] Newt Shop (catalog `m15-6`): the option `newt_shop`, 9 stands that sell a check each; the first checks that say what
      they hold (`ScoutLocationsAsync`).
- [x] Playtest of all of M15 (user, 2026-12-27): everything works. Changes from it (catalog `m15-7`): four codes need
      height or flight; the codes of Titanic Plains (from the cliff) and the Bazaar (through the glass) count as seen;
      the Newt Shop's stands are where the user marked them, with their text centered above the glass.
- [x] Notes from the user's first real playthrough (2026-12-27, catalog `m15-8`): a secondary skill before a stage is
      completed (default skill lock), slow challenges later in logic, Mechanic needs drones, Hold the Line a shield
      ([apworld.md](design/apworld.md#logic-as-built)). After a second short playtest (`m15-9`): the early secondary can
      be in anyone's world, Funded! from stage 2, and the first skill for an empty slot equips itself, also mid-run.

## Game update 1.5.1 (2026-12-19)

The game's 1.5.1 update (2026-11-30, build 1.5.1.1) was checked against the mod:

- [x] The client compiles against the new `RoR2.dll` and the regenerated `MMHOOK_RoR2.dll`. Every
      call into the game resolves to the same signature as before, and the names read by reflection
      still exist. Two automated runs on a fresh seed covered these:
      - connecting;
      - stage-tier and interactable shuffle;
      - music;
      - the tracker and its counts;
      - gifts and a trap;
      - the default skill lock;
      - stage advancing (the counter held on loop-backs, the drop pod only on the first stage).
- [x] New game dump. The catalog is unchanged apart from the build number. The renames
      (N'kuhana's Endowment, the Sacrifice ending's text) don't reach item or location names.
- [x] Logic updated for the patch:
      - **Huntress: Piercing Wind** now counts on any third stage: `Stage 3`. It was Rallypoint
        Delta or Scorched Acres. The game reads the tier, so it follows stage-tier shuffle.
      - **Seeker: Enlightenment** also accepts Palm Blast, which now fills Tranquility and grants
        Saving Grace.
- [x] The Lunar Chimeras that Mithrix summons with Karma (`LunarWispBodyKarma`, new) count as
      "Defeat Lunar Chimera (Wisp)" (`extra_kill_bodies` in `logic_overrides.yaml`). Catalog `m10-8`.
- Left as they are (logic only gets looser; to review with the logic):
  - Bulwark's Ambry's third variant now has the Xi Construct as its boss.
  - Iron Auroras now spawns Concept Reliquaries and Shrines of Compulsion; Iron Alluvium's spawn
    lists already have them.
  - Winnowing of Survival's monster pool changed; no location relies on it.

## Ideas not yet scheduled

| Idea | Notes |
|---|---|
| New ideas from the wiki and the game code | [Proposals](design/proposals.md) (2026-12-24); the picked ones are [M15](#m15-the-picked-proposals). |
| Item randomization | Now [M13](#m13-item-randomization). |
| More checks | Eclipse-level checks, Simulacrum checks. |
| Modded survivors | The data pipeline would pick up their achievements. |
| Co-op | Best-effort only. |

### Reincarnation only from the Winnowing cauldron

Since 1.5.1, finishing any of the three Winnowings (Predation, Mortality, Survival) spawns a
**Cauldron** ("Rewrite", token `PAGE_CAULDRON_NAME`). It takes 3 pages of any kind (the new `Page`
cost type) and gives the **Page of Reincarnation**, a guaranteed source in every run. In the game
code, the trial controller spawns it (`ChampRushMissionController.SpawnCauldrons`), and the page is
the N'tormat spell `Die` (`CURSEDBOOK_SPELL_DIE`). Per the wiki, the cauldron stands behind the
back wall of the safe room; consumed pages can pay for it, but the Shredded Page can't.

**Idea (user, 2026-12-19):** stop Reincarnation from dropping anywhere else, so the cauldron is the
only way to get it. Reincarnation then becomes a concrete logic term, so travelling through it can
be in logic, and random page drops can't skip ahead out of logic.

**Decided (user, 2026-12-19):** the trial itself reliably gives 3 pages, so Reincarnation is
written as `Winnowings AND Cauldron` (no page source, no term of its own), and interactable shuffle
counts the new cauldron as the existing Cauldron kind.

**Done (2026-12-20), logic and client:**

- Routes (from the user's list), each `<place> AND Winnowings AND Cauldron`:
  - Iron Alluvium (either variant) -> Conduit Canyon;
  - A Moment, Whole -> Commencement;
  - Neural Sanctum or **Gilded Coast** (new) -> Soulbound Threshold;
  - any Bulwark's Ambry, Helminth Hatchery, Reformed Altar, Prime Meridian or Soulbound Threshold ->
    Terminal Lucidity.

  Left out because they add nothing:
  - Wetland Aspect or Tenebrous Quagmire -> a random Winnowing (you'd need one already);
  - Void Fields -> Void Locus and Void Locus -> The Planetarium (already reachable from there);
  - the 30-second same-tier reroll.

  The explanation is at the top of the Environments section of `data/logic.txt`.
- `Use Cauldron` also accepts `Winnowings`. The Cauldron kind gained `PAGE_CAULDRON_NAME`, so
  interactable shuffle hides the Winnowing cauldron while Cauldron is locked. Catalog `m10-10`.
- **Client fix: Reincarnation and environment locks.**
  - **Reroll:** the 30-second reroll picks any scene of the current scene's `stageOrder` (it follows
    stage-tier shuffle) straight from `SceneCatalog`. Only DLCs filtered it, not `Run.CanPickStage`,
    so it could land on a locked environment.
  - **Fixed routes:** a locked destination was refused by the portal lock only after the ritual had
    killed the players, which ends the run.
  - **Now:** `EnvironmentGate` hooks the zone's own `CursedBookSacrificeZone.CanPickStage`. The
    reroll only offers unlocked environments of the same tier, and a zone whose destination is locked
    isn't a valid zone, so the game neither kills nor moves anyone there.
  - **Not tested in game:** reaching a Winnowing and its cauldron can't be done unattended.

**Done (2026-12-20): Reincarnation only from the cauldron** (client, `Stages/ReincarnationGate`,
Archipelago profile only).

Page sources (per the user): completing a Winnowing, the Wake event at an Ancient Sepulcher, a Shrine
of Compulsion objective, and Discarded Pages on Wetland Aspect, Tenebrous Quagmire, Void Fields,
Prime Meridian and Solutional Haunt. In the game code they all draw from drop tables:
- the trials' and Shrine of Compulsion's rewards: `DLC4ProgressionController.pagePickupDropTable`;
- the dramatic page pickups: `pageDropTable`;
- the Wake: its `rewardDropTable`;
- the Discarded Pages: page pickers.

The page tables are `BasicPickupDropTable`s (`dtPageOnly`) that read the run's page list.

What the gate does:
- **The run's page list:** removes Reincarnation from `Run.availablePageTierDropList` and from the
  page entry of `allAvailableTierDroplists` (the page upgrade spell reads that one).
- **Explicit tables:** an `ExplicitPickupDropTable` that offers Reincarnation among other pages
  loses it. One that offers nothing else keeps it; the cauldron's is `dtPageDie`.
- **Command and Recycler choices:** the transmutation groups leave Reincarnation out, unless the
  pickup being changed already is Reincarnation.

**Checked in game (unattended):**
- Both page tables, over 1000 draws each, gave every other page and Reincarnation 0 times.
- The Command/Recycler group of a page no longer holds it, and `dtPageDie` is the only loaded table
  that still gives it.
- In Winnowing of Mortality (`sad1`), using the cauldron with 3 pages dropped the Page of Reincarnation
  (and The N'tormat for a survivor without one).

**Not checked (user to test):**
- a real trial, a Wake, a Shrine of Compulsion and the Discarded Pages, dropped and picked;
- the Artifact of Command, and the Recycler on a page;
- interactable shuffle with Cauldron locked hiding the Winnowing's cauldron.

## Known issues

- **Stage counter vs stage tier.** When environments are locked, runs loop back early, so the
  game's stage counter (stages cleared) drifts away from the tier of the environment you're
  actually on. Game behavior that keys off the counter then misfires. Example from the M3
  playtest: an Access Node on Scorched Acres (a stage-3 environment) opened a portal to
  Solutional Haunt. That should only happen from a stage-4 environment; from stage 3 it should
  lead to Conduit Canyon. Most likely the stage counter was at a multiple of 4. **Direction:**
  make such behavior follow the *environment's* tier (its `stageOrder`, or its assigned tier once
  stage-tier shuffle exists), not the raw count. That means finding every place the game reads
  the counter for content decisions (alternate portals, Access Nodes, some spawn and loop checks)
  and deciding per case which one should apply. Logic uses environment tiers already; this is
  about making the game agree. Also needed for stage-tier shuffle (M7).
  Found in M4: the Celestial Portal (third stage of a loop) and the Access Node's Conduit Canyon
  portal also use the counter. Halcyon shrines, the storm portal and the Exchange portal use the
  environment's tier or name, so they already behave. **Fixed in M7** for the Celestial Portal
  (tier 3, after looping) and the Access Node (Conduit Canyon on tiers 1-3, Solutional Haunt on
  4-5). **Fixed in M12** (2026-10-29) for everything else: the counter now only goes up along the
  normal path (`Stages/StageCounter.cs`), so spawn cards, elites and the rest follow logic.

## For later review

- [x] **Kill checks credit any death.** Decided 2026-10-24: only kills by you or your minions
  (drones, turrets, ...) count, as for the custom challenges. Monster infighting and deaths with no
  killer (falls, hazards) no longer send kill checks. To check in play: special bosses whose death
  is scripted (the Solus Heart, for example) still count.
- [x] **Crowd Control** overlapped the base game's "Multikill!". Replaced on 2026-10-24 by **Riot
  Shield**: prevent 2,000 damage in a single run (blocked hits, armor, flat reduction and
  invincibility all count; the killing hit doesn't). Checked in game (automated, with 20 Repulsion
  Armor Plates and 5 Tougher Times): 573 damage prevented in about 50 seconds for 40 taken.

## Risks

| Risk | Impact | Mitigation |
|---|---|---|
| The mod touches a non-`Archipelago` profile or Steam achievements | Damages the player's real save or account | Hard rules in the [client design](design/client-mod.md#profile-safety-hard-rules): name gate, sidecar completions, Steam guard, startup backups. Tested first in M1. |
| The game logs into a profile before plugins load | Safety hooks would be too late | Check in M1. The completion sidecar means there's nothing to push even then. |
| Mid-run unlock application is unstable | Item unlocks only take effect next run | Acceptable fallback. Test in M1. |
| Some achievements bypass the `AddAchievement`/`OnGranted` path | Missed checks or leaked rewards | Spike in M1. The dump lists tracker types to audit. |
| Game patches rename or move things | Broken logic or IDs | Key everything by string identifiers. Append-only registry. Validator. |
| A challenge is effectively impossible in a seed (RNG, online-only) | Stuck seeds | Tags + `excluded_challenge_tags`. Never put progression on `online` challenges. Soft logic. |
| Long seeds (Monsoon masteries, grind challenges) | Players stall | Skins category off by default. Grind challenges hold no progression by default. Presets. |
| MultiClient.Net (netstandard2.0 build under Unity Mono) doesn't support compressed websockets; the server warns that this "may stop working in the future" | Future connection failures | The existing RoR2 mod has the same limitation. Watch for a library update. |
| No license on the existing client repo | Can't copy code from it | Reimplement, or ask Kindasneaki for permission. |

## Decisions log

| # | Question | Decision (2026-10-15) |
|---|---|---|
| 1 | Name | apworld package `ror2_challenges`. The display game string is proposed as "Risk of Rain 2 Challenges" (cosmetic, can still change before the first release). |
| 2 | Which wins count | Seven win types, all accepted by default: Mithrix escape, Obliteration, Twisted Scavenger, Voidling + Deep Void portal, False Son rebirth, accepting the Solus Heart's offer, N'kuhana sacrifice after the Anima Harvester. |
| 3 | Starting survivors | Default: every challenge-less survivor starts unlocked. Option: a random single starter, with custom unlock challenges for every challenge-less survivor. |
| 4 | Co-op | Not planned. Best-effort if it ever happens. |
| 5 | Steam achievements | Never granted. The mod only ever acts on a profile named `Archipelago` and makes timestamped backups of every profile at startup. |
| 6 | Extra checks and modes | Later. Scheduled as M5–M10 (2026-10-17, extended 2026-10-21); the rest is under [Ideas not yet scheduled](#ideas-not-yet-scheduled). |
| 8 | Milestone order (2026-10-17) | Win conditions, interactable shuffle, stage-tier shuffle, next-stage choice, extras, logic check, then polish and release. Item randomization moved after the logic check (2026-10-23). |
| 7 | Upstream | Separate game for now. |
| 9 | Item randomization (2026-10-27) | On hold, not scheduled; M12 is now Archipelago interactions (hints, notifications, tracker, DeathLink). |
