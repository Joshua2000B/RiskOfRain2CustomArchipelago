# M10a playtest: music randomization

New seed needed (catalog `m10-1`). Music is cosmetic, so any settings work; environment shuffle
off makes it quick to see many stages.

## 1. Generate and host

```powershell
powershell -ExecutionPolicy Bypass -File tools\host_test_seed.ps1 -Slot Player -Goal 1 -Options "music_randomization: per_seed; environment_shuffle: false; dlc_survivors_of_the_void: true; dlc_seekers_of_the_storm: true; dlc_alloyed_collective: true; dlc_hallowed_concepts: true"
```

Then `every_stage` if you have time. The spoiler log (in the seed's zip) lists the `per_seed` songs;
`ap_music` in the console shows them too.

## 2. What to test

- [ ] Each stage plays a different stage song than usual, matching the spoiler log.
- [ ] Starting the teleporter switches to a (randomized) boss song.
- [ ] Commencement: the stage song is randomized, Mithrix's fight and the escape sound as usual.
- [ ] Voidling, False Son (Prime Meridian), Solus Heart (Neural Sanctum), Solus Wing and
      Shovidence sound as usual.
- [ ] A Soul-binding trial plays a boss song instead of its usual one.
- [ ] Hidden realms (Bazaar, Void Fields, Gilded Coast, ...) play randomized stage songs.
- [ ] The teleporter hint still works with the new songs.
- [ ] `every_stage`: each stage visit picks new songs; nothing changes mid-stage.
- [ ] Menus, logbook and credits music are unchanged.

## 3. Report back

Any stage that plays silence, the wrong kind of song, or a song that cuts off oddly.

## Results (2026-10-23, played by the user)

Everything worked. Repurposed Crater kept both its songs in that seed: the shuffle dealt them back
to it (about 1 in 600 for both). Stages occasionally keeping their own song is fine, so the shuffle
stays as it is.

