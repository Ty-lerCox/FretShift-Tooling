# FretShift — AI Custom Content & Gear Shop Asset Pipeline Audit

> **Status:** Prep / R&D Complete (`ZERO` game files modified)  
> **Art Direction Lock:** Direction A — *Stage Noir & Anodized Precision* (`branding/ART_DIRECTION.md`)  
> **Proof-of-Concept Assets:** `C:\Dev\YARG-Workspace\custom-content-lab\poc-pack-01\` (4 verified lossless PNGs)

---

## 1. Executive Summary

A full read-only audit of `C:\Dev\YARG-RealGuitar` (`YARG.Tour`, `YARG.Settings.Customization`, `YARG.Gameplay.Visuals`, `YARG.Themes`, and `YARG.Venue`) confirms two major takeaways for FretShift's Gear Shop & Custom Content pipeline:

1. **Pure 2D Gemini / Nano Banana artwork delivers massive visual payoff immediately** across **Custom Textured Highways** (`background.png` + `side.png`), **Cloisonné Enamel Flex Badges**, **Gear Shop 65% Showroom Hero Cards**, **Tour Venue Banners**, and **2D Stage Noir Venue Backdrops** (`dev\venue\*.png`, which YARG loads natively today with *zero* code changes).
2. **YARG already ships a real 3D custom instrument & character runtime (`.yarginst` and `.yargchar`)**, powered by `UniVRM v0.131.0` and two-hand humanoid guitar IK (`GuitarInstrumentAnchors` + `GuitarIKDriver`). However, **neither `.yarginst` nor `.yargchar` loads raw `.glb` or `.vrm` files directly from disk at runtime** — both wrap compiled **Unity `AssetBundle` containers** exported via `BackgroundHelper` in the Unity Editor with strict bone/anchor validation, and **3D Drums/Keys have no runtime `.yarginst` consumer yet**.

By structuring our content roadmap into **Tier 1 (Instant 2D Drop-In)** → **Tier 2 (Showroom + Texture-Swapped Pre-Anchored 3D Guitars)** → **Tier 3 (Full Custom 3D Meshes, `.yargchar` VRM Avatars & `.yarground` Stages)**, we can ship high-impact purchasable cosmetics immediately while avoiding messy AI-mesh topology traps.

---

## 2. Proof-of-Concept Pack #1 (`poc-pack-01\`)

All four proof-of-concept assets were generated under `ART_DIRECTION.md` **Direction A (*Stage Noir & Anodized Precision*)** (`#070B14`–`#161E2E` obsidian surface ramp, `#00D3FF` electric cyan, `#FACC15` spotlight gold, `#22C55E` virtuoso emerald) and verified against `[NEGATIVE_LOCK]`:

| File (`custom-content-lab\poc-pack-01\`) | Dimensions & Size | Target In-Game Seam | Visual & Technical Verification |
| :--- | :--- | :--- | :--- |
| **`01-highway-stage-noir-cyan.png`** | `768 × 1536` PNG (`1:2`, `1.03 MB`) | `HighwayPreset.BackgroundImage` (`_Layer_2_Texture` / `background.png`) | Strictly flat 90° orthographic 5-lane dark anodized carbon/obsidian deck, continuous `#00D3FF` cyan side rails, restrained `#FACC15` gold center diamonds, uniform `192px` periodic fret grid, zero vertical wrap seam, zero text. |
| **`02-highway-custom-shop-maple-gold.png`** | `768 × 1536` PNG (`1:2`, `1.49 MB`) | `HighwayPreset.BackgroundImage` (`_Layer_2_Texture` / `background.png`) | Strictly flat 90° orthographic bookmatched dark smoked flamed maple fretboard, `128px` uniform periodic `#FACC15` gold fretwires, Custom Shop split-diamond gold/emerald-abalone inlays, satin obsidian + gold purfling binding, zero vertical wrap seam, zero text. |
| **`03-badge-session-virtuoso.png`** | `1024 × 1024` PNG (`1:1`, `1.03 MB`) | `ShopItemDefinition` (`Category: "Badge"`) / `AccountBadgeInfo` | Heavy chamfered obsidian die-cast collector emblem on `#070B14` void, thick brushed 24K `#FACC15` gold bevel walls, 3 stepped `#00D3FF` cyan cloisonné fret bars with 45° pitch-shift cut + faceted `#22C55E` emerald crown gem. Zero letters/gibberish; crisp down to `48×48`px. |
| **`04-shop-guitar-obsidian-pulse.png`** | `1152 × 864` PNG (`4:3`, `0.88 MB`) | `GearShopMenu` 65% Showroom Stage (`Guitars` & `AIForge` preview) | *"Obsidian Pulse Custom"* double-cutaway offset electric guitar on matte A-frame stand in `#070B14` Stage Noir rim lighting. Verified **exact 6 inline gold tuning pegs**, **exact 6 parallel strings**, accurate double-12th fret inlays, cyan body pinstripe binding, and blank text-free headstock. |

### Zero-Code Manual Test (Works in Live Build Today)
Because YARG's `HighwayPreset` loader already supports custom PNG textures on disk, `01-highway-stage-noir-cyan.png` and `02-highway-custom-shop-maple-gold.png` can be previewed in-game **right now without touching a single line of code**:
1. Launch YARG/FretShift → **Settings → Presets → Highway Presets** → copy `Default` (creates a custom preset JSON under `%LOCALAPPDATA%Low\YARC\YARG\dev\custom\highwayPresets\`).
2. Assign `01-highway-stage-noir-cyan.png` (or `02-highway-custom-shop-maple-gold.png`) to **Background Image** (`FileInfoSetting.cs` automatically copies it to `<PresetFolder>\background.png`).
3. Set **Background Base Color 2** (`_Layer_2_Color`) to `#FFFFFF` with high alpha (`220–255`) and **Background Pattern Color** (`_Layer_4_Color`) to `#00000000` (transparent) so the default floral `SidePattern_Default.png` overlay disappears and your custom texture renders at full RGB fidelity.

---

## 3. Three-Tier Content Pipeline Breakdown (Grounded in Repo Source)

### Tier 1 — Instant 2D AI Drop-In Assets (Pure Gemini PNGs + Minimal UI/JSON Wiring)

#### 1A. Custom Textured Note Highways (`background.png` + `side.png`)
- **Audited Source Files:**
  - `YARG.Core\YARG.Core\Game\Presets\HighwayPreset.cs` (`FileInfo? BackgroundImage`, `FileInfo? SideImage`, `BaseWaviness`, `SideWaviness`)
  - `Assets\Script\Settings\Customization\HighwayPresetContainer.cs` & `Assets\Script\Settings\Types\FileInfoSetting.cs` (maps `BackgroundImage` → `<ExtraContentFolder>\background.png` and `SideImage` → `<ExtraContentFolder>\side.png`)
  - `Assets\Script\Gameplay\Visuals\TrackMaterial.cs` & `Assets\Art\Materials\Gameplay\Track\Track.mat` (`Track.shadergraph`)
  - `Assets\Script\Tour\ShopModels.cs` & `Assets\Script\Tour\ShopCosmeticApplier.cs`
- **How YARG Renders Highway Textures Today:**
  - `Track.mat` composites `_Layer_1_Color` (solid base floor), `_Layer_2_Texture` (`SmallPattern_Default.png`, `350×735` RGBA, multiplied by `_Layer_2_Color`), and `_Layer_4_Texture` (`SidePattern_Default.png`, `350×735` RGBA, multiplied by `_Layer_4_Color`), scrolling vertically via `_Scroll = time * noteSpeed / 4f` with `TextureWrapMode.Repeat`.
  - When a custom `background.png` is present, `TrackMaterial.SetTextures()` swaps `_Layer_2_Texture` to the custom PNG via `Texture2D.LoadImage()` and sets `_Layer_2_Parallax = 1f`.
- **Current Gear Shop Gap & Simple Seam:**
  - Today, all 7 highways in `Assets\StreamingAssets\shop_catalog.json` only populate hex colors in `ShopHighwayPalette`, which means every purchased shop highway merely re-tints YARG's default floral filigree pattern (`SmallPattern_Default.png`).
  - **Tiny C# Bridge (~20 lines when authorized):** Add optional `BackgroundTexture` and `SideTexture` relative paths (e.g. `"shop_art/highways/01-highway-stage-noir-cyan.png"`) to `ShopHighwayPalette`. Inside `ShopCosmeticApplier.EnsureHighwayPreset()`, copy the PNG from `StreamingAssets` into `preset.GetExtraContentFolder()/background.png`, set `preset.BackgroundImage = new FileInfo("background.png")`, set `BackgroundBaseColor2 = #FFFFFFFF`, and mute `BackgroundPatternColor = #00000000` unless a custom `side.png` is supplied.
- **Honest Real Guitar (`ProGuitarNeck.cs`) Distinction:**
  - Standard **5-Fret Guitar/Bass**, **4-Lane/Pro Drums**, and **5-Lane/Pro Keys** all render `TrackMaterial` (`HighwayPreset`).
  - In **22-Fret Real Guitar** (`Assets\Script\Gameplay\Visuals\TrackElements\ProGuitar\ProGuitarNeck.cs`), when `DarkLane` (*Rocksmith view*) is enabled, the standard scrolling highway mesh is hidden in favor of procedural 3D strings, fretwires, numbers, and hand-window guides (`HandLaneColor`). Standard `HighwayPreset` textures appear in Real Guitar when `DarkLane` is off, and a future small hook can optionally theme `ProGuitarNeck`'s lane tint/inlay palette to match equipped Session Pro presets.

#### 1B. Purchasable Cloisonné Enamel Flex Badges & Band Emblems
- **Audited Source Files:**
  - `Assets\StreamingAssets\shop_catalog.json`, `Assets\Script\Tour\ShopCatalog.cs`, `Assets\Script\Accounts\AchievementModels.cs` (`AccountBadgeInfo`), `Assets\Script\Tour\UI\GearShopMenu.cs` (`RenderLiveVisualPreview`, lines 629–653).
- **How It Works Today vs. Upgrade:**
  - Currently, shop badges (`GARAGE PUNK`, `VAN LIFE`, `CUSTOM SHOP`, `ARENA VIP`, `24K GOLD`, `ROYALTY`) are text-only `[TAG]` pills (`BadgeTag` + `BadgeColor`).
  - Adding an optional `BadgeIcon` (`StreamingAssets/shop_art/badges/*.png`, `1024×1024` master or `256×256` runtime sprite) lets `GearShopMenu` display the macro collector pin (`03-badge-session-virtuoso.png`) inside the 65% Showroom Stage and beside the player's nameplate in Account Hub, Band Select, and the Score Screen.

#### 1C. Stage Noir 2D Venue Backdrops (`ZERO` Game Code Required Today!)
- **Audited Source Files:**
  - `Assets\Script\Venue\VenueLoader.cs` (`_imageExtensions = { "*.png", "*.jpg", "*.jpeg" }`, `_videoExtensions = { "*.mp4", "*.mov", "*.webm" }`, `_venueFolder = Path.Combine(PathHelper.PersistentDataPath, "venue")`)
  - `Assets\Script\Gameplay\BackgroundManager.cs` (`BackgroundType.Image` / `BackgroundType.Video`)
- **Immediate Capability:**
  - Any `1920×1080` (`16:9`) Stage Noir concert backdrop PNG (or subtle animated stage-light `.webm`/`.mp4` loop) dropped into `%LOCALAPPDATA%Low\YARC\YARG\dev\venue\` is **immediately discovered, selectable, and pinnable** as a live gameplay stage venue today!
  - In the Gear Shop, a new `"VenueBackdrop"` category can unlock curated Era 1–4 stage art straight into `dev\venue\` with almost zero engine risk.

#### 1D. Gear Shop 65% Showroom Hero Cards, Tour Venue Banners & Milestone 6 Forge Cards
- **Audited Source Files:**
  - `Assets\Script\Tour\UI\GearShopMenu.cs` (`_visualStageHost` `254px` spotlight box & `M6Hero` card, lines 215–218 & 655–670), `Assets\Script\Tour\UI\TourHubMenu.cs`.
- **Immediate Capability:**
  - Right now, browsing `Guitars & Bass`, `Drums`, `Mics`, or `★ AI Forge` in `GearShopMenu` renders a plain text placeholder box (`M6Hero`). Binding `PreviewImage` (`1152×864` `4:3` PNGs like `04-shop-guitar-obsidian-pulse.png`) immediately turns the right 65% pane into a Fender Custom Shop visual showroom — and establishes the exact local image-card rendering path needed later for Milestone 6's `dev\forged\<itemGuid>.png` Trophy Wall.

---

### Tier 2 — Hybrid 3D Instruments: Pre-Anchored Base Meshes + AI-Generated UV Finishes (`.yarginst`)

#### Honest Audit of YARG's 3D Instrument Pipeline
- **Audited Source Files:**
  - `Assets\Script\Venue\Instruments\InstrumentRegistry.cs` (`dev\custom\instruments\*.yarginst`)
  - `Assets\Script\Venue\Instruments\InstrumentPackage.cs` (`ContentPackage` binary header `JSON` + `BUND` AssetBundle)
  - `Assets\Script\Venue\Instruments\CustomInstrumentResolver.cs` (per-profile `ProfileCustomization.GetInstrument` & global `Settings.CustomInstruments`)
  - `Assets\Script\Venue\Instruments\GuitarInstrumentAnchors.cs` & `InstrumentAnchorValidation.cs`
  - `Assets\Editor\InstrumentAnchors\InstrumentExportWindow.cs` & `Assets\Script\Helpers\BackgroundHelper.cs` (`ExportInstrument`)
  - Shipped reference 3D models: `Assets\Resources\Instruments\Guitar\DefaultGuitar.prefab` (`electric_guitar.fbx`) and `Assets\Resources\Instruments\Bass\DefaultBass.prefab` (`Bass Guitar.fbx`)

#### Crucial Engine Facts (What Works vs. What Does Not)
1. **Supported 3D Instrument Roles Today:**
   - **`Guitar`** and **`Bass`**: **100% live at runtime!** Mounted to humanoid character `UpperChest` (`MountKind.HandheldTorso`) and animated dynamically by `GuitarIKDriver` (left hand interpolates logarithmically between `Fret1` and `Fret20`; right hand strums `StrumTarget`).
   - **`Vocals` (Microphone)**: **Partially live**, with an important caveat in `CustomInstrumentResolver.cs` (lines 74–78 & 114–131): custom `.yarginst` microphones are **ignored** unless the active venue character prefab has an explicitly authored `InstrumentAttachSlot.VocalsMic` socket (`HasMicAttachPoint`).
   - **`Drums` and `Keys`**: **NOT supported by `.yarginst` yet.** `CustomInstrumentResolver.ResolveAsync()` (lines 61–64) and `InstrumentAnchorValidation.TryValidate()` (line 91) explicitly reject `Drums` and `Keys` (`"role Drums has no runtime consumer yet"`). Drum kits are currently embedded inside `.yarground` 3D venue scenes.
2. **Why Raw AI Image-to-3D (`.glb` / `.obj`) Cannot Drop Directly Into `custom\instruments\`:**
   - YARG does **not** load `.glb` or `.fbx` instruments from disk at runtime; it loads `.yarginst` packages containing a compiled Unity `AssetBundle` (`assets/_instrument.prefab` + macOS `_metal.bytes` shader sub-bundle).
   - Every Guitar/Bass prefab must carry `GuitarInstrumentAnchors` with meter-accurate child transforms (`MountPoint` `0.470m–0.701m` from `Fret1`, `Fret1` & `Fret20` oriented `+Z` along fingers / `-Y` palm onto fretboard, `StrumTarget`, `LeftElbowHint`, `RightElbowHint`). Raw AI-generated 3D guitar meshes routinely suffer from warped necks, wrong tuner/string counts, and arbitrary pivot scales that break left-hand IK.
3. **The High-Leverage Tier 2 Solution (Blender Base Silhouettes + Gemini AI UV Finishes):**
   - Author **3–4 clean, UV-unwrapped base 3D guitar/bass meshes** in Blender (or derive clean body UV variants starting from YARG's metric scale in `electric_guitar.fbx` / `Bass Guitar.fbx`): *Classic Double-Cut*, *Modern Offset ("Obsidian Pulse")*, *Single-Cut Prestige*, and *4-String Precision Bass*.
   - Calibrate `GuitarInstrumentAnchors` **once per base silhouette** in Unity Editor.
   - Use **Gemini (`Nano Banana`)** to generate `2048×2048` seamless tonewood, carbon, anodized pinstripe, and hardware albedo/roughness finish maps, pair each `.yarginst` export with a matching `1152×864` Showroom Hero render (`04-shop-guitar-obsidian-pulse.png`), and batch-export `.yarginst` files via a headless Unity Editor CLI wrapper around `BackgroundHelper.ExportInstrument()`.
   - When a player buys & equips a 3D Guitar in `GearShopMenu`, `ShopCosmeticApplier` simply calls `ProfileCustomization.SetInstrument(profile, CharacterType.Guitar, info)`!

---

### Tier 3 — Full Custom 3D Characters (`.yargchar` / VRM 1.0), `.yarground` 3D Stages & 3D Note Themes

#### Honest Audit of 3D Venue Characters (`UniVRM` + `.yargchar`)
- **Audited Source Files:**
  - `Packages\manifest.json` (`com.vrmc.gltf` & `com.vrmc.vrm` `UniVRM v0.131.0`)
  - `Assets\Script\Venue\Characters\VRMCharacter.cs`, `CharacterPackage.cs`, `CharacterPrefabLoader.cs`, `CharacterAssembler.cs`, `CharacterManager.cs`
  - `Assets\Editor\CharacterExportWindow.cs` (`YARG/Tools/Export Character`)
- **How Characters Actually Work in YARG:**
  - Even though `UniVRM v0.131.0` is installed, **YARG does NOT load raw `.vrm` files directly from `dev\custom\characters\` at runtime**.
  - Instead, `CharacterPrefabLoader` loads **`.yargchar`** `ContentPackage` files (`JSON` metadata + compiled Unity `AssetBundle` containing `assets/_character.prefab`).
  - Inside Unity Editor, a VRM 1.0 humanoid avatar (typically authored in **VRoid Studio** or Blender + VRM Add-on) is imported as a `Vrm10Instance` prefab, configured with `VRMCharacter` (which drives `SpringBone` hair/jacket physics and `ExpressionKey` `Aa/Ih/Ou/Ee/Oh` + Rock Band `MiloLipsync` facial visemes) plus `InstrumentAttachPoint` sockets, and exported to `.yargchar`.
  - At runtime, `CharacterAssembler.Assemble()` automatically captures T-pose arm/hand calibration, swaps in YARG's genre `AnimatorController`, mounts the player's `.yarginst` guitar/bass/mic, auto-scales reach via `InstrumentReachSolver`, and builds the `CharacterRigController` IK graph.
- **Realistic AI Role for Tier 3 Characters:**
  - Do **not** use raw image-to-3D generators for characters (missing humanoid rig, finger bones required by `MountMicrophone` / `HandAxisCalibration`, skin weights, and VRM blendshapes).
  - Instead, use **VRoid Studio / VRM 1.0 base rock band archetypes** and use Gemini to generate **custom 2D clothing textures** (leather tour jackets, band-crest back patches, denim/flannel UV maps) before batch-exporting `.yargchar` bundles in Unity Editor.

#### Custom 3D Note/Fret Themes & `.yarground` 3D Venues
- **`ThemePreset.cs` (`dev\custom\themes\`):** Custom 3D note gem shapes require a compiled Unity `AssetBundle` containing `Assets/_Bundled.prefab` (`ThemeComponent`, `ThemeNote`, `ThemeFret`). Stick to JSON `ColorProfile` palettes in Tier 1 before authoring custom 3D gem bundles.
- **`.yarground` 3D Venues (`dev\venue\*.yarground`):** Full Unity scenes exported via `BackgroundExportWindow.cs` (`BundleBackgroundManager`, `LightManager` MIDI lighting cues, `CameraManager` cuts, `VenueCharacter` band slots, and stage drum kits). High authoring effort; complement with Tier 1 `1920×1080` 2D Stage Noir venue backdrops first.

---

## 4. Exact Asset Dimensions & Format Cheat Sheet

| Asset Family | Pipeline Tier | File Format & Dimensions | Runtime Disk / Repo Destination | Code Changes Needed to Equip from Shop? |
| :--- | :---: | :--- | :--- | :--- |
| **Fret Gem Palettes** | **Tier 1** | JSON Hex (`7` colors in `shop_catalog.json`) | `dev\custom\colors\*.json` | **None — 100% live today** |
| **2D Stage Venue Backdrops** | **Tier 1** | `.png` / `.jpg` (`1920×1080` `16:9`) or `.webm`/`.mp4` | `dev\venue\*.png` | **None to load in YARG** (~15 LOC to sell in Shop) |
| **Custom Textured Highways** | **Tier 1** | Seamless vertical `.png` (`768×1536` `1:2`, RGBA/RGB) | `dev\custom\highwayPresets\<Preset>\background.png` (& optional `side.png`) | **None via Settings UI today** (~20 LOC in `ShopModels` + `ShopCosmeticApplier` for 1-click Shop equip) |
| **Cloisonné Enamel Flex Badges** | **Tier 1** | `.png` (`1024×1024` master → `256×256` UI sprite, `#070B14` or alpha) | `StreamingAssets\shop_art\badges\*.png` | ~25 LOC (`BadgeIcon` sprite load in `GearShopMenu` & nameplate pills) |
| **Showroom Hero Gear & Venue Cards** | **Tier 1** | `.png` (`1152×864` `4:3` Showroom / `1280×720` `16:9` Venue Banner) | `StreamingAssets\shop_art\showroom\*.png` (or `dev\forged\<guid>.png` in M6) | ~25 LOC (`PreviewImage` `RawImage`/`Image` in `GearShopMenu._visualStageHost`) |
| **3D Guitars & Basses** | **Tier 2** | `.yarginst` (`ContentPackage` JSON + Unity AssetBundle) + `2048×2048` AI UV finish | `dev\custom\instruments\*.yarginst` | **Runtime loader & IK already live!** Needs Unity Editor `.yarginst` export + ~20 LOC in `ShopCosmeticApplier` calling `InstrumentRegistry.AssignToPlayer` |
| **3D Vocals Microphones** | **Tier 2** | `.yarginst` (`HandheldHand` `MountPoint`) | `dev\custom\instruments\*.yarginst` | Live **only** on characters with authored `VocalsMic` attach socket |
| **3D Drum Kits & Keys** | **Tier 3** | Currently baked inside `.yarground` venue scenes | `dev\venue\*.yarground` | Requires new runtime consumer in `CustomInstrumentResolver` & `CharacterAssembler` |
| **3D Band Characters** | **Tier 3** | `.yargchar` (VRM 1.0 humanoid prefab in Unity AssetBundle) | `dev\custom\characters\*.yargchar` | **Runtime loader & IK already live!** Requires VRoid/Blender VRM 1.0 rig + Unity Editor `.yargchar` export |

---

## 5. Recommended Simplest First Purchasable Pack (`Stage Noir & Custom Shop Pack 01`)

Once game-repo edits are authorized, the highest-impact, lowest-risk first shippable upgrade to `shop_catalog.json` + `GearShopMenu` is a **pure Tier 1 pack (~60–75 lines of total C# across `ShopModels.cs`, `ShopCosmeticApplier.cs`, and `GearShopMenu.cs`)** with zero AssetBundle build complexity:

1. **Wire Custom Highway PNG Textures into `ShopCosmeticApplier`:**
   - Ship **`Stage Noir Anodized Cyan Highway`** (`01-highway-stage-noir-cyan.png`, Era 2, `$1,250`) and **`Custom Shop Smoked Maple & Gold Highway`** (`02-highway-custom-shop-maple-gold.png`, Era 3 / Session Pro Prestige, `$3,200`) under `Assets\StreamingAssets\shop_art\highways\`.
   - When purchased/equipped, `ShopCosmeticApplier.EnsureHighwayPreset()` copies the PNG into `preset.GetExtraContentFolder()\background.png` with full-RGB `_Layer_2_Color` (`#FFFFFFFF`) and transparent `_Layer_4_Color` (`#00000000`), upgrading shop highways from recolored default filigree to true custom materials.
2. **Wire Enamel Badge Sprites & Showroom Hero Art into `GearShopMenu`:**
   - Add optional `PreviewImage` / `BadgeIcon` relative paths on `ShopItemDefinition`.
   - Ship **`Session Virtuoso Cloisonné Pin`** (`03-badge-session-virtuoso.png`, Era 2, `$1,100`) and render **`Obsidian Pulse Custom`** (`04-shop-guitar-obsidian-pulse.png`) inside `GearShopMenu`'s 65% Showroom Stage instead of the text-only `M6Hero` card.
3. **Optional Bonus in Same Tier 1 Pass — 4 Era Stage Noir Venue Backdrops (`1920×1080`):**
   - Generate 4 empty-stage Direction A concert backdrops (Era 1 Dive Bar, Era 2 Neon Indie Club, Era 3 Festival Truss Arena, Era 4 Obsidian Stadium) that unlock directly into `dev\venue\*.png` via `VenueLoader`.
4. **Follow-On R&D Spike (Tier 2 3D Guitar Proof-of-Concept):**
   - After Tier 1 is live in the Gear Shop, clone `DefaultGuitar.prefab` (`electric_guitar.fbx` with its pre-calibrated `GuitarInstrumentAnchors`) into an *"Obsidian Pulse Custom"* material variant using a Gemini-generated dark flamed-obsidian/cyan UV texture and export a single `.yarginst` package to prove 1-click 3D venue guitar equipping end-to-end.

---

## 6. Tier 2 3D Guitar `.yarginst` Spike — Proven End-to-End (`Obsidian Pulse Custom`)

Following approval of **Option C**, we built a **100% isolated Unity `6000.3.5f2` `.yarginst` build factory** inside `C:\Dev\YARG-Workspace\custom-content-lab\tier2-3d-guitar-spike\unity-yarginst-builder\` (zero files modified in `C:\Dev\YARG-RealGuitar`) and exported a real, binary-verified 3D custom guitar package powered by Gemini-generated PBR finish textures.

### Proven Artifacts (`custom-content-lab\tier2-3d-guitar-spike\`)
- **Live 3D Instrument Package:** `obsidian-pulse-custom.yarginst` (`8,646,502` bytes)
  - Container Magic: `YARGPKG\0` v1 (`flags=0`, `entries=2`)
  - Entry 0 (`JSON`, offset `52`, `292` bytes, CRC-32 `B8E74483` VALID): `{"format":1,"name":"Obsidian Pulse Custom","author":"FretShift Custom Shop","description":"...","role":"Guitar"}`
  - Entry 1 (`BUND`, offset `344`, `8,646,158` bytes, CRC-32 `AB773838` VALID, last entry for zero-copy `AssetBundle.LoadFromFile(path, 0, 344)`): Unity `6000.3.5f2` `UnityFS` AssetBundle containing `assets/_instrument.prefab`
- **4-Angle Stage Noir 3D Turntable (Reloaded Straight From `.yarginst`):** `render_01_obsidian_pulse_turntable.png`
- **Before Reference (Stock Red `DefaultGuitar.prefab`):** `inspect\render_00_default_guitar.png`
- **Gemini + Derived PBR Texture Set (`textures\`):**
  - `obsidian_body_albedo.png` (`2048×2048` Gemini bookmatched midnight-obsidian flamed maple) + `obsidian_body_pinstriped_albedo.png` (UV silhouette-baked `#00D3FF` Custom Shop contour binding) + `obsidian_body_normal.png` (`2048×2048` Sobel flame normal map)
  - `obsidian_pickguard_albedo.png` (`1024×1024` Gemini 2×2 diagonal twill carbon + cyan filament) + `obsidian_pickguard_normal.png` + `obsidian_pickguard_emission.png`
  - `obsidian_fretboard_albedo.png` (`512×2048` dark roasted ebony with cyan diamond fret inlays & double 12th-fret inlay) + `obsidian_fretboard_emission.png`

### Critical Engineering Discoveries Solved in the Spike
1. **Windows Export Works Without macOS Build Support:** Unity `6000.3.5f2` on this PC has `windowsstandalonesupport` only (not `OSXStandaloneSupport`), which causes YARG's stock `BackgroundHelper.Export()` to throw before building Windows bundles. Because `BackgroundHelper.LoadMetalShaders()` is a compile-time no-op on Windows (`#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX`), our isolated exporter builds clean Windows `.yarginst` packages in **~23 seconds**. *(Note: cross-platform macOS distribution simply requires installing Unity Hub's `MacOS Build Support (Mono)` module later.)*
2. **Stock `electric_guitar.fbx` UV Defects Fixed Automatically:** Inspection (`inspect\inspect_report.txt` & `inspect\uv_layout_electric_guitar.png`) revealed that `electric_guitar.fbx` has **8 submeshes** (`Wood light.002`, `Red.002`, `Wood Dark.002`, `White.002`, `Silver.002`, `Black.002`, `White_Glossy.002`, `Silver 2.002`) oriented face-up along **`+Y`**, and that **`White.002` (pickguard) and all hardware submeshes have zeroed `(0, 0)` UVs**. Our exporter clones the mesh into an owned `.asset`, projects clean planar `(X, Z)` UVs onto the body, pickguard, fretboard, and headstock, and bakes an exterior-flood-filled `#00D3FF` contour pinstripe tracing the exact double-cutaway horns with zero seams.
3. **100% Preserved `GuitarInstrumentAnchors` IK Calibration:** Round-trip verification reloaded `assets/_instrument.prefab` directly from `obsidian-pulse-custom.yarginst` via `AssetBundle.LoadFromFile(path, 0, 344)` and verified intact `Assembly-CSharp::YARG.Venue.Instruments.GuitarInstrumentAnchors` serialization (`Role=Guitar`, `MountKind=HandheldTorso`, `|MountPoint - Fret1| = 0.480 m`, `RefTorso=0.35 m`, `RefPalm=0.085 m`, and zero pink/error URP materials).

### Live In-Game Test Command (Ready Whenever Authorized)
To test `obsidian-pulse-custom.yarginst` live on a 3D venue guitarist (such as the installed `Outdoor Festival` 3D venue) in `YARG-RealGuitar-Custom`:
```powershell
New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\..\LocalLow\YARC\YARG\dev\custom\instruments" | Out-Null
Copy-Item "C:\Dev\YARG-Workspace\custom-content-lab\tier2-3d-guitar-spike\obsidian-pulse-custom.yarginst" `
  "$env:LOCALAPPDATA\..\LocalLow\YARC\YARG\dev\custom\instruments\obsidian-pulse-custom.yarginst" -Force
```
Then open YARG/FretShift → **Settings → Customization / Custom Instruments → Guitar → Obsidian Pulse Custom** (and select a 3D venue with characters such as **Outdoor Festival**).


---

## 7. Tier 2B Proof-of-Concept: True Custom-Geometry 3D Mesh `.yarginst` Pipeline (*FretShift Hydra Twin-Neck*)

To prove that FretShift's Gear Shop can go far beyond reskinning YARG's stock `electric_guitar.fbx` — without relying on warped/melted AI-blob meshes — we built and round-trip verified a **100% custom-geometry 3D instrument mesh** inside the isolated spike folder `C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\`.

### 7.1 Verified Deliverable: `fretshift-hydra-doubleneck.yarginst`
- **Instrument:** *FretShift Hydra Twin-Neck* (Custom 12-String Upper + 6-String Lower Double-Neck Electric Guitar)
- **Package Path:** `C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck\fretshift-hydra-doubleneck.yarginst`
- **Container Integrity:** `YARGPKG\0` v1 (`16,112,107` bytes), `JSON` (`offset=52`, `len=562`, CRC-32 `3F033DAC` VALID) + `BUND` (`offset=614`, `len=16,111,493`, `UnityFS`, last entry, CRC-32 `8B74F544` VALID), SHA-256 `1852f54f6f70e44c03ea636086a94ee87463decee9d8ecde3f89e8219c0b4095`.
- **Round-Trip Reload Check:** Reloaded directly via `AssetBundle.LoadFromFile(path, 0, 614)` in Unity `6000.3.5f2`, instantiated `assets/_instrument.prefab`, verified **10/10 URP/Lit materials** (zero pink/error shaders), and confirmed exact `GuitarInstrumentAnchors`:
  - `Role = Guitar`, `MountKind = HandheldTorso`
  - `|MountPoint - Fret1| = 0.480 m` (exact 1:1 match to `DefaultGuitar.prefab`)
  - `ReferenceTorsoHeight = 0.35 m`, `ReferencePalmLength = 0.085 m`, `UseLogarithmicFretSpacing = true`
- **Custom Geometry & Polycount Budget:**
  - **18,356 triangles** (`17,787` Unity verts, 10 named material slots) — cleanly inside the `8k–35k` game-ready real-time venue budget.
  - **World Bounds:** `min=(-0.174, -0.034, -0.742)`, `max=(+0.230, +0.049, +0.246)`, `size=(0.404, 0.083, 0.988) m` (vs. `DefaultGuitar` `size=(0.386, 0.039, 0.941) m`).
  - **Mesh Features:** Watertight asymmetric triple-horn sculpted body with continuous 3D electric-cyan edge binding (`Mat_BindingCyan`), two parallel sculpted C-profile necks (`X_lower = -0.045 m` playable 6-string, `X_upper = +0.105 m` upper 12-string), two radiused fretboards (`44` crowned 3D nickel-silver fretwires + exact fret-aligned emissive cyan split-diamond & forge-gold crown inlays), two 11°-angled arrowhead headstocks with `18` individual 3D gold tuning machines (`6+6` upper + `3+3` lower), `18` tensioned cylindrical strings (`12` paired octave courses + `6` singles), `4` dual-coil humbuckers with `48` pole pieces, `2` Tune-O-Matic bridges + stopbar tailpieces, `3` beveled twill-carbon pickguards, `2` toggle switches (including centerpiece 3-way neck selector), `4` knurled 24K gold speed knobs, jack plate, and dual strap buttons.
- **Visual & IK Proof Renders (rendered directly from reloaded `.yarginst`):**
  - 4-Angle URP Turntable (`1920×1080`): `tier2b-custom-mesh-doubleneck\render_doubleneck_turntable.png`
  - Side-by-Side `DefaultGuitar` vs. `Hydra` 1:1 IK Anchor Overlay (`1920×1080`): `tier2b-custom-mesh-doubleneck\render_doubleneck_anchor_check.png`
  - Gear Shop 16:9 Showroom Hero (`1600×900`, text-free): `tier2b-custom-mesh-doubleneck\hero_fretshift_hydra_doubleneck.png`

### 7.2 Reusable Custom-Mesh `.yarginst` Architecture & Authoring Contract
Our validated 3-stage pipeline completely decouples **parametric CAD geometry** from **AI-generated PBR art**, producing razor-sharp, zero-warp 3D instruments in under 20 seconds per warm rebuild:

1. **Stage A — Parametric Python Mesh Generator (`build_hydra_doubleneck_mesh.py`):**
   - Authors watertight multi-material `.obj` + `.mtl` geometry directly in `DefaultGuitar.prefab`'s exact **world-space coordinate contract**:
     - **`+Y`** = Front face (audience-facing); body thickness `Y ∈ [-0.020, +0.020] m`.
     - **`-Y`** = Back surface resting on character torso (`MountPoint` at `(-0.002, -0.008, -0.016)`).
     - **`-Z`** = Neck / Headstock axis (pointing to guitarist's left).
     - **`+Z`** = Bridge / Tail axis (pointing to guitarist's right hip).
     - **`+X`** = Upper / Bass side (toward guitarist's chin; upper horns and secondary necks expand into `+X`).
     - **`-X`** = Lower / Treble side (toward floor; lower treble cutaway, controls, and left-hand wrist clearance sit on `-X`).
   - **IK Playable Neck Formula:** Aligning the primary playable neck to `X = -0.045 m`, `Z_nut = -0.514 m`, `scale_length = 0.476 m` with `Z(n) = Z_nut + 0.476 * (1 - 2^(-n/12))` lands Fret 1 at `-0.4873 m` and Fret 20 at `-0.1879 m` — matching YARG's `Fret1`/`Fret20` knuckle lines (`Fret + 0.085 * forward`) within `< 2 mm` and centering `StrumTarget` right-hand pick travel cleanly between neck & bridge pickups.
   - **OBJ Handedness Rule:** Unity's `ModelImporter` mirrors `X -> -X` on Wavefront OBJ import; negating `X` and reversing face winding `(a, c, b)` during `.obj` export guarantees exact 1:1 coordinate & outward-normal preservation inside Unity.
2. **Stage B — Gemini 2K PBR Surface Generation + Procedural Fretboard/Normal Maps:**
   - Gemini `image-generator` produces flat, evenly lit 2K woodgrain, lacquer, metallic flake, or carbon-weave albedo sheets (zero 3D distortion!).
   - Python derives Sobel tangent-space normal maps (`*_normal.png`) and exact UV-synchronized emissive fretboard inlay maps aligned mathematically to the 22 logarithmic fret positions.
3. **Stage C — Headless Unity `6000.3.5f2` Factory (`HydraDoubleNeckBuilder.cs`):**
   - Imports `.obj` + 2K textures, binds URP/Lit materials by `usemtl` slot name, clones `DefaultGuitar.prefab`'s exact world-space `GuitarInstrumentAnchors` into an `Identity`-rooted `Assets/_Instrument.prefab`, compiles `StandaloneWindows64` ChunkBasedCompression AssetBundle, packs `YARGPKG\0` v1 with IEEE CRC-32, round-trip reloads via `AssetBundle.LoadFromFile`, asserts IK & shader invariants, and renders studio proof shots (~17 seconds warm!).

### 7.3 Spinning Up Future Exotic Custom Meshes (Estimated Effort)
Because Stages B and C are now 100% automated and reusable, authoring brand-new exotic silhouettes requires only swapping the 2D body/headstock spline profiles and hardware coordinates in Stage A:

| Future Custom Silhouette | Geometry Delta vs. Hydra Generator | Playable IK Neck Reuse | Est. Authoring Time |
| :--- | :--- | :--- | :--- |
| **Flying V / Modern V** | Replace `ctrl` body spline with symmetric/offset V-wing + V-headstock, move tail strap pin to upper V-wing | Identical `X = -0.045 m` playable neck | ~5–10 min |
| **Explorer / Star / Warlock** | Angular beveled body spline + 6-inline hockey-stick/reversed headstock + lightning inlays | Identical `X = -0.045 m` playable neck | ~5–10 min |
| **Semi-Hollow / F-Hole Archtop** | Higher carved top dome (`+10 mm`), recessed dark interior F-hole cutouts, trapeze tailpiece, jazz pickguard | Identical `X = -0.045 m` playable neck | ~15–20 min |
| **Sci-Fi / Headless Ergonomic / Holographic** | Compact headless bridge-tuner assembly, floating glowing cyan/gold skeletal frame cutouts, LED-lit acrylic body | Identical `X = -0.045 m` playable neck | ~15–20 min |
| **Keytar / Synth-Guitar Hybrid** | Replace lower body front with 25–37 beveled black/white piano keys + pitch/mod ribbon on upper horn (`Role=Guitar` or `Keys`) | Same torso mount & left-hand grip | ~25–30 min |
| **Double-Neck Bass + 6-String** | Extend upper neck scale (`4` thick bass strings + `2+2` oversized clover tuners) while keeping lower 6-string IK identical | Identical `X = -0.045 m` playable neck | ~10 min |
