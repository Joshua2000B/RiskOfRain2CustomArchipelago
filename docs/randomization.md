# What gets randomized

Everything the randomizer changes, and the option for each part. For every single check and item by
name, see [Every check and item](checks-and-items.md).

- [The basics](#the-basics)
- [Goal](#goal)
- [Checks](#checks)
- [Items](#items)
- [Changes to the world](#changes-to-the-world)
- [Difficulty and logic](#difficulty-and-logic)
- [Multiworld and cosmetic options](#multiworld-and-cosmetic-options)
- [What isn't randomized](#what-isnt-randomized)

## The basics

In Archipelago, a **check** is something you do in your game that sends out an item, and an **item** can
belong to anyone in the multiworld. Here, checks are mostly the game's challenges and the first time you
kill, reach or use something. Items are what you need to do more of that: survivors, skills,
environments and unlocks.

You play normal runs on a fresh in-game profile. Progress carries over between runs, so a run that ends
early still counts for whatever you did in it.

How big a seed gets, without Item Randomization:

| Options | Checks | Unlocks | Skins | Filler and traps |
|---|---:|---:|---:|---:|
| Defaults, base game | 176 | 126 | 0 | 50 |
| Defaults, all four DLCs | 295 | 183 | 0 | 112 |
| Everything on, base game | 331 | 199 | 11 | 121 |
| Everything on, all four DLCs | 632 | 319 | 62 | 251 |

Each DLC has its own option, and all four are off by default: **Survivors of the Void**, **Seekers of the
Storm**, **Alloyed Collective** and **Hallowed Concepts**. Turn on only the ones you own.

## Goal

Up to three parts. Every part you turn on must be done.

| Option | Default | What you have to do |
|---|---|---|
| Goal: Survivor Wins | 3 | Win a run with this many different survivors (0 to 21; 0 turns it off, and it's capped at the survivors in your seed) |
| Goal: Final Bosses | off | Kill this many different final bosses: Mithrix, the Twisted Scavenger, the Voidling, the False Son, the Solus Heart and the Echo of Providence |
| Goal: Exploration | off | Visit every environment in the seed, across any number of runs |

**Accepted Endings** picks which endings count as a win. By default all of them do:

| Ending | How | DLC |
|---|---|---|
| `mithrix` | Escape the moon | |
| `obliteration` | Obliterate yourself at the Obelisk | |
| `twisted_scavenger` | Kill the Twisted Scavenger | |
| `voidling` | Kill the Voidling and take the Deep Void portal | Survivors of the Void |
| `false_son` | Defeat the False Son and rebirth | Seekers of the Storm |
| `solus_heart` | Accept the Solus Heart's offer | Alloyed Collective |
| `nkuhana` | Sacrifice yourself to N'kuhana after killing the Anima Harvester | Hallowed Concepts |

## Checks

The counts are the most a seed can have: the base game alone, and with all four DLCs.

| Checks | Option | Default | Base game | All DLCs |
|---|---|---|---:|---:|
| Win a run as each survivor | always | on | 11 | 20 |
| Reach each accepted ending | always | on | 3 | 7 |
| Challenges that unlock items and equipment | Challenge Categories: `general` | on | 43 | 44 |
| Challenges that unlock survivors | Challenge Categories: `survivor_unlocks` | on | 9 | 14 |
| Survivor skill challenges | Challenge Categories: `skills` | on | 39 | 65 |
| Artifact trials | Challenge Categories: `artifacts` | on | 18 | 20 |
| Survivor skin challenges (Mastery, ...) | Challenge Categories: `skins` | off | 11 | 62 |
| Custom challenges for survivors that start unlocked | Starting Survivors: `random_single` | off | 2 | 6 |
| Custom challenges for default skills | Default Skill Lock or Default Skill Shuffle | off | 41 | 73 |
| First kill of each regular monster | Kill Checks: `normal_monsters` | on | 21 | 43 |
| First kill of each teleporter boss | Kill Checks: `normal_bosses` | on | 11 | 16 |
| First kill of monsters from special events (Mimic, Healing Core, ...) | Kill Checks: `special_monsters` | on | 3 | 16 |
| First kill of each unique boss (Mithrix, Aurelionite, ...) | Kill Checks: `special_bosses` | on | 5 | 13 |
| First kill of each elite type | Kill Checks: `elites` | on | 6 | 12 |
| Finish the teleporter event of each stage | Stage Complete Checks | on | 14 | 36 |
| First visit to each environment | Visit Checks | off | 20 | 52 |
| First use of each kind of interactable | Interactable Shuffle | off | 45 | 79 |
| Use a Newt Altar in each environment that has them | Newt Altar Checks: `per_environment` | off | 13 | 30 |
| Enter this seed's artifact codes | Artifact Code Checks | off | 13 | 15 |
| Buy what the Newt sells | Newt Shop | off | 3 | 9 |

More about some of them:

- **Challenges** are the game's own achievements. Their usual reward goes into the multiworld instead of
  to you. They never count as Steam achievements.
- **Kills** by your drones, turrets and other minions count as yours.
- **Stage Complete** also covers the Void Fields (all nine Cell Vents), the Void Locus (all four Deep Void
  Signals) and each Winnowing (a finished trial).
- **Interactables:** a few special ones, such as lockboxes, Lunar Buds and the Glass Frog, are checks that
  are never locked.
- **Newt Altars** cost no Lunar Coins with `per_environment`. With `single`, using any one of them is a
  single check, as part of Interactable Shuffle.
- **Artifact codes:** the code tablets on some stages show new codes, random for the seed. Enter them at the
  Compound Generator. They open no portal, and the artifacts' own codes still work. A tablet shows its
  original code again once its check is done.
- **Newt Shop:** three stands in the Bazaar Between Time (5 Lunar Coins each), three in the Computational
  Exchange (a key item each) and one at the end of each Winnowing (2 hexes each). Each stand tells you what it
  sells, and for whom.
- **Split Environment Variants** counts second layouts and variants of an environment (Titanic Plains'
  other layout, Treeborn Colony and Golden Dieback, ...) as checks of their own, for visits, completed stages
  and Newt Altars. The counts above include them.

### Leaving out challenges you don't like

- **Excluded Challenge Tags** removes challenges by tag. `online` (needs the Prismatic Trials) and `dying`
  (needs dying over and over) are excluded by default. You can add `monsoon`, `long_run` and `luck`.
- **Grind Challenges** handles lifetime totals such as 3,000 kills. By default (`no_progression`) they are
  checks that never hold anything important. They can also be regular checks, or be removed.

## Items

| Items | Option | Default | Base game | All DLCs |
|---|---|---|---:|---:|
| Survivors with an unlock challenge | always | on | 9 | 14 |
| Survivors that normally start unlocked | Starting Survivors: `random_single` | off | 2 | 6 |
| Environments | Environment Shuffle | on | 18 | 41 |
| Alternate skills | always | on | 39 | 65 |
| Item and equipment unlocks | always | on | 43 | 44 |
| Artifacts | always | on | 18 | 20 |
| Interactables | Interactable Shuffle | off | 37 | 66 |
| Default skills | Default Skill Lock or Default Skill Shuffle | off | up to 47 | up to 87 |
| Almost every other item and equipment | Item Randomization | off | 60 | 145 |
| Skins | Skins: `fill` | off | 11 | 62 |
| Filler and traps | Filler Weights, Trap Percentage | on | the rest | the rest |

If a seed has too few checks for all of them, some artifacts, skills and unlocks are given to you at the
start instead.

### Survivors

By default, survivors without an unlock challenge start unlocked (Commando, Huntress, and Railgunner,
Seeker, Operator or Enforcer with their DLC). The others are items. With Starting Survivors:
`random_single`, you start with **one random survivor**, and every other one is an item.

### Environments

With **Environment Shuffle** (on by default) you can only travel to environments you have received. That
includes hidden realms and final stages such as the Bazaar Between Time, Gilded Coast, Commencement and
Prime Meridian. You start with one random stage-1 environment. When you have nothing for the next stage, the
run loops back to a stage-1 environment you do have.

### Skills

Alternate skills are always items. Two options add the default ones, and each default skill then gets a
[custom challenge](checks-and-items.md#default-skill-challenges-73) as its check:

- **Default Skill Lock:** survivors start with only their default primary skill. Secondary, utility and
  special are items. Captain starts without Supply Beacons, Acrid with Poison or Blight, Operator with one
  random drone and Acolyte with a random passive.
- **Default Skill Shuffle:** each slot starts with a *random* skill for that slot, and the others are items.
  With Default Skill Lock as well, only the primary slot starts filled.

The first skill you receive for an empty slot equips itself, also in the middle of a run.

### Interactables

With **Interactable Shuffle**, everything but the normal Chest is an item: shrines, drones, turrets, 3D
printers, multishops, large and legendary chests, barrels, scrappers, Newt Altars, void cradles and more. A
kind doesn't spawn until you receive it.

### Items and equipment

What drops in a run is still up to chance. The randomizer decides what *can* drop:

- **Item Randomization off:** only the 30 items and 14 equipment that challenges unlock in the game are
  Archipelago items. Everything else can drop from the start, as usual.
- **Item Randomization on:** almost every item and equipment is locked. You start with a small random
  selection, and the rest arrive as items.

With it on:

- A locked item never drops at random: not from chests, shrines, printers, bosses, the Recycler, Artifact of
  Command or monster inventories. Something that names a certain item, such as a Wandering CHEF recipe, can
  still give a locked one.
- An item you receive during a run can drop from the next roll on. Chests already on the stage keep what they
  hold.
- Some items come together: a void item with the item it corrupts, Kjaro's and Runald's Band, and the four
  Heresy items.
- Never locked: boss, planet and meal items, scrap, elite aspects, Reincarnation and the Shredded Page.

**Starting Item Pool** sets how many of each kind you start with, at least 1 of each. If the seed has too few
checks for the rest, you start with more.

| | Common | Uncommon | Legendary | Lunar | Hallowed | Hex | Page | Equipment | Lunar equipment |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Default | 12 | 8 | 3 | 3 | 2 | 1 | 1 | 2 | 1 |

### Skins

By default you start with every skin. With Skins: `fill`, they take item slots that would otherwise be filler.

### Filler

The slots nothing else needs are filled with gifts. Apart from Lunar Coins, a gift arrives as soon as you
receive it **and again at the start of every later run**, so your runs get stronger as the seed goes on.
**Filler Weights** sets how common each one is, and 0 turns it off.

| Filler | What it gives |
|---|---|
| Lunar Coins | 5 Lunar Coins, once |
| Common, Uncommon, Legendary, Boss or Lunar Item | One item of that kind at your feet, from the ones you have unlocked |
| Equipment | One equipment you have unlocked |
| Elite Aspect | A random elite aspect, such as Ifrit's Distinction |
| Gold | As much as three small chests cost at that point |
| Experience | Two levels |
| Drone Buddy | A random common drone that joins you, one you could buy yourself |

### Traps

**Trap Percentage** (25% by default) turns part of the filler into traps, and **Trap Weights** sets how
common each one is. A trap goes off a few seconds after you receive it, or early in your next stage if you
aren't in a run. It waits while you are in the Bazaar Between Time or the Computational Exchange.

| Trap | What happens | DLC |
|---|---|---|
| Mountain Trap | The teleporter gets a Shrine of the Mountain stack | |
| Combat Trap | A group of monsters spawns near you | |
| Pest Control | A swarm of 8 Blind Pests spawns around you | Survivors of the Void |
| Artifact Trap | A random artifact is on for this stage | |
| Order Trap | Your items are sequenced, as by a Shrine of Order | |
| Time Warp | The difficulty timer jumps ahead 3 minutes | |
| Heresy Trap | A random Heresy item replaces one of your skills for this stage | |
| Hex Trap | You get three random hexes | Hallowed Concepts |
| Invalidation Trap | Your items stop working for 10 seconds | Alloyed Collective |
| Umbra Trap | A dark copy of you, with your items, hunts you down | |
| Evolution Trap | Every monster gets a random item for the rest of the run | |
| Lemurian Trap | You are a Lemurian for 22 seconds | Hallowed Concepts |

## Changes to the world

All off by default. Logic follows each of them.

- **Stage-Tier Shuffle** moves environments to a random stage (1 to 5). Each stage keeps its usual number of
  environments, and monsters follow the new layout. Whatever ends up on stage 5 gets the Primordial Teleporter.
  Reformed Altar, Treeborn Colony, Golden Dieback and Conduit Canyon stay where they are.
- **Monster Shuffle** gives each environment the monsters of another one: only the teleporter bosses (`bosses`),
  or the bosses and, separately, all other monsters (`all`). Every monster can still be found somewhere. Hidden
  realms and final stages keep their own.
- **Next Stage Choice** lets you pick the next environment. With `teleporter_seers`, a free Lunar Seer for each
  environment you have appears after the teleporter event. With `bazaar_seers`, the free Seers are in the Bazaar
  Between Time instead.

## Difficulty and logic

| Option | Default | What it does |
|---|---|---|
| Default Difficulty | Rainstorm | What the lobby starts on; you can still change it |
| Forced Difficulty | off | Every run is on this difficulty, from Drizzle to Eclipse 8. Below Monsoon, challenges that need Monsoon are left out |
| Eclipse Difficulties | off | Also offers Eclipse 1 to 8 in the lobby for normal runs |
| Logic Difficulty | normal | How much the randomizer expects you to have before it counts a win as possible |

What **Logic Difficulty** expects before a win:

| | `normal` | `hard` |
|---|---|---|
| Skills | One in every slot | Your starting skills |
| With Interactable Shuffle | A Large Chest, a Legendary Chest and an Equipment Barrel (or the matching Multishop Terminals) | Normal chests only |
| With Item Randomization | 20 common, 15 uncommon and 5 legendary items, among them 10 healing, 10 damage and 10 utility items | The same |

`normal` also expects a secondary skill before you complete a stage (with Default Skill Lock), and puts
challenges that are slow at the start later. You can always try something before logic expects it.

Every requirement is written out in [`data/logic.txt`](../data/logic.txt), one block per check.

## Multiworld and cosmetic options

- **DeathLink** (off): when your run ends in defeat, everyone else with DeathLink dies, and the other way
  around. A revive such as Dio's Best Friend still saves you.
- **Challenge Lunar Coins** (on): completing a challenge still gives its usual Lunar Coins.
- **Music Randomization** (off): every environment plays a random stage song and a random boss song, fixed for
  the seed or new on every stage. Special fights keep their music.

There are three presets in the options: **Quick** (1 survivor win, no grind challenges), **Standard** (the
defaults) and **Long** (8 survivor wins, grind challenges are regular checks).

## What isn't randomized

- What is inside a chest, printer or shrine is rolled by the game as usual, from what you have unlocked.
- Survivors' stats, items' effects and the maps themselves are the game's own.
- Your other profiles and your Steam achievements are never touched.
- Co-op isn't supported. Each player plays their own single-player game.
