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
| `ap_challenges` | Completed challenges |
| `ap_unlocks` | Archipelago-managed unlocks the profile holds |
| `ap_grant <unlockable> [...]` | Simulate receiving Archipelago items, e.g. `ap_grant Characters.Mage Skills.Huntress.Snipe`. Names are in `data/dump/game_dump.json`. |
| `ap_dev_block <scene> [...]` / `ap_dev_unblock <scene>\|all` | Dev environment blocklist (scene names like `golemplains`) |
| `ap_dev_reset confirm` | Revoke every managed unlock and clear progress on the Archipelago profile, then restart the game |
| `ap_dump` | Write the game data dump |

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
once the Archipelago profile is active, which is useful for unattended tests. **Set both flags back to `false` afterwards**, or the game will keep
quitting on its own.

## Archipelago (generation and hosting)

```bash
cd /c/Users/Joshu/Desktop/Mods/Archipelago
./.venv/Scripts/python.exe Generate.py      # uses Players/*.yaml
./.venv/Scripts/python.exe MultiServer.py   # host the generated output/*.zip
```

Once the apworld exists, `apworld/ror2_challenges` will be linked into `Archipelago/worlds/`.
