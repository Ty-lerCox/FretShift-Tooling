# FretShift Distribution & `fretshift.com` Readiness Plan

- **Current Public Release:** [`Ty-lerCox/FretShift` `0.2.0`](https://github.com/Ty-lerCox/FretShift/releases/tag/0.2.0) (`FretShift-0.2.0-win-x64.zip` + `SHA256SUMS.txt`)
- **Brand Assets Ready on Disk:** `C:\Dev\YARG-Workspace\branding\final\` (`FretShift.ico` V2-D mark, vector SVGs, favicons, OpenGraph `og-image.png`, and `Images/FretShift/*.webp` in-game Stage Noir screenshots)
- **Target Domain:** `fretshift.com`

---

## 1. Lightweight Static Landing Page (`fretshift.com`)

A zero-backend static site (single `index.html` + `styles.css` + ~40 lines of vanilla JS, zero framework build bloat) gives players an immediate download destination while staying free to host and trivial to maintain.

### Page Structure & Live GitHub Release Wiring
1. **Hero Section (Stage Noir `#070B14` surface, `#00D3FF` cyan / `#FACC15` gold accents):**
   - FretShift V2-D horizontal vector wordmark (`fretshift-logo-horizontal-white.svg`) and concise tagline: *10-Foot Controller-First Rhythm Game Fork with Real Guitar, Runtime Key Shift, Library Band Tours & 3D Gear Shop*.
   - **Auto-Updating Primary Download CTA:**
     - Queries `https://api.github.com/repos/Ty-lerCox/FretShift/releases/latest` on load (`sessionStorage`-cached for 10 minutes to avoid GitHub's 60 req/hr unauthenticated rate limit).
     - Resolves the primary `.exe` installer (in `0.3.0+`) or `*-win-x64.zip` asset URL, version tag (e.g., `v0.2.0`), asset file size, and SHA-256 link automatically.
     - **Hard Fallback:** Default `href="https://github.com/Ty-lerCox/FretShift/releases/latest"` baked directly into static HTML so the button works immediately with JavaScript disabled or if the API is rate-limited.
2. **4-Card Feature Grid + Live Screenshot Carousel:**
   - **Native Runtime Key Shift (`-6` to `+6` st):** Real-time stem pitch shift (drums unshifted), shifted vocal scoring, and Real Guitar Smart Capo subtraction directly in the Pre-Song Lobby.
   - **22-Fret Real Guitar & 5-Tier Arrangements:** Rocksmith-cable / audio-interface pitch detection, string-color highway, and instant `.rglinks` sidecar startup caching.
   - **Searchable Band Tours & Co-Op Split Career:** 14 curated RB/GH/genre tours plus instant auto-generated Artist, Genre, and Decade tours synthesized from the player's local song library.
   - **Tour-Gated 3D Gear Shop:** Live venue-mounted `.yarginst` custom 3D guitars, custom textured highways, and cloisonne enamel nameplate badges earned purely through gameplay currency.
   - Reuses existing WebP captures (`Screen_MainMenuHub.webp`, `Screen_BandTourHub.webp`, `Screen_WagerCircuit.webp`) plus `og-image.png` and `favicon.ico` from `branding/final/web/`.
3. **Clear Open-Source Attribution & Save-Safety Callout:**
   - Prominent footer crediting upstream [**YARG (`YARC-Official/YARG`)**](https://github.com/YARC-Official/YARG) and [**YARG Real Guitar (`extralifemike/YARG`)**](https://github.com/extralifemike/YARG), linking directly to `Ty-lerCox/FretShift` and `Ty-lerCox/YARG.Core` source repositories under YARG's open-source license terms.
   - Explicit player callout noting that FretShift stores data in its isolated save directory and **never** overwrites official YARG / YARC Launcher `release` saves or scores.

### Free Hosting Options (Recommended: Cloudflare Pages)
- **Option A - Cloudflare Pages (Recommended):** Connect a tiny public `Ty-lerCox/fretshift-site` repo (or `/docs` folder), bind `fretshift.com` + `www.fretshift.com` via automatic SSL/DNS, global CDN caching, and zero bandwidth charges.
- **Option B - GitHub Pages:** Enable Pages on `Ty-lerCox/FretShift` (`docs/` folder or `gh-pages` branch) with a `CNAME` file containing `fretshift.com` and four GitHub apex `A` records + `AAAA` records.

---

## 2. Windows Installer, Auto-Updater & V2-D `.exe` Icon Pipeline (`0.3.0+`)

In `0.2.0`, players download `FretShift-0.2.0-win-x64.zip` (~183 MB) and extract manually (`YARG.exe` inside). For `0.3.0+`, we should ship both the portable `.zip` and a 1-click user-space installer/updater.

### Step 2A: Custom V2-D `.exe` Icon & Save-Path Compatibility Guardrail
- **Embed `FretShift.ico` into the Windows executable:**
  1. Copy `C:\Dev\YARG-Workspace\branding\final\exports\FretShift.ico` (`16/32/48/64/128/256` multi-res V2-D icon) into `Assets/Art/Branding/` and configure `PlayerSettings.SetIcons` in `CommandLineBuild.cs` during batch builds.
  2. Run `rcedit-x64.exe "<BuildOut>\FretShift.exe" --set-icon FretShift.ico --set-file-version <ver> --set-product-version <ver>` as a deterministic post-build step in our release packaging script so Windows Explorer, Taskbar, and shortcuts always show the V2-D icon cleanly.
- **Critical Save-Data Compatibility Rule (`PersistentDataPath`):**
  - Unity derives `Application.persistentDataPath` on Windows from `CompanyName\ProductName` (`%USERPROFILE%\AppData\LocalLow\YARC\YARG`), and `YARG_DEV_BUILD` scopes FretShift data to `%USERPROFILE%\AppData\LocalLow\YARC\YARG\dev` (`accounts.db`, `settings.json`, `song_transpose.json`).
  - When renaming the output binary from `YARG.exe` to `FretShift.exe` in `CommandLineBuild.cs` (`locationPathName = ".../FretShift.exe"`), either keep `PlayerSettings.companyName = "YARC"` / `productName = "YARG"` with `YARG_DEV_BUILD` **or** pin `PathHelper.PersistentDataPath` explicitly so `0.1.0` and `0.2.0` players retain 100% of their accounts, bands, tour progress, and settings on upgrade (while official YARG `release` remains completely untouched).

### Step 2B: Packaging Choice for `0.3.0+` (Velopack vs. Inno Setup)

| Option | Player Experience | Delta Updates | Effort | Recommendation |
| :--- | :--- | :--- | :--- | :--- |
| **Velopack (`vpk`)** | 1-click per-user install to `%LOCALAPPDATA%\FretShift` (no UAC admin prompt), Start Menu + Desktop shortcut, silent background delta updates directly from GitHub Releases (`GithubSource`). | **Yes** (~10-25 MB binary diffs instead of 183 MB full zips) | Low (~35 LOC C# check on Main Menu + 1 `vpk pack` CLI command) | **Primary target for `0.3.0`** |
| **Inno Setup (`iscc`)** | Traditional `FretShift-Setup-0.3.0.exe` wizard (`PrivilegesRequired=lowest`), clean uninstaller, optional `.yarginst` file association. | No (full ~180 MB download per release) | Very Low (~50-line `.iss` script) | Good fallback if zero C# updater code is desired |

- **Recommended `0.3.0` Release Artifacts on GitHub Releases:**
  1. `FretShift-win-Setup.exe` + `RELEASES` + `FretShift-<ver>-full.nupkg` / `-delta.nupkg` (generated in one command via `vpk pack -u FretShift -v <ver> -p <StagingDir> -e FretShift.exe --icon FretShift.ico`).
  2. `FretShift-<ver>-win-x64.zip` + `SHA256SUMS.txt` (retained for portable / couch-PC / Steam non-Steam-game setups).
- **Code Signing Note:** Unsigned Windows installers trigger SmartScreen warnings on first download. Until an Authenticode certificate (e.g., Azure Trusted Signing at ~$10/mo for individual developers, or SignPath OSS) is configured, document the standard 2-click *"More info -> Run anyway"* note and SHA-256 checksum right beneath the `fretshift.com` download button.

---

## 3. macOS & Linux Cross-Platform Prerequisites (`6000.3.5f2`)

Inspection of `C:\Dev\UnityEditors\6000.3.5f2\6000.3.5f2\Editor\Data\PlaybackEngines\` confirms only `windowsstandalonesupport` is currently installed on this workstation. Before shipping macOS or Linux builds (or cross-platform `.yarginst` 3D guitars), install two Unity modules and account for native audio libraries:

1. **Required Unity `6000.3.5f2` Modules (via Unity Hub -> Installs -> `6000.3.5f2` -> Add Modules):**
   - **`Mac Build Support (Mono)` (`MacStandaloneSupport`):**
     - Required not only for `StandaloneOSX` game builds, **but also for cross-platform `.yarginst` and `.yargchar` custom 3D content bundles!**
     - YARG's `BackgroundHelper` and our `TourPackBuilder` / `HydraDoubleNeckBuilder` export a companion `_metal.bytes` shader sub-bundle (`BuildTarget.StandaloneOSX`) inside every `.yarginst` package so URP Lit shaders render properly on Apple Silicon / macOS Metal instead of falling back to pink missing shaders. Once `Mac Build Support (Mono)` is installed, re-running `TourPackBuilder` and `HydraDoubleNeckBuilder` embeds `_metal.bytes` automatically.
   - **`Linux Build Support (Mono)` (`LinuxStandaloneSupport`):**
     - Required for `StandaloneLinux64` (SteamOS / Steam Deck / desktop Linux) builds.
2. **Native DSP & Audio Plugins (`yarg_audio` + BASS):**
   - Our runtime stem pitch-shifter / Smart Capo DSP (`Native/YargAudio` + `libbass` / `libbass_fx` / `libbassmix`) currently ships prebuilt Windows x64 `.dll` binaries.
   - Cross-platform builds require compiling `Native/YargAudio` (`CMakeLists.txt`) into `libyarg_audio.dylib` (universal `arm64` + `x86_64` on macOS runner) and `libyarg_audio.so` (`x86_64` Linux via GitHub Actions `ubuntu-22.04` + `macos-14` matrix, mirroring upstream YARG's `scripts/NativeBuild`), plus executing `chmod +x` and ad-hoc signing (`codesign --force --deep --sign -`) inside `.app` bundles on macOS.
