# Development guide

## Prerequisites

The commands in this guide assume Archipelago is checked out next to this repository, as `../Archipelago`.

| Tool | Notes |
|---|---|
| .NET SDK (any version that can build `netstandard2.1`, e.g. 9 or 10) | `dotnet` on PATH |
| Python 3.11.9–3.13 | The versions Archipelago supports |
| Archipelago from source, with a venv | `../Archipelago` (`.venv\Scripts\python.exe`) |
| Risk of Rain 2 (all DLC) | Found in Steam's default folder or `D:\SteamLibrary`; anywhere else, see below |
| r2modman dev profile `ROR2Challenges-Dev` | BepInExPack, RoR2BepInExPack, HookGenPatcher, R2API (Core, Networking, CommandHelper, ContentManagement, Language), BepInEx_GUI |

The r2modman dev profile must **not** contain Kindasneaki's Archipelago mod, because the two
are incompatible.

## Build and deploy the client mod

```bash
dotnet build client/ROR2Challenges -c Debug --configfile client/nuget.config
```

The build copies `ROR2Challenges.dll`, its `.pdb` and `Newtonsoft.Json.dll` into
`%APPDATA%\r2modmanPlus-local\RiskOfRain2\profiles\ROR2Challenges-Dev\BepInEx\plugins\ROR2Challenges\`.
Override the target with `-p:R2ProfileDir=<profile folder>`, and the game location (for
`Zio.dll`) with `-p:RoR2ManagedDir=<...\Risk of Rain 2_Data\Managed>`.

## Launch the game with the dev profile

Click **Start modded** in r2modman, or from a shell:

```bash
"/c/Program Files (x86)/Steam/steam.exe" -applaunch 632360 --doorstop-enabled true --doorstop-target-assembly "C:\Users\<you>\AppData\Roaming\r2modmanPlus-local\RiskOfRain2\profiles\ROR2Challenges-Dev\BepInEx\core\BepInEx.Preloader.dll"
```

The log is at `<profile>\BepInEx\LogOutput.log`. Our lines are tagged `[... :Archipelago Challenges]`.

## Safety behavior you'll see in the log

- `Backed up N profile file(s) ...`: every startup copies all profiles to
  `<profile>\BepInEx\config\ROR2Challenges\profile_backups\<timestamp>\`. The newest 30
  backups are kept.
- `Verified backups for all N loaded profile(s).`: the second check against the profiles the
  game actually loaded.
- `Archipelago profile active (...)`, or `... not named "Archipelago"; the mod stays inert.`

The backup also includes the game's settings file (`Risk of Rain 2_Data\Config\config.cfg`,
under `game_settings/`). Note that the game rewrites its settings files on every quit. An
original file with every setting listed twice comes back with each setting once, and that's
normal.

To restore a deleted profile, use `ap_restore_profile <profile file name> confirm` in the game
(on the Archipelago profile), then restart the game. It writes the newest backup through the
game's own storage and never overwrites an existing profile. Copying the `.xml` back by hand does
**not** work: the game lists profiles through Steam remote storage, which only knows files Steam
wrote itself (found 2026-10-23).

## Dev console commands

Open the console with Ctrl+Alt+` (backtick). Every command acts only on the active `Archipelago` profile.

| Command | Effect |
|---|---|
| `ap_status` | Active profile, backup folder, progress counts |
| `ap_challenges` | Completed challenges, and custom challenges with their progress this run |
| `ap_unlocks` | Archipelago-managed unlocks the profile holds |
| `ap_grant <unlockable> [...]` | Simulate receiving Archipelago items, e.g. `ap_grant Characters.Mage Skills.Huntress.Snipe`. Names are in `data/dump/game_dump.json`. |
| `ap_dev_block <scene> [...]` / `ap_dev_unblock <scene>\|all` | Dev environment blocklist (scene names like `golemplains`) |
| `ap_dev_reset confirm` | Revoke every managed unlock and clear progress on the Archipelago profile, then restart the game |
| `ap_dump` | Write the game data dump |
| `ap_envs` | List unlocked and locked environments |
| `ap_interactables` | Interactable shuffle: unlocked, locked and used kinds, interactables seen that aren't shuffled, and what's in the current stage |
| `ap_tracker` / `ap_tracker pin [on\|off]` | What you can check right now (the TAB tracker's list); `pin` keeps the panel open without TAB |
| `ap_checks [survivor]` | Check counts per survivor (the character select badges) and per Lunar Seer in the stage; with a survivor, its Archipelago tab |
| `ap_dev_ui [depth]` / `tab` / `pick <survivor>` / `colors` / `settings [tab]` / `locks` | Dev (unattended tests): write the character select hierarchy to `screenshots/ui.txt` / open the Archipelago tab / pick a survivor / list the survivor-colored parts / open the settings menu from the title screen / list the settings that ask for an unlock |
| `ap_dev_seerview [n]` | Dev: move your survivor to a clear spot near Lunar Seer n and turn the camera to it (screenshots of the seer labels) |
| `ap_stage` | The stage, its tier, the stage counter (and how many clears it held back), the difficulty coefficient, the next stage and whether the stage used the drop pod |
| `ap_survivors` | List which survivors are unlocked, and which are Archipelago items in this seed |
| `ap_connect <host:port> <slot> [password]` | Connect to an Archipelago server (binds a blank profile to the seed on first connect) |
| `ap_reconnect [password]` / `ap_disconnect` | Reconnect to the last server with the bound slot / disconnect |
| `ap_dev_complete <achievement id> [...]` | Dev: mark challenges complete as if earned (e.g. `KillEliteMonster`, or `custom:CommandoStandardIssue` for a custom challenge); sends their checks |
| `ap_dev_win <survivor>[:<ending>] [...]` | Dev: record a win (e.g. `Commando`, `Mage:ObliterationEnding`; the default ending is `MainEnding`); sends "Win as X" and evaluates the goal |
| `ap_dev_seers` | Dev: spawn the teleporter seers now, as if the teleporter had just charged (`next_stage_choice: teleporter_seers`) |
| `ap_dev_kill <body> [...]` | Dev: record first kills by body name (e.g. `BrotherHurtBody`); sends kill checks and counts final bosses |
| `ap_dev_elite <elite> [...]` | Dev: record first elite kills by the seed's elite id (`Fire`, `Lunar`, ...; see `elites` in `data/logic_overrides.yaml`) |
| `ap_dev_visit <scene> [...]` | Dev: record scene visits (e.g. `golemplains moon2`); sends visit checks and counts exploration |
| `ap_dev_stage_complete <scene> [...]` | Dev: record completed teleporter events (e.g. `golemplains`); sends Stage Complete checks |
| `ap_dev_newt [use]` | Dev: list this stage's Newt Altars with their price, or use the first one |
| `ap_dev_code [see\|enter <location key>]` | Dev: list the seed's artifact codes and this stage's tablets; mark a code as seen, or as entered (e.g. `ap_dev_code enter code:blackbeach`) |
| `ap_dev_shop [buy <n>]` | Dev: the Newt Shop's stands, what they sell and which are on this stage; buy from the nth stand here, paying its price |
| `ap_dev_shop mark` | Dev: mark where you stand as a spot for a Newt Shop stand, with a preview stand; its price side faces where you look. Saved to `BepInEx/config/ROR2Challenges/shop_spots.json`, in the numbers of `NewtShop.Places` |
| `ap_dev_shop unmark [n]` | Dev: remove the last or nth marked spot of this environment |
| `ap_dev_shop marks` | Dev: show this environment's marked spots again, and list all of them |
| `ap_dev_monsters` | Dev: the bosses and monsters that can spawn on this stage, whose they are with the monster shuffle, and what is alive |
| `ap_skills` | Default skill lock/shuffle: locked and unlocked default skills |
| `ap_music` | Music randomization: each environment's songs |
| `ap_traps` | Traps waiting to spring |
| `ap_dev_teleporter` | Dev: start the teleporter event as if you had activated it (unattended tests) |
| `ap_dev_interactable <kind>` | Dev: unlock an interactable kind without a server (interactable shuffle; e.g. `AccessNode`) |
| `ap_dev_trap <id>` | Dev: queue a trap without a server (`mountain`, `combat`, `pest_control`, `artifact`, `order`, `time_warp`, `heresy`, `hex`, `invalidation`, `umbra`, `evolution`, `lemurian`) |
| `ap_dev_gift <id> [count]` | Dev: a filler gift without a server (`common_items`, `uncommon_items`, `legendary_item`, `boss_item`, `lunar_item`, `equipment`, `elite_aspect`, `gold`, `experience`, `drone`): arrives now in a run, and is in every run's starting gifts from then on. `ap_dev_gift clear` drops the dev ones. Also lists the common drones and counts the elite aspects of this run |
| `ap_dev_chat "<text>"` | Dev: send a line as if typed in the chat box (`"!hint ..."` for an Archipelago command; plain text also goes to the game's chat in a lobby or run) |
| `ap_dev_pages [sample\|cauldron\|buy\|ground]` | Dev: check that Reincarnation only comes from the Winnowings' cauldron. `sample` draws from the page tables and the Command/Recycler groups and lists every loaded table that still gives it; in a Winnowing (`next_stage sad1`), `buy` gives 3 pages and uses the cauldron, `ground` lists the pickups |
| `ap_dev_items [status\|sample\|tables\|lock <names>\|unlock <names>]` | Dev: item randomization. `status` counts the locked items and lists the run's drop lists (with any locked entries) and a Command group; `sample` draws 300 times from every loaded drop table and reports locked draws; `tables` lists the game's hand-made drop tables, what each can give and which of that is locked; `lock`/`unlock` take internal names (`Syringe`, `BearVoid`) or tiers (`Tier1`, `Lunar`, `Equipment`, `LunarEquipment`), and `keep:N` spares the first N of each tier |
| `ap_dev_deathlink [source]` | Dev: receive a DeathLink without a server (kills you as if `source` had died) |
| `ap_log` | Open or close the Archipelago log (also F6) |
| `ap_dev_popup <payload> [name]` | Dev: show an item popup without a server (e.g. `unlock:Characters.Mage Artificer`, `env:goolake`, `survivor:Huntress`) |
| `ap_dev_log [count]` | Dev: add numbered test lines to the Archipelago log |
| `ap_dev_glitch [on\|off]` | Dev: glitch the goal objectives as in the Solus Wing's last phase |
| `ap_dev_screenshot` | Dev: save a screenshot to `BepInEx/config/ROR2Challenges/screenshots` (for checking UI in unattended tests) |
| `ap_dev_exitpod` | Dev: leave the drop pod without a key press (unattended tests) |
| `ap_restore_profile <profile file> confirm` | Restore a deleted profile from the newest backup (never overwrites) |

`Dev.AllowNonBlankProfile = true` in the config lets a seed bind to a profile that already has
gameplay stats. It's for testing only.

Progress (the seed binding, completed challenges, first kills, elite kills, visits, used
interactables, wins, received unlocks, dev blocklist) lives in
`<profile>\BepInEx\config\ROR2Challenges\progress\<profile file>.json`. Each milestone's
playtest notes are in [testing/](testing/).

## Regenerating the game data dump

Either run `ap_dump` in the in-game console (Ctrl+Alt+`), or set these in
`<profile>\BepInEx\config\com.ror2challenges.archipelago.cfg`:

```ini
[Dev]
DumpOnStartup = true
QuitAfterDump = true
DumpPath = C:/<this repository>/data/dump/game_dump.json
```

Then launch the game. It waits for the game catalogs, writes the dump, waits until the main menu
is up with settings loaded, and quits. `CommandsOnSignIn = cmd1; cmd2` runs console commands
once the Archipelago profile is active, which is useful for unattended tests; `wait N` pauses N
seconds, so `host 0; wait 10; pregame_start_run` starts a run without clicking. **Set both flags back to `false` afterwards**, or the game will keep
quitting on its own.

In such an unattended run the survivor stays in the drop pod (leaving it needs a key press), where
nothing can hit it; `ap_dev_exitpod` leaves the pod. These commands run as the server, so
DebugToolkit's `give_item` needs all its arguments (`give_item Bear 5 Permanent <player name>`) and
`spawn_ai` doesn't work; `ap_dev_trap combat` spawns monsters instead.

## After a game update

1. Launch the game once with the dev profile. HookGenPatcher regenerates `MMHOOK_RoR2.dll`, and a
   dump (above) records the new game data.
2. Compare `data/dump/game_dump.json` with the committed one (new or renamed achievements, bodies,
   spawn tables), and rebuild the catalog. A catalog diff beyond `game_build` needs a look.
3. Compile the client against the installed game, not the NuGet reference assemblies:
   - publicize the game's DLLs with `BepInEx.AssemblyPublicizer.Cli`;
   - build a copy of the project that references them and the regenerated MMHOOK.

   Compiler errors are API changes. Then compare the member references in both builds' IL
   (`ilspycmd -il`); a difference means a changed signature.
4. Check the names read by reflection (`GetField`, `GetMethod` and `GetProperty` with string names).
5. Run the apworld tests, a fuzz, and an automated run in game.

This was done for 1.5.1 on 2026-12-19 (see the roadmap).

## Rebuilding the catalog

After changing `data/logic.txt`, `data/logic_overrides.yaml` or regenerating the game dump:

```bash
../Archipelago/.venv/Scripts/python.exe tools/build_catalog.py
../Archipelago/.venv/Scripts/python.exe tools/build_lists.py
```

The second one rewrites [every check and item](checks-and-items.md) from the new catalog.

## Logic (`data/logic.txt`)

`data/logic.txt` is the source of truth for logic and tags; its header explains the notation. The
catalog build reads it (`tools/logic_file.py`) and stops with the line number of anything it can't
parse or any name it doesn't know, so rebuild after every edit to check it. A `requires (hard):`
line in a block replaces its `requires:` line at `logic_difficulty: hard`.

To add a location, environment or ending (a new challenge after a game update, say), give it a
block in `data/logic.txt`; the build lists every one that has none.

## Archipelago (generation, hosting, tests)

The apworld lives in `apworld/ror2_challenges` and is linked into the source checkout with a
directory junction, so edits apply immediately:

```powershell
New-Item -ItemType Junction -Path ..\Archipelago\worlds\ror2_challenges -Target (Resolve-Path apworld\ror2_challenges)
```

For an installed Archipelago (the launcher, Universal Tracker, other players), build the
`.apworld`. It goes to `build/ror2_challenges.apworld`; double-click it, or copy it into the
install's `custom_worlds` folder (`C:\ProgramData\Archipelago\custom_worlds`), and restart the
launcher. Rebuild it after every change to the world or the catalog.

```bash
../Archipelago/.venv/Scripts/python.exe tools/build_apworld.py
```

From the Archipelago checkout (the dev requirements came from
`pip install -r ci-requirements.txt`):

```bash
./.venv/Scripts/python.exe -m pytest worlds/ror2_challenges/test -q
./.venv/Scripts/python.exe -m pytest test/general -q   # all worlds; the Stardew Valley memory test fails on its own
./.venv/Scripts/python.exe Generate.py --player_files_path <folder with yamls> --outputpath <output folder>
./.venv/Scripts/python.exe MultiServer.py <output folder>/AP_<seed>.zip --port 38281
```

A minimal player YAML:

```yaml
name: Tester
game: Risk of Rain 2 Challenges
Risk of Rain 2 Challenges:
  goal_survivor_wins: 2
```

In game: `ap_connect localhost:38281 Tester`.

`tools/host_test_seed.ps1` does generation and hosting in one step. Extra options go in
`-Options`, separated by semicolons; an option given there overrides `-Goal`:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 2 -Options "starting_survivors: random_single; dlc_survivors_of_the_void: true"
```

The seed's zip (with the spoiler log) goes to `tools\.seeds\<timestamp>\output\`; `-Seed <zip>`
hosts an existing seed again, and `-NoHost` only generates.

### Generation fuzz

After bigger logic or pool changes, generate seeds with random options:

```bash
../Archipelago/.venv/Scripts/python.exe tools/fuzz_generate.py 30
```

Seed *i* always gets the same options, so a failure can be rerun (`--work <folder>` keeps the
YAMLs and outputs there). Option errors such as "no goal part is enabled" are expected; anything
else is a failure.
