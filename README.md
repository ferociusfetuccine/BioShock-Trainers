# BioShock Legacy Trainers

Two unofficial Windows x64 trainers for the single-player campaigns. Use **Current Release** to download a ready-to-run ZIP. Each game folder contains the matching C# source, build script, user guide and SHA-256 checksums.

| Release | Nexus archive | Review files | Current Release |
| --- | --- | --- | --- |
| [BioShock Legacy Trainer](BioShock/) | `BioShock-Legacy-Trainer-v1.0.1.zip` | [Build](BioShock/build.cmd) · [Checksums](BioShock/SHA256SUMS.txt) · [Guide](BioShock/README.txt) | [Download v1.0.1](https://github.com/ferociusfetuccine/BioShock-Trainers/releases/download/bioshock-v1.0.1/BioShock-Legacy-Trainer-v1.0.1.zip) |
| [BioShock 2 Legacy Trainer](BioShock2/) | `BioShock-2-Legacy-Trainer-v1.0.6.zip` | [Build](BioShock2/build.cmd) · [Checksums](BioShock2/SHA256SUMS.txt) · [Guide](BioShock2/README.txt) | [Download v1.0.6](https://github.com/ferociusfetuccine/BioShock-Trainers/releases/download/bioshock2-v1.0.6/BioShock-2-Legacy-Trainer-v1.0.6.zip) |

The Nexus archive column lists the current ZIP filenames. For the original v1.0.0 source and checksums, see [BioShock](https://github.com/ferociusfetuccine/BioShock-Trainers/tree/bioshock-v1.0.0/BioShock) and [BioShock 2](https://github.com/ferociusfetuccine/BioShock-Trainers/tree/ac406ab987cbf6502d669f5a53f5dc0c6d8fdaa0/BioShock2).

## Using BioShock 2 v1.0.6

- On Steam choose **BioShock 2 Remastered**, branded **BioShock 2: Legacy Edition** in game. The reference `BioShock2HD.exe` is version 1.0.29853 from Steam build `27329463`. An identical executable is recognized in any folder. A different SHA-256 can qualify when only certain resources or packaging differ and Windows verifies the same signing certificate. The code, other data sections and layout must still match. A matching version label alone is insufficient. The separate 2010 release is unsupported.
- Use 64-bit Windows with .NET Framework 4.8 and WPF. Extract the ZIP to a writable folder outside the game directory. No installer, mod manager or specific Steam library location is required.
- Back up your saves, load the main campaign and start `BioShock 2 Legacy Trainer.exe` at the same privilege level as the game. Wait for **Connected / Build matched** or **Connected / Layout verified** before enabling controls. Use English for camera research.
- **If the trainer opens but won't connect**, click **Copy Diagnostics** while the problem is visible. Review the text and include your game store and displayed version in your report. Before connection, the trainer also tries to save `Logs\Startup-diagnostics.txt` beside the EXE. Gameplay logging is optional.
- **Using inventory mods?** A valid extended wallet refills to at most $9,999. Ammo and fuel track observed totals up to 10,000 per stack. Larger supplies can decrease normally above those amounts. An unsupported wallet leaves Money off while other validated controls remain available. Copy Diagnostics includes resource limits and specific validation failures.
- v1.0.6 passed offline campaign, mod simulation, diagnostics and panel checks. The installed reference game file was checked without launching it. No live Deep Pockets setup, other PCs, other stores or DLC were tested for this release. See the [guide](BioShock2/README.txt) and [changelog](BioShock2/Changelog.txt).

## What the trainers access

Both trainers check the game's executable and use Windows process APIs to read and change values in the running game, including health, ammunition and currency. The game can preserve changes in saves. Back up saves before testing.

### BioShock

- [LegacyTrainer.cs](BioShock/LegacyTrainer.cs) selects `BioshockHD.exe`, checks the game build and implements memory access. [NoReload.cs](BioShock/NoReload.cs) and [PlayerTiming.cs](BioShock/PlayerTiming.cs) also write gameplay values.
- [Campaign.cs](BioShock/Campaign.cs) handles the campaign interface and diagnostics. [SessionRecorder.cs](BioShock/SessionRecorder.cs) and [WindowVideo.cs](BioShock/WindowVideo.cs) implement opt-in recording of game-window video, controller input and timing information. Recordings are stored locally.

### BioShock 2

- [Compatibility.cs](BioShock2/Compatibility.cs) checks signed game files and reads optional Steam build information. New layout matches start read-only and require 13 live code checks and 12 stable campaign samples before the trainer rechecks the game and enables controls.
- [Reader.cs](BioShock2/Reader.cs) selects and validates `Bioshock2HD.exe`. [Campaign.cs](BioShock2/Campaign.cs), [NoReload.cs](BioShock2/NoReload.cs) and [Research.cs](BioShock2/Research.cs) contain the memory writes.
- [Diagnostics.cs](BioShock2/Diagnostics.cs) records the game file fingerprint, store hints and recent connection checks locally. Resource checks include limits and can show current amounts on failure. It excludes personal paths, accounts and saves. Nothing is uploaded.
- [Session.cs](BioShock2/Session.cs) applies the selected options. [GameplayLog.cs](BioShock2/GameplayLog.cs) implements optional local gameplay logging.

## Build without starting the trainers

Use 64-bit Windows with .NET Framework 4.8, including WPF and the Framework C# compiler. The game is unnecessary for compilation. From the repository root, run either command in PowerShell.

```powershell
.\BioShock\build.cmd
.\BioShock2\build.cmd
```

The scripts use the release compiler arguments and omit the original launch and development test steps. They produce `BioShock\LegacyTrainer.exe` and `BioShock2\Build\BioShock 2 Legacy Trainer.exe`. The first trainer uses the included `Ammo_Discovery_Registry.tsv` beside its EXE.

Run `.\BioShock2\check-mods.cmd` from the repository root for 117 offline compatibility assertions. It uses synthetic player and inventory data without launching or attaching to the game.

## Verify the files

Each `SHA256SUMS.txt` lists the original release ZIP first, followed by its individual files. Compare a download with the corresponding entry using `Get-FileHash -Algorithm SHA256` in PowerShell. GitHub's source ZIP is a separate archive.

Local rebuilds with the .NET Framework compiler (file version 14.8.10001.0) matched the packaged executables except for the PE timestamp and the compiler-generated module ID in binary and text form. These fields change on recompilation, so freshly built EXEs have different SHA-256 hashes.

## Credits

These unofficial fan projects are unaffiliated with 2K or the game developers. OpenAI Codex assisted with code, interfaces and documentation. The BioShock trainer embeds a banner made with OpenAI image generation.
