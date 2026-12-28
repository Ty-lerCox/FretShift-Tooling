# Verified Config Templates & Local Binary Sources

## Verified Local NVIDIA-Signed Binaries

Keep checking signatures with `Get-AuthenticodeSignature` (`Status = Valid`, `CN=NVIDIA Corporation`):

- **DLSS 5 Neural Rendering (`nvngx_dlssnr.dll` `310.9.16.0`, SHA-256 `2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F`):**
  - `C:\Users\tycox\AppData\Local\VODKA-6x-Backups\Before-0.9.0-20261222-1030\active\dlss\nvngx_dlssnr.dll`
- **Reflex 2 Frame Warp (`nvngx_latewarp.dll` `310.7.0.0`, SHA-256 prefix `4CD075C16024`):**
  - `C:\Users\tycox\AppData\Local\VODKA-6x-Backups\Before-0.9.0-20261222-1030\active\dlss\nvngx_latewarp.dll`
- **Streamline SDK `v2.14.16` + DLSS `310.9.16.0` (`bin\x64`):**
  - `C:\Users\tycox\Documents\Codex\2026-08-29\dlss-5-mod-download\downloads\hellraiser-20261222\extracted\streamline\bin\x64\`
- **Tool Repositories:**
  - `faisalkindi/DLSS5oneclick` (ReShade 6.8.0 + `renodx-dlss5` manager)
  - `JeanueOW/reflex2warp` (D3D12 Reflex 2 Frame Warp ReShade add-on)
  - `dashdogy/MFG-Unlocker` (Dynamic MFG 240 FPS / 6×, Vulkan FG & Vulkan DLSS 5, SR/RR presets)
  - `NVIDIA-RTX/Streamline` (official signed Streamline & DLSS SDK binaries)

---

## Template 1: `MFG-Unlocker\RTXMFG-Universal.json` (DX12 Dynamic MFG — 240 FPS, up to 6×)

Use when `renodx-dlss5.addon64` runs DLSS 5 (MFG Unlocker detects RenoDX and passes DLSS 5 through automatically):

```json
{"followGame":false,"mode":"dynamic","multiplier":2,"dynamicTargetFrameRate":240,"dynamicMaxMultiplier":6,"dlssgPreset":0,"dlssgDefaults":1,"dlssSrPreset":0,"vsyncMode":0,"reflexFrameLimitFps":0,"generatedOnlyDebug":false,"intervalLogging":false,"version":13}
```

## Template 2: `MFG-Unlocker\RTXMFG-Universal.json` (Vulkan Fixed 2× Start + Up to 6× + Built-in DLSS 5)

Use on Vulkan titles/emulators (Dynamic MFG is unavailable on Vulkan; user starts at `2x` and can step up to `6x` via `Backspace`):

```json
{"followGame":false,"mode":"fixed","multiplier":2,"dynamicTargetFrameRate":240,"dynamicMaxMultiplier":6,"dlssgPreset":0,"dlssgDefaults":1,"dlssSrPreset":0,"vsyncMode":0,"reflexFrameLimitFps":0,"generatedOnlyDebug":false,"intervalLogging":false,"dlss5":true,"dlss5HookStage":0,"dlss5DefaultsVersion":3,"version":13}
```

---

## Template 3: `Reflex2Warp.ini` (D3D12 + DLSS Frame Gen + Xbox Controller)

Set `PivotMode=1` and `ProtectCharacter=0` for **first-person** games; set `PivotMode=0` and `ProtectCharacter=1` (and optionally `WarpMovementThirdPerson=1`) for **third-person** games. Set `PresentMode=0` when Frame Gen / Dynamic MFG is ON, or `PresentMode=1` if Frame Gen is OFF.

```ini
[Reflex2Warp]
Enabled=1
ToggleKey=119
CalibrateKey=120
TraceKey=121
PresentMode=0
PresentFpsCap=0
LatencyReduction=0
OutOfBandQueue=1
PresentLowLatencyQueue=1
PresentQueuedFrames=2
FollowGameCamera=1
UE4Camera=1
WarpMovement=1
WarpMovementThirdPerson=0
ProtectCharacter=0
SensitivityAuto=1
SensitivityYaw=0.022
SensitivityPitch=0.022
InvertY=0
AutoFov=1
Fov=90
FovHorizontal=1
MaxAngle=20
UseGameDepth=1
PivotMode=1
PivotDistance=3
UseReflexMarkers=1
PresentsAgo=1
SkipWhenCursorVisible=1
SkipWhenNoDlss=0
HudEnable=1
HudStreamline=1
HudPatterns=1
HudThreshold=0.03
HudDilate=1
HudMaxCoverage=0.4
WeaponMask=0
WeaponDepth=0.02
FrameGenerationSupport=1
CleanWarp=0
EdgeBlur=1
NearExclusion=0.75
```

---

## Template 4: `ReShade.ini` `[OVERLAY]` + `[RenoDX.DLSS5]` Clean-Startup Baseline

```ini
[OVERLAY]
ShowClock=0
ShowFPS=0
ShowFrameTime=0
ShowPresetName=0
ShowPresetTransitionMessage=0
ShowScreenshotMessage=0
TutorialProgress=4

[RenoDX.DLSS5]
NeuralUplift=1
NRHookPoint=1
NRPasses=1
NRDetailStability=2
NRToggleKey=117
NRScreenshotKey=116
UiWelcomed=1
UiIssueNotice=0
```

## Template 4B: `MFG-Unlocker\RTX40MFG-UI.ini` & `OptiScaler.ini` Clean-Startup Baseline

Pre-seed `MFG-Unlocker\RTX40MFG-UI.ini` so the menu stays hidden until `Backspace` is pressed:
```ini
[Overlay]
FirstLaunchMenuShown=1
```

In `OptiScaler.ini` `[Menu]`, keep startup completely silent until hotkeys (`Insert`/`Home`, `Page Up`) are pressed:
```ini
[Menu]
F5LowHint = false
DisableSplash = true
ShowFps = false
```

- `NRHookPoint=1` runs DLSS 5 at Render resolution (pre-SR) for high base FPS toward the 240 FPS target; switch to `0` (Upscaled) only if GPU headroom is abundant.
- Default hotkeys across all configured titles: `Home` (ReShade / DLSS 5 / Reflex 2), `F6` (DLSS 5 toggle), `F5` (DLSS 5 comparison shot), `F8` (Reflex 2 toggle), `F9` (Reflex 2 mouse calibration), `Backspace` (MFG Unlocker), `Alt+F3` (NVIDIA Overlay / RTX HDR live sliders).

---

## Template 5: NVIDIA DRS (NvAPI) RTX HDR Fallback & Vulkan DXGI Layering

Verified against NVIDIA Driver `621.47` (`nvapi64.dll`) and `Orbmu2k/nvidiaProfileInspector`:

| DRS Setting ID | Name | Value | Meaning |
| --- | --- | --- | --- |
| `0x00DD48FB` | Enable TrueHDR Feature (RTX HDR) | `0x00000001` | On (keeps NVIDIA Overlay `Alt+F3` sliders active) |
| `0x00DD48FC` | TrueHDR Peak Brightness | `0x000003F7` (`1015`) | PG32UCDM EDID peak nits (inherited from Global) |
| `0x00DD48FD` | TrueHDR Middle Grey | `0x00000032` (`50`) | Default mid-tones (inherited from Global) |
| `0x00DD48FE` | TrueHDR Contrast Control | `0x00000064` (`100`) | Neutral `0` (`0` = `-100`, `100` = `0`, `125` = `+25`) |
| `0x00DD48FF` | TrueHDR Saturation Control | `0x00000064` (`100`) | Neutral `0` (`0` = `-100`, `100` = `0`, `75` = `-25`) |
| `0x00432F84` | RTX HDR - Driver Flags (optional) | `0x00000002` | Driver-direct VeryHigh debanding (bypasses NVOverlay; disables live sliders — leave unset unless Overlay refuses to attach) |
| `0x20D690F8` | Vulkan/OpenGL Present Method | `0x00000001` | Prefer layered on DXGI Swapchain (required for Vulkan/OpenGL RTX HDR & Overlay) |
| `0xB0D384C0` | Smooth Motion - Enable (optional) | `0x00000001` | RTX 50 driver-level 2× FG fallback on apps lacking DLSS-G |

**Private NvAPI DRS QueryInterface IDs** (required for reading/writing hidden `0x00DD48FB..FF` and `0x00432F84` settings):
- `NvAPI_DRS_SetSetting` (private 5-arg): `0x8A2CF5F5` (`(hSession, hProfile, pSetting, 0, 0)`)
- `NvAPI_DRS_GetSetting` (private 5-arg): `0xEA99498D`
- `NvAPI_DRS_EnumSettings` (private): `0xCFD6983E`
- Standard DRS lifecycle: `Initialize=0x0150E828`, `CreateSession=0x0694D52E`, `LoadSettings=0x375DBD6B`, `CreateProfile=0xCC176068`, `CreateApplication=0x4347A9DE`, `FindApplicationByName=0xEEE566B2`, `SaveSettings=0xFCBC7E14`, `DestroySession=0xDAD9CFF8`, `Unload=0xD22BDD7E`.
- Note: `NVDRS_APPLICATION_V4` is `20492` bytes (`version = 20492 | (4 << 16)`), `NVDRS_PROFILE` is `4116` bytes (`version = 4116 | (1 << 16)`), `NVDRS_SETTING` is `12320` bytes (`version = 12320 | (1 << 16)`).
- Always verify `HKCU:\Software\Microsoft\DirectX\UserGpuPreferences` `DirectXUserGlobalSettings` keeps `AutoHDREnable=0;` so Windows Auto HDR never conflicts with RTX HDR.
