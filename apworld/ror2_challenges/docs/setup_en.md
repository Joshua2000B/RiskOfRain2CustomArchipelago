# Risk of Rain 2 Challenges Setup Guide

## Required software

- Risk of Rain 2 (Steam)
- [r2modman](https://thunderstore.io/package/ebkr/r2modman/)
- The Archipelago Challenges mod and its dependencies (BepInExPack, RoR2BepInExPack,
  HookGenPatcher). It is not yet published; build it from source for now.

## Playing

1. Launch the game modded and create a new profile named `Archipelago`.
2. Open the console (Ctrl+Alt+`) and connect:
   `ap_connect <host:port> <slot name> [password]`
3. Play. Completed challenges, first kills, wins and the other checks are sent automatically, also
   when you play offline (they are sent on the next connect). Received unlocks apply immediately;
   new survivors appear in character select, and new skills appear after reselecting the
   survivor.
4. `ap_status` shows the connection and your goal progress; `ap_reconnect` connects to the last
   server again.
5. [Universal Tracker](https://github.com/FarisTheAncient/Archipelago/releases) works with this
   game without a YAML: connect it to your slot to see which locations are in logic.
6. In a run, your goal progress is listed under the objectives at the top right. Received items
   pop up at the top of the screen. Everything else from Archipelago (items you
   send and receive, hints, chat, goal progress, traps) goes to the Archipelago log at the right
   edge: new lines show for a few seconds, and F6 opens the full history (mouse wheel or Page
   Up/Down to scroll). The `[UI]` section of the mod's config changes the key and which server
   messages appear.
7. What you type in the game's chat also goes to the Archipelago server, so the whole multiworld
   sees it (`Chat.SendToArchipelago` in the config turns that off). Messages starting with `!` are
   Archipelago commands (`!hint <item>`, `!status`, `!help`, ...): they go to the server only,
   and the answer shows in the Archipelago log.
