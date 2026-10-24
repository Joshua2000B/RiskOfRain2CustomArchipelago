# Design: difficulty options (M10c)

Status: **built** (2026-10-23), waiting for the playtest.

## Options

| Option | Effect | Default |
|---|---|---|
| `default_difficulty` | The difficulty the lobby starts on: `drizzle`, `rainstorm` or `monsoon`. You can still pick another. | `rainstorm` |
| `eclipse_difficulties` | The lobby also offers Eclipse 1–8 in normal runs. | off |
| `forced_difficulty` | `off`, `drizzle`, `rainstorm`, `monsoon`, `eclipse_1` … `eclipse_8`: every run uses it and the lobby offers no other. | `off` |

Karma stays your choice (Commando's "Retribution" needs it). Artifacts stay your choice too.

## Logic

Challenges that depend on difficulty (checked in the game data and the achievement code, not just
the descriptions):

- The 20 per-survivor Monsoon skin challenges ("clear the game on Monsoon").
- **The Calm** (escape the moon on Monsoon) and **Deicide** (defeat an Elite boss on Monsoon), both
  in the `general` category.

All of them are tagged `monsoon`, and the game counts Monsoon *or harder*, so every Eclipse level
counts as Monsoon. A forced difficulty below Monsoon removes all `monsoon`-tagged challenges.
Nothing else in logic changes; a default difficulty or Eclipse availability changes nothing.

## How it works

- Difficulties are choices of the game's "Difficulty" rule. Eclipse 1–8 are already choices
  there, hidden in normal runs (`excludeByDefault`). Each game mode narrows the lobby's choices in
  `Run.OverrideRuleChoices` (Eclipse mode uses it to force its level, turn artifacts off and set
  Karma).
- The client (`Stages/DifficultyGate.cs`) hooks that method for normal runs only (not Eclipse
  mode, Simulacrum or the Prismatic Trials): it offers the Eclipse choices, or forces one choice;
  and it sets the rule's default choice while the Archipelago profile is active.
- Eclipse's modifiers come from the selected difficulty itself (the game checks the run's
  difficulty), so a normal run on Eclipse 3 gets Eclipse 1–3's modifiers. No Eclipse progress is
  recorded: that only happens in Eclipse mode.
- Slot data `difficulty`: `default` and `forced` as the game's difficulty names (Easy, Normal,
  Hard, Eclipse1–8; `forced` null when off), and `eclipse`.

Checked in game (automated): a seed forcing Eclipse 3 started its run on Eclipse 3; a seed with a
Monsoon default and Eclipse levels allowed started on Monsoon, with the Eclipse choices offered.
