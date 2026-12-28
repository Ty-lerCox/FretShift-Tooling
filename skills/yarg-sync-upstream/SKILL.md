---
name: yarg-sync-upstream
description: Sync our custom YARG Real Guitar + Native Runtime Transpose build (`C:\Dev\YARG-RealGuitar` and `YARG.Core`) with the latest official `YARC-Official/YARG:dev` (and its exact pinned `YARG.Core` SHA) and/or new `extralifemike/YARG:realguitar` releases, using our 3-remote / 2-branch workflow, staging build with Addressables, automated DSP/tab/smoke verification, and atomic swap. Use whenever the user asks to update, upgrade, sync, or rebase YARG, pull latest upstream YARG main/dev, or pick up a new Real Guitar release.
---

# YARG Upstream Sync Workflow (`daily-build` + `runtime-transpose`)

Keep our custom **YARG Real Guitar** build current with **both** upstream `YARC-Official/YARG:dev` and `extralifemike/YARG:realguitar` while preserving our Native Per-Song Runtime Transpose, Smart Capo Subtraction, Virtual Standard E Tuning, pitch-shifted `GuitarMonitor` DSP, and WASAPI channel support.

## Architecture (3 Remotes, 2 Branches)

Repositories (outside OneDrive):
- `YARG`: `C:\Dev\YARG-RealGuitar`
- `YARG.Core`: `C:\Dev\YARG-RealGuitar\YARG.Core`

Remotes in both repos:
- `origin`: `Ty-lerCox/YARG` / `Ty-lerCox/YARG.Core` (our public GitHub forks; default branch `daily-build`)
- `realguitar`: `extralifemike/YARG` (`realguitar`) / `extralifemike/YARG.Core` (`realguitar`)
- `upstream`: `YARC-Official/YARG` (`dev`) / `YARC-Official/YARG.Core` (`master`)

Branches in both repos:
- **`runtime-transpose`**: Stays strictly based on `realguitar/realguitar` with our clean feature commit(s). Rebase onto `realguitar/realguitar` whenever `extralifemike` ships a new release (`v0.5.0+`).
- **`daily-build`**: Active playable integration branch. Merges `upstream/dev` (and the **exact** `YARG.Core` SHA pinned by `git ls-tree upstream/dev YARG.Core`, **never** unpinned `upstream/master` HEAD) plus `runtime-transpose`.

Key paths:
- Active build: `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom`
- Staging build: `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Staging`
- Previous rollback build: `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Prev`
- Unity editor: `C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Unity.exe`
- Unity CLI: `C:\Users\tycox\AppData\Local\Unity\bin\unity.exe`
- Songs dir: `C:\Users\tycox\OneDrive\Documents\OCTAVE\Auto-Chart Output`

## Safety Guardrails (NEVER Violate)
1. **Never touch official YARG v0.15.0 or backups**:
   - `C:\Users\tycox\AppData\LocalLow\YARC\YARG\release`
   - `C:\Users\tycox\AppData\LocalLow\YARC\YARG\release-backup-v0.15.0-*`
   - `C:\Users\tycox\AppData\Local\YARC\YARG Installs\*`
2. **Always build into `-Staging` first** and pass all verification gates before swapping into `YARG-RealGuitar-Custom`.
3. **Never invoke `Unity.exe` directly via `&` in PowerShell** (GUI PE detaches and is killed when the shell exits). Always run:
   ```powershell
   Start-Process -FilePath $unity -ArgumentList @("-batchmode","-quit","-projectPath","`"C:\Dev\YARG-RealGuitar`"","-buildTarget","Win64","-executeMethod","Editor.Build.CommandLineBuild.BuildWindows64","-buildOutput","`"$outExe`"","-logFile","`"$logFile`"") -Wait -PassThru
   ```
4. **Never blind-merge Unity YAML scenes** (`Assets/Scenes/Gameplay.unity`). Always take `upstream/dev`'s version and verify `_proGuitarPrefab` still points to `{fileID: 7381119128095886790, guid: 270202f4e2e948b79814fc26956827cf, type: 3}`.
5. **Always check `ProjectSettings/ProjectVersion.txt` on `upstream/dev`** before building; install a newer Unity editor via `unity install <ver> -c <changeset> -d C:\Dev\UnityEditors\<ver> -y --accept-eula --non-interactive --no-elevate` only if upstream upgraded Unity.

## Case A: Sync Latest `YARC-Official/YARG:dev`

1. **Tag pre-sync rollback points & fetch**:
   ```powershell
   $stamp = Get-Date -Format "yyyyMMdd"
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" tag -f "pre-sync-$stamp" HEAD
   git -C "C:\Dev\YARG-RealGuitar" tag -f "pre-sync-$stamp" HEAD
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" fetch upstream master
   git -C "C:\Dev\YARG-RealGuitar" fetch upstream dev
   git -C "C:\Dev\YARG-RealGuitar" ls-tree upstream/dev YARG.Core
   git -C "C:\Dev\YARG-RealGuitar" show upstream/dev:ProjectSettings/ProjectVersion.txt
   ```
2. **Merge the exact pinned `YARG.Core` SHA into `daily-build`**:
   ```powershell
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" checkout daily-build
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" merge --no-edit <pinned-core-sha>
   dotnet build "C:\Dev\YARG-RealGuitar\YARG.Core\YARG.Core\YARG.Core.csproj" -c Release
   dotnet build "C:\Dev\YARG-RealGuitar\YARG.Core\GuitarProLinker\GuitarProLinker.csproj" -c Release
   ```
   Verify our APIs survived: `AudioHelpers.IsPitchedStem`, `AudioManager.CreateMixer(..., int transposeSemitones)`, `GlobalAudioHandler.CreateMixer(..., int transposeSemitones = 0)`, `SongEntry.LoadAudio(..., int transposeSemitones, ...)`, `SongEntry.RealGuitarDefaultTranspose`, `SongEntry.TryLoadRealGuitarLink()`, `RealGuitarLink.DefaultTranspose`, `RealGuitarTranspose`, `ProGuitarNote.ApplyCapoDrop`, `VocalNote.TransposePitch`, `VocalsRangeShift.TransposePitch`, `SongChart.ApplyVocalTranspose`, plus `RefreshRealGuitarLink()` / `ApplyRealGuitarLink(chart)`.
3. **Merge `upstream/dev` into `YARG` `daily-build`**:
   ```powershell
   git -C "C:\Dev\YARG-RealGuitar" checkout daily-build
   git -C "C:\Dev\YARG-RealGuitar" merge --no-commit upstream/dev
   ```
   Check and preserve:
   - `.gitmodules`: keep `url = https://github.com/Ty-lerCox/YARG.Core.git` so `git clone --recursive` resolves our `YARG.Core` commits.
   - `Assets/Scenes/Gameplay.unity`: keep upstream scene + verify `_proGuitarPrefab: {fileID: 7381119128095886790, guid: 270202f4e2e948b79814fc26956827cf, type: 3}`.
   - `Assets/Script/Menu/Overshell/{ShownScreen,ScreenRows,Card,Band}.cs`: preserve our `ScreenId.KeyShift`, `RowPickKind.KeyShift`, `BuildKeyShiftPicker`, `PickKeyShift`, `RefreshKeyShift`, our `ScreenId.Account`, `RowPickKind.Account`, `RowPickKind.AccountAction`, `BuildAccountPicker`, `PickAccount`, `RunAccountAction`, `RefreshAccount`, and `GameMode.ProGuitar` exemptions in `Band.RestartWithChosenProfile`, `NeedsControllerMode`, and `FirstControllerMode`.
   - `Assets/Script/Accounts/`, `Assets/Script/Tour/`, `Assets/StreamingAssets/achievements.json`, `Assets/StreamingAssets/shop_catalog.json`, & `Assets/StreamingAssets/tours/core_tour.json`: preserve all sidecar Player Accounts, Bands, Split Career, Tour Mode, Gear Shop, Wallet/Ledger, and Achievements files, plus `AccountContainer.Init()` / `Destroy()` in `Assets/Script/Persistent/GlobalVariables.cs`, `YargPlayer.RefreshPresets()` Rowdy Crowd hook, `ScoreScreenMenu.cs` Tour abort hook, `ScoreCard.cs` + `PlayerNameDisplay.cs` badge display, and `MusicLibraryPopupMenu.cs` / `SongContainer.cs` / `FiltersMenu.cs` Active Band Filter & Tour/Shop shortcuts.
   - `Assets/Script/Menu/DifficultySelect/PlayerSelectionRules.cs` & `Assets/Script/Player/YargPlayer.cs`: allow `GameMode.ProGuitar` without a game controller (`CollectSongInstruments`, `CanPickInstrument`, `GetNoPlayableInstrumentsText`, `IsModePlayable`, and `YargPlayer.IsMissingController`).
   - `Assets/Script/Menu/ProfileList/ProfileSettingsCatalog.cs`: keep `GameMode.ProGuitar` in `GAME_MODES` (defaulting to `ProGuitar_22Fret`).
   - `Assets/Script/Menu/ProfileList/ProfileCenterPane.cs`: keep `GameMode.ProGuitar` in `_microphonesList.SetActive(...)`.
   - `Assets/Script/Menu/Filters/FiltersMenu.cs`: keep `_realGuitarEnabled` / `GetAllRealGuitarCached` using `SongContainer.LibraryRevision` naming.
   - `Assets/Script/Audio/Bass/{BassAudioManager,BassSong,BassStemPipeline,BassStemChannel}.cs`: preserve both upstream audio fixes (`SetSpeed(speed, pitch)`, updated `yarg_audio.dll`) and our `transposeSemitones` / `IsPitchedStem` / `_basePitchRatio`.
   - `Assets/Script/Gameplay/{GameManager,GameManager.Audio,GameManager.Loading}.cs`: preserve upstream fixes + `RealGuitarTuner.Active` pause guard + `SongTransposeSemitones` / `Chart.ApplyVocalTranspose` + `RecordAccountProgression()`.
   - `Assets/StreamingAssets/lang/en-US.json`: validate with Python `json.load(..., encoding='utf-8-sig')` and confirm `KeyShift`, `Account*`, and all `RealGuitar*` keys exist (and zero `<<<<<<<` / `>>>>>>>` markers).
   - If `Assets/packages.config` changed, run `nugetforunity restore "C:\Dev\YARG-RealGuitar"`.
   - Commit the merge with `git add -A && git commit`.

## Case B: Sync a New `extralifemike/YARG:realguitar` Release (`v0.5.0+`)

1. Fetch `realguitar realguitar` in both repos and tag `pre-rg-sync-<date>`.
2. Rebase `runtime-transpose` cleanly onto `realguitar/realguitar` in both `YARG.Core` and `YARG`.
3. Switch both repos to `daily-build` and `git merge runtime-transpose`.
4. Proceed straight to **Build & Verification Gates** below.

## Build, Verification Gates & Atomic Swap

1. Publish `GuitarProLinker` into `YARG-RealGuitar-Custom-Staging\Guitar Pro Linker`.
2. Build Unity `6000.3.5f2` Windows x64 Standalone into `YARG-RealGuitar-Custom-Staging\YARG.exe`.
   - Include Addressables whenever `Assets/Scenes`, `Assets/Settings/AddressableAssetsData`, or assets changed (omit `-skipAddressables`).
   - `-skipAddressables` is only safe for pure C#-script-only rebuilds.
3. Verify ALL gates against `-Staging`:
   - `ValidateRg` unit + all 3 song folders check against `Staging\Guitar Pro Linker\YARG.Core.dll` -> **PASS**.
   - `ValidateDsp` native pitch-shift check against `Staging\YARG_Data\Plugins\x86_64` (`bass.dll` + `yarg_audio.dll`) across `-2, -4, -5, +2` st -> **<= 15 cents error**.
   - Managed DLL symbol check (`Assembly-CSharp.dll` + `YARG.Core.Package.dll`) confirms `SongTransposeContainer`, `RealGuitarTranspose`, `ApplyVocalTranspose`, `ProcessMonitorPitchShift`, `BuildKeyShiftPicker`, `RealGuitarWasapiChannel`, and `OvershellStrip`.
   - Isolated live smoke test: launch `Staging\YARG.exe -persistent-data-path C:\Users\tycox\AppData\LocalLow\YARC\YARG\realguitar-daily-test -logFile <log> -offline`, wait 14s, close cleanly (`ExitCode = 0`), confirm `BASS Successfully Initialized` and zero startup exceptions from merged/custom code, delete `realguitar-daily-test`.
4. **Atomic Swap** (only after every gate passes):
   - Remove old `YARG-RealGuitar-Custom-Prev` if present.
   - Move `YARG-RealGuitar-Custom` -> `YARG-RealGuitar-Custom-Prev`.
   - Move `YARG-RealGuitar-Custom-Staging` -> `YARG-RealGuitar-Custom`.
   - Write `Launch Custom YARG Real Guitar.bat` inside `YARG-RealGuitar-Custom`.
   - Verify `release`, `release-backup-v0.15.0-*`, and `YARG Installs` remain untouched.
5. **Publish updated branches to `origin` (`Ty-lerCox/*`)** (always push `YARG.Core` before `YARG` so submodule pointers resolve cleanly):
   ```powershell
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" push origin daily-build runtime-transpose
   git -C "C:\Dev\YARG-RealGuitar" push origin daily-build runtime-transpose
   ```
