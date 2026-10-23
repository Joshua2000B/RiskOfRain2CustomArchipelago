# Design: default skill lock and shuffle (M9)

Status: **proposals for review** (2026-10-21). Nothing here is built yet.

## The options

- **Default skill lock:** a survivor starts with only its default primary. Its default secondary,
  utility and special are items (`Skill: <survivor> - <skill>`).
- **Default skill shuffle:** each slot starts with a random skill of that slot; every other skill of
  the slot (the default included) is an item.
- **Both:** one random primary to start; everything else is an item.

Each newly shuffled skill gets a custom challenge (a location) so the pool stays balanced. With the
lock alone that's 60 challenges (secondary, utility, special); the shuffle adds the 20 primaries
(and MUL-T's second primary). Skills that already have an unlock challenge (Phase Blast, Ballista,
…) keep it.

## Rules for the challenges

- Played **as that survivor**, but they never need the skill itself (you may not have it yet):
  the skill is the theme, not the requirement.
- Built from a small set of trackers (below), so numbers are easy to tune.
- Kills by your minions count as yours unless a challenge says otherwise.

### Trackers they need

Existing (M4): `run_kills`, `kill_burst`, `fast_boss`, `run_interactions`. New:

| Tracker | Meaning |
|---|---|
| kill filters | `run_kills` gains filters: in one **stage** instead of one run; `min_distance` / `max_distance` (metres between you and the victim); `airborne` (you're in the air); `flying` (the victim flies); `low_health` (you're below 50% health); `dot` (killed by damage over time: burn, bleed, poison); `frozen` (victim frozen); `one_hit` (victim went from full health to dead in one hit); `minions_only` (only your allies' kills) |
| `no_damage_teleporter` | finish a teleporter event without taking damage |
| `skill_uses` | use a skill slot N times in one stage |
| `items_held` | hold N items at once |
| `healing` | heal N times your maximum health in one run |
| `fast_boss` | gains `low_health` (kill it while below 50% health) and `one_hit` |

## Proposals

P = primary, S = secondary, U = utility, R = special. Numbers are first guesses.

### Commando
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Double Tap | N/A | No alternate primaries - will always be unlocked |
| S | Phase Round | Line Them Up | Kill 4 enemies within half a second. |
| U | Tactical Dive | Hit the Deck | Take fall damage down to 1 health, then survive for 5 seconds after. |
| R | Suppressive Fire | Suppression | Apply 3 debufs to an enemy. |

### Huntress
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Strafe | Eagle Eye | Kill 3 different types of enemies within 1 second. |
| S | Laser Glaive | Ricochet | Kill 5 enemies within 1 second. |
| U | Blink | Can't Touch This | Any time after looping, go 2 minutes without taking damage. |
| R | Arrow Rain | Downpour | Kill 25 flying enemies in a single run. |

### Bandit
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Burst | Buckshot | Kill an enemy with an exploding pot or barrel. |
| S | Serrated Dagger | Hemorrhage | Kill 15 enemies with damage over time in a single run. |
| U | Smoke Bomb | Vanishing Act | Finish a teleporter event without taking damage. |
| R | Lights Out | Dead Man's Hand | Kill 10 boss monsters in a single run. |

### MUL-T
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Auto-Nailgun | Nail Storm | Achieve an attack speed of X (you can fill in the speed). |
| P (second) | Rebar Puncher | Pinned | Defeat 10 Brass Contraptions in a single run. |
| S | Blast Canister | Demolition | Kill a boss using an equipment. |
| U | Transport Mode | Freight Train | Hold 5 Rose Bucklers at once. |
| R | Retool | Multitool | Pick up 5 different equipment throughout a run. |

### Engineer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Bouncing Grenades | If You Want Something Done... | Complete a stage without placing a turret. |
| S | Pressure Mines | Minefield | Complete a teleporter event without moving. |
| U | Bubble Shield | Fortress | Purchase 3 Gunner Turrets in a single run. |
| R | TR12 Gauss Auto-Turret | Overwatch | Have your allies kill 100 enemies in a single run. |

### Artificer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Flame Bolt | Kindling | Have up to 5 stacks of burn. |
| S | Charged Nano-Bomb | Overcharged | Have 50% or more shields. |
| U | Snapfreeze | Cold Snap | Activate the teleporter on a stage without killing a single enemy. |
| R | Flamethrower | Firestorm | Have three enemies die to fire damage within a second of each other. |

### Mercenary
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Laser Sword | N/A | No alternate primaries - will always be unlocked |
| S | Whirlwind | Updraft | Kill 15 enemies while airborne in a single run. |
| U | Blinding Assault | Dash Strike | While sprinting and without stopping, kill 5 enemies within 5 seconds. |
| R | Eviscerate | Execution | Kill 3 elite enemies within 5 seconds. |

### REX
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | DIRECTIVE: Inject | N/A | No alternate primaries - will always be unlocked |
| S | Seed Barrage | Med Team | Control 3 healing drones at once. |
| U | DIRECTIVE: Disperse | Recurse | Repair the Broken Robot with a Fuel Array. |
| R | Tangling Growth | Photosynthesis | Heal 20000 health across a single run. |

### Loader
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Knuckleboom | N/A | No alternate primaries - will always be unlocked |
| S | Grapple Fist | Boxing Match | Kill a Parent in a single hit. |
| U | Charged Gauntlet |  |  |
| R | M551 Pylon |  |  |

### Acrid
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Vicious Wounds | N/A | No alternate primaries - will always be unlocked |
| S | Neurotoxin | Plague Bearer | Get a boss monster to 1 HP using only Poison and Posonous abilities |
| U | Caustic Leap | Famine | Inflict Blight 500 total times. |
| R | Epidemic |  |  |

### Captain
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Vulcan Shotgun | N/A | No alternate primaries - will always be unlocked |
| S | Power Tazer | Shock Therapy | Kill 10 stunned monsters in a single run. |
| U | Orbital Probe |  |  |
| R | Orbital Supply Beacon |  |  |

### Railgunner
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | XQR Smart Round System | N/A | No alternate primaries - will always be unlocked |
| S | M99 Sniper | Long Shot | Kill 10 enemies from at least 80 m away in a single run. |
| U | Concussion Device |  |  |
| R | Supercharge | Highly Trained | Default any phase of a final boss by hitting a weak point. |

### Void Fiend
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Drown | N/A | No alternate primaries - will always be unlocked |
| S | Flood | Payback | Defeat the Voidling. |
| U | Trespass | No Pain No Gain | Complete a run without picking up any healing items. |
| R | Suppress | Corrupted | Hold ten Void items at once. |

### Seeker
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Spirit Punch | N/A | No alternate primaries - will always be unlocked |
| S | Unseen Hand | Detachment | Complete three stages without picking up any items. |
| U | Sojourn | Enlightenment | Die and come back 5 times in a single run. |
| R | Meditate | The Mission | Activate 4 different Newt Altars in a single run. |

### False Son
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Club of the Forsaken | N/A | No alternate primaries - will always be unlocked |
| S | Lunar Spikes |  |  |
| U | Step of the Brothers | Gilded | Hold 2 Halcyon Seeds |
| R | Laser of the Father | Familiar | Defeat the False Son |

### CHEF
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Dice | N/A | No alternate primaries - will always be unlocked |
| S | Sear |  |  |
| U | Roll |  |  |
| R | Glaze |  |  |

### Operator
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | H3-11 OCR Custom | N/A | No alternate primaries - will always be unlocked |
| S | ADMIN-OVERRIDE | Drone Strike | Recruit a Legendary drone |
| U | Ascent Protocol | Need a Lift? | Have three enemies lifted at the same time by Transport drones. |
| R | Ejection Core |  |  |

### Drifter
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Blunt Force | N/A | No alternate primaries - will always be unlocked |
| S | Cleanup | Tidy Up | Open all chest variants in a single run. |
| U | Repossess | Repo Man | Hold 50 items at once. |
| R | Salvage | Scrap Value | Hold a scrap of each tier at once. |

### Acolyte
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Blade Slice | N/A | No alternate primaries - will always be unlocked |
| S | Bola Throw | Bring Me Their Souls | Kill 30 Wisps in a single run |
| U | Blade Sling |  |  |
| R | Sacrifice | Devotion | Kill 20 enemies while below 25% health in a single run. |

### Enforcer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Trenchbroom |  |  |
| S | Steel Protection | Hold the Line | Finish a stage without taking damage. |
| U | Shield Tackle |  |  |
| R | Rally Point |  | Kill a teleporter boss while below 10% health. |

## Open questions

1. **Passive slots** (Acrid's Poison, Railgunner's Magnetic Accelerator, Void Fiend's corruption,
   CHEF's Kiss, False Son's Lunar Tampering, Seeker's Inner Strength, Drifter's Trash to Treasure,
   Acolyte's Grace, Enforcer's Big Man): my suggestion is to leave them alone (most have only one
   option, and losing a passive changes a survivor more than losing a skill). Acrid's Blight already
   has its own unlock challenge.
2. **Free alternates** (MUL-T's Rebar Puncher in the second primary slot, Acolyte's N'kuhana's
   Favor passive): treat them like defaults (items with a challenge each, as proposed for Rebar
   Puncher)?
3. **MUL-T's two primary slots:** with the lock, should MUL-T keep both default primaries (he
   swaps between them with Retool)? My suggestion: yes.
4. Several challenges repeat a pattern across survivors (kill bursts, distance kills, no-damage
   teleporters). Fine as a starting point, or should every survivor's set be distinct?
