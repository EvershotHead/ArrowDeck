<p align="center">
  <img src="assets/app/ArrowDeck.ico" alt="ArrowDeck Logo" width="96" />
</p>

<h1 align="center">ArrowDeck</h1>

<p align="center">
  <strong>A HELLDIVERS-inspired four-direction command launcher for Windows</strong><br/>
  Tap your activation key, enter a W / A / S / D direction sequence, and launch your apps.
</p>

<p align="center">
  <strong>English</strong> | <a href="README.md">简体中文</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-blue" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET-8.0-512BD4" alt=".NET 8.0" />
  <img src="https://img.shields.io/badge/license-MIT-green" alt="License MIT" />
</p>

> **Unofficial Disclaimer**: ArrowDeck is an independent third-party productivity tool inspired by the stratagem command interface of *HELLDIVERS 2*. It is not affiliated with, endorsed by, or sponsored by Arrowhead Game Studios or Sony Interactive Entertainment. It does **not** bundle official game logos, textures, fonts, or license-restricted icons.

---

## ✨ Features

- **Strict Four-Direction Input**: Sequences consist exclusively of the physical `W`, `A`, `S`, `D` keys, mapped to `W → ↑`, `A → ←`, `S → ↓`, `D → →`. The UI always renders crisp vector arrow icons instead of letters.
- **Flexible Activation Key — Keyboard or Mouse Side Buttons**:
  - Defaults to **`F12`** and can be rebound to most single keyboard keys.
  - **Supports mouse side buttons**: `MouseX1` (Back / XButton1) and `MouseX2` (Forward / XButton2). Click **Record Key** in Settings and simply press your mouse side button to bind it.
  - When a side button is chosen, a low-level mouse hook (`WH_MOUSE_LL`) is installed on demand. Pressing the activation side button is swallowed so your browser does **not** navigate Back/Forward when invoking ArrowDeck. Switching back to a keyboard activation key uninstalls the mouse hook automatically.
- **One-Click Tray Pause / Resume (Conflict-Free Gaming)**: When playing games that bind mouse side buttons (e.g. Helldivers 2), right-click the tray icon and choose **Pause** to fully uninstall both keyboard and mouse global hooks and hide the HUD **without exiting the app**. Your side buttons and keys go straight to the game. The menu item changes to **Resume**, and the tray tooltip shows `ArrowDeck (Paused)`. Pause is session-only (never written to `config.json`); the next launch always starts listening normally.
- **Right-Side Vertical HUD List**: A dark, semi-transparent tactical panel always showing your enabled apps' **icon, name, and arrow sequence**, so you never have to memorize hotkeys.
  - **Always Visible** or **Show When Invoked** modes.
  - Live input progress: entered arrows highlight in amber, matching candidate rows highlight, non-matching rows dim slightly.
  - Clear status feedback: `READY`, `LISTENING`, `CONFIRMED`, `INVALID`, `TIMEOUT`, plus three color presets.
  - **Never steals keyboard focus** (`WS_EX_NOACTIVATE`). Supports monitor selection, high-DPI scaling (tested at 150%), and automatic clamping back onto the visible work area.
- **Application Management (Simplified Chinese UI by default, switchable to English)**:
  - Add `.exe` programs, `.lnk` shortcuts, or pick from a searchable **Start Menu** list (multi-select supported).
  - Automatically reads display name, target path, arguments, working directory, and shortcut icon location. Two-tier icon caching (memory + on-disk PNG cache) plus custom PNG/ICO icon support.
  - **Deterministic auto-allocation** of 4-direction sequences (3–6 length supported) with zero prefix conflicts. Adding a new app **never changes** any existing app's sequence.
  - Strict validation: enabled apps cannot share duplicate or prefix-overlapping sequences. Conflicts block saving and name the conflicting app.
  - Enable/disable toggle, drag-to-reorder, double-click to edit, and a sequence editor that displays only arrow icons. Stable `Guid` IDs mean renaming never loses sequences, and restarts never overwrite your config.
- **Keyboard Sovereignty & Safety**:
  - When idle, `W / A / S / D` pass straight through to your apps untouched.
  - Only intercepts `W / A / S / D`, the activation key, `Esc`, and `Backspace` while listening. Other keys pass through and never enter sequences.
  - Ignores software-injected input (`LLKHF_INJECTED` / `LLMHF_INJECTED`), de-duplicates key auto-repeat, and pairs key-down/key-up suppression to prevent stuck keys.
  - Single-instance execution, automatic corrupt-config backup & recovery, and bounded rotating logs.
- **Localized**: Full Simplified Chinese UI with real-time English (`en-US`) switching.

---

## 📸 Screenshots

### Right-Side HUD (READY and LISTENING)

| Always Ready (READY) | Listening (LISTENING) |
|---|---|
| ![HUD READY](docs/screenshots/hud-ready.png) | ![HUD LISTENING](docs/screenshots/hud-listening.png) |

### Input Progress & Match Feedback

| Partial Input (`W`, `S`) | Match Confirmed |
|---|---|
| ![HUD Partial](docs/screenshots/hud-partial-input.png) | ![HUD Success](docs/screenshots/hud-success.png) |

### Application Manager & Editor

| Application Manager | Edit Application |
|---|---|
| ![Settings Apps](docs/screenshots/settings-app-manager.png) | ![Edit App](docs/screenshots/edit-application.png) |

### Mouse Side Button Activation

![Mouse Side Button Activation](docs/screenshots/settings-mouse-side-button.png)

> Screenshots were captured from real running instances of `ArrowDeck.exe` (Windows 11 at 150% DPI), using built-in Windows system apps as examples. UI language shown in screenshots is Chinese; the UI can be switched to English in **Appearance**.

---

## 🚀 Download & Installation

### Self-Contained Release Package (Recommended — No .NET Install Required)

1. Download the archive matching your CPU architecture from [**GitHub Releases**](https://github.com/EvershotHead/ArrowDeck/releases) (current preview: [v0.1.0-alpha.1](https://github.com/EvershotHead/ArrowDeck/releases/tag/v0.1.0-alpha.1)):
   - `ArrowDeck-win-x64-v*.zip` — for most Intel/AMD 64-bit PCs.
   - `ArrowDeck-win-arm64-v*.zip` — for Windows ARM64 devices.
2. Extract the `ArrowDeck` folder anywhere (e.g., `D:\Apps\ArrowDeck`).
3. Double-click **`ArrowDeck.exe`**. The runtime and dependencies are embedded (self-contained single-file), so you do not need to install .NET separately.
4. The folder also contains `LICENSE`, `THIRD-PARTY-NOTICES.md`, and a quick-start `README.txt`. Use `SHA256SUMS.txt` to verify download integrity.

> **Antivirus Notice**: ArrowDeck uses global low-level keyboard/mouse hooks to detect the activation key and WASD sequences. Unsigned personal builds can occasionally be flagged heuristically by antivirus products (e.g., Avast's `IDP.Generic`). This is a common false positive for hotkey/launcher tools. If blocked, restore `ArrowDeck.exe` from quarantine and add it to your antivirus allowlist. Never run modified binaries from untrusted sources.

---

## 🎮 Quick Start

1. **Run**: Double-click `ArrowDeck.exe`. It sits in the system tray with the ArrowDeck icon and opens Settings on first run.
   - **Double-click tray icon**: Open Settings.
   - **Right-click tray icon**: Open Settings, show/hide HUD, enter/exit input mode, **Pause / Resume**, toggle Windows startup, open config/log folders, About, or Exit.
2. **Add apps**: In **Settings → Applications (应用管理)**, click:
   - `Add EXE` — pick an `.exe` file;
   - `Add Shortcut (.lnk)` — pick a shortcut;
   - `Add from Start Menu` — search installed apps.
   A 4-direction sequence is assigned automatically and appears in the HUD immediately. Double-click any row to customize it.
3. **Switch UI to English**: Go to **外观 (Appearance)** → Language → select `English`, then click **保存并应用 (Save & Apply)** (language applies immediately).
4. **Invoke & Launch**:
   - Press your activation key (default `F12`, or your bound mouse side button) to enter input mode (panel border turns amber, footer shows `LISTENING`).
   - Press `W` / `A` / `S` / `D` to match the arrow sequence shown next to your app.
   - As soon as the sequence matches, the app launches and input mode exits automatically.

### Direction Mapping

| Physical Key | Internal Direction | HUD Symbol | Rule |
|---|---|---|---|
| `W` | `Up` | Up arrow icon | Direction only during input mode |
| `A` | `Left` | Left arrow icon | Direction only during input mode |
| `S` | `Down` | Down arrow icon | Direction only during input mode |
| `D` | `Right` | Right arrow icon | Direction only during input mode |

### Control Keys During Input

| Action | Behavior |
|---|---|
| Tap activation key (`F12` or mouse side button) | Enter `Listening` mode |
| Tap activation key again | Exit `Listening` back to `READY` |
| `Esc` | Cancel current sequence and exit |
| `Backspace` | Remove last direction and re-evaluate candidates (does not exit on an empty buffer) |
| Timeout (default 1200ms without new direction) | Clears sequence with a brief `TIMEOUT` notice, **stays in input mode** |
| Invalid sequence | Brief red `INVALID` banner, clears sequence, **stays in input mode** for immediate retry |
| Any other key (numbers, other letters, `Ctrl+W`, etc.) | Never added to sequence and **not swallowed** (passes through to foreground app) |

> **Why can't W/A/S/D, left/right/middle mouse buttons, or modifiers be the activation key?** Because `W` is needed for typing, and left/right/middle clicks are needed for normal mouse usage. Reserved keys (`W/A/S/D`, `Esc`, `Backspace`, `Space`, `Ctrl`/`Alt`/`Shift`/`Win`, mouse left/middle/right) are intentionally rejected. **Mouse Back/Forward side buttons (`XButton1` / `XButton2`) are fully supported.**

### Pause Temporarily While Gaming

If your game binds mouse side buttons (such as Helldivers 2 using X1/X2 in-game) and you do not want side-button presses invoking ArrowDeck:

1. **Pause**: Right-click the tray icon → **Pause**. ArrowDeck stays running in the tray, but:
   - **Fully unhooks** `WH_KEYBOARD_LL` and `WH_MOUSE_LL` (not merely ignoring events), so side buttons, F12, WASD, and all other inputs reach the game untouched;
   - Cancels any active input session, clears tracked key/modifier state, and **hides the HUD** (even in Always Visible mode);
   - Changes the tray tooltip to `ArrowDeck (Paused)` and the menu item to amber **Resume**. Settings, Startup, Config/Log folders, About, and Exit remain usable, and Settings displays a paused hook status.
2. **Resume**: Right-click the tray icon → **Resume** to reinstall hooks and restore the configured HUD visibility.
3. **Scope**: Pause is **session-only** and is not persisted to `config.json`; a fresh launch starts unpaused. Editing settings while paused will not re-install hooks until you click **Resume**.

---

## 🛠 App & Sequence Rules

- **Sequence Length**: 3–6 directions. Auto-assignment prefers length 4, falls back to other lengths only when needed, and ranks all-identical sequences (like `↑↑↑↑`) last.
- **Conflict Rules**:
  - Among **enabled** apps, no two sequences may be identical or have a prefix relationship (e.g., `↑ ↓ ←` conflicts with `↑ ↓ ← →`; `↑ ↓ ← →` does **not** conflict with `↑ ↓ → ←`).
  - Because prefix conflicts are strictly prevented, a sequence **triggers immediately on its final key** — no disambiguation delay or confirmation key needed.
  - Disabled entries may temporarily overlap with a warning; enabling them re-checks conflicts and blocks if overlapping an enabled entry.
- **Ordering**: Use Move Up / Move Down or **drag list rows** to reorder. The HUD renders top-to-bottom in this order and refreshes immediately.

---

## ⚙️ Config, Logs & Custom Local Arrows

All user data is stored under ArrowDeck's own folder in your user profile (**completely separate from Glyph's data**):

| Item | Path |
|---|---|
| Main config (`schemaVersion`, `settings`, `applications`) | `%APPDATA%\ArrowDeck\config.json` |
| Last known good config backup | `%APPDATA%\ArrowDeck\config.json.bak` |
| Auto-backups of corrupt or newer-schema configs | `%APPDATA%\ArrowDeck\config.corrupt-*.json` / `config.unsupported-*.json` |
| Logs | `%APPDATA%\ArrowDeck\logs\arrowdeck_YYYY-MM-DD.log` |
| Icon cache | `%APPDATA%\ArrowDeck\icons\` |
| Optional local custom arrow SVGs | `%APPDATA%\ArrowDeck\arrows\` |

Example configuration (`schemaVersion: 1`):

```json
{
  "schemaVersion": 1,
  "settings": {
    "activationKey": "F12",
    "startWithWindows": false,
    "hudVisible": true,
    "hudMode": "AlwaysVisible",
    "hudScreen": 0,
    "hudAnchor": "RightCenter",
    "hudOffsetX": 24,
    "hudOffsetY": 0,
    "hudOpacity": 0.92,
    "inputTimeoutMs": 1200,
    "language": "zh-CN"
  },
  "applications": [
    {
      "id": "7f7d5e3a-3d8c-4ad2-8e6d-ff74f3b48001",
      "name": "Notepad",
      "targetPath": "C:\\Windows\\notepad.exe",
      "arguments": "",
      "workingDirectory": "C:\\Windows\\System32",
      "iconPath": null,
      "sequence": ["Up", "Down", "Left", "Right"],
      "enabled": true,
      "sortOrder": 0
    }
  ]
}
```

- Set `activationKey` to `"MouseX1"` (Back side button) or `"MouseX2"` (Forward side button) to use a mouse side button.
- `hudMode` accepts `"AlwaysVisible"` or `"OnInvoke"`. `hudAnchor` accepts `LeftTop`, `LeftCenter`, `LeftBottom`, `RightTop`, `RightCenter`, or `RightBottom`.
- **Optional local custom arrow SVGs (local use only)**: Built-in arrow glyphs are original vector geometry (MIT). If you legally obtain arrow SVG files for personal local use, place all four files (`Up.svg`, `Left.svg`, `Down.svg`, `Right.svg`) in `%APPDATA%\ArrowDeck\arrows\`. When all four exist, ArrowDeck renders them locally via SharpVectors. They are never uploaded or packaged.

---

## ⚠️ Known Limitations

- **Privilege & Fullscreen Boundaries**: ArrowDeck uses standard Windows low-level hooks (`WH_KEYBOARD_LL` / `WH_MOUSE_LL`). It works well on the regular desktop, borderless windowed apps, and normal games. In **exclusive fullscreen games** or on the **UAC secure desktop**, a normal-privilege HUD may be hidden behind the game or unable to receive keys. If a foreground game runs elevated, Windows UIPI may block input from non-elevated processes. ArrowDeck never launches your apps as administrator by default.
- **Mouse Left/Right/Middle Buttons**: Not offered as activation keys to protect normal clicking.
- **Local SVG Coloring**: User-provided SVG fill colors are baked into the SVG files; when local SVGs are active, state changes are indicated via keycap border color and tint for legibility.
- **Default Language**: First-run UI is Simplified Chinese (`zh-CN`). Switch to English in **外观 (Appearance)** → Language → `English`.

---

## 💻 Build & Test from Source

Prerequisites: Windows 10 22H2+ / Windows 11 (x64 or ARM64) and a .NET SDK (projects target `net8.0` / `net8.0-windows`; .NET 8 or .NET 9 SDK works).

```powershell
git clone https://github.com/<your-username>/ArrowDeck.git
cd ArrowDeck

dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug
dotnet test Glyph.sln -c Debug --no-build

# Run debug build (or use run.bat)
dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug
```

Build a self-contained single-file release locally:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-x64
# Optional ARM64:
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-arm64
```

Outputs are written to `artifacts/`. GitHub Actions workflows are included:
- `.github/workflows/ci-dotnet.yml` — restores, builds, and tests `Glyph.sln` on push/PR to `master` or `main`.
- `.github/workflows/release.yml` — on pushing a `v*` tag (e.g. `v0.1.0-alpha.1`), builds, tests, packages `win-x64` and `win-arm64` self-contained zips (with licenses and README), and creates a GitHub Release with `SHA256SUMS.txt`.

### Architecture Overview

- **Core (`src/Glyph.Core`, `net8.0`)**: Pure domain logic and unit-testable components — `Direction`, `DirectionKeyMap` (single source of truth for key mapping), `SequenceValidator`, `SequenceGenerator`, `SequenceMatcher`, `DirectionInputController` (pure in-memory state machine), `ApplicationRepository` (atomic JSON persistence).
- **Win32 (`src/Glyph.Win32`, `net8.0`)**: `KeyboardHook` (`WH_KEYBOARD_LL`), `MouseHook` (`WH_MOUSE_LL`, installed only when needed), `MonitorHelper`.
- **App (`src/Glyph.App`, `net8.0-windows`, `AssemblyName=ArrowDeck`)**: `ArrowDeckHost` (coordinates adapters, controller, dynamic mouse hook lifecycle, launcher dispatch), `StratagemHudWindow` (focus-free HUD), `SettingsWindow` & `ApplicationEditDialog` (arrow-only sequence editor), `ApplicationLauncher`, `ShellIconProvider`, `ShellLinkReader`, and `Localizer` (embedded JSON resources).

Additional documentation (mostly in Chinese):
- [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) — developer setup, isolated test runs, and diagnostic bridge commands.
- [docs/AGENT-HANDOVER.md](docs/AGENT-HANDOVER.md) — detailed technical handover guide for future AI agents / contributors.
- [docs/UPSTREAM-MAP.md](docs/UPSTREAM-MAP.md) — mapping from upstream Glyph modules to ArrowDeck.
- [docs/ASSET-SOURCES.md](docs/ASSET-SOURCES.md) — per-asset license audit.
- [docs/TEST-REPORT.md](docs/TEST-REPORT.md) — detailed test and verification report.

---

## 🙏 Credits & License

- **License**: Released under the **MIT License** (see [LICENSE](LICENSE)).
- **Upstream Project**: ArrowDeck is modified from [Glyph](https://github.com/HasNate618/Glyph) by **Nathan Espejo** (MIT License, `Copyright (c) 2026 Nathan Espejo`). Huge thanks to the upstream author for the Windows low-level keyboard hook, tray icon hosting, startup management, logging, and release pipeline foundations. The upstream MIT copyright notice is preserved in full.
- **Third-Party Runtime Libraries** (full license texts in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)):
  - [WPF UI (`WPF-UI` 4.2.0)](https://github.com/lepoco/wpfui) — MIT License (settings window UI controls).
  - [SharpVectors (`SharpVectors.Wpf` 1.8.5)](https://github.com/ElinamLLC/SharpVectors) — BSD-3-Clause License (used only to render user-supplied local SVG arrows).
  - Test-only packages: `xunit` (Apache-2.0) and others, not shipped in release archives.
- **Arrows & App Icon**: All built-in direction arrows and the ArrowDeck icon are original geometric vector designs authored for this project under MIT. The Helldivers Wiki arrow SVGs are marked `IN COPYRIGHT` (Arrowhead Game Studios, HELLDIVERS™ EULA) and carry an uploader restriction limiting use to that wiki only, so they are **excluded** from both this repository and release packages.
- *HELLDIVERS* and related names belong to their respective owners and are referenced only to describe interaction inspiration.
