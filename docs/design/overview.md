# Design: overview

## Pitch

Risk of Rain 2 already has a built-in progression system: ~200 challenges that unlock survivors,
skills, skins, items, equipment and artifacts. This mode randomizes **that** system.

- Completing a challenge, killing a boss for the first time, or winning as a survivor **sends a
  check**.
- Whatever that challenge normally unlocks is shuffled into the multiworld. You **receive
  unlocks** (for example "Artificer", "Huntress: Ballista", "Items: 57 Leaf Clover",
  "Environment: Sky Meadow") from your own checks and from other players.
- **Win by winning a run with N different survivors.**
- In-run items are *not* randomized. They drop normally, but only from the pool of items you've
  unlocked.

Each run is a fresh roguelite attempt. Across runs, your unlocks grow and new challenges become
reachable (new survivors, new environments, new items that enable specific challenges).

## Player experience (example)

1. Create a YAML: DLCs owned, goal = 3 survivors, environment shuffle on, skins in the pool, and
   so on.
2. Start RoR2 with the mod and pick the "Archipelago" profile the mod creates for this slot. It
   starts blank: only Commando and Huntress, default skills, a starting set of items, and one
   stage-1 environment.
3. Connect in the lobby. Play. Your first teleporter clears "Advancement" (check sent!) and you
   receive "Environment: Abandoned Aqueduct" from someone else. Dying 5 times over a few runs
   clears "Learning Process". You get "Survivor: MUL-T" from a friend's Hollow Knight world.
4. The challenge log in the menu shows each challenge with the Archipelago item it holds (via
   location scouting). You can hint for things.
5. Win as Commando, then MUL-T, then Bandit: goal complete.

## Architecture

```
┌───────────────────────── Archipelago ──────────────────────────┐
│  Generator ── apworld "ror2_challenges" (Python)               │
│     items: unlockables + environments + filler                 │
│     locations: challenges + boss kills + survivor wins         │
│     logic: survivors / environments / key item unlocks         │
│  MultiServer ── slot_data, items, checks, data storage         │
└──────────────────────────────┬─────────────────────────────────┘
                               │ WebSocket (Archipelago.MultiClient.Net)
┌──────────────────────────────┴─────────────────────────────────┐
│  RoR2 + BepInEx + R2API                                        │
│  Client mod "ror2challenges" (C#, host connects)               │
│   ├─ ProfileManager        dedicated AP profile per slot       │
│   ├─ ChallengeInterceptor  achievement grant → LocationCheck   │
│   ├─ UnlockGranter         AP item → profile unlockable        │
│   ├─ BossKillTracker       first kill per boss → LocationCheck │
│   ├─ RunOutcomeTracker     win as survivor → LocationCheck/goal│
│   ├─ EnvironmentGate       block stages not yet unlocked       │
│   ├─ Relay (R2API net)     multiplayer sync host ↔ clients     │
│   └─ UI                    connect panel, challenge rewards    │
└────────────────────────────────────────────────────────────────┘
             ▲
             │ dump command (dev only)
┌────────────┴───────────────┐
│ tools/ data pipeline        │  game catalogs → JSON → apworld tables
└─────────────────────────────┘
```

## Key decisions

| # | Decision | Choice | Why |
|---|---|---|---|
| D1 | New game vs new mode in the existing world | **New game**, separate apworld and plugin | No shared items or locations with Classic/Explore. Avoids coordinating with upstream. Independent release cycle. The mods conflict, so the new plugin is marked incompatible with the existing one. |
| D2 | Where AP unlock state lives in-game | **A dedicated, fresh RoR2 user profile per AP slot** | Lifetime stats, discovered items, newt statues and logs all start at zero. Achievement trackers run naturally. Every downstream unlock check works without per-call hooks. The player's real profile is never touched. See [client design](client-mod.md#profile-strategy). |
| D3 | How a challenge becomes a check | Hook achievement *granting*: record the achievement in the AP profile and send the location, but **don't** apply its original unlock reward | Reuses the game's own ~200 trackers, so we don't reimplement any challenge logic. |
| D4 | How an AP unlock item is applied | `UserProfile.GrantUnlockable` on the AP profile, then refresh network and run state | That's the game's own unlock path, so the UI, lobby rules, drop tables and loadouts all follow. |
| D5 | Environment gating | Optional (default **on**), modeled on Explore mode, keyed by scene `cachedName` | Matches what you asked for and gives progression structure. Scene names are stable across patches; indexes aren't. |
| D6 | Goal | Win a run with **N distinct survivors**. Which endings count is configurable. | Matches what you asked for. "Win as X" locations double as the progress tracker, so no extra state is needed. |
| D7 | Data source | **Generated from the game** by a dump command, plus a hand-curated logic overlay | 205 challenges across 4 DLCs, and patches keep adding more. Hand-copying would rot. |
| D8 | Multiplayer | Single player first. Co-op later: host connects, clients relay their challenge completions. | Keeps the first version small. The architecture leaves room for co-op. |
| D9 | Steam achievements | Not granted by default while in AP mode | Avoids side effects on your real Steam account. Could become an option. |

## Scope boundaries

**In scope (v1):** base game plus all four DLCs (each behind a toggle), challenges as locations,
boss first-kills, survivor wins, environment gating, the N-survivors goal, single player,
DeathLink (cheap to add).

**Later:** co-op, traps, a challenge-tracker UI overlay, in-game hint display, PopTracker pack,
Eclipse-level checks, more custom checks (first visit to each environment, loop counts,
Simulacrum waves).

**Out of scope:** randomizing in-run item drops (that's what Classic/Explore already do), and
modded survivors (possible later, since the data pipeline would pick up their achievements, but
not a goal).

## Docs

- [apworld design](apworld.md): items, locations, logic, options, goal
- [client mod design](client-mod.md): how the plugin works
- [data pipeline](data-pipeline.md): how tables are generated and IDs kept stable
- [roadmap](../roadmap.md): milestones, risks, open questions
