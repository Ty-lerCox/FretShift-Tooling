# FretShift — Private Tooling, OCTAVE Patches, Global Skills & Disaster Recovery Vault

> [!CAUTION]
> **STRICTLY PRIVATE REPOSITORY (`Ty-lerCox/FretShift-Private-Tooling`)**
> This repository backs up proprietary local charting algorithms, patched OCTAVE/STRUM Python workers, Ultimate Guitar zero-prompt canvas stitching tools, global Antigravity skills, standalone C# validation harnesses, and Gold Standard engineering benchmarks.
> **ZERO secrets, API keys, OAuth tokens, browser cookies, `.ogg`/`.mp3` audio stems, or copyrighted `.pdf` tabs are ever permitted in this repository.**

---

## Repository Directory Map

| Path | Contents & Purpose |
| :--- | :--- |
| [`skills/`](./skills/) | Complete backup of all 8 global Antigravity skills (`yarg-song-charter`, `yarg-song-transposer`, `yarg-sync-upstream`, `thread-orchestrator`, `codex-thread-migrate`, `couch-tv-game-launch`, `dlss-game-setup`, `game-visual-walkthrough`) |
| [`octave-strum-patches/`](./octave-strum-patches/) | Exact patched copies of the 4 critical local OCTAVE/STRUM files (`strum_worker.py`, `chart_enhancer.py`, `batch_pipeline.py`, `vocals_charter.py`), deterministic SHA-256 [`manifest.json`](./octave-strum-patches/manifest.json), `VocalTrainer` non-secret profile template, and Rubber Band 4.0 setup docs |
| [`ug-tab-pipeline/`](./ug-tab-pipeline/) | [`stitch_ug_tab_pdf.py`](./ug-tab-pipeline/stitch_ug_tab_pdf.py) (`#xtz_canvas` zero-prompt scroll-stitch-and-paginate tool), JSON spec template, and `Transpose: 0` capture & QA workflow |
| [`workspace-core/`](./workspace-core/) | Backed-up `C:\Dev\YARG-Workspace` core assets: `AGENTS.md`, architecture & `fretshift.com` distribution plans (`docs/`), clean upstream YARG / YARG.Core PR patches (`upstream-prs/`), release notes & checksums (`releases/`), 3,718-song RB/GH tracklist index (`data/rb_gh_tracks.json`), FretShift brand guidelines + vector SVGs (`branding/`), all 4 standalone C# validation harnesses (`tests/`), and the 3D `.yarginst` & procedural double-neck mesh factory scripts + manifests (`custom-content-lab/`) |
| [`docs/YARGINST_3D_FACTORY_PLAYBOOK.md`](./docs/YARGINST_3D_FACTORY_PLAYBOOK.md) | Headless Unity `6000.3.5f2` + Python rebuild guide for Tour Gear Pack #1 3D `.yarginst` guitars (`YargInstBuilder.cs`, `TourPackBuilder.cs`) and the procedural 12+6 `FretShift Hydra Twin-Neck` (`build_hydra_doubleneck_mesh.py`, `HydraDoubleNeckBuilder.cs`) |
| [`docs/CHARTING_AND_REAL_GUITAR_PLAYBOOK.md`](./docs/CHARTING_AND_REAL_GUITAR_PLAYBOOK.md) | Step-by-step proprietary recipe for RTX 5090 stem separation, `4/4`+`2/4` tempo/BEAT grids, Sheet-Music pYIN Viterbi DP vocals, Neck-Flow 5-lane guitar, 5-tier Real Guitar (`realguitar-tab.json`), and Smart Capo Subtraction |
| [`docs/BENCHMARKS.md`](./docs/BENCHMARKS.md) | Live measured Gold Standard audit scorecards, pYIN vocal pitch accuracy, 5-tier Real Guitar note/chord ladders, and C# harness benchmarks (`ValidateDsp` `0.0¢`, `ValidateAccounts` `245/245`, `ValidateOnline` `59/59`, `ValidateRg`) |
| [`docs/DISASTER_RECOVERY.md`](./docs/DISASTER_RECOVERY.md) | Complete bare-metal Windows 11 rebuild runbook (Phases 1–8) from fresh OS install to playable custom build & active GPU charting studio |
| [`scripts/`](./scripts/) | PowerShell automation & recovery scripts: [`sync-backup.ps1`](./scripts/sync-backup.ps1), [`restore-skills.ps1`](./scripts/restore-skills.ps1), and [`apply-octave-patches.ps1`](./scripts/apply-octave-patches.ps1) |

---

## Quick-Start Commands (PowerShell)

### 1. Re-Sync Live Tooling Into This Backup Repo (Anytime)
```powershell
# Dry-run diff + secret/media safety gate (read-only)
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\sync-backup.ps1" -DryRun

# Sync, run safety gate, verify GitHub repo is PRIVATE, commit, and push to origin/main
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\sync-backup.ps1" -Commit -Push
```

### 2. Restore Global Antigravity Skills on a Fresh PC
```powershell
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\restore-skills.ps1"
```

### 3. Restore & Verify Proprietary OCTAVE / STRUM GPU Patches
```powershell
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\apply-octave-patches.ps1"
```

---

## Related Repositories & Cloud Assets

- **FretShift / Custom YARG Game Engine:** `Ty-lerCox/YARG` (`daily-build` & `runtime-transpose` branches)
- **FretShift / YARG.Core Submodule:** `Ty-lerCox/YARG.Core` (`daily-build` & `runtime-transpose` branches)
- **AI-Charted Gold Standard Song Library (Google Drive):** `G:\My Drive\Rockband\Charted Songs AI`
- **Legacy RB / GH Song Library (Google Drive):** `G:\My Drive\Rockband\Charted Songs Legacy`
- **Local UG Official Tab PDF Vault (Uncopied / Git-Ignored):** `C:\Dev\YARG-Workspace\tabs\`
