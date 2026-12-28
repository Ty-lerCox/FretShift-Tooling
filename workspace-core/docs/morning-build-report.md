# Custom YARG Real Guitar Build — Morning Verification Report

> [!TIP]
> All 8 build & verification gates passed with **0 compile errors**, verified native DSP pitch accuracy (**`+0.0 cents`** across `-5`, `-4`, `-2`, and `+2` semitones), clean live startup of the compiled `YARG.exe`, and all 3 songs rebuilt from your clean `Transpose = 0` official tabs.

## Quick Start (How to Launch & Test This Morning)

1. Double-click **[Launch Custom YARG Real Guitar.bat](file:///C:/Users/tycox/AppData/Local/YARC/YARG-RealGuitar-Custom/Launch%20Custom%20YARG%20Real%20Guitar.bat)** (launches [YARG.exe](file:///C:/Users/tycox/AppData/Local/YARC/YARG-RealGuitar-Custom/YARG.exe)).
   - Your profiles, song folders, playlists, scores, and `settings.json` have been copied into the isolated `dev` persistent data folder ([dev](file:///C:/Users/tycox/AppData/LocalLow/YARC/YARG/dev)), leaving your official YARG `v0.15.0` install, `release`, and [release-backup-v0.15.0-20261227-223938](file:///C:/Users/tycox/AppData/LocalLow/YARC/YARG/release-backup-v0.15.0-20261227-223938) **100% untouched**.
2. Go to **Settings -> Sound -> Input** to verify:
   - **Guitar Input**: pick either `Automatic (Real Tone Cable)`, `ASIO: Focusrite USB ASIO - Input 2`, or your Windows Scarlett input (with the new **Guitar Windows Input Channel** set to `Auto (Active / Sum)` or `Channel 2 (Right)`).
   - **Auto-Hear Guitar When Shifted**: `On` (default) — plays your pitch-shifted guitar through speakers automatically whenever Key Shift or Virtual Standard E shifts your guitar, while keeping your tuner audio raw/unshifted during tuning.
   - **Keep Standard E Tuning (Virtual Drop)**: `On` (default) — lets you play uniformly detuned songs like *Yesterday* (`D G C F A D`) in Standard `E A D G B E` without touching your tuning pegs.
3. Rescan songs once (**Settings -> Song Manager -> Scan Songs**) so YARG picks up the refreshed `realguitar.json` (`defaultTranspose`) and 5-tier `realguitar-tab.json` charts.
4. Pick any of the 3 songs in **Quickplay**, select **Real Guitar** (or **Vocals** / **5-Fret Guitar**), and notice the new **Key Shift** row right below **Difficulty**:
   - **Cover - Wonderwall**: defaults to **`-4 st (Capo OFF, Guitar -2 st)`** — keep your guitar in Standard E with **no capo**, play the iconic `Em7 (0-2-2-0-3-3) / G / Dsus4 / A7sus4 / Cadd9` open shapes, hear your guitar shifted `-2 st` to match the `-4 st` track, and vocals fit **100.0%** in `C3–D4` (`D3–D4`) with **unshifted drums**!
   - **The Beatles - Yesterday**: defaults to **`-3 st (Guitar -5 st)`** — keep your guitar in Standard E (no detuning!), play Paul's exact `G / F#m7 / B7 / Em / C / D7` shapes + Chorus walkdown, hear your guitar shifted `-5 st` (`-2` D-Standard + `-3` Key Shift), and vocals fit **97.1%** in `C3–D4`!
   - **Brett Dennen - Ain't No Reason**: defaults to **`Original (0)`** — pure Standard E (`Capo 0`, no capo!), clean `Transpose = 0` fingerpicking (`F / C / Dm / Bb / C` with `H 0-2 / P 2-0`), vocals already **100.0%** in `C3–D4`!
5. Try stepping up through **Beginner -> Easy -> Medium -> Hard -> Expert** on any of the 3 songs, and try changing **Key Shift** (`-6 st .. +6 st`) — your override saves automatically per song in `song_transpose.json`!

---

## What Was Built & Verified

### 1. Toolchain & Repositories
- **Unity `6000.3.5f2` (changeset `3fa8bc678cb0`)**: installed cleanly at [Unity.exe](file:///C:/Dev/UnityEditors/6000.3.5f2/6000.3.5f2/Editor/Unity.exe) with Windows Standalone Mono support.
- **Cloned Repos (outside OneDrive)** on branch `runtime-transpose`:
  - `YARG`: [C:/Dev/YARG-RealGuitar](file:///C:/Dev/YARG-RealGuitar) — commit `ede95459` (18 files changed, `+827 / -52`)
  - `YARG.Core`: [C:/Dev/YARG-RealGuitar/YARG.Core](file:///C:/Dev/YARG-RealGuitar/YARG.Core) — commit `14fd4ee` (15 files changed, `+535 / -15`)
- **Custom Build Output**: [C:/Users/tycox/AppData/Local/YARC/YARG-RealGuitar-Custom](file:///C:/Users/tycox/AppData/Local/YARC/YARG-RealGuitar-Custom)
  - Baseline Unity build (with full Addressables): **Succeeded, 0 errors** (`2m 58s` player + `146.6s` Addressables).
  - Final custom Unity build: **Succeeded, 0 errors** (`43.1s`), plus freshly built [Guitar Pro Linker](file:///C:/Users/tycox/AppData/Local/YARC/YARG-RealGuitar-Custom/Guitar%20Pro%20Linker).

### 2. Core Features Implemented

| Subsystem | Key Files | Behavior |
|---|---|---|
| **Per-Song Key Shift Persistence & Menu UI** | [SongTransposeContainer.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Song/SongTransposeContainer.cs), [DifficultySelectMenu.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Menu/DifficultySelect/DifficultySelectMenu.cs), [RealGuitarLink.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/RealGuitar/RealGuitarLink.cs) | Saves `-6..+6` st overrides per song hash in `song_transpose.json`; falls back to `realguitar.json` `defaultTranspose`; shows live Smart Capo Subtraction preview right in the pre-song menu. |
| **Per-Stem Pitch Shift + Unshifted Drums** | [AudioHelpers.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Audio/AudioHelpers.cs), [BassStemPipeline.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Audio/Bass/BassStemPipeline.cs), [BassStemChannel.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Audio/Bass/BassStemChannel.cs), [BassSong.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Audio/Bass/BassSong.cs) | Attaches native C++ `BassPitchShiftDsp` to pitched stems (`Song`, `Guitar`, `Bass`, `Rhythm`, `Keys`, `Vocals`) while keeping `Drums1..4` and `Crowd` **100% unshifted**, sample-locked via `AlignmentDelay` (`~34.7 ms`). Whammy bends relative to the transposed base ratio. |
| **Runtime Vocal & Harmony MIDI Shift** | [VocalNote.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/Notes/VocalNote.cs), [VocalsRangeShift.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/Tracks/Vocals/VocalsRangeShift.cs), [SongChart.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/SongChart.cs), [GameManager.Loading.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Gameplay/GameManager.Loading.cs) | Shifts pitched `Vocals` & `Harmony` notes + slide children + scroll `RangeShifts` by `+semitones`, clamped strictly to `36..84` (never touching talkies `-1` or percussion `96`/`97`, deduplicated across shared phrases). `GuidePitchManager` automatically reflects shifted pitches. |
| **Smart Capo Subtraction & Virtual Standard E** | [RealGuitarTranspose.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/RealGuitar/RealGuitarTranspose.cs), [ProGuitarNote.cs](file:///C:/Dev/YARG-RealGuitar/YARG.Core/YARG.Core/Chart/Notes/ProGuitarNote.cs), [ProGuitarPlayer.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Gameplay/Player/ProGuitarPlayer.cs) | Lowers capo first when transposing down (`capoDrop = min(origCapo, -totalShift)`), updates displayed highway frets (`ApplyCapoDrop`), virtualizes uniform detunings (`D G C F A D` -> Standard E) when `Keep Standard E Tuning` is on, and scores your raw unshifted guitar at **0 ms extra detection latency**. |
| **Shifted GuitarMonitor DSP & WASAPI Channels** | [RealGuitarListener.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Gameplay/Player/RealGuitarListener.cs), [SettingsManager.Settings.cs](file:///C:/Dev/YARG-RealGuitar/Assets/Script/Settings/SettingsManager.Settings.cs), [en-US.json](file:///C:/Dev/YARG-RealGuitar/Assets/StreamingAssets/lang/en-US.json) | Runs native `BassPitchShiftDsp` on an in-memory mono decode push stream for monitored speaker audio ONLY (raw unshifted audio during tuner, shifted during gameplay, detector always raw). Adds `Guitar Windows Input Channel` (`Auto`, `Channel 1`, `Channel 2`, `Mono Sum`) with automatic active-channel lock for Scarlett Solo Input 2 over WASAPI. |

---

### 3. Clean `Transpose = 0` 5-Tier Real Guitar Songs Validation

All 3 songs were verified for recorded audio key via Chroma CQT, rebuilt from your clean `Transpose = 0` PDFs using [build_real_guitar_tabs.py](file:///C:/Users/tycox/.gemini/antigravity/brain/59782285-cc48-4788-9593-e4c39dc2571e/scratch/build_real_guitar_tabs.py), validated through our freshly compiled `YARG.Core.dll`, and audited via `chart_song.py --audit-only` (**Gold Standard PASS** on all 3):

| Song | Recorded Key | Lead Arrangement (`Transpose = 0`) | Default Key Shift | Smart Capo / Monitor Plan (Lead) | 5-Tier Event Ladder (`Beg / Easy / Med / Hard / Exp`) | Vocal Shift (`C3–D4` Fit) |
|---|---|---|---|---|---|---|
| **[Cover - Wonderwall](file:///C:/Users/tycox/OneDrive/Documents/OCTAVE/Auto-Chart%20Output/Cover%20-%20Wonderwall)** | `F# min` | Official Oasis Capo 2 (`Em7 / G / Dsus4 / A7sus4 / Cadd9 / D/F#`) | **`-4 st`** | **Capo OFF (0), Guitar `-2 st`** | `175 / 340 / 421 / 643 / 825` | `54..66 -> 50..62` (**100.0%**) |
| **[The Beatles - Yesterday](file:///C:/Users/tycox/OneDrive/Documents/OCTAVE/Auto-Chart%20Output/The%20Beatles%20-%20Yesterday)** | `F maj` | Official Paul `D G C F A D` (`G / F#m7 / B7 / Em / C / D7` + walkdown) | **`-3 st`** | **Standard E (Virtual Drop), Guitar `-5 st`** | `95 / 182 / 259 / 344 / 344` | `50..65 -> 47..62` (**97.1%**) |
| **[Brett Dennen - Ain't No Reason](file:///C:/Users/tycox/OneDrive/Documents/OCTAVE/Auto-Chart%20Output/Brett%20Dennen%20-%20Ain't%20No%20Reason)** | `C maj` | Official Capo 0 Standard E fingerpicking (`F / C / Dm / Bb / C`, `H/P`) | **`0 st`** | **Direct (Capo 0, Guitar `0 st`)** | `119 / 236 / 332 / 517 / 653` | `50..62 -> 50..62` (**100.0%**) |

*(Each song also includes a **Rhythm** companion arrangement: No-Capo Standard E voicings for Wonderwall and Yesterday, and simplified open-chord strums for Ain't No Reason.)*

---

### 4. Runtime & Native Binary Verification Summary
- **Shipped Managed Assemblies**: Confirmed `SongTransposeContainer`, `CreateKeyShiftMenu`, `ProcessMonitorPitchShift`, `RealGuitarWasapiChannel`, `RealGuitarKeepStandardTuning`, and `RealGuitarAutoMonitorTransposed` in `Assembly-CSharp.dll`, and `RealGuitarTranspose`, `ApplyVocalTranspose`, `IsPitchedStem`, `ApplyCapoDrop`, and `DefaultTranspose` in `YARG.Core.Package.dll`.
- **Native `yarg_audio.dll` + `bass.dll` Pitch-Shift DSP Proof** (against exact shipped binaries in `YARG_Data\Plugins\x86_64`, ABI `v30`, 48 kHz mono 5 ms real-time blocks):
  - `-2 st` (`0.8909`): `440.0 Hz -> 392.0 Hz` (**`+0.0 cents`** error, `1664 frames = 34.7 ms` latency)
  - `-4 st` (`0.7937`): `440.0 Hz -> 349.2 Hz` (**`+0.0 cents`** error, `1664 frames = 34.7 ms` latency)
  - `-5 st` (`0.7492`): `440.0 Hz -> 329.6 Hz` (**`+0.0 cents`** error, `1664 frames = 34.7 ms` latency)
  - `+2 st` (`1.1225`): `440.0 Hz -> 493.9 Hz` (**`+0.0 cents`** error, `1664 frames = 34.7 ms` latency)
- **Live `YARG.exe` Smoke Test**: Launched cleanly in isolated persistent data (`-persistent-data-path ...`), printed `YARG runtime-transpose b4387 (1782ca46)` and `BASS Successfully Initialized`, ran stably to Main Menu with zero code exceptions, and exited cleanly (`ExitCode = 0`).
- **Backup Integrity**: Confirmed [release-backup-v0.15.0-20261227-223938](file:///C:/Users/tycox/AppData/LocalLow/YARC/YARG/release-backup-v0.15.0-20261227-223938), [release](file:///C:/Users/tycox/AppData/LocalLow/YARC/YARG/release), and official YARG `v0.15.0` were completely untouched.
