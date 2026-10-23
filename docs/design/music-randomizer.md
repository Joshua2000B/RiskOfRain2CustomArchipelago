# Design: music randomization (M10a)

Status: **research and proposal** (2026-10-23). Nothing is built yet; questions at the end.

## How the game picks music

- Every scene has a **stage track** and a **boss track** (`SceneDef.mainTrack` / `bossTrack`).
  The music controller plays the stage track, and switches to the boss track once the teleporter
  is no longer idle (activated, charging or charged).
- Special fights add a **track override** (`MusicTrackOverride`) to the scene. Overrides have a
  priority and always win over the scene's own tracks. Commencement's Mithrix fight works like
  this, so changing a scene's tracks doesn't touch those fights.
- A track is a Wwise "song choice" state (for example `gameplaySongChoice / FULLSong18`) plus a
  system state (`Gameplay` for stage music, `Bossfight` for boss music). Every track's data ships
  with the base install, DLC tracks included. Whether a DLC track can actually be heard without
  owning that DLC is still to check in game.

Implementation idea: a hook on the controller's track choice (`MusicController.pickTrackHook`,
the same hook the overrides use, registered before them so overrides still win) that swaps a
scene's stage or boss track for its randomized one. Nothing on disk or in any profile changes.

## The teleporter "music"

What I found in the game code and data (dump format 4, `teleporter_sounds`):

- The teleporter prefabs (normal, Primordial, and the skip-charge variant) have **no idle or
  ambient sound**. All their sounds are one-shots for state changes: activation
  (`Play_ui_teleporter_activate`, `Play_boss_spawn_rumble`), charging
  (`Play_boss_spawn_radius_appear`), charged, and the Shrine of Catastrophe effects.
- Instead, the **music system** feeds the audio engine three teleporter values every frame:
  - `teleporterProximity`: the camera's distance to the teleporter, 20 m to 250 m mapped to 0 to 10000.
  - `teleporterDirection`: the angle between where the camera looks and the teleporter, 0 to 359°.
  - `teleporterPlayerStatus`: whether you are inside the charge zone during the event. The code
    comment says that being outside "lowers some tracks".
- So the faint "teleporter music" is most likely **a layer of each stage's own song**, which the
  audio engine fades in as you get close to the teleporter or face it. How each song uses those
  values is authored inside the Wwise sound banks, which I can't read from the game code. So I
  can't say whether every song has such a layer, or how the layers differ.

What this means for the randomizer:
- The teleporter hint travels with the song: a randomized stage keeps whatever hint its new song has.
- There is no separate teleporter sound to shuffle.
- A possible extra: an option that turns the hint off, by always sending a far-away
  `teleporterProximity`, for players who want a harder search.

## Current music per environment

From the game dump. Titles come from the tracks' own comments; the DLC tracks there are only
named after their stage. The Winnowings' three trials each have their own stage track (Souls,
Sadism and Survival Trials).

| Environment | Tier | Stage track | Boss track |

|---|---|---|---|

| Distant Roost | 1 | Evapotranspiration (`muFULLSong07`) | Thermodynamic Equilibrium (`muSong05`) |

| Shattered Abodes | 1 | Village (`muSong_Village`) | Village Boss (`muSong_VillageBoss`) |

| Siphoned Forest | 1 | snowyforest (`muGameplayDLC1_03`) | bossfight, snowyforest + ancientloft (`muBossfightDLC1_10`) |

| Titanic Plains | 1 | Disdrometer (`muFULLSong18`) | Thermodynamic Equilibrium (`muSong05`) |

| Verdant Falls | 1 | Lakes/LakesNight (`muSong_LakesGameplay`) | Lakes/LakesNight & Habitat/HabitatFall Boss (`muSong_Lakes&HabitatBoss`) |

| Abandoned Aqueduct | 2 | Terra Pluviam (`muFULLSong19`) | Thermodynamic Equilibrium (`muSong05`) |

| Aphelian Sanctuary | 2 | ancientloft (`muGameplayDLC1_01`) | bossfight, snowyforest + ancientloft (`muBossfightDLC1_10`) |

| Pretender's Precipice | 2 | Pretenders Precipice (`muGameplayDLC3_02_P_Map`) | Solus Almalgamator Boss (`muGameplayDLC3_07_RC_Boss`) |

| Reformed Altar | 2 | Lemuriantemple (`muSong_LemurianTemple`) | LemurianTemple Boss (`muSong_LemurianTempleBoss`) |

| Wetland Aspect | 2 | Nocturnal Emission (`muFULLSong06`) | Köppen As Fuck (`muSong22`) |

| Damp Caverns | 3 | Fungal (`muGameplayDLC4_02_F_Map`) | Mire, Fungal, Sanctum (`muGameplayDLC4_08_M_Boss`) |

| Iron Alluvium | 3 | Iron Alluvium (`muGameplayDLC3_03_IA_Map`) | Solus Almalgamator Boss (`muGameplayDLC3_07_RC_Boss`) |

| Rallypoint Delta | 3 | Into the Doldrums (`muFULLSong02`) | Hydrophobia (`muSong16`) |

| Scorched Acres | 3 | Disdrometer (`muFULLSong18`) | Köppen As Fuck (`muSong22`) |

| Sulfur Pools | 3 | sulfurpools (`muGameplayDLC1_06`) | bossfight, sulfurpools (`muBossfightDLC1_12`) |

| Tenebrous Quagmire | 3 | Mire (`muGameplayDLC4_01_M_Map`) | Mire, Fungal, Sanctum (`muGameplayDLC4_08_M_Boss`) |

| Treeborn Colony | 3 | Habitat (`muSong_Habitat`) | Lakes/LakesNight & Habitat/HabitatFall Boss (`muSong_Lakes&HabitatBoss`) |

| Abyssal Depths | 4 | Terra Pluviam (`muFULLSong19`) | Hydrophobia (`muSong16`) |

| Conduit Canyon | 4 | Conduit Canyon (`muGameplayDLC3_06_CC_Map`) | Solus Almalgamator Boss (`muGameplayDLC3_07_RC_Boss`) |

| Lurid Basilica | 4 | Sanctum (`muGameplayDLC4_03_SM_Map`) | Mire, Fungal, Sanctum (`muGameplayDLC4_08_M_Boss`) |

| Repurposed Crater | 4 | Repurposed Crater (`muGameplayDLC3_04_RC_Map`) | Solus Almalgamator Boss (`muGameplayDLC3_07_RC_Boss`) |

| Siren's Call | 4 | The Raindrop that Fell to the Sky (`muSong13`) | Köppen As Fuck (`muSong22`) |

| Sundered Grove | 4 | rootjungle (`muGameplayBase_09`) | Hydrophobia (`muSong16`) |

| Helminth Hatchery | 5 | Helminth (`muSong_HelminthRoost`) | Helmnith Boss (`muSong_HelminthBoss`) |

| Sky Meadow | 5 | The Rain Previously Known as Purple (`muSong14`) | Antarctic Oscillation (`muSong23`) |

| A Moment, Fractured | special | Petrichor V (`muSong21`) | - |

| A Moment, Whole | special | Petrichor V (`muSong21`) | - |

| Bazaar Between Time | special | Parjanya (`muSong04`) | - |

| Bulwark's Ambry | special | The Raindrop that Fell to the Sky (`muSong13`) | - |

| Commencement | special | Final Stage (`muSong24`) | Final Boss (`muSong25`) |

| Computational Exchange | special | Computational Exchange (`muGameplayDLC3_05_CE_Map`) | bossfight, snowyforest + ancientloft (`muBossfightDLC1_10`) |

| Gilded Coast | special | Into the Doldrums (`muFULLSong02`) | Thermodynamic Equilibrium (`muSong05`) |

| Neural Sanctum | special | Pretenders Precipice (`muGameplayDLC3_02_P_Map`) | bossfight, snowyforest + ancientloft (`muBossfightDLC1_10`) |

| Prime Meridian | special | Meridian (`muSong_Meridian`) | False Son Boss (`muSong_MeridianFSB`) |

| Solutional Haunt | special | Solutional Haunt (`muGameplayDLC3_01_SH_Map`) | Solus Wing Boss (`muGameplayDLC3_08_SH_Boss`) |

| Soulbound Threshold | special | (no music) | Antarctic Oscillation (`muSong23`) |

| Terminal Lucidity | special | (no music) | Shovidence (`muGameplayDLC4_Ultima_Boss`) |

| The Planetarium | special | voidstage (`muGameplayDLC1_08`) | voidstage (`muRaidfightDLC1_07`) |

| Void Fields | special | A Glacier Eventually Farts (And Don't You Listen to the Song of Life) (`muSong08`) | - |

| Void Locus | special | voidstage (`muGameplayDLC1_08`) | bossfight, snowyforest + ancientloft (`muBossfightDLC1_10`) |

| Winnowings | special | Souls Trials (`muGameplayDLC4_04_SOT_Map`) | Thermodynamic Equilibrium (`muSong05`) |



Some tracks aren't any scene's stage or boss track: the Mithrix escape (`muEscape`), the Solus
Heart remix, "Major Catastrophe & Champrush Intro", and the menu, logbook, intro and outro tracks.
Those play through overrides or menus and stay untouched.

## Proposal (from your notes)

- Each randomized environment gets a random stage song from the **stage pool** and a random boss
  song from the **boss pool**. The two pools never mix.
- Each environment adds its own stage and boss song to the pools. When a song is already in the
  pool (two stages share it, like Disdrometer on Titanic Plains and Scorched Acres), a random song
  already in the pool goes in a second time instead, so each pool has one song per stage.
- Special fights keep their music: their override tracks are never touched, and their boss tracks
  stay in place and aren't in the boss pool. Their stage tracks are randomized.
- Prime Meridian isn't randomized at all, because its stage and boss music are sections of one piece.
- By default the songs are fixed per seed: the apworld generates them and lists them in the
  spoiler log. An option re-rolls the stage and boss song every time you enter a stage (done by
  the client).
- The option is cosmetic: it doesn't affect logic or the item pool.

## Questions

1. **Duplicates:** I read "a random duplicate is added instead" as *one of the songs already in
   the pool is added a second time*. Or did you mean a song from the rest of the soundtrack?
2. **Which environments:** all of the above (normal stages and hidden realms), or only the
   normal-path stages plus Commencement's stage song? Scenes without music (the stage music of
   Soulbound Threshold and Terminal Lucidity) stay silent either way.
3. **Special boss tracks** (kept in place, not in the pool). My list: Commencement's Final Boss,
   The Planetarium (Voidling), Prime Meridian (the whole stage), Solutional Haunt (Solus Wing),
   Terminal Lucidity (Shovidence), and Soulbound Threshold's boss track. Which of these really
   change sections during the fight, and are there others? Gilded Coast (Aurelionite) uses the
   ordinary "Thermodynamic Equilibrium", so I'd randomize it.
4. **Teleporter hint:** do you want the "hint off" option, or leave the hint alone?
