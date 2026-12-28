---
name: yarg-song-charter
description: >-
  Auto-chart any audio file (MP3, WAV, FLAC, OGG, M4A, uploaded audio) or YouTube
  URL into a Gold Standard YARG and Clone Hero custom song package using OCTAVE's
  GPU-accelerated STRUM pipeline on the local RTX 5090, Sheet-Music High-Fidelity
  Vocals (Ultimate Guitar Vocal Melody Tab PDFs + pYIN Viterbi DP alignment) or
  Harmonix-calibrated AI vocals, click/bar-locked tempo + BEAT grids, and Neck-Flow
  Tab-to-YARG Expert Guitar authoring from Ultimate Guitar Print-to-PDF / Guitar Pro
  tabs. Use whenever the user asks to chart a song, auto-chart an audio track,
  upgrade a song to Gold Standard, convert guitar or vocal tab PDFs into YARG
  charts, re-transcribe vocals, or fix vocal timing/measure grids on an OCTAVE chart.
---

# YARG / Clone Hero Song Charter — Gold Standard Workflow (RTX 5090)

Use this skill whenever the user asks to create or upgrade a playable YARG / Clone Hero custom song package. Every finished chart must pass **Our Gold Standard** before receiving the `charter = Gold Standard` stamp in `song.ini`.

---

## Our Gold Standard (5 Non-Negotiable Quality Gates)

A song earns the **`charter = Gold Standard`** stamp ONLY when **`chart_song.py --audit-only <song_dir>`** passes ALL FIVE gates:

1. **Stems (`STEMS: PASS`)**
   - `>= 5` separated `.ogg` stems (`song`, `vocals`, `drums`, `guitar`, `bass`, plus `keys` when present), all **sample-exact** (`0` frame drift, same sample rate).
2. **Tempo & Measure Grid (`GRID: PASS`)**
   - Clean click-locked (for click/drum-locked studio tracks) or smooth bar-aligned (for organic live/drumless ballads, `stdev <= 5.0 BPM`) 4/4 `TEMPO TRACK` with zero wild BPM spikes.
   - Populated **`BEAT`** track (`note 12` on Beat 1 downbeats, `note 13` on Beats 2/3/4) aligned to the real musical downbeats while preserving all instrument timestamps within `< 1 ms`.
3. **Sheet-Music High-Fidelity (or Harmonix-Calibrated) Vocals & `HARM1` (`VOCALS: PASS`)**
   - `unmatched == 0`, `overlap/zero_len == 0`, `punct == 0`, **`perc96 == 0`** (**NEVER emit MIDI note `96`/`97` vocal percussion / "hit the mic" circles**), and `low_rms_phrases == 0`.
   - **Preferred Gold Standard tier — Sheet-Music High-Fidelity Vocals:** When the user provides an **Ultimate Guitar Official Vocal Melody Tab PDF**, transcribe exact pitches, syllable hyphens (`Yes- ter- day`), melisma slides (`+`), and hummed/non-lexical endings (`Mm`), verify tab tuning against `vocals.ogg` pYIN, and align note starts/tails with [`scripts/sheet_vocals_aligner.py`](./scripts/sheet_vocals_aligner.py) (monotonic pYIN+RMS Viterbi DP). Eliminates Whisper dropouts/hallucinations and achieves `~0.20 st` median pitch error (`85%+` within `0.5 st`).
   - **Harmonix-calibrated feel (both Sheet-Music and AI fallback):** phrase duty cycle **`55%–85%`** and median inter-note breathing gap **`>= 80 ms`** (target `~95 ms` between words, `~40 ms` between connected hyphen/slide syllables; no wall-to-wall 95% sustains or over-held dying tails).
   - **AI fallback calibration:** tuning-cent calibrated (`[-0.45, +0.45] st`), RMS × confidence weighted median + `round()` (no `int()` flat truncation), register-aware octave guard only (no 3-semitone leap clamping).
   - **`HARM1`** mirrors lead vocal pitch range (no `G#5`/`C6` FFT overtone spikes).
4. **Neck-Flow 5-Lane Guitar (`GUITAR: PASS`)**
   - Expert (`96–100`) + Hard (`84–88`) + Medium (`72–75`) + Easy (`60–62`) reductions + Star Power (`note 116`), `0` overlap/zero-length bugs.
   - **Spread-out neck movement (no 2-button clumping):** `top2_lanes <= 68%`, `min_lane >= 5%`, `same_lane_repeats <= 55%`.
   - Real **forced HOPOs (`note 101`)** on hammer-ons/pull-offs (`H`/`P`), forced strums (`note 102`) on rhythmic chord stabs, ergonomic 2/3-note chord shapes, and consistent muscle-memory patterns on repeating riffs.
5. **Clean Metadata & Stamp (`song.ini` + `album.jpg`)**
   - Accurate `name`, `artist`, `album`, `year`, `genre`, difficulty tiers (`diff_guitar`, `diff_vocals`, etc.), and **`charter = Gold Standard`** applied ONLY via `chart_song.py --audit-only <song_dir> --stamp` once all 4 technical gates pass.

---

## Proactive Intelligence — Ask for What You Need!

Never settle for a mediocre audio-only guitar chart or incomplete metadata. Proactively ask the user for missing ingredients whenever they will materially elevate the chart:

1. **Official Guitar & Vocal Tablature PDFs (Ask Proactively for BOTH!):**
   - **Guitar Tab PDF (Mandatory when `GUITAR` fails):** Audio-only AI (`Demucs` + `Basic Pitch`) routinely fails the `GUITAR` gate on acoustic fingerpicking, capoed guitars, and technical riffs (clumping 75–97% of notes onto `B`/`O` with 60–85% repeated-button spam and 0 forced HOPOs). Do **NOT** stamp `charter = Gold Standard` until `GUITAR` passes!
   - **Vocal Melody Tab PDF (Gold Standard Upgrade!):** Proactively ask the user for the **Ultimate Guitar Official Vocal Melody Tab Print-to-PDF** alongside the Guitar Tab PDF whenever charting a new song! Sheet-music vocals aligned via `scripts/sheet_vocals_aligner.py` recover missed/hallucinated lyrics, exact multi-syllable splits (`Yes- ter- day`), authentic melisma slides (`how- + +`, `wall- + +`), and hummed outros (`Mm`), hitting `~0.20 st` median pitch accuracy and `85%+` within `0.5 st` against `vocals.ogg`.
   - Never bypass logins/paywalls to scrape tabs yourself — always ask the user to drop the Print-to-PDFs (or `.gp`/`.gp5`/`.gpx`).
2. **Audio Source & Song Identity:**
   - If the user uploads an untagged `uploaded_media_*.mp3`, listen to a short clip via `read_file` (`AudioOptions`) to identify Artist, Title, Album, Year, and whether it is the original studio recording or a cover/edit—never invent uncertain metadata.
3. **Vocal Range Fit Check (`VocalTrainer` Profile):**
   - `chart_song.py --audit-only` automatically checks `PART VOCALS` against `C:\Users\tycox\AppData\Roaming\VocalTrainer\voice-profile.json` (`C3–D4`, MIDI `48–62`).
   - If coverage at original pitch is `< 95%`, proactively report the recommended semitone shift and offer to create a sibling transposed copy via **`yarg-song-transposer`** *after* the source song passes Gold Standard (so the transposed copy inherits the perfected guitar, vocals, and grid).
4. **Song Tracker Sync:**
   - Check if the song is on the user's **Songs to Chart** Google Sheet (`1849d_QkVKsLBeeZt0S3T97bmqP4j_u10HYvGMoLT_oY`) and offer to mark it `Complete` once it passes Gold Standard.

---

## Local Toolchain & Paths

- **OCTAVE App:** `C:\Users\tycox\AppData\Local\Programs\octave\octave.exe`
- **OCTAVE Bootstrapped CUDA 12.8 Python (RTX 5090 `sm_120`):**
  `C:\Users\tycox\AppData\Roaming\octave\python-runtime\python\python.exe`
- **STRUM Worker:** `C:\Users\tycox\AppData\Local\Programs\octave\resources\app.asar.unpacked\resources\strum\strum_worker.py`
  *(Mirror copy at `...\resources\resources\strum\strum_worker.py` — keep both identical if patched.)*
- **Cached STRUM Source & Checkpoints:** `C:\Users\tycox\AppData\Roaming\octave\cache\strum\`
- **Whisper.cpp CUDA v3 Binary & Model:**
  - `C:\Users\tycox\AppData\Roaming\octave\whisper-cpp\whisper-cli.exe`
  - `C:\Users\tycox\AppData\Roaming\octave\whisper-cpp\ggml-large-v3-q5_0.bin`
- **Bundled FFmpeg:** `C:\Users\tycox\AppData\Local\Programs\octave\resources\app.asar.unpacked\node_modules\ffmpeg-static\ffmpeg.exe`
- **Default YARG-Linked AI Output Directory (Mandatory for All New Songs):** `G:\My Drive\Rockband\Charted Songs AI`
- **YARG Dev Settings:** `C:\Users\tycox\AppData\LocalLow\YARC\YARG\dev\settings.json`

---

## Helper Script & Commands

Use [scripts/chart_song.py](./scripts/chart_song.py) with OCTAVE's bootstrapped Python interpreter (`%APPDATA%\octave\python-runtime\python\python.exe`):

```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"

# 1. Verify all local OCTAVE/STRUM patches are intact
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" --check-patches

# 2. Auto-chart audio (GPU RTX 5090) + automatic Gold Standard audit
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
  --audio "C:\path\to\song.mp3" `
  --artist "Artist Name" `
  --title "Song Title" `
  --album "Album Name" `
  --year "2006" `
  --genre "Genre" `
  --strict-patches

# 3. Audit an existing chart (prints full Gold Standard Scorecard + Voice Fit)
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
  --audit-only "G:\My Drive\Rockband\Charted Songs AI\Artist - Title"

# 4. Apply Gold Standard stamp (refuses automatically unless ALL gates pass!)
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
  --audit-only "G:\My Drive\Rockband\Charted Songs AI\Artist - Title" `
  --stamp
```

### Permanent Local OCTAVE/STRUM Patches Verified by `--check-patches`
1. `strum_worker.py` (unpacked + resources mirror): `whisper.cpp` `-dtw` + `-sow`, UTF-8 `errors="replace"`, **Harmonix-calibrated DTW + local-peak RMS vowel-core & inter-word valley timing** (`_dtw_aligned`), `librosa 0.11` `tightness` fix, and `HARM1` lead-pitch mirroring when no backing vocal stem exists.
2. `chart_enhancer.py`: `_midi_event_priority` sorting `note_off` before `lyrics` before `note_on` at identical ticks.
3. `batch_pipeline.py`: Strict monotonic non-overlapping vocal tick spans, non-overlapping phrase markers (`note 105`), and hard `36..84` pitch clamp (**no `note 96`/`97` vocal percussion**).
4. `vocals_charter.py`: Global `SequenceMatcher` + phonetic LRCLIB aligner (survives skipped/repeated verses & preserves line breaks), `_filter_harmony_duplicates` without 1-char substring collisions, `_split_into_syllables` trailing-syllable merge preservation, **global circular tuning-cent calibration + RMS×confidence weighted-median + `round()`**, register-aware octave guard (replacing the legacy 3-semitone leap clamp), and **`no_vocal_percussion_96`** (`_is_pitchless_section` disabled).

*Never modify OCTAVE's `requirements.txt` (its SHA-256 must match `.octave-bootstrap.json`).*

---

## Execution Procedure

### 1. Pre-Flight & GPU Auto-Chart
1. Identify the audio source and metadata (`--artist`, `--title`, `--album`, `--year`, `--genre`).
2. Run `chart_song.py --strict-patches` (`NotificationTimeoutSeconds: 480`). Confirm `Selected STRUM device: cuda` (`NVIDIA GeForce RTX 5090`) and `errors=[]`.

### 2. Inspect Scorecard & Lock Tempo/BEAT Grid
1. Read the automatic **GOLD STANDARD SCORECARD** printed by `chart_song.py`.
2. If `GRID` fails (empty `BEAT` track or jittery `TEMPO TRACK`):
   - Measure true beat stability on `drums.ogg` (or `guitar.ogg` for drumless ballads).
   - If click-locked (`resid std < 25 ms`), lock `TEMPO TRACK` to a constant BPM (plus optional Beat 1 lead-in adjustment) and populate `BEAT` (`note 12` downbeats, `note 13` beats 2/3/4).
   - If organic live tempo (e.g., solo acoustic ballad), build a smooth bar-by-bar 4/4 tempo map from the guitar beats (`stdev < 3 BPM`) and populate `BEAT`.
   - Always back up `notes.mid` first and verify `< 1 ms` max timestamp deviation across all preserved instrument/vocal notes.

### 3. Upgrade `PART GUITAR` & `PART VOCALS` From Official Tab PDFs

#### A. `PART GUITAR` — Neck-Flow 5-Lane Standard (Required When `GUITAR` Fails)
1. Ask the user for the **Ultimate Guitar Official Guitar Tab Print-to-PDF** (or `.gp`/`.gp5`/`.gpx`).
2. Inspect the tab pages and build `PART GUITAR` following our **Neck-Flow Authoring Rules**:
   - **Exact Audio Phase Verification:** Cross-check key bass notes/chords and intro onsets in `guitar.ogg` every half-bar against the tab's Bar 1/2/Break/Chorus downbeats. Account for any omitted/repeated verses or shorter/longer breaks between the printed tab and the user's audio recording!
   - **5-Lane Neck-Flow Mapping (`G-R-Y-B-O`):** Map real string/fret pitch contour across all 5 lanes (`G` low bass/open anchors → `R`/`Y` middle strings → `B`/`O` high melody & upper-fret reaches). Repeating riffs MUST use identical fret patterns for muscle memory.
   - **Explicit Articulations:** Map tab `H`/`P` hammer-ons and pull-offs to **forced HOPOs (`note 101`)**, rhythmic chord stabs to **forced strums (`note 102`)**, double-stops to comfortable 2-note shapes (`GR`, `RY`, `YB`, `BO`), full strums to 3-note shapes (`GYO`, `GBO`, `YBO`), and let-ring endings to clean sustains.
   - **Full Difficulty Cascade + Star Power:** Generate **Expert (`96–100`)**, **Hard (`84–88`)**, **Medium (`72–75`)**, and **Easy (`60–62`)** tracks plus 6–8 Star Power phrases (`note 116`), update `diff_guitar` in `song.ini`, and verify onset sync against `guitar.ogg`.

#### B. `PART VOCALS` & `HARM1` — Sheet-Music High-Fidelity Vocals (When Vocal Tab PDF Is Supplied)
1. **Audio-Verified Tab-Tuning Check (Critical!):** NEVER assume standard tuning blindly from the PDF header! Ultimate Guitar Print-to-PDF exports can carry an unprinted Capo offset or string offset (e.g., *Yesterday* printed `D G C F A D` with `+3` capo shift; *Wonderwall* printed Capo 2 with Line 2 = `D4`). Always verify anchor notes across every active string against `vocals.ogg` pYIN before mapping frets to MIDI pitches.
2. **Transcribe Exact Sheet-Music Syllables & Slides:** Preserve every exact multi-syllable hyphen (`Yes- ter- day`, `a- ny- bo- dy`), melisma pitch slide (`now- +`, `how- + +`, `wall- + +`), and hummed/non-lexical phrase (`Mm`), keeping strict pitch bounds `36..84` (**never emit `note 96`/`97`**).
3. **Pitch-Guided pYIN Viterbi DP Alignment:** Run [`scripts/sheet_vocals_aligner.py`](./scripts/sheet_vocals_aligner.py) (`extract_vocals_pyin` → `align_phrase_notes_dp` with `word_gap_sec=0.095`, `syll_gap_sec=0.040`, and larger `max_shift_sec=1.15` for ritardando outros → `build_vocal_midi_track` for both `PART VOCALS` and `HARM1`).
4. **Benchmark & Cover-Nuance Audit:** Call `benchmark_vocals_pyin` before and after DP.
   - Target **`medErr <= 0.25 st`**, **`<=0.5 st >= 80%`**, and **`>=1.25 st <= 6%`**.
   - When charting a **cover recording** against the original artist's Official Vocal Tab, inspect any recurring `>= 1.25 st` diffs across repeated verses/choruses to spot genuine cover-vocalist melodic variations and adjust those recurring notes so the chart matches the actual audio being sung.

### 4. Stamp & YARG Activation
1. Run `chart_song.py --audit-only <song_dir> --stamp` to confirm **`[GOLD STANDARD: PASS]`** and apply `charter = Gold Standard`.
2. Check `[VOICE FIT]` in the audit output; if `< 95%`, offer to run **`yarg-song-transposer`** for a vocal-range-fitted sibling copy.
3. Verify the output folder is registered in YARG's `settings.json` (read-only; never edit while `YARG.exe` is running) and remind the user to click **Settings → Open Song Folder Manager → Refresh All Caches** in YARG.
