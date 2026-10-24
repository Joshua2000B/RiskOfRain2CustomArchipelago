# M10c playtest: difficulty

New seed needed (catalog `m10-3`). Two quick seeds cover it.

## 1. Generate and host

Eclipse levels offered, Monsoon by default:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "default_difficulty: monsoon; eclipse_difficulties: true; environment_shuffle: false"
```

A forced difficulty: the same with `forced_difficulty: eclipse_3` (or `drizzle`).

## 2. What to test

- [ ] Default: the lobby starts on Monsoon, and you can still change it.
- [ ] Eclipse offered: the lobby's difficulty choices include Eclipse 1–8, and a run on one of
      them plays with its modifiers (Eclipse 1: the teleporter boss's allies spawn, Eclipse 2:
      smaller teleporter radius, and so on). Nothing shows up in Eclipse mode's progress.
- [ ] Forced: the lobby offers only that difficulty, and the run uses it.
- [ ] Eclipse mode, Simulacrum and Prismatic Trials are unchanged.
- [ ] Karma and artifacts are still your choice in the lobby.
- [ ] With `forced_difficulty: drizzle`, the spoiler log has no Monsoon skins, The Calm or Deicide.

## 3. Report back

Anything the lobby shows differently than described.

## Results (2026-10-24, played by the user)

The difficulty selection worked.
