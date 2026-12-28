# Bare-Metal Disaster Recovery Runbook (Fresh Windows 11 PC)

If the primary development drive died today, follow this checklist in order to rebuild the **entire FretShift / Custom YARG Real Guitar game engine, GPU auto-charting studio, proprietary OCTAVE/STRUM patches, global Antigravity skills, validation harnesses, and song libraries** from scratch on a fresh Windows 11 PC.

---

## Phase 1 — Core Windows 11 Workstation Prerequisites

1. **NVIDIA Driver & GPU Check (RTX 5090 `sm_120`):**
   - Install latest NVIDIA Game Ready / Studio Driver supporting CUDA 12.8+.
   - Verify `nvidia-smi` reports the GPU cleanly.
2. **Core CLI Toolchain (`winget`):**
   ```powershell
   winget install --id Git.Git -e
   winget install --id GitHub.cli -e
   winget install --id Microsoft.DotNet.SDK.8 -e
   winget install --id Python.Python.3.12 -e
   winget install --id Unity.UnityHub -e
   winget install --id Google.Drive -e
   ```
3. **Authenticate GitHub CLI & Mount Google Drive (`G:\My Drive\`):**
   - Run `gh auth login` (authenticate as `Ty-lerCox` with `repo` scope for private repo access).
   - Sign in to **Google Drive for Desktop** and mount Drive at **`G:\`** so `G:\My Drive\Rockband\Charted Songs AI` and `G:\My Drive\Rockband\Charted Songs Legacy` resolve at their canonical paths.

---

## Phase 2 — Clone Private Backup & Restore Global Antigravity Skills + Workspace

1. **Clone `Ty-lerCox/FretShift-Private-Tooling` (Strictly Private):**
   ```powershell
   New-Item -ItemType Directory -Path "C:\Dev" -Force | Out-Null
   gh repo clone Ty-lerCox/FretShift-Private-Tooling "C:\Dev\FretShift-Private-Backup"
   ```
2. **Restore All 8 Global Antigravity Skills into `%USERPROFILE%\.gemini\config\skills\`:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\restore-skills.ps1"
   ```
   Restores: `yarg-song-charter`, `yarg-song-transposer`, `yarg-sync-upstream`, `thread-orchestrator`, `codex-thread-migrate`, `couch-tv-game-launch`, `dlss-game-setup`, and `game-visual-walkthrough`.
3. **Restore `C:\Dev\YARG-Workspace\` Core Files:**
   ```powershell
   New-Item -ItemType Directory -Path "C:\Dev\YARG-Workspace\tabs" -Force | Out-Null
   Copy-Item -Path "C:\Dev\FretShift-Private-Backup\workspace-core\*" -Destination "C:\Dev\YARG-Workspace" -Recurse -Force
   ```

---

## Phase 3 — Unity `6000.3.5f2` & FretShift / YARG Game Repositories

1. **Install Unity `6000.3.5f2` (`changeset 3fa8bc678cb0`) Outside OneDrive:**
   - Sign into **Unity Hub** once and activate the Personal/Pro license.
   - Install Editor `6000.3.5f2` with **Windows Build Support (Mono)** into `C:\Dev\UnityEditors\6000.3.5f2`:
     ```powershell
     & "C:\Program Files\Unity Hub\Unity Hub.exe" -- --headless install --version 6000.3.5f2 --changeset 3fa8bc678cb0 --module windows-mono --childModules
     ```
2. **Clone `Ty-lerCox/YARG` (FretShift) + `Ty-lerCox/YARG.Core` Submodule & Configure 3-Remote Architecture:**
   ```powershell
   git clone --recursive https://github.com/Ty-lerCox/YARG.git "C:\Dev\YARG-RealGuitar"

   # Configure main repo remotes & branches
   git -C "C:\Dev\YARG-RealGuitar" remote add realguitar https://github.com/extralifemike/YARG.git
   git -C "C:\Dev\YARG-RealGuitar" remote add upstream https://github.com/YARC-Official/YARG.git
   git -C "C:\Dev\YARG-RealGuitar" fetch --all
   git -C "C:\Dev\YARG-RealGuitar" checkout runtime-transpose
   git -C "C:\Dev\YARG-RealGuitar" checkout daily-build

   # Configure YARG.Core submodule remotes & branches
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" remote add realguitar https://github.com/extralifemike/YARG.Core.git
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" remote add upstream https://github.com/YARC-Official/YARG.Core.git
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" fetch --all
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" checkout runtime-transpose
   git -C "C:\Dev\YARG-RealGuitar\YARG.Core" checkout daily-build
   ```
   *(Note: If the GitHub fork was renamed to `Ty-lerCox/FretShift`, GitHub automatically redirects `Ty-lerCox/YARG.git` -> `Ty-lerCox/FretShift.git`, or clone `https://github.com/Ty-lerCox/FretShift.git` directly.)*

---

## Phase 4 — OCTAVE `v1.0.32` GPU Bootstrap + Proprietary Patch Restore

1. **Install OCTAVE `v1.0.32`:**
   - Install OCTAVE to its default path `%LOCALAPPDATA%\Programs\octave\octave.exe`.
2. **Run First-Launch CUDA Bootstrap:**
   - Open OCTAVE once and allow it to bootstrap:
     - `%APPDATA%\octave\python-runtime\python\python.exe` (`Python 3.12.10`, `torch 2.7.1+cu128`)
     - `%APPDATA%\octave\whisper-cpp\whisper-cli.exe` + `ggml-large-v3-q5_0.bin`
     - `%APPDATA%\octave\cache\strum\strum-source\scripts\`
   - Close OCTAVE once bootstrap completes.
3. **Apply Proprietary OCTAVE / STRUM Patches & Verify Integrity:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\apply-octave-patches.ps1"
   ```
   Confirm output ends with:
   `[OK] All local OCTAVE/STRUM vocal/DTW/MIDI-sort/phrase patches are intact.`
4. **Install PDF Stitcher Python Packages (for `ug-tab-pipeline/stitch_ug_tab_pdf.py`):**
   ```powershell
   python -m pip install pillow reportlab numpy pypdf
   ```

---

## Phase 5 — Rubber Band `4.0.0` & `VocalTrainer` Voice Profile

1. **Install Rubber Band `4.0.0` CLI:**
   - Download `rubberband-4.0.0-gpl-executable-windows.zip` from `https://breakfastquay.com/rubberband/`.
   - Extract `rubberband.exe` (and bundled DLLs) to:
     `%APPDATA%\VocalTrainer\tools\rubberband-4.0.0\rubberband-4.0.0-gpl-executable-windows\rubberband.exe`
2. **Restore Non-Secret `voice-profile.json` (`C3–D4`, MIDI `48–62`):**
   ```powershell
   New-Item -ItemType Directory -Path "$env:APPDATA\VocalTrainer" -Force | Out-Null
   Copy-Item "C:\Dev\FretShift-Private-Backup\octave-strum-patches\voice-profile.example.json" `
     "$env:APPDATA\VocalTrainer\voice-profile.json" -Force
   ```

---

## Phase 6 — Build Staging Game Binary, Run All 4 Verification Harnesses & Swap Live

Follow the exact staging-first workflow in `skills/yarg-sync-upstream/SKILL.md`:

1. **Compile `YARG.Core` & Publish `GuitarProLinker` to `-Staging`:**
   ```powershell
   $staging = "$env:LOCALAPPDATA\YARC\YARG-RealGuitar-Custom-Staging"
   New-Item -ItemType Directory -Path "$staging\Guitar Pro Linker" -Force | Out-Null
   dotnet build "C:\Dev\YARG-RealGuitar\YARG.Core\YARG.Core\YARG.Core.csproj" -c Release
   dotnet publish "C:\Dev\YARG-RealGuitar\YARG.Core\GuitarProLinker\GuitarProLinker.csproj" -c Release -o "$staging\Guitar Pro Linker"
   ```
2. **Build Unity `6000.3.5f2` Standalone Win64 Player (With Full Addressables on Fresh Clone):**
   ```powershell
   $unity = "C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Unity.exe"
   $outExe = "$staging\YARG.exe"
   $logFile = "$env:TEMP\yarg-unity-staging-build.log"
   $p = Start-Process -FilePath $unity -ArgumentList @(
     "-batchmode", "-quit",
     "-projectPath", "`"C:\Dev\YARG-RealGuitar`"",
     "-buildTarget", "Win64",
     "-executeMethod", "Editor.Build.CommandLineBuild.BuildWindows64",
     "-buildOutput", "`"$outExe`"",
     "-logFile", "`"$logFile`""
   ) -Wait -PassThru
   if ($p.ExitCode -ne 0) { throw "Unity build failed (ExitCode=$($p.ExitCode)); inspect $logFile" }
   ```
3. **Run All Validation Gates:**
   - `dotnet run --project "C:\Dev\YARG-Workspace\tests\validate-dsp\ValidateDsp.csproj"` -> **`0.0 cents` error across `-2, -4, -5, +2` st**
   - Swap `Staging -> Custom` (`$env:LOCALAPPDATA\YARC\YARG-RealGuitar-Custom`), then run:
   - `dotnet run --project "C:\Dev\YARG-Workspace\tests\validate-rg\ValidateRg.csproj"` -> **PASS**
   - `dotnet run --project "C:\Dev\YARG-Workspace\tests\validate-accounts\ValidateAccounts.csproj"` -> **PASS (`245/245`)**
   - Isolated smoke test: launch `YARG.exe -persistent-data-path "$env:USERPROFILE\AppData\LocalLow\YARC\YARG\realguitar-daily-test" -offline`, confirm `BASS Successfully Initialized` and `ExitCode = 0`, then delete `realguitar-daily-test`.

---

## Phase 7 — Reconnect Song Libraries & UG Tab Vault

1. Launch `YARG.exe` (via detached `Win32_Process.Create` or `Launch Custom YARG Real Guitar.bat`).
2. In **Settings → Open Song Folder Manager**, confirm both Google Drive song libraries are registered:
   - `G:\My Drive\Rockband\Charted Songs AI` *(active AI + Gold Standard + 5-tier Real Guitar songs)*
   - `G:\My Drive\Rockband\Charted Songs Legacy` *(3,718 legacy RB/GH tracks)*
3. Click **Refresh All Caches** / **Scan Songs**.
4. For any un-captured Official Tabs on the **Songs to Chart** Google Sheet (`1849d_QkVKsLBeeZt0S3T97bmqP4j_u10HYvGMoLT_oY`), re-export clean `Transpose: 0` PDFs from `https://www.ultimate-guitar.com/user/mytabs` using `ug-tab-pipeline/stitch_ug_tab_pdf.py`.

---

## Phase 8 — Rebuild Custom 3D `.yarginst` Venue Guitars (Optional)

All reusable C# Editor `.yarginst` builders (`YargInstBuilder.cs`, `TourPackBuilder.cs`, `HydraDoubleNeckBuilder.cs`), procedural Python double-neck CAD mesh generator (`build_hydra_doubleneck_mesh.py`), `YARGPKG` CRC32 validator (`build_manifest_and_gallery.py`), and `tour_gear_pack_01_manifest.json` are restored automatically under `C:\Dev\YARG-Workspace\custom-content-lab\` in Phase 2. Follow [`docs/YARGINST_3D_FACTORY_PLAYBOOK.md`](./YARGINST_3D_FACTORY_PLAYBOOK.md) whenever re-exporting `.yarginst` bundles or adding `Mac Build Support (Mono)` `_metal.bytes` shader sub-bundles.

---

## Phase 9 — Ongoing Backup Maintenance

Whenever global skills, OCTAVE/STRUM patches, UG capture scripts, 3D `.yarginst` factory scripts, upstream PR patches, or `YARG-Workspace` harnesses/docs evolve, run the idempotent one-command sync:

```powershell
# Preview diffs & run secret/media gate (read-only)
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\sync-backup.ps1" -DryRun

# Sync, verify GitHub repo is strictly PRIVATE, commit, and push to origin/main
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\sync-backup.ps1" -Commit -Push
```
