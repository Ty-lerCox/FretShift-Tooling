# FretShift Gold Standard & Engine Validation Benchmarks

All metrics in this document are **live-measured production benchmarks** gathered directly from:
1. `chart_song.py --audit-only` across our 5 completed Gold Standard song packages in `G:\My Drive\Rockband\Charted Songs AI\`.
2. `sheet_vocals_aligner.py` (`benchmark_vocals_pyin`) F0 alignment evaluation against `vocals.ogg` (`44.1 kHz`, `hop_length=256`).
3. Direct JSON inspection & `YARG.Core.dll` parsing of our 5-tier dual-arrangement `realguitar-tab.json` + `realguitar.json` packages.
4. Our 4 standalone `.NET 8.0` C# validation harnesses (`ValidateRg`, `ValidateDsp`, `ValidateAccounts`, `ValidateOnline`).

---

## 1. Gold Standard Song Audit Scorecard (`chart_song.py --audit-only`)

Every song below passes **all 5 Gold Standard Quality Gates** (`STEMS`, `GRID`, `VOCALS`, `GUITAR`, and `STAMP`):

| Song Package | Stamp (`song.ini`) | Stems & Exact Frame Lock (`44.1 kHz`) | Tempo Map & `BEAT` Grid | `PART VOCALS` & `HARM1` Integrity (`perc96=0`) | Harmonix Vocal Feel (`55–85%` duty, `>=80ms` gap) | `PART GUITAR` 5-Lane Cascade (`E / M / H / X`) | Neck-Flow Anti-Clump (`top2<=68%`, `min>=5%`, `rep<=55%`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Brett Dennen — Ain't No Reason** | `Gold Standard` | `6` `.ogg` stems<br/>`8,827,418` frames (`200.168s`) | `2` tempos (`69.37..73.75 BPM`, `stdev=3.09`)<br/>`BEAT=246` | `52` phrases, `383` notes/lyrics, `SP=7`<br/>`D3(50)..D4(62)`, `unmatched=0`, `viol=0`, `perc96=0` | `duty = 64.1%`<br/>`med_gap = 144 ms`<br/>`lowRMS = 0` | `670` Exp events (`227 / 443 / 451 / 823`)<br/>`SP=8`, `fHOPO=85`, `fStrum=69`, `viol=0` | `G:16.2 R:20.8 Y:26.2 B:21.5 O:15.3`<br/>`top2=47.8%`, `min=15.3%`, `sameRep=0.0%` |
| **Cover — Wonderwall** | `Gold Standard` | `6` `.ogg` stems<br/>`12,305,029` frames (`279.026s`) | `2` tempos (`57.01..86.94 BPM`, click-locked)<br/>`BEAT=407` | `36` phrases, `342` notes/lyrics<br/>`F#3(54)..F#4(66)`, `unmatched=0`, `viol=0`, `perc96=0` | `duty = 78.6%`<br/>`med_gap = 95 ms`<br/>`lowRMS = 0` | `885` Exp events (`238 / 772 / 1178 / 1295`)<br/>`SP=8`, `fHOPO=315`, `fStrum=412`, `viol=0` | `G:13.0 R:20.6 Y:27.9 B:21.4 O:17.1`<br/>`top2=49.3%`, `min=13.0%`, `sameRep=0.0%` |
| **Cover — Wonderwall (-4)** *(Rubber Band 4.0)* | `Gold Standard (-4)` | `6` `.ogg` stems<br/>`12,305,029` frames (`0` drift vs. source!) | `2` tempos (`57.01..86.94 BPM`)<br/>`BEAT=407` | `36` phrases, `342` notes/lyrics<br/>`D3(50)..D4(62)`, `unmatched=0`, `viol=0`, `perc96=0` | `duty = 78.6%`<br/>`med_gap = 95 ms`<br/>`lowRMS = 0` | `885` Exp events (`238 / 772 / 1178 / 1295`)<br/>`SP=8`, `fHOPO=315`, `fStrum=412`, `viol=0` | `G:13.0 R:20.6 Y:27.9 B:21.4 O:17.1`<br/>`top2=49.3%`, `min=13.0%`, `sameRep=0.0%` |
| **The Beatles — Yesterday** | `Gold Standard` | `6` `.ogg` stems<br/>`5,522,888` frames (`125.236s`) | `52` bar-locked tempos (`med=96.60 BPM`, `stdev=1.69`)<br/>`BEAT=202` | `25` phrases, `171` notes/lyrics<br/>`D3(50)..F4(65)`, `unmatched=0`, `viol=0`, `perc96=0` | `duty = 77.8%`<br/>`med_gap = 95 ms`<br/>`lowRMS = 0` | `363` Exp events (`186 / 198 / 485 / 492`)<br/>`SP=6`, `fHOPO=14`, `fStrum=8`, `viol=0` | `G:13.2 R:17.1 Y:30.3 B:28.7 O:10.8`<br/>`top2=58.9%`, `min=10.8%`, `sameRep=6.4%` |
| **Bright Eyes — First Day Of My Life** | `Gold Standard` | `6` `.ogg` stems<br/>`8,116,498` frames (`184.048s`) | `73` bar-locked tempos (`med=94.61 BPM`, `stdev=4.36`, mixed `4/4`+`2/4`)<br/>`BEAT=282` | `33` phrases, `268` notes/lyrics, `SP=8`<br/>`C#3(49)..C#4(61)`, `unmatched=0`, `viol=0`, `perc96=0` | `duty = 63.6%`<br/>`med_gap = 95 ms`<br/>`lowRMS = 0` | `640` Exp events (`138 / 305 / 681 / 861`)<br/>`SP=8`, `fHOPO=64`, `fStrum=104`, `viol=0` | `G:16.3 R:21.4 Y:22.1 B:22.5 O:17.8`<br/>`top2=44.6%`, `min=16.3%`, `sameRep=2.3%` |

---

## 2. Vocal Pitch Accuracy (`pYIN` vs. `PART VOCALS`) & `C3–D4` Range Fit

Evaluated via `sheet_vocals_aligner.benchmark_vocals_pyin()` (`librosa.pyin` at `44,100 Hz`, `hop_length=256`, RMS-weighted median F0 per note window) and `voice-profile.json` (`C3–D4`, MIDI `48–62`):

| Song Package | Total Notes | Voiced Notes | Median Pitch Error (`medErr`) | Within `±0.50 st` | Outliers `>= 1.25 st` | Native Fit (`C3–D4`) | Runtime / Offline Shift Plan | Transposed Fit (`C3–D4`) |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | :--- | ---: |
| **Brett Dennen — Ain't No Reason** | `383` | `377` | **`0.200 st`** | **`83.6%`** | `4.5%` | **`100.0%`** (`D3..D4`) | `0 st` (`defaultTranspose: 0`) | **`100.0%`** |
| **Cover — Wonderwall** | `342` | `338` | **`0.200 st`** | **`87.3%`** | `3.0%` | `94.7%` (`F#3..F#4`) | `-4 st` (`defaultTranspose: -4`) | **`100.0%`** (`D3..D4`) |
| **Cover — Wonderwall (-4)** | `342` | `337` | **`0.200 st`** | **`87.5%`** | `2.4%` | **`100.0%`** (`D3..D4`) | Offline Rubber Band `4.0.0` `-4 st` (`0.00 ms` lag) | **`100.0%`** |
| **The Beatles — Yesterday** | `171` | `170` | **`0.200 st`** | **`85.9%`** | `4.7%` | `81.3%` (`D3..F4`) | `-3 st` (`defaultTranspose: -3`) | **`97.1%`** (`B2..D4`) |
| **Bright Eyes — First Day Of My Life** | `268` | `254` | **`0.400 st`** *(conversational indie-folk inflection)* | `59.4%` | `7.9%` | **`100.0%`** (`C#3..C#4`) | `0 st` (`defaultTranspose: 0`) | **`100.0%`** |

---

## 3. 5-Tier Stepped Real Guitar Benchmarks (`realguitar-tab.json`)

Every Real Guitar package ships **two full 5-tier arrangements** (`Lead` on `ProGuitar_22Fret` + `Rhythm` No-Capo Standard E companion on `ProGuitar_17Fret`), verified for monotonic difficulty scaling (`Beginner <= Easy <= Medium <= Hard <= Expert`) and `0 <= fret <= 22` after `ApplyCapoDrop`:

| Song (`defaultTranspose`) | Arrangement | Capo & Tuning | Runtime Smart Capo / Monitor Plan | Sections / Beats | Beginner (`0.00`) | Easy (`0.25`) | Medium (`0.50`) | Hard (`0.75`) | Expert (`1.00`) | Active Techniques (`t`) |
| :--- | :--- | :--- | :--- | :---: | :--- | :--- | :--- | :--- | :--- | :--- |
| **Brett Dennen — Ain't No Reason** (`0 st`) | `Lead`<br/>`Rhythm` | `Capo 0`, `[0,0,0,0,0,0]`<br/>`Capo 0`, `[0,0,0,0,0,0]` | `Direct` (`Capo 0`, `Mon 0 st`)<br/>`Direct` (`Capo 0`, `Mon 0 st`) | `6` / `246` | `119 (0ch)`<br/>`119 (0ch)` | `236 (0ch)`<br/>`237 (0ch)` | `332 (61ch)`<br/>`355 (287ch)` | `517 (135ch)`<br/>`473 (473ch)` | `653 (135ch)`<br/>`473 (473ch)` | `HammerOn (1)`, `PullOff (2)`<br/>Open strums |
| **Cover — Wonderwall** (`-4 st`) | `Lead`<br/>`Rhythm` | `Capo 2`, `[0,0,0,0,0,0]`<br/>`Capo 0`, `[0,0,0,0,0,0]` | **`Capo OFF (0), Guitar -2 st`**<br/>`Guitar -4 st` | `12` / `407` | `175 (0ch)`<br/>`175 (0ch)` | `340 (0ch)`<br/>`340 (0ch)` | `421 (246ch)`<br/>`421 (246ch)` | `643 (643ch)`<br/>`643 (643ch)` | `825 (825ch)`<br/>`825 (825ch)` | `FretHandMute (256)`<br/>`FretHandMute (256)` |
| **The Beatles — Yesterday** (`-3 st`) | `Lead`<br/>`Rhythm` | `Capo 0`, `[-2,-2,-2,-2,-2,-2]`<br/>`Capo 0`, `[0,0,0,0,0,0]` | **`Virtual Std E, Guitar -5 st`**<br/>`Guitar -3 st` | `8` / `202` | `95 (0ch)`<br/>`95 (0ch)` | `182 (0ch)`<br/>`182 (0ch)` | `259 (151ch)`<br/>`259 (151ch)` | `344 (261ch)`<br/>`340 (261ch)` | `344 (261ch)`<br/>`340 (261ch)` | Fingerpicked dyads/triads<br/>No-Capo Std E voicings |
| **Bright Eyes — First Day Of My Life** (`0 st`) | `Lead`<br/>`Rhythm` | `Capo 4`, `[0,0,0,0,0,0]`<br/>`Capo 0`, `[0,0,0,0,0,0]` | `Capo 4` (`Mon 0 st`; `-4 st -> Capo OFF`)<br/>`Direct` (`Capo 0`, `Mon 0 st`) | `8` / `280` | `87 (0ch)`<br/>`81 (0ch)` | `245 (0ch)`<br/>`273 (0ch)` | `422 (187ch)`<br/>`273 (141ch)` | `531 (222ch)`<br/>`405 (273ch)` | `640 (236ch)`<br/>`545 (281ch)` | `HammerOn (1)`, Travis picking<br/>Open `E/G#7/A/B7/C#m` |

---

## 4. Standalone C# Engine Validation Harnesses (`workspace-core/tests/`)

| Harness Project | Target Subsystems | Measured Result | Verified Invariants |
| :--- | :--- | :--- | :--- |
| **`ValidateDsp`** (`tests/validate-dsp/`) | Native `bass.dll` + `yarg_audio.dll` (`ABI v30`) `BassPitchShiftDsp` at `48 kHz` mono (`240`-frame / `5.0 ms` real-time push blocks) | **`PASS` (`0.0¢` error across all 4 shifts, gate `<= 15.0¢`)** | `-2 st` (`0.8909`): `440.0 -> 392.0 Hz` (**`+0.0¢`**, `1664 fr = 34.7 ms` latency)<br/>`-4 st` (`0.7937`): `440.0 -> 349.2 Hz` (**`+0.0¢`**, `1664 fr = 34.7 ms` latency)<br/>`-5 st` (`0.7492`): `440.0 -> 329.6 Hz` (**`+0.0¢`**, `1664 fr = 34.7 ms` latency)<br/>`+2 st` (`1.1225`): `440.0 -> 493.9 Hz` (**`+0.0¢`**, `1664 fr = 34.7 ms` latency) |
| **`ValidateRg`** (`tests/validate-rg/`) | `YARG.Core.dll` `RealGuitarTranspose`, `ProGuitarNote.ApplyCapoDrop`, `AudioHelpers.IsPitchedStem`, `RealGuitarLinker.Apply`, `SongChart.ApplyVocalTranspose` | **`PASS` (`100%` unit + end-to-end song assertions)** | Smart Capo Subtraction (`Wonderwall -4 -> drop=2, eff=0, mon=-2`), Virtual Standard E (`D-Std -2` virtualized; `Drop D` excluded), `ApplyCapoDrop` child/slide/anchor lowering, `perc96 == 0`, 5-tier monotonic difficulty counts |
| **`ValidateAccounts`** (`tests/validate-accounts/`) | SQLite `AccountDatabase` additive migrations, Player Accounts, Dual-Wielding (Real Guitar + Vocals), Bands, Split Career, 41 Achievements, Tour Catalog & Slot Matcher, Promoter Wager Escrow, Gear Shop Era-Gating | **`PASS` (`245 / 245` assertions, `0` failures)** | Many-to-one profile linking, simultaneous dual-wielding seat rewards, atomic currency ledger, Label Scout star thresholds, `$1,000` Wager escrow/forfeit/`$2,500`+Forge Token payout, Era upgrade, Gear Shop duplicate/Era-gate enforcement & `big_spender` auto-unlock |
| **`ValidateOnline`** (`tests/validate-online/`) | FretShift Online Co-Op Phase A: Binary Protocol Codec, Tailscale `100.64.0.0/10` CGNAT Discovery, `1280 B` MTU ceiling, LiteNetLib UDP Loopback, 4-Peer Chaos Simulation, 4-Machine SQLite Isolation & Wager Refund | **`PASS` (`59 / 59` assertions, `0` failures)** | Tailscale + LAN endpoint detection, real localhost UDP Host + 2 Clients (`1,000`-song library intersection), 4-peer chaos (`85 ms` RTT, `±25 ms` jitter, `5%` packet loss, stagger, unison, revive, mid-song drop), per-machine SQLite account/band isolation & host-abort wager refund |

---

## 5. Ultimate Guitar Zero-Prompt PDF Vault Benchmark (`ug-tab-pipeline/`)

- **Batch Run Provenance:** `35` Official Tab songs (`70` multi-page PDFs, `229` total US Letter pages, `31.2 MB`) exported into `C:\Dev\YARG-Workspace\tabs\<Artist - Song>\` via `stitch_ug_tab_pdf.py`.
- **Verification Results:** `100%` verified at `Transpose: 0` (`Original Pitch`), seam overlap `MAE < 12.0 / 255` across all stitched frames, `0` duplicate-track collisions (`dup_mae >= 5.0`), and `0` sliced staves/lyrics across page breaks.
