# Proposals: what else could be randomized

Status: **reviewed**, written 2026-12-24. The ideas the user picked are worked out in
[the design](proposal-design.md); the others are on hold. Nothing here is in the mod, and nothing was tested in
game. Every idea comes from the [wiki](https://riskofrain2.wiki.gg/) or the game's own code (1.5.1),
and I checked in the decompiled code that the mod could detect or change what it needs.

## My picks

If I had to choose, in this order:

| # | Idea | Why |
|---|---|---|
| 1 | [Newt's Shop](#1-newts-shop) | Buy checks with Lunar Coins in the Bazaar. The game still ships the unfinished shop stand for it. |
| 2 | [Newt Altar checks](#new-checks) | One per environment. The game already tracks them, and they reward exploring. |
| 3 | [Survivor milestones and endings](#new-checks) | Small to build. They fill the gap between unlocking a survivor and winning with them. |
| 4 | [Feats](#feats) | The memorable odd moments: the band room, getting kicked out by Newt, clearing the Void Fields. |
| 5 | [Artifact codes](#2-artifact-codes) | Codes from the wiki stop working, so the Compound Generator is a puzzle again. |
| 6 | [Eclipse ladder](#3-eclipse-ladder) | Eight checks and eight items for players who want it harder. |
| 7 | [Umbra and Evolution Traps](#new-traps) | They cover two artifacts that the Artifact Trap can't use. |

**Room.** With all seven at the sizes below, filler and trap slots would go from 100 to about 165 in a
default all-DLC seed, and from 46 to about 78 in the base game.

**Size** in the tables: *small* follows a pattern the mod already has; *medium* needs a new client part or new
logic; *large* touches generation, logic and the client together.

## New checks

Counts are base game / all DLCs, with Split Variants off.

| Idea | Checks | Size | How it works, and the catch |
|---|---:|---|---|
| **Newt Altar per environment** | 11 / 24 | Small | "Newt Altar: Distant Roost". Each visit has one altar in one of 3–7 fixed spots, so there is always one to find. Split Variants makes it 13 / 30. One check per *spot* would be 42 / 99, but which spot is active is luck. |
| **Survivor milestone** | 11 / 20 | Small | "Clear 3 stages as Huntress". One per survivor and milestone; the number of stages could be an option. |
| **Endings** | 3 / 7 | Small | "Ending: Obliteration", one for each accepted ending. The mod already records which ending each win had. |
| **Feats** | 15 / 23 | Medium | See [below](#feats). |
| **Winnowing trials** | 0 / 9 | Small | "Trial of Broken Glass", and so on (HC). One game function reports every finished trial. Which trial you get is random, so the last few can take a while. |
| **Shrine of Compulsion** | 0 / 5 | Small | "Complete 1, 2, … 5 different Compulsions" (HC). There are 13 objectives, picked at random, so I'd count them instead of naming them. |
| **The Wake** | 0 / 3 | Small | Bronze, Silver and Gold at the Ancient Sepulcher (HC), by how many Soul Conduits you keep. |
| **Meals** | 0 / 5 | Small | Cook each of Wandering CHEF's five meals. Only at the Computational Exchange, so it needs AC, and SotS for CHEF. |
| **First pickups** | 117 / 191 | Medium | "Pick up Crowbar", one per item that can drop. See the note below. |
| **Environment logs** | 18 / 41 | Medium | "Log: Rallypoint Delta". Most logs come from Radio Scanners, which are very rare; see [Found along the way](#found-along-the-way). |
| **Retribution for everyone** | 5 / 5 | Small | See [Found along the way](#found-along-the-way). |
| **Simulacrum** | 0 / 12 | Large | Waves 10–50 and first visits to its 7 stages (SotV). The locks for environments, items and interactables were never designed for this mode. |

**First pickups** fit item randomization best. With it on, a default all-DLC seed has only 15 filler slots,
and 60 items move to the start because there aren't enough locations. Checks for common and uncommon items
alone (49 / 76) would fix that. Without item randomization, 191 more checks is a lot of busywork, so I'd
offer them per tier and off by default.

### Feats

One option for a set of one-off accomplishments.

| Feat | Needs | Notes |
|---|---|---|
| Clear all nine cells of the Void Fields | | |
| Defeat Kjaro and Runald | | **Correction:** already a check, "Death Do Us Part" |
| Get kicked out of the Bazaar | | Annoy Newt until he throws you out |
| Buy or find Beads of Fealty | | |
| Loop | | |
| Hold 50 items at once | | |
| Hold 3 Lunar items at once | | |
| Hold an elite aspect | | Luck |
| Beat a teleporter boss before the teleporter reaches 10% | | Needs a strong build |
| Open the hidden Legendary Chest | | I still have to find out which chest the game means |
| Charge a Pillar of Mass / Design / Blood / Soul | | Commencement; four checks |
| Shoot down a Birdshark | | The 1-health flyers far off at Distant Roost |
| Fully charge a Halcyon Shrine | SotS | "Use" counts today, not finishing it |
| Crack every Geode on the way through Prime Meridian | SotS | |
| Hold 3 meals at once | AC, SotS | |
| Get kicked out of the Computational Exchange | AC | |
| Open the vault in Solutional Haunt | AC | |
| Defeat the Scavenger behind the six Ritual Sconces | HC | Lurid Basilica |
| Hold 5 Hallowed items at once | HC | |
| Survive a major catastrophe | HC | |

Sixteen of these are the game's own **Karma** milestones. The game only tracks them when Karma is on, but
the mod could run the same trackers itself, so Karma could stay your choice.

## New features

### 1. Newt's Shop

**What:** stands in the Bazaar Between Time that sell checks for Lunar Coins. Each stand shows what it sells
("Hookshot for Player2") before you buy.

**Why:** Lunar Coins get a real use, and every trip to the Bazaar becomes a decision. It is the most
Archipelago-like thing the mod doesn't have yet.

**What the game already has:**
- a leftover `BlueprintTerminal`: a stand that shows an unlock, costs coins and gives it once. Its
  prefab (`BlueprintStation`) is still listed in the game's files;
- unused voice lines for Newt when you upgrade his shop ("More growth. Good good good.").

**How it could work:**
- Option `newt_shop_checks`: 0–30, with 10 as my suggestion. Three stands per visit, always in the same order.
- Logic: the Bazaar, plus one visit per three checks. Prices stay at 1–3 coins, because coins are slow to farm.
- **Optional items:** "Shop Upgrade" adds a stand and plays the unused lines.

**Size:** medium. The client would have to ask the server what each check holds, which it doesn't do yet.

**To test first:** whether the leftover stand still loads and looks right. If not, a normal Bazaar terminal
can stand in for it.

### 2. Artifact codes

**What:** every seed gets new codes for the Compound Generator. Today you can look all of them up.

**Two versions:**
- **As items:** "Artifact Code: Glass" shows that code in the TAB tracker. This adds 18 / 19 items and no
  checks, so it uses up room.
- **On the tablets:** the stone tablets hidden in the stages show the new codes. It's the more fun version,
  but some codes only appear in odd places (the settings screen, a logbook diorama, a Twisted Scavenger's
  body), so those artifacts would still need an item.

**How:** the generator compares what you dial with a stored list, and each tablet is told which symbols to
show when it loads. The mod can replace both.

**Size:** medium for items, large for tablets. I'd start with items.

### 3. Eclipse ladder

**What:** "Win on Eclipse 1" to "Win on Eclipse 8", with any survivor, plus eight "Progressive Eclipse"
items that each open the next level. A win counts for the lower levels too.

**Why:** eight checks and eight items, so it costs no room. The mod can already offer Eclipse levels in normal
runs. A version per survivor would be 160 checks, which is too many.

**Size:** small. It should be off by default.

### 4. Fragment hunt

**What:** a fourth goal part: collect N of M "Teleporter Fragments" from the multiworld.

**Why:** it puts the spare filler slots to use and gives a shorter, more social goal than winning with many
survivors.

**Size:** small.

### 5. Boss and monster shuffle

**What:** each environment gets another environment's teleporter bosses, or its whole monster list, fixed for
the seed.

**Why:** it makes familiar stages feel new, much like the music randomizer.

**The catch:** the logic for every kill check comes from the game's spawn lists, so those would have to be
rebuilt for each seed, in the tracker too. Bosses alone are much safer than all monsters.

**Size:** large.

### 6. Smaller options

- **DeathLink amnesty:** only every Nth death is sent, or a received death gives you a trap instead of
  killing you. *Small.*
- **Karma option:** on, off or your choice, as the difficulty options do. *Small.*

## New traps

All of these would get a weight in `trap_weights`, like the current nine.

| Trap | Effect | Needs | Notes |
|---|---|---|---|
| **Umbra Trap** | A dark copy of you, with your items, attacks. | | Vengeance does this every 10 minutes; the game has a public function for it. Easy to add. |
| **Evolution Trap** | Every monster gets a random item for the rest of the run. | | Harsher than the others, so a low weight. |
| **Family Trap** | The next stage only spawns one monster family. | | Normally a 2% event with its own warning in chat. |
| **Catastrophe Trap** | A lesser catastrophe strikes. | HC | |
| **Lemurian Trap** | You are a Lemurian for 22 seconds. | HC | The game's own Compulsion does this. My favorite of the DLC ones. |

The Artifact Trap leaves out Vengeance and Evolution because they do nothing right away. The first two
traps fill that gap.

## Found along the way

- **Radio Scanners are very rare.** Our own logic file estimates about 1% per visit, yet "Use Radio Scanner"
  is a normal check that can hold progression. If you haven't seen one in your playtests, I'd make the mod
  spawn them more often until that check is done. Environment log checks would need the same help.
- **Five unfinished challenges.** The game's text files hold names and descriptions for "Retribution"
  (defeat the final boss with 8 Karma) as Huntress, Acrid, Engineer, Artificer and REX, but only
  Commando's exists. The mod could finish them as custom challenges.

## Looked at and not recommended

| Idea | Why not |
|---|---|
| Monster logs (75) | A 1–3% drop per kill. Pure grind, and the kill checks already cover the monsters. |
| Family events as checks | About 2% per stage. Better as a trap. |
| First use of each portal | Visit Checks already cover nearly all of them. |
| Eclipse per survivor (160), a check per altar spot (99) | Too many near-identical checks. |
| Permanent bonuses for every run | The filler gifts already do this. |

I left out everything we had already decided against: TrapLink, a hint display, challenge labels in the menu,
the cut traps, and randomizing which items drop during a run. Co-op and modded survivors stay on the roadmap.

## Questions for you

1. Which of these do you want? A list of numbers and names is enough.
2. **Newt's Shop:** should a stand show exactly what it sells, or only whose item it is?
3. **Artifact codes:** as items, or on the tablets?
4. **Feats:** are there any you'd drop? The elite aspect and the fast boss kill are the least reliable.
5. **Radio Scanner:** should I make them more common, whatever else you pick?

## Sources

- **Wiki:** the pages for the environments, interactables, [Newt Altars](https://riskofrain2.wiki.gg/wiki/Newt_Altars),
  [Eclipse](https://riskofrain2.wiki.gg/wiki/Eclipse), [Simulacrum](https://riskofrain2.wiki.gg/wiki/Simulacrum),
  [Artifacts](https://riskofrain2.wiki.gg/wiki/Artifacts), [Wandering CHEF](https://riskofrain2.wiki.gg/wiki/Wandering_CHEF)
  and others, in my own words.
- **Counts:** `data/dump/game_dump.json` and catalog `m14-12`; room from [pool counts](pool-counts.md).
- **Game code to hook, for whoever builds it:**

| Idea | Where |
|---|---|
| Newt Altars | `PortalStatueBehavior.GrantPortalEntry` (type `Shop`); unlockables `NewtStatue.<scene>.<n>` |
| Survivor milestones | `TeleporterInteraction.onTeleporterChargedGlobal`, as Stage Complete does |
| Endings | `RunOutcomeTracker` (already stores the ending) |
| Feats | `RoR2.Karma` triggers, `Util.KarmaEventTrigger`, `KarmaManager.OnKarmaTriggerFlipped`; `HoldoutZoneController.onCharged` (pillars); `GeodeSecretMissionController` |
| Trials and Compulsions | `BaseQuest.EndQuest(bool)` |
| The Wake | `WakeController.DropShamanRewards(sacrificesKilled)`: 0 Gold, 1 Silver, 2 Bronze |
| Meals | `CraftingController.OnResultConfirmed` |
| First pickups | `Inventory.onServerItemGiven`; equipment separately |
| Environment logs | `UnlockPickup.GrantPickup`, `RadiotowerTerminal.GrantUnlock` |
| Newt's Shop | `BlueprintTerminal`, `BazaarController.CommentOnUpgrade`, location scouting in MultiClient.Net |
| Artifact codes | `PortalDialerController.PerformActionServer`, `ArtifactFormulaDisplay.Start` |
| Boss and monster shuffle, Family Trap | `ClassicStageInfo.RebuildCards(forcedMonsterCategory)` |
| Umbra Trap | `DoppelgangerInvasionManager.PerformInvasion` |
| Evolution Trap | `MonsterTeamGainsItemsArtifactManager` (its item function is private) |
| Catastrophe Trap | `DLC4CatastropheProvider.SpawnLesserCatastrophesServer` |
| Lemurian Trap | `CompulsionQuestLemurianPolymorph` |
