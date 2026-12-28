# Risk of Rain 2 Challenges Setup Guide

## Required software

- Risk of Rain 2 (Steam), with the DLCs you turn on in your options
- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases) 0.6.7 or later
- [r2modman](https://thunderstore.io/package/ebkr/r2modman/)
- The Risk of Rain 2 Challenges mod. It isn't on Thunderstore yet; the
  [repository](https://github.com/Joshua2000B/RiskOfRain2CustomArchipelago#installing-from-source) says
  how to build it from source. That installs the mod and makes the `.apworld`, so you can skip to
  [Your options file](#your-options-file).

## Installing

1. Install the world: double-click `ror2_challenges.apworld` (Archipelago copies it into its
   `custom_worlds` folder), or copy it there yourself.
2. In r2modman, create a profile for this game and install from Thunderstore: BepInExPack,
   RoR2BepInExPack and HookGenPatcher. Don't add the other Archipelago mod for Risk of Rain 2:
   the two don't work together.
3. Put the mod's files (`ROR2Challenges.dll`, `Archipelago.MultiClient.Net.dll`,
   `Newtonsoft.Json.dll` and the `icons` folder) in that profile's
   `BepInEx\plugins\ROR2Challenges` folder. r2modman's Settings → Browse profile folder opens it.
4. Start the game once with **Start modded**. HookGenPatcher prepares the game's hooks on the
   first start, which takes a little longer.

The mod keeps your progress for each seed in the r2modman profile
(`BepInEx\config\ROR2Challenges\progress`), so keep playing a seed from the same r2modman profile.

## Your options file

In the Archipelago Launcher, **Options Creator** makes an options file, or **Generate Template
Options** writes a commented template (`Players\Templates\Risk of Rain 2 Challenges.yaml`).
Turn on only the DLCs you own.

## Connecting

1. Start the game modded and create a new profile named exactly `Archipelago`. Each seed needs
   a blank profile of its own; the game lets several profiles share the name.
2. On the title screen, the connect panel at the bottom right takes the server (`host:port`),
   your slot name and the password, if there is one. You can also open the console
   (`` Ctrl+Alt+` ``) and type `ap_connect <host:port> <slot name> [password]`.
3. The first connection binds the profile to that seed and slot. After that, **Reconnect** (or
   `ap_reconnect`) connects to the same server again.

## Playing

- Completed challenges, first kills, wins and the other checks are sent automatically, also when
  you play offline (they are sent on the next connect).
- Received unlocks apply immediately. New survivors appear in character select. The first skill
  for an empty slot equips itself, also mid-run; to pick between skills, use the character select
  screen (reselect the survivor if a new one isn't listed yet). Received items pop up at the top of the screen.
- To find your next checks:
  - Hold TAB in a run for the checks you can do right now.
  - On the character select screen, each survivor's icon shows its count, and the
    **Archipelago** tab lists them.
  - Each Lunar Seer shows the count for the stage it leads to.
- Your goal progress is listed under the objectives at the top right during a run.
- Everything else from Archipelago (items you send and receive, hints, chat, traps) goes to the
  Archipelago log at the right edge. New lines show for a few seconds, and F6 opens the full
  history (mouse wheel or Page Up/Down to scroll). The `[UI]` section of the mod's config changes
  the key and which server messages appear.
- What you type in the game's chat also goes to the Archipelago server, so the whole multiworld
  sees it (`Chat.SendToArchipelago` in the config turns that off). Messages starting with `!` are
  Archipelago commands (`!hint <item>`, `!status`, `!help`, ...). They go to the server only, and
  the answer shows in the Archipelago log.
- [Universal Tracker](https://github.com/FarisTheAncient/Archipelago/releases) works with this
  game without a YAML: connect it to your slot to see everything in logic.

## Console commands

| Command | What it shows |
|---|---|
| `ap_status` | The connection, the profile's seed and your goal progress |
| `ap_tracker` | What you can check right now, as in the TAB panel |
| `ap_checks [survivor]` | Check counts per survivor, and per Lunar Seer on this stage |
| `ap_envs`, `ap_survivors`, `ap_skills`, `ap_interactables` | What you have unlocked, and what is still locked |
| `ap_challenges` | Completed challenges |
| `ap_traps` | Traps waiting to spring |
| `ap_log` | Opens or closes the Archipelago log (F6) |
| `ap_disconnect` | Disconnects from the server |

## Profile safety

The mod only acts on profiles named `Archipelago`, and it never grants Steam achievements. Every
time the game starts, it backs up all your profiles to
`BepInEx\config\ROR2Challenges\profile_backups` and keeps the last 30 starts. If a profile is
ever lost, `ap_restore_profile <profile file name> confirm` adds it back from the newest backup
(it never overwrites a profile); restart the game to see it.
