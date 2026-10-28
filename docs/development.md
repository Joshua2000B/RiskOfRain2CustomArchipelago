# Development guide

## Prerequisites (already set up on the main dev machine)

| Tool | Where |
|---|---|
| .NET SDK (any version that can build `netstandard2.1`, e.g. 9 or 10) | `dotnet` on PATH |
| Python 3.11.9–3.13 | `C:\Users\Joshu\AppData\Local\Programs\Python\Python313` |
| Archipelago from source, with a venv | `C:\Users\Joshu\Desktop\Mods\Archipelago` (`.venv\Scripts\python.exe`) |
| Risk of Rain 2 (all DLC) | `D:\SteamLibrary\steamapps\common\Risk of Rain 2` |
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
"/c/Program Files (x86)/Steam/steam.exe" -applaunch 632360 --doorstop-enabled true --doorstop-target-assembly "C:\Users\Joshu\AppData\Roaming\r2modmanPlus-local\RiskOfRain2\profiles\ROR2Challenges-Dev\BepInEx\core\BepInEx.Preloader.dll"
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

To restore a profile: quit the game, then copy the `.xml` from a backup folder back into
`C:\Program Files (x86)\Steam\userdata\<steamid>\632360\remote\UserProfiles\`. Steam Cloud
may need the game to be launched once to sync.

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
| `ap_survivors` | List which survivors are unlocked, and which are Archipelago items in this seed |
| `ap_connect <host:port> <slot> [password]` | Connect to an Archipelago server (binds a blank profile to the seed on first connect) |
| `ap_reconnect [password]` / `ap_disconnect` | Reconnect to the last server with the bound slot / disconnect |
| `ap_dev_complete <achievement id> [...]` | Dev: mark challenges complete as if earned (e.g. `KillEliteMonster`, or `custom:CommandoStandardIssue` for a custom challenge); sends their checks |
| `ap_dev_win <survivor>[:<ending>] [...]` | Dev: record a win (e.g. `Commando`, `Mage:ObliterationEnding`; the default ending is `MainEnding`); sends "Win as X" and evaluates the goal |
| `ap_dev_seers` | Dev: spawn the teleporter seers now, as if the teleporter had just charged (`next_stage_choice: teleporter_seers`) |
| `ap_dev_kill <body> [...]` | Dev: record first kills by body name (e.g. `BrotherHurtBody`); sends kill checks and counts final bosses |
| `ap_dev_elite <elite> [...]` | Dev: record first elite kills by the seed's elite id (`Fire`, `Lunar`, ...; see `elites` in `data/logic_overrides.yaml`) |
| `ap_dev_visit <scene> [...]` | Dev: record scene visits (e.g. `golemplains moon2`); sends visit checks and counts exploration |

`Dev.AllowNonBlankProfile = true` in the config lets a seed bind to a profile that already has
gameplay stats. It's for testing only.

Progress (completed challenges, boss kills, wins, dev blocklist) lives in
`<profile>\BepInEx\config\ROR2Challenges\progress\<profile file>.json`. The in-game test plan
is [testing/m1-checklist.md](testing/m1-checklist.md).

## Regenerating the game data dump

Either run `ap_dump` in the in-game console (Ctrl+Alt+`), or set these in
`<profile>\BepInEx\config\com.ror2challenges.archipelago.cfg`:

```ini
[Dev]
DumpOnStartup = true
QuitAfterDump = true
DumpPath = C:/Users/Joshu/Desktop/Mods/RiskOfRainCustomArchipelago/data/dump/game_dump.json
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

## Rebuilding the catalog

After changing `data/logic.txt`, `data/logic_overrides.yaml` or regenerating the game dump:

```bash
../Archipelago/.venv/Scripts/python.exe tools/build_catalog.py
```

## Logic (`data/logic.txt`)

`data/logic.txt` is the source of truth for logic and tags; its header explains the notation. The
catalog build reads it (`tools/logic_file.py`) and stops with the line number of anything it can't
parse or any name it doesn't know, so rebuild after every edit to check it. A `requires (hard):`
line in a block replaces its `requires:` line at `logic_difficulty: hard`.

`tools/export_logic.py` wrote the first version from the catalog. It won't replace an existing file
unless given `--force`, which would throw away the hand edits; `--out <path>` writes a copy
elsewhere for comparing.

## Archipelago (generation, hosting, tests)

The apworld lives in `apworld/ror2_challenges` and is linked into the source checkout with a
directory junction, so edits apply immediately:

```powershell
New-Item -ItemType Junction -Path C:\Users\Joshu\Desktop\Mods\Archipelago\worlds\ror2_challenges -Target C:\Users\Joshu\Desktop\Mods\RiskOfRainCustomArchipelago\apworld\ror2_challenges
```

From `C:\Users\Joshu\Desktop\Mods\Archipelago` (the dev requirements came from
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
