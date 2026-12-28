---
name: dlss-game-setup
description: >-
  Set up and engineer any PC game or emulator on this machine with the user's
  standing RTX 5090 4K/240 Hz/HDR/Xbox-controller profile: DLSS 5 Neural
  Rendering on by default, NVIDIA Reflex 2 Frame Warp (or Vulkan Reflex
  fallback), Dynamic MFG targeting 240 FPS up to 6x (or 2x starting fixed FG
  when Dynamic is unavailable), upgraded NVIDIA-signed DLSS/Streamline
  runtimes, and maxed-out graphics quality (keeping ray tracing unless it
  prevents smooth 240 FPS playability). Use whenever the user asks to set up,
  configure, tune, or install DLSS 5, Reflex 2, MFG, HDR, or their standard
  settings for any game or emulator directory.
---

# RTX 5090 Game & Emulator Setup Runbook

Use this skill whenever the user points at a game or emulator directory and asks to install DLSS 5, Reflex 2, MFG, HDR, or apply their standard gaming settings.

## Hardware & Standing Preferences

- **GPU / Display:** NVIDIA GeForce RTX 5090 driving an **ASUS ROG Swift OLED PG32UCDM** (`3840x2160` @ `240 Hz`, 10-bit Windows HDR enabled, `~1000 nits` peak, `~280 nits` SDR white).
- **Primary Input:** **Xbox Controller** (XInput / SDL). Always ensure controller support works cleanly and Reflex 2 follows game-camera movement/controller turns.
- **Display Output:** `3840x2160` (4K), **Borderless Windowed** (required by Reflex 2 Frame Warp and safest for overlays), **HDR ON** (`~1000`–`1015 nits` peak), **V-Sync OFF**, **FPS uncapped** (or Display / 240 Hz cap where an engine requires a cap).
- **Clean Startup (Zero Popups & Zero Default FPS Counters):** Never leave any FPS counter, splash screen, welcome banner, tutorial, or menu popping up automatically on game launch—every overlay must stay completely hidden until opened via hotkey:
  - **In-game FPS counters:** OFF (e.g., KCD2 `fps="0"`, Fritchii `enable_overlay=false`, `show_perf_overlay=false`).
  - **OptiScaler (`OptiScaler.ini`):** `ShowFps = false`, `DisableSplash = true`, `F5LowHint = false` (`Page Up` toggles FPS, `Insert`/`Home` opens menu).
  - **MFG-Unlocker (`MFG-Unlocker\RTX40MFG-UI.ini`):** Pre-seed `[Overlay]` with `FirstLaunchMenuShown=1` so the first-launch menu never pops open automatically (`Backspace` opens menu).
  - **ReShade + `renodx-dlss5` (`ReShade.ini`):** `[OVERLAY]` `ShowFPS=0`, `ShowClock=0`, `ShowFrameTime=0`, `ShowPresetName=0`, `ShowPresetTransitionMessage=0`, `ShowScreenshotMessage=0`, `TutorialProgress=4`; `[RenoDX.DLSS5]` `UiWelcomed=1`, `UiIssueNotice=0` (`Home` opens menu). *(Note: official ReShade 6.8.0 has a brief hardcoded boot bar with no INI switch.)*
- **HDR Fallback Policy (NVIDIA RTX HDR):**
  - Keep **Windows HDR ON** and **Windows Auto HDR OFF** (`AutoHDREnable=0;`) so it never fights RTX HDR.
  - Keep **NVIDIA App Global RTX HDR ON** (`0x00DD48FB = 1`, `Peak Brightness = 1015`, `Middle Grey = 50`, `Contrast = 100 [0]`, `Saturation = 100 [0]`).
  - Use **native in-game HDR10** when the game supports good native HDR (RTX HDR automatically stands down when an app outputs native HDR10).
  - **Whenever a game lacks native HDR — or has poor native HDR and the user prefers RTX HDR:** disable in-game HDR (never run both simultaneously) and ensure a per-app NVIDIA DRS profile enables **`0x00DD48FB = 1`** (`Enable TrueHDR Feature`), plus **`0x20D690F8 = 1`** (`Vulkan/OpenGL Present Method = Prefer layered on DXGI Swapchain`) for Vulkan/OpenGL apps and emulators. Leave **`0x00432F84`** unset by default so NVIDIA Overlay (`Alt+F3`) live sliders remain editable; only set `0x00432F84 = 0x00000002` (driver-direct VeryHigh debanding) if NVIDIA Overlay refuses to attach to an uncatalogued executable.
- **Frame Generation (Target: 240 FPS):**
  - **Preferred (DX12 native DLSS-G):** **Dynamic MFG ON at all times**, targeting **`240 FPS`** with ceiling **`6x`** (`mode: "dynamic"`, `followGame: false`, `dynamicTargetFrameRate: 240`, `dynamicMaxMultiplier: 6`, fallback `multiplier: 2`).
  - **Fallback (Vulkan or games without Dynamic MFG):** Start at **`2x`** fixed Frame Generation (with up to **`6x`** unlocked in MFG Unlocker / emulator settings so the user can step up as needed to hit 240 FPS).
- **NVIDIA Reflex 2 (Frame Warp):** **Mandatory** on every D3D12 game with DLSS (`JeanueOW/reflex2warp` + NVIDIA-signed `nvngx_latewarp.dll`). On Vulkan/DX11 titles where `nvngx_latewarp.dll` / `reflex2warp` is not yet supported, enable native Reflex / `VK_NV_low_latency2` and report the API limitation honestly.
- **DLSS 5 Neural Rendering:** **ON by default** on every game unless the user explicitly says to turn it off. Use the official **NVIDIA-signed** `nvngx_dlssnr.dll` (`310.9.16.0` or newer Blackwell-compatible NVIDIA build).
- **In-Game Graphics Quality:** Crank **all** graphics quality settings to maximum (Epic / Ultra / Cinematic, 16× AF, Uncompressed textures, Aggressive VRAM on 32 GB RTX 5090). Keep **Ray Tracing / Lumen ON** at max by default—only reduce or disable Ray Tracing first if RT tanks base FPS too low to play cleanly or reach the 240 FPS target with MFG.
- **DLSS Super Resolution:** Keep **DLSS Quality** (4K output from ~1440p render) by default when combining 4K max settings + DLSS 5 + 240 FPS target; preserve the global driver override (NVIDIA Preset M / Latest Transformer).

## Local Tools & Verified Signed NVIDIA Cache

- **DLSS 5 Manager:** `C:\Users\tycox\AppData\Local\Programs\DLSS5oneclick\dlss5oneclick.exe` (keep current with `faisalkindi/DLSS5oneclick`; pins ReShade 6.8.0 add-on build / API 20 by default to avoid ReShade 6.9+ add-on hangs).
- **Staging & Install Records:** `C:\Users\tycox\Documents\Codex\2026-08-29\dlss-5-mod-download\downloads\<game-date>\` and `...\outputs\<game>-install-<YYYYMMDD>.json`.
- **Verified NVIDIA-Signed DLLs & Reference Templates:** See [references/config-templates.md](./references/config-templates.md).
- **Battle-Tested Troubleshooting Playbook (MUST consult when diagnosing stalls, HDR blowouts, Reflex 2 stutter, legacy engines, or emulators):** See [references/troubleshooting-playbook.md](./references/troubleshooting-playbook.md).

## Execution Procedure

### 1. Inspect Target & Anti-Cheat Gate
1. Confirm the game/emulator process is not running.
2. Locate the **real executable** (e.g., `<Project>\Binaries\Win64\<Game>-Win64-Shipping.exe` for Unreal, not the root launcher; `fritchii.exe` for Fritchii/Lichii; etc.).
3. Check for online anti-cheat (`EasyAntiCheat`, `BattlEye`, `Vanguard`, `ACE`, `Javelin`). **Stop and warn** before injecting DLLs/ReShade into anti-cheat titles unless the user confirms an offline bypass.
4. Detect graphics API (`DX12`, `Vulkan`, `DX11`), native DLSS/Streamline DLLs (scan up to 3 parent levels for UE `Engine\Plugins`), and existing user config files (`GameUserSettings.ini`, `qt-config.ini`, etc.).

### 2. Timestamped Pre-Install Backup
Before modifying any game or emulator file, create a timestamped backup directory (`<gameRoot>\CodexBackups\DLSS5-preinstall-<YYYYMMDD-HHMMSS>\` — **always place backups OUTSIDE the executable folder when using OptiScaler**, because OptiScaler recursively scans subfolders and can accidentally load backed-up old `nvngx_dlss.dll` copies) backing up:
- Original game `nvngx_*.dll` and `sl.*.dll` binaries
- Existing user config files (`GameUserSettings.ini`, `Engine.ini`, `qt-config.ini`, custom game INIs, `attributes.xml`, `user.cfg`, `ReShade.ini`, etc.)

### 3. Select the Architecture Path

#### Path A — D3D12 Game with Native DLSS SR + Native DLSS-G (Preferred Full Stack)
1. **DLSS 5 + ReShade 6.8.0:** Run `dlss5oneclick.exe "<real-exe>"` (use `Start-Process -Wait` in PowerShell so GUI subsystem blocks properly). Verify `complete=true` and `GpuPreference=2`.
2. **Signed DLSS 5 Runtime:** Replace `nvngx_dlssnr.dll` beside the real exe with the verified **Valid NVIDIA Corporation-signed** `nvngx_dlssnr.dll` (`310.9.16.0` or newer) and remove `nvngx_dlssnr.dll.dlss5oneclick` so the manager treats it as user-managed. Ensure `ReShade.ini` `[RenoDX.DLSS5]` sets `NeuralUplift=1`, `NRHookPoint=1` (pre-SR for 240 FPS headroom), `NRPasses=1`, `NRDetailStability=2`, `NRToggleKey=117` (`F6`), `NRScreenshotKey=116` (`F5`).
3. **Upgrade Native DLSS & Streamline:** Upgrade only the DLLs the game already ships (`nvngx_dlss.dll`, `nvngx_dlssd.dll`, `nvngx_dlssg.dll`, `nvngx_deepdvc.dll` → `310.9.16.0`; `sl.*.dll` → `2.14.16.0`) using verified NVIDIA-signed binaries.
4. **NVIDIA Reflex 2 Frame Warp:** Place `reflex2warp.addon64` + `reflex2warp_input.exe` (latest stable `JeanueOW/reflex2warp`) beside the real exe and copy NVIDIA-signed `nvngx_latewarp.dll` (`310.7.0.0`+) next to the game's `nvngx_dlss.dll`. Write `Reflex2Warp.ini` from [references/config-templates.md](./references/config-templates.md) tuned for **Xbox controller** (`FollowGameCamera=1`, `WarpMovement=1`), **DLSS Frame Gen** (`PresentMode=0`, `FrameGenerationSupport=1`, `UseReflexMarkers=1`), and game perspective (`PivotMode=1, ProtectCharacter=0` for first-person; `PivotMode=0, ProtectCharacter=1` for third-person). **Live-check camera smoothness:** if `ReShade.log` logs `camera and mouse motion disagree` or high missed depth writes (or cursor/camera feels choppy despite 200+ FPS, as in *Hellraiser: Revival*), disable via `F8` and save `Enabled=0` in `Reflex2Warp.ini`.
5. **Dynamic MFG (240 FPS, up to 6×):** Install verified `MFGUnlocker.dll` (`dashdogy/MFG-Unlocker`, SHA-256 verified & Defender-clean) beside the real exe as `version.dll` (or `winmm.dll` / `dinput8.dll` if `version.dll` conflicts). Write `MFG-Unlocker\RTXMFG-Universal.json` with `followGame: false`, `mode: "dynamic"`, `dynamicTargetFrameRate: 240`, `dynamicMaxMultiplier: 6`, `multiplier: 2`.

#### Path A2 — D3D12 Game with Native DLSS SR Only (NO Native FG / Legacy DXGI 1.0 Swapchain)
Use when `MFG-Unlocker` reports `swap chains seen so far 0` (`no_swap_chain_seen`) or the game ships DLSS SR without Streamline/DLSS-G (e.g., *Kingdom Come: Deliverance II*):
1. **OptiScaler-F5 (`dxgi.dll`, `nvngx.dll_dlssnr.dll`, `OptiScaler\`):** Install `janblade/OptiScaler-F5-DLSSNR-Multipass v0.1.43+`, NVIDIA-signed `nvngx_dlssnr.dll 310.9.16.0`, upgraded `nvngx_dlss.dll 310.9.16.0` (pin `[Libraries] NvngxDlssPath` if in a sibling folder like `Win64Shared`), and the 6 official NVIDIA-signed Streamline `2.14.16.0` + `nvngx_dlssg.dll 310.9.16.0` DLLs inside `OptiScaler\streamline\`.
2. **Clear Conflicting Per-App NVIDIA DRS FG Overrides:** Global NVIDIA App overrides (`0x10308298=4`, `0x10E41E03=1`, `0x10E41E06=1`) can force injected `sl.dlss_g` into `eDynamic` with **`numFramesToGenerate=0`** (0 generated frames). Set per-app `0x10308298=0`, `0x10E41E03=0`, `0x10E41E06=0` on the game's DRS profile (keeping Global DLSS SR Preset M intact).
3. **OptiScaler Tuning:** Set `[FrameGen] External=false, Enabled=true, FGInput=upscaler, FGOutput=dlssg, FGNvngxReplacement=None, StreamlineIgnoreOTA=true`; `[OptiFG] DisableHUDFix=true, HUDFix=false` (eliminates startup single-mutex D3D12 tracking overhead); `[Framerate] FramerateLimit=0, LowLatencyInput=optiscaler`; `[DlssNr] Enabled=true, RunBeforeSR=true, Passes=1, NativeLowLatencyBoost=true`. Test `ForceDMFG=true` only if live 3D logs confirm `numFramesToGenerate > 0`; otherwise use **`ForceDMFG=false`** with fixed `InterpolationCount=2` (`3×`) or `3` (`4×`, up to `5`=`6×`).
4. **HDR & Reflex 2 Rules:** Do **not** stack `ReShade64` + `Reflex2Warp` onto OptiScaler's injected Streamline (causes `sl.dlss_g presentCommon` freezes); use OptiScaler native Reflex. If the game's native HDR uses FP16 scRGB (`format=10`), disable in-game HDR (`format=28` SDR) and enable per-app **NVIDIA RTX HDR (`0x00DD48FB=1`)**.

#### Path B — Vulkan Game or Emulator (e.g., Fritchii / Lichii / BG3 Vulkan Native Titles)
1. **Native Streamline / DLSS:** If the app/emulator loads Streamline (e.g., Fritchii `user\streamline\`), populate it with NVIDIA-signed `sl.interposer.dll`, `sl.common.dll`, `sl.dlss.dll`, `sl.dlss_g.dll`, `sl.reflex.dll`, `sl.pcl.dll`, `NvLowLatencyVk.dll`, `nvngx_dlss.dll`, `nvngx_dlssg.dll`, `nvngx_dlssd.dll`, `nvngx_deepdvc.dll` (`2.14.16.0` / `310.9.16.0`) and enable DLSS in its config.
2. **Vulkan DLSS 5 + Vulkan Frame Gen:**
   - **Native Vulkan games with HDR10 PQ (e.g., BG3 solo):** Avoid `MFG-Unlocker` SceneFeed (`hdr10=0` blows out PQ HDR10 to pure white). For **solo** play, use `OptiScaler-F5` (`dxgi.dll`, `VulkanUpscaler=dlss`) + native Vulkan FG (`bg3fgvk` via `version.dll` Ultimate-ASI-Loader) + clear per-app DRS FG overrides (`0x10308298=0`, `0x10E41E03=0`, `0x10E41E06=0`). **Split-screen co-op guardrail (BG3 Q90A):** BG3's Vulkan renderer (and single-viewport Vulkan FG/OptiScaler hooks) hits `VK_ERROR_DEVICE_LOST` (TDR `0x141`) in 2-player local split-screen when dual half-width DLSS viewports (`1280×1440`) activate — for local split-screen co-op, stay on **DX11 (`bg3_dx11.exe`)** with upgraded NVIDIA-signed `nvngx_dlss.dll` (`310.9.16.0`, Global Preset M) and native HDR10 with all Vulkan/ASI wrappers disabled.
   - **Vulkan emulators:** Place verified `MFGUnlocker.dll` beside the real exe as `winmm.dll` (confirm via PE import table), copy NVIDIA-signed `nvngx_dlssnr.dll` (`310.9.16.0`) beside the exe, configure `"dlss5": true` (`"dlss5HookStage": 0`). Note that emulators shipping their own `sl.interposer.dll` without `sl.dlss_g` gate off MFG SceneFeed; use native High Refresh (`240 Hz`) or optional **NVIDIA Smooth Motion (`0xB0D384C0=1`)**.
3. **Reflex 2 Reality Check on Vulkan:** `JeanueOW/reflex2warp` is D3D12-only and NVIDIA's `nvngx_latewarp.dll 310.7.0.0` is a pass-through on Vulkan. Do **not** install D3D12 ReShade/`dxgi.dll` into Vulkan-only apps; instead supply `NvLowLatencyVk.dll` + `sl.reflex.dll` and note the Vulkan Reflex 2 limitation clearly.
4. **HDR on Vulkan (NVIDIA RTX HDR Fallback):** Enable native Vulkan HDR10 PQ if the title exposes it cleanly; otherwise create/update a per-app NVIDIA DRS profile (via `nvapi64.dll`, see [references/config-templates.md](./references/config-templates.md)) setting **`0x20D690F8 = 1`** (`Vulkan/OpenGL Present Method = Prefer layered on DXGI Swapchain`) and **`0x00DD48FB = 1`** (`Enable TrueHDR Feature = On`, inheriting the Global `1015/50/100/100` sliders so `Alt+F3` stays live-editable). Confirm Windows Auto HDR is OFF (`AutoHDREnable=0;`). If NVIDIA Overlay ignores an uncatalogued emulator even after DXGI layering, either add the `.exe` in NVIDIA App or set `0x00432F84 = 0x00000002` (driver-direct VeryHigh debanding).

#### Path C — Older D3D11 / Non-DLSS Games (e.g., UE 4.23 *Life is Strange Remastered*)
1. **Stay on native DX11** — never force `-dx12` on older UE4 games where it causes skeletal/mesh stretching.
2. **Pick ONE owner:** Use `MFG-Unlocker v1.8.1` (`winmm.dll` + `RTXMFG-Streamline` + `nvngx_dlssnr.dll 310.9.16.0`) with **built-in SceneFeed DLAA + Dynamic MFG 6× + built-in DLSS 5** and **NO ReShade `dxgi.dll`** (ReShade `dxgi.dll` causes SceneFeed `skip=device/device`, starving depth, velocity, and DLSS 5). Alternatively, use `dlss5oneclick.exe` (native DX11 DLSS or Feeder + LumeniteFX) when SceneFeed isn't used. Pair with per-app **NVIDIA RTX HDR (`0x00DD48FB=1`)**.

#### Path D — Legacy D3D9 / 32-Bit Games (e.g., *Fable Anniversary*)
1. Wrap DX9 → D3D11 first using a Defender-clean official `dgVoodoo2` release (e.g., `2.87.3`, `d3d11_fl11_0`, 1 GB VRAM, watermark off) because `DLSS5_Feed.fx` requires D3D10+.
2. Pair with `DLSS5oneclick` Feeder (`dlss5-feed-host64.exe`) + known-compatible `renodx-dlss5` build and verify `300/300` feature-18 evaluations via `--test`.

### 4. Engineer Game & Emulator Settings
Edit the title's own config files (never leave defaults unverified):
- **Display:** `3840x2160`, Borderless Fullscreen, **HDR ON** (`1000 nits` peak) when native HDR is good — or in-game HDR OFF + **NVIDIA RTX HDR** DRS profile (`0x00DD48FB = 1`, plus `0x20D690F8 = 1` for Vulkan/OpenGL) whenever native HDR is absent or inferior. V-Sync OFF (or Mailbox on Vulkan), FPS limit = Unlimited / Display (`240 Hz`).
- **Quality:** Max all scalability/quality presets, 16× AF, Uncompressed textures, Aggressive VRAM (`32 GB` RTX 5090), DLSS Quality (or DLAA if base FPS easily exceeds 120+). Keep Ray Tracing / Lumen maxed unless live telemetry proves it blocks 240 FPS playability.
- **Xbox Controller:** Ensure XInput/SDL controller bindings are enabled and vibration is on; keep controller navigation working and avoid mouse-only capture locks.

### 5. Security & Live Validation (Mandatory)
1. Verify SHA-256 checksums for downloaded binaries, verify `Get-AuthenticodeSignature` = `Valid` (`NVIDIA Corporation`) on all `nvngx_*.dll` / `sl.*.dll` files, and run `MpCmdRun.exe -Scan -ScanType 3` on staged downloads.
2. Launch the real executable inside a single foreground validation command (wait 25–35s via `$p.WaitForExit(...)`, remembering child processes die when a shell exits — use `Win32_Process.Create` when launching detached for the user to play), capture logs (`ReShade.log`, `OptiScaler.log`, `MFG-Unlocker\RTXMFG-*.log`, `RTXMFG-Universal.status.json`, emulator logs), and **verify in actual 3D gameplay (not video-based main menus)** whenever possible:
   - Process alive and responding with zero crashes; check loaded modules for unintended hooks (e.g., `we-graphics-hook64.dll` or backed-up old DLLs)
   - DLSS 5 engaged / evaluations succeeding (typically `1.5–4 ms` at 1440p pre-SR on RTX 5090)
   - Frame Gen actively generating (`numFramesToGenerate > 0`, `Achieved 'good' FC feedback state`, real displayed FPS multiplying base FPS — watch out for `eDynamic` `numFramesToGenerate=0`!)
   - Reflex 2 camera-sync healthy (zero `camera and mouse motion disagree` spam) or cleanly disabled (`Enabled=0`) / native Reflex Boost active
   - HDR & 4K active (`ColorSpace=12` / `ST.2084` native HDR10, or `format=28` SDR + `TrueHDR v1.1.0` RTX HDR with `AutoHDREnable=0;`)
3. Turn verbose file logging back off (`LogToFile = false`), close the test instance cleanly, confirm no stray game/helper processes remain, and write a dated JSON install record under `C:\Users\tycox\Documents\Codex\2026-08-29\dlss-5-mod-download\outputs\`.
