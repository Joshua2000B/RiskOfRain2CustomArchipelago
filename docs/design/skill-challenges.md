# Design: default skill lock and shuffle (M9)

Status: **done** (playtested 2026-10-23). Reviewed twice; the decisions and the as-built notes
are at the end. Since M11 their logic is in `data/logic.txt`.

## The options

- **Default skill lock:** a survivor starts with only its default primary. Its default secondary,
  utility and special are items (`Skill: <survivor> - <skill>`).
- **Default skill shuffle:** each slot starts with a random skill of that slot; every other skill of
  the slot (the default included) is an item.
- **Both:** one random primary to start; everything else is an item.
- Survivors with only one primary always start with it (marked N/A below).
- Skills that already have an unlock challenge (Phase Blast, Ballista, …) keep it.

### Special cases (decided 2026-10-22)

| Survivor | Rule |
|---|---|
| Captain | All four Supply Beacons start locked, including Healing and Shocking (normally free). Orbital Supply Beacon is always equipped but can't be used until at least one beacon is unlocked. Healing and Shocking get challenges; Resupply and Hacking keep theirs. |
| Acrid | The passive starts as Poison or Blight (random); the other is an item. Poison gets a challenge; Blight keeps its own. |
| Operator | Starts with one drone (Gunner Drone Mk 2 or Healing Drone Mk 2) in both drone slots; the others are items. Gunner and Healing Mk 2 get challenges; Transport Drone Mk 2 keeps its own. |
| Acolyte | Starts with a random one of N'kuhana's Grace / N'kuhana's Favor (the "Misc" passive); the other is an item. Both get challenges. |
| MUL-T | The second primary always follows the default; both slots can only hold primaries you have. Retool (default special) is an item, so switching needs it, and the two primaries can only differ once a second primary is unlocked. Auto-Nailgun and Rebar Puncher are both free primaries, so both get challenges. |
| Everyone else | Passives are left alone. |

## Rules for the challenges

- Played **as that survivor**, but they never need the skill itself (you may not have it yet):
  the skill is the theme. Where a challenge needs something else (an item, an interactable, a
  monster, a passive), logic requires it; noted per challenge.
- Kills by your minions count as yours unless a challenge says otherwise.

## Proposals

P = primary, S = secondary, U = utility, R = special, X = passive / extra slot.

### Commando
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Double Tap | N/A | Only primary; always unlocked. | |
| S | Phase Round | Line Them Up | Kill 4 enemies within half a second. | Only kill burst left in the list. |
| U | Tactical Dive | Hit the Deck | Take fall damage that drops you to 1 health, then survive 5 more seconds. | Feasible: fall damage can't kill, it stops at 1 health. Needs a big enough fall for your health. |
| R | Suppressive Fire | Suppression | Have 3 different debuffs on one enemy at the same time. | Needs debuff items (Tri-Tip Dagger, Ignition Tank, …). |

### Huntress
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Strafe | Eagle Eye | Kill 3 different types of enemies within 1 second. | |
| S | Laser Glaive | Ricochet | Kill 10 enemies with critical hits within 10 seconds. | Your original (5 kills in 1 second) was the same as Commando's Line Them Up. |
| U | Blink | Can't Touch This | After looping, go 2 minutes without taking damage. | |
| R | Arrow Rain | Downpour | Kill 25 flying enemies in a single run. | |

### Bandit
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Burst | Buckshot | Kill an enemy with an exploding pot or fuel cell. | Verify in game: the kill has to be credited to the explosion (the pot's or cell's body). Logic needs a stage that has them (Abandoned Aqueduct's pots). |
| S | Serrated Dagger | Hemorrhage | Kill 15 enemies with damage over time in a single run. | |
| U | Smoke Bomb | Backstabber | Kill 20 enemies from behind in a single run. | Your original (teleporter event without damage) is the base game's "Flawless". Bandit's backstabs always crit, so it fits. |
| R | Lights Out | High Roller | Succeed at a Shrine of Chance 3 times in a row. | Your original (10 bosses in a run) is close to the base game's "Blockade Breaker" (15). A gambler's mirror of "Is This Bugged?". Needs the Shrine of Chance. |

### MUL-T
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Auto-Nailgun | Nail Storm | Reach +300% attack speed. | The base game's "Rapidfire" is +200%, so +300% keeps it distinct. |
| P | Rebar Puncher | Pinned | Defeat 10 Brass Contraptions in a single run. | Logic: Brass Contraption's spawns. |
| S | Blast Canister | Demolition | Kill a teleporter boss within 5 seconds of using your equipment. | Your original (kill a boss *with* an equipment) can't be told apart reliably: most equipment damage isn't marked as equipment. |
| U | Transport Mode | Freight Train | Hold 5 Rose Bucklers at once. | |
| R | Retool | Toolbox | Activate 4 different equipment in a single run. | Replaced Multitool after the playtest (two equipment needs Retool itself or a DLC3 item). Logic: an Equipment Barrel or Multishop Terminal (Equipment). |

### Engineer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Bouncing Grenades | If You Want Something Done... | Complete a stage without placing a turret. | |
| S | Pressure Mines | Minefield | Complete a teleporter event without moving (staying within 2 m of where it started). | |
| U | Bubble Shield | Fortress | Finish a teleporter event with 4 or more allies alive inside the zone. | Your original (buy 3 Gunner Turrets in a run) is close to the base game's "Automation Activation" (6 turrets). |
| R | TR12 Gauss Auto-Turret | Overwatch | Have your allies kill 100 enemies in a single run. | |

### Artificer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Flame Bolt | Kindling | Have 5 stacks of burn on one enemy. | |
| S | Charged Nano-Bomb | Overcharged | Have shields worth at least 50% of your total health. | |
| U | Snapfreeze | Cold Snap | Fully charge the teleporter without killing a single enemy. | Counts once the charge reaches 99%+ (the boss still has to die to leave). |
| R | Flamethrower | Firestorm | Have 3 enemies die to fire damage within 1 second of each other. | |

### Mercenary
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Laser Sword | N/A | Only primary; always unlocked. | |
| S | Whirlwind | Updraft | Kill 15 enemies while airborne in a single run. | Similar in spirit to Artificer's "Orbital Bombardment" (15 kills in one airtime), but over a whole run. Fine to keep. |
| U | Blinding Assault | Dash Strike | While sprinting and without stopping, kill 5 enemies within 5 seconds. | |
| R | Eviscerate | Execution | Kill 3 elite enemies within 5 seconds. | |

### REX
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | DIRECTIVE: Inject | N/A | Only primary; always unlocked. | |
| S | Seed Barrage | Med Team | Control 3 Healing Drones at once. | Needs the Healing Drone. |
| U | DIRECTIVE: Disperse | Recurse | Repair the Broken Robot with a Fuel Array. | Kept on purpose: like the base game's "Power Plant", but as REX (self-damage makes the fuel run risky, and REX reviving REX is funny). Logic: same as Power Plant (its location is still marked verify; the M11 logic pass settles it). |
| R | Tangling Growth | Photosynthesis | Heal 20,000 health in a single run. | |

### Loader
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Knuckleboom | N/A | Only primary; always unlocked. | |
| S | Grapple Fist | Boxing Match | Kill a Parent in a single hit. | Needs a lot of damage; late-game. Logic: Parent's spawns. |
| U | Charged Gauntlet | Iron Will | Have barrier equal to your full health. | Loader's passive gives barrier on hit; Topaz Brooch and Aegis help. |
| R | M551 Pylon | Short Circuit | Kill 10 Overloading elites in a single run. | |

### Acrid
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Vicious Wounds | N/A | Only primary; always unlocked. | |
| X | Poison (passive) | Toxic Waste | Kill 5 Malachite elites in a single run. | Doesn't need Poison itself (the first idea, 15 enemies poisoned at once, did). Malachite elites appear after looping, so logic needs the loop. |
| S | Neurotoxin | Plague Bearer | Bring a boss to 1 health using only poison. | Feasible but tracked per boss: any non-poison damage to it disqualifies that boss. Needs the Poison passive. |
| U | Caustic Leap | Famine | Inflict Blight 500 total times. | Needs the Blight passive. Like the base game's "Pandemic" (Poison 1000 times), but for Blight. |
| R | Epidemic | Patient Zero | Kill a boss with damage over time (the killing blow). | |

### Captain
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Vulcan Shotgun | N/A | Only primary; always unlocked. | |
| S | Power Tazer | Shock Therapy | Kill 10 stunned or shocked monsters in a single run. | |
| U | Orbital Probe | Strategic Strike | Kill a teleporter boss from at least 50 m away. | |
| R | Orbital Supply Beacon | N/A | Always equipped (beacons are the items). | |
| X | Beacon: Healing | Medic! | Go from below 10% health to full health within 5 seconds. | |
| X | Beacon: Shocking | Hold the Fort | Finish a teleporter event without leaving the teleporter zone. | Replaced Lockdown after the playtest (too hard without the beacon). The Shocking beacon helps but isn't needed. |

### Railgunner
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | XQR Smart Round System | N/A | Only primary; always unlocked. | |
| S | M99 Sniper | Long Shot | Kill 10 enemies from at least 80 m away in a single run. | |
| U | Concussion Device | High Ground | Kill 20 enemies from at least 20 m above them in a single run. | |
| R | Supercharge | Highly Trained | Finish off any phase of a final boss with a weak-point hit. | Weak points are only hit through Railgunner's scope, so this needs a sniper secondary (M99 or HH44): logic requires one. "Default" read as "defeat". |

### Void Fiend
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Drown | N/A | Only primary; always unlocked. | |
| S | Flood | Payback | Defeat the Voidling. | |
| U | Trespass | No Pain No Gain | Win a run without picking up any healing items. | Needs a list of healing items (Medkit, Monster Tooth, Bustling Fungus, Leeching Seed, Harvester's Scythe, Rejuvenation Rack, ...). Related to the base game's "Naturopath", but stricter. |
| R | Suppress | Corrupted | Hold 10 void items at once. | |

### Seeker
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Spirit Punch | N/A | Only primary; always unlocked. | |
| S | Unseen Hand | Detachment | Complete three stages in a row without picking up any items. | |
| U | Sojourn | Enlightenment | Die and come back 5 times in a single run. | Needs extra lives (Dio's Best Friend, Shrine of Shaping). |
| R | Meditate | The Mission | Activate 4 different Newt Altars in a single run. | Near the base game's "Newtist" (8 unique altars over all runs); fine as a single-run version. Needs Newt Altars. |

### False Son
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Club of the Forsaken | N/A | Only primary; always unlocked. | |
| S | Lunar Spikes | Apostate | Cleanse 5 Lunar items at a Cleansing Pool in a single run. | Needs the Cleansing Pool and Lunar items. |
| U | Step of the Brothers | Gilded | Hold 2 Halcyon Seeds. | Two Aurelionite kills: a long run. |
| R | Laser of the Father | Familiar | Defeat the False Son. | |

### CHEF
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Dice | N/A | Only primary; always unlocked. | |
| S | Sear | Well Done | Kill a boss while it's burning. | |
| U | Roll | Dinner Rush | Kill 50 enemies during a single teleporter event. | |
| R | Glaze | Full Course | Defeat 3 bosses in a single stage. | Shrine of the Mountain makes it likely. |

### Operator
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | H3-11 OCR Custom | N/A | Only primary; always unlocked. | |
| S | ADMIN-OVERRIDE | Drone Strike | Recruit a legendary drone (Bombardment Drone, Freeze Drone or TC-280 Prototype). | With interactable shuffle, needs one of those drones. |
| U | Ascent Protocol | Need a Lift? | Have three enemies lifted at the same time by Transport Drones. | Verify in game that a lifted enemy can be detected. Needs the Transport Drone. |
| R | Ejection Core | Core Fusion | Combine a drone to Tier 3 | Needs the Drone Combiner. |
| X | Gunner Drone Mk 2 | Firing Line | Have your allies land the killing blow on 3 bosses in a single run. | |
| X | Healing Drone Mk 2 | Patched Up | Repair 3 Healing Drones in a single run. | Needs the Healing Drone. |

### Drifter
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Blunt Force | N/A | Only primary; always unlocked. | |
| S | Cleanup | Tidy Up | Open 6 different kinds of chests in a single run. | Changed from "all chest variants": with the DLCs there are over a dozen, several rare. |
| U | Repossess | Repo Man | Hold 50 items at once. | |
| R | Salvage | Scrap Value | Hold a scrap of each tier at once (white, green, red, yellow). | Needs the Scrapper. |

### Acolyte
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Blade Slice | N/A | Only primary; always unlocked. | |
| X | N'kuhana's Grace | Unbroken | Go 5 minutes without dropping below 50% health. | |
| X | N'kuhana's Favor | Hallowed | Complete a trial in the Winnowings. | Needs the Winnowings (and the Ritual Gong with interactable shuffle). |
| S | Bola Throw | Bring Me Their Souls | Kill 30 Wisps in a single run. | Lesser Wisps (Greater Wisps too?). |
| U | Blade Sling | Soul Collector | Kill 10 different types of monsters in a single stage. | |
| R | Sacrifice | Devotion | Kill 20 enemies while below 25% health in a single run. | |

### Enforcer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Trenchbroom | Point Blank | Kill 30 enemies within 5 m in a single run. | |
| S | Steel Protection | Hold the Line | Finish a stage without taking damage. | |
| U | Shield Tackle | Tank | Take 2,000 damage during a single teleporter event and survive it. | |
| R | Rally Point | Last Stand | Kill a teleporter boss while below 10% health. | Named it from your table's blank. |

## Trackers this needs

Existing (M4): `run_kills`, `kill_burst`, `fast_boss`, `run_interactions`, `drones_at_once`.

New, grouped:
- **Kill filters:** per stage / per run / during a teleporter event; distance (min, and height
  above); victim flying, airborne (knocked up), burning, poisoned, stunned or shocked, Overloading
  elite, behind you (backstab); critical hit; damage over time; fire damage; weak-point hit; one hit
  from full health; boss; your allies only; while you're sprinting or below some health; specific
  monster (Brass Contraption, Wisp, Parent); different monster types.
- **States held:** attack speed, shields share, barrier share, items held (all, of a kind, of a
  tier, scrap per tier, void items), two equipment one Lunar, drones of a kind, debuffs on one
  enemy, burn stacks on one enemy, enemies poisoned/stunned at once, allies alive in the zone.
- **Events:** stage completed without placing a turret / without picking up items (3 stages) /
  without damage; teleporter event without moving / without killing / taking N damage; fall
  damage to 1 health then survive; time without damage after looping; from below 10% to full health
  quickly; Shrine of Chance successes in a row; Newt Altars activated; chest kinds opened; Lunar items
  cleansed; Drone Combiner uses; Healing Drones repaired; revives; Blight applications (lifetime);
  boss brought to 1 health by poison only; trial completed; run won without healing items; legendary
  drone recruited; enemies lifted by Transport Drones; boss killed within N seconds of using
  equipment; 3 bosses in a stage; Voidling and False Son defeated; 2 Halcyon Seeds held; healing total.

That's a lot of small trackers, but each is a few lines in the existing custom-challenge code.

## Decisions (2026-10-22)

- Acolyte's "Misc" slot is the passive (N'kuhana's Grace / Favor).
- Legendary drones: Bombardment Drone, Freeze Drone, TC-280 Prototype.
- The suggested replacements are taken (Huntress Ricochet, Bandit Backstabber and High Roller,
  MUL-T Demolition and Multitool, Engineer Fortress), except REX's Recurse, which stays as the user
  wrote it.
- Cold Snap: fully charged (99%) without a kill.
- Acrid's Poison and Captain's Shocking challenges were changed so they don't need the very thing
  they unlock (Toxic Waste; Lockdown without the Shocking beacon).

## As built (2026-10-22)

**Generation (apworld).** Options `default_skill_lock` and `default_skill_shuffle`. Every skill
that is free in the base game is an item (87 in all, `Skill: <survivor> - <skill>`) with its
challenge (category `default_skills`, included whenever either option is on). Starting skills:

| Slot | Lock only | Shuffle only | Both |
|---|---|---|---|
| Primary | the default | a random primary | a random primary |
| Secondary, utility, special | none | a random skill | none |
| Acrid / Acolyte passive | the free one (Poison; Grace or Favor) | random | random |
| MUL-T's two primaries | Auto-Nailgun in both | two different random primaries | one random primary |
| Operator's two drones | none | two different random drones | none |
| Captain's two beacons | none | two different random beacons | none |

The first loadout puts two-slot groups on their two starting skills (slot data
`default_skill_starts`). All survivor challenges are named like the game's own:
"Commando: Line Them Up".

A random start that is an unlockable skill (Blight, Phase Blast, ...) is given as that skill's
unlock item. Single-primary survivors always get their primary. Challenges that need another
skill (Plague Bearer needs Poison; Highly Trained needs M99 Sniper or HH44 Marksman) or an
interactable (Drone Strike needs one legendary drone) have that in logic.

**Client.** Free skill variants get a stand-in unlockable that only exists in memory (never in the
game's unlockable catalog or any profile), so the loadout screen shows them locked with "Received
from Archipelago". Every other profile sees them unlocked. Loadouts move to the first unlocked
skill of each slot; a slot with nothing unlocked keeps a locked skill, which in a run is replaced
by Captain's "lost connection" skill so it can't be used. Captain's Orbital Supply Beacon is
disabled the same way until a beacon is unlocked. Receiving a skill mid-run enables it at once;
switching to it in the loadout works from the next run.

**Tracker interpretations** worth checking in the playtest:

- *Plague Bearer*: a poison tick that leaves a boss at 1 health (poison can't kill).
- *Hallowed*: leaving a Winnowing through its exit counts as completing its trial (tagged `verify`).
- *Minefield*: moving more than 2 m sideways during the teleporter event fails it (jumping is fine).
- *Cold Snap*: the charge reaches 99% with no kill by you or your allies.
- *Famine*: Blight applications are a lifetime total (kept in the progress file).
- *Need a Lift?*: enemies riding a player-team drone's seat at the same time (tagged `verify`).
- *Shock Therapy* counts stunned or shocked kills.
- *High Roller*: three successful Shrine of Chance purchases in a row, across shrines (a shrine
  pays out at most twice).
- *Highly Trained*: a weak-point hit (Railgunner's scoped crits included) that kills a final boss
  body, or leaves it at 5% health or less (some phases end without dying).
- *Hold the Fort*: you are in the zone for the whole teleporter event, from activation to full
  charge.
- *Firestorm*: burn DoT kills, and kills by hits that ignite.

**In logic since M11:** base-game skill challenges that need a default skill now require it in
`data/logic.txt`: Huntress's Finishing Touch (Laser Glaive), Bandit's Classic Man and B&E (Lights
Out), Acrid's Pandemic (Poison and a poisoning skill), Captain's Smushed (a beacon), CHEF's
Barbecued Bison (Glaze and Sear), Seeker's Clear Mind (Meditate), Railgunner's Trickshot
(Supercharge), False Son's Stare Them Down (Laser of the Father). Acolyte's Hit List was left
without a skill requirement in the review. Survivor wins need one skill of every slot (normal
logic difficulty).

## Playtest fixes (2026-10-23)

| Finding | Fix |
|---|---|
| Loadout screen flashed and lagged | A slot with nothing unlocked made the game reset it and announce a change on every check, which the screen answered by checking again. The game's own check now sees the stand-ins as unlocked; the mod does the moving. |
| Acrid started with Blight (lock only) | The passive starts with the free skill (Poison) unless the shuffle is on. |
| Operator should start with no drone (lock) | Drone slots are treated like the other locked slots; the drone of a locked slot isn't spawned and appears as soon as it is received. |
| Shuffle only: Captain, MUL-T, Operator got one or no skill for two slots | Two different random skills, and the first loadout uses both. |
| Challenge names | "Survivor: Challenge". |
| High Roller never counted | The game's flag means *failure*; the streak was reversed. |
| Short Circuit, Toxic Waste never counted | Elite buffs are looked up by content name (AffixBlue) as well as asset name. |
| Highly Trained never counted | Railgunner's weak points come from its own snipe event, not the damage type; any phase counts now. |
| Captain: console spam about SupplyDrop1Skill max stock | Beacon slots are no longer overridden (only the Orbital Supply Beacon is disabled). |
| MUL-T Multitool, Captain Lockdown | Replaced by Toolbox and Hold the Fort. |
| Short Circuit: 5 kills instead of 10 | Copied wrong from this doc; now 10. |
| Core Fusion: built the earlier version (3 Drone Combiner uses) | Now "Combine a drone to Tier 3", as agreed: a drone's tier is 1 + the times it was combined. |
| Retest: Short Circuit counted early | A death now counts once at most; each counted kill is logged ("Challenge progress: ..."). |
| Retest: Hold the Fort never counted | The zone grows from nothing when the event starts, so you were "outside" at once. Leaving only counts after the first 3 seconds. |
