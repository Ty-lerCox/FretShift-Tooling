# Proprietary OCTAVE / STRUM GPU Patches & Voice Profile Recovery

These 4 patched Python modules live **outside** Git repositories inside `%LOCALAPPDATA%\Programs\octave\` and `%APPDATA%\octave\cache\strum\strum-source\scripts\`. Without backing them up here, reinstalling OCTAVE or wiping Windows would silently revert vocal alignment, lyric matching, MIDI event ordering, and `perc96` suppression back to vanilla defaults.

---

## 1. Backed-Up Files & Target Locations

| Backup File | Target Location(s) on Windows | Verified Reference Size | Role |
| :--- | :--- | ---: | :--- |
| `strum_worker.py` | 1. `%LOCALAPPDATA%\Programs\octave\resources\app.asar.unpacked\resources\strum\strum_worker.py`<br/>2. `%LOCALAPPDATA%\Programs\octave\resources\resources\strum\strum_worker.py` *(must stay byte-identical)* | `167,884 B` | Electron-to-STRUM GPU worker, `whisper.cpp` CUDA DTW invocation, Harmonix RMS envelope timing, `librosa 0.11` fix, `HARM1` lead-pitch mirror |
| `chart_enhancer.py` | `%APPDATA%\octave\cache\strum\strum-source\scripts\chart_enhancer.py` | `59,979 B` | Deterministic `_midi_event_priority` sorting (`note_off` < `lyrics` < `note_on` at identical MIDI ticks) |
| `batch_pipeline.py` | `%APPDATA%\octave\cache\strum\strum-source\scripts\batch_pipeline.py` | `104,098 B` | Strict monotonic non-overlapping vocal tick spans (`min_sep >= 12`), non-overlapping phrase markers (`note 105`), hard `36..84` pitch clamp (**zero `note 96/97`**) |
| `vocals_charter.py` | `%APPDATA%\octave\cache\strum\strum-source\scripts\vocals_charter.py` | `92,477 B` | Global `SequenceMatcher` + phonetic LRCLIB aligner, circular tuning-cent calibration, RMS×confidence weighted-median + `round()`, register-aware octave guard, `no_vocal_percussion_96` |

Exact SHA-256 checksums and target mappings are stored in [`manifest.json`](./manifest.json) and verified automatically by [`../scripts/apply-octave-patches.ps1`](../scripts/apply-octave-patches.ps1).

> [!CAUTION]
> **NEVER modify OCTAVE's `requirements.txt`!**
> `%APPDATA%\octave\.octave-bootstrap.json` pins `"requirementsHash": "1c51530d18b8a3ccb95e87c8a747bea6b228a6d5e49f5a69f74f2c3005e02030"` (Python `3.12.10`, PyTorch `2.7.1+cu128` for RTX 5090 `sm_120`). Modifying `requirements.txt` causes OCTAVE to wipe and rebuild the virtual environment on next launch.

---

## 2. All 15 Patch Markers Verified by `chart_song.py --check-patches`

`skills/yarg-song-charter/scripts/chart_song.py --check-patches` inspects all 5 target paths on disk for 15 mandatory patch markers before allowing `--strict-patches` GPU runs:

1. **`strum_worker.py` (unpacked) — `"-dtw"`**: Enables `whisper.cpp` dynamic-time-warping token-level word timestamps (`-dtw` + `-sow`).
2. **`strum_worker.py` (unpacked) — `_dtw_aligned`**: Harmonix-calibrated DTW + local-peak RMS vowel-core onset & inter-word valley tail trimming so notes breathe naturally (`55%–85%` phrase duty cycle, `>= 80 ms` median word gap).
3. **`strum_worker.py` (unpacked) — `errors="replace"`**: Prevents Windows CP1252 / invalid UTF-8 subprocess stdout crashes on non-ASCII lyric characters.
4. **`strum_worker.py` (unpacked) — `"tightness"`**: Fixes `librosa 0.11` beat-tracker API compatibility (`tightness` float handling).
5. **`strum_worker.py` (resources mirror) — `_dtw_aligned`**: Ensures the `resources\resources\strum\strum_worker.py` mirror stays synchronized with `app.asar.unpacked`.
6. **`chart_enhancer.py` — `_midi_event_priority`**: Deterministic MIDI tick sorting so `note_off` always precedes `lyrics` and `note_on` at identical ticks (eliminating zero-length/overlap false positives in YARG).
7. **`batch_pipeline.py` — `min_sep = max(12`**: Enforces strict monotonic non-overlapping vocal note tick spans with minimum inter-note tick separation.
8. **`batch_pipeline.py` — `prev_phrase_end = -1`**: Guarantees vocal phrase markers (`MIDI note 105`) never overlap across adjacent lines.
9. **`batch_pipeline.py` — `Never emit vocal percussion note 96/97`**: Clamps all pitched vocal notes strictly into `[36, 84]` (`C2..C6`) and strips any `note 96`/`97` ("hit the mic" circles).
10. **`vocals_charter.py` — `phrase_break_after`**: Preserves real LRCLIB/lyric line breaks as clean YARG vocal phrases instead of merging across verse boundaries.
11. **`vocals_charter.py` — `_word_similarity`**: Replaces greedy local window matching with a global `SequenceMatcher` + phonetic similarity aligner that survives skipped or repeated verses/choruses.
12. **`vocals_charter.py` — `never 1-char substring collisions`**: Prevents 1-character words (`"I"`, `"a"`) from falsely triggering harmony-duplicate filtering against longer lead lyrics.
13. **`vocals_charter.py` — `syllables[:num_parts - 1] + [''.join(syllables[num_parts - 1:])]`**: Preserves trailing characters when merging excess hyphenated syllables onto fewer detected vocal sub-notes.
14. **`vocals_charter.py` — `_last_tuning_offset`**: Global circular tuning-cent calibration (`[-0.45, +0.45] st`) + RMS × confidence weighted-median pitch estimation with `round()` (eliminating `int()` flat bias) and register-aware octave guard (replacing legacy 3-semitone leap clamping).
15. **`vocals_charter.py` — `no_vocal_percussion_96`**: Permanently disables `_is_pitchless_section` percussion emission.

---

## 3. Restoring Patches on a Fresh Machine

1. Install **OCTAVE `v1.0.32`** (`%LOCALAPPDATA%\Programs\octave\octave.exe`).
2. Launch OCTAVE **once**, enable GPU/CUDA acceleration, and allow it to complete first-run bootstrap (`%APPDATA%\octave\python-runtime\python\python.exe`, `whisper-cpp\ggml-large-v3-q5_0.bin`, and `%APPDATA%\octave\cache\strum\strum-source\scripts\`). Close OCTAVE.
3. Run the automated patch installer from PowerShell:

```powershell
# Preview changes first (read-only)
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\apply-octave-patches.ps1" -DryRun

# Apply patches (saves vanilla backups to %APPDATA%\octave\patch-backups\<timestamp>\) + run --check-patches
powershell -ExecutionPolicy Bypass -File "C:\Dev\FretShift-Private-Backup\scripts\apply-octave-patches.ps1"
```

---

## 4. `VocalTrainer` Voice Profile Schema & Rubber Band 4.0 Setup

Both `yarg-song-charter` (`--audit-only` `[VOICE FIT]`) and `yarg-song-transposer` (`--auto-fit` / `--analyze`) read the non-secret vocal range profile at:

- **Path:** `%APPDATA%\VocalTrainer\voice-profile.json`
- **Template:** [`voice-profile.example.json`](./voice-profile.example.json)

```json
{
  "name": "Default Profile",
  "lowMidi": 48,
  "highMidi": 62,
  "approximate": true
}
```

| Field | Type | Reference Value | Meaning |
| :--- | :--- | :--- | :--- |
| `name` | `string` | `"Default Profile"` | Display label only (non-secret) |
| `lowMidi` | `int` | `48` (`C3`) | Lowest comfortable full-voice MIDI note (`130.81 Hz`) |
| `highMidi` | `int` | `62` (`D4`) | Highest comfortable chest/mix MIDI note (`293.66 Hz`) |
| `approximate` | `bool` | `true` | Indicates comfort-band profile boundaries |

*(Optional companion file: `%APPDATA%\VocalTrainer\profile-fit-report.json` — array of `{"title": "<Song>", "fit": {"transposeSemitones": -4}}` entries for pre-audited VocalTrainer tracks; `transpose_song.py` falls back automatically to computing optimal `[-12, +12]` coverage directly from `PART VOCALS` when absent.)*

### Rubber Band 4.0 CLI Binary (Required by `yarg-song-transposer`)

- **Version:** `Rubber Band Audio Time Stretcher & Pitch Shifter v4.0.0` (R3 Finer engine, `--fine` + `--formant`)
- **Official Download:** `https://breakfastquay.com/rubberband/` -> **Rubber Band v4.0.0 Command-Line Utility for Windows** (`rubberband-4.0.0-gpl-executable-windows.zip`)
- **Expected Extract Path:**
  `%APPDATA%\VocalTrainer\tools\rubberband-4.0.0\rubberband-4.0.0-gpl-executable-windows\rubberband.exe`
- **Verification:**
  ```powershell
  & "$env:APPDATA\VocalTrainer\tools\rubberband-4.0.0\rubberband-4.0.0-gpl-executable-windows\rubberband.exe" --version
  # Expected output: 4.0.0
  ```
