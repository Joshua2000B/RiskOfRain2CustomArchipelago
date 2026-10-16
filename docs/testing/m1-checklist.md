# M1 in-game test checklist

Tests the client spike: challenge interception, unlock granting, boss and win tracking, and stage
blocking, all without an Archipelago server. Use the r2modman profile **ROR2Challenges-Dev**
and the in-game profile **Archipelago**.

The in-game console opens with **Ctrl + Alt + `** (backtick). Our chat lines start with
**[AP]**. The full log is `<dev profile>\BepInEx\LogOutput.log`; search for
`Archipelago Challenges`.

Already verified automatically (2026-10-15): startup backups, the profile name gate,
`ap_status`, `ap_grant`/`ap_unlocks`/`ap_dev_reset` from the main menu, and that non-challenge
unlockables are refused by `ap_grant`.

## 1. Safety

- [ ] Launch, then run `ap_status` in the console. It should print the active `Archipelago`
      profile and a backup folder.
- [ ] Switch to your main profile (**Joshua2000B**) from the title screen and run `ap_status`.
      It should say the mod is inactive. Switch back to **Archipelago**.
- [ ] Throughout testing, no Steam achievement popups should appear.

## 2. Unlock granting (lobby)

- [ ] Open the singleplayer character select. Only the default survivors should be available
      (Commando, Huntress, Railgunner, Seeker, Operator, Enforcer).
- [ ] With character select still open, run `ap_grant Characters.Mage`. **Does Artificer become
      selectable right away?** (Answers design check #1.) If not, does it after backing out and
      re-entering character select?
- [ ] Run `ap_grant Skills.Huntress.Snipe` and check that Ballista appears in Huntress's loadout.

## 3. Challenge interception (play one or two runs as Commando)

- [ ] Kill an elite → `[AP] Challenge complete: Elite Slayer`. This one is **server-tracked**, so
      it tests that path.
- [ ] Finish the first teleporter → `[AP] Challenge complete: Advancement`.
- [ ] Run `ap_unlocks`. It must **not** list `Items.Medkit` or `Items.BossDamageBonus`: the
      vanilla rewards are suppressed.
- [ ] The teleporter boss kill prints `[AP] First kill: <boss>` (only the first time per boss).
- [ ] Look at the in-game Challenges menu (Logbook, or the main menu Challenges tab). Completed
      ones should show as complete, and Artificer's challenges should be visible after the
      `ap_grant` above.

## 4. Persistence

- [ ] Quit and relaunch. `ap_status` still shows the challenges and boss kills.
- [ ] Finish a first teleporter again. There should be **no** second "Advancement" message,
      which shows completed challenges don't get their trackers back.

## 5. Mid-run unlock (design check #2)

- [ ] During a run, run `ap_grant Items.Clover`. Expected: logged and announced, but 57 Leaf
      Clover only starts dropping **next run** (drop tables are fixed when the run starts).
      Report whether anything errors.

## 6. Stage blocking

- [ ] Run `ap_dev_block golemplains golemplains2 blackbeach blackbeach2 snowyforest village villagenight lakesnight`.
      Start several runs: each should start on **Verdant Falls** (the only stage 1 left).
- [ ] Run `ap_dev_unblock all`.

## 7. Win recording (optional, long)

- [ ] Win a run any way you like. You should see `[AP] Win recorded: <Survivor> via <ending>`.

## 8. Clean up

- [ ] Run `ap_dev_reset confirm`, then restart the game. The Archipelago profile is back to
      blank.

## What to send back

The checkbox results, plus the `Archipelago Challenges` lines and any exceptions from
`LogOutput.log` (or just tell me to read the log myself).

## Results (2026-10-15, played by the user)

All sections passed, with no crashes or errors.

| # | Result |
|---|---|
| 1 | `ap_status` works on the Archipelago profile and reports inactive on the main profile. |
| 2 | **Survivors unlock live**: Artificer became selectable immediately. **Skills need a reselect**: Ballista appeared after toggling off Huntress and back. |
| 3 | Elite Slayer (server-tracked), Commando: Godspeed and Advancement all reported. The boss first kill was reported. Vanilla rewards were suppressed: no Commando skill appeared, and `ap_unlocks` listed only the granted items. |
| 4 | Progress persisted across a relaunch, and completed challenges did not fire again. |
| 5 | Mid-run `ap_grant` worked and was announced. |
| 6 | Three runs in a row started on Verdant Falls while blocked; unblocking restored variety. |
| 7 | Obliteration recorded as a win (`Commando (ObliterationEnding)`), tested with a debug-console mod. |
| 8 | Reset cleared AP progress and unlocks. **Progressive challenges kept partial progress** (e.g. "The Basics"), because lifetime stats and discoveries belong to the profile, not to the mod. A truly fresh state needs a new blank profile. Binding (M2) therefore requires a blank profile. |
