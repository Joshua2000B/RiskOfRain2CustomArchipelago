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
| P | Double Tap | Trigger Discipline | Kill 50 enemies in a single stage. |
| S | Phase Round | Line Them Up | Kill 4 enemies within half a second. |
| U | Tactical Dive | Hit the Deck | Use your utility 25 times in a single stage. |
| R | Suppressive Fire | Suppression | Kill a teleporter boss within 15 seconds of it appearing. |

### Huntress
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Strafe | Eagle Eye | Kill 20 enemies from at least 40 m away in a single run. |
| S | Laser Glaive | Ricochet | Kill 5 enemies within 1 second. |
| U | Blink | Now You See Me | Use your utility 15 times in a single stage. |
| R | Arrow Rain | Downpour | Kill 25 flying enemies in a single run. |

### Bandit
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Burst | Buckshot | Kill 5 enemies within 2 seconds. |
| S | Serrated Dagger | Hemorrhage | Kill 15 enemies with damage over time in a single run. |
| U | Smoke Bomb | Vanishing Act | Finish a teleporter event without taking damage. |
| R | Lights Out | Dead Man's Hand | Kill 5 bosses in a single run. |

### MUL-T
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Auto-Nailgun | Nail Storm | Kill 150 enemies in a single run. |
| P (second) | Rebar Puncher | Pinned | Kill 10 enemies from at least 50 m away in a single run. |
| S | Blast Canister | Demolition | Kill 8 enemies within 2 seconds. |
| U | Transport Mode | Freight Train | Use your utility 20 times in a single stage. |
| R | Retool | Multitool | Use your special 30 times in a single stage. |

### Engineer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Bouncing Grenades | Bank Shot | Kill 4 enemies within 1 second. |
| S | Pressure Mines | Minefield | Kill 20 enemies within 10 seconds. |
| U | Bubble Shield | Shields Up | Finish a teleporter event without taking damage. |
| R | TR12 Gauss Auto-Turret | Overwatch | Have your allies kill 100 enemies in a single run. |

### Artificer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Flame Bolt | Kindling | Kill 20 enemies with damage over time in a single run. |
| S | Charged Nano-Bomb | Overcharged | Kill 5 enemies within 1 second. |
| U | Snapfreeze | Cold Snap | Kill 10 frozen enemies in a single run. |
| R | Flamethrower | Firestorm | Kill a teleporter boss within 20 seconds of it appearing. |

### Mercenary
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Laser Sword | Blade Dancer | Kill 30 enemies within 5 m in a single stage. |
| S | Whirlwind | Updraft | Kill 15 enemies while airborne in a single run. |
| U | Blinding Assault | Dash Strike | Kill 5 enemies within 2 seconds. |
| R | Eviscerate | Execution | Kill 3 elite enemies within 5 seconds. |

### REX
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | DIRECTIVE: Inject | Photosynthesis | Heal 10 times your maximum health in a single run. |
| S | Seed Barrage | Barrage | Kill 15 enemies from at least 40 m away in a single run. |
| U | DIRECTIVE: Disperse | Push Back | Use your utility 30 times in a single stage. |
| R | Tangling Growth | Root and Branch | Kill 8 enemies within 2 seconds. |

### Loader
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Knuckleboom | Heavy Hitter | Kill 25 enemies with a single hit each in a single run. |
| S | Grapple Fist | Close the Gap | Kill 20 enemies while airborne in a single run. |
| U | Charged Gauntlet | Punch Through | Kill a teleporter boss within 15 seconds of it appearing. |
| R | M551 Pylon | Live Wire | Kill 6 enemies within 1 second. |

### Acrid
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Vicious Wounds | Feral | Kill 40 enemies within 5 m in a single run. |
| S | Neurotoxin | Toxic Spit | Kill 30 enemies with damage over time in a single run. |
| U | Caustic Leap | Pounce | Kill 15 enemies while airborne in a single run. |
| R | Epidemic | Plague Bearer | Kill 10 enemies within 3 seconds. |

### Captain
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Vulcan Shotgun | Point Blank | Kill 30 enemies within 5 m in a single run. |
| S | Power Tazer | Shock Therapy | Kill 3 elite enemies within 10 seconds. |
| U | Orbital Probe | Danger Close | Kill 5 enemies within 1 second. |
| R | Orbital Supply Beacon | Requisition | Hold 30 items at once. |

### Railgunner
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | XQR Smart Round System | Weak Point | Kill 50 enemies from at least 40 m away in a single run. |
| S | M99 Sniper | Long Shot | Kill 10 enemies from at least 80 m away in a single run. |
| U | Concussion Device | Up and Away | Kill 10 enemies while airborne in a single run. |
| R | Supercharge | Railgunned | Kill a teleporter boss with a single hit. |

### Void Fiend
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Drown | Undertow | Kill 100 enemies in a single run. |
| S | Flood | Breach | Kill 5 enemies within 1 second. |
| U | Trespass | Phase Walk | Finish a teleporter event without taking damage. |
| R | Suppress | Corruption | Kill 20 enemies while below 50% health in a single run. |

### Seeker
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Spirit Punch | Seven Gates | Kill 7 enemies within 7 seconds. |
| S | Unseen Hand | Distant Palm | Kill 15 enemies from at least 40 m away in a single run. |
| U | Sojourn | Pilgrim's Path | Use your utility 15 times in a single stage. |
| R | Meditate | Enlightenment | Kill 3 bosses in a single run. |

### False Son
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Club of the Forsaken | Heavy Swing | Kill 20 enemies with a single hit each in a single run. |
| S | Lunar Spikes | Impale | Kill 10 enemies from at least 30 m away in a single run. |
| U | Step of the Brothers | Unyielding | Finish a teleporter event without taking damage. |
| R | Laser of the Father | Judgment | Kill 8 enemies within 2 seconds. |

### CHEF
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Dice | Prep Work | Kill 60 enemies in a single stage. |
| S | Sear | Well Done | Kill 25 enemies with damage over time in a single run. |
| U | Roll | Rolling Boil | Kill 6 enemies within 2 seconds. |
| R | Glaze | Glazed | Kill 3 elite enemies within 5 seconds. |

### Operator
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | H3-11 OCR Custom | Sharpshooter | Kill 20 enemies from at least 40 m away in a single run. |
| S | ADMIN-OVERRIDE | Override | Have your allies kill 50 enemies in a single run. |
| U | Ascent Protocol | High Ground | Kill 15 enemies while airborne in a single run. |
| R | Ejection Core | Core Dump | Kill 6 enemies within 1.5 seconds. |

### Drifter
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Blunt Force | Bonk | Kill 20 enemies with a single hit each in a single run. |
| S | Cleanup | Tidy Up | Open 15 chests in a single run. |
| U | Repossess | Repo Man | Hold 25 items at once. |
| R | Salvage | Scrap Value | Use Scrappers or 3D Printers 5 times in a single run. |

### Acolyte
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Blade Slice | Cutting Edge | Kill 40 enemies within 5 m in a single run. |
| S | Bola Throw | Snare | Kill 10 flying enemies in a single run. |
| U | Blade Sling | Ricochet Blade | Kill 5 enemies within 1 second. |
| R | Sacrifice | Offering | Kill 20 enemies while below 50% health in a single run. |

### Enforcer
| Slot | Default skill | Challenge | Task |
|---|---|---|---|
| P | Trenchbroom | Riot Gun | Kill 40 enemies within 8 m in a single run. |
| S | Steel Protection | Hold the Line | Finish a teleporter event without taking damage. |
| U | Shield Tackle | Bulldoze | Kill 6 enemies within 2 seconds. |
| R | Rally Point | Last Stand | Kill a teleporter boss while below 50% health. |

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
