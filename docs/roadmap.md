# Roadmap

Following the Archipelago dev FAQ: prove the client side first, then a trivial apworld, then
end-to-end, then iterate.

## M0: Environment setup

- [ ] Archipelago checked out from source (Python 3.11+ venv, `pip install -r requirements.txt`).
      Link `apworld/ror2_challenges` into its `worlds/` folder.
- [ ] Client project scaffold (`netstandard2.1`, the NuGet packages in the
      [client design](design/client-mod.md#basics)) with a post-build copy into an r2modman dev
      profile. Use a profile separate from your existing `Archipelago` one, because our mod is
      incompatible with the existing one.
- [ ] Decide the game name and plugin GUID (see open questions).

## M1: Client spike (biggest risk first)

Prove each mechanism with hard-coded IDs and no Archipelago connection:

- [ ] Detect an achievement grant on a fresh profile and suppress its unlock reward.
- [ ] Grant an unlockable at runtime: a survivor in the lobby, a skill, and an item mid-run.
      Confirm they show up in character select and in drops.
- [ ] Detect a boss kill and a winning ending with the survivor used.
- [ ] Block one environment from stage selection.
- [ ] `ap_dump` writes `game_dump.json`.

## M2: Trivial end-to-end

- [ ] apworld with ~10 hand-written challenges, 3 survivors, and the goal "1 survivor win".
- [ ] Client connects with MultiClient.Net, sends checks, receives unlocks, sends the goal.
- [ ] Generate locally, host with `MultiServer.py`, play through.

## M3: Full data and logic (single player, base game)

- [ ] `build_catalog.py`, `logic_overrides.yaml`, `id_registry.json`.
- [ ] All base-game challenges, bosses and survivor wins. Environment regions. Options. Tests.
- [ ] Profile binding, persistence and offline outbox, resync.
- [ ] UI: connect panel, chat feedback, challenge-menu reward labels.

## M4: DLCs

- [ ] SotV, SotS, Alloyed Collective, Hallowed Concepts: environments, endings, bosses, overrides.
- [ ] DLC ownership validation on connect.

## M5: Polish and release

- [ ] Game-info and setup docs for the apworld (`docs/en_<Game>.md`, `setup_en.md`).
- [ ] Thunderstore package. `.apworld` release on GitHub.
- [ ] Playtest balance: defaults, presets, soft logic.

## Later

Co-op (relay design in the [client doc](design/client-mod.md#multiplayer)), DeathLink, traps,
PopTracker pack, locking default survivors, extra custom checks (first visit to each
environment, Eclipse levels, Simulacrum waves), modded survivor support.

## Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Mid-run unlock application is unstable | Item unlocks only take effect next run | Acceptable fallback. Test in M1. |
| Some achievements bypass the `AddAchievement`/`OnGranted` path | Missed checks or leaked rewards | Spike in M1. The dump lists tracker types to audit. |
| Game patches rename or move things | Broken logic or IDs | Key everything by string identifiers. Append-only registry. Validator. |
| A challenge is effectively impossible in a seed (RNG, online-only) | Stuck seeds | Tags + `excluded_challenge_tags`. Never put progression on `online` challenges. Soft logic. |
| Long seeds (Monsoon masteries, grind challenges) | Players stall | Skins category off by default. Grind challenges hold no progression by default. Presets. |
| No license on the existing client repo | Can't copy code from it | Reimplement, or ask Kindasneaki for permission. |

## Open questions

These are decisions for you:

1. **Game name.** Archipelago needs a unique name. Candidates: "Risk of Rain 2 Challenges",
   "Risk of Rain 2: Unlock Randomizer", or something else. It's used in YAMLs, the webhost and
   the apworld folder name (`ror2_challenges`).
2. **Default endings.** Should Obliteration ("True Respite") count as a win for the goal?
   *(Proposal: no.)*
3. **Default survivors.** Keep Commando, Huntress and the DLC defaults as free starters, or
   lock them and start with one random survivor? *(Proposal: free in v1, option later.)*
4. **Co-op priority.** Is playing with friends important for the first playable version?
   *(Proposal: no, phase 2.)*
5. **Steam achievements.** Should completing a challenge in AP mode also grant the real Steam
   achievement? *(Proposal: off, maybe an option later.)*
6. **Extra checks.** Beyond challenges, bosses and survivor wins: are environment first-visit
   checks or "clear stage N in run" checks wanted? *(Proposal: later, as options.)*
7. **Upstream.** Should this eventually be offered to Kindasneaki as a third mode of the official
   RoR2 world, or stay a separate game? *(Proposal: separate for now, since the architecture
   doesn't block merging later.)*
