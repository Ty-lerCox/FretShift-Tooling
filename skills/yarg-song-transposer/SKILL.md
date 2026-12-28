---
name: yarg-song-transposer
description: >-
  Transpose any YARG or Clone Hero custom song folder to a target key or
  automatically fit it to the user's VocalTrainer vocal range profile, creating
  a non-destructive transposed song copy with Rubber Band 4.0 pitch-shifted audio
  stems (leaving drums unshifted) and matching shifted vocal/harmony MIDI pitches.
  Verifies source Gold Standard quality and preserves Gold Standard stamps and
  no-vocal-percussion integrity. Use whenever the user asks to transpose a song,
  change key, lower/raise pitch, or adapt a YARG/Clone Hero song to fit their vocal range.
---

# YARG / Clone Hero Song Transposer (Rubber Band 4.0 + Vocal Profile Fit)

Use this skill whenever the user wants to transpose an existing YARG or Clone Hero song folder (keeping the original song untouched by default and adding the transposed version as a new playable track in YARG).

## Pre-Transposition Gold Standard Check (Proactive!)

Before duplicating and pitch-shifting a song folder, check whether the source song already meets **Our Gold Standard** using `yarg-song-charter`'s audit script:

```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
  --audit-only "G:\My Drive\Rockband\Charted Songs AI\Artist - Song"
```

- If the source song has **`[GOLD STANDARD: NEEDS UPGRADE]`** (e.g., `GUITAR: FAIL` from audio-only `B`/`O` clumping, `perc96 > 0`, or an uncalibrated tempo grid):
  - **Tell the user proactively** before transposing and recommend upgrading the source song first (for example, asking for the Ultimate Guitar Official Tab Print-to-PDF to upgrade `PART GUITAR`), so the transposed copy inherits the perfected Gold Standard chart rather than locking in an unfinished track.
  - If the user wants the transposed copy immediately anyway, proceed cleanly (still enforcing `perc96 == 0` on output!).
- If the source song has **`charter = Gold Standard`**, `transpose_song.py` automatically preserves the stamp as **`charter = Gold Standard (-N)`** (e.g., `Gold Standard (-4)`).

## Local Toolchain & Voice Profile

- **Python Runtime (with `mido`, `librosa`, `soundfile`, `numpy`):**
  `C:\Users\tycox\AppData\Roaming\octave\python-runtime\python\python.exe`
- **Rubber Band 4.0 Pitch Shifter:**
  `C:\Users\tycox\AppData\Roaming\VocalTrainer\tools\rubberband-4.0.0\rubberband-4.0.0-gpl-executable-windows\rubberband.exe`
- **FFmpeg:**
  `C:\Users\tycox\AppData\Local\Programs\octave\resources\app.asar.unpacked\node_modules\ffmpeg-static\ffmpeg.exe`
- **User Voice Profile (auto-fit target range):**
  - `C:\Users\tycox\AppData\Roaming\VocalTrainer\voice-profile.json` *(currently `C3–D4`, MIDI `48–62`)*
  - `C:\Users\tycox\AppData\Roaming\VocalTrainer\profile-fit-report.json` *(pre-computed fits for known VocalTrainer songs)*
- **Default YARG Custom AI Songs Folder (Mandatory for All Charted & Transposed Songs):**
  `G:\My Drive\Rockband\Charted Songs AI`

## Helper Script

Use [scripts/transpose_song.py](./scripts/transpose_song.py) with OCTAVE's Python interpreter.

### 1. Analyze Vocal Range & Recommended Transposition (Read-Only)
```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-transposer\scripts\transpose_song.py" `
  --song-dir "G:\My Drive\Rockband\Charted Songs AI\Artist - Song" `
  --analyze
```

### 2. Transpose Automatically to Fit Voice Profile (Non-Destructive New Song)
```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-transposer\scripts\transpose_song.py" `
  --song-dir "G:\My Drive\Rockband\Charted Songs AI\Artist - Song" `
  --auto-fit
```

### 3. Transpose by an Explicit Semitone Shift (e.g., `-4`, `-2`, `+3`)
```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-transposer\scripts\transpose_song.py" `
  --song-dir "G:\My Drive\Rockband\Charted Songs AI\Artist - Song" `
  --semitones -4
```

### Key CLI Flags
- `--song-dir <path>`: Source YARG/Clone Hero song folder containing `notes.mid`, `song.ini`, and audio stems (`.ogg`/`.opus`/`.wav`/`.mp3`).
- `--semitones <int>`: Exact semitone shift (`-12` to `+12`).
- `--auto-fit`: Reads `voice-profile.json` (`lowMidi..highMidi`) and `profile-fit-report.json` (if the song title matches) or computes the best shift directly from `PART VOCALS` note pitches to maximize coverage inside the user's comfortable vocal range.
- `--analyze`: Dry-run only — prints current vocal pitch histogram, `voice-profile.json` range, and optimal semitone shift without writing any files.
- `--output-dir <path>`: Custom destination folder. Defaults to a sibling folder `<SongFolder> (-4)` / `<SongFolder> (+2)` so the original song is preserved untouched.
- `--name <title>`: Override `name =` in the new `song.ini` (defaults to `<Original Name> (<shift>)`).
- `--fold-outliers` / `--no-fold-outliers`: Defaults to **ON** for AI-charted (`auto_chart = True`) tracks and **OFF** for hand-authored charts; folds isolated harmonic octave-up spikes (`> p95 + 4` semitones) into the melody's true octave before shifting so YARG's vocal pitch lane doesn't squash vertically.
- `--shift-pro-keys`: Also transpose `PART REAL_KEYS_*` (Pro Keys) MIDI pitches by `--semitones` (5-lane Guitar/Bass/Keys and Drums are always kept unchanged).

## Stem-Handling Rules (Built Into Script)
- **Vocal stems (`vocals*`):** Pitch-shifted with Rubber Band `--fine --formant --tempo 1.00 --pitch=<N>` so vocal timbre stays natural without chipmunk/monster artifacts.
- **Pitched instrument & backing stems (`guitar*`, `bass*`, `rhythm*`, `keys*`, `song*`, `preview*`):** Pitch-shifted in parallel with `--fine --tempo 1.00 --pitch=<N>`.
- **Percussion & crowd stems (`drums*`, `crowd*`):** Copied **unshifted** so kick, snare, and cymbal transients remain crisp and zero-latency.
- **Sample-lock guarantee:** All shifted stems are verified (and tail-matched if needed) to the exact reference frame count so zero drift occurs between shifted instruments and unshifted drums.

## Mandatory Verification (Built Into Script)
After rendering, `transpose_song.py` automatically verifies and reports:
1. **Exact Stem Sync:** Every `.ogg` stem has identical sample rate and frame count (`0` frame drift).
2. **Audio Timing Lag & Pitch Verification:** Measures RMS envelope cross-correlation lag against the original `vocals.ogg` (must be `< 25 ms`, typically `0.00 ms`) and `pyin` median pitch shift (must match `--semitones` within `±0.35` semitones).
3. **MIDI Integrity:** Confirms `0` unmatched lyrics, `0` overlap/zero-length note bugs, and **`0` vocal percussion (`perc96=0`)** across `PART VOCALS` and `HARM1..3`, and prints the new vocal pitch range and `%` coverage inside `[lowMidi, highMidi]`.
4. **Original Preserved & Stamp Kept:** Confirms the original song folder remains untouched and preserves `charter = Gold Standard (-N)` when transposing a Gold Standard source.

Finish by reminding the user to click **Settings → Open Song Folder Manager → Refresh All Caches** in YARG so the new transposed track appears alongside the original.
