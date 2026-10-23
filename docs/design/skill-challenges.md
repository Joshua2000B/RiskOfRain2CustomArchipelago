# Design: default skill lock and shuffle (M9)

Status: **second pass for review** (2026-10-22). Nothing here is built yet. Your edits from the
first review are kept; my additions are marked **new**, and suggested replacements are marked
**replace** with your original in the notes.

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
| Acolyte | Starts with a random one of N'kuhana's Grace / N'kuhana's Favor (the passive); the other is an item. Both get challenges. (Assumed "Misc" means this passive, see question 1.) |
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
| S | Laser Glaive | Ricochet (**replace**) | Kill 10 enemies with critical hits within 10 seconds. | Your original (5 kills in 1 second) was the same as Commando's Line Them Up. |
| U | Blink | Can't Touch This | After looping, go 2 minutes without taking damage. | |
| R | Arrow Rain | Downpour | Kill 25 flying enemies in a single run. | |

### Bandit
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Burst | Buckshot | Kill an enemy with an exploding pot or fuel cell. | Verify in game: the kill has to be credited to the explosion (the pot's or cell's body). Logic needs a stage that has them (Abandoned Aqueduct's pots). |
| S | Serrated Dagger | Hemorrhage | Kill 15 enemies with damage over time in a single run. | |
| U | Smoke Bomb | Backstabber (**replace**) | Kill 20 enemies from behind in a single run. | Your original (teleporter event without damage) is the base game's "Flawless". Bandit's backstabs always crit, so it fits. |
| R | Lights Out | High Roller (**replace**) | Succeed at a Shrine of Chance 3 times in a row. | Your original (10 bosses in a run) is close to the base game's "Blockade Breaker" (15). A gambler's mirror of "Is This Bugged?". Needs the Shrine of Chance. |

### MUL-T
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Auto-Nailgun | Nail Storm | Reach +300% attack speed. | The base game's "Rapidfire" is +200%, so +300% keeps it distinct. |
| P | Rebar Puncher | Pinned | Defeat 10 Brass Contraptions in a single run. | Logic: Brass Contraption's spawns. |
| S | Blast Canister | Demolition (**replace**) | Kill a teleporter boss within 5 seconds of using your equipment. | Your original (kill a boss *with* an equipment) can't be told apart reliably: most equipment damage isn't marked as equipment. |
| U | Transport Mode | Freight Train | Hold 5 Rose Bucklers at once. | |
| R | Retool | Multitool (**replace**) | Carry two equipment at once, one of them Lunar. | Your original (5 different equipment in a run) is close to the base game's "Experimenting". Only MUL-T has two equipment slots. Logic: a Lunar equipment source (Lunar Pod or the Bazaar). |

### Engineer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Bouncing Grenades | If You Want Something Done... | Complete a stage without placing a turret. | |
| S | Pressure Mines | Minefield | Complete a teleporter event without moving (staying within 2 m of where it started). | |
| U | Bubble Shield | Fortress (**replace**) | Finish a teleporter event with 4 or more allies alive inside the zone. | Your original (buy 3 Gunner Turrets in a run) is close to the base game's "Automation Activation" (6 turrets). |
| R | TR12 Gauss Auto-Turret | Overwatch | Have your allies kill 100 enemies in a single run. | |

### Artificer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Flame Bolt | Kindling | Have 5 stacks of burn on one enemy. | |
| S | Charged Nano-Bomb | Overcharged | Have shields worth at least 50% of your total health. | |
| U | Snapfreeze | Cold Snap | Fully charge the teleporter without killing a single enemy. | Changed "activate" to "fully charge": just starting it without kills would be easy. Say if you meant activate. |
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
| U | DIRECTIVE: Disperse | Uprooted (**replace**) | Kill 10 enemies while they're knocked into the air, in a single run. | Your original (repair the broken robot) is the base game's "Power Plant". Counts ground enemies killed while airborne (not flyers). |
| R | Tangling Growth | Photosynthesis | Heal 20,000 health in a single run. | |

### Loader
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Knuckleboom | N/A | Only primary; always unlocked. | |
| S | Grapple Fist | Boxing Match | Kill a Parent in a single hit. | Needs a lot of damage; late-game. Logic: Parent's spawns. |
| U | Charged Gauntlet | Iron Will (**new**) | Have barrier equal to your full health. | Loader's passive gives barrier on hit; Topaz Brooch and Aegis help. |
| R | M551 Pylon | Short Circuit (**new**) | Kill 5 Overloading elites in a single run. | |

### Acrid
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Vicious Wounds | N/A | Only primary; always unlocked. | |
| X | Poison (passive) | Toxicity (**new**) | Have 15 enemies poisoned at the same time. | |
| S | Neurotoxin | Plague Bearer | Bring a boss to 1 health using only poison. | Feasible but tracked per boss: any non-poison damage to it disqualifies that boss. Needs the Poison passive. |
| U | Caustic Leap | Famine | Inflict Blight 500 total times. | Needs the Blight passive. Like the base game's "Pandemic" (Poison 1000 times), but for Blight. |
| R | Epidemic | Patient Zero (**new**) | Kill a boss with damage over time (the killing blow). | |

### Captain
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Vulcan Shotgun | N/A | Only primary; always unlocked. | |
| S | Power Tazer | Shock Therapy | Kill 10 stunned or shocked monsters in a single run. | |
| U | Orbital Probe | Strategic Strike (**new**) | Kill a teleporter boss from at least 50 m away. | |
| R | Orbital Supply Beacon | N/A | Always equipped (beacons are the items). | |
| X | Beacon: Healing | Medic! (**new**) | Go from below 10% health to full health within 5 seconds. | |
| X | Beacon: Shocking | Lockdown (**new**) | Have 8 enemies stunned or shocked at the same time. | |

### Railgunner
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | XQR Smart Round System | N/A | Only primary; always unlocked. | |
| S | M99 Sniper | Long Shot | Kill 10 enemies from at least 80 m away in a single run. | |
| U | Concussion Device | High Ground (**new**) | Kill 20 enemies from at least 20 m above them in a single run. | |
| R | Supercharge | Highly Trained | Defeat any phase of a final boss with a weak-point hit. | Weak points are only hit through Railgunner's scope, so this needs a sniper secondary (M99 or HH44): logic requires one. "Default" read as "defeat". |

### Void Fiend
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Drown | N/A | Only primary; always unlocked. | |
| S | Flood | Payback | Defeat the Voidling. | |
| U | Trespass | No Pain No Gain | Win a run without picking up any healing items. | Needs a list of healing items (Medkit, Monster Tooth, Bustling Fungus, Leeching Seed, Harvester's Scythe, Rejuvenation Rack, …). Related to the base game's "Naturopath", but stricter. |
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
| S | Lunar Spikes | Apostate (**new**) | Cleanse 5 Lunar items at a Cleansing Pool in a single run. | Needs the Cleansing Pool and Lunar items. |
| U | Step of the Brothers | Gilded | Hold 2 Halcyon Seeds. | Two Aurelionite kills: a long run. |
| R | Laser of the Father | Familiar | Defeat the False Son. | |

### CHEF
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Dice | N/A | Only primary; always unlocked. | |
| S | Sear | Well Done (**new**) | Kill a boss while it's burning. | |
| U | Roll | Dinner Rush (**new**) | Kill 50 enemies during a single teleporter event. | |
| R | Glaze | Full Course (**new**) | Defeat 3 bosses in a single stage. | Shrine of the Mountain makes it likely. |

### Operator
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | H3-11 OCR Custom | N/A | Only primary; always unlocked. | |
| S | ADMIN-OVERRIDE | Drone Strike | Recruit a legendary drone. | Which drones count as legendary? I'd take the TC-280 Prototype and the other most expensive drones; to confirm in game data. |
| U | Ascent Protocol | Need a Lift? | Have three enemies lifted at the same time by Transport Drones. | Verify in game that a lifted enemy can be detected. Needs the Transport Drone. |
| R | Ejection Core | Core Fusion (**new**) | Use a Drone Combiner Station 3 times in a single run. | Needs the Drone Combiner. |
| X | Gunner Drone Mk 2 | Firing Line (**new**) | Have your allies land the killing blow on 3 bosses in a single run. | |
| X | Healing Drone Mk 2 | Patched Up (**new**) | Repair 3 Healing Drones in a single run. | Needs the Healing Drone. |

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
| X | N'kuhana's Grace | Unbroken (**new**) | Go 5 minutes without dropping below 50% health. | |
| X | N'kuhana's Favor | Hallowed (**new**) | Complete a trial in the Winnowings. | Needs the Winnowings (and the Ritual Gong with interactable shuffle). |
| S | Bola Throw | Bring Me Their Souls | Kill 30 Wisps in a single run. | Lesser Wisps (Greater Wisps too?). |
| U | Blade Sling | Soul Collector (**new**) | Kill 10 different types of monsters in a single stage. | |
| R | Sacrifice | Devotion | Kill 20 enemies while below 25% health in a single run. | |

### Enforcer
| Slot | Skill | Challenge | Task | Notes |
|---|---|---|---|---|
| P | Trenchbroom | Point Blank (**new**) | Kill 30 enemies within 5 m in a single run. | |
| S | Steel Protection | Hold the Line | Finish a stage without taking damage. | |
| U | Shield Tackle | Tank (**new**) | Take 2,000 damage during a single teleporter event and survive it. | |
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

## Open questions

1. **Acolyte's "Misc"**: is it the passive (N'kuhana's Grace / Favor), which I assumed, or the
   hidden transformation slot (Dark Summons, or Anima Echo, which already has an unlock challenge)?
2. **Operator's "legendary drone"**: which drones count?
3. The **replace** rows: keep my version or yours?
4. Artificer's **Cold Snap**: "fully charge" (my reading) or just "activate"?
