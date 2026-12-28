## FretShift `0.2.0` (A YARG Fork)

Standalone Windows x64 build combining upstream [`YARC-Official/YARG:dev`](https://github.com/YARC-Official/YARG) and [`extralifemike/YARG:realguitar`](https://github.com/extralifemike/YARG) with **Native Per-Song Runtime Transpose**, the **Rebuilt 10-Foot Controller-First UI**, **Modular & Auto-Generated Searchable Band Tours**, and the **Contextual Tour-Gated Gear Shop with Live 3D `.yarginst` Guitars**.

> Note: Direct-IP / Tailscale online co-op is being developed separately on the `online-coop` branch and is intentionally excluded from `0.2.0`.

### What's New in `0.2.0`

- **FretShift Rebrand & Rebuilt 10-Foot UI (19 Screens):**
  - Full Stage Noir 10-foot Material UI designed for TV and guitar-controller navigation across Main Menu, Game Modes, Band Select, Tour Browser, Active Tour Hub, Pre-Song Lobby, Account Hub, Contextual Gear Shop, Score Summary, Profiles & Bindings, and Pause HUD.
  - **Unified 10-Foot Settings (`11A-11H` + Global Search):** Ground-up pooled settings menu with instant category switching, live search across all 206 settings, mouse scroll-wheel support, and zero legacy submenu kick-backs.
  - **Much Faster Startup:** Eliminated the audio lock stall during startup and added `.rglinks` sidecar caching for fast quick-scan startup (`~27s -> ~6s`).
- **Modular Multi-Tour Engine & Searchable Library Tours (`03C` / `03D`):**
  - Lightweight 1-JSON-per-tour format under `StreamingAssets/tours/` (plus custom drop-in support under `%LOCALAPPDATA%Low\YARC\YARG\dev\custom\tours\`).
  - Ships with **14 curated tours (81 gigs)** covering Rock Band 1-4, RB DLC Hall of Fame, Guitar Hero 1-3, Real Guitar & Acoustic Showcase, 90s Grunge, Classic Rock, Heavy Metal, Indie & Modern Pop, and Promoter Wagers.
  - **Dynamic Library Tour Generator:** Automatically synthesizes searchable, ascending-difficulty **Artist Cover Band (3+ songs)**, **Genre**, **Decade**, and **DLC/Source** tours directly from your installed song library (`< 5 ms` instant search across 2,000+ tours).
  - **Active Tour Commitment & Full-Gig Enforcement:** Committing focuses your band on that tour until cleared (backing out to menus, settings, or the Gear Shop keeps your tour active; quitting mid-gig after Song #1 requires explicit Forfeit confirmation).
- **Contextual Tour-Gated Gear Shop & Live 3D `.yarginst` Guitars (`05B`):**
  - Clean, relevant-only shop that surfaces items tied to your active tour, unlocked completed tours, and owned locker (no dead placeholder rows).
  - Ships with **42 total shop items**, including **5 custom 3D `.yarginst` guitars** (*Obsidian Pulse Custom*, *Classic Sunburst Tribute*, *Seattle Grunge Relic*, *Neon Pop Synth Custom*, and *24K Gold Prestige Headliner*) that render live in 3D venues, plus custom textured highways and cloisonne enamel nameplate badges.
  - Includes 4 `$1` starter showcase items so first-time testers can immediately try a custom textured highway, enamel pin, and 3D `.yarginst` guitar right out of the box.
- **Native Per-Song Runtime Transpose & Playtest Polish:**
  - Direct `-` / `+` / scroll-wheel Runtime Key Shift (`-6` to `+6` semitones) in the Pre-Song Lobby, syncing live BASS pitched stems (drums/crowd unshifted), vocal highway + pitch scoring, and Real Guitar Smart Capo subtraction.
  - 1-click clickable Microphone Picker in Overshell, Profiles & Bindings, and Settings (Input & Mic), plus async non-blocking microphone metering that eliminates Bluetooth headset startup stalls.
  - Main Menu Exit confirmation dialog so pressing Back/Red never closes the game accidentally.

### Assets
- `FretShift-0.2.0-win-x64.zip`: Complete Windows x64 Standalone build (Unity `6000.3.5f2`, Mono), including `Guitar Pro Linker`, 14 curated tours, and 5 custom 3D `.yarginst` guitars.
- `SHA256SUMS.txt`: SHA-256 verification checksum.

### Source Commits
- `FretShift` (`YARG`): `daily-build` @ `585df90c` (tag `0.2.0`)
- `YARG.Core`: `daily-build` @ `601a391c` (tag `0.2.0`)

### Quick Start
1. Extract `FretShift-0.2.0-win-x64.zip` to any local folder and launch `YARG.exe` (uses the isolated `%LOCALAPPDATA%Low\YARC\YARG\dev` data folder, keeping official YARG `release` installs untouched).
2. Add your song folder(s) under **Settings -> Songs & Library**, and set up your guitar/mic under **Profiles & Bindings** or **Settings -> Sound / Input**.
3. Pick a band, commit to any curated or auto-generated tour in the **Tour Catalog**, and adjust **Runtime Key Shift** right from the Pre-Song Lobby whenever you want to fit a song to your vocal range.
