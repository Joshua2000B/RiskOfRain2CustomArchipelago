# Risk of Rain 2 Challenges

## What does randomization do to this game?

Risk of Rain 2's challenges (achievements) become the checks. Completing a challenge, killing a
monster or an elite type for the first time, charging a stage's teleporter and beating its boss for
the first time, reaching a winning ending, or winning a run as a survivor sends an item out to the
multiworld. What a challenge would normally unlock (survivors, skills, items and equipment
for the drop pool, artifacts, skins) is shuffled into the multiworld instead, and you receive
those unlocks from other players.

The environments you can travel to are items too (environment shuffle, on by default). You start
with one stage-1 environment; when the next stage has nothing unlocked, the run loops back to a
stage-1 environment you have. Optional extras:

- interactables (shrines, drones, printers, big chests, ...) as items, with their first use as a
  check;
- shuffled stage tiers;
- shuffled bosses, or bosses and monsters: each environment gets another one's;
- choosing your next stage with free Lunar Seers, after the teleporter or in the Bazaar Between
  Time;
- locked or shuffled default skills;
- a check for the first visit to each environment, and for a Newt Altar in each one;
- codes of the seed on the artifact tablets, to enter at the Compound Generator;
- checks for sale at the Newt's stands, for Lunar Coins, key items or hexes;
- music randomization, traps, and difficulty settings.

Survivors that normally start unlocked (Commando, Huntress and one per DLC) each get a custom
challenge of their own, doable with any survivor. With `starting_survivors: random_single` you
start with one random survivor and receive the rest as items.

The items you pick up during a run are **not** randomized. They drop normally, but only from
the items you have unlocked. With the optional **Item Randomization**, almost every item and
equipment is locked: each run starts with a small random pool, and the rest arrive as items. A
void item comes with the item it corrupts. An item you receive mid-run can drop from the next
chest, shrine or boss on.

For every option in detail, and every check and item by name, see
[What gets randomized](https://github.com/Joshua2000B/RiskOfRain2CustomArchipelago/blob/main/docs/randomization.md).

## What is the goal?

Up to three parts, each optional, and all enabled parts must be done:

- win a run with a number of different survivors (by default with any winning ending);
- kill a number of different final bosses (Mithrix, the Twisted Scavenger, and one per DLC);
- visit every environment, across any number of runs.

## What do the other items do?

Filler items are gifts that make your runs stronger as the seed goes on: one of the items you
have unlocked, an elite aspect, gold, experience or a drone that joins you. Each gift arrives in
your current run and again at the start of every run after that. Lunar Coins come once. Traps
(a Shrine of the Mountain stack, a swarm of Blind Pests, a Heresy item for the stage, ...) take
the place of some of the filler.

## How do I know what to do next?

- Hold **TAB** in a run: with the scoreboard, a panel at the left edge lists the checks you can do
  right now, on this stage and in this run, each with its description and progress.
- On the character select screen, each survivor's icon shows how many checks are open for it,
  and the **Archipelago** tab lists them.
- Each Lunar Seer shows how many checks wait on the stage it leads to.
- [Universal Tracker](https://github.com/FarisTheAncient/Archipelago/releases) works without a
  YAML and shows everything in logic.

## How strict is the logic?

`logic_difficulty: normal` (default) only expects a win once you can fill every skill slot and,
with interactable shuffle, use a Large Chest, a Legendary Chest and an Equipment Barrel (or the
Multishop Terminals). `hard` expects wins with your starting skills and normal chests only. With
item randomization, a win at either level needs a decent number of items unlocked first.

## Is there DeathLink?

Yes (`death_link`). A run that ends on a Defeat screen kills everyone else with DeathLink; a
revive, a win or offering yourself to N'kuhana doesn't. When someone else dies, so do you, at
once (a revive still saves you).

## Which profile is used?

The mod only works on an in-game profile named exactly `Archipelago`, and that profile must be
blank when you first connect. It never touches your other profiles, never grants Steam
achievements, and backs up all profiles every time the game starts.
