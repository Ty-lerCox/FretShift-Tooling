# FretShift — Production Brand Kit (`V2-D` Locked)

- **Brand Name:** **FretShift** (`fretshift.com`)
- **Locked Lineage Subtitle:** **`A YARG FORK`**
- **Locked Logo Mark:** **V2-D — Geometric Highway-`F`** (3 parallel vertical highway/string bars with a 45° diagonal bottom cut + ascending `#00D3FF` cyan key-shift top step)
- **Locked Full-Game AI Art Style:** **Direction A — *Stage Noir & Anodized Precision*** (see [ART_DIRECTION.md](ART_DIRECTION.md))
- **GitHub Repository:** `https://github.com/Ty-lerCox/FretShift` *(renamed from `Ty-lerCox/YARG`; `Ty-lerCox/YARG.Core` kept intact as submodule with updated FretShift metadata)*

---

## 1. Brand Palette & Typography Tokens

```css
:root {
  /* Stage Obsidian Surfaces (Synced 1:1 with Stitch DESIGN.md) */
  --fs-bg-void:     #070B14;
  --fs-bg-base:     #0B101B;
  --fs-bg-pane:     #101726;
  --fs-bg-surface:  #161E2E;
  --fs-bg-elevated: #1D273B;

  /* Core Brand & Semantic Accents */
  --fs-white:       #F8FAFC; /* FRET / Primary ink */
  --fs-cyan:        #00D3FF; /* SHIFT / Arena Tour / Primary CTA */
  --fs-gold:        #FACC15; /* Headliners / Prestige / AI Forge Tokens */
  --fs-emerald:     #22C55E; /* Session Pro Real Guitar / Installed / Cash */
  --fs-amber:       #F97316; /* Tube-Amp Era 1 / Key Shift / Capo */
  --fs-crimson:     #EF4444; /* Wager Risk / Missing */
  --fs-slate:       #94A3B8; /* "A YARG FORK" subtitle & secondary metadata */
}
```

- **Display / Wordmark:** `Barlow Condensed` (ExtraBold `800`, uppercase, `+0.03em` tracking)
- **Subtitle & UI Body:** `Inter` (`600` SemiBold uppercase at `+0.32em` tracking for `A YARG FORK`; `400–700` for UI)
- **Telemetry / Key Shift / Provenance:** `JetBrains Mono` (`500–700`, `tabular-nums`)

---

## 2. Production Asset Inventory (`C:\Dev\YARG-Workspace\branding\final\`)

### A. True-Vector SVG Masters (`final\svg\`)
| File | Description |
| :--- | :--- |
| `svg\fretshift-mark.svg` | Pure geometric Highway-`F` emblem (`#F8FAFC` + `#00D3FF`, zero font dependencies). |
| `svg\fretshift-mark-white.svg` | Pure monochrome `#FFFFFF` mask silhouette. |
| `svg\fretshift-app-icon.svg` | Rounded `#101726` obsidian tile (`#243047` hairline border) + centered Highway-`F` mark. |
| `svg\fretshift-logo-horizontal.svg` | Primary `1024×512` horizontal lockup (`FRETSHIFT` + `A YARG FORK`, transparent alpha). |
| `svg\fretshift-logo-horizontal-white.svg` | Monochrome `#FFFFFF` horizontal lockup mask. |
| `svg\fretshift-logo-compact.svg` | Compact `920×240` header lockup without subtitle (for tight navbars `< 320px`). |

### B. Game-Ready & Windows Exports (`final\exports\` — Ready for Future Swap)
| File | Dimensions | Future Unity / Windows Target |
| :--- | :--- | :--- |
| `exports\Logo.png` | `1024×512` (alpha) | `Assets\Art\UI\Logo.png` |
| `exports\Logo_White.png` | `1024×512` (alpha) | `Assets\Art\UI\Logo_White.png` |
| `exports\FretShift_Logo_Compact.png` | `920×240` (alpha) | Compact Stitch / Unity topbars & overlays |
| `exports\Icon_Stable.png` | `512×512` (alpha) | `Assets\Art\UI\Icon_Stable.png` |
| `exports\FretShift_Colorless.png` | `512×512` (alpha) | `Assets\Art\UI\YARG_Colorless.png` |
| `exports\FretShift.ico` | Multi-res `256/128/64/48/32/16` | Windows `.exe` / desktop shortcut icon |
| `exports\Splash_Logo.png` | `1920×1080` | `Assets\Art\UI\Splash_Logo.png` (Stage Noir hero + crisp vector logo) |
| `exports\LoadingBackground.png` | `1920×1080` | `Assets\Art\Menu\Backgrounds\LoadingBackground.png` |
| `exports\StageBackdrop_Hero_1920x1080.png` | `1920×1080` | Text-free Stage Noir hero art for dynamic UI layers |
| `exports\icon-scale-test.png` | `920×620` | Visual legibility proof (`256px` → `16px` on dark & light taskbars) |

### C. GitHub & `fretshift.com` Web Kit (`final\web\`)
| File | Dimensions | Purpose |
| :--- | :--- | :--- |
| `web\github-social-preview.png` | `1280×640` | GitHub Repo Social Preview (*Settings → General → Social preview → Edit*) |
| `web\README-header.png` | `1280×360` | Top banner for `Ty-lerCox/FretShift` `README.md` |
| `web\README_DRAFT.md` | Markdown | Ready-to-drop FretShift `README.md` draft (isolated from game repo for now) |
| `web\og-image.png` | `1200×630` | `og:image` / Twitter card for `fretshift.com` |
| `web\favicon.ico` | `48/32/16` | Browser tab icon for `fretshift.com` |
| `web\favicon-32x32.png` / `192x192` / `512x512` | Square PNGs | Web app manifest icons |
| `web\apple-touch-icon.png` | `180×180` | iOS / Safari bookmark icon |

---

## 3. Outside-the-Game Checklist

- [x] Lock **V2-D** Geometric Highway-`F` logo & **Direction A (*Stage Noir & Anodized Precision*)** art style
- [x] Generate true-vector SVGs, transparent PNGs, multi-size `.ico`, Stage Noir Splash/Loading plates, and Web/GitHub assets
- [x] Rename GitHub repository `Ty-lerCox/YARG` → **`Ty-lerCox/FretShift`** (`https://github.com/Ty-lerCox/FretShift`)
- [x] Set homepage (`https://fretshift.com`), description, and topics on `Ty-lerCox/FretShift` & `Ty-lerCox/YARG.Core`
- [x] Point local `origin` remote in `C:\Dev\YARG-RealGuitar` to `https://github.com/Ty-lerCox/FretShift.git`
- [ ] *(Optional 5-second manual step in browser)* Upload `final\web\github-social-preview.png` at `https://github.com/Ty-lerCox/FretShift/settings` → **Social preview** *(GitHub API does not expose repo social-preview uploads)*
- [ ] *(Deferred until authorized)* Swap game textures in `C:\Dev\YARG-RealGuitar\Assets\Art\UI\`, update Stitch Project `10730473644366509350`, and apply safe display-name rebranding while pinning `accounts.db` save-path compatibility.
