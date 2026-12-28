# FretShift — Master Brand Identity & Gemini AI Art Direction

> [!IMPORTANT]
> **Authorization & Status (`BRAND KIT LOCKED — PREP OUTSIDE GAME COMPLETE`):**
> - **Locked Logo Mark:** **V2-D — Geometric Highway-`F`** (true-vector SVGs, transparent PNGs, multi-size `.ico`, Stage Noir splash/loading plates, and web/GitHub assets built in `C:\Dev\YARG-Workspace\branding\final\`; see [BRAND_KIT.md](BRAND_KIT.md)).
> - **Locked Full-Game Art Style:** **Direction A (*Stage Noir & Anodized Precision*)** — approved from `concepts/04-art-style-triptych.png` and proven in `final\exports\Splash_Logo.png` & `LoadingBackground.png`.
> - **Locked Lineage Attribution:** **`A YARG FORK`** *(always concise and secondary; never clutters the primary mark or app icon)*.
> - **GitHub Repo Renamed:** `Ty-lerCox/YARG` → **`Ty-lerCox/FretShift`** (`https://github.com/Ty-lerCox/FretShift`, homepage `https://fretshift.com`).
> - **Game Files Untouched:** Zero files inside `C:\Dev\YARG-RealGuitar\Assets\`, `ProjectSettings\`, `YARG.Core\`, or Stitch Project `10730473644366509350` have been modified yet.

---

## 1. Brand Identity & Positioning

- **Primary Title:** **FretShift**
- **Domain:** `fretshift.com`
- **Lineage Lockup (LOCKED):** **`A YARG FORK`** *(secondary subtitle on Splash, Main Menu header, About dialog, and `fretshift.com`)*

### Why "FretShift" Embodies the Whole Game
1. **Fret (Every Instrument, Plastic to Real Strings):** Honors classic **5-Fret** couch co-op (Guitar, Bass, Drums, Vocals) alongside authentic **22-Fret Real Guitar** with progressive 5-tier stepped chord learning (`Beginner → Expert`).
2. **Shift (Runtime Key Shift & Smart Capo Subtraction):** Directly names our signature engine breakthrough — shifting any song `-6 .. +6` semitones in real time to fit your singer's vocal range while automatically sliding the guitarist's capo (`effectiveCapo = max(0, origCapo + shift)`) with zero duplicate song folders.
3. **Shift (Era & Career Progression):** Captures the climb from **Era 1 Dive Bars** → **Era 2 Tour Van Clubs** → **Era 3 Arena Buses** → **Era 4 Stadium Jets**, and our dual-track career (**Arena Showmanship** vs. **Session Pro Virtuoso**).

### Lineage & Attribution Rules
- **Respectful, Uncluttered Credit:** FretShift stands on its own silhouette while proudly crediting the open-source YARG engine and community.
- **Where Lineage Appears:**
  - **Title Splash & Full Horizontal Lockup (`>= 320px` wide):** Subtle uppercase secondary line `A YARG FORK` in `JetBrains Mono` / `Inter SemiBold` (`letter-spacing: 0.22em`, `#94A3B8` at `75%` opacity).
  - **Compact UI Headers (`< 320px`) & App Icons (`16×16`–`512×512`):** Omit subtitle text completely so the mark stays razor-sharp at taskbar scale.
  - **Save-Data Safety Note (For Future Rollout):** When rebranding `ProjectSettings.asset` display names later, explicitly pin `PathHelper.PersistentDataPath` (or keep `YARC/YARG` storage root compatibility) so existing `accounts.db`, `profiles.json`, and `song_transpose.json` saves never orphan.

---

## 2. Logo System & Lockup Architecture

### Design Principles (Locked After Round 1 Review)
- **Radical Simplicity:** Flat 2D Swiss-modern vector geometry with crisp hard edges and wide negative space. No ornate metallic shields, no fuzzy neon outer blur, no clip-art sparkles, no heavy 3D chrome.
- **Unified Mark + Icon DNA:** One simple geometric symbol serves seamlessly as both the inline brand emblem and the standalone `32×32` Windows taskbar `.ico` / desktop app icon (zero tiny text inside the icon).
- **Consistent Lineage Line:** Secondary wide-tracked **`A YARG FORK`** in muted `#94A3B8` slate beneath the full horizontal wordmark only.

### Round 2 Minimalist Logo Candidates (`concepts/v2/` — Active Selection Set)

| Concept | File | Motif & Visual Craft | Strengths |
| :--- | :--- | :--- | :--- |
| **V2-A** | `concepts/v2/v2-01-shifted-highway-clean.png` | **Solid Shifted Note-Highway** — Direct flat-vector elevation of Round 1 `01`: 3 solid white + 3 stepped-up electric-cyan perspective fret bars capped with a single `#FACC15` gold accent tip, upright condensed `FRETSHIFT` + `A YARG FORK`, and matching app icon tile. | Purest literal visualization of a transposed rhythm highway; zero glow clutter; rock-solid at icon scale. |
| **V2-B** | `concepts/v2/v2-02-capo-pick-minimal.png` | **Minimal Shifted Guitar Pick** — Two-piece flat pick sliced along a crisp diagonal step (white left half with fret cuts & `#22C55E` emerald dot + stepped-up `#00D3FF` cyan right half) + upright `FRETSHIFT` + `A YARG FORK` + matching app icon tile. | Immediately reads "guitar" from the pick silhouette alone without looking ornate or busy. |
| **V2-C** | `concepts/v2/v2-03-typographic-fret-cut.png` | **Typographic Fret-Cut + `FS` Monogram** — Wordmark-first simplicity (*Ableton / Valve* restraint): a single horizontal fret cut slices across white `FRET` and steps cleanly upward across cyan `SHIFT` with a `#FACC15` gold block on the `I`, paired with a matching `FS` monogram app icon. | Maximum editorial restraint; the wordmark *is* the logo with zero extra symbol needed in tight headers. |
| **V2-D** | `concepts/v2/v2-04-highway-f-emblem.png` | **Geometric Highway-`F` Emblem (YARG Lineage)** — Ultra-clean flat `F` built from 3 parallel vertical string/highway lines with a 45° diagonal bottom cut (a subtle cousin to YARG's iconic `Y` stem) and an ascending `#00D3FF` cyan pitch-shift upper step + matching app icon tile. | Most iconic standalone app icon (`16×16`–`512×512`) and strongest natural bridge between YARG's lineage and FretShift's own identity. |

### Round 1 Archive Plates (`concepts/01..04`)
| Plate | File | Status |
| :--- | :--- | :--- |
| **01** | `concepts/01-logo-wordmark-neon.png` | *Liked base direction — refined into flat vector **V2-A**.* |
| **02** | `concepts/02-logo-crest-stage.png` | *Retired — too busy / ornate compared to the minimalist brand goal.* |
| **03** | `concepts/03-app-icon-mark.png` | *Superseded by unified Round 2 app icons inside `concepts/v2/`.* |
| **04** | `concepts/04-art-style-triptych.png` | **APPROVED ART-STYLE BENCHMARK** — locks **Direction A (*Stage Noir & Anodized Precision*)** for all future game artwork. |

### Monochrome & Small-Scale Safe Variants (Post-Approval Export Spec)
- **`Logo_White.png` (`1024×512`):** Pure `#FFFFFF` silhouette mask with transparent alpha so Unity UI shaders can tint it dynamically.
- **Taskbar Micro-Grid Rule (`<= 32×32`):** Maximum 3 stepped bars, zero interior hairline borders thinner than `2px @ 32×32`, and high luminance separation (`#00D3FF` / `#F8FAFC` foreground against `#070B14`–`#101726` base; contrast ratio `>= 11:1`).

---

## 3. Color System & Stitch UI Harmony

FretShift's brand palette locks **1:1** to our Stitch Progression Design System (`Project 10730473644366509350` / `DESIGN.md`) so every generated logo, venue card, badge, and signature guitar drops into the dark-navy Material You List-Detail UI without CSS token churn.

### A. Locked Stage Surface Ramp (Stitch `DESIGN.md`)
| Token | Hex | Role in UI & Generated Art |
| :--- | :--- | :--- |
| `--bg-void` | `#070B14` | Deepest stage obsidian shadow floor & vignette perimeter in all AI artwork |
| `--bg-base` | `#0B101B` | Primary 16:9 screen canvas & app-icon dark core |
| `--bg-pane` | `#101726` | Material You list panes, hero strips, studio pedestal shadow midtones |
| `--bg-surface` | `#161E2E` | Card bodies, badge backplates, dark anodized metal surfaces |
| `--bg-elevated` | `#1D273B` | Active/hover surface elevation & subtle metallic bevel bounce light |

### B. Core Semantic & Career Accents
| Token | Hex | FretShift Brand & Gameplay Meaning |
| :--- | :--- | :--- |
| `--accent-cyan` | `#00D3FF` | **Primary FretShift Signal** · `SHIFT` wordmark accent · **Arena Tour** track · Primary CTAs |
| `--accent-gold` | `#FACC15` | **Spotlight Gold** · Headliner gigs · Era 4 Prestige · Full Combo · **AI Forge Tokens** |
| `--accent-emerald` | `#22C55E` | **Virtuoso Emerald** · **Session Pro (Real Guitar)** track · `[INSTALLED]` · Cash payouts |
| `--accent-amber` | `#F97316` | **Tube-Amp Amber** · Era 1 Garage warmth · Key Shift / Capo active indicator · Orange fret |
| `--accent-crimson` | `#EF4444` | **Overdrive Crimson** · Promoter Wager high-stakes risk · `No Safety Net` · Red fret |
| `--accent-blue` | `#3B82F6` | **Stage Cobalt** · Secondary architectural backlight · Blue fret |

### C. Proposed Additive Brand-Art Accents (Elevates Art Without Touching Stitch Tokens)
To prevent AI artwork from looking cold or monotone blue while keeping Stitch CSS 100% intact, all FretShift illustrations use two dedicated **lighting-only accents**:
1. **Dual-Career Shift Gradient (`#00D3FF` → `#38BDF8` → `#22C55E`):** Used sparingly on transposition energy lines and signature gear inlays to visually bridge *Arena Plastic* (`#00D3FF`) and *Session Real Guitar* (`#22C55E`).
2. **Tungsten Stage Rim (`#FACC15` → `#F97316`):** Every dark `#070B14` obsidian scene pairs cool `#00D3FF` cyan key/haze lighting (`~20%` of frame) with a crisp `#FACC15`/`#F97316` warm spotlight rim (`~10%` of frame), keeping `~70%` of the frame in rich `#070B14`–`#161E2E` shadow for instant UI text legibility.

### D. Era Color-Temperature Arc (Across Tour Mode)
- **Era 1 — Analog & Garage (`0+ Fans`):** `#0B101B` obsidian + warm `#F97316` tube-amp amber & worn brass + subtle `#00D3FF` pedal LED accents.
- **Era 2 — Club & Indie Circuit (`500+ Fans`, Tour Van):** `#070B14` rain-slicked slate + `#00D3FF` electric cyan neon + `#22C55E` emerald stage monitors.
- **Era 3 — Arena & Festival Rock (`2,500+ Fans`, Tour Bus):** `#070B14` arena void + `#00D3FF` cobalt/cyan truss beams + `#FACC15`/`#EF4444` pyro gold & crimson bursts.
- **Era 4 — Stadium & Future Legends (`10,000+ Fans`, Private Jet):** `#070B14` obsidian + `#F8FAFC` platinum beam arrays + `#FACC15` 24K prestige gold & `#00D3FF` prism lasers.

---

## 4. Three Reproducible Gemini AI Art-Style Directions

The biggest trap in AI-assisted game art is **style drift** — where venue cards look photorealistic, badges look like mobile-game cartoons, and forged guitars look like synthwave wallpaper. Each direction below uses a **strict locked prompt prefix + lighting budget + negative-prompt block** so every asset family looks painted by the same studio art team.

---

### Direction A (Recommended Flagship) — *"Stage Noir & Anodized Precision"*
> **Visual DNA:** *Arcane / Fender Custom Shop Showcase meets Rock Band 3 Concert Concept Art.*
> Semi-realistic graphic concert illustration combining **razor-sharp architectural silhouettes**, **tactile real-world materials** (flamed maple lacquer, brushed anodized aluminum, glowing vacuum tubes, heavy die-cast enamel, stage haze), and **dramatic dual-key concert rim lighting** on a deep `#070B14` obsidian floor.

- **Why It Wins for FretShift:**
  - Effortlessly spans **both** halves of our game: gritty Era 1 dive bars & authentic Real Guitar woodgrain/hardware **and** high-energy Era 4 stadium lasers & Milestone 6 1-of-1 Signature Gear.
  - Sits naturally inside Stitch's `#101726` / `#161E2E` dark-navy Material You cards without jarring cartoon outlines or sterile CAD stiffness.
  - Highly reproducible in Gemini (`Nano Banana` / `gemini-3-pro-image`) because physical material cues + two-light color-temperature locking (`#070B14` obsidian + `#00D3FF` cyan key + `#FACC15` gold rim) strongly constrain output variance.

#### Locked Master Style Template — `[STYLE_LOCK_A]`
```text
Stylized graphic concert-realism illustration in the unified FretShift "Stage Noir & Anodized Precision" art style: bold razor-sharp silhouettes, rich tactile physical materials (satin obsidian metal, brushed anodized aluminum, lacquered tonewood, warm vacuum-tube glass, subtle volumetric stage haze), painted brushwork with crisp vector-clean hard edges on mechanical details. Strict color & lighting palette: 70% deep dark-navy stage obsidian (#070B14 to #161E2E) shadows, 20% electric cyan (#00D3FF) key rim-lighting and atmospheric beam accents, 10% warm spotlight gold (#FACC15) and tube-amp amber (#F97316) highlights, optional emerald (#22C55E) indicator accents. Clean uncluttered composition, cinematic low-angle framing, dark edge vignette that blends seamlessly into #0B101B UI panels.
```

---

### Direction B — *"Screenprint Gig-Poster & Inked Halftone"*
> **Visual DNA:** *Rock Band 1/2 Tour Art meets Modern Mondo Limited-Edition Silkscreen Concert Posters.*
> High-contrast hand-inked linework, bold geometric screenprint color planes, crisp spot-color inks, and subtle silkscreen halftone shadow texture printed on deep `#0B101B` obsidian poster stock.

- **Pros:** Iconic punk/indie rock attitude; reads instantaneously at tiny thumbnail sizes; feels nostalgic to classic *Rock Band* tour maps.
- **Trade-offs:** Flattens boutique Custom Shop tonewoods, metallic guitar hardware, and 24K prestige finishes compared to Direction A; harder to make Era 4 futuristic stadiums and Real Guitar macro details feel premium.

#### Locked Master Style Template — `[STYLE_LOCK_B]`
```text
Bold graphic-novel silkscreen concert poster illustration in the unified FretShift "Screenprint Gig-Poster" art style: crisp angular black-ink linework, sharp cel-shaded shadow blocks, subtle fine halftone screenprint texture on dark obsidian (#0B101B) heavy cardstock. Strict limited spot-ink palette: deep stage navy (#070B14, #161E2E), electric cyan ink (#00D3FF), spotlight gold ink (#FACC15), emerald accent (#22C55E), and punchy crimson spot highlights (#EF4444). Strong graphic silhouette, zero soft airbrush gradients, zero photorealism, clean dark border margin.
```

---

### Direction C — *"Tactile Studio Hardware & Architectural Stage"*
> **Visual DNA:** *Teenage Engineering / Neural DSP Archetype Plugins meets Modern Console Showcase.*
> Ultra-clean industrial 3D studio rendering — precision CNC-machined chamfered obsidian aluminum, satin glass, micro-knurled brass hardware, and razor-thin `#00D3FF` / `#FACC15` volumetric LED light strips shot with crisp macro studio optics.

- **Pros:** Unbeatable audiophile luxury for the App Icon, Flex Badges, and Gear Shop / Real Guitar hardware; pairs tightly with `JetBrains Mono` telemetry UI.
- **Trade-offs:** Can feel slightly too clinical/studio-bound for sweaty Era 1 dive-bar gigs and beat-up Era 2 tour vans unless deliberately warmed up with stage atmosphere.

#### Locked Master Style Template — `[STYLE_LOCK_C]`
```text
Precision industrial studio 3D showcase render in the unified FretShift "Tactile Studio Hardware" art style: CNC-machined matte obsidian aluminum (#0B101B to #161E2E), chamfered dark titanium bevels, satin carbon and hand-rubbed tonewood accents, micro-etched details, lit by razor-sharp linear electric cyan (#00D3FF) and warm spotlight gold (#FACC15) studio rim lights against a pure dark stage-navy (#070B14) studio void. Tactile physical realism, crisp specular highlights, clean centered product-hero geometry, subtle shallow depth of field, zero background clutter.
```

---

### Direction Comparison Matrix

| Criterion | **Direction A: Stage Noir & Anodized Precision (Recommended)** | **Direction B: Screenprint Gig-Poster** | **Direction C: Tactile Studio Hardware** |
| :--- | :--- | :--- | :--- |
| **Stitch Dark-Navy UI Fit (`#070B14`–`#161E2E`)** | **10 / 10** — Seamless edge blending & matching specular accents | **8.5 / 10** — High contrast, flat paper texture contrast | **9.5 / 10** — Ultra-clean hardware match |
| **Era 1 Dive Bar → Era 4 Stadium Range** | **10 / 10** — Handles gritty amps and stadium lasers equally | **8.5 / 10** — Best in Era 1–2, flatter in Era 4 | **7.5 / 10** — Best in Era 3–4, too clean for Era 1 dive bars |
| **Milestone 6 1-of-1 Signature Guitars** | **10 / 10** — Lush woodgrain, lacquer, brass & cyan inlays | **7 / 10** — Loses fine tonewood/hardware luxury | **10 / 10** — Museum-grade instrument macro shots |
| **Badges, Icons & Small Card Readability** | **9.5 / 10** — Crisp graphic silhouettes + metallic bevels | **9.5 / 10** — Bold graphic shapes | **9.5 / 10** — Sharp CNC enamel/metal pins |
| **Gemini Prompt Consistency (Low Drift)** | **High** — Dual-key palette + graphic-realism rules lock tightly | **High** — Spot-ink palette constrains colors | **High** — Studio void constrains backgrounds |

> [!TIP]
> **Hybrid Refinement Option:** Lock **Direction A (*Stage Noir & Anodized Precision*)** as the master game-wide art style, while borrowing Direction C's **chamfered CNC anodized bevel discipline** specifically for `512×512` App Icons and Enamel Flex Badges so micro-scale UI emblems look like physical precision hardware.

---

## 5. Global Negative Prompt & Anti-Drift Guardrails

Append `[NEGATIVE_LOCK]` (expressed as explicit negative exclusions in Gemini image prompts) to **every** FretShift asset generation call:

```text
STRICT EXCLUSIONS (DO NOT INCLUDE): No text, no words, no letters, no watermarks, no signatures, no fake UI buttons or HUD overlays (unless generating an explicit wordmark plate). No purple-magenta synthwave vaporwave blobs, no pastel or white/light backgrounds, no cartoon/chibi/anime characters, no human faces or hands ( avoids finger/fretboard anatomy distortion), no malformed instrument geometry (strictly 6 guitar strings and 6 tuning pegs on standard guitars, straight parallel frets, accurate bridge/pickup alignment), no muddy lens-flare clutter, no busy high-contrast noise in background margins.
```

### Why "No Human Faces/Hands" Is a Secret Weapon for Rhythm-Game Cohesion
- Focusing Venue Cards on **atmospheric stage architecture & lit backline gear**, Band Avatars on **iconic band crests/mascots/emblems**, and Gear Cards on **hero instruments on studio/stage pedestals** eliminates 99% of uncanny AI character drift while feeling authentically like *Rock Band / Fender Custom Shop* presentation.

---

## 6. Master Prompt Blueprints Across All 7 Asset Families

All templates below use **Direction A (`[STYLE_LOCK_A]`)** + **`[NEGATIVE_LOCK]`**. Swap `[STYLE_LOCK_B]` or `[STYLE_LOCK_C]` if another direction is chosen.

### 6.1 Title Splash & Hero Key Art (`1920×1080`, `16:9`)
- **Target Slot:** `Assets/Art/UI/Splash_Logo.png` / Title Backdrop (with crisp vector logo composited cleanly in upper/center focal zone).
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  Wide 16:9 concert stage hero key art viewed from low behind a boutique electric guitar on a stage stand and glowing pedalboard looking out toward a dark moody arena stage bathed in deep #070B14 obsidian shadow, crisp #00D3FF electric cyan truss spotlight beams cutting through subtle haze, and warm #FACC15 tungsten rim light glinting off frets and drum cymbals. Leave an uncluttered dark obsidian #070B14 focal void in the upper-center third for title logo placement.
  [NEGATIVE_LOCK]
  ```

### 6.2 Tour Venue Cards & Gig Posters (`1280×720` `16:9` Card Banner / `800×1000` `4:5` Poster)
- **Target Slot:** Stitch Screen `03` (`Band Tour Hub`) venue header banner & campaign cards (`core_tour.json` venues across RB1, RB2, RB3, GH3, and Promoter Wagers).
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  16:9 widescreen Tour Venue showcase illustration of {VENUE_NAME} ({ERA_DESCRIPTION}, e.g., "intimate brick-walled underground rock club with glowing tube amp stacks, vintage drum kit on a low timber stage, rain-slicked neon cyan light spilling down industrial stairs"). Dominant #070B14-#101726 obsidian shadows on the bottom and left edges for clean UI typography overlay, accented by {ERA_ACCENT_HEX} stage lighting and warm #FACC15 tungsten amp-jewel highlights. Empty stage moments before the headliner walks out.
  [NEGATIVE_LOCK]
  ```

### 6.3 Era Transport Art (`1200×400` / `16:9` Side-Three-Quarter Showcase)
- **Target Slot:** Stitch Screen `01` & `02` (`Band Select` & `Tour Hub` transport tier banner: Era 1 Beat-Up Hatchback → Era 2 Indie Tour Van → Era 3 Custom Tour Bus → Era 4 Matte-Obsidian Private Jet).
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  Sleek three-quarter profile hero illustration of {TRANSPORT_VEHICLE} (e.g., "a rugged midnight-navy indie band tour van loaded with flight cases visible through rear windows, rolling along wet dark asphalt at night"). Dramatic #00D3FF electric cyan streetlight reflections along body panels and warm #FACC15/#F97316 headlight/amber marker rim glow, isolated smoothly into a deep #070B14 obsidian perimeter vignette.
  [NEGATIVE_LOCK]
  ```

### 6.4 Co-op Band Avatars & Crests (`512×512`, `1:1`)
- **Target Slot:** Stitch Screen `02` (`Band Select` roster cards) & Score Screen Band strip.
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  Centered 1:1 iconic rock band emblem crest on a dark #0B101B chamfered slate medallion: {BAND_MOTIF} (e.g., "a geometric lightning-struck vacuum tube and crossed guitar neck crest"), rendered in brushed anodized silver, electric cyan (#00D3FF) luminous inlays, and spotlight gold (#FACC15) metallic trim. Bold symmetrical silhouette readable at 64x64 pixels, pure #070B14 obsidian outer background.
  [NEGATIVE_LOCK]
  ```

### 6.5 Achievement & Gear Shop Flex Badges (`512×512`, `1:1`)
- **Target Slot:** Stitch Screen `04` (`Account Hub` 41 achievements) & Screen `05` (`Gear Shop` badges: `GARAGE PUNK`, `VAN LIFE`, `CUSTOM SHOP`, `ARENA VIP`, `24K GOLD`, `ROYALTY`).
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  Macro 1:1 showcase of a precision die-cast metallic and hard-enamel collector pin badge centered on a #070B14 dark obsidian background: {BADGE_ICON_MOTIF} (e.g., "a 24K brushed gold crown interlocked with a glowing cyan shifted fret emblem"). Thick chamfered metal walls, deep cloisonné enamel fills in {BADGE_COLOR_HEX} and #101726 obsidian, crisp top-left #FACC15 specular rim highlight, zero tiny filigree, bold silhouette readable down to 48x48 pixels.
  [NEGATIVE_LOCK]
  ```

### 6.6 Gear Shop & Milestone 6 1-of-1 AI-Forged Signature Instruments (`1024×1024`, `1:1` / `4:3`)
- **Target Slot:** Stitch Screen `05` (`Gear Shop` preview drawer) & Milestone 6 `ForgedItems` Trophy Wall (`%LOCALAPPDATA%Low\YARC\YARG\dev\forged\<itemGuid>.png`).
- **Runtime C# Variable-Interpolation Blueprint (Milestone 6 Ready):**
  ```text
  [STYLE_LOCK_A]
  Centered hero studio-stage portrait of a 1-of-1 custom-forged {INSTRUMENT_TYPE} (e.g., "boutique 6-string offset electric guitar with 6 inline tuning pegs and 22 straight parallel frets") angled at 35 degrees on a minimalist dark anodized pedestal. Custom finish inspired by {GIG_PROVENANCE_THEME}: {BODY_FINISH_MATERIAL} body in {ALBUM_PALETTE_ACCENTS} harmonized with deep obsidian (#0B101B), {HARDWARE_FINISH} bridge and pickups, subtle glowing {CAREER_TRACK_HEX} (#00D3FF for Arena Tour / #22C55E for Session Pro) fret-edge inlays, and warm #FACC15 spotlight rim reflection. Surrounded by clean #070B14 dark stage void.
  [NEGATIVE_LOCK]
  ```

### 6.7 16:9 UI Stage & Menu Backgrounds (`1920×1080`, `16:9`)
- **Target Slot:** `Assets/Art/Menu/Backgrounds/LoadingBackground.png` & full-screen progression menu backdrops.
- **Luminance Rule:** Keep average luminance `<= 12%` and avoid bright high-frequency edges in the center `80%` safe zone so Stitch `#101726` / `#161E2E` translucent panels and `#F8FAFC` text maintain effortless contrast.
- **Prompt Template:**
  ```text
  [STYLE_LOCK_A]
  Subtle atmospheric 16:9 dark-navy stage architectural background (#070B14 to #0B101B): soft out-of-focus concert truss geometry in deep distance, gentle diagonal #00D3FF electric cyan volumetric light shaft at 15% opacity from top-left, subtle warm #FACC15 ember bokeh glow at 8% opacity near bottom-right, smooth low-contrast obsidian center designed as a calm readable UI backdrop.
  [NEGATIVE_LOCK]
  ```

---

## 7. Future Post-Approval Rollout Map *(Untouched in Prep Stage)*

Once a winning logo lockup and art direction are selected, implementation will proceed cleanly across these exact targets:

1. **Brand Master Exports (`C:\Dev\YARG-Workspace\branding\final\`):**
   - Clean alpha-cut SVG/PNG masters for `Logo.png` (`1024×512`), `Logo_White.png` (`1024×512`), `Splash_Logo.png` (`1920×1080`), `Icon_Stable.png` (`512×512`), `FretShift_Colorless.png` (`512×512`), and multi-size Windows `FretShift.ico` (`256/128/64/48/32/16`).
2. **Stitch Design System & Screens (`Project 10730473644366509350`):**
   - Update `DESIGN.md` header & brand tokens, replace temporary SVG badge in `01-game-modes` through `06-score-summary` with the approved **FretShift** mark + `A YARG FORK` subtitle, and drop generated Venue/Shop preview art into Screen `03` and Screen `05`.
3. **Unity Project (`C:\Dev\YARG-RealGuitar`):**
   - Swap UI textures in `Assets/Art/UI/` and `LoadingBackground.png`, update window title / menu headers to **FretShift** (`A YARG Fork`), and preserve the existing `YARC/YARG` persistent save directory path in `PathHelper` so `accounts.db` and `song_transpose.json` carry forward seamlessly with zero migration risk.
