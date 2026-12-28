# Ultimate Guitar Zero-Prompt Official Tab PDF Capture Pipeline

[`stitch_ug_tab_pdf.py`](./stitch_ug_tab_pdf.py) converts overlapping full-viewport screenshots of Ultimate Guitar's virtualized `#xtz_canvas` player into crisp, lossless, multi-page US Letter PDFs — with **zero OS Print dialogs**, **zero sliced staves or lyrics**, and **automated pixel-row overlap & duplicate-track verification**.

> [!IMPORTANT]
> **Copyright & Security Policy**
> - **NEVER commit `.pdf` tablature exports or browser cookies/sessions to Git.** `.gitignore` and `scripts/sync-backup.ps1` strictly block all `*.pdf` files.
> - **NEVER bypass logins, paywalls, or CAPTCHAs.** Capture runs strictly inside an already user-authenticated Ultimate Guitar Pro session (`https://www.ultimate-guitar.com/user/mytabs`).

---

## 1. Why Canvas Scroll-Stitch Beats Browser Print-to-PDF

1. **No Blocking OS Print Dialogs:** Standard `window.print()` opens a native OS modal dialog and often clips virtualized WebGL/2D canvas tiles that haven't scrolled into view.
2. **Exact `Transpose: 0` Header Provenance:** Stamps clean vector headers on Page 1 (`Title — Artist`, `Official Tab: <Track> | Transpose: 0 (Original Pitch)`, `Tuning · Key · Capo`, and source URL) plus numbered footers (`Page X of N`).
3. **Pure-White Inter-System Splicing & Pagination:** Both frame-to-frame stitching and US Letter page breaks cut **exclusively** through pure-white horizontal bands (`row_min >= 246..247`) between notation systems — never slicing a TAB number, stem, chord diagram, or vocal lyric syllable.

---

## 2. Step-by-Step Zero-Prompt Capture Workflow

### Step 1 — Pre-Capture UI Hygiene (Critical!)
On each Official Tab URL (`https://tabs.ultimate-guitar.com/tab/<artist>/<song>-official-<id>`):
1. **Verify `Transpose: 0` (`Original Pitch`):**
   - Ultimate Guitar persists per-song transpose offsets (`Tr. -4`, `Tr. -6`) across sessions!
   - Inspect the transpose indicator in the bottom/top player bar; if non-zero, reset it to **`0`** before capturing a single frame.
2. **Collapse the Left `Instruments` Sidebar & Dismiss Floating Banners:**
   - Collapse the left panel so `#xtz_canvas` expands to maximum crisp width (`~1107 CSS px` inside a `1463 × 1306` viewport).
3. **Select Target Track Explicitly via the Bottom `Parts` Bar:**
   - Capture two distinct tracks per song whenever available:
     1. **Primary Guitar Track** (`Lead Guitar`, `Rhythm Guitar`, or `Acoustic Guitar`; or explicit `Piano` / `Bass Guitar` on guitarless arrangements).
     2. **Vocal Melody Track** (`Vocal` / `Vocal Melody`).
   - Confirm the active track name and tuning/capo line (`Tuning: ... | Key: ... | Capo: ...`) update in the DOM before capturing Frame 0.

### Step 2 — Scroll-Capture Frame Geometry
For each track, scroll from `scrollY = 0` down in `~600 CSS px` steps until `scoreY + scoreHeight <= viewport.height - 52`:
- Record for every PNG frame:
  - `path`: absolute path to the full-viewport PNG screenshot
  - `scoreY`: `div.nrYAr.getBoundingClientRect().y` (CSS px)
  - `scoreHeight`: `div.nrYAr.getBoundingClientRect().height` (CSS px)
  - `clip`: unobstructed `#xtz_canvas` sheet bounding box `{ "x", "y", "width", "height" }`
- **Automatic Chrome Cropping (`crop_notation_strip`):**
  - **Frame 0 (`is_first=True`):** Starts cleanly at `clip.y + 2` (below UG's HTML Tuning row so half-clipped HTML text never bleeds into the top of Page 1).
  - **Frames 1..N (`is_first=False`):** Starts at `max(116.0, clip.y) * sy + 4px` to clear UG's sticky top toolbar shadow.
  - **Bottom Boundary:** Stops at `min(vp_h - 52.0, scoreY + scoreHeight - 4.0) * sy - 4px` to clear UG's fixed `48px` bottom `Parts` bar and end cleanly at the final barline.

### Step 3 — Run `stitch_ug_tab_pdf.py`

Python dependencies (available in system Python or OCTAVE's Python with `pillow` + `reportlab` + `numpy`):

```powershell
# Single-song manifest mode (see examples/spec-template.json)
python "C:\Dev\FretShift-Private-Backup\ug-tab-pipeline\stitch_ug_tab_pdf.py" `
  --spec "C:\path\to\song_spec.json"

# Multi-song batch array mode (writes directly into C:\Dev\YARG-Workspace\tabs\<Artist - Title>\)
python "C:\Dev\FretShift-Private-Backup\ug-tab-pipeline\stitch_ug_tab_pdf.py" `
  --batch "C:\path\to\batch.json" `
  --out-root "C:\Dev\YARG-Workspace\tabs"
```

### Step 4 — Automated Quality Gates
Verify all three checks on every generated PDF pair:
1. **Seam Overlap MAE (`MAE <= 12.0 / 255`, typically `0.00–1.50`):**
   - `stitch_frames()` prints `Seam i->j: expected_ov=...px, matched_ov=...px, MAE=.../255`. Any `[WARN HIGH MAE]` indicates an animated cursor, toast popup, or mid-scroll render that should be re-captured.
2. **Duplicate-Track Guard (`dup_mae >= 5.0`):**
   - Automatically compares Track 0 (Guitar) vs. Track 1 (Vocal Melody); prints `[ERROR: DUPLICATE TRACK CAPTURED!]` if the track switch click didn't register before capturing Track 1.
3. **PDF Integrity & Bar-1-to-Final-Barline Check (`pypdf`):**
   - Verify non-zero file size, expected page count (`2–6` pages typical), US Letter dimensions (`612 × 792 pt`), unclipped Bar 1 clef/time signature on Page 1, and final double barline on the last page.

---

## 3. Canonical Naming & Vault Directory Layout

All captured Official Tab PDFs live locally (outside Git) under `C:\Dev\YARG-Workspace\tabs\<Artist - Song>\` (validated across **35 songs / 70 PDFs / 229 pages**):

```text
C:\Dev\YARG-Workspace\tabs\
├── Bright Eyes - First Day Of My Life\
│   ├── Bright Eyes - First Day Of My Life - Guitar Tab.pdf
│   └── Bright Eyes - First Day Of My Life - Vocal Melody.pdf
├── Coldplay - The Scientist\
│   ├── Coldplay - The Scientist - Piano Tab.pdf          # Explicit instrument when no 6-string guitar exists
│   └── Coldplay - The Scientist - Vocal Melody.pdf
├── Gnarls Barkley - Crazy\
│   ├── Gnarls Barkley - Crazy - Bass Guitar Tab.pdf      # Explicit Bass Guitar label (never misnamed Guitar Tab)
│   └── Gnarls Barkley - Crazy - Vocal Melody.pdf
└── Ed Sheeran - Perfect\
    ├── Ed Sheeran - Perfect - Guitar Tab.pdf             # Standardized for 6-string Lead/Rhythm/Acoustic Guitar
    └── Ed Sheeran - Perfect - Vocal Melody.pdf
```

### Naming Rules Enforced by `stitch_ug_tab_pdf.py` (`--batch` mode)
- **6-String Guitar (`Lead Guitar`, `Rhythm Guitar`, `Acoustic Guitar`, `Clean Guitar`):** `<Artist - Title> - Guitar Tab.pdf` (with exact sub-track label preserved inside Page 1's header: `Official Tab: Rhythm Guitar | Transpose: 0`).
- **Non-Guitar Primary Arrangements:** `<Artist - Title> - Piano Tab.pdf`, `<Artist - Title> - Piano RH Tab.pdf`, `<Artist - Title> - Bass Guitar Tab.pdf`.
- **Vocal Melody:** `<Artist - Title> - Vocal Melody.pdf`.
