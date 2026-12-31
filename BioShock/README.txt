LEGACY TRAINER  /  BioShock: Legacy Edition  /  v1.0.1
Steam single-player campaign  |  Windows x64

BEFORE YOU PLAY

Make a separate manual save and keep a backup. The trainer changes values
in the running game. BioShock can save those changes and Steam Cloud can
sync them. Turning a switch off stops future changes. It does not roll
back purchases, research progress or inventory changes.

REQUIREMENTS

* Steam edition of BioShock: Legacy Edition (App ID 409710).
  The primary target is build 27327739, running as BioshockHD.exe.
  The trainer also recognizes build 27242374 with limited features.
  Use the primary build for the full set of controls.
* 64-bit Windows 10 (1903 or later) or Windows 11, with Microsoft
  .NET Framework 4.8 or later.
* The optional recorder uses Direct3D 11, Windows Graphics Capture and
  Media Foundation with H.264 support. Allow 300 MB of free space for
  recording. The recorder is optional for all gameplay features.

The trainer checks the game executable's size and SHA-256 when connecting.
An unknown or modified executable may be refused, including after an
update. Other storefronts, the original 2007 game, BioShock 2 and
BioShock Infinite are outside the supported configuration.

This release is unsigned. It reads and changes memory in the running
game. If a security tool warns you, stop and check the source and
published SHA-256 hashes. Keep security protections enabled.

INSTALL AND CONNECT

1. Choose Manual Download. Extract the entire ZIP into a writable folder
   outside the game directory. No installer or mod manager is needed.
2. Open the extracted BioShock Legacy Trainer folder. Keep these together.

   LegacyTrainer.exe              Standalone trainer
   Ammo_Discovery_Registry.tsv    Read-only labels for Discovery
   README.txt                     This guide

3. Start BioShock through Steam. Load your separate save and pause once
   you can control your character. Run only one game and one trainer.
4. Open LegacyTrainer.exe and click Connect. Expand the connection row
   to check the detected build. Compare the displayed balances with the
   pause menu. If they disagree, disconnect and check the loaded save.
5. For ammo, No Reload, materials, film or tools, click Find Inventory
   while paused. Let the scan finish. A grey switch usually means the
   player, item or weapon has not yet been verified.
6. Click a switch to enable it. Click a row name or arrow to see its
   values, settings and warnings. Changes apply without a confirmation
   dialog. Resume the game when ready.

Use the links at the bottom, mouse wheel or Page Up and Page Down to
move between sections. Ctrl+Home and Ctrl+End jump to the top and bottom.
A gold exclamation mark means there is a warning in the expanded row.

QUICK GUIDE TO THE 12 SWITCHES

Health and EVE
  Refill to the current verified capacity. Health can still reach zero
  between checks. The trainer cannot revive a dead character.

Money and ADAM
  Open each row to change its target. Unlimited maintains a positive
  minimum and keeps larger balances. Set Money ($0-500) and Set ADAM
  (0-3,360) replace the balance once and can lower it immediately.

Unlimited Ammo and No Reload
  Unlimited Ammo replenishes eligible ammo totals. You can still reload
  normally. Have at least two rounds of a type to begin replenishing.
  A depleted type may need another pickup. Partial coverage is normal
  when you do not own every weapon or ammo type.

  No Reload tops up the equipped magazine from reserve. Use it alone
  if you still want each shot to cost ammo. Turn both switches on to
  maintain eligible totals and top up the magazine together.

  Equip a loaded firearm. The trainer waits during weapon changes and
  skips the wrench and camera. Ammo switching can play a reload animation.
  If the magazine empties between checks, reload once. The game HUD may
  lag behind the loaded and reserve counts shown in the expanded row.
  No Reload stops when the reserve runs out. It does not unlock weapons.
  The chemical thrower and crossbow still need live testing.

Crafting Materials, Camera Film and Auto-Hack Tools
  Ordinary materials you own refill to at least 10. Empty stacks and
  quest items stay unchanged. Start with at least two frames of film or
  one Auto-Hack Tool. Tools replenish to at least two. Allow time for a
  refill between uses.

Instant Maximum Research
  Switch on before taking a valid research photo. Leave the grade screen
  visible for at least two seconds. Expand Research to check the subject.
  The feature works through a photo, so it won't complete every subject
  just by being turned on.

Unlimited Hacking Time and Disable Security Alarms
  Hacking slows the initial delay and pipe flow for newly opened puzzles.
  Choose 5x, 20x (default) or 100x and wait for Ready before opening a
  machine. Time remains finite. Already open puzzles keep their timing.
  Switch off before saving to avoid saving modified timing values.

  If the row offers Use saved 20x timing, choose it only if you saved
  with this trainer at 20x and know the original speeds were 1 and 1.5.
  On switch-off or disconnect the trainer restores those speeds. Close
  the row to leave the saved values alone if you are unsure.

  Alarm suppression targets player alarms. A brief sound can still play.
  Scripted sequences may behave differently.

CHANGING SAVES, UPDATING OR REMOVING

* While the current character is loaded, choose All off before loading
  another save, starting a new game or exiting. This also clears the scan
  and stops recording, discovery and automatic recovery.
* Open the connection row and choose Disconnect. If the trainer reports
  unverified cleanup, restart BioShock before using the trainer again.
* Optional Level Recovery can resume active switches after a level
  change. It starts off. Keep it off when manually loading another save.
* For an update, close the old trainer first and extract to a fresh folder.
  To uninstall, close the trainer, keep any logs or clips you want and
  remove its folder. The trainer installs nothing in the game directory.

TROUBLESHOOTING AND PRIVACY

Connection unavailable
  Check for a single running copy of the Steam game, a loaded character
  and a supported build. A different executable needs a compatible trainer
  release. The build printed before connecting is the target build.

Inventory or a switch unavailable
  Pause, run Find Inventory again and expand the row. If the required
  item is missing, acquire it first. Keep the trainer off if values look
  wrong. Avoid running other trainers that change the same values.

Built-in log viewer
  Click Logs at the bottom, then View logs. Choose Inventory, Discovery,
  Hacking, Security or Performance. Open Discovery Log in the expanded
  Discovery row goes straight to that log. A connection is optional.
  Opening the viewer leaves monitoring and recording settings unchanged.

  Press F5 for the latest entries. Older and Newer move through the
  current snapshot. Ctrl+F searches this page, F3 selects the next match,
  Ctrl+C copies selected text, and Esc closes the viewer. A log can be
  empty until you use its feature. If a log is busy, try F5 again later.

Diagnostics and optional recording
  Diagnostic text files can appear beside the trainer. If that directory
  is unavailable the inventory log can go to the Windows temporary folder.
  Discovery adds local diagnostic details and any notes you enter.

  Start Recording is opt-in. It captures silent video of the focused game
  window, visible overlays, Xbox-style controller input and timing events
  for up to five minutes. Capture pauses when the game loses focus. Files
  are stored locally in Recordings. Nothing is uploaded automatically.
  Review any logs and clips before sharing them.

For a bug report, include the trainer version, detected build, level,
switch, steps and exact message. For ammo issues, include the equipped
weapon, ammo type and loaded/reserve counts.

Unofficial fan utility. No affiliation with 2K or the game developers.
