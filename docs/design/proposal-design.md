# Design: the proposals you picked

Status: **approved on 2026-12-24, being built** (progress in the [build order](#build-order)). It follows your
answers to the [proposals](proposals.md), and has your [notes on this design](#your-notes-on-the-design) worked in.

I checked everything against the decompiled game code (1.5.1) and the game's own files. Assumptions I made for
you are marked **Assumed**; tell me if one is wrong.

## Your notes on the design

| Note | Now |
|---|---|
| Winnowings: unlocked together, one visit check each | [Step 2](#winnowing-visits) |
| Every code has its own logic; Abandoned Aqueduct's is the same as Death Do Us Part | [Step 4](#logic). The rest is simple for now, until your test with a character that has nothing |
| Codes only show in the tracker once you have really seen them | [Step 4](#two-extras) |
| Boss shuffle: the mod doesn't raise the price | [Step 5](#bosses-that-cost-too-much). You were right about the game: it asks for difficulty, not for the stage |
| Winnowing stands cost 2 Hexes, 6 in all | [Step 6](#step-6-newt-shop) |
| REX and Captain stay in Death Do Us Part | [Step 1](#kjaro-and-runald) |
| Scorched Acres stays out of the codes | [Step 4](#the-tablets) |

## Your "only if" points

| Your condition | Answer |
|---|---|
| Artifact codes: only if the tablets can really be randomized | **Yes.** Each tablet is nine separate symbols that the game fills in when the stage loads, so the mod can show any code. Broken tablets work too. |
| Monster shuffle: every monster can still be found | **Yes.** Environments swap lists one to one, so no list is lost. I tested the logic on 60 random seeds: no monster became unfindable. |
| Monster shuffle: minions are covered | **Yes.** They follow the monster that brings them. |
| Newt Shop: needs testing first | **It works.** The unfinished stand the game still ships looks right at 60% of its size, and buying was tested in game with all three prices. |

## New checks at a glance

Counts are base game / all DLCs, with Split Variants off.

| Feature | Checks | Option |
|---|---:|---|
| Endings | 3 / 7 | None: one per ending in Accepted Endings |
| Stage Complete: Void Fields, Void Locus, Winnowings | 1 / 5 | The existing Stage Complete Checks |
| Winnowing visits, three instead of one | 0 / 2 | The existing Visit Checks, off by default |
| Newt Altar per environment | 11 / 24 | New, off by default |
| Artifact codes | 13 / 15 | New, off by default |
| Newt Shop | 3 / 9 | New, off by default |
| Boss and monster shuffle | 0 | New, off by default |
| Radio Scanner removed | −1 | Only affects Interactable Shuffle, and its item goes too |

In a default seed, filler and trap slots go from 46 to 50 (base game) and from 100 to 112 (all DLCs). With
the three new check options on as well, they go to 77 and 160.

## Build order

Each step is its own commit, with its own tests.

1. **Corrections:** Stone Golem, Scavenger, Radio Scanner, Wandering CHEF. *Done.*
2. **Small checks:** endings, the new Stage Completes, Winnowing visits, Newt Altars. *Done.*
3. **Traps:** Umbra, Evolution, Lemurian. *Done.*
4. **Artifact codes.** *Done.*
5. **Boss and monster shuffle.** *Done.*
6. **Newt Shop**, last, as you asked. *Done.*

---

## Step 1: Corrections

### Stone Golem and Halcyonite

- **Halcyonite** already counts the Halcyon Shrine.
- **Stone Golem** didn't. The shrine's waves are Stone Golems only, until the Halcyonite at the end, so "Use Halcyon
  Shrine" is now in its list. That covers the stages that have one and the shrine's own item.

### Scavenger on Lurid Basilica

You're right, and there is a bug as well: the Scavenger behind the six Ritual Sconces is a separate version of
the monster, and **the mod ignored it**. Beating it gave you nothing.

- It counts for "Defeat Scavenger", and Lurid Basilica is in logic before looping.
- This Scavenger **drops no sack**. "Open Scavenger's Sack" followed "Defeat Scavenger", so it now has its own
  list that leaves this one out.

### Radio Scanner

The check and the item are gone. Radio Scanners work as in the normal game, never locked. Their IDs stay
reserved, so no other check ever reuses them.

### Wandering CHEF

"Use Wandering CHEF" keeps its name and counts when you **craft any item**, not when you open the menu.

### Kjaro and Runald

I got this wrong in the proposals: it **already is a check**. Beating both gives the game's own challenge
"Death Do Us Part". Its logic already asks for Abandoned Aqueduct and one of these:

- Engineer with the stationary Gauss turrets (yours);
- REX with Proliferation;
- Captain with Beacon: Resupply.

There is nothing to add. REX and Captain stay in, as you confirmed.

## Step 2: Small checks

### Endings

One check for each ending in **Accepted Endings** whose DLC is on, with any survivor. They use the game's own names:
Escape (Mithrix), Obliteration, Fealty (Twisted Scavenger), Void, Rebirth, Decompile and Sacrifice.

### Stage Complete

| Check | Counts when | Needs |
|---|---|---|
| Stage Complete: Void Fields | All 9 Cell Vents are done | |
| Stage Complete: Void Locus | All 4 Deep Void Signals are done | SotV |
| Stage Complete: Winnowing of Mortality, Predation, Survival | You finish a trial there | HC |

The Winnowings are always three checks here, whatever Split Variants says.

### Winnowing visits

The same for Visit Checks: "Visit Winnowing of Mortality", "… of Predation" and "… of Survival" are three checks
even without Split Variants, and "Visit Winnowings" is gone. One item still unlocks all three. The game picks one
at random each time, but trials are short and can follow each other.

### Newt Altars

A new option, `newt_altar_checks`:

- **`single`** (default): "Use Newt Altar" as it is today, with Interactable Shuffle.
- **`per_environment`**: "Newt Altar: Distant Roost" and so on, *instead of* "Use Newt Altar". It works
  without Interactable Shuffle too.

With `per_environment`, altars cost 0 Lunar Coins. **Assumed:** with Interactable Shuffle on, you still need
the Newt Altar item first; only the price goes away.

Split Variants makes it 13 / 30.

## Step 3: Traps

| Trap | What happens | Details |
|---|---|---|
| **Umbra** | One dark copy of you attacks. | The game's own Vengeance function. The copy drops one item when it dies, as usual. |
| **Evolution** | Every monster gets one random item for the rest of the run. | Common, uncommon or legendary, in the same mix as the artifact. Several traps add up. Low weight, because it lasts. |
| **Lemurian** (HC) | You are a Lemurian for 22 seconds. | The same change the Shrine of Compulsion uses. |

Before the Lemurian Trap is finished I have to test that dying as a Lemurian works normally, and that DeathLink,
skill locks and "Win as" still see your real survivor.

## Step 4: Artifact codes

### How it plays

1. A tablet in a stage shows a random code, fixed for the seed.
2. You enter it at the Compound Generator, in any run.
3. The check is sent. No portal opens, so you can enter the next code right away.

The original 19 codes keep working and still open Bulwark's Ambry. I decoded all of them from the game files, so
a new code can never match an old one.

### The tablets

| Where | Tablets | Checks |
|---|---|---:|
| Base game | Distant Roost, Titanic Plains, Wetland Aspect, Abandoned Aqueduct, Rallypoint Delta, Abyssal Depths, Sky Meadow, Verdant Falls, Bazaar Between Time, A Moment Fractured, Gilded Coast, Bulwark's Ambry | 12 |
| Base game, one broken tablet in two places | Siren's Call (left half) and Void Fields (right half) | 1 |
| Alloyed Collective | Iron Alluvium | 1 |
| Seekers of the Storm | Helminth Hatchery | 1 |

- **Broken tablets:** both halves store the full code, so the mod gives them the same one. Abandoned Aqueduct
  has both halves in the same stage. The other pair needs a visit to both environments.
- **Only one version of some stages has a tablet.** Distant Roost and Titanic Plains each have two layouts, and
  Verdant Falls has no tablet as Viscous Falls. You may need a second visit.
- **Left out:** the menu, logbook and Scavenger tablets, as you asked, and **Scorched Acres**. Its code is built
  from masks, crystals and planters, not from a tablet.

### Logic

The tablet's environment, plus Sky Meadow **or** Helminth Hatchery (both have a generator). On top of that:

- **Abandoned Aqueduct** needs what Death Do Us Part needs, because its tablet is behind the same gate;
- **Siren's Call and Void Fields** share one code, which needs both.

Every code has its own entry in `data/logic.txt`, so what you find on each stage can go in there one by one.

### Two extras

- **The old code comes back.** Once a tablet's check is done, it shows its original code again, so artifact
  hunting without the wiki stays possible.
- **The TAB tracker remembers** the codes you have seen, so you don't need to write them down. A code only counts as
  seen when you stand close, look at the tablet and nothing is in the way. The broken pair shows up half by half.

## Step 5: Boss and monster shuffle

A new option, `monster_shuffle`:

- **`off`** (default)
- **`bosses`**: each environment gets another environment's teleporter bosses.
- **`all`**: the same, and each environment also gets another one's normal monsters. The two are shuffled
  separately, so a stage's bosses and monsters usually come from different places.

The result is fixed for the seed, and the TAB tracker's logic follows it.

### What moves and what doesn't

- **Moves:** the 25 normal environments, each as a whole list.
- **Stays:** hidden realms and final stages, such as Void Fields, Commencement, Gilded Coast, Bulwark's Ambry, the
  Winnowings and Solutional Haunt.
- **Stays:** monsters from a fixed source, such as Halcyon Shrines, Access Nodes, Void Cradles and Void Seeds.
- **Scavengers** still show up everywhere after looping.

### Minions

Several minions listed environments by hand. They now point at their parent instead:

| Minion | Follows |
|---|---|
| Solus Mine | Solus Distributor |
| Severed Breaker, Probe, Scorcher | Solus Amalgamator |
| Lynxite Spire | Lynx Totem |
| Mushling | Shruum |
| Geep, Gip | Gup, then Geep (plus the places where they spawn on their own) |

Wisp Disciple, Flying Beetle, Solus Probe and Alpha Construct already work this way.

### Two challenges

- **REX: Dunked** only counts on Abandoned Aqueduct, so it needs a Clay Dunestrider there.
- **The Demons And The Crabs** needs Hermit Crabs on a map that they can fall off. **Assumed:** Titanic Plains,
  Tenebrous Quagmire, Distant Roost, Aphelian Sanctuary, Sundered Grove, Siren's Call, Sky Meadow and Scorched Acres.

When the shuffle sends the monster somewhere else, that check isn't in the seed.

### Bosses that cost too much

The game gives the teleporter a budget that grows with the difficulty: time, stages and Shrines of the Mountain.
When the chosen boss costs more, you get a **Horde of Many** instead. The mod leaves that alone, so an Overloading
Worm can't greet you at the first teleporter; keep going back and it shows up once the difficulty is high enough.

I checked how the game decides:

| Boss | Gated by |
|---|---|
| Overloading Worm | Only the price on Abyssal Depths, Helminth Hatchery, Sky Meadow, Bulwark's Ambry and Void Fields. After five stages on Conduit Canyon, Rallypoint Delta, Damp Caverns and Iron Alluvium |
| Grandparent | Only the price, everywhere (some of its places are loop-only versions of a stage) |
| Scavenger | After five stages everywhere, except on Sundered Grove. You were right about these |

So the logic for all three stays as it is, and no stage numbers are added. In the shuffle each boss keeps the stage
number that the game gave it.

### How I tested it

I put a quick version of the shuffle into a copy of the generator and ran 60 seeds with random options, with
bosses and monsters both shuffled:

- 46 seeds generated without errors.
- The other 14 had random options that the generator always refuses: 11 without any goal, 3 without a usable
  ending. The shuffle had nothing to do with it.
- In all 60, exactly as many monsters could be found as before.

That covers the logic only; swapping the lists in game comes with the real version.

## Step 6: Newt Shop

| Place | Stands | Price | Needs |
|---|---:|---|---|
| Bazaar Between Time | 3 | 5 Lunar Coins | |
| Computational Exchange | 3 | One key item | AC |
| Each Winnowing, on the final platform | 1 | 2 Hexes | HC |

- **Each stand is one check** and is empty once bought: 3 in the base game, 9 with all DLCs.
- **Each stand says what it sells**, for example "Hookshot for Player2". The mod has to ask the server for this,
  which is new, but the library we use supports it.
- **Key items** are the six that Wandering CHEF accepts to turn the Encrypted Cerebellum into the exposed one:
  Sentry Key, Prison Matrix, Orphaned Core, Empathy Cores, Rusted Key and Encrusted Key. A stand takes any one of
  them. The game has no such price yet, so the mod adds its own.
- **Hexes** already exist as a price in the game.
- **Logic:** the Bazaar; the Computational Exchange; or the Winnowings with a source of hexes. The Exchange rule
  assumes that you can find a key on the way, as our Neural Sanctum rule already does.

**In the Winnowings,** the final platform is identical in all three, with the Cauldron in the same spot. One
position on the other side of it works everywhere.

**Where they are** (easy to move, in `Interactables/NewtShop.cs`):
- Bazaar: a row on the left as you come in, before the lunar shop;
- Exchange: a row along the edge of Wandering CHEF's platform;
- Winnowings: beside the hand in the middle of the final platform.

---

## For whoever builds it

| Feature | Where |
|---|---|
| Stone Golem | `dccsShrineHalcyoniteActivationMonsterWave` holds only `cscGolem`; add `Use Halcyon Shrine` to the block |
| Sconce Scavenger | `ScavSanctum1Body`–`3Body`: move from `ignored_bodies` to `extra_kill_bodies` as `Scav` |
| Radio Scanner | `RadioScanner` in `logic_overrides.yaml`; keep its id in `data/id_registry.json` |
| Wandering CHEF | `CraftingController.OnConfirmServer`, `MealPrepController.BeginCookingServer` |
| Endings | `RunOutcomeTracker.RecordWin`; the `Ending:` logic blocks |
| Stage Completes | `ArenaMissionController.onBeatArena`; `VoidStageMissionController.OnBatteryActivated`; `QuestRunner.onQuestCompletedServer` in scenes `soul1`, `sad1`, `surv2` |
| Newt Altars | `PortalStatueBehavior.GrantPortalEntry` (type `Shop`); `PurchaseInteraction.cost` |
| Umbra Trap | `DoppelgangerInvasionManager.PerformInvasion` |
| Evolution Trap | An own item list, given in `SpawnCard.onSpawnedServerGlobal`; tables `dtMonsterTeamTier1Item`–`3Item`. Not the private `GrantMonsterTeamItem`, which shares the artifact's counter |
| Lemurian Trap | `CompulsionQuestLemurianPolymorph` (`PushBodyHandlingConfig`, `Respawn`) |
| Artifact codes | Prefix on `ArtifactFormulaDisplay.Start`, swapping `artifactCompoundDisplayInfos`; `PortalDialerController.PerformActionServer` returns false, so the dialer resets itself. Codes come from slot data |
| Monster shuffle | `ClassicStageInfo.SetMonsterDCCSP` before `Start`; `DCCSBlender.GetBlendedDCCS` for the `Champions` category alone |
| Monster shuffle, logic | Move the `place` entries of each kill block; the stage number is the entry's own `min_stage` field |
| Newt Shop | `BlueprintStation` prefab (`ror2-junk`), `CostTypeCatalog.modHelper` for the key price, `CostTypeIndex.Hex`, `ScoutLocationsAsync`; Winnowing platform: `PostTrialIsland`, `PageDieCauldron` at (−24.7, 2.9, −11.8) |
