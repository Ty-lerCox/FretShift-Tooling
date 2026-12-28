"""Zero-prompt Ultimate Guitar Official Tab canvas frame stitcher & PDF paginator.

Takes overlapping full-viewport PNG captures of UG's virtualized `#xtz_canvas`,
crops out all browser/UG chrome using viewport/clip coordinates, matches exact
pixel-row overlaps (splicing only on pure-white inter-system gaps), and outputs
a clean, lossless multi-page US Letter PDF with song/track/tuning metadata.
"""

from __future__ import annotations

import argparse
import io
import json
import pathlib
from typing import Any

import numpy as np
from PIL import Image
from reportlab.lib.pagesizes import letter
from reportlab.lib.units import inch
from reportlab.lib.utils import ImageReader
from reportlab.pdfgen import canvas as pdf_canvas


def crop_notation_strip(
    img: Image.Image,
    vp_w: float,
    vp_h: float,
    clip: dict[str, float],
    score_y: float,
    score_h: float,
    is_first: bool,
    extra_top_px: int = 4,
    extra_bot_px: int = 4,
) -> tuple[np.ndarray, int, int]:
    """Crop the unobstructed white notation sheet from a full-viewport screenshot."""
    w, h = img.size
    sx = w / vp_w
    sy = h / vp_h

    x0 = int(round(clip["x"] * sx)) + 2
    x1 = int(round((clip["x"] + clip["width"]) * sx)) - 2

    if is_first:
        # Start cleanly at canvas top (below UG's HTML Tuning line so no clipped text peeks in)
        y0 = max(0, int(round(clip["y"] * sy)) + 2)
    else:
        # Clear sticky player toolbar shadow cleanly
        y0 = int(round(max(116.0, clip["y"]) * sy)) + extra_top_px

    # Clear bottom Parts bar (approx 48px CSS) AND stop cleanly at end of div.nrYAr
    css_bot = min(vp_h - 52.0, score_y + score_h - 4.0)
    y1 = min(h, int(round(css_bot * sy)) - extra_bot_px)

    arr = np.asarray(img.convert("RGB"))
    cropped = arr[y0:y1, x0:x1, :]
    return cropped, y0, y1


def trim_outer_nonwhite_borders(strip: np.ndarray) -> np.ndarray:
    """Trim any 1-3px dark/gray border along the left/right edges of the white sheet."""
    gray = strip.mean(axis=2)
    col_mean = gray.mean(axis=0)
    left = 0
    while left < 20 and col_mean[left] < 245:
        left += 1
    right = strip.shape[1]
    while right > strip.shape[1] - 20 and col_mean[right - 1] < 245:
        right -= 1
    return strip[:, left:right, :]


def find_best_overlap(
    prev_strip: np.ndarray,
    next_strip: np.ndarray,
    expected_overlap: int,
    search_radius: int = 45,
) -> tuple[int, float]:
    """Find the exact pixel-row overlap minimizing MAE between bottom of prev and top of next."""
    g_prev = prev_strip.mean(axis=2)
    g_next = next_strip.mean(axis=2)
    max_ov = max(20, min(g_prev.shape[0], g_next.shape[0]) - 6)
    lo = max(20, min(max_ov, expected_overlap - search_radius))
    hi = min(max_ov, max(lo, expected_overlap + search_radius))

    best_ov = lo
    best_mae = 1e9
    for ov in range(lo, hi + 1):
        diff = np.abs(g_prev[-ov:, :] - g_next[:ov, :])
        mae = float(diff.mean())
        if mae < best_mae:
            best_mae = mae
            best_ov = ov
    return best_ov, best_mae


def find_white_gaps(strip: np.ndarray, white_thresh: int = 247, min_gap_px: int = 6) -> list[tuple[int, int]]:
    """Return list of (start_y, end_y) pure-white horizontal bands between tab systems."""
    # Use 1st percentile across row so a single isolated stray pixel doesn't hide a gap,
    # while any barline/text/staff line immediately drops row_low well below 247.
    gray = strip.mean(axis=2)
    row_min = gray.min(axis=1)
    is_white = row_min >= white_thresh

    gaps: list[tuple[int, int]] = []
    in_gap = False
    start = 0
    for y, flag in enumerate(is_white):
        if flag and not in_gap:
            in_gap = True
            start = y
        elif not flag and in_gap:
            in_gap = False
            if y - start >= min_gap_px:
                gaps.append((start, y))
    if in_gap and len(is_white) - start >= min_gap_px:
        gaps.append((start, len(is_white)))
    return gaps


def stitch_frames(frames_meta: list[dict[str, Any]], vp_w: float, vp_h: float) -> np.ndarray:
    """Crop and seamlessly stitch all frames for one track."""
    sy = None
    strips: list[np.ndarray] = []
    crop_tops: list[int] = []
    score_ys: list[float] = []

    for idx, fm in enumerate(frames_meta):
        img = Image.open(fm["path"])
        if sy is None:
            sy = img.size[1] / vp_h
        cropped, y0, _y1 = crop_notation_strip(
            img=img,
            vp_w=vp_w,
            vp_h=vp_h,
            clip=fm["clip"],
            score_y=fm["scoreY"],
            score_h=fm["scoreHeight"],
            is_first=(idx == 0),
        )
        cropped = trim_outer_nonwhite_borders(cropped)
        strips.append(cropped)
        crop_tops.append(y0)
        score_ys.append(fm["scoreY"])

    # Normalize width across frames (in case 1px border trim differed)
    min_w = min(s.shape[1] for s in strips)
    strips = [s[:, :min_w, :] for s in strips]

    assert sy is not None
    stitched = strips[0]
    last_idx = 0
    for i in range(1, len(strips)):
        prev = strips[last_idx]
        nxt = strips[i]
        delta_rows = int(round((score_ys[last_idx] - score_ys[i]) * sy)) - (crop_tops[last_idx] - crop_tops[i])
        expected_ov = prev.shape[0] - delta_rows
        new_rows = nxt.shape[0] - expected_ov
        if new_rows <= 8:
            print(f"  Skipping redundant frame {i} (new_rows={new_rows}px)")
            continue
        ov, mae = find_best_overlap(prev, nxt, expected_overlap=expected_ov, search_radius=55)

        # Pick a clean pure-white splice row inside the overlap band so we never slice across notation!
        overlap_band = nxt[:ov, :, :]
        gaps = find_white_gaps(overlap_band, white_thresh=246, min_gap_px=4)
        if gaps:
            mid = ov / 2.0
            best_gap = max(gaps, key=lambda g: (g[1] - g[0]) - 0.05 * abs(((g[0] + g[1]) / 2.0) - mid))
            splice_in_next = (best_gap[0] + best_gap[1]) // 2
        else:
            splice_in_next = ov // 2

        cut_from_prev_end = ov - splice_in_next
        warn = " [WARN HIGH MAE]" if mae > 12.0 else ""
        print(
            f"  Seam {last_idx}->{i}: expected_ov={expected_ov}px, matched_ov={ov}px, "
            f"MAE={mae:.3f}/255, splice_in_next={splice_in_next}px{warn}"
        )
        if cut_from_prev_end > 0:
            stitched = np.vstack([stitched[:-cut_from_prev_end, :, :], nxt[splice_in_next:, :, :]])
        else:
            stitched = np.vstack([stitched, nxt[splice_in_next:, :, :]])
        last_idx = i

    # Trim excess pure-white padding at top and bottom of full strip (leaving 12px tidy margin)
    gray = stitched.mean(axis=2)
    nonwhite_rows = np.where(gray.min(axis=1) < 245)[0]
    if len(nonwhite_rows) > 0:
        top = max(0, int(nonwhite_rows[0]) - 10)
        bot = min(stitched.shape[0], int(nonwhite_rows[-1]) + 14)
        stitched = stitched[top:bot, :, :]

    return stitched


def paginate_strip_to_pdf(
    strip: np.ndarray,
    output_pdf: pathlib.Path,
    artist: str,
    title: str,
    track_label: str,
    meta_line: str,
    source_url: str,
) -> int:
    """Slice stitched strip only at inter-system whitespace gaps and build a crisp Letter PDF."""
    page_w, page_h = letter  # 612 x 792 pt
    margin_x = 0.40 * inch
    margin_top = 0.42 * inch
    margin_bot = 0.42 * inch
    header_h_page1 = 0.72 * inch
    footer_h = 0.22 * inch

    usable_w_pt = page_w - 2 * margin_x
    strip_h, strip_w, _ = strip.shape
    pt_per_px = usable_w_pt / float(strip_w)

    # Identify clean horizontal cut points (centers of pure-white gaps >= 8px tall)
    gaps = find_white_gaps(strip, white_thresh=247, min_gap_px=8)
    cut_candidates = sorted({(g[0] + g[1]) // 2 for g in gaps})

    pages_slices: list[tuple[int, int]] = []
    cur_y = 0
    page_idx = 0
    while cur_y < strip_h:
        avail_h_pt = page_h - margin_top - margin_bot - footer_h - (header_h_page1 if page_idx == 0 else 0.0)
        max_h_px = int(avail_h_pt / pt_per_px)
        target_end = cur_y + max_h_px

        if target_end >= strip_h:
            pages_slices.append((cur_y, strip_h))
            break

        # Pick the lowest clean white gap <= target_end (requiring at least 25% of page height)
        valid_cuts = [c for c in cut_candidates if cur_y + int(max_h_px * 0.25) <= c <= target_end]
        if valid_cuts:
            cut_y = valid_cuts[-1]
        else:
            # Fallback: pick cleanest (brightest mean) row near target_end
            win_lo = max(cur_y + 100, target_end - 80)
            gray_win = strip[win_lo:target_end].mean(axis=(1, 2))
            cut_y = win_lo + int(np.argmax(gray_win))

        pages_slices.append((cur_y, cut_y))
        cur_y = cut_y
        page_idx += 1

    output_pdf.parent.mkdir(parents=True, exist_ok=True)
    c = pdf_canvas.Canvas(str(output_pdf), pagesize=letter)
    c.setTitle(f"{artist} - {title} ({track_label})")
    c.setAuthor("Ultimate Guitar Official Tab (User-Authenticated Export)")

    total_pages = len(pages_slices)
    for idx, (y0, y1) in enumerate(pages_slices):
        # Trim leading/trailing blank whitespace inside each page slice slightly for balanced top alignment
        sub = strip[y0:y1, :, :]
        g = sub.mean(axis=2)
        nw = np.where(g.min(axis=1) < 245)[0]
        if len(nw) > 0:
            sub = sub[max(0, int(nw[0]) - 4) : min(sub.shape[0], int(nw[-1]) + 6), :, :]

        top_cursor_pt = page_h - margin_top
        if idx == 0:
            c.setFillColorRGB(0.08, 0.08, 0.08)
            c.setFont("Helvetica-Bold", 16)
            c.drawString(margin_x, top_cursor_pt - 14, f"{title} — {artist}")
            c.setFont("Helvetica-Bold", 10.5)
            c.setFillColorRGB(0.20, 0.20, 0.20)
            c.drawString(margin_x, top_cursor_pt - 30, f"Official Tab: {track_label}   |   Transpose: 0 (Original Pitch)")
            c.setFont("Helvetica", 9)
            c.setFillColorRGB(0.32, 0.32, 0.32)
            c.drawString(margin_x, top_cursor_pt - 43, f"{meta_line}   |   {source_url}")
            c.setStrokeColorRGB(0.82, 0.82, 0.82)
            c.setLineWidth(0.75)
            c.line(margin_x, top_cursor_pt - 49, page_w - margin_x, top_cursor_pt - 49)
            top_cursor_pt -= header_h_page1

        pil_sub = Image.fromarray(sub)
        buf = io.BytesIO()
        pil_sub.save(buf, format="PNG", optimize=True)
        buf.seek(0)

        draw_w = usable_w_pt
        draw_h = sub.shape[0] * pt_per_px
        draw_y = top_cursor_pt - draw_h
        c.drawImage(ImageReader(buf), margin_x, draw_y, width=draw_w, height=draw_h, mask=None)

        # Subtle footer
        c.setFont("Helvetica", 8)
        c.setFillColorRGB(0.45, 0.45, 0.45)
        c.drawString(margin_x, margin_bot - 6, f"{artist} — {title} ({track_label})")
        c.drawRightString(page_w - margin_x, margin_bot - 6, f"Page {idx + 1} of {total_pages}")
        c.showPage()

    c.save()
    return total_pages


def sanitize_windows_name(name: str) -> str:
    """Remove characters illegal in Windows file/directory names."""
    bad = '<>:"/\\|?*'
    out = "".join("_" if ch in bad else ch for ch in name).strip().rstrip(".")
    return " ".join(out.split())


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--spec", default=None, help="Single-song JSON manifest")
    parser.add_argument("--batch", default=None, help="Batch JSON array directly from browser subagent")
    parser.add_argument("--out-root", default=r"C:\Dev\YARG-Workspace\tabs", help="Root tabs folder for --batch mode")
    args = parser.parse_args()

    specs: list[dict[str, Any]] = []
    if args.spec:
        specs.append(json.loads(pathlib.Path(args.spec).read_text(encoding="utf-8")))
    if args.batch:
        raw_items = json.loads(pathlib.Path(args.batch).read_text(encoding="utf-8"))
        out_root = pathlib.Path(args.out_root)
        for item in raw_items:
            artist = item["artist"]
            title = item["title"]
            folder_name = sanitize_windows_name(f"{artist} - {title}")
            song_dir = out_root / folder_name
            tracks = []
            if item.get("guitar_frames"):
                g_label = item.get("guitar_track") or "Guitar"
                # Standardize 6-string guitar to "- Guitar Tab.pdf"; keep explicit label for Bass Guitar / Piano / etc.
                is_guitar = "guitar" in g_label.lower() and "bass" not in g_label.lower()
                g_filename = f"{folder_name} - Guitar Tab.pdf" if is_guitar else f"{folder_name} - {sanitize_windows_name(g_label)} Tab.pdf"
                tracks.append(
                    {
                        "track_label": g_label,
                        "meta_line": (item.get("guitar_meta") or "").replace(" | ", "  ·  "),
                        "output_pdf": str(song_dir / g_filename),
                        "frames": item["guitar_frames"],
                    }
                )
            if item.get("vocal_frames"):
                v_label = item.get("vocal_track") or "Vocal"
                tracks.append(
                    {
                        "track_label": "Vocal Melody" if v_label.lower().startswith("vocal") else v_label,
                        "meta_line": (item.get("vocal_meta") or "").replace(" | ", "  ·  "),
                        "output_pdf": str(song_dir / f"{folder_name} - Vocal Melody.pdf"),
                        "frames": item["vocal_frames"],
                    }
                )
            specs.append(
                {
                    "artist": artist,
                    "title": title,
                    "url": item["url"],
                    "viewport": item["viewport"],
                    "tracks": tracks,
                }
            )

    for spec in specs:
        vp_w = float(spec["viewport"]["width"])
        vp_h = float(spec["viewport"]["height"])
        print(f"*** {spec['artist']} — {spec['title']} ***")
        stitched_tracks: list[tuple[str, np.ndarray]] = []
        for track in spec["tracks"]:
            print(f"=== Stitching {track['track_label']} ({len(track['frames'])} frames) ===")
            stitched = stitch_frames(track["frames"], vp_w=vp_w, vp_h=vp_h)
            stitched_tracks.append((track["track_label"], stitched))
            out_pdf = pathlib.Path(track["output_pdf"])
            if track.get("debug_png"):
                Image.fromarray(stitched).save(track["debug_png"])
            pages = paginate_strip_to_pdf(
                strip=stitched,
                output_pdf=out_pdf,
                artist=spec["artist"],
                title=spec["title"],
                track_label=track["track_label"],
                meta_line=track["meta_line"],
                source_url=spec["url"],
            )
            size_kb = out_pdf.stat().st_size / 1024.0
            print(f"  Wrote {out_pdf} ({pages} pages, {size_kb:.1f} KB, stitched={stitched.shape[1]}x{stitched.shape[0]}px)")
        if len(stitched_tracks) >= 2:
            t0_name, s0 = stitched_tracks[0]
            t1_name, s1 = stitched_tracks[1]
            if s0.shape == s1.shape:
                dup_mae = float(np.abs(s0.astype(np.float32) - s1.astype(np.float32)).mean())
                if dup_mae < 5.0:
                    print(f"  [ERROR: DUPLICATE TRACK CAPTURED!] {t0_name} vs {t1_name} MAE={dup_mae:.3f}/255")


if __name__ == "__main__":
    main()
