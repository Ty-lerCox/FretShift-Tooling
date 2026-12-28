---
name: couch-tv-game-launch
description: >-
  Run pre-flight checks for couch gaming on this PC's Samsung Q90A 4K/120 Hz TV
  (SAM713F), extend it as Display 3 at 3840x2160 @ 120 Hz, check Xbox
  controllers, start Steam if needed, launch any chosen game on the Q90A, and
  bring the game window into foreground focus. Use whenever the user asks to
  play or launch any game on the Samsung TV / living room TV, check if the TV
  is plugged in, or run their couch-gaming startup routine.
---

# Couch TV Game Launch Runbook (Samsung Q90A — 4K / 120 Hz)

Use this skill whenever the user wants to launch **any game** (Steam, standalone, or emulator) on their **Samsung Q90A TV** (`SAM713F`) with full display, controller, and focus verification.

## Machine Display & Hardware Map

- **Display 1 (`\\.\DISPLAY1`, Primary):** ASUS PG32UCDM (`AUS32F2`, DisplayPort) — `3840×2160 @ 240 Hz` at `(0, 0)`
- **Display 2 (`\\.\DISPLAY2`):** ASUS ROG PG27U (`AUS27A4`, DisplayPort) — `3840×2160 @ 120 Hz` at `(3840, 0)`
- **Display 3 (`\\.\DISPLAY3`, Target Couch TV):** **Samsung Q90A** (`SAM713F`, 2021, HDMI, `outputTechnology == 5`) — **`3840×2160 @ 120 Hz`** at `(7680, 0)`
- **Wrong TV Warning:** **`SAM0FEF`** (`SAMSUNG`, 2019, 60 Hz max) is the *other* Samsung TV in Windows's registry. Always verify the connected HDMI EDID is **`SAM713F` (`Q90A`)** and alert the user immediately if `SAM0FEF` is plugged in instead.
- **Xbox Controllers:** Slot 0 (`40:8E:2C:26:DF:E1`) and Slot 1 (`98:7A:14:D4:8C:52`).

---

## Step-by-Step Procedure

### 1. Verify the Right Samsung TV (`SAM713F`) Is Connected
Query `WmiMonitorID` (`root\wmi`):
- Confirm an active `SAM` entry with `ProductCode == 713F` / `Name == Q90A`.
- If **`SAM0FEF`** (2019 60 Hz) is connected instead, stop and tell the user they plugged in the 2019 60 Hz TV instead of the Q90A (`SAM713F`), and wait for them to swap HDMI.
- If no Samsung TV is detected, tell the user the TV appears powered off or unplugged.

### 2. Extend `Q90A` onto `\\.\DISPLAY3` & Lock `3840×2160 @ 120 Hz`
Check `[System.Windows.Forms.Screen]::AllScreens` and `EnumDisplaySettingsA`:
- **If `\\.\DISPLAY3` is missing** (because Windows left the HDMI TV duplicated onto `src=1` or disconnected in its topology database — note that `DisplaySwitch.exe /extend` alone often preserves the saved duplicated/disconnected state!):
  1. Call Win32 `QueryDisplayConfig(QDC_ALL_PATHS = 1)` to collect all currently active paths (`(flags & 1) != 0`) plus the available HDMI path (`outputTechnology == 5` and `targetAvailable == true`) assigned to `sourceInfo.id = 2` (`flags |= 1`).
  2. Clear `modeInfoIdx = 0xffffffff` on all paths and call `SetDisplayConfig(count, paths, 0, null, 0x80 | 0x20 | 0x400 | 0x200)` (`SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE`).
- **Verify `\\.\DISPLAY3` mode is `3840×2160 @ 120 Hz`:**
  - If it comes up at `60 Hz` (or any non-4K resolution), call `ChangeDisplaySettingsExA("\\.\DISPLAY3", ...)` with **`dmFields = 0x80000 | 0x100000 | 0x400000`** (`DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY`) explicitly setting `3840`, `2160`, and `120`.
  - **CRITICAL:** Never pass `DM_DISPLAYFREQUENCY` alone without `DM_PELSWIDTH | DM_PELSHEIGHT`, or Windows may switch to `3840×1080 @ 120 Hz`!

### 3. Quick Xbox Controller Check (When Relevant / Co-Op)
- Optionally check XInput slots `0` and `1` (`XInputGetState`) and report how many Xbox controllers are live (e.g., 1 for solo, 2 for couch co-op). Don't block launch if the user hasn't turned on a controller yet—just mention it briefly.

### 4. Target the Chosen Game at `\\.\DISPLAY3` & Launch
- **CRITICAL — Always Start Steam & Games Detached (`Win32_Process.Create`):** Never launch `steam.exe` or a game `.exe` with plain `Start-Process` from a shell command, because the tool's job object terminates child processes when the shell exits. Always launch via `Invoke-CimMethod -ClassName Win32_Process -MethodName Create`!
- **One-Command Shortcut for Baldur's Gate 3:** Run `powershell -ExecutionPolicy Bypass -File "C:\Users\tycox\OneDrive\Documents\GitHub\Gaming Walkthrough\Scripts\Launch-BG3-Q90A.ps1"` (handles Q90A verification, Display 3 `3840×2160 @ 120 Hz`, detached Steam startup, detached `steam.exe -applaunch 1086940 --skip-launcher`, window focus, and controller check in one shot).
- **Steam Games (General):**
  1. Check `Get-Process steam`; if not running, start `C:\Program Files (x86)\Steam\steam.exe` detached via `Invoke-CimMethod -ClassName Win32_Process -MethodName Create` and wait for `steamwebhelper` (`>= 3` processes + 3s settle).
  2. If the game stores a monitor index or display mode in its config and is not yet running, set it to Display 3 (0-indexed `2`) at `3840×2160 @ 120 Hz` and set `~ HIGHDPIAWARE` on the real `.exe` in `HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers` so Windows `150%` DPI scaling doesn't spawn a `1920×1080` quarter-screen window or show the taskbar:
     - **Baldur's Gate 3 (AppID `1086940`):** Keep **DirectX 11 (`bg3_dx11.exe`)** (`DefaultRenderingBackend = 1`, `OverrideRenderingBackend = true` in `%LOCALAPPDATA%\Larian Studios\Launcher\Settings\preferences.json`) for 2-player split-screen stability on the Q90A (BG3's Vulkan renderer hits `VK_ERROR_DEVICE_LOST` TDR `0x141` on the Q90A in split-screen). Ensure `%LOCALAPPDATA%\Larian Studios\Baldur's Gate 3\graphicSettings.lsx` has `MonitorIndex = 2`, `FakeFullscreenEnabled = 1`, `Fullscreen = 0`, `ScreenWidth = 3840`, `ScreenHeight = 2160`, `RefreshRateNumerator = 120`, `~ HIGHDPIAWARE` is set on `bg3_dx11.exe`, and per-app NVIDIA RTX HDR is OFF (`0x00DD48FB = 0`).
  3. Launch via `Invoke-CimMethod -ClassName Win32_Process -MethodName Create` running `"C:\Program Files (x86)\Steam\steam.exe" -applaunch <AppID>` (add `--skip-launcher` for BG3) so Steam Input & Cloud Saves attach cleanly.
- **Non-Steam / Standalone Games & Emulators (`J:\Games\...`):**
  - Launch the real executable directly with its working directory set properly.
- *(If the user hasn't set up DLSS 5 / HDR / 4K / controller settings for a brand-new game yet, offer or invoke `dlss-game-setup` first.)*

### 5. Wait for Game Window, Focus It, and Verify Placement on `\\.\DISPLAY3`
- Wait for the game process and its `MainWindowHandle` to appear.
- Bring the game window into foreground focus using Win32 `AttachThreadInput` + `ShowWindow(hwnd, 9)` + `BringWindowToTop` + `SetForegroundWindow`.
- Verify `GetForegroundWindow() == hwnd` (`Focused = True`) and check `GetWindowRect` (with `SetProcessDPIAware()`) to confirm the window is on `\\.\DISPLAY3` (`X >= 7680` physical).
- **CRITICAL — Never Stretch a Smaller Live Swapchain:** If a game spawns at `1920×1080` in the top-left quarter of the 4K TV (or shows the taskbar), do **not** blindly resize it to `3840×2160` via `SetWindowPos` — that zooms the existing viewport without letting the renderer recreate its swapchain! Instead, either have the user toggle **Display Mode (Fullscreen / Fake Fullscreen)** in-game, or set `~ HIGHDPIAWARE` + the game's own `3840×2160` fullscreen/borderless config and restart cleanly. (Only use `MoveWindow` to move an already-correct `3840×2160` borderless window from Display 1 onto Display 3.)
- Report a concise 3-line summary: TV verified (`Q90A 4K @ 120 Hz`), game launched & focused (`Focused = True`), and controller count if checked.
