# Risk of Rain 2 Challenges

## What does randomization do to this game?

Risk of Rain 2's challenges (achievements) become the checks. Completing a challenge, killing a
monster or an elite type for the first time, or winning a run as a survivor sends an item out to
the multiworld. What a challenge would normally unlock (survivors, skills, items and equipment
for the drop pool, artifacts, skins) is shuffled into the multiworld instead, and you receive
those unlocks from other players.

The environments you can travel to are items too (environment shuffle, on by default). Optional
extras: interactables (chests, shrines, drones, ...) as items, shuffled stage tiers, choosing your
next stage with Lunar Seers, locked or shuffled default skills, music randomization, traps, and
difficulty settings.

Survivors that normally start unlocked (Commando, Huntress and one per DLC) each get a custom
challenge of their own, doable with any survivor. With `starting_survivors: random_single` you
start with one random survivor and receive the rest as items.

The items you pick up during a run are **not** randomized. They drop normally, but only from
the items you have unlocked. With the optional **Item Randomization**, almost every item and
equipment is locked: each run starts with a small random pool, and the rest arrive as items. A
void item comes with the item it corrupts. An item you receive mid-run can drop from the next
chest, shrine or boss on.

## What is the goal?

Up to three parts, each optional, and all enabled parts must be done:

- win a run with a number of different survivors (by default with any winning ending);
- kill a number of different final bosses (Mithrix, the Twisted Scavenger, and one per DLC);
- visit every environment, across any number of runs.

Visiting each environment for the first time can also be a check.

## Is there DeathLink?

Yes (`death_link`). A run that ends on a Defeat screen kills everyone else with DeathLink; a
revive, a win or offering yourself to N'kuhana doesn't. When someone else dies, so do you, at
once (a revive still saves you).

## How strict is the logic?

`logic_difficulty: normal` (default) only expects a win once you can fill every skill slot and,
with interactable shuffle, reach a Legendary Chest and the other big chests. `hard` expects wins
with your starting skills and normal chests only.

## Which profile is used?

The mod only works on an in-game profile named exactly `Archipelago`, and that profile must be
blank when you first connect. It never touches your other profiles, never grants Steam
achievements, and backs up all profiles every time the game starts.
