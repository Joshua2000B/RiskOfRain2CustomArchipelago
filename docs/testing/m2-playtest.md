# M2 playtest: a real seed

## 1. Get a blank `Archipelago` profile

The mod only binds a seed to a blank profile. The current `Archipelago` profile has stats from M1
testing, so replace it:

1. Launch the game through r2modman with the **ROR2Challenges-Dev** profile.
2. On the title screen open **Profile**, select the old `Archipelago` profile and **delete** it.
   If the game won't delete the profile you're signed into, sign into Joshua2000B first. Every
   launch backs up all profiles, so the old one is in
   `...\ROR2Challenges-Dev\BepInEx\config\ROR2Challenges\profile_backups\`.
3. Create a new profile named exactly `Archipelago` and select it.

(Alternative: keep the old profile and set `AllowNonBlankProfile = true` under `[Dev]` in
`...\ROR2Challenges-Dev\BepInEx\config\com.ror2challenges.archipelago.cfg`. Some progressive
challenges would then start part-way done.)

## 2. Generate and host a seed

In a terminal, from the repository folder:

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 2
```

This writes a YAML, generates the seed into `tools\.seeds\<timestamp>\`, and starts the server
on port 38281. Leave the window open while you play, and use Ctrl+C to stop. If Windows asks
about network access for Python, either answer works for local play.

To continue the same seed later (progress is saved next to the zip):

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Seed tools\.seeds\<timestamp>\output\AP_<seed>.zip
```

## 3. Connect

In game, on the new `Archipelago` profile, open the console (Ctrl+Alt+`) and run:

```
ap_connect localhost:38281 Player
```

You should see `[AP] Profile bound to seed ...` and `[AP] Connected to Archipelago as Player.`
After a restart, `ap_reconnect` is enough.

## 4. What's in this seed

**Checks (15):**

| Location | How |
|---|---|
| Elite Slayer | Kill an elite |
| Advancement | Complete a teleporter event |
| Flawless | Fully charge a teleporter without getting hit |
| Commando: Godspeed | As Commando, fully charge the first teleporter in under 5 minutes |
| Huntress: Finishing Touch | As Huntress, land a killing blow with every bounce of one glaive |
| Warrior | Complete 3 stages in one run |
| Pause. | Free the survivor suspended in time |
| Learning Process | Die 5 times |
| The Basics | Discover 10 unique white items |
| Verified | Complete the first teleporter 5 times |
| Win as Commando / Huntress / Artificer / MUL-T / Bandit | Win a run as that survivor (any winning ending) |

**Items (15):** Survivors Artificer, MUL-T and Bandit; Commando's Tactical Slide; Huntress's
Ballista; item unlocks Medkit, Armor-Piercing Rounds, Backup Magazine, Tougher Times and
Crowbar; 5× Lunar Coins (5 each).

**Goal:** win with 2 different survivors (`-Goal` sets this, 1 to 5). When the goal completes,
the server releases all remaining items to you.

## 5. Things to watch for

- Challenges that are **not** in the list still complete in the challenge menu, but give nothing.
  Their rewards are Archipelago items in the full version.
- Items from the 10 checks arrive within a second or two: `[AP] Received ...`. A new survivor
  appears in character select immediately; a new skill appears after reselecting the survivor;
  an unlocked item starts dropping from your **next** run.
- Boss first kills are recorded (`[AP] First kill: ...`), but this seed has no boss locations yet.
- `ap_status` shows the connection, the check count and what you've received.
- Server window: you can type `/send Player "Survivor: MUL-T"` there to hand yourself an item for
  testing, and the server logs every check.
- Try a disconnect/reconnect in the middle of play: stop the server with Ctrl+C, finish a
  challenge, re-host with `-Seed`, then `ap_reconnect`. The challenge should be sent on
  reconnect.

## 6. Report back

Anything odd, plus (optionally) "read the log". The game log is
`...\ROR2Challenges-Dev\BepInEx\LogOutput.log` and the server log is in
`C:\Users\Joshu\Desktop\Mods\Archipelago\logs\`.
