RAPTURE  |  BioShock 2 Legacy Trainer  |  v1.0.6
================================================

Single-player main campaign  |  Windows x64  |  .NET Framework 4.8 with WPF

On Steam choose BioShock 2 Remastered, branded BioShock 2: Legacy Edition.
The tested BioShock2HD.exe is version 1.0.29853, Steam build 27329463.
The trainer accepts the same file in any library folder. The storefront
and download site do not decide compatibility. Other stores are untested.
The original 2010 game is unsupported. Use English for camera research.

Getting started
---------------
1. Back up your saves. The game can save changed amounts, research and
   rewards through manual saves or autosaves. Steam Cloud can sync them.
2. Extract the ZIP to a folder you can write to. You can keep it outside
   the game directory. No installer, mod manager or Special K is required.
3. Start Legacy Edition and load a main campaign save.
   Run "BioShock 2 Legacy Trainer.exe" under the same Windows account
   and privilege level as the game.
4. Use Alt+Tab to reach the trainer. Wait for Connected / Build matched
   or Connected / Layout verified. Check the values and turn on the
   switches you want. All start off.
5. Click All off or close the trainer to stop new changes. This cannot undo
   changes already made. To uninstall, close the trainer and remove its
   extracted files. Keep any gameplay logs you want.

Upgrading? Close the old trainer, run v1.0.6 and select your
controls again. Turn on Accelerated Research while the camera is idle.

Automatic game detection
------------------------
You can start the trainer before or after launching the game. It looks
for BioShock2HD.exe, checks the file and running code, and waits for a
stable campaign player. At a loading screen, follow the game's prompt to
continue. No build number or hash needs to be entered. Controls start off.

Supported shows the reference release. Detected shows the installed
Steam build when its matching library manifest is readable. Copy
Diagnostics includes the installed Windows depot manifest ID when
available. Neither ID is personal. Missing Steam metadata does not
block a matching executable. A matching build ID alone is insufficient.

What if the game EXE has a different SHA-256?
--------------------------------------------
The trainer checks automatically. You can see the result under Detected.

* Exact match means the whole game file matches the tested release.
* Signed image match allows a narrow change in signing metadata.
* Signed layout match allows certain differences in non-executable
  resources, timestamp, checksum, signing metadata and packaging. The
  executable code, other data sections and section layout must still
  match the tested release. Changed code needs separate support.

For both signed matches, Windows must verify the game signature using
local trust data and the signing certificate must match the reference.
The trainer never learns or approves an unknown file just from its name,
version, Steam ID or a hash that someone sends you.

For a layout match, the trainer starts with read-only access. It checks
13 locations in the running game and waits for 12 consecutive valid
samples with the same player, inventory owner and capacities. It then
rechecks the file, loaded code and campaign before enabling controls.
It repeats this process after a detected load, including when Resume
after loads is on. Each control keeps its own checks during play.

If the trainer opens but will not connect
----------------------------------------
You do not need to build anything. Use the ready-to-run release ZIP.
Look at Supported and Detected near the top of the window. Click Copy
Diagnostics while the issue is visible. Review the text before posting
it with your game store, displayed version and whether you can move in
the main campaign. You can do this before connecting, with logging off.

* Waiting for BioShock 2 means no BioShock2HD.exe was found. Check the
  edition in your library. If multiple games are detected, keep one open.
* Game access denied means Windows blocked access. Run both programs as
  the same user at the same privilege level. Keep security protections on.
* Unrecognized game build means the file did not pass the compatibility
  checks. Even matching version labels can hide different programs.
  Send the report for review. Do not rename or replace the game EXE.
* Publisher unverified means the layout matched but the trainer could
  not confirm the reference certificate and Windows signature locally.
  Controls stay off. Keep security protections on and send the report.
* Loaded game code differs means the file matched but a check in memory
  failed. Controls stay off. Include any active mods in your report.
* Waiting for campaign data can occur in menus or while loading. Wait
  until you can move. If it persists, copy the report at that point.

If the window never appears, check Logs\Startup-diagnostics.txt beside
the EXE. A launch that reaches trainer startup replaces this file and
updates it on connection changes. Check the file date to avoid sending
an older report. If Windows or the runtime prevents startup there may be
no new file. Report the exact message, Windows version and ZIP filename.

The startup report contains the trainer version, game file size and
SHA-256 when available, Steam build and depot manifest IDs when available,
the numeric Version.ini change number, SDK hints, error codes and up
to 12 recent status changes. Resource checks include health, EVE and
wallet limits when available. A rejected player check can also include
current health, EVE, balance and ADAM. A wallet problem can include the
balance. Review these numbers before sharing. The report omits user
names, install paths, account IDs and saves.
Nothing is uploaded. If writing fails, Copy Diagnostics still works in
memory when the clipboard is available. Start log is separate and optional.

Playing with inventory mods
---------------------------
A wallet limit above $9,999 used to trigger "Waiting for a living player".
Once the game and player pass validation, v1.0.6 checks Money separately.
The trainer reads the game's values without identifying or changing
installed mods. It does not change any capacity.

* Unlimited Money refills to the lower of the wallet limit and $9,999.
  For example, a $65,535 wallet with $15 refills to $9,999. A balance
  of $20,000 is left alone until it falls below $9,999.
* Wallet limits must be positive signed 32-bit integers. A zero limit,
  an out-of-range limit or a balance above the limit disables Money.
  Its row explains why. Other validated controls can still be used.
  If the wallet changes mid-session, check the row and re-enable Money
  once valid. A pending Money switch is cleared on an invalid wallet.
* Ammo and fuel counts through 2,147,483,647 are read exactly. Each
  recognized positive stack tracks its own highest observed total up
  to 10,000. Usual minimums still apply. A stack of 65,535 can decrease
  normally until it drops below 10,000. No upper limit is written to
  the game. No Reload still requires a supported magazine and reserve.
* Invalid ammo quantities or damaged inventory data suspend inventory
  actions. Signed layout verification still requires a valid inventory.
  Death, an invalid health or EVE reading or limit, and invalid ADAM
  prevent control activation. Owner and write verification still apply.

If you encounter a problem, leave all switches off and use Copy Diagnostics
when you can move in the main campaign. Include the Resource checks line,
your active mods and exact symptom. If testing a particular control, use
Start log, reproduce the issue, press Mark and Stop log. Review the log
before sharing. Avoid enabling two tools that refill the same resource.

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

Unlimited ADAM keeps at least 500 ADAM. Unlimited Money refills to the
wallet limit or $9,999, whichever is lower. You need enough for each
purchase.

Unlimited Ammo/Fuel tracks up to 10,000 units of each recognized ammo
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
result or camera error. CONNECTION records build checks and status changes.
Gameplay logging starts off.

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

The reference file is 35,681,048 bytes. Its SHA-256 is
4ED92C550254A0D31822E3EDB0D65B838DD5BDF1A23FA20E5003BEAF59B384A0
This SHA-256 identifies the game EXE. The trainer EXE and ZIP have
separate checksums. All paths require the expected game filename,
at least six checks in memory and a validated campaign player.

v1.0.6 passed 579 campaign, 117 mod compatibility and 105 diagnostic
assertions on one Windows PC. Tests used synthetic player data and
inventories, the installed reference game file for identification, 35
offscreen interface renders, and two replays of 2,170 EVE decreases.
All seven switches start off. These checks did not launch the game.

The Deep Pockets scenario was simulated. Its actual in-game values and
interactions with other mods remain unverified. A second PC, other stores,
other signed game variants and DLC have not been tested for v1.0.6.

Earlier v1.0.5 gameplay testing on the reference Steam installation
included refills and magazine transfers in Inner Persephone. Research
was already complete. An earlier exit stalled during loading. A later
test exited normally. These observations apply to the prior release.

This is an unofficial fan tool. OpenAI Codex generated the trainer code
and interface under human direction and helped write this documentation.
