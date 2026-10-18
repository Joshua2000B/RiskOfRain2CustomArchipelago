# M5 playtest: goal parts and visit checks

New seed needed (catalog `m5-1`); use a blank `Archipelago` profile.

## 1. Generate and host

All three goal parts, visit checks, base game:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "goal_final_bosses: 1; goal_exploration: true; visit_checks: true"
```

Exploration over every environment is long. For a shorter test, leave `goal_exploration` off,
or hand yourself environments with `/send` from the server window.

## 2. What to test

- [ ] Entering an environment for the first time gives `[AP] Visit check: Visit <environment>`
      and a `Goal progress:` line. Another variant of the same environment (e.g. the other
      Titanic Plains layout) doesn't give a second check.
- [ ] Killing Mithrix updates `final bosses 1/1`.
- [ ] A win updates `survivor wins 1/1`.
- [ ] `ap_status` shows the goal line and which environments are still unvisited.
- [ ] The goal completes only when every enabled part is done (`Goal complete!` in chat, and the
      server window says the game is complete).
- [ ] Optional: a seed with `split_variants: true` gives separate checks for variants (Golden
      Dieback, Viscous Falls, Titanic Plains (2), …).

## 3. Report back

Anything odd, plus whether the goal parts and visit checks feel right.
