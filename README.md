<p align="center">
  <img src="src/CrispCalc/Assets/CrispCalc-256.png" alt="CrispCalc Icon" width="128" />
</p>

<h1 align="center">CrispCalc</h1>

<p align="center">
  <strong>The ultra-lightweight, native Windows 11 calculator replacement built for speed and zero bloat.</strong>
</p>

<p align="center">
  <sub>Fork of <a href="https://github.com/silasnetwin/CrispCalc">silasnetwin/CrispCalc</a> by Silas.</sub>
</p>

<p align="center">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white" />
  <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-0C54C2?logo=windows&logoColor=white" />
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4?logo=windows11&logoColor=white" />
  <a href="https://github.com/syphon161/CrispCalc/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/syphon161/CrispCalc/actions/workflows/ci.yml/badge.svg" /></a>
  <img alt="Tests" src="https://img.shields.io/badge/tests-76%20passing-2ea44f" />
  <img alt="Binary Size" src="https://img.shields.io/badge/binary-~0.67%20MB-00A67E" />
  <img alt="License" src="https://img.shields.io/badge/license-MIT-2ea44f" />
</p>

<p align="center">
  <a href="https://silasnet.win">Website</a> •
  <a href="#screenshots">Screenshots</a> •
  <a href="#features">Features</a> •
  <a href="#architecture">Architecture</a> •
  <a href="#build--publish">Build & Publish</a>
</p>

---

## Screenshots

<table>
  <tr>
    <td align="center" width="33%">
      <img src="docs/screenshots/standard.png" alt="CrispCalc Standard Mode" width="100%" /><br/>
      <sub><b>Standard</b></sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/screenshots/programmer.png" alt="CrispCalc Programmer Mode" width="100%" /><br/>
      <sub><b>Programmer</b></sub>
    </td>
    <td align="center" width="33%">
      <img src="docs/screenshots/graph.png" alt="CrispCalc Graph Mode" width="100%" /><br/>
      <sub><b>Graphing</b></sub>
    </td>
  </tr>
</table>

---

## Why CrispCalc?

CrispCalc is a native Windows calculator built with **C# / .NET 8 / WPF** and a clean MVVM architecture. It focuses on the things that matter: fast startup, a tiny distributable, precise math, and a modern Windows 11 look without third-party UI bloat.

### Highlights

| | |
|---|---|
| **Tiny native binary** | **~0.67 MB** framework-dependent single-file `.exe` (Win-x64, ReadyToRun). |
| **Windows 11 Fluent feel** | Native WPF + DWM dark backdrop / Mica-style integration, rounded corners, clean dark UI. |
| **High-precision engine** | Custom Shunting-Yard expression parser using `decimal` arithmetic (no `0.1 + 0.2 = 0.30000000000000004` surprises). |
| **All-in-one powerhouse** | Standard, Scientific, Programmer, Graphing, 8 Unit Converters, and Date Calculator in one app. |
| **Windows-first UX** | Always-on-Top compact overlay, single-instance instant wake, full keyboard & clipboard support, persistent settings. |

## Why not the default Windows Calculator?

| | CrispCalc | Default Windows Calculator |
|---|---|---|
| **Binary / footprint** | ~0.67 MB framework-dependent single-file EXE | UWP/AppX package with larger system footprint |
| **Startup feel** | Native WPF app, ReadyToRun publish, single-instance instant wake | Heavier app shell / Store app model |
| **Math engine** | Custom decimal parser (Shunting-Yard) for precise decimal results | General-purpose calculator behavior |
| **Power modes** | Standard, Scientific, Programmer, Graphing, Converters, Date Calc in one native app | Multiple modes, but different UX/perf profile |
| **Stack** | Open-source C# / .NET 8 / WPF, easy to hack and extend | Closed-source system app |

## Features

### Standard & Scientific
- Standard calculator workflow with history, memory (`MC/MR/M+/M-/MS`), percent, sign toggle, and keyboard-first input.
- Scientific mode with `DEG / RAD / GRAD`, `2nd` function toggle, trig/inverse trig, powers, roots, logs, factorial, constants (`π`, `e`), and parentheses.
- Custom expression parser (tokenizer + Shunting-Yard + RPN evaluator) with `decimal` precision.

### Programmer
- 64-bit signed integer engine (`long`) with exact two's-complement behavior.
- Word sizes: **QWORD / DWORD / WORD / BYTE**.
- Live base views: **HEX / DEC / OCT / BIN** (click to switch active input base).
- Bitwise ops: `AND`, `OR`, `XOR`, `NOT`, `NAND`, `NOR`, `LSH`/`RSH` (`<<`/`>>`), modulo.
- Interactive 64-bit bit-toggle keypad.

### Graphing (`f(x)`)
- Plot expressions with variable `x` (including implicit multiplication like `2x`, `x(x+1)`, `sin(x)`).
- Hardware-accelerated WPF `DrawingContext` rendering (no heavy chart framework, no per-point visual tree).
- Zoom (mouse wheel), pan (drag), hover trace/crosshair, reset view.
- Multiple functions with visibility toggles and quick root/intersection analysis.

### Unit Converters (Bidirectional)
- Length, Weight & Mass, Temperature, Data, Time, Speed, Area, Volume.
- Live bidirectional conversion (click top/bottom field to set active input).
- `decimal`-based conversion, including non-linear temperature and decimal (`KB=1000`) vs binary (`KiB=1024`) data units.

### Date Calculator
- Difference between dates (years, months, weeks, days + total days).
- Add/subtract years, months, and days from a start date.

### UX Details
- Always-on-top compact overlay mode.
- Single-instance app: relaunching activates the existing window.
- Persistent settings (`%LocalAppData%\CrispCalc\settings.json`) for mode, angle mode, and window size/position.
- Full keyboard support (`Ctrl+C`, `Ctrl+V`, `Esc`, numpad/operators, etc.).

## Architecture

CrispCalc is intentionally split into a UI-free math core and a thin WPF shell:

```text
CrispCalc/
├─ src/
│  ├─ CrispCalc.Core/        # UI-free calculation engines (decimal/graph/programmer/converters/date)
│  └─ CrispCalc/             # WPF app (MVVM, views, Win32/DWM interop, settings)
├─ tests/
│  └─ CrispCalc.Core.Tests/  # xUnit tests for parser/engines (76 passing)
└─ CrispCalc.slnx
```

**Core principles**
- **MVVM separation:** UI binds to ViewModels; calculation logic lives in `CrispCalc.Core`.
- **Precision first:** `decimal` for calculator/converter math, integer engine for programmer mode.
- **Native performance:** no third-party UI framework; WPF + Win32 interop only where needed.

## Build & Publish

### Requirements
- Windows 10/11
- .NET 8 SDK (or newer SDK that can target .NET 8)
- .NET 8 Desktop Runtime for framework-dependent builds

### Build
```powershell
git clone https://github.com/syphon161/CrispCalc.git
cd CrispCalc
dotnet build CrispCalc.slnx -c Release
```

### Test
```powershell
dotnet test tests/CrispCalc.Core.Tests/CrispCalc.Core.Tests.csproj -c Release
```

### Publish (Framework-Dependent, tiny EXE)
```powershell
dotnet publish src/CrispCalc/CrispCalc.csproj -p:PublishProfile=win-x64-framework-dependent
```

Output:
```text
src/CrispCalc/bin/Publish/win-x64-framework-dependent/CrispCalc.exe
```

### Publish (Self-Contained)
```powershell
dotnet publish src/CrispCalc/CrispCalc.csproj -p:PublishProfile=win-x64-self-contained
```

Output:
```text
src/CrispCalc/bin/Publish/win-x64-self-contained/CrispCalc.exe
```

## Download

- **Releases (this fork):** https://github.com/syphon161/CrispCalc/releases
- **Upstream project:** https://github.com/silasnetwin/CrispCalc
- **Website:** https://silasnet.win

### Quick Install (Windows)

After downloading `CrispCalc.exe`, you can install it into your user profile (Start Menu + Installed Apps) with:

```powershell
.\CrispCalc.exe --install
```

To uninstall:

```powershell
.\CrispCalc.exe --uninstall
```

## License

MIT © 2026 Silas. See [LICENSE](LICENSE).
