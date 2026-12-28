#!/usr/bin/env python3
"""GPU-accelerated YARG / Clone Hero song charter wrapping OCTAVE's STRUM pipeline."""

from __future__ import annotations

import argparse
import configparser
import json
import os
import re
import shutil
import statistics
import subprocess
import sys
import tempfile
import time
import uuid
from pathlib import Path

OCTAVE_INSTALL_DIR = Path(r"C:\Users\tycox\AppData\Local\Programs\octave")
OCTAVE_APPDATA_DIR = Path(os.environ.get("APPDATA", Path.home() / "AppData" / "Roaming")) / "octave"
DEFAULT_OUTPUT_DIR = Path(r"G:\My Drive\Rockband\Charted Songs AI")
YARG_SETTINGS_PATH = Path(r"C:\Users\tycox\AppData\LocalLow\YARC\YARG\dev\settings.json")

STRUM_WORKER_UNPACKED = OCTAVE_INSTALL_DIR / "resources" / "app.asar.unpacked" / "resources" / "strum" / "strum_worker.py"
STRUM_WORKER_RESOURCES = OCTAVE_INSTALL_DIR / "resources" / "resources" / "strum" / "strum_worker.py"
FFMPEG_DIR = OCTAVE_INSTALL_DIR / "resources" / "app.asar.unpacked" / "node_modules" / "ffmpeg-static"
BOOTSTRAP_PYTHON = OCTAVE_APPDATA_DIR / "python-runtime" / "python" / "python.exe"
STRUM_CACHE_DIR = OCTAVE_APPDATA_DIR / "cache" / "strum"
STRUM_SOURCE_SCRIPTS = STRUM_CACHE_DIR / "strum-source" / "scripts"
WHISPER_BIN = OCTAVE_APPDATA_DIR / "whisper-cpp" / "whisper-cli.exe"
WHISPER_MODEL = OCTAVE_APPDATA_DIR / "whisper-cpp" / "ggml-large-v3-q5_0.bin"


def check_local_patches() -> list[str]:
    """Verify our vocal/DTW/MIDI-sort/librosa fixes are still present in OCTAVE/STRUM."""
    issues: list[str] = []
    checks = [
        (STRUM_WORKER_UNPACKED, '"-dtw"', "strum_worker.py (unpacked) missing whisper.cpp -dtw word alignment patch"),
        (STRUM_WORKER_UNPACKED, "_dtw_aligned", "strum_worker.py (unpacked) missing Harmonix-calibrated DTW+RMS envelope patch"),
        (STRUM_WORKER_UNPACKED, 'errors="replace"', "strum_worker.py (unpacked) missing UTF-8 replace decode patch"),
        (STRUM_WORKER_UNPACKED, '"tightness"', "strum_worker.py (unpacked) missing librosa 0.11 tightness fix"),
        (STRUM_WORKER_RESOURCES, "_dtw_aligned", "strum_worker.py (resources) out of sync with unpacked copy"),
        (STRUM_SOURCE_SCRIPTS / "chart_enhancer.py", "_midi_event_priority", "chart_enhancer.py missing note_off-before-note_on sort patch"),
        (STRUM_SOURCE_SCRIPTS / "batch_pipeline.py", "min_sep = max(12", "batch_pipeline.py missing monotonic non-overlap vocal tick span patch"),
        (STRUM_SOURCE_SCRIPTS / "batch_pipeline.py", "prev_phrase_end = -1", "batch_pipeline.py missing non-overlapping phrase marker (note 105) patch"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "phrase_break_after", "vocals_charter.py missing improved phrase boundary patch"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "_word_similarity", "vocals_charter.py missing global SequenceMatcher LRCLIB aligner patch"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "never 1-char substring collisions", "vocals_charter.py missing harmony-duplicate substring-collision fix"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "syllables[:num_parts - 1] + [''.join(syllables[num_parts - 1:])]", "vocals_charter.py missing syllable-merge preservation fix"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "_last_tuning_offset", "vocals_charter.py missing Harmonix-calibrated tuning/weighted-median/octave-guard patch"),
        (STRUM_SOURCE_SCRIPTS / "vocals_charter.py", "no_vocal_percussion_96", "vocals_charter.py missing no-vocal-percussion (note 96) guard"),
        (STRUM_SOURCE_SCRIPTS / "batch_pipeline.py", "Never emit vocal percussion note 96/97", "batch_pipeline.py missing vocal pitch 36..84 clamp (no note 96/97)"),
    ]
    for path, needle, message in checks:
        if not path.exists():
            issues.append(f"MISSING FILE: {path} ({message})")
            continue
        text = path.read_text(encoding="utf-8", errors="replace")
        if needle not in text:
            issues.append(message)
    return issues


def sanitize_filename_part(text: str) -> str:
    cleaned = re.sub(r'[<>:"/\\|?*]+', "", text).strip()
    return re.sub(r"\s+", " ", cleaned)


def update_song_ini(song_dir: Path, artist: str | None, title: str | None, album: str | None, genre: str | None, year: str | None) -> None:
    ini_path = song_dir / "song.ini"
    if not ini_path.exists():
        return
    updates = {}
    if title:
        updates["name"] = title
    if artist:
        updates["artist"] = artist
    if album is not None:
        updates["album"] = album
    if genre is not None:
        updates["genre"] = genre
    if year is not None:
        updates["year"] = year
    if not updates:
        return

    lines = ini_path.read_text(encoding="utf-8", errors="replace").splitlines()
    seen = set()
    out_lines = []
    for line in lines:
        m = re.match(r"^\s*([A-Za-z0-9_]+)\s*=", line)
        if m and m.group(1) in updates:
            key = m.group(1)
            out_lines.append(f"{key} = {updates[key]}")
            seen.add(key)
        else:
            out_lines.append(line)
    for key, val in updates.items():
        if key not in seen:
            out_lines.append(f"{key} = {val}")
    ini_path.write_text("\n".join(out_lines) + "\n", encoding="utf-8")


def check_yarg_registration(output_dir: Path) -> None:
    if not YARG_SETTINGS_PATH.exists():
        print(f"[YARG] Settings file not found at {YARG_SETTINGS_PATH}")
        return
    try:
        data = json.loads(YARG_SETTINGS_PATH.read_text(encoding="utf-8"))
        folders = [os.path.normcase(os.path.normpath(f)) for f in (data.get("SongFolders") or [])]
        target = os.path.normcase(os.path.normpath(str(output_dir)))
        if target in folders:
            print(f"[YARG] Registered in SongFolders: {output_dir}")
        else:
            print(f"[YARG] WARNING: {output_dir} is NOT in YARG SongFolders yet. Add it in YARG -> Settings -> Open Song Folder Manager.")
    except Exception as exc:
        print(f"[YARG] Could not read settings.json: {exc}")


def audit_song_folder(song_dir: Path) -> int:
    """Audit stems, tempo stability, MIDI integrity, and vocal audio alignment."""
    import librosa
    import mido
    import numpy as np
    import soundfile as sf

    print(f"\n================ AUDIT: {song_dir} ================")
    mid_path = song_dir / "notes.mid"
    if not mid_path.exists():
        print("ERROR: notes.mid is missing!")
        return 1

    print("--- Files & Audio Stems ---")
    stem_frames = {}
    for p in sorted(song_dir.iterdir()):
        if not p.is_file():
            continue
        extra = ""
        if p.suffix.lower() in {".ogg", ".wav", ".opus", ".flac"}:
            info = sf.info(str(p))
            stem_frames[p.name] = info.frames
            extra = f" | sr={info.samplerate} frames={info.frames} dur={info.duration:.3f}s"
        print(f"  {p.name:16s}: {p.stat().st_size / 1e6:5.2f} MB{extra}")
    if len(set(stem_frames.values())) > 1:
        print(f"  WARNING: Stem frame counts differ: {stem_frames}")

    ini_path = song_dir / "song.ini"
    if ini_path.exists():
        print("\n--- song.ini ---")
        print(ini_path.read_text(encoding="utf-8", errors="replace").strip())

    mid = mido.MidiFile(str(mid_path))
    tpb = mid.ticks_per_beat
    tempos = []
    tk = 0
    for msg in mid.tracks[0]:
        tk += msg.time
        if msg.type == "set_tempo":
            tempos.append((tk, msg.tempo))

    def tick_to_sec(target_tick: int) -> float:
        sec = 0.0
        lt = 0
        ct = 500000
        for tt, tp in tempos:
            if tt >= target_tick:
                break
            sec += mido.tick2second(tt - lt, tpb, ct)
            lt = tt
            ct = tp
        sec += mido.tick2second(target_tick - lt, tpb, ct)
        return sec

    bpms = [mido.tempo2bpm(tp) for _, tp in tempos] if tempos else [120.0]
    bpm_std = statistics.stdev(bpms) if len(bpms) > 1 else 0.0
    print("\n--- Tracks & Tempo Grid ---")
    print(f"  TEMPO TRACK: {len(tempos)} event(s) | min={min(bpms):.2f} med={statistics.median(bpms):.2f} max={max(bpms):.2f} stdev={bpm_std:.2f} BPM")
    if len(bpms) > 3 and bpm_std > 10.0:
        print("  NOTE: High tempo variance detected (possible drumless intro/outro drift or syncopated beat-track mislock).")

    beat_notes = 0
    for idx, tr in enumerate(mid.tracks):
        ons = sum(1 for m in tr if m.type == "note_on" and m.velocity > 0)
        lyrs = sum(1 for m in tr if m.type == "lyrics")
        if tr.name == "BEAT":
            beat_notes = ons
        print(f"  [{idx}] {tr.name!r:18s} | note_on={ons:5d} | lyrics={lyrs:4d}")
    if beat_notes == 0:
        print("  NOTE: BEAT track is empty (YARG will derive measure lines purely from TEMPO TRACK).")

    # Load vocals.ogg for RMS alignment verification if available
    vox_rms = None
    vox_ogg = song_dir / "vocals.ogg"
    if vox_ogg.exists():
        y_vox, _ = librosa.load(str(vox_ogg), sr=44100, mono=True)
        vox_rms = librosa.feature.rms(y=y_vox, frame_length=2048, hop_length=441)[0]

    names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"]
    def n2s(n: int) -> str:
        return f"{names[n % 12]}{n // 12 - 1}({n})"

    warnings = 0
    low_rms_phrases = 0
    vox_duty = 0.0
    vox_gap = 0.0
    pv_pitches: list[int] = []
    pv_p95 = None
    h1_p95 = None
    vox_integrity_ok = True
    print("\n--- Vocals & Harmony Integrity ---")
    for vname in ("PART VOCALS", "HARM1"):
        tr = next((t for t in mid.tracks if t.name == vname), None)
        if tr is None:
            continue
        t = 0
        active = {}
        viol = 0
        phrases = []
        cur_p = None
        vnotes = []
        lyrs = []
        sp = 0
        for m in tr:
            t += m.time
            if m.type == "note_on" and m.velocity > 0:
                if m.note == 105:
                    cur_p = [t, None]
                    phrases.append(cur_p)
                elif m.note == 116:
                    sp += 1
                else:
                    if m.note in active:
                        viol += 1
                    active[m.note] = t
            elif m.type == "note_off" or (m.type == "note_on" and m.velocity == 0):
                if m.note == 105 and cur_p and cur_p[1] is None:
                    cur_p[1] = t
                elif m.note not in (105, 116) and m.note in active:
                    st = active.pop(m.note)
                    if t == st:
                        viol += 1
                    vnotes.append((st, t, m.note))
            elif m.type == "lyrics":
                lyrs.append((t, m.text))

        nstarts = {s for s, _, _ in vnotes}
        unmatched = [x for x in lyrs if x[0] not in nstarts]
        punct_only = [x for x in lyrs if all(c in ".,!?;:\"'()-©®™" for c in x[1])]
        perc96 = [x for x in vnotes if x[2] in (96, 97)]
        pitches = [n for _, _, n in vnotes if 36 <= n <= 84]
        p95_val = int(np.percentile(pitches, 95)) if pitches else None
        if vname == "PART VOCALS":
            pv_pitches = pitches
            pv_p95 = p95_val
        elif vname == "HARM1":
            h1_p95 = p95_val
        prange = f"{n2s(min(pitches))}..{n2s(max(pitches))} (p05={n2s(int(np.percentile(pitches,5)))}, p95={n2s(p95_val)})" if pitches else "none"
        print(f"  {vname:12s}: phrases={len(phrases)} | SP={sp} | notes={len(vnotes)} | lyrics={len(lyrs)} | unmatched={len(unmatched)} | overlap/zero_len={viol} | punct={len(punct_only)} | perc96={len(perc96)}")
        print(f"                pitch range: {prange}")
        if unmatched or viol or punct_only or perc96:
            warnings += 1
            vox_integrity_ok = False

        if vname == "PART VOCALS" and phrases:
            # Compute Harmonix-calibrated phrase duty cycle & inter-note breathing gap
            lyr_by_tick = {tk_l: txt for tk_l, txt in lyrs}
            v_sec = sorted((tick_to_sec(s), tick_to_sec(e), p, lyr_by_tick.get(s, "")) for s, e, p in vnotes)
            duties, gaps = [], []
            for ps, pe in phrases:
                if pe is None:
                    continue
                ps_s, pe_s = tick_to_sec(ps), tick_to_sec(pe)
                pn = [x for x in v_sec if x[0] >= ps_s - 0.01 and x[1] <= pe_s + 0.05]
                if not pn:
                    continue
                span = pn[-1][1] - pn[0][0]
                if span > 0.1:
                    duties.append(100.0 * sum(x[1] - x[0] for x in pn) / span)
                for i in range(1, len(pn)):
                    if pn[i][3] != "+":
                        gaps.append((pn[i][0] - pn[i - 1][1]) * 1000.0)
            vox_duty = float(np.median(duties)) if duties else 0.0
            vox_gap = float(np.median(gaps)) if gaps else 0.0
            print(f"                feel: phrase_duty={vox_duty:.1f}% (target 55-85%) | med_gap={vox_gap:.0f}ms (target >=80ms)")

            print("\n--- Vocal Phrases ---")
            for idx, (ps, pe) in enumerate(phrases):
                pe = pe if pe is not None else ps
                s_sec = tick_to_sec(ps)
                e_sec = tick_to_sec(pe)
                bar_s = ps / (4 * tpb) + 1.0
                p_lyrs = [txt for tk_l, txt in lyrs if ps <= tk_l <= pe]
                rms_str = ""
                if vox_rms is not None:
                    f0 = max(0, int((s_sec - 0.05) * 100))
                    f1 = min(len(vox_rms), int((s_sec + 0.30) * 100))
                    s_rms = float(vox_rms[f0:f1].max()) if f1 > f0 else 0.0
                    flag = " [LOW RMS!]" if s_rms < 0.015 else ""
                    if flag:
                        low_rms_phrases += 1
                    rms_str = f" | rms={s_rms:.3f}{flag}"
                print(f"  P{idx + 1:02d} [Bar {bar_s:5.2f} | {s_sec:6.2f}s-{e_sec:6.2f}s | {e_sec - s_sec:4.2f}s{rms_str}] : {' '.join(p_lyrs)}")
            if low_rms_phrases:
                print(f"  NOTE: {low_rms_phrases} phrase(s) had low vocal RMS at phrase start — review for possible intro/outro hallucination or early timing.")

    # --- Guitar Neck-Flow Audit ---
    print("\n--- Guitar Neck-Flow Audit (PART GUITAR Expert) ---")
    gtr_pass = False
    gtr_reason = "PART GUITAR missing"
    gtr_tr = next((t for t in mid.tracks if t.name == "PART GUITAR"), None)
    if gtr_tr is not None:
        cur, active, g_notes, g_hopos, g_strums, g_sps, g_viol = 0, {}, [], [], [], [], 0
        diff_counts = {"E": 0, "M": 0, "H": 0, "X": 0}
        for m in gtr_tr:
            cur += m.time
            if m.type == "note_on" and m.velocity > 0:
                if m.note in active:
                    g_viol += 1
                active[m.note] = cur
            elif m.type == "note_off" or (m.type == "note_on" and m.velocity == 0):
                if m.note in active:
                    st = active.pop(m.note)
                    if cur <= st:
                        g_viol += 1
                    if 96 <= m.note <= 100:
                        g_notes.append((st, cur, m.note - 96))
                        diff_counts["X"] += 1
                    elif 84 <= m.note <= 88:
                        diff_counts["H"] += 1
                    elif 72 <= m.note <= 76:
                        diff_counts["M"] += 1
                    elif 60 <= m.note <= 64:
                        diff_counts["E"] += 1
                    elif m.note == 101:
                        g_hopos.append((st, cur))
                    elif m.note == 102:
                        g_strums.append((st, cur))
                    elif m.note == 116:
                        g_sps.append((st, cur))
        by_t = {}
        for st, en, ln in g_notes:
            by_t.setdefault(st, []).append((ln, en - st))
        ev_t = sorted(by_t.keys())
        lc = [0] * 5
        same_ct = 0
        step_ct = 0
        prev_l = None
        for et in ev_t:
            ls = sorted(l for l, _ in by_t[et])
            for l in ls:
                lc[l] += 1
            if prev_l is not None and len(ls) == 1 and len(prev_l) == 1:
                step_ct += 1
                if ls[0] == prev_l[0]:
                    same_ct += 1
            prev_l = ls
        tl = sum(lc) or 1
        pcts = [100.0 * c / tl for c in lc]
        top2 = sum(sorted(pcts, reverse=True)[:2])
        min_lane = min(pcts)
        same_pct = 100.0 * same_ct / max(1, step_ct)
        fname = "GRYBO"
        lp = " ".join(f"{fname[i]}:{pcts[i]:4.1f}%" for i in range(5))
        all_diffs = all(v > 0 for v in diff_counts.values())
        print(f"  Expert events={len(ev_t)} | diffs={diff_counts} | SP={len(g_sps)} | fHOPO={len(g_hopos)} | fStrum={len(g_strums)} | overlap/zero_len={g_viol}")
        print(f"  Lanes: {lp} | top2={top2:.1f}% (<=68%) | minLane={min_lane:.1f}% (>=5%) | sameRepeat={same_pct:.1f}% (<=55%)")
        g_fails = []
        if g_viol > 0:
            g_fails.append(f"overlap/zero_len={g_viol}")
        if not all_diffs:
            g_fails.append(f"missing E/M/H/X difficulties ({diff_counts})")
        if top2 > 68.0:
            g_fails.append(f"lane clumping top2={top2:.1f}% > 68%")
        if min_lane < 5.0:
            g_fails.append(f"underused lane min={min_lane:.1f}% < 5%")
        if same_pct > 55.0:
            g_fails.append(f"same-button spam={same_pct:.1f}% > 55%")
        gtr_pass = len(g_fails) == 0 and len(ev_t) >= 50
        gtr_reason = "OK" if gtr_pass else "; ".join(g_fails)
    else:
        print("  PART GUITAR track not found.")

    # --- Voice Range Profile Fit Check ---
    vp_path = Path(os.environ.get("APPDATA", Path.home() / "AppData" / "Roaming")) / "VocalTrainer" / "voice-profile.json"
    if vp_path.exists() and pv_pitches:
        try:
            vp = json.loads(vp_path.read_text(encoding="utf-8"))
            lo_m, hi_m = int(vp["lowMidi"]), int(vp["highMidi"])
            cur_cov = 100.0 * sum(1 for p in pv_pitches if lo_m <= p <= hi_m) / len(pv_pitches)
            best_sh, best_cov = 0, cur_cov
            for sh in range(-8, 9):
                cov = 100.0 * sum(1 for p in pv_pitches if lo_m <= p + sh <= hi_m) / len(pv_pitches)
                if cov > best_cov + 0.5 or (abs(cov - best_cov) <= 0.5 and abs(sh) < abs(best_sh)):
                    best_sh, best_cov = sh, cov
            print(f"\n--- Vocal Profile Fit ({n2s(lo_m)}..{n2s(hi_m)}) ---")
            if cur_cov >= 95.0:
                print(f"  [VOICE FIT] {cur_cov:.1f}% in comfortable range at original pitch (0 semitones).")
            else:
                print(f"  [VOICE FIT] {cur_cov:.1f}% at original pitch -> recommend transposed copy ({best_sh:+d} semitones => {best_cov:.1f}% fit) via yarg-song-transposer.")
        except Exception:
            pass

    # --- Gold Standard Scorecard ---
    stems_ok = len(stem_frames) >= 5 and len(set(stem_frames.values())) == 1
    grid_ok = beat_notes > 0 and (len(bpms) <= 3 or bpm_std <= 5.0)
    harm_ok = (pv_p95 is None or h1_p95 is None or abs(h1_p95 - pv_p95) <= 4)
    vocals_ok = (
        vox_integrity_ok
        and low_rms_phrases == 0
        and harm_ok
        and (55.0 <= vox_duty <= 85.0)
        and (vox_gap >= 80.0)
    )
    all_gold = stems_ok and grid_ok and vocals_ok and gtr_pass

    print("\n================ GOLD STANDARD SCORECARD ================")
    print(f"  [{'PASS' if stems_ok else 'FAIL'}] STEMS   : {len(stem_frames)} .ogg stems, sample-synced={len(set(stem_frames.values())) == 1}")
    print(f"  [{'PASS' if grid_ok else 'FAIL'}] GRID    : tempos={len(tempos)} (stdev={bpm_std:.2f} BPM), BEAT={beat_notes}")
    print(f"  [{'PASS' if vocals_ok else 'FAIL'}] VOCALS  : integrity={vox_integrity_ok}, lowRMS={low_rms_phrases}, duty={vox_duty:.1f}%, gap={vox_gap:.0f}ms, HARM1_sync={harm_ok}")
    print(f"  [{'PASS' if gtr_pass else 'FAIL'}] GUITAR  : {gtr_reason}")
    if all_gold:
        print("  >>> [GOLD STANDARD: PASS] Ready for Gold Standard stamp! <<<")
    else:
        print("  >>> [GOLD STANDARD: NEEDS UPGRADE] Do NOT stamp yet. <<<")
        if not gtr_pass:
            print("  [ACTION NEEDED] Ask the user for the Ultimate Guitar Official Tab Print-to-PDF (or .gp/.gp5/.gpx) to rebuild PART GUITAR with Neck-Flow Expert authoring.")

    return 0 if (warnings == 0 and all_gold) else (2 if warnings > 0 else 3)


def run_charting(args: argparse.Namespace) -> int:
    if not BOOTSTRAP_PYTHON.exists():
        print(f"ERROR: OCTAVE CUDA Python runtime not found at {BOOTSTRAP_PYTHON}", file=sys.stderr)
        return 1
    if not STRUM_WORKER_UNPACKED.exists():
        print(f"ERROR: OCTAVE strum_worker.py not found at {STRUM_WORKER_UNPACKED}", file=sys.stderr)
        return 1

    issues = check_local_patches()
    if issues:
        print("WARNING: Local OCTAVE/STRUM vocal/DTW patches need attention:")
        for iss in issues:
            print(f"  - {iss}")
        if args.strict_patches:
            return 1
    else:
        print("[OK] All local OCTAVE/STRUM vocal/DTW/MIDI-sort/phrase patches verified intact.")

    output_dir = Path(args.output_dir).expanduser().resolve()
    output_dir.mkdir(parents=True, exist_ok=True)
    STRUM_CACHE_DIR.mkdir(parents=True, exist_ok=True)

    run_id = f"skill-chart-{uuid.uuid4().hex[:8]}"
    files_list: list[str] = []
    urls_list: list[str] = []

    with tempfile.TemporaryDirectory(prefix="yarg_chart_stage_") as tmpdir:
        tmp = Path(tmpdir)
        if args.audio:
            src_audio = Path(args.audio).expanduser().resolve()
            if not src_audio.exists():
                print(f"ERROR: Input audio not found: {src_audio}", file=sys.stderr)
                return 1
            if args.artist and args.title:
                staged_name = f"{sanitize_filename_part(args.artist)} - {sanitize_filename_part(args.title)}{src_audio.suffix}"
                staged_path = tmp / staged_name
                shutil.copy2(src_audio, staged_path)
                files_list.append(str(staged_path))
                print(f"[STAGE] Copied audio as '{staged_name}' for clean metadata/LRCLIB lookup.")
            elif args.title:
                staged_name = f"{sanitize_filename_part(args.title)}{src_audio.suffix}"
                staged_path = tmp / staged_name
                shutil.copy2(src_audio, staged_path)
                files_list.append(str(staged_path))
            else:
                files_list.append(str(src_audio))
        elif args.url:
            urls_list.append(args.url)
        else:
            print("ERROR: Provide either --audio <file> or --url <youtube_url>.", file=sys.stderr)
            return 1

        payload: dict = {
            "runId": run_id,
            "cacheDir": str(STRUM_CACHE_DIR),
            "outputDir": str(output_dir),
            "files": files_list,
            "folders": [],
            "urls": urls_list,
            "includeKeys": not args.no_keys,
            "starPower": not args.no_star_power,
            "keepStems": not args.no_stems,
            "autoTempo": True,
            "autoTempoDrift": True,
            "autoTempoSnap": True,
            "snapDrums": bool(args.snap_drums),
        }
        if args.manual_bpm and args.manual_bpm > 0:
            payload["manualBpm"] = float(args.manual_bpm)

        payload_path = tmp / "payload.json"
        payload_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")

        env = os.environ.copy()
        env["PATH"] = f"{FFMPEG_DIR}{os.pathsep}{env.get('PATH', '')}"
        env["PYTHONUTF8"] = "1"
        env["OCTAVE_PACKAGED"] = "1"
        if WHISPER_BIN.exists() and WHISPER_MODEL.exists():
            env["OCTAVE_WHISPER_CPP_BIN"] = str(WHISPER_BIN)
            env["OCTAVE_WHISPER_CPP_MODEL"] = str(WHISPER_MODEL)
        else:
            print("WARNING: whisper.cpp CUDA binary/model missing; vocals will fall back or fail.", file=sys.stderr)

        print(f"[RUN] Launching STRUM auto-chart (runId={run_id}) -> {output_dir}")
        t0 = time.time()
        proc = subprocess.Popen(
            [str(BOOTSTRAP_PYTHON), str(STRUM_WORKER_UNPACKED), "--payload-file", str(payload_path)],
            env=env,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            text=True,
            encoding="utf-8",
            errors="replace",
            bufsize=1,
        )
        complete_event = None
        assert proc.stdout is not None
        for line in proc.stdout:
            s = line.rstrip("\r\n")
            if s.startswith("__OCTAVE_EVENT__"):
                try:
                    ev = json.loads(s[len("__OCTAVE_EVENT__"):])
                    kind = ev.get("kind")
                    if kind == "progress":
                        pct = ev.get("percent")
                        pct_str = f"{pct:3d}%" if isinstance(pct, (int, float)) else "   "
                        print(f"[{pct_str}] ({ev.get('stage')}) {ev.get('message')}", flush=True)
                    elif kind == "complete":
                        complete_event = ev
                        print(f"[COMPLETE] success={ev.get('success')} folders={ev.get('songFolders')} errors={ev.get('errors')}", flush=True)
                    elif kind == "error":
                        print(f"[ERROR] {ev.get('message')}", file=sys.stderr, flush=True)
                except Exception:
                    print(s, flush=True)
            elif any(tok in s for tok in ("Selected STRUM", "Applied whisper.cpp", "Filtered ", "ERROR", "Traceback", "Exception")):
                print(s, flush=True)

        rc = proc.wait()
        elapsed = time.time() - t0
        print(f"[DONE] STRUM finished in {elapsed:.1f}s (exit={rc})")
        if rc != 0 or not complete_event or not complete_event.get("success"):
            return rc or 1

        song_folders = [Path(p) for p in (complete_event.get("songFolders") or [])]
        for sf_dir in song_folders:
            update_song_ini(sf_dir, args.artist, args.title, args.album, args.genre, args.year)
            audit_song_folder(sf_dir)

    check_yarg_registration(output_dir)
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Auto-chart audio/YouTube into a YARG/Clone Hero song folder via OCTAVE STRUM (RTX 5090).")
    parser.add_argument("--audio", help="Path to local audio file (.mp3, .wav, .flac, .ogg, .m4a)")
    parser.add_argument("--url", help="YouTube URL to download and auto-chart")
    parser.add_argument("--artist", help="Artist name (also used for clean folder/LRCLIB matching)")
    parser.add_argument("--title", help="Song title (also used for clean folder/LRCLIB matching)")
    parser.add_argument("--album", help="Optional album tag for song.ini")
    parser.add_argument("--genre", help="Optional genre tag for song.ini")
    parser.add_argument("--year", help="Optional year tag for song.ini")
    parser.add_argument("--output-dir", default=str(DEFAULT_OUTPUT_DIR), help="YARG custom songs output folder")
    parser.add_argument("--manual-bpm", type=float, default=None, help="Optional known BPM hint for beat-tracking")
    parser.add_argument("--no-stems", action="store_true", help="Do not export separated per-instrument .ogg stems")
    parser.add_argument("--no-keys", action="store_true", help="Disable Keys / Pro Keys charting")
    parser.add_argument("--no-star-power", action="store_true", help="Disable Star Power phrase generation")
    parser.add_argument("--snap-drums", action="store_true", help="Enable drum 32nd-note onset grid snap")
    parser.add_argument("--check-patches", action="store_true", help="Only verify local OCTAVE/STRUM patches and exit")
    parser.add_argument("--strict-patches", action="store_true", help="Abort if any local vocal/DTW patch is missing")
    parser.add_argument("--audit-only", help="Run full MIDI + vocal RMS + Gold Standard audit on an existing song folder and exit")
    parser.add_argument("--stamp", action="store_true", help="With --audit-only: stamp charter = Gold Standard in song.ini ONLY if all Gold Standard gates pass")
    args = parser.parse_args()

    if args.check_patches:
        issues = check_local_patches()
        if not issues:
            print("[OK] All local OCTAVE/STRUM vocal/DTW/MIDI-sort/phrase patches are intact.")
            return 0
        for iss in issues:
            print(f"[MISSING] {iss}")
        return 1

    if args.audit_only:
        sdir = Path(args.audit_only).expanduser().resolve()
        rc = audit_song_folder(sdir)
        if args.stamp:
            if rc == 0:
                m_sh = re.search(r"\(([+-]\d+)\)\s*$", sdir.name)
                stamp_val = f"Gold Standard ({m_sh.group(1)})" if m_sh else "Gold Standard"
                ini_p = sdir / "song.ini"
                if ini_p.exists():
                    lines = ini_p.read_text(encoding="utf-8", errors="replace").splitlines()
                    out_lines = []
                    seen = False
                    for line in lines:
                        if re.match(r"^\s*charter\s*=", line):
                            out_lines.append(f"charter = {stamp_val}")
                            seen = True
                        else:
                            out_lines.append(line)
                    if not seen:
                        out_lines.append(f"charter = {stamp_val}")
                    ini_p.write_text("\n".join(out_lines) + "\n", encoding="utf-8")
                    print(f"[STAMPED] Updated {ini_p} -> charter = {stamp_val}")
            else:
                print(f"[STAMP REFUSED] {sdir.name} did not pass all Gold Standard gates (exit={rc}).", file=sys.stderr)
        return rc

    return run_charting(args)


if __name__ == "__main__":
    raise SystemExit(main())
