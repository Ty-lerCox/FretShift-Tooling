# YARG (Yet Another Rhythm Game) — Project Context & Engineering Rules

This workspace is the dedicated Antigravity project for our custom **YARG Real Guitar** fork, Native Per-Song Runtime Transpose, Player Accounts / Bands / Split Career / Tour Mode / Gear Shop progression system, and GPU song-charting pipeline.

---

## 1. Repositories & Branch Strategy

| Repository | Local Path | Remotes | Active Branch |
| :--- | :--- | :--- | :--- |
| **YARG (Main Fork)** | `C:\Dev\YARG-RealGuitar` | `origin` (`Ty-lerCox/YARG`), `realguitar` (`extralifemike/YARG`), `upstream` (`YARC-Official/YARG`) | `daily-build` |
| **YARG.Core (Submodule)** | `C:\Dev\YARG-RealGuitar\YARG.Core` | `origin` (`Ty-lerCox/YARG.Core`), `realguitar` (`extralifemike/YARG.Core`), `upstream` (`YARC-Official/YARG.Core`) | `daily-build` |

- **`daily-build`**: Primary playable integration branch (`upstream/dev` + `runtime-transpose` + Accounts/Bands/Tour/Shop). Always push `YARG.Core` **before** `YARG` so submodule pointers resolve cleanly.
- **`runtime-transpose`**: Feature branch staying rebased cleanly on `realguitar/realguitar` for Real Guitar + Runtime Transpose upstreaming.
- **Public repo hygiene**: Keep machine-local paths, notes, roadmaps, and standalone test harnesses inside `C:\Dev\YARG-Workspace\` — never commit personal Windows paths into `Ty-lerCox/YARG`.

---

## 2. Build, Runtime & Data Paths

| Purpose | Path |
| :--- | :--- |
| **Unity Editor (6000.3.5f2)** | `C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Unity.exe` |
| **Live Custom Build** | `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom` |
| **Staging Build (Always build here first)** | `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Staging` |
| **Previous Rollback Build** | `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom-Prev` |
| **Active Dev Save Data (`accounts.db`, `settings.json`, `song_transpose.json`)** | `C:\Users\tycox\AppData\LocalLow\YARC\YARG\dev` |
| **OCTAVE App Working Projects** | `C:\Users\tycox\OneDrive\Documents\OCTAVE` |
| **AI-Charted Songs — Mandatory Default Output (Google Drive)** | `G:\My Drive\Rockband\Charted Songs AI` *(ALL newly charted & transposed AI songs MUST be saved here)* |
| **Legacy RB / GH Song Library (3,718 songs — not file-watched)** | `G:\My Drive\Rockband\Charted Songs Legacy` |
| **OCTAVE App Install** | `C:\Users\tycox\AppData\Local\Programs\octave` |

### Critical Safety Guardrails
1. **NEVER modify or delete official YARG or backups**:
   - `C:\Users\tycox\AppData\LocalLow\YARC\YARG\release`
   - `C:\Users\tycox\AppData\LocalLow\YARC\YARG\release-backup-v0.15.0-*`
   - `C:\Users\tycox\AppData\Local\YARC\YARG Installs\*`
2. **Additive-only SQLite migrations**: `C:\Users\tycox\AppData\LocalLow\YARC\YARG\dev\accounts.db` holds real live player/band progress. All schema changes in `AccountDatabase.cs` must be strictly additive with `NULL`-to-default backfill in `EnsureAdditiveMigrations()`.
3. **Always build to `-Staging` first**, run only the **affected** fast C# harness + a single lightweight `-offline` boot smoke check, check `Get-Process -Name YARG`, and only then atomically swap `Staging -> Custom`.
4. **Lean Testing & E2E Retirement Policy (Keep Builds Fast)**:
   - **No multi-pass full E2E loops**: Never run multiple sequential full E2E or screenshot-capture passes on routine changes.
   - **Retire / opt-in settled E2E suites**: Heavy E2E suites once verified stable (such as `Settings10FtE2ERunner`'s 206-setting mutation matrix, the full 17-screen SPA transition sweep, and full-screen visual capture suites) are **disabled by default** during normal builds. Run them ONLY when explicitly requested by the user or when directly refactoring that specific core UI framework.
   - **Scoped unit harnesses only**: Run only the standalone C# harness(es) affected by your change (`ValidateAccounts` for Accounts/Tours/Shop, `ValidateDsp` for audio/DSP, `ValidateRg` for Real Guitar tabs) rather than re-running unrelated suites on every commit.
5. **Detached Game Launch on Windows**: Never launch `YARG.exe` for interactive play via plain `Start-Process` (exiting the shell kills it). Always spawn detached with:
   ```powershell
   Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
     CommandLine = '"C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom\YARG.exe"'
     CurrentDirectory = 'C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom'
   }
   ```
6. **Unity Batchmode Builds**: Never invoke `Unity.exe` directly via `&` in PowerShell. Follow the exact `Start-Process ... -Wait -PassThru` pattern in the `yarg-sync-upstream` skill. Discard `ProjectSettings/ProjectSettings.asset` and stray `Assets/Resources/PerformanceTestRun*.json` changes after builds.

---

## 3. Project Docs, Data & Validation Harnesses (`C:\Dev\YARG-Workspace`)

- **Master Progression Roadmap**: `docs\yarg-tour-progression-roadmap.md`
- **Runtime Transpose & Smart Capo Architecture**: `docs\yarg-runtime-transpose-plan.md`
- **Initial Custom Build Report**: `docs\morning-build-report.md`
- **RB1 / RB2 / RB3 / GH2 / GH3 Tracklist Index**: `data\rb_gh_tracks.json`
- **Standalone C# Validation Harnesses**:
  - `tests\validate-accounts\ValidateAccounts.csproj` — Accounts, Bands, Split Career, Tour Catalog/Matcher, Gear Shop, Wagers, and SQLite migrations
  - `tests\validate-dsp\ValidateDsp.csproj` — Native `bass.dll` + `yarg_audio.dll` pitch-shift accuracy check (`<= 15 cents` across `-2, -4, -5, +2` st)
  - `tests\validate-rg\ValidateRg.csproj` — Real Guitar 5-tier tab & `realguitar.json` validation

---

## 4. Installed YARG Skills & External Links

- **`yarg-sync-upstream`**: Syncing with `YARC-Official/YARG:dev` and `extralifemike/YARG:realguitar`, staging builds, verification gates, atomic swap, and push order.
- **`yarg-song-charter`**: GPU auto-charting (RTX 5090), Sheet-Music Vocals + pYIN DP, Neck-Flow Guitar, Gold Standard scorecard auditing, and stamping.
- **`yarg-song-transposer`**: Non-destructive Rubber Band 4.0 transposition to vocal range (`C3–D4`), preserving Gold Standard stamps.
- **Stitch UI Redesign Project**: `https://stitch.google.com/projects/10730473644366509350?pli=1` (Full-screen Game Modes -> Band Select -> Material-You List-Detail Tour Hub, Accounts/Badges, Gear Shop, and Score Screen progression summary)
- **Songs to Chart (Google Sheet)**: `https://docs.google.com/spreadsheets/d/1849d_QkVKsLBeeZt0S3T97bmqP4j_u10HYvGMoLT_oY/edit?usp=drivesdk`

---

## 5. Historical Conversation References

- Original build & Milestones 1–5 thread: `59782285-cc48-4788-9593-e4c39dc2571e`
- Stitch UI Redesign thread: `98738195-6e59-4713-8089-ad7a05924b0e`
- Project migration fork thread: `f29aee30-10fd-4d5e-8f03-3ee95d61bce5`
- **Milestone 6 (1-of-1 AI-Forged Signature Gear via Gemini Image API)** is intentionally on hold until Milestones 4 & 5 and the Classic Tour rework + Stitch full-screen UI are tested.
