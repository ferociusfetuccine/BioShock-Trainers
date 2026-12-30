RAPTURE  |  BioShock 2 Legacy Trainer  |  v1.0.2
================================================

Single-player main campaign  |  Windows x64  |  .NET Framework 4.x with WPF

Use the Steam library entry BioShock 2 Remastered. The game window says
BioShock 2: Legacy Edition. This release checks for Bioshock2HD.exe from
Steam build 27329463 (game version 1.0.29853). The separate 2010 game and
other executable builds are unsupported. Use English for camera research.

Getting started
---------------
1. Back up your saves. The game can save changed amounts, research and
   rewards through manual saves or autosaves. Steam Cloud can sync them.
2. Extract the ZIP to a folder you can write to. You can keep it outside
   the game directory. No installer, mod manager or Special K is required.
3. Start the game in Steam and load a main campaign save.
   Run "BioShock 2 Legacy Trainer.exe" under the same Windows account
   and privilege level as the game.
4. Use Alt+Tab to reach the trainer. Wait for Connected / Build matched,
   check the values and turn on the switches you want. All start off.
5. Click All off or close the trainer to stop new changes. This cannot undo
   changes already made. To uninstall, close the trainer and remove its
   extracted files. Keep any gameplay logs you want.

Upgrading? Close the old trainer, run v1.0.2 and select your
controls again. Turn on Accelerated Research while the camera is idle.

Campaign controls
-----------------
Unlimited Health and Unlimited EVE follow capacity upgrades. Refills happen
between game updates. A lethal hit or automatic EVE injection can happen
before the next refill.

For continuous plasmid use, leave Unlimited EVE on. If EVE falls during
the checks before a refill, the trainer takes a fresh reading and can
retry once immediately. It checks the player and capacity again. If EVE
is still changing, the trainer checks again on the next update. The same
logic applies across plasmids and needs no extra switch.

Unlimited ADAM keeps at least 500 ADAM. Unlimited Money refills to at least
your base wallet limit. You still need enough for each purchase.

Unlimited Ammo/Fuel maintains the total supply of each recognized ammo
type you have. Pick up missing types first. Hold attack to consume drill
fuel. Tapping attack swings the drill.

No Reload tops up the equipped magazine from reserve. By itself it still
uses ammunition. Enable both ammo switches to maintain the total as well.
It supports the Rivet Gun, Machine Gun, Shotgun, Speargun and Launcher.
It waits on the drill, research camera and single-shot Hack Tool.

If the magazine is empty, reload once. After a capacity upgrade, let the
game fill the magazine once. Switching ammo can play a reload animation.
If a loaded count looks unusual, change ammo types. The game HUD can show
the count just before a top-up. Check the trainer's counter or gameplay log.

Accelerated Research aims for the next level per scored recording. Enable
it with the camera idle, film a fresh subject, earn points and let the film
finish before loading a save. Very short films may be missed. A request
already sent can take effect even after switching off. Use Progress to
check the nine categories and the game screen to confirm rewards.

If the weapon list or camera disappears during play, Accelerated Research
stays selected in amber. It waits for a valid idle camera before resuming.
Let any interrupted recording finish and start a fresh one. You can switch
off the amber control to cancel. If a level request was already sent and
its result cannot be verified, research switches off to avoid repeating it.
Check your progress before enabling it again. Once all nine categories are
complete, the switch turns off automatically.

Loads and logging
-----------------
Resume after loads is optional. It applies your selections to ANY campaign
save you open in the same game session, including the currency minimums.
Amber means waiting for valid data. Check the panel after a transition.
All off clears pending selections and disables resume.

Start log records locally in the Logs folder beside the EXE. Mark adds a
timestamp and inventory snapshot. Stop log writes the summary. Open logs
opens the folder. REFILL records a verified inventory or resource refill.
NO RELOAD records a verified magazine transfer. Search for WAIT and AUTO
RESUME to see pauses and recovery. RESEARCH UNVERIFIED flags an uncertain
result or camera error. Logging starts off.

Reading the EVE log
-------------------
EVE RETRY shows the check stage and the EVE readings. A drop before a
write can trigger a fresh attempt. A drop after a confirmed target can
also trigger a recheck if EVE is still above its starting value.
EVE RETRY END reports the outcome. Only a fully verified refill counts
toward REFILL. EVE SUMMARY separates refills, retries and mismatches.

UNVERIFIED shows the check stage, values and miss count. Three unresolved
mismatches for the same resource stop the controls. EVE retries do not
add to or erase that count. If this happens, pause the game, check that
the trainer has reconnected and review your values before re-enabling.
To report a problem, use Mark before holding a plasmid and after release.
Include its name and level in your report. The log cannot identify it.

Compatibility and testing
-------------------------
The trainer reads and changes the running game's memory. It does not edit
game files or save files directly. If the build is rejected, check your
game version. Keep only one copy of the game and trainer open.

This release passed 579 offline checks, panel tests and two simulations
using 2,170 recorded EVE decreases. The timing of the extra decreases was
simulated because earlier logs did not record the check stage.

On one PC, the player tested continuous use of Electro Bolt 3, Incinerate 3
and Winter's Blast 3 in that order. The trainer logged 1,715 verified EVE
refills. All 74 retries recovered, with no verification warnings during
those holds. Plasmid names come from the player's test sequence.

Earlier live tests on one PC covered 15 firearm ammo types and a same-save
reload. Camera recovery during an interruption is simulation-tested only.
Other PCs, DLC, full campaign playthroughs, level travel and individual
research rewards have not been verified for this release.

This is an unofficial fan tool. OpenAI Codex generated the trainer code
and interface under human direction and helped write this documentation.
