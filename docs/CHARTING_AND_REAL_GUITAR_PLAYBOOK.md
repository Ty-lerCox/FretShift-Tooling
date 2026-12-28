# FretShift Proprietary Charting & 5-Tier Real Guitar Authoring Playbook

This playbook documents the complete end-to-end engineering methodology for turning any studio or cover audio recording plus Ultimate Guitar Official Tablature into a **Gold Standard** FretShift / YARG song package with **Sheet-Music High-Fidelity Vocals**, **Neck-Flow 5-Lane Guitar**, **5-Tier Stepped Real Guitar (`realguitar.json` + `realguitar-tab.json`)**, and **Runtime / Offline Vocal Range Transposition**.

---

## Architecture Overview

```mermaid
flowchart TD
    A["Source Audio (.mp3/.flac/.wav)<br/>+ UG Official Guitar & Vocal PDFs (Tr. 0)"] --> B["Stage 1: GPU Stem Separation & Baseline MIDI<br/>OCTAVE v1.0.32 + Patched STRUM (RTX 5090 sm_120)"]
    B --> C["Stage 2: Click-Locked or Organic Bar-Locked Grid<br/>TEMPO TRACK (stdev <= 5 BPM) + BEAT (12/13, 4/4 & 2/4)"]
    C --> D["Stage 3A: Sheet-Music High-Fidelity Vocals<br/>Audio-Verified Tuning Check + sheet_vocals_aligner.py Viterbi DP"]
    C --> E["Stage 3B: Neck-Flow 5-Lane PART GUITAR<br/>E/M/H/X + SP(116) + fHOPO(101) + fStrum(102)"]
    C --> F["Stage 3C: 5-Tier Real Guitar Companion<br/>realguitar.json + realguitar-tab.json (Lead + No-Capo Rhythm)"]
    D --> G["Stage 4: Gold Standard Audit & Stamp<br/>chart_song.py --audit-only --stamp + ValidateRg"]
    E --> G
    F --> G
    G --> H["Stage 5: Vocal Range Fit (C3-D4, MIDI 48-62)<br/>Native Runtime Transpose (defaultTranspose) or Rubber Band 4.0 Copy"]
```

---

## Stage 1 — Official Tab Capture (`Transpose: 0`) & RTX 5090 Stem Separation

### 1.1 Zero-Prompt Official Tab PDFs (`Tr. 0` Mandatory)
- Capture both **`<Artist - Title> - Guitar Tab.pdf`** and **`<Artist - Title> - Vocal Melody.pdf`** into `C:\Dev\YARG-Workspace\tabs\<Artist - Title>\` using [`../ug-tab-pipeline/stitch_ug_tab_pdf.py`](../ug-tab-pipeline/stitch_ug_tab_pdf.py).
- **Mandatory `Tr. 0` Rule:** Always confirm Ultimate Guitar's player transpose is `0` (`Original Pitch`) before capturing. Learning and authoring tabs exclusively in `Transpose: 0` guarantees official chord shapes match our Native Runtime Transpose + Smart Capo Subtraction engine.

### 1.2 RTX 5090 (`sm_120`) OCTAVE / STRUM Execution
- All new AI-charted songs **must** output directly into **`G:\My Drive\Rockband\Charted Songs AI\<Artist - Title>`**.
- Run `chart_song.py` with `--strict-patches` via OCTAVE's bootstrapped CUDA 12.8 Python (`Python 3.12.10`, `torch 2.7.1+cu128`):

```powershell
$py = "$env:APPDATA\octave\python-runtime\python\python.exe"
& $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
  --audio "C:\path\to\source.mp3" `
  --artist "Bright Eyes" `
  --title "First Day Of My Life" `
  --album "I'm Wide Awake, It's Morning" `
  --year "2005" `
  --genre "Indie Folk" `
  --strict-patches
```

- **Gate 1 (`STEMS: PASS`):** Produces `>= 5` separated `.ogg` stems (`song.ogg`, `vocals.ogg`, `drums.ogg`, `guitar.ogg`, `bass.ogg`, plus `keys.ogg` when present) at `44,100 Hz` with **0 frame drift** across every stem.

---

## Stage 2 — Click-Locked & Organic Bar-Locked `TEMPO` + `BEAT` Grids

OCTAVE's raw beat tracker leaves the `BEAT` track empty and can produce wild BPM spikes during drumless acoustic intros or rubato endings. **Gate 2 (`GRID: PASS`)** requires a populated `BEAT` track and clean tempo stability (`len(tempos) <= 3` or `stdev <= 5.0 BPM`):

1. **Preserve Exact Real-Time Note Positions (`< 1 ms` drift):**
   - Before rewriting `tracks[0]` (`TEMPO TRACK`), convert every existing MIDI event across all tracks (`PART DRUMS`, `PART BASS`, `PART VOCALS`, `PART KEYS`, etc.) from old ticks to exact **wall-clock seconds** (`tick_to_sec`), then re-quantize onto the new tempo map (`sec_to_tick`) and assert `max_abs_time_err < 0.001s`.
2. **Case A — Click-Locked Studio Tracks (`resid std < 25 ms`):**
   - Fit a linear regression `t(beat_k) = t0 + k * (60 / BPM)` against `drums.ogg` (or `guitar.ogg`) onset peaks.
   - Emit 2 tempo events: Event 0 at `tick 0` covering the pre-Bar-1 pickup/lead-in (`60.0 / t_bar1` or lead-in BPM), and Event 1 at Bar 1 Beat 1 (`BPM_locked`).
   - *Examples:* *Brett Dennen — Ain't No Reason* (`2` events, `73.75 BPM`), *Cover — Wonderwall* (`2` events, `86.94 BPM`).
3. **Case B — Organic Live / Drumless Acoustic Ballads:**
   - Detect true bar downbeats from `guitar.ogg` bass-pluck / chord-change onsets + chroma transitions.
   - Compute per-bar (or 2-bar smoothed) tempos `BPM_m = (beats_in_bar_m * 60.0) / (t_{m+1} - t_m)` with `stdev <= 5.0 BPM`.
   - *Examples:* *The Beatles — Yesterday* (`52` events, `stdev = 1.69 BPM`, median `96.60 BPM`); *Bright Eyes — First Day Of My Life* (`73` events, `stdev = 4.36 BPM`, median `94.61 BPM`).
4. **Mixed `4/4` + `2/4` Turnaround Meters:**
   - Folk/indie songs frequently insert `2/4` half-bars at chorus entries or turnarounds (e.g., *Bright Eyes — First Day Of My Life* at `61.42s..62.78s` and `67.83s..69.22s`).
   - Emit **`BEAT` track `MIDI note 12`** (`velocity 100`) on **every real musical Bar Beat 1 downbeat** and **`MIDI note 13`** on interior beats (`Beats 2, 3, 4` in `4/4`; `Beat 2` in `2/4`), and mirror the exact `[time_sec, is_measure_start]` (`1` vs `0`) array into `realguitar-tab.json`'s `"beats"` array so 5-lane highway measure lines and Real Guitar highway measure lines match 1:1!

---

## Stage 3A — Sheet-Music High-Fidelity Vocals (`sheet_vocals_aligner.py`)

Whenever an Ultimate Guitar Official Vocal Melody PDF is available, replace Whisper/AI vocals with **Sheet-Music High-Fidelity Vocals** aligned via [`../skills/yarg-song-charter/scripts/sheet_vocals_aligner.py`](../skills/yarg-song-charter/scripts/sheet_vocals_aligner.py).

### 1. Audio-Verified Tab-Tuning Trap Check (NEVER Skip!)
Ultimate Guitar's Official Vocal Melody tabs render vocal pitches on a 6-string guitar TAB staff, and PDF headers frequently omit or misstate effective capo/tuning offsets!
- **Real Traps Caught in Production:**
  - *The Beatles — Yesterday*: Vocal PDF header printed `Tuning: D G C F A D` with no capo note, which naively decodes `3 semitones` flat; cross-checking anchor phrases against `vocals.ogg` pYIN proved Paul sings in **`F major`** (`+3` capo offset on top of `D G C F A D`, i.e., `+1` relative to Standard E)!
  - *Cover — Wonderwall*: Vocal PDF printed `Capo 2` (so TAB fret `0` on String 2 `B3` = `C#4`, MIDI `61`, and fret `1` = `D4`, MIDI `62`, matching `F# minor`!).
- **Verification Rule:** Extract `times, mf0, rms, dt = extract_vocals_pyin(vocals.ogg)` first, sample 5–10 sustained anchor vowels across active strings, and assert median `(tab_midi - pyin_midi)` is within `±0.25 st` before encoding the song's phrases!

### 2. Syllable Hyphenation, Melisma Slides (`+`), and Strict Zero-`perc96` Rules
- **Multi-syllable words:** Split cleanly with trailing hyphens on non-final syllables: `"Yes-"`, `"ter-"`, `"day"`; `"sud-"`, `"den-"`, `"ly"`.
- **Melisma pitch slides (one vowel sung across 2+ pitches):** First pitch carries the syllable with a trailing hyphen (`"how-"` or `"me-"`), and each slurred continuation pitch uses lyric **`"+"`** (`"how-"`, `"+"`, `"+"`). YARG automatically renders `"+"` notes as smooth connected vocal tubes!
- **Non-lexical / hummed phrases:** Include sung `"Mm"`, `"Mm-"`, `"hm"`, `"Uh-"`, `"huh"` outros (`Yesterday` Bar 47, `First Day Of My Life` Bars 31 & 57) so players get full vocal highway coverage.
- **ABSOLUTE BAN on Vocal Percussion (`perc96 == 0`):** **NEVER** emit MIDI notes `96` or `97`. All vocal notes must be pitched in `[36, 84]` (`C2..C6`).

### 3. Monotonic pYIN + RMS Viterbi DP Alignment & Harmonix Feel Calibration
Run `align_phrase_notes_dp()` on each phrase:
- **`word_gap_sec = 0.095` (`95 ms`):** Enforces natural Harmonix breathing space between distinct words.
- **`syll_gap_sec = 0.040` (`40 ms`):** Keeps connected hyphenated syllables and `"+"` melismas fluid without MIDI tick collisions.
- **`max_shift_sec = 0.55` (standard) / `1.15` (rubato/ritardando outros):** Allows the Viterbi DP (`pitch_sc + rms_sc + atk_sc - 0.9 * shift^2` with smooth IOI transition penalties) to lock onto real singer rubato while trimming dying vowel tails (`cut_rms = max(0.85 * rms_floor, 0.20 * core_rms)` or `>= 2.0 st` off-pitch tail drift).
- **Build Both `PART VOCALS` and `HARM1`:** Call `build_vocal_midi_track("PART VOCALS", ...)` and `build_vocal_midi_track("HARM1", ...)` (plus `note 116` Star Power on ~6–8 climax phrases) so `HARM1` stays pitch-range locked (`|p95(HARM1) - p95(VOCALS)| <= 4 st`).
- **Gate 3 (`VOCALS: PASS`) & pYIN Benchmark Targets:**
  - `unmatched == 0`, `overlap/zero_len == 0`, `punct == 0`, `perc96 == 0`, `low_rms_phrases == 0`
  - `phrase_duty` inside **`55.0%–85.0%`**, `med_gap >= 80 ms`
  - `benchmark_vocals_pyin`: **`medErr <= 0.25 st`**, **`<= 0.5 st >= 80%`**, **`>= 1.25 st <= 6%`** (inspecting any recurring `>= 1.25 st` diffs on cover recordings to match the cover singer's actual melody!).

---

## Stage 3B — Neck-Flow 5-Lane Guitar (`PART GUITAR`)

Audio-only AI (`Basic Pitch`) routinely clumps 75–97% of acoustic guitar notes onto 2 buttons (`B`/`O`) with zero HOPOs. Rebuilding `PART GUITAR` from the Official Guitar Tab PDF passes **Gate 4 (`GUITAR: PASS`)**:

1. **5-Lane Pitch-Contour Mapping (`G-R-Y-B-O`, Expert MIDI `96..100`):**
   - Map low open bass roots (`E2/A2/D3`) to `G(96)` / `R(97)`, interior arpeggio & middle chord strings to `R(97)` / `Y(98)` / `B(99)`, and high melody hooks / upper-fret reaches to `B(99)` / `O(100)`.
   - Repeating riffs **must** map to identical `G-R-Y-B-O` patterns every bar for muscle memory.
2. **Quantitative Anti-Clumping Guardrails (Enforced by `chart_song.py --audit-only`):**
   - **`top2_lanes <= 68.0%`** (our Gold Standard charts hit **`44.6%–58.9%`**)
   - **`min_lane >= 5.0%`** (our Gold Standard charts hit **`10.8%–16.3%`**)
   - **`same_lane_repeats <= 55.0%`** on consecutive single notes (our Gold Standard charts hit **`0.0%–6.4%`**)
   - **`overlap/zero_len == 0`**
3. **Explicit Articulations & Full Difficulty Cascade:**
   - **Forced HOPO (`MIDI note 101`):** Place across every hammer-on (`H`) and pull-off (`P`) from the tab.
   - **Forced Strum (`MIDI note 102`):** Place on syncopated/eighth-note rhythmic chord stabs that shouldn't auto-HOPO.
   - **Ergonomic Chords:** Map double-stops to 2-note shapes (`GR`, `RY`, `YB`, `BO`) and full accents to 3-note shapes (`GYO`, `GBO`, `RYB`, `YBO`).
   - **Difficulty Cascade + Star Power:** Populate all 4 5-lane tiers — **Expert (`96–100`)**, **Hard (`84–88`)**, **Medium (`72–76`)**, **Easy (`60–64`)** — plus **6–8 Star Power phrases (`MIDI note 116`)**.

---

## Stage 3C — 5-Tier Stepped Real Guitar (`realguitar.json` + `realguitar-tab.json`)

Our custom FretShift / YARG Real Guitar engine loads two sidecar JSON files from each song folder (`RealGuitarLink.cs` + `RealGuitarArrangementFile.cs`).

### 1. `realguitar.json` Link Schema

```json
{
  "source": "realguitar-tab.json",
  "guitar": "Lead",
  "offset": 0,
  "rhythm": "Rhythm",
  "defaultTranspose": 0
}
```

| Field | Type | Description |
| :--- | :--- | :--- |
| `source` | `string` | Relative path to `"realguitar-tab.json"` inside the song folder |
| `guitar` | `string` | Arrangement name bound to `Instrument.ProGuitar_22Fret` (`"Lead"`) |
| `rhythm` | `string?` | Companion arrangement bound to `Instrument.ProGuitar_17Fret` (`"Rhythm"` — shown in YARG as **Real Guitar (Rhythm)**) |
| `bass` | `string?` | Optional arrangement bound to `Instrument.ProBass_22Fret` (`"Bass"`) |
| `offset` | `double` | Seconds added to arrangement timestamps (`0` when built directly from the song's `notes.mid` tempo map) |
| `defaultTranspose` | `int?` | Default runtime song key shift in `[-6, +6]` semitones when no per-song user override exists in `song_transpose.json` (e.g., `-4` for *Wonderwall*, `-3` for *Yesterday*, `0` when already `100%` in `C3–D4`) |

### 2. `realguitar-tab.json` (`yarg-realguitar` v1) Complete Schema

```json
{
  "format": "yarg-realguitar",
  "version": 1,
  "source": "Bright Eyes - First Day Of My Life - Guitar Tab.pdf",
  "arrangements": [
    {
      "name": "Lead",
      "type": "Lead",
      "song": "First Day Of My Life",
      "artist": "Bright Eyes",
      "length": 184.0476,
      "strings": 6,
      "tuning": [0, 0, 0, 0, 0, 0],
      "cents": 0.0,
      "capo": 4,
      "beats": [[0.8998, 1], [1.5514, 0], [2.2030, 0], [2.8546, 0]],
      "sections": [{"name": "Intro", "time": 0.8998}],
      "phrases": [
        {
          "name": "Intro",
          "start": 0.8998,
          "end": 21.1011,
          "solo": false,
          "levels": [
            [ /* Level 0: Beginner (fraction 0.00) */ ],
            [ /* Level 1: Easy     (fraction 0.25) */ ],
            [ /* Level 2: Medium   (fraction 0.50) */ ],
            [ /* Level 3: Hard     (fraction 0.75) */ ],
            [ /* Level 4: Expert   (fraction 1.00) */ ]
          ]
        }
      ]
    }
  ]
}
```

#### Critical String, Fret & Capo Encoding Rules (`RealGuitarArrangement.cs`)
1. **String Indexing (`s`):** `0 = Low E2 (MIDI 40)` → `1 = A2 (45)` → `2 = D3 (50)` → `3 = G3 (55)` → `4 = B3 (59)` → `5 = High E4 (64)`.
2. **Tuning Array (`tuning`):** 6 integers representing semitone offsets from Standard `E A D G B E` (`[0,0,0,0,0,0]` = Standard E; `[-2,-2,-2,-2,-2,-2]` = D Standard; `[-2,0,0,0,0,0]` = Drop D).
3. **Absolute Neck Fret Coordinate System (`f`) With Capo (`capo > 0`):**
   - Look at `RealGuitarArrangement.GetMidiNote(stringIndex, fret)`:
     ```csharp
     int effectiveFret = fret == 0 ? Capo : fret;
     return GetOpenStringMidi(stringIndex) + effectiveFret;
     ```
   - Therefore, when `capo = C` (`C > 0`) and Ultimate Guitar prints a capo-relative fret `r`:
     - **`r == 0` (open string at capo)** → encode **`"f": 0`**!
     - **`r > 0` (fretted `r` frets above capo)** → encode **`"f": C + r`** (the **absolute physical fret number on the guitar neck**, e.g., Capo 4 + relative fret 3 = `"f": 7`, with `"anchor": [5, 4]`)!
   - Never encode relative fret `1..3` directly when `capo = 4`, or `GetMidiNote` (`40 + 3 = 43` instead of `40 + 7 = 47`) and `ApplyCapoDrop` will be off by `Capo` semitones!
4. **Event & Note Properties:**
   - Event: `{"t": <sec>, "n": [...], "sus": <sec_optional>, "chord": "<Name_optional>", "arp": <bool_optional>, "anchor": [<lowFret>, <width>], "shapeEnd": <sec_optional>}`.
   - Note: `{"s": 0..5, "f": 0..22, "t": <uint_bitmask_optional>, "slide": <destFret_optional>, "bend": <steps_optional>}`.
   - **`RealGuitarTechnique` Bitmask (`"t"`):**
     - `1` (`1 << 0`): `HammerOn` (renders as HOPO)
     - `2` (`1 << 1`): `PullOff` (renders as HOPO + PullOff flag)
     - `4` (`1 << 2`): `Tap`
     - `8` (`1 << 3`): `Slide` (pair with `"slide": <destFret>`)
     - `16` (`1 << 4`): `UnpitchedSlide`
     - `32` (`1 << 5`): `Bend` (pair with `"bend": 1.0` for whole step, `0.5` for half step)
     - `64` (`1 << 6`): `Vibrato`
     - `128` (`1 << 7`): `PalmMute`
     - `256` (`1 << 8`): `FretHandMute` (`X` percussive string mute, e.g., *Wonderwall* strumming transitions)
     - `512` (`1 << 9`): `Harmonic`
     - `65536` (`1 << 16`): `Linked` (merges slide landing / tied sustain into previous ringing note on the same string without re-picking)

### 3. The 5-Tier "Stepped-Into-Chords" Pedagogical Ladder (`levels[0..4]`)
Every phrase **must** supply all **5 difficulty levels** (`MaxLevel = 4`, mapped to `0.00 / 0.25 / 0.50 / 0.75 / 1.00`) with strictly non-decreasing event counts (`Beginner <= Easy <= Medium <= Hard <= Expert`):

| Level | YARG Difficulty | Fraction | Pedagogical Design Rule |
| :---: | :--- | :---: | :--- |
| `0` | **Beginner** | `0.00` | **1-finger bass roots on chord changes only** (`0` multi-string chords; teaches hand positions & timing). |
| `1` | **Easy** | `0.25` | **Stepped single notes inside each chord shape** (`root → interior melody/arpeggio string`, still `0` simultaneous chords). |
| `2` | **Medium** | `0.50` | **Root + 2-string dyads / power chords** (single bass root on Beat 1, 2-string chord grips on backbeats/cadences). |
| `3` | **Hard** | `0.75` | **Playable 3–4 string voicings & 8th-note groove** (full musical feel without 6-string barres or dense 16th-note embellishments). |
| `4` | **Expert** | `1.00` | **100% authentic Official Tab transcription** (full voicings, 16th-note strums/picking, `HammerOn`/`PullOff`, `FretHandMute`, walkdowns). |

### 4. Dual Arrangement Strategy: `Lead` (Official Capo/Tuning) + `Rhythm` (No-Capo Standard E Companion)
Whenever a song uses a capo (`Wonderwall` Capo 2, `First Day Of My Life` Capo 4) or detuning (`Yesterday` D-Standard `[-2,-2,-2,-2,-2,-2]`):
- **`Lead` (`ProGuitar_22Fret`):** Exact Official Tab tuning & capo (`capo: 2`, `capo: 4`, or `tuning: [-2,...]`).
- **`Rhythm` (`ProGuitar_17Fret`):** Playable **No-Capo Standard E (`capo: 0`, `tuning: [0,0,0,0,0,0]`)** concert-pitch companion arrangement (e.g., open `E / G#7 / A / B7 / C#m / F#m` in *First Day Of My Life*, or open `F / Em7 / A7 / Dm / Bb / C7` in *Yesterday*) so a guitarist without a capo handy — or a second guitarist jamming along — can jump straight in!

### 5. Smart Capo Subtraction & Virtual Standard E Math (`RealGuitarTranspose.cs`)
Given `originalCapo`, `uniformTuningOffset` (e.g. `-2` for D-Standard, `0` for Drop D/Standard E), and runtime `songTranspose` (`[-6, +6]`):
1. `virtualTuning = (keepStandardTuning && uniformTuningOffset != 0) ? uniformTuningOffset : 0`
2. `totalShift = virtualTuning + songTranspose`
3. `capoDrop = (originalCapo > 0 && totalShift < 0) ? min(originalCapo, -totalShift) : 0`
4. `effectiveCapo = originalCapo - capoDrop`
5. `guitarMonitorShift = totalShift + capoDrop`
6. `RealGuitarNoteDetector` scores the **raw unshifted electric guitar** at `effectiveCapo` (**0 ms extra DSP latency**), `ProGuitarNote.ApplyCapoDrop(capoDrop)` lowers non-zero highway fret numbers by `capoDrop`, and `GuitarMonitor` shifts speaker audio by `guitarMonitorShift` via `BassPitchShiftDsp`!

---

## Stage 4 & 5 — Validation, Stamping & Vocal Range Transposition

1. **Gold Standard Audit & Stamp:**
   ```powershell
   $py = "$env:APPDATA\octave\python-runtime\python\python.exe"
   & $py "C:\Users\tycox\.gemini\config\skills\yarg-song-charter\scripts\chart_song.py" `
     --audit-only "G:\My Drive\Rockband\Charted Songs AI\<Artist - Title>" `
     --stamp
   ```
2. **`ValidateRg` C# Engine Parse & Monotonicity Check:**
   - Parses `notes.mid` + `realguitar.json` + `realguitar-tab.json` directly through compiled `YARG.Core.dll`, verifying `RealGuitarLinker.Apply`, `perc96 == 0`, `ApplyVocalTranspose`, all 5 difficulty tiers (`0 <= fret <= 22` after `ApplyCapoDrop`), and monotonic note counts.
3. **Vocal Range Transposition (`C3–D4`, MIDI `48–62`):**
   - **Preferred (In-Engine Runtime Transpose):** Set `"defaultTranspose"` in `realguitar.json` (or pick `Key Shift` in YARG's pre-song menu) — zero duplicate folders!
   - **Optional Offline Sibling Package (`yarg-song-transposer`):** For sharing with vanilla YARG / Clone Hero installs that lack Native Runtime Transpose, run `transpose_song.py --song-dir ... --auto-fit` (Rubber Band `4.0.0` `--fine --formant` on vocals, `--fine` on pitched stems, unshifted `drums.ogg`, sample-exact frame lock, preserving `charter = Gold Standard (-N)`).
