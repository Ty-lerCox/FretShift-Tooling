# PC Game Setup & Troubleshooting Guide (RTX 5090 — DLSS 5, Frame Gen, Reflex 2 & HDR)

**Rig Baseline:** NVIDIA GeForce RTX 5090 (Driver `621.47`) • AMD Ryzen 9 9950X3D • ASUS ROG Swift OLED PG32UCDM (`3840×2160` @ `240 Hz`, 10-bit HDR, ~1000–1015 nits peak, ~280 nits SDR white) + Samsung Q90A 4K TV (`120 Hz`) • Xbox Wireless Controllers  
**Target Profile:** Maximum clean visual quality → **240 FPS** with Multi-Frame Generation (Dynamic MFG up to `6×` when stable, or fixed `2×`–`6×`) → **DLSS 5 Neural Rendering ON** (NVIDIA-signed `nvngx_dlssnr.dll 310.9.16.0`) → **Reflex 2 Frame Warp** (or native Reflex Boost where Reflex 2 conflicts/unsupported) → **Native HDR10** (or **NVIDIA RTX HDR** fallback).

---

## 1. Architecture Decision Matrix (Pick the Right Stack First)

Never force one tool onto every game. Pick the stack by the game’s graphics API, native DLSS/FG support, and swapchain type:

| Game Archetype | Examples Verified | Recommended Stack | HDR Route | Reflex / Low Latency | Avoid / Known Dead-Ends |
|---|---|---|---|---|---|
| **Modern DX12 + Native DLSS SR & Native DLSS-G (DLSS 3/4)** | *Clive Barker’s Hellraiser: Revival* (UE 5.6) | `DLSS5oneclick` (ReShade **6.8.0** API 20 + `renodx-dlss5`) + signed `nvngx_dlssnr 310.9.16` + upgraded Streamline `2.14.16` / DLSS `310.9.16` + `MFG-Unlocker v1.8.1` (`version.dll`, Dynamic 240 FPS / 6×) | Native HDR10 PQ (`ColorSpace=12`) | `Reflex2Warp` (`F8` toggle) — disable (`Enabled=0`) if camera sync disagrees | ReShade `6.9+` (add-on hangs); leaving `Reflex2Warp` on when mouse/camera feels choppy |
| **Modern DX12 + Native DLSS SR Only (NO Native FG)** | *Kingdom Come: Deliverance II* (CryEngine, DXGI 1.0 swapchain) | `OptiScaler-F5 v0.1.43+` (`dxgi.dll`, `nvngx.dll_dlssnr.dll`) + signed `nvngx_dlssnr 310.9.16` + `nvngx_dlss 310.9.16` + signed Streamline `2.14.16` / `nvngx_dlssg 310.9.16` in `OptiScaler\streamline\` | In-game HDR OFF (`format=28` SDR) + **NVIDIA RTX HDR** (`0x00DD48FB=1`) if game uses FP16 scRGB | OptiScaler native Reflex (`LowLatencyInput=optiscaler`, `NativeLowLatencyBoost=true`) | `MFG-Unlocker` (sees `0` swap chains on DXGI 1.0); `ReShade64` + `Reflex2Warp` alongside OptiScaler Streamline (freezes); `ForceDMFG=true` + Global DRS FG overrides (`numFramesToGenerate=0`) |
| **Native Vulkan + Native DLSS SR (No DX12)** | *Baldur’s Gate 3* (Patch 8, Couch Co-op) | `OptiScaler-F5 v0.1.43+` (`dxgi.dll`, `VulkanUpscaler=dlss`, `MultiViewScreens=3` for split-screen) + `nvngx_dlssnr 310.9.16` + `nvngx_dlss 310.9.16` + `Ultimate-ASI-Loader` (`version.dll`) + `bg3fgvk` (`plugins\fgvk.asi` + signed Streamline `2.12.0`, 4× Vulkan FG) | Native 10-bit Vulkan HDR10 ST.2084 PQ preserved intact | Native Vulkan Reflex Boost (`VK_NV_low_latency2`) + Hardware Flip Metering (`VK_NV_present_metering`) | `MFG-Unlocker` SceneFeed bridge (`hdr10=0` causes pure-white HDR blowout); D3D12-only `Reflex2Warp` or Dynamic MFG; Global DRS FG overrides |
| **Older DX11 / UE4 (No Native DLSS, No Native HDR)** | *Life is Strange Remastered* (UE 4.23) | Keep **native DX11** (`-dx11` / `DefaultGraphicsRHI_DX11`) + `MFG-Unlocker v1.8.1` (`winmm.dll` + `RTXMFG-Streamline` + `nvngx_dlssnr 310.9.16`) using **built-in SceneFeed DLAA + Dynamic MFG 6× + built-in DLSS 5** | **NVIDIA RTX HDR** (`0x00DD48FB=1`, Windows Auto HDR OFF) | Streamline Reflex inside SceneFeed | Forcing `-dx12` on UE 4.23 (causes severe mesh/asset stretching); stacking ReShade `dxgi.dll` on top of SceneFeed (causes `skip=device/device`, starving depth/velocity/DLSS 5) |
| **Very Old DX9 / 32-Bit Games** | *Fable Anniversary* (Win32 DX9) | `dgVoodoo2 2.87.3` (`D3D9.dll` → `d3d11_fl11_0`, 1 GB VRAM, watermark off) + `DLSS5oneclick` Feeder (`DLSS5_Feed.fx` + Lumenite Kernel + `dlss5-feed-host64.exe`) + compatible classic `renodx-dlss5` build | **NVIDIA RTX HDR** (`0x00DD48FB=1`) | Game native / driver | Running Feeder directly on DX9 (`DLSS5_Feed.fx` requires D3D10+); mismatched newer RenoDX crashing `0xC0000005` in `D3D12Core.dll` |
| **Console Emulators (Vulkan + Native Streamline DLSS)** | *Zelda: Ocarina of Time* (Switch 2 / Fritchii v6.5) | Upgrade emulator `user\streamline\` to signed Streamline `2.14.16` + `nvngx_dlss 310.9.16` + `MFG-Unlocker v1.8.1` (`winmm.dll`) + `nvngx_dlssnr 310.9.16` (Vulkan DLSS 5) + emulator High Refresh (`240 Hz`) | Per-app DRS **`0x20D690F8=1`** (*Prefer layered on DXGI Swapchain*) + **`0x00DD48FB=1`** (**RTX HDR ON**) | `NvLowLatencyVk.dll` + `sl.pcl.dll` + Mailbox | Injecting D3D12 ReShade/`dxgi.dll`; running two Streamline interposers (SceneFeed auto-gates off); modifying configs mid-shader-compile |

---

## 2. Top Failure Modes — Symptom → Exact Cause → Proven Fix

### A. Frame Generation & "Fake Low FPS" Traps

#### 1. Overlay shows absurdly low base FPS (`15–21 FPS`), total FPS looks capped at `90–120`, and lowering graphics barely reaches 240
- **Where we hit it:** *Kingdom Come: Deliverance II* (`OptiScaler-F5` + Streamline `2.14.16`).
- **Exact log signs (`OptiScaler.log`):**
  ```text
  [NGXSecureLoadFeature] Feature dlssg override enabled
  dlfgPresent.cpp:1220[presentCommon] DLSS-G interpolation state changed from disabled to enabled (mode=sl::DLSSGMode::eDynamic, numFramesToGenerate=0, SyncInterval=0)
  ```
- **Root cause:** Two things combined:
  1. Your Global NVIDIA App profile enables `0x10308298 = 4` (Override DLSSG mode = Dynamic), `0x10E41E03 = 1` (Enable DLSS-FG override), and `0x10E41E06 = 1` (Enable Streamline override).
  2. OptiScaler’s `ForceDMFG = true` sent `sl::DLSSGMode::eDynamic`, which on KCD2 stayed stuck at **`numFramesToGenerate = 0`** (literally zero generated frames!).
  3. Meanwhile, OptiScaler’s FPS overlay saw `InterpolationCount = 5` (`6×`) in config and **divided the real ~91 FPS by 6**, displaying a fake `15.3` base FPS.
- **Proven fix:**
  1. Always clear those 3 per-app NVIDIA DRS overrides on games using injected Streamline (`OptiScaler-F5`, `bg3fgvk`):
     - `0x10308298 = 0` (`Override DLSSG mode = App controlled`)
     - `0x10E41E03 = 0` (`Enable DLSS-FG override = Off`)
     - `0x10E41E06 = 0` (`Enable Streamline override = Off`)
     *(This leaves your Global Base Profile and Global DLSS SR Preset M untouched.)*
  2. In `OptiScaler.ini` `[DLSSG]`, set **`ForceDMFG = false`** and use fixed **`InterpolationCount = 2` (3×)** or **`3` (4×)** (up to `5` = `6×`).
  3. **Verify real base FPS independently:** Check `OptiScaler.log` for `numFramesToGenerate=N` (`N > 0`) AND check the real render rate (`600 frames` elapsed time on `DlssNr_Dx12::Dispatch` — e.g. `600 / 9.4s = 63.8 real base FPS × 4 = 255 displayed FPS`).
  - *Result in KCD2:* Jumped immediately from `90.8 FPS` (`numFramesToGenerate=0`) to **`261.1 avg FPS` (`3.83 ms` flat pacing)** at 4×!

#### 2. `MFG-Unlocker` loads cleanly, menu opens, but Frame Gen never turns on
- **Where we hit it:** *Kingdom Come: Deliverance II*, *Fritchii / Zelda OoT*.
- **Exact log signs (`MFG-Unlocker\RTXMFG-*.log` / `status.json`):**
  - `swap chains seen so far 0` / `no_swap_chain_seen` / `engine_new_to_scenefeed` (DXGI 1.0 `IDXGIFactory::CreateSwapChain` in CryEngine / older engines).
  - Or SceneFeed gated off because the app/emulator already loads its own `sl.interposer.dll` without `sl.dlss_g` (*Fritchii*).
- **Proven fix:**
  - **DX12 game with native DLSS SR:** Switch to **`OptiScaler-F5`** (`dxgi.dll` + `OptiScaler\streamline\`).
  - **Vulkan emulator with native Streamline (`sl.dlss` only):** Keep `MFG-Unlocker` (`winmm.dll`) for Vulkan DLSS 5, use emulator native High Refresh (`240 Hz`), or optionally enable **NVIDIA Smooth Motion (`0xB0D384C0 = 1`)** for 2× driver-level Vulkan FG.

#### 3. OptiScaler `F5Low` (`FrameGenerator = dlssg`) stalls at 1× (`waits 50%`)
- **Where we hit it:** *Kingdom Come: Deliverance II*.
- **Root cause:** `F5Low` runs DLSS-G through its own private `plugins\f5low_streamline` copy, bypassing OptiScaler’s KCD2-specific application-owned frame-latency waitable fix.
- **Proven fix:** On games with custom frame-latency waitable quirks (like KCD2), use direct **`[FrameGen] FGOutput = dlssg`** with `ForceDMFG = false` rather than `FGOutput = f5low`.

#### 4. High CPU load (`800–1100%`) / thread contention under OptiScaler
- **Where we hit it:** *Kingdom Come: Deliverance II* (CryEngine).
- **Root cause:** `[OptiFG] HUDFix = true` with `DisableHUDFix = auto` (`false`) and `UseShards = auto` (`false`) installs startup D3D12 hooks on `CreateRTV/SRV/UAV/OMSetRenderTargets/Draw/Dispatch` behind a single mutex. **Unchecking `HUDFix` live in the menu does NOT remove these startup hooks.**
- **Proven fix:** Set **`[OptiFG] DisableHUDFix = true`** and **`HUDFix = false`** in `OptiScaler.ini` before launch (ML frame generators like DLSS-G handle HUD elements well; if a specific game ever shows HUD ghosting, re-enable with `UseShards = true`).

#### 5. FPS drops to ~30 FPS when Alt-Tabbing out
- **Root cause:** Completely normal. Streamline DLSS-G automatically pauses frame generation whenever the game window loses focus, and many engines throttle unfocused background rendering to 30 FPS. Always measure FPS with the game window focused!

#### 6. FPS counter doesn’t show generated frames (or shows conflicting numbers)
- **Root cause:** In-game FPS counters (e.g., KCD2 `attributes.xml fps=1`) only count **base rendered frames**, never Streamline DLSS-G generated frames. Conversely, OptiScaler’s overlay divides total FPS by the *configured* multiplier even if `numFramesToGenerate = 0`.
- **Proven fix:** Cross-check with **OptiScaler Detailed FPS overlay (`Page Up`)**, **NVIDIA Overlay (`Alt+R`)**, and `OptiScaler.log` (`numFramesToGenerate=N` + 600-frame elapsed timer).

---

### B. NVIDIA Reflex 2 Frame Warp (`reflex2warp`) Pitfalls

#### 7. High FPS counter (`200+ FPS`) yet camera/cursor feels choppy, sluggish, or desynced
- **Where we hit it:** *Clive Barker’s Hellraiser: Revival* (4× Dynamic MFG + `Reflex2Warp v0.7.4`).
- **Exact log signs (`ReShade.log`):**
  - `camera and mouse motion disagree`
  - High missed camera-sync count across MFG frame groups (e.g., `152/641` synced = 76% failed)
  - Thousands of missed depth writes (`2559` pending/missed depth writes)
- **Proven fix:** Press **`F8`** live in-game to toggle `Reflex2Warp` off and test mouse/stick smoothness immediately. If turning it off fixes the feel, save **`Enabled=0`** in `Reflex2Warp.ini` (keeping standard Streamline NVIDIA Reflex active for low latency without Frame Warp).

#### 8. Game freezes on launch or throws `sl.dlss_g presentCommon` exceptions with `Reflex2Warp` + `OptiScaler`
- **Where we hit it:** *Kingdom Come: Deliverance II* (`PID 29480`, `Responding=False`, repeated `writeMiniDump`).
- **Root cause:** `Reflex2Warp` hooks `slSetTag`, `slSetTagForFrame`, and `slSetConstants`, which crashes/freezes when stacked onto `OptiScaler-F5`’s synthetic Streamline endpoints.
- **Proven fix:** **Never combine `ReShade64` + `Reflex2Warp` with `OptiScaler-F5`’s injected Streamline.** Remove `ReShade64.dll` / `reflex2warp*` / `nvngx_latewarp.dll` and use OptiScaler’s built-in Reflex (`LowLatencyInput = optiscaler`, `NativeLowLatencyBoost = true`).

#### 9. Reflex 2 does nothing on Vulkan or DX11 games
- **Root cause:** `JeanueOW/reflex2warp` is D3D12 + ReShade only, and NVIDIA’s `nvngx_latewarp.dll 310.7.0.0` is a pass-through on Vulkan.
- **Proven fix:** Do not install `reflex2warp` into Vulkan/DX11 titles; use native Vulkan Reflex (`VK_NV_low_latency2` / `NvLowLatencyVk.dll` + `sl.reflex.dll`) or DX11 Streamline Reflex instead.

---

### C. HDR & Color Pipeline Pitfalls

#### 10. Blinding pure-white blown-out HDR screen
- **Where we hit it:** *Baldur’s Gate 3* (with `MFG-Unlocker` SceneFeed).
- **Root cause:** `MFG-Unlocker`’s SceneFeed presentation bridge ran with `hdr10=0` (SDR swapchain) while BG3 output native 10-bit PQ HDR10 (`ST.2084`), clipping the entire image to white.
- **Proven fix:** On native Vulkan HDR10 titles like BG3, use a native Vulkan FG path (`bg3fgvk` + `OptiScaler-F5`) that preserves `VK_FORMAT_A2B10G10R10_UNORM_PACK32` + `ST.2084` metadata intact (`vkSetHdrMetadataEXT`).

#### 11. FP16 scRGB Native HDR breaks or degrades OptiScaler DLSS-G
- **Where we hit it:** *Kingdom Come: Deliverance II* (`r_HDROutput=1` created `format=10` `eFormatRGBA16F`, 64-bit per pixel; `Kcd2Hdr::ApplyQuirk` logged `WHGame.dll callback unrecognized or not writable`).
- **Proven fix:** Disable in-game HDR (`r_HDROutput=0`, fast 8-bit `format=28` SDR swapchain) and enable **NVIDIA RTX HDR** (`0x00DD48FB = 1`, `TrueHDR v1.1.0`) per-app while keeping **Windows Auto HDR OFF (`AutoHDREnable=0;`)**.

#### 12. NVIDIA RTX HDR doesn’t engage on Vulkan / OpenGL games or emulators
- **Where we hit it:** *Fritchii / Zelda: Ocarina of Time*.
- **Root cause:** Native Vulkan/OpenGL swapchains bypass Windows DXGI composition and RTX HDR.
- **Proven fix:** Create a per-app NVIDIA DRS profile setting:
  - **`0x20D690F8 = 1`** (*Vulkan/OpenGL Present Method = Prefer layered on DXGI Swapchain*)
  - **`0x00DD48FB = 1`** (*Enable TrueHDR Feature = On*)
  - Leave `0x00432F84` unset so `Alt+F3` live sliders stay editable (only set `0x00432F84 = 0x00000002` driver-direct VeryHigh debanding if NVIDIA Overlay refuses to attach to an uncatalogued `.exe`).
  - Always verify `HKCU:\Software\Microsoft\DirectX\UserGpuPreferences` → `DirectXUserGlobalSettings` contains `AutoHDREnable=0;`.

#### 13. Black screen after editing HDR values in XML/LSX configs
- **Where we hit it:** *Baldur’s Gate 3* (`graphicSettings.lsx`).
- **Root cause:** Writing integer `type="4"` instead of float `type="2"` for `HDRMaxNits` / `HDRPaperWhite` corrupts exposure buffer initialization.
- **Proven fix:** Always preserve exact config schema types when editing XML/LSX files (and keep a vanilla backup before editing).

---

### D. DLSS 5 Neural Rendering, Legacy Engines & Injection Pitfalls

#### 14. OptiScaler silently loads an OLD backed-up `nvngx_dlss.dll`
- **Where we hit it:** *Kingdom Come: Deliverance II*.
- **Exact log sign:** `Util::FindFilePath nvngx_dlss.dll found at ...\Bin\Win64MasterMasterSteamPGO\CodexBackups\...\Win64Shared\nvngx_dlss.dll`.
- **Root cause:** `OptiScaler` recursively searches subdirectories of the game executable folder for `nvngx_*.dll`.
- **Proven fix:**
  1. **Always put `CodexBackups\` at the game root (OUTSIDE the executable folder)** whenever OptiScaler is installed.
  2. Explicitly pin `[Libraries] NvngxDlssPath = ..\Win64Shared\nvngx_dlss.dll` (or the exact path) in `OptiScaler.ini` when `nvngx_dlss.dll` lives in a shared/sibling folder.

#### 15. Assets / meshes stretching across the screen in older UE4 games
- **Where we hit it:** *Life is Strange Remastered* (UE 4.23).
- **Root cause:** Forcing `-dx12` on older UE 4.23 games breaks vertex/skeletal skinning.
- **Proven fix:** Keep older UE4 titles on native **DX11** (`-dx11`, `DefaultGraphicsRHI=DefaultGraphicsRHI_DX11`) and use `MFG-Unlocker`’s DX11 SceneFeed + built-in DLSS 5 instead of forcing DX12.

#### 16. `NR is idle - DLSS upscaling is off` banner / SceneFeed `skip=device/device`
- **Where we hit it:** *Life is Strange Remastered*.
- **Root cause:** Stacking ReShade (`dxgi.dll`) + `renodx-dlss5` on top of `MFG-Unlocker` SceneFeed intercepted the DXGI device before SceneFeed could hook depth and velocity buffers (`skip=device/device`), leaving both DLSS SR and DLSS 5 idle.
- **Proven fix:** Pick **one** owner! On non-DLSS DX11 games using `MFG-Unlocker` SceneFeed, remove ReShade/`renodx-dlss5` and let `MFG-Unlocker` run its own built-in DLSS 5 (`"dlss5": true`, `nvngx_dlssnr.dll 310.9.16.0` beside the exe).

#### 17. DirectX 9 (32-bit) games reject `DLSS5_Feed.fx` or crash inside `dlss5-feed-host64.exe`
- **Where we hit it:** *Fable Anniversary*.
- **Root cause:** `DLSS5_Feed.fx` requires D3D10+; newer `renodx-dlss5` builds can throw `0xC0000005` in `D3D12Core.dll` when paired with the 64-bit feeder host.
- **Proven fix:** Wrap DX9 → D3D11 with a Defender-clean official `dgVoodoo2` release (`2.87.3`, `d3d11_fl11_0`), pin the known-compatible classic `renodx-dlss5` build, and validate with `dlss5-feed-host64.exe --test` (`300/300` feature-18 evaluations).

#### 18. Split-screen co-op only applies DLSS 5 to one half (or breaks)
- **Where we hit it:** *Baldur’s Gate 3* couch co-op.
- **Proven fix:** In `OptiScaler.ini` `[DlssNr]`, set **`MultiViewScreens = 3`** (bitmask `1 + 2` = both left and right split-screen views) with `RunBeforeSR = true`.

#### 19. Third-party overlays / trainers (`Wand` / `WeMod`) hooking the D3D12 swapchain
- **Where we hit it:** *Kingdom Come: Deliverance II* (`we-graphics-hook64.dll` from `C:\ProgramData\obs-studio-hook\` injected by Wand).
- **Proven fix:** Check loaded modules of the running game process for `obs-studio-hook`, `we-graphics-hook64.dll`, `RTSS`, or `SpecialK`. Disable in-game overlay hooks inside trainer apps (trainers still work without hooking D3D12 `Present`).

#### 20. Launcher silently overrides API, or Steam Cloud restores old broken mods
- **Where we hit it:** *Baldur’s Gate 3* (`LariLauncher` silently launching `bg3_dx11.exe`; Steam Cloud / `modsettings.lsx` restoring old mods).
- **Proven fix:** Configure the launcher’s own serialized preferences (`DefaultRenderingBackend=0`, `OverrideRenderingBackend=true`), add `--skip-launcher` if desired, and audit `bin\`, `Data\`, `%LOCALAPPDATA%\...\Mods`, `modsettings.lsx`, and `mod.io` cache after installs.

#### 21. Hotkey collisions between overlays and in-game mod menus
- **Where we hit it:** *Baldur’s Gate 3* (`BG3-MCM` and `OptiScaler` both defaulted to `Insert`).
- **Proven fix:** Standardize hotkeys and remap OptiScaler via `[Menu] ShortcutKey = 0x24` (`Home`) whenever a game/mod owns `Insert`:
  - `Home` / `Insert`: ReShade or OptiScaler menu
  - `Page Up` / `Page Down`: OptiScaler FPS overlay toggle / layout cycle
  - `F6` (ReShade) or `\` (OptiScaler): DLSS 5 toggle
  - `F8` / `F9`: Reflex 2 toggle / calibrate
  - `Backspace`: MFG Unlocker menu
  - `Alt+F3`: NVIDIA RTX HDR live sliders
  - `End` / `Numpad *`: `bg3fgvk` Vulkan FG cycle / toggle

#### 22. Main menu validation lies — always test inside loaded 3D gameplay!
- **Where we hit it:** *Kingdom Come: Deliverance II* (Bink video main menu), *Fritchii*, *BG3*.
- **Root cause:** Many main menus are pre-rendered videos or static 2D scenes that never invoke DLSS SR, DLSS 5, or DLSS-G.
- **Proven fix:** Startup checks prove DLL loading and crash-free init, **not** active DLSS 5 or Frame Gen. Always verify inside a loaded 3D save (`onGameplayStarted()`, active `DlssNr_Dx12::Dispatch` elapsed ms, `numFramesToGenerate > 0`, and live screenshot/overlay verification).

#### 23. Hidden "Experimental" presets tank base FPS 5×–8× for negligible visual gain
- **Where we hit it:** *Kingdom Come: Deliverance II* (`Engine.pak` CVarGroups: Experimental `5` sets grass distance **8×** Ultra `192 vs 24`, Object Detail LOD **5×** Ultra `300 vs 60`, and shadow pool budget **8×** Ultra `40,000 vs 5,000`).
- **Proven fix:** Inspect engine CVarGroups or DF/HUB benchmarks before blindly maxing "Experimental" tiers. Keep Experimental where it visibly shines (e.g., Textures, Characters, Shadows, Volumetrics in KCD2) and Ultra on hidden geometry/grass multipliers.

---

## 3. Quick Diagnostic Checklist (Run Before Guessing!)

When any game feels slower, choppier, or uglier than an RTX 5090 should deliver:

1. **Check live GPU + CPU telemetry first (`nvidia-smi` + per-process CPU %):**
   - GPU at ~95–100% / ~450–550 W → GPU-bound (check render res `2560×1440` vs native `3840×2160`, RT/Experimental presets, or FP16 swapchain overhead).
   - GPU at <75% while CPU spikes → CPU/sync bottleneck (check `DisableHUDFix`, third-party overlay hooks like `we-graphics-hook64.dll`, frame caps, or Waitable/Reflex conflicts).
2. **Check loaded modules of the running game PID:**
   - Verify `nvngx_dlss.dll`, `nvngx_dlssnr.dll`, `nvngx_dlssg.dll`, and `sl.*.dll` are ALL loading from the intended folders (not `CodexBackups`, not old driver fallbacks).
   - Spot unexpected hooks (`we-graphics-hook64.dll`, `RTSS`, `SpecialK`, duplicate `dxgi.dll`).
3. **Check NVIDIA DRS (`nvapi64.dll` private QueryInterface):**
   - For **injected Streamline / OptiScaler / `bg3fgvk`**, verify per-app `0x10308298=0`, `0x10E41E03=0`, `0x10E41E06=0`.
   - For **RTX HDR fallback**, verify `0x00DD48FB=1` (plus `0x20D690F8=1` for Vulkan/OpenGL) and `AutoHDREnable=0;`.
   - Remember `NVDRS_SETTING` `u32CurrentValue` sits at byte offset **`8220`** (12,320-byte struct).
4. **Capture ONE brief gameplay log (`LogToFile = true`, `LogLevel = 2`, then turn back `false`!):**
   - Confirm `Render Resolution` (`2560x1440` Quality vs `3840x2160` DLAA).
   - Confirm `DLSS-NR elapsed` (~`1.5–3 ms` at 1440p pre-SR on RTX 5090).
   - Confirm `numFramesToGenerate > 0` (NOT `0` under `eDynamic`!).
   - Confirm `format=28` (SDR) or `ColorSpace=12` / `ST.2084` (HDR10 PQ) — avoid unsupported `format=10` (FP16 scRGB) under OptiScaler DLSS-G.
   - Confirm `Achieved 'good' FC feedback state` and `fullscreen iFlip is 1`.
5. **Confirm `ReShade.log` if Reflex 2 is installed:**
   - Look for `camera and mouse motion disagree` or high missed depth writes → hit `F8` and set `Enabled=0` in `Reflex2Warp.ini`.
6. **Always clean up & verify security:**
   - Verify `Get-AuthenticodeSignature` = `Valid (NVIDIA Corporation)` on every NVIDIA DLL.
   - Run `MpCmdRun.exe -Scan -ScanType 3` on staged downloads — never disable Defender.
   - Turn `LogToFile = false` once verified so log I/O never adds stutter.

---

## 4. Verified Game Roster (Living Reference)

| Game | API / Engine | Active Stack | HDR | Verified Result | Install Record |
|---|---|---|---|---|---|
| **Clive Barker’s Hellraiser: Revival** | DX12 (UE 5.6.1) | ReShade 6.8.0 + `renodx-dlss5 10.8.0` + `nvngx_dlssnr 310.9.16` + Streamline `2.14.16` + `MFG-Unlocker v1.8.1` (`version.dll`, Dynamic 240/6×); `Reflex2Warp` `Enabled=0` (camera-sync fix) | Native HDR10 PQ (`ColorSpace=12`) | **200+ FPS** smooth, DLSS 5 `99.82%` engaged, all Epic | [hellraiser-revival-dlss5-reflex2-install-20261222.json](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/hellraiser-revival-dlss5-reflex2-install-20261222.json) |
| **Kingdom Come: Deliverance II** | DX12 (CryEngine, DXGI 1.0) | `OptiScaler-F5 v0.1.43` (`dxgi.dll`) + `nvngx_dlssnr 310.9.16` + `nvngx_dlss 310.9.16` + Streamline `2.14.16` / `nvngx_dlssg 310.9.16` (`FGOutput=dlssg`, `ForceDMFG=false`, `4×`, `DisableHUDFix=true`, per-app DRS FG overrides cleared) | SDR (`format=28`) + **NVIDIA RTX HDR** (`0x00DD48FB=1`) | **250–265 FPS** (`261.1 avg`, `3.83 ms` flat, `65` base, DLSS 5 `1.88 ms`), Ultra + Exp Textures/Chars/Shadows/Volumetrics | [kcd2-setup-20261223.json](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/kcd2-setup-20261223.json) |
| **Baldur’s Gate 3 (Patch 8 Co-op)** | Vulkan | `OptiScaler-F5 v0.1.43` (`dxgi.dll`, `Home`, `MultiViewScreens=3`) + `nvngx_dlssnr 310.9.16` + `nvngx_dlss 310.9.16` + `Ultimate-ASI-Loader` (`version.dll`) + `bg3fgvk v1.2.1` (4× Vulkan FG, Streamline `2.12.0`, DRS FG overrides cleared) + BG3SE v33 + MCM + Reliable Rolls | Native 10-bit Vulkan HDR10 PQ (`ST.2084`) | **360–408 FPS** (`90–102` base × `4×`), clean HDR10, 2-player Xbox co-op + Always Roll 20 | [baldurs-gate-3-setup-20261222.json](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/baldurs-gate-3-setup-20261222.json) |
| **Life is Strange Remastered** | DX11 (UE 4.23) | Native DX11 + `MFG-Unlocker v1.8.1` (`winmm.dll`, `RTXMFG-Streamline`, SceneFeed 4K DLAA + Dynamic MFG 6× + built-in DLSS 5 `310.9.16`, no ReShade) | **NVIDIA RTX HDR** (`0x00DD48FB=1`) | **~74 base → 3×–4× Dynamic MFG**, full-4K DLSS 5 active (`0` failures), zero mesh stretching | [life-is-strange-remastered-setup-20261222.json](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/life-is-strange-remastered-setup-20261222.json) |
| **Zelda: Ocarina of Time (Switch 2)** | Vulkan (Fritchii v6.5) | Native `user\streamline\` upgraded (`2.14.16` / `310.9.16`) + `MFG-Unlocker v1.8.1` (`winmm.dll`) + `nvngx_dlssnr 310.9.16` + Wayfarer v1.2.0 | DXGI Layered (`0x20D690F8=1`) + **NVIDIA RTX HDR** (`0x00DD48FB=1`) | 4K (`1440p→2160p`), `240 Hz` High Refresh, Vulkan DLSS 5 armed | [oot-fritchii-dlss5-setup-20261222.json](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/oot-fritchii-dlss5-setup-20261222.json) |
| **Fable Anniversary** | DX9 → DX11 (Win32) | `dgVoodoo2 2.87.3` (`d3d11_fl11_0`) + `DLSS5oneclick` Feeder (`DLSS5_Feed.fx` + Lumenite Kernel + `dlss5-feed-host64.exe`) + classic compatible `renodx-dlss5` (`0.2026.827.2036`) | **NVIDIA RTX HDR** (`0x00DD48FB=1`) | Feature-18 DLSS 5 verified (`300/300` test + live frames) | [Fable-Anniversary-DLSS5-status-20260914.md](file:///C:/Users/tycox/Documents/Codex/2026-08-29/dlss-5-mod-download/outputs/Fable-Anniversary-DLSS5-status-20260914.md) |
