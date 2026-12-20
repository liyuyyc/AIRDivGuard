---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: fd71b50614e88cee2d6c8fbda0691c54_14abc280fc5911f19b6352540072b1e8
    ReservedCode1: NrCArg1svN2/xQ8gevizWiirUWhBxGBw5tpNtZrvc6a26iHq7wfAIEtFKyr6DEb9TC/bvHNuVfQLa+QZQ/cufd1vTtos0R19Tla5WOUhJsbfjS59+QVBsHChbm851QeIRgq4UQ+Li47xgJ+t4BCoUJg5xBcty4ckvuXFnQwy+fD1YV/naLMgS/eXPbI=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: fd71b50614e88cee2d6c8fbda0691c54_14abc280fc5911f19b6352540072b1e8
    ReservedCode2: NrCArg1svN2/xQ8gevizWiirUWhBxGBw5tpNtZrvc6a26iHq7wfAIEtFKyr6DEb9TC/bvHNuVfQLa+QZQ/cufd1vTtos0R19Tla5WOUhJsbfjS59+QVBsHChbm851QeIRgq4UQ+Li47xgJ+t4BCoUJg5xBcty4ckvuXFnQwy+fD1YV/naLMgS/eXPbI=
---

# AIRDivGuard

[![GitHub Actions](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml/badge.svg)](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml) [![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

AIRDivGuard is a portable, process-level debugger for Windows that fixes fixed-position crashes in *HenryStickmin* (Henry Stickmin Collection) caused by an integer overflow inside Adobe_AIR.dll. It uses Vector Exception Handling (VEH) to intercept the overflow at runtime and corrects the implicit dividend EDX:EAX so the game continues without modifying any game binary.

## Features

- **Targeted fix only** — patches the crash path in `Adobe_AIR.dll` without altering game files or redistributing copyrighted content.
- **Portable & process-level** — no installation; drop into the game directory and run.
- **Multiple launch modes** — IFEO (Image File Execution Options) association, Steam launch options, or manual attachment.
- **No kernel or driver requirements** — runs entirely in user mode via VEH.
- **Open-source** — fully transparent source code under MIT.

## Quick Start

1. Download or clone this repository.
2. Copy `AIRDivGuard.exe` into your game directory (e.g., `<game root>`).
3. Choose a start method:
   - **IFEO**: run `AIRDivGuard.cmd` → select **Option 1** ("建立关联启动") from its menu to register the debugger automatically.
   - **Steam Launch Option**: add `"C:\path\to\AIRDivGuard.exe" %command%` to the game's launch options.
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
| IFEO | Run `regedit` → `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\<game_exe>` → set `Debugger` = full path of `AIRDivGuard.exe`. |
| Steam | Right-click the game in Library → Properties → General → Launch Options: `-debugger "C:\path\to\AIRDivGuard.exe"`. |
| Manual | Start the game, then execute `AIRDivGuard.exe --attach <pid>` from an elevated command prompt. |

## License

MIT License — see [LICENSE](LICENSE) for details.
