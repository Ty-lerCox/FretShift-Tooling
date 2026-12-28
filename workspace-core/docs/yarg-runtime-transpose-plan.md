# YARG Real Guitar — Native Runtime Transpose & Complex Instrument Architecture Plan

> [!IMPORTANT]
> **Before starting the overnight build:** Sign in to **Unity Hub** (launched on your desktop) and activate the free **Unity Personal License** (takes ~30 seconds). Once signed in, Unity `6000.3.5f2` can be installed and compiled 100% unattended via CLI.

---

## 1. The Core Problem & Vision ("How We Handle Complex Real Instruments")

Playing real electric guitar and singing in a rhythm game hits two classic pain points:
1. **Vocal Range vs. Guitar Fingerings:** Many songs sit 2–4 semitones too high for comfortable singing (`C3–D4`). Transposing songs *offline* creates duplicate folders (`Cover - Wonderwall (-4)`), wastes disk space/tokens, and forces guitarists to either detune their instrument or relearn complex riffs in awkward barre shapes.
2. **Jumping Straight Into Expert Tabs:** Real guitar tabs throw full 6-string barres and 16th-note syncopations at the player immediately instead of stepping into chords progressively.

### Our All-In-One Solution (Native Inside Our Custom `YARG Real Guitar` Build)

We fork/clone **`extralifemike/YARG`** (`realguitar` branch) + **`extralifemike/YARG.Core`** (`realguitar` branch) and add **Native Per-Song / Per-Profile Runtime Transpose (`-6 .. +6` semitones)** directly into the game engine using YARG's already-bundled native C++ **`BassPitchShiftDsp`** (`yarg_audio.dll`):

```mermaid
flowchart LR
    A["Single Song Folder<br/>(Original Key + Official Tab)"] --> B["Runtime Song Transpose<br/>(-6 .. +6 semitones)<br/>Saved Per-Song / Per-Profile"]
    B --> C["Pitched Audio Stems<br/>(song, vocals, guitar, bass, keys)<br/>BassPitchShiftDsp = 2^(N/12)"]
    B --> D["Drums & Crowd Stems<br/>UNSHIFTED (0 st)<br/>+ Latency Sync Compensation"]
    B --> E["PART VOCALS & HARM1..3<br/>MIDI Pitches Shifted by +N<br/>(Auto-fits C3-D4!)"]
    B --> F["Smart Capo Subtraction<br/>effectiveCapo = max(0, origCapo + N)<br/>monitorShift = N + (origCapo - effectiveCapo)"]
    F --> G["RealGuitarNoteDetector<br/>Scores RAW Unshifted Guitar<br/>(0 ms extra lag, same tab!)"]
    F --> H["GuitarMonitor Playback<br/>Real-Time BassPitchShiftDsp<br/>Shifted by monitorShift"]
```

### The 5 Non-Negotiable Rules of This System
1. **One Song Folder, Original Key Always:** Never duplicate song folders or re-encode `.ogg` stems offline just to change key. Works on **every song in your entire YARG library** (customs, Rock Band, Clone Hero).
2. **Always Follow Official `Transpose = 0` Tab Shapes:** Learn every song once on the exact shapes Ultimate Guitar prints.
3. **Smart Capo Subtraction (Downward Transposition):**
   - When shifting downward (`shift < 0`) on a song with `orig_capo > 0`:
     - Absorb free semitones by sliding the capo down first: `effective_capo = max(0, orig_capo + shift)`.
     - Pitch-shift only the remainder: `guitar_monitor_shift = shift + (orig_capo - effective_capo)`.
   - *Example — Wonderwall (`orig_capo = 2`, `shift = -4`):* Take Capo 2 **off** (`effective_capo = 0`, absorbs `-2` for free) + pitch-shift your monitored guitar only **`-2`** — identical `Em7 – G – Dsus4 – A7sus4` fingerings, cleaner tone!
   - *Example — Yesterday (`orig_capo = 0`, `shift = -3`):* `effective_capo = 0`, `guitar_monitor_shift = -3`.
   - *Example — Ain't No Reason (`orig_capo = 1`, `shift = 0`):* `effective_capo = 1`, `guitar_monitor_shift = 0`.
4. **Zero-Latency Detection, Shifted Monitoring:** `RealGuitarNoteDetector` scores your **raw unshifted** electric guitar against the unshifted tab (at `effective_capo`), so DSP artifacts never break chord recognition. Only `GuitarMonitor` (what plays in your headphones/speakers) runs through `BassPitchShiftDsp`.
5. **5-Stage "Stepped-Into-Chords" Learning Ladder (`Beginner → Easy → Medium → Hard → Expert`):**
   - **Beginner:** Single root notes on chord changes only (1 finger, learns neck positions).
   - **Easy:** Stepped single notes *inside* each chord shape (`root → 2nd → 3rd` one string at a time).
   - **Medium:** Stepped lead-in → 2-string power/dyad chords (root on Beat 1, 2-string chord on follow-ups).
   - **Hard:** Playable 3–4 string chords & 8th-note groove (no brutal 6-string barres or fastest 16ths).
   - **Expert:** 100% full authentic transcription (all voicings, HOPOs, slides, mutes).

---

## 2. File-by-File C# Architecture Plan

**Local Repo Path:** `C:\Users\tycox\OneDrive\Documents\GitHub\YARG-RealGuitar` *(or local fast SSD `C:\Dev\YARG-RealGuitar` — strongly prefer **`C:\Dev\YARG-RealGuitar`** outside OneDrive so Unity's multi-GB `Library/` cache doesn't choke OneDrive sync!)*

### A. Persistence & Settings (`YARG` + `YARG.Core`)
1. **Per-Song Transpose Storage (`Assets/Script/Persistent/SongTransposeStore.cs` — new):**
   - Stores `Dictionary<string, int>` (`songHash -> semitones` in `[-6, +6]`) inside `PathHelper.PersistentDataPath/song_transpose.json` (plus optional per-profile default/override).
   - Also honors an optional `"defaultTranspose"` hint in `realguitar.json` (e.g., `-4` for *Wonderwall*, `-3` for *Yesterday*) when no user override exists yet, plus a global **"Auto-Fit Vocals to Profile"** or manual Quickplay selector!
2. **Pre-Song & Pause UI (`Assets/Script/Menu/DifficultySelect/DifficultySelectMenu.cs` & Settings):**
   - Add a clean **`Key Shift` (`-6 .. +6 st`, `0 = Original`)** selector in the pre-song menu / Adjustments menu (saved immediately per song to `song_transpose.json`), showing the effective Capo hint when Real Guitar is active (e.g., `Key Shift: -4 st (Capo: OFF, Guitar Shift: -2 st)`).

### B. Audio Engine: Per-Stem Pitch Shift With Drum Sync (`Assets/Script/Audio/Bass/`)
3. **`BassStemPipeline.cs` & `BassSong.cs`:**
   - Accept `int transposeSemitones` when loading song audio.
   - When `transposeSemitones != 0`:
     - Compute `float ratio = MathF.Pow(2f, transposeSemitones / 12f)`.
     - Attach **`BassPitchShiftDsp.Attach(stemHandle)`** to every **pitched stem** (`Song`, `Guitar`, `Bass`, `Rhythm`, `Keys`, `Vocals`, `Vocals1`, `Vocals2`, `Vocals3`) and call `dsp.SetRatio(ratio)`.
     - Leave **Drums** (`Drums`, `Drums1..4`) and **Crowd** **100% UNSHIFTED**.
     - **Sample-Lock Sync:** Read `dsp.LatencySeconds` from the attached `BassPitchShiftDsp` and compensate the unshifted drum stems' start/read offset (or mixer alignment delay) so drums stay frame-locked with the shifted stems!
     - Dispose all `BassPitchShiftDsp` handles cleanly in `Dispose()`.

### C. Vocal & Harmony Highway Pitch Shifting (`YARG.Core` + `YARG`)
4. **`Assets/Script/Gameplay/GameManager.Loading.cs` (or `YARG.Core/Chart/SongChart.cs`):**
   - When `transposeSemitones != 0`, shift every pitched vocal note (`36..84`, strictly clamped `36..84`, **never touching `96`/`97` or `105`/`116`**) across `PART VOCALS`, `HARM1`, `HARM2`, and `HARM3` by `+transposeSemitones` before passing the chart to `VocalsPlayer` / `GuidePitchManager`.
   - Also shift `GuidePitchManager` synth reference notes so vocal guide pitches match the shifted song!

### D. Real Guitar: Smart Capo Subtraction + Shifted Monitor + Scarlett Fix (`Assets/Script/Gameplay/Player/`)
5. **`RealGuitarHelper` / `ProGuitarPlayer.cs`:**
   - Given `origCapo` from `RealGuitarArrangement` and active `transposeSemitones`:
     - If `transposeSemitones < 0`: `capoDrop = Math.Min(origCapo, -transposeSemitones)`, `effectiveCapo = origCapo - capoDrop`, `guitarMonitorShift = transposeSemitones + capoDrop`.
     - If `transposeSemitones >= 0`: `effectiveCapo = origCapo`, `guitarMonitorShift = transposeSemitones`.
   - Pass `effectiveCapo` to `RealGuitarTuner` and `RealGuitarNoteDetector` (adjusting `ExpectedNote.Midi` by `-capoDrop` so the detector scores your raw unshifted guitar at `effectiveCapo` with **zero DSP lag**!).
   - Display the `effectiveCapo` cue cleanly on the tuner/HUD (e.g., `CAPO 2` vs `NO CAPO (Shifted -2 st)`).
6. **`GuitarMonitor.cs` & `RealGuitarListener.cs`:**
   - When `guitarMonitorShift != 0`, automatically enable monitor playback (or respect a dedicated `Monitor When Transposed` toggle, default **On**) and route the mono guitar signal through **`BassPitchShiftDsp`** (`SetRatio(MathF.Pow(2f, guitarMonitorShift / 12f))`) into the low-latency speaker output!
   - **Bonus Quality-of-Life Fix (Scarlett Solo WASAPI Channel 2):** Add a channel-index / stereo-sum option in `RealGuitarListener.Deliver()` so multi-channel Windows WASAPI interfaces (like Scarlett Solo Input 2) work cleanly even without ASIO.

### E. Build & Packaging Pipeline
7. **Unity `6000.3.5f2` CLI Build:**
   - Install Unity `6000.3.5f2` + Windows Build Support (`windows-mono`) via `Unity Hub.exe -- --headless install --version 6000.3.5f2 --changeset 3fa8bc678cb0`.
   - Build `YARG.Core` (`dotnet build`) & `GuitarProLinker`.
   - Run headless Unity batch build (`Unity.exe -batchmode -quit -projectPath C:\Dev\YARG-RealGuitar -executeMethod ...`) outputting a clean portable Windows x64 build to `C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom\` (never overwriting your `v0.15.0` install or `v0.4.0` backup!).

### F. Prepping Your 3 Songs Tonight
8. Reconstruct clean **`Transpose = 0` (Original Key)** `realguitar.json` + `realguitar-tab.json` (all 5 stepped difficulty tiers + `defaultTranspose` metadata!) for:
   - **Cover — Wonderwall** (`orig_capo = 2`, `defaultTranspose = -4` → plays No Capo + `-2` guitar shift!)
   - **The Beatles — Yesterday** (`orig_capo = 0`, `defaultTranspose = -3` → Standard E or D-Std + runtime shift!)
   - **Brett Dennen — Ain't No Reason** (`orig_capo = 1`, `defaultTranspose = 0` → Capo 1, exact fingerpicking + HOPOs!)

---

## 3. Ready-to-Run Overnight `/goal` Prompt

> [!TIP]
> **Once you finish signing into Unity Hub** (and click **Activate Free Personal License**), start an autonomous overnight run using `/goal` with the prompt below (or just reply *"Unity Hub signed in, go ahead!"* right here in this chat):

```text
/goal Build our custom YARG Real Guitar fork with Native Per-Song Runtime Transpose (pitched stems shifted via BassPitchShiftDsp with drums unshifted & latency-synced, PART VOCALS/HARM1-3 pitch targets shifted, Smart Capo Subtraction + unshifted RealGuitarNoteDetector + real-time pitch-shifted GuitarMonitor, saved per-song in song_transpose.json, plus Scarlett WASAPI stereo-channel support) and prep all 3 songs (Cover - Wonderwall, The Beatles - Yesterday, Brett Dennen - Ain't No Reason) with clean Transpose=0 5-tier stepped Real Guitar tabs.

Follow the architecture plan in C:\Users\tycox\.gemini\antigravity\brain\59782285-cc48-4788-9593-e4c39dc2571e\yarg-runtime-transpose-plan.md.

Execution checklist & verification gates:
1. Verify Unity Hub is signed in and install Unity 6000.3.5f2 (changeset 3fa8bc678cb0) via Unity Hub CLI if not installed.
2. Clone https://github.com/extralifemike/YARG.git (branch: realguitar, with submodules including extralifemike/YARG.Core) to C:\Dev\YARG-RealGuitar (outside OneDrive).
3. First verify a clean baseline build of YARG.Core (dotnet build) and Unity Windows x64 Standalone (Mono) into C:\Users\tycox\AppData\Local\YARC\YARG-RealGuitar-Custom before making edits.
4. Implement all features cleanly on a new branch `runtime-transpose` in both YARG and YARG.Core:
   - Per-song saved Key Shift (-6..+6 semitones) in song_transpose.json + DifficultySelectMenu UI + optional realguitar.json defaultTranspose hint.
   - BassStemPipeline per-stem BassPitchShiftDsp on all pitched stems, leaving drums/crowd unshifted with exact LatencySeconds alignment compensation.
   - Runtime vocal & harmony MIDI pitch shift (+semitones, clamped 36..84, perc96=0) + GuidePitchManager shift.
   - Smart Capo Subtraction for Real Guitar: effectiveCapo = max(0, origCapo + shift) when shift < 0, unshifted RealGuitarNoteDetector scored at effectiveCapo, and real-time BassPitchShiftDsp on GuitarMonitor for the remaining guitarMonitorShift.
   - Optional WASAPI input channel / mono-sum fallback in RealGuitarListener so multi-channel interfaces (Scarlett Solo Input 2) also work over WASAPI.
5. Compile YARG.Core, GuitarProLinker, and the full Unity 6000.3.5f2 Windows x64 build with zero compile errors.
6. Update all 3 song folders (Cover - Wonderwall, The Beatles - Yesterday, Brett Dennen - Ain't No Reason) with clean Transpose=0 official-shape 5-tier progressive Real Guitar tabs (Beginner -> Easy -> Medium -> Hard -> Expert) + defaultTranspose presets, validated through our compiled YARG.Core.dll and chart_song.py --audit-only.
7. Smoke-test launching the compiled YARG.exe (isolated or backed-up profile), verify zero startup exceptions in Player.log, confirm BassPitchShiftDsp initializes cleanly, and write a full morning summary report with exact test steps.
8. Never overwrite C:\Users\tycox\AppData\LocalLow\YARC\YARG\release-backup-v0.15.0-* or official YARG v0.15.0.
```
