# Item randomization: which checks need items

Logic review for [item randomization](item-randomization.md) (M13), 2026-12-21. Every check that
could need an item is sorted into one of three groups, with the items or kinds of items it needs:

- **Definitely affected:** a check that can't be done without an item, either named or clearly
  implied ("reach +200% attack speed").
- **Likely affected:** a check that most likely needs some items, though it could perhaps be done
  without them.
- **Not affected:** a check that needs no particular item.

All 284 challenges are below: 25 definitely affected, 25 likely affected, 85 that only need a
strong build, and 149 not affected. The other checks (wins, kills, visits, interactable uses) come
after them.

**Starting pool covers it?** asks whether the default starting pool (at least 12 common, 8
uncommon, 3 legendary, 3 lunar, 2 hallowed, 1 hex, 1 page, 2 equipment and 1 lunar equipment)
always holds what the check needs. Where it does, the check needs no new logic. Where it doesn't,
logic has to ask for the items.

## Definitely affected

| Check | Category | Challenge | Needs | Starting pool covers it? |
|---|---|---|---|---|
| Order Up! | Survivor unlocks | Complete the Wok’s recipe in Reformed Altar. | Cautious Slug, Bison Steak, Infusion (the Wok's recipe) | no: `Unlock: Infusion` is already in its logic |
| Rapidfire | General | Reach +200% attack speed. | attack speed items: Soldier's Syringe, Predatory Instincts, Mocha, Warbanner, War Horn, Bolstering Lantern, ... | no |
| MUL-T: Nail Storm | Default skills | Reach +300% attack speed. | attack speed items (+300%), as for Rapidfire | no |
| Going Fast Recommended | General | Reach +300% movespeed (includes sprinting). | movement speed items: Paul's Goat Hoof, Energy Drink, Hunter's Harpoon, Red Whip, Mocha, Elusive Antlers, ... | no |
| Huntress: Ricochet | Default skills | Kill 10 enemies with critical hits within 10 seconds. | crit chance items: Lens-Maker's Glasses, Predatory Instincts, Harvester's Scythe, Ocular HUD (equipment), ... (survivors start at 1%) | no |
| Commando: Suppression | Default skills | Have 3 different debuffs on one enemy at the same time. | items that apply debuffs: Tri-Tip Dagger, Gasoline, Chronobauble, Stun Grenade, Death Mark, Needletick, Shattering Justice, Symbiotic Scorpion, ... (Commando's own skills apply none) | no |
| Artificer: Overcharged | Default skills | Have shields worth at least 50% of your total health. | shield items: Personal Shield Generator, Transcendence, Kinetic Dampener | no |
| Railgunner: Annihilator | Skills | As Railgunner, deal 1,000,000 damage in one shot. | damage items, crit damage above all: Laser Scope, Armor-Piercing Rounds, Crowbar, Shaped Glass, ... | no |
| Huntress: One Shot, One Kill | Skills | As Huntress, collect and carry 12 Crowbars at once. | Crowbar (12 at once, with a 3D Printer) | no: `Unlock: Crowbar` is already in its logic |
| MUL-T: Gotcha! | Skills | As MUL-T, land the killing blow on an Imp Overlord with the Preon Accumulator. | Preon Accumulator | no: already in its logic |
| MUL-T: Freight Train | Default skills | Hold 5 Rose Bucklers at once. | Rose Buckler (5 at once) | no |
| Experimenting | General | Pick up 5 different types of Equipment. | 5 different equipment | **no**: the pool starts with 2 |
| MUL-T: Toolbox | Default skills | Activate 4 different equipment in a single run. | 4 different equipment | **no**: the pool starts with 2 |
| MUL-T: Demolition | Default skills | Kill a teleporter boss within 5 seconds of using your equipment. | any equipment | yes (2 equipment) |
| REX: Invasive Growth | Skills | As REX, beat the game with at least 5 different Lunar items. | 5 different lunar items | **no**: the pool starts with 3 |
| Moon Worshipper | General | Carry 5 Lunar items in a single run. | lunar items (5 carried; copies count) | yes (3 lunar items) |
| False Son: Apostate | Default skills | Cleanse 5 Lunar items at a Cleansing Pool in a single run. | lunar items (5 cleansed; copies count) | yes |
| The Basics | General | Discover 10 unique white items. | 10 different common items | yes (12 commons) |
| Void Fiend: Corrupted | Default skills | Hold 10 void items at once. | void items (10 held) | yes (3 void pairs with Survivors of the Void) |
| False Son: Against All Odds | Skins | As False Son, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |
| Loader: Against All Odds | Skins | As Loader, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |
| Mercenary: Against All Odds | Skins | As Mercenary, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |
| Railgunner: Against All Odds | Skins | As Railgunner, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |
| MUL-T: Against All Odds | Skins | As MUL-T, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |
| Void Fiend: Against All Odds | Skins | As Void Fiend, complete a run while holding 10 Hexes. | hexes (10 held) | yes: duplicates count (user), and the pool starts with 1 hex |

Also definitely affected, outside the challenges:

| Check or place | Needs | Starting pool covers it? |
|---|---|---|
| **A Moment, Whole** (the environment, so everything in it: its visit, the Twisted Scavenger, its ending) | Beads of Fealty | no. Its logic is `Survivor: Mercenary` today, because the game unlocks Beads with Mercenary; with item randomization, Beads is its own item |
| Use Cleansing Pool | a lunar item to give | yes |
| Use Mili-Tech Printer | a legendary item to give | yes |
| Use 3D Printer, Use 3D Printer (Uncommon), Use Scrapper | an item of the tier (any for the scrapper) | yes |

## Likely affected

| Check | Category | Challenge | Needs |
|---|---|---|---|
| Macho | General | Deal 5000 damage in one shot. | damage items (5,000 in one hit): crit, Armor-Piercing Rounds, Crowbar, ...; a few survivors can do it on their own late in a run |
| Keyed Up | General | Defeat the Teleporter boss under 15 seconds. | damage items (teleporter boss in 15 seconds) |
| Engineer: 100% Calculated | Skills | As Engineer, defeat the teleporter boss in less than 5 seconds after it spawns. | damage items (teleporter boss in 5 seconds) |
| Clean Shot | Survivor unlocks | Defeat a teleporter boss within 10 seconds of it appearing. | damage items (teleporter boss in 10 seconds) |
| Artificer: Chunked! | Skills | As Artificer, fully defeat the teleporter boss in a one-second burst of damage. | damage items (teleporter boss in a 1-second burst) |
| Seeker: Scorched Earth | Skills | Deal 500,000% damage with one use of Sojourn's explosion. | damage items (500,000% damage in one Sojourn explosion) |
| Loader: Boxing Match | Default skills | Kill a Parent in a single hit. | damage items (a Parent in one hit) |
| Multikill! | General | Kill 15 enemies simultaneously. | area damage items: Gasoline, Will-o'-the-wisp, Ceremonial Dagger, Ukulele, ... |
| Artificer: Massacre | Skills | As Artificer, perform a multikill of 20 enemies. | area damage items (a 20-kill multikill), as for Multikill! |
| Mercenary: Flash of Blades | Skills | As Mercenary, use 20 abilities in 10 seconds. | cooldown items: Alien Head, Brainstalks, Backup Magazine, Hardlight Afterburner, Purity, Light Flux Pauldron (20 abilities in 10 seconds is hard on base cooldowns) |
| Mercenary: Demon of the Skies | Skills | As Mercenary, don't touch the ground for 30 seconds. | jump, flight or cooldown items: Hopoo Feather, Milky Chrysalis (equipment), Alien Head, ... |
| Artificer: Orbital Bombardment | Skills | As Artificer, kill 15 enemies before touching the ground. | jump or flight items help: Hopoo Feather, Milky Chrysalis (equipment) |
| Loader: Iron Will | Default skills | Have barrier equal to your full health. | barrier items: Topaz Brooch, Aegis, Eclipse Lite; attack speed helps Loader's own barrier |
| REX: Full of Life | Skills | As REX, heal for 1000 health at once. | max health and healing items (1,000 healed at once): Bison Steak, Infusion, Rejuvenation Rack, ... |
| REX: Photosynthesis | Default skills | Heal 20,000 health in a single run. | healing items help (20,000 healed in a run); REX's skills heal on their own |
| Captain: Medic! | Default skills | Go from below 10% health to full health within 5 seconds. | burst healing: Medkit, Power Elixir, Rejuvenation Rack; or Captain's healing beacon |
| Enforcer: Tank | Default skills | Take 2,000 damage during a single teleporter event and survive it. | health, armor and healing items (take 2,000 damage in one teleporter event and live) |
| Riot Shield | Survivor unlocks | Prevent 2,000 damage in a single run (blocked hits, armor and other damage reduction all count). | armor and damage reduction items: Repulsion Armor Plate, Tougher Times, Oddly-shaped Opal, Rose Buckler; or a survivor with base armor |
| CHEF: It's Getting Hot In Here! | Skills | As CHEF apply 20 stacks of Burn at once to the final boss. | burn and attack speed items: Ignition Tank, Gasoline, attack speed (20 burn stacks on the final boss) |
| Seeker: Enlightenment | Default skills | Die and come back 5 times in a single run. | Dio's Best Friend or Pluripotent Larva, besides the Shrine of Shaping and Seeker's own skills |
| Engineer: Better With Friends | Skills | As Engineer, recruit 12 minions at one time. | minion items: Squid Polyp, or Fuel Cell + The Back-up (already in its logic, with drones as the other way) |
| Engineer: Minefield | Default skills | Complete a teleporter event without moving. | as Better With Friends (its logic is the same) |
| Railgunner: Long Shot | Default skills | Kill 10 enemies from at least 80 m away in a single run. | Royal Capacitor (already in its logic, next to the sniper skills) |
| Artificer: One Giant Leap | Skills | As Artificer, reach the final boss on the moon without activating a pillar. | Eccentric Vase (already in its logic, next to Ion Surge); Milky Chrysalis could work too |
| Huntress: Piercing Wind | Skills | As Huntress, start and finish the third stage without falling below 100% health. | healing, shield or barrier items help (a whole stage without dropping below 100% health) |

Also likely affected: **Use Wandering CHEF**. Its recipes take specific items. Check whether every
recipe's ingredients can be locked, or whether some always stay free (boss items, scrap).

### Strong build (any items)

These need a run strong enough to win, loop or beat an endgame boss. They don't need any particular
item, only enough of them. Today their logic is `Can Win`, `Loop`, a final-boss kill or an ending,
all of which ask for chests, not items. Locked items don't break them, because every run starts
with at least 33 items. They're listed so they get a second look.

- **Mastery (Monsoon win):** 20 (Acolyte, Bandit, Captain, CHEF, Commando, Acrid, Drifter, Operator, Enforcer, Engineer, False Son, Huntress, Loader, Artificer, Mercenary, Railgunner, Seeker, MUL-T, REX, Void Fiend)
- **Memento Mori (Echo of Providence):** 6 (Acolyte, Bandit, Captain, Engineer, Artificer, REX)
- **Cleared Prime Meridian (False Son):** 13 (Bandit, Captain, Commando, Acrid, Engineer, Huntress, Loader, Artificer, Mercenary, Railgunner, MUL-T, REX, Void Fiend)
- **Accept and Decompile / Purge (Solus Heart):** 11 (Bandit, Captain, Commando, Acrid, Engineer, Huntress, Loader, Artificer, Mercenary, MUL-T, REX)
- **Dying to Meet You (Soulbound Threshold before the 4th teleporter):** 6 (CHEF, Commando, Acrid, Enforcer, Huntress, Seeker)
- **Others:** Bandit: B&E, ...To Be Left Alone, Captain: Smushed, Captain: Wanderlust, Commando: Retribution, Commando: Incorruptible, The Long Road, Washed Away, The Calm, Dragged Below, Acrid: Miracle, King of the Hill, False Son: Protein Heavy Diet, False Son: Family Bonding, Deicide, Blockade Breaker, Deja Vu?, Experienced Rebirth, The Lone Survivor, MUL-T: Seventh Day, Purified Freedom, CHEF: Full Course, Acrid: Toxic Waste, Drifter: Repo Man, False Son: Familiar, Huntress: Can't Touch This, Railgunner: Highly Trained, Void Fiend: Payback, Void Fiend: No Pain No Gain
- **Survivor wins:** every "Win as ..." check.

## Not affected

These need no particular item, or only items that are never locked. Boss items (Halcyon Seed for
Gilded and Family Bonding, scrap for Scrap Value), keys and elite aspects stay out of item
randomization.

- **General (29):** Elite Slayer, Advancement, Flawless, Learning Process, Automation Activation, Warm For Life, Glorious Battle, Cleanup Duty, Ascendant, Prismatically Aligned, Naturopath, I Love Dying!, "Is This Bugged?", Her Concepts, [REDACTED], Newtist, Death Do Us Part, Cut Down, Blackout, Slaughter, Bookworm, One with the Woods, Warmonger, Never Back Down, ...Maybe One More., The Demons And The Crabs, Mechanic, Funded!, Cosmic Explorer
- **Survivor unlocks (13):** Warrior, Pause., Verified, A Broken Ritual, Engineering Perfection, True Respite, Guidance Offline, Lost in Transit, Power Plant, Standard Issue, Marked Prey, Pilgrimage, Fleet Commander
- **Skills (40):** Commando: Godspeed, Huntress: Finishing Touch, Acolyte: Not Even Close, Acolyte: Bloodbath, Acolyte: Hit List, Bandit: Classic Man, Bandit: Sadist, CHEF: Barbecued Bison Recipe Complete, Captain: Worth Every Penny, Commando: Rolling Thunder, Acrid: Bad Medicine, Acrid: Easy Prey, Acrid: Pandemic, Drifter: Trash Compactor, Drifter: Leave No Trace, Drifter: In The Bag, Operator: Not So Different, Operator: That Just Happened, Operator: That All You Got?, Operator: Putting Together a Team, Enforcer: Safe and Sound, Enforcer: +PARRY, Enforcer: Burning Lead, Enforcer: Indomitable, Engineer: Mad Scientist, Engineer: Zero Sum, False Son: Stare Them Down, Huntress: Tomb Raider, Loader: Earthshatter, Loader: The Thunderdome, Loader: Swing By, Mercenary: Ethereal, Railgunner: Trickshot, Railgunner: Marksman, CHEF: You've Always Been Crazy, Seeker: Airborne Souls, Seeker: Clear Mind, MUL-T: Pest Control, REX: Dunked, REX: Bushwhacked
- **Default skills (48):** Acolyte: Unbroken, Acolyte: Hallowed, Acolyte: Bring Me Their Souls, Acolyte: Soul Collector, Acolyte: Devotion, Bandit: Buckshot, Bandit: Hemorrhage, Bandit: Backstabber, Bandit: High Roller, Captain: Shock Therapy, Captain: Strategic Strike, Captain: Hold the Fort, CHEF: Well Done, CHEF: Dinner Rush, Commando: Line Them Up, Commando: Hit the Deck, Acrid: Plague Bearer, Acrid: Famine, Acrid: Patient Zero, Drifter: Tidy Up, Drifter: Scrap Value, Operator: Drone Strike, Operator: Need a Lift?, Operator: Core Fusion, Operator: Firing Line, Operator: Patched Up, Enforcer: Point Blank, Enforcer: Hold the Line, Enforcer: Last Stand, Engineer: If You Want Something Done..., Engineer: Fortress, Engineer: Overwatch, False Son: Gilded, Huntress: Eagle Eye, Huntress: Downpour, Loader: Short Circuit, Artificer: Kindling, Artificer: Cold Snap, Artificer: Firestorm, Mercenary: Updraft, Mercenary: Dash Strike, Mercenary: Execution, Railgunner: High Ground, Seeker: Detachment, Seeker: The Mission, MUL-T: Pinned, REX: Med Team, REX: Recurse
- **Artifact trials (19):** Trial of Spite, Trial of Command, Trial of Delusion, Trial of Devotion, Trial of Honor, Trial of Enigma, Trial of Chaos, Trial of Glass, Trial of Dissonance, Trial of Evolution, Trial of Prestige, Trial of Metamorphosis, Trial of Sacrifice, Trial of Vengeance, Trial of Kin, Trial of Swarms, Trial of Death, Trial of Frailty, Trial of Soul
- **Kill checks** (monsters, bosses, elites): not affected. The exceptions are the final bosses
  (strong build) and anything only in A Moment, Whole (Beads of Fealty).
- **Visit checks:** not affected, except A Moment, Whole.
- **Interactable uses:** not affected, except those listed above. No tier is ever empty: the
  starting pool has at least one item of each kind.

## Logic changes (2026-12-21)

Decided with the user and done in `data/logic.txt` (catalog `m14-2`):

1. **Item groups:** a first pass, under Groups in `data/logic.txt`, for the user to review. Each
   group lists Archipelago items, so a void pair counts once.
   - **Kinds** (picked by hand from what each item does): Attack Speed, Movement Speed, Crit,
     Debuff, Shield, Barrier, Big Hit, Area Damage, Cooldown, Jump and Flight, Max Health, Burst
     Healing, Armor, Burn and Revive Items.
   - **Tiers:** Common, Uncommon, Legendary, Lunar and Equipment Unlocks.
   - **Game tags:** Healing, Damage and Utility Unlocks, from the commons, uncommons and legendaries
     the game tags that way.

   Without item randomization, every new item is free, so these groups only ask for the old unlock
   items (Unlock: Crowbar, ...) when nothing else in the group would do.
2. **Wins:** `Can Win` also needs these unlocked, at both logic levels:
   - 20 common, 15 uncommon and 5 legendary items;
   - 10 healing, 10 damage and 10 utility items (game tags).

   If the starting pool already has them, nothing more is needed. The base game has just enough
   (24 commons, 13 healing items). This only applies with item randomization (the new term
   `Without Item Randomization`); otherwise the old unlock items would start counting.
3. **Definitely affected:** each asks for its items:
   - Order Up!: Infusion, Cautious Slug and Bison Steak;
   - one of the kind for Rapidfire, Nail Storm, Going Fast Recommended, Ricochet, Overcharged and
     Annihilator; 3 debuff items for Suppression;
   - Rose Buckler for Freight Train;
   - counts: 5 equipment for Experimenting, 4 for Toolbox, 5 lunar items for Invasive Growth,
     10 commons for The Basics.

   The rest are always covered by the starting pool, since every kind starts with at least one.
   Duplicates of a hex count for Against All Odds (user).
4. **Likely affected:** the normal level asks for one item of the kind from the table above. The
   **hard** level asks for none (`requires (hard):` keeps the old line). This needs a line in the
   YAML template's notes (M14). Seeker: Enlightenment also takes a revive item as one more way, at
   both levels.
5. **A Moment, Whole:** needs `Unlock: Beads of Fealty`, plus a lunar pod or the Bazaar to find
   it. Without item randomization, that item term means Mercenary, who unlocks Beads in the game.
   With it, Beads is its own item, and Mercenary isn't needed.
6. **Starting pool:** at least 1 of each kind (the option's minimum; a kind left out keeps its
   default), so no tier is ever empty. Holding more never breaks logic, so when the pool has to
   grow, items logic counts may move to the start too.

## First playtest fixes (2026-12-21)

From the user's first item-randomization playtest (catalog `m14-5`):

- **Repair Equipment Drone** was missing from this review. Repairing the drone takes the
  equipment you're carrying, so it now also needs the new group `Can Get Equipment` (user): an
  unlocked equipment and a way to pick one up. That's an Equipment Barrel or an Equipment Multishop
  Terminal for an equipment, or a Lunar Pod or the Bazaar for a lunar equipment. The group is
  tagged `run`, so the equipment can come from an earlier stage. Checks built on the drone
  (Engineer: Mad Scientist; the Equipment Drone in Any Drone and in the drone lists for Overwatch
  and Firing Line) follow.
- Same rule elsewhere: **MUL-T: Demolition** now uses `Can Get Equipment`, and **MUL-T: Gotcha!**
  now also needs an Equipment Barrel or Equipment Multishop to find its Preon Accumulator.
- **Lunar items need a Lunar Pod or the Bazaar** (user). New run-wide group `Can Get Lunar Items`
  (Open Lunar Pod or Bazaar Between Time). Every lunar item and lunar equipment in the item groups
  is now `(Unlock: X AND Can Get Lunar Items)`:
  - in Lunar Unlocks, Equipment Unlocks and the new Lunar Equipment Unlocks;
  - in the kinds: Transcendence (Shield), Shaped Glass (Big Hit), Purity and Light Flux Pauldron
    (Cooldown), Stone Flux Pauldron (Max Health), Helfire Tincture (Burn).

  So a count or kind only takes a lunar item when one can be found. The checks that named "a pod
  or the Bazaar" now use the groups instead, so they also ask for an unlocked lunar item:
  Moon Worshipper and False Son: Apostate (`Lunar Unlocks`), REX: Invasive Growth (`5 OF Lunar
  Unlocks`) and A Moment, Whole (Beads of Fealty and `Can Get Lunar Items`). A test checks that no
  lunar item appears in logic without the source.
- Not an item fix: **Defeat Geep** and **Defeat Gip** now also list every place a Gup spawns
  (Abyssal Depths, Wetland Aspect, Sundered Grove, Sky Meadow, all with Survivors of the Void).
  A Gup splits into Geeps, and each Geep splits into Gips.
