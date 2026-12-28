<p align="center">
  <img src="https://raw.githubusercontent.com/Ty-lerCox/FretShift/daily-build/docs/branding/README-header.png" alt="FretShift — A YARG Fork" width="100%" />
</p>

<h1 align="center">FretShift</h1>
<p align="center">
  <strong>A YARG Fork</strong> — Full-Band Co-op, Real Guitar + Smart Capo Subtraction, Native Per-Song Runtime Transpose &amp; Classic Band Tour Progression.
</p>

<p align="center">
  <a href="https://fretshift.com">fretshift.com</a> ·
  <a href="https://github.com/YARC-Official/YARG">Upstream YARG</a> ·
  <a href="https://github.com/extralifemike/YARG">Real Guitar Fork Lineage</a>
</p>

---

## What Makes FretShift Distinct

- **Native Per-Song Runtime Transpose (`-6 .. +6` semitones):** Shift any song in your library to match your singer's vocal range at runtime using `BassPitchShiftDsp` — pitched stems and vocal/harmony MIDI targets shift cleanly while drums stay 100% unshifted and sample-locked. Zero duplicate song folders.
- **Real Guitar + Smart Capo Subtraction:** Play authentic electric/acoustic guitar alongside plastic instruments with a 5-stage progressive learning ladder (`Beginner → Expert`). Downward key shifts automatically absorb capo positions first (`effectiveCapo = max(0, origCapo + shift)`) with zero-latency raw note detection and real-time shifted monitoring.
- **Persistent Player Accounts & Co-op Bands:** Separate human accounts (`accounts.db`) from instrument rigs (`profiles.json`) for 1-click couch co-op swapping and dual-wielding (e.g., Real Guitar + Vocals).
- **Classic Band Tour & Split Career:** Progress from Garage Dive Bars → Tour Van Clubs → Arena Buses → Stadium Jets across classic full-band and guitar tour campaigns, tracking **Arena Tour (Plastic)** and **Session Pro (Real Instruments)** career ranks under one Band roof, plus Achievements, Badges, Gear Shop cosmetics, and Promoter Wagers.

---

## Lineage & Attribution

FretShift is an independent fork proudly built on the open-source foundation of [**YARG (Yet Another Rhythm Game)**](https://github.com/YARC-Official/YARG) by YARC-Official and the Real Guitar work by [**extralifemike/YARG**](https://github.com/extralifemike/YARG).
