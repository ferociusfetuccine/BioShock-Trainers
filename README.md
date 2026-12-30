# BioShock Legacy Trainers

Source for the v1.0.0 Nexus Mods releases of two unofficial Windows x64 utilities for the single-player campaigns. Each folder contains the C# source, resources, a build script, the packaged user guide and SHA-256 checksums.

| Release | Nexus archive | Review files | Current Release |
| --- | --- | --- | --- |
| [BioShock Legacy Trainer](BioShock/) | `BioShock-Legacy-Trainer-v1.0.0.zip` | [Build](BioShock/build.cmd) · [Checksums](BioShock/SHA256SUMS.txt) · [Guide](BioShock/README.txt) | [Download v1.0.0](https://github.com/ferociusfetuccine/BioShock-Trainers/releases/download/bioshock-v1.0.0/BioShock-Legacy-Trainer-v1.0.0.zip) |
| [BioShock 2 Legacy Trainer](BioShock2/) | `BioShock-2-Legacy-Trainer-v1.0.0.zip` | [Build](BioShock2/build.cmd) · [Checksums](BioShock2/SHA256SUMS.txt) · [Guide](BioShock2/README.txt) | — |

## What the trainers access

Both trainers check the game's executable and use Windows process APIs to read and change values in the running game, including health, ammunition and currency. The game can preserve changes in saves. Back up saves before testing.

### BioShock

- [LegacyTrainer.cs](BioShock/LegacyTrainer.cs) selects `BioshockHD.exe`, checks the game build and implements memory access. [NoReload.cs](BioShock/NoReload.cs) and [PlayerTiming.cs](BioShock/PlayerTiming.cs) also write gameplay values.
- [Campaign.cs](BioShock/Campaign.cs) handles the campaign interface and diagnostics. [SessionRecorder.cs](BioShock/SessionRecorder.cs) and [WindowVideo.cs](BioShock/WindowVideo.cs) implement opt-in recording of game-window video, controller input and timing information. Recordings are stored locally.

### BioShock 2

- [Reader.cs](BioShock2/Reader.cs) selects and validates `Bioshock2HD.exe`. [Campaign.cs](BioShock2/Campaign.cs), [NoReload.cs](BioShock2/NoReload.cs) and [Research.cs](BioShock2/Research.cs) contain the memory writes.
- [Session.cs](BioShock2/Session.cs) applies the selected options. [GameplayLog.cs](BioShock2/GameplayLog.cs) implements optional local logging.

## Build without starting the trainers

Use 64-bit Windows with .NET Framework 4.8, including WPF and the Framework C# compiler. The game is unnecessary for compilation. From the repository root, run either command in PowerShell.

```powershell
.\BioShock\build.cmd
.\BioShock2\build.cmd
```

The scripts use the release compiler arguments and omit the original launch and development test steps. They produce `BioShock\LegacyTrainer.exe` and `BioShock2\Build\BioShock 2 Legacy Trainer.exe`. The first trainer uses the included `Ammo_Discovery_Registry.tsv` beside its EXE.

## Verify the files

Each `SHA256SUMS.txt` lists the original release ZIP first, followed by its individual files. Compare a download with the corresponding entry using `Get-FileHash -Algorithm SHA256` in PowerShell. GitHub's source ZIP is a separate archive.

Local rebuilds with the .NET Framework compiler (file version 14.8.10001.0) matched the packaged executables except for the PE timestamp and the compiler-generated module ID in binary and text form. These fields change on recompilation, so freshly built EXEs have different SHA-256 hashes.

## Credits

These unofficial fan projects are unaffiliated with 2K or the game developers. OpenAI Codex assisted with code, interfaces and documentation. The BioShock trainer embeds a banner made with OpenAI image generation.
