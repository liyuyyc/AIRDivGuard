# AIRDivGuard

[![GitHub Actions](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml/badge.svg)](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml) [![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

AIRDivGuard is a portable, process-level debugger for Windows that fixes fixed-position crashes in *HenryStickmin* (Henry Stickmin Collection) caused by an integer overflow inside Adobe_AIR.dll. It uses Vector Exception Handling (VEH) to intercept the overflow at runtime and corrects the implicit dividend EDX:EAX so the game continues without modifying any game binary.

## Features

- **Targeted fix only** — patches the crash path in `Adobe_AIR.dll` without altering game files or redistributing copyrighted content.
- **Portable & process-level** — no installation; drop into the game directory and run.
- **Multiple launch modes** — IFEO (Image File Execution Options) association, Steam launch options, or manual attachment.
- **No kernel or driver requirements** — runs entirely in user mode via VEH.
- **Open-source** — fully transparent source code under MIT.

## Chinese Localization Pack (Optional)

This section documents a **community-made Simplified Chinese localization (fan translation) of the game** *HenryStickmin Collection*. It is not part of this project: AIRDivGuard only fixes the crash and does not provide, take part in, or maintain any localization content.

- Name: 地狱烤炉汉化 (Hell's Oven fan translation)
- Download: https://pan.quark.cn/s/1b52414f04c9?pwd=iYS9
- Password: iYS9
- Usage: extract the archive into the game installation directory and follow the instructions bundled with the pack.

The localization is produced by a third party; its copyright and maintenance belong to the original author. This project makes no guarantee regarding its availability or safety.

## Quick Start

1. Download or clone this repository.
2. Copy `AIRDivGuard.exe` into your game directory (e.g., `<game root>`).
3. Choose a start method:
   - **IFEO**: place `AIRDivGuard.exe` and `AIRDivGuard.cmd` in the same directory (recommended: game root), then double-click `AIRDivGuard.cmd` → select **Option 1** ("建立关联启动"); this script is optional — skip it if you use Steam launch options instead.
   - **Steam Launch Option**: `AIRDivGuard.exe` **must reside in the game root directory** (alongside `HenryStickmin.exe`); otherwise the path check fails and the game is launched as a passthrough without the fix. Then add `"<game root>\AIRDivGuard.exe" %command%` to the game's launch options.
   - **Manual**: place `AIRDivGuard.exe` next to the game executable and double-click it.
4. Verify that the previously reproducible crash location now proceeds normally.

## Architecture Overview

The crash occurs when the integer division routine (`div ebx`) inside `Adobe_AIR.dll` receives an incorrect implicit dividend EDX:EAX, raising `STATUS_INTEGER_OVERFLOW` (0xC0000095). AIRDivGuard does not patch the DLL on disk. Instead it:

1. Attaches VEH callbacks into the target process using Windows debugging APIs.
2. Intercepts `STATUS_INTEGER_OVERFLOW` exceptions raised by the division instruction.
3. Corrects EDX:EAX before resuming execution, allowing the routine to complete safely.

This design keeps the game binary untouched while neutralizing the specific defect that triggers the crash.

## Usage

| Mode | How |
|------|-----|
| IFEO | Run `AIRDivGuard.cmd` → select **Option 1** ("建立关联启动") from its menu to register the debugger automatically (requires admin). |
| Steam | `AIRDivGuard.exe` must sit in the game root next to `HenryStickmin.exe`, then right-click the game in Library → Properties → General → Launch Options: `"<game root>\AIRDivGuard.exe" %command%`. |
| Manual | Place `AIRDivGuard.exe` next to the game executable and double-click it. |

## License

MIT License — see [LICENSE](LICENSE) for details.
