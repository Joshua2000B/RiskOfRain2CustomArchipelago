# Risk of Rain 2 Challenges

> **Made mostly by AI.** Most of this project, code and docs alike, was written by an AI. Beyond play testing and
> feedback, there has been little human examination of the source code.
>
> **Still under development.** It's playable from start to finish, but balance and logic are still being tuned, and
> things may change or break. It is not on Thunderstore yet, so for now you
> [build it from source](#installing-from-source).

A randomizer for Risk of Rain 2, built for [Archipelago](https://archipelago.gg), which lets people playing
different games share one randomized world.

It's built around the game's **challenges**. Completing one no longer gives you its usual unlock: it sends an
item to someone in the multiworld, and your survivors, skills, items and environments come back to you from
everyone's games. You start with a couple of survivors and one place to go, and open up the rest run by run.

It's single player only: in a multiworld, everyone plays their own game.

## What gets randomized

**[What gets randomized](docs/randomization.md)** explains every part and its option.
**[Every check and item](docs/checks-and-items.md)** lists all 633 checks and 573 items by name.

**Checks**, the things you do to send items:

| On by default | Optional |
|---|---|
| The game's challenges, by what they unlock: items, survivors, skills and artifacts | Skin challenges |
| The first kill of every monster, boss and elite type | Custom challenges for default skills and starting survivors |
| Winning a run as each survivor | The first visit to each environment |
| Reaching each ending | The first use of each shrine, drone, chest and other interactable |
| Finishing each stage's teleporter event | Newt Altars, a shop run by the Newt, and new artifact codes |

**Items**, the things you receive:

| On by default | Optional |
|---|---|
| Survivors | Your starting survivors, down to one random one |
| Environments: you can only travel to the ones you have | Default skills, locked or shuffled |
| Alternate skills | Interactables: shrines, drones, printers, large chests, ... |
| The items and equipment that challenges unlock | Almost every other item and equipment |
| Artifacts | Skins |
| Gifts that make every later run stronger, and traps | |

**The world**, all optional: which stage each environment is on, which bosses and monsters live where, how you
choose your next stage, and the music.

**The goal** is up to you: win with a number of different survivors (3 by default), kill different final bosses,
visit every environment, or any mix of them.

All four DLCs are supported, each with its own option. What drops from a chest is still rolled by the game, but
only things you have unlocked can drop.

## Installing from source

You need Windows and:

- Risk of Rain 2 on Steam, with the DLCs you want to play
- [r2modman](https://thunderstore.io/package/ebkr/r2modman/)
- [Archipelago](https://github.com/ArchipelagoMW/Archipelago/releases) 0.6.7 or later
- [Git](https://git-scm.com/downloads), the [.NET SDK](https://dotnet.microsoft.com/download) 9 or later, and
  [Python](https://www.python.org/downloads/) 3.11 or later

**1. Set up the mod profile.** In r2modman, create a Risk of Rain 2 profile named `ROR2Challenges-Dev`. Install
**BepInExPack**, **RoR2BepInExPack** and **HookGenPatcher** in it. Don't add the other Archipelago mod for Risk of
Rain 2: the two don't work together.

**2. Get the code.** In PowerShell:

```powershell
git clone https://github.com/Joshua2000B/RiskOfRain2CustomArchipelago.git
cd RiskOfRain2CustomArchipelago
```

**3. Build the mod.** This also copies it into the r2modman profile:

```powershell
dotnet build client/ROR2Challenges -c Release --configfile client/nuget.config
```

If your game isn't in Steam's default folder, say where it is:

```powershell
dotnet build client/ROR2Challenges -c Release --configfile client/nuget.config "-p:RoR2ManagedDir=D:\SteamLibrary\steamapps\common\Risk of Rain 2\Risk of Rain 2_Data\Managed"
```

For a profile with another name, or r2modman data in another place, add `"-p:R2ProfileDir=<profile folder>"`.
In r2modman, Settings → Browse profile folder opens it.

**4. Build and install the Archipelago world:**

```powershell
python tools/build_apworld.py
```

Double-click the file it makes, `build\ror2_challenges.apworld`, and Archipelago installs it. Restart the
Archipelago Launcher if it was open.

**5. Play.** Start the game with **Start modded** in r2modman. The
[setup guide](apworld/ror2_challenges/docs/setup_en.md#your-options-file) goes on from here: making your options
file, creating the in-game profile, connecting, and finding your next checks.

To update later, run `git pull` and do steps 3 and 4 again. A seed keeps the world version it was made with, so
finish it before you update.

## Your saves are safe

The mod only does anything on an in-game profile named exactly `Archipelago`. It never grants Steam
achievements, and it backs up all your profiles every time the game starts.

## Contributing

Contributions are welcome! If you run into a problem or have an idea, please
[open an issue](https://github.com/Joshua2000B/RiskOfRain2CustomArchipelago/issues), or send a pull request. For a
problem, it helps to add your options file and the log, `BepInEx\LogOutput.log` in your r2modman profile folder.
The [developer docs](docs/README.md) are the place to start with the code.

## Links

- [Game page](<apworld/ror2_challenges/docs/en_Risk of Rain 2 Challenges.md>): a short overview, as shown in Archipelago
- [Setup guide](apworld/ror2_challenges/docs/setup_en.md): options, connecting, playing, console commands
- [Logic](data/logic.txt): what every check requires
- [Developer docs](docs/README.md): how it works, design notes and the roadmap

Looking for something else? [Archipelago.RiskOfRain2](https://github.com/kindasneaki/Archipelago.RiskOfRain2) by
Kindasneaki is the original Risk of Rain 2 integration, where picking up items sends the checks. This is a separate
game in Archipelago, with its own world and mod.

## License

The project's own code and docs are under the [MIT license](LICENSE). It doesn't cover the logos or Risk of Rain 2's
names and texts, which belong to their owners (see the credits).

## Credits

- Risk of Rain 2 is by Hopoo Games and Gearbox. This is an unofficial fan project, not affiliated with them. The
  game's names, texts and logo belong to their owners.
- [Archipelago](https://github.com/ArchipelagoMW/Archipelago) and
  [Archipelago.MultiClient.Net](https://github.com/ArchipelagoMW/Archipelago.MultiClient.Net) by the Archipelago
  community.
- The Archipelago logo is © 2022 by Krista Corkos and Christopher Wilson, licensed under
  [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/).
- Built with [BepInEx](https://github.com/BepInEx/BepInEx) and the tools of the Risk of Rain 2 modding community.
