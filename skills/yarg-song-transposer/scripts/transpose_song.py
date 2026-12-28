#!/usr/bin/env python3
"""Non-destructive YARG / Clone Hero song transposer using Rubber Band 4.0 + VocalTrainer profile."""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from collections import Counter
from concurrent.futures import ThreadPoolExecutor, as_completed
from pathlib import Path

APPDATA = Path(os.environ.get("APPDATA", Path.home() / "AppData" / "Roaming"))
VOCAL_TRAINER_DIR = APPDATA / "VocalTrainer"
VOICE_PROFILE_PATH = VOCAL_TRAINER_DIR / "voice-profile.json"
PROFILE_FIT_REPORT_PATH = VOCAL_TRAINER_DIR / "profile-fit-report.json"
RUBBERBAND_EXE = VOCAL_TRAINER_DIR / "tools" / "rubberband-4.0.0" / "rubberband-4.0.0-gpl-executable-windows" / "rubberband.exe"
FFMPEG_EXE = Path(r"C:\Users\tycox\AppData\Local\Programs\octave\resources\app.asar.unpacked\node_modules\ffmpeg-static\ffmpeg.exe")

AUDIO_EXTS = {".ogg", ".opus", ".wav", ".mp3", ".flac"}
UNSHIFTED_STEM_PREFIXES = ("drums", "crowd")
FORMANT_STEM_PREFIXES = ("vocals", "vocal", "vox")
NOTE_NAMES = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"]


def midi_to_name(n: int) -> str:
    return f"{NOTE_NAMES[n % 12]}{n // 12 - 1}({n})"


def format_shift(semi: int) -> str:
    return f"+{semi}" if semi > 0 else str(semi)


def load_voice_profile() -> tuple[int, int]:
    """Return (lowMidi, highMidi) from VocalTrainer voice-profile.json (default 48..62)."""
    if VOICE_PROFILE_PATH.exists():
        data = json.loads(VOICE_PROFILE_PATH.read_text(encoding="utf-8"))
        return int(data.get("lowMidi", 48)), int(data.get("highMidi", 62))
    return 48, 62


def lookup_profile_fit_report(song_title: str) -> int | None:
    """Return saved transposeSemitones if song_title matches VocalTrainer's profile-fit-report.json."""
    if not song_title or not PROFILE_FIT_REPORT_PATH.exists():
        return None
    norm = re.sub(r"[^a-z0-9]+", "", song_title.lower())
    try:
        entries = json.loads(PROFILE_FIT_REPORT_PATH.read_text(encoding="utf-8"))
    except Exception:
        return None
    for entry in entries:
        t = re.sub(r"[^a-z0-9]+", "", str(entry.get("title", "")).lower())
        if t and t == norm:
            fit = entry.get("fit") or {}
            if isinstance(fit.get("transposeSemitones"), int):
                return int(fit["transposeSemitones"])
    return None


def read_song_ini(song_dir: Path) -> dict[str, str]:
    ini_path = song_dir / "song.ini"
    out: dict[str, str] = {}
    if not ini_path.exists():
        return out
    for line in ini_path.read_text(encoding="utf-8", errors="replace").splitlines():
        m = re.match(r"^\s*([A-Za-z0-9_]+)\s*=\s*(.*)$", line)
        if m:
            out[m.group(1).strip()] = m.group(2).strip()
    return out


def extract_vocal_pitches(mid_path: Path, track_name: str = "PART VOCALS") -> list[int]:
    import mido

    mid = mido.MidiFile(str(mid_path))
    tr = next((t for t in mid.tracks if t.name == track_name), None)
    if tr is None:
        return []
    return [m.note for m in tr if m.type == "note_on" and m.velocity > 0 and 36 <= m.note <= 84]


def compute_outlier_ceiling(pitches: list[int]) -> int:
    import numpy as np

    if not pitches:
        return 84
    p95 = float(np.percentile(pitches, 95))
    return int(round(p95)) + 2


def fold_pitch_list(pitches: list[int], ceiling: int) -> list[int]:
    out = []
    for p in pitches:
        v = p
        while v > ceiling:
            v -= 12
        out.append(v)
    return out


def recommend_shift(pitches: list[int], low_midi: int, high_midi: int, fold_outliers: bool) -> tuple[int, float, int, int]:
    """Choose best shift in [-12, +12] maximizing coverage inside [low_midi, high_midi]
    with minimal absolute shift and comfortable centering."""
    if not pitches:
        return 0, 0.0, 0, 0
    eff = fold_pitch_list(pitches, compute_outlier_ceiling(pitches)) if fold_outliers else list(pitches)
    center = 0.5 * (low_midi + high_midi)
    best = None
    for s in range(-12, 13):
        shifted = [p + s for p in eff]
        in_range = sum(1 for p in shifted if low_midi <= p <= high_midi)
        cov = in_range / len(shifted)
        overflow = sum(max(0, p - high_midi) + max(0, low_midi - p) for p in shifted) / len(shifted)
        mean_dist = abs((sum(shifted) / len(shifted)) - center)
        # Rank: highest coverage, lowest overflow, smallest abs shift, closest to center
        key = (round(cov, 4), -round(overflow, 4), -abs(s), -round(mean_dist, 3))
        if best is None or key > best[0]:
            best = (key, s, cov * 100.0, min(shifted), max(shifted))
    assert best is not None
    return best[1], best[2], best[3], best[4]


def analyze_song(song_dir: Path, fold_outliers: bool | None) -> tuple[int, bool]:
    import numpy as np

    ini = read_song_ini(song_dir)
    title = ini.get("name", song_dir.name)
    is_auto = ini.get("auto_chart", "").lower() == "true"
    use_fold = is_auto if fold_outliers is None else fold_outliers

    low_midi, high_midi = load_voice_profile()
    pitches = extract_vocal_pitches(song_dir / "notes.mid")
    print(f"=== Song Analysis: {title} ({song_dir}) ===")
    print(f"  Voice profile range : {midi_to_name(low_midi)} .. {midi_to_name(high_midi)}")
    print(f"  Auto-charted        : {is_auto} (fold harmonic outliers: {use_fold})")

    if pitches:
        p05 = int(np.percentile(pitches, 5))
        med = int(np.median(pitches))
        p95 = int(np.percentile(pitches, 95))
        print(f"  Current PART VOCALS : {len(pitches)} notes | min={midi_to_name(min(pitches))} p05={midi_to_name(p05)} med={midi_to_name(med)} p95={midi_to_name(p95)} max={midi_to_name(max(pitches))}")
        cur_cov = sum(1 for p in pitches if low_midi <= p <= high_midi) / len(pitches) * 100.0
        print(f"  Current range fit   : {cur_cov:.1f}% inside {midi_to_name(low_midi)}..{midi_to_name(high_midi)}")

        c = Counter(pitches)
        outliers = sum(cnt for p, cnt in c.items() if p > compute_outlier_ceiling(pitches))
        if outliers:
            print(f"  Octave-up outliers  : {outliers} note(s) above {midi_to_name(compute_outlier_ceiling(pitches))}")

        calc_shift, calc_cov, lo_s, hi_s = recommend_shift(pitches, low_midi, high_midi, use_fold)
        print(f"  Computed best shift : {format_shift(calc_shift)} semitones -> {midi_to_name(lo_s)}..{midi_to_name(hi_s)} ({calc_cov:.1f}% coverage)")
    else:
        print("  WARNING: No PART VOCALS notes found in notes.mid.")
        calc_shift = 0

    vt_shift = lookup_profile_fit_report(title)
    if vt_shift is not None:
        print(f"  VocalTrainer saved  : {format_shift(vt_shift)} semitones (exact match in profile-fit-report.json)")
        return vt_shift, use_fold
    return calc_shift, use_fold


def shift_audio_stem(
    src_path: Path,
    dst_path: Path,
    tmp_dir: Path,
    semitones: int,
    use_formant: bool,
    ref_frames: int | None,
) -> tuple[str, float, int, int, float]:
    import numpy as np
    import soundfile as sf

    t0 = time.time()
    stem = src_path.stem
    in_wav = tmp_dir / f"{stem}.in.wav"
    out_wav = tmp_dir / f"{stem}.out.wav"

    r1 = subprocess.run(
        [str(FFMPEG_EXE), "-y", "-v", "error", "-i", str(src_path), "-c:a", "pcm_f32le", str(in_wav)],
        capture_output=True, text=True,
    )
    if r1.returncode != 0:
        raise RuntimeError(f"ffmpeg decode failed for {src_path.name}: {r1.stderr}")

    rb_cmd = [str(RUBBERBAND_EXE), "--fine"]
    if use_formant:
        rb_cmd.append("--formant")
    rb_cmd += ["--quiet", "--tempo", "1.00", f"--pitch={semitones}", str(in_wav), str(out_wav)]
    r2 = subprocess.run(rb_cmd, capture_output=True, text=True)
    if r2.returncode != 0:
        raise RuntimeError(f"rubberband failed for {src_path.name}: {r2.stderr or r2.stdout}")

    data, sr = sf.read(str(out_wav), dtype="float32", always_2d=True)
    raw_frames = len(data)
    raw_diff = 0
    if ref_frames is not None and src_path.stem.lower() != "preview":
        raw_diff = raw_frames - ref_frames
        if raw_frames > ref_frames:
            data = data[:ref_frames]
            sf.write(str(out_wav), data, sr, subtype="FLOAT")
        elif raw_frames < ref_frames:
            pad = np.zeros((ref_frames - raw_frames, data.shape[1]), dtype="float32")
            sf.write(str(out_wav), np.vstack([data, pad]), sr, subtype="FLOAT")

    ext = src_path.suffix.lower()
    if ext == ".ogg":
        enc_args = ["-c:a", "libvorbis", "-q:a", "6"]
    elif ext == ".opus":
        enc_args = ["-c:a", "libopus", "-b:a", "160k"]
    elif ext == ".mp3":
        enc_args = ["-c:a", "libmp3lame", "-q:a", "2"]
    elif ext == ".flac":
        enc_args = ["-c:a", "flac"]
    else:
        enc_args = ["-c:a", "pcm_s16le"]

    r3 = subprocess.run(
        [str(FFMPEG_EXE), "-y", "-v", "error", "-i", str(out_wav), *enc_args, str(dst_path)],
        capture_output=True, text=True,
    )
    if r3.returncode != 0:
        raise RuntimeError(f"ffmpeg encode failed for {dst_path.name}: {r3.stderr}")

    in_wav.unlink(missing_ok=True)
    out_wav.unlink(missing_ok=True)
    final_frames = sf.info(str(dst_path)).frames
    return src_path.name, round(time.time() - t0, 1), raw_diff, final_frames, round(dst_path.stat().st_size / 1e6, 2)


def transpose_midi(src_mid: Path, dst_mid: Path, semitones: int, fold_outliers: bool, shift_pro_keys: bool) -> None:
    import mido
    import numpy as np

    mid = mido.MidiFile(str(src_mid))
    lead_pitches = extract_vocal_pitches(src_mid, "PART VOCALS")
    lead_ceiling = compute_outlier_ceiling(lead_pitches) if (fold_outliers and lead_pitches) else 84

    for tr in mid.tracks:
        is_vocal = tr.name == "PART VOCALS" or tr.name.startswith("HARM")
        is_pro_keys = shift_pro_keys and tr.name.startswith("PART REAL_KEYS_")
        if not is_vocal and not is_pro_keys:
            continue

        if is_vocal:
            lo_bound, hi_bound = 36, 84
            hi_cut = (lead_ceiling + 4) if tr.name.startswith("HARM") else lead_ceiling
        else:
            lo_bound, hi_bound = 48, 72
            hi_cut = 72

        def map_pitch(orig_note: int) -> int:
            p = orig_note
            if is_vocal and fold_outliers:
                while p > hi_cut:
                    p -= 12
            p += semitones
            return max(lo_bound, min(hi_bound, p))

        active_map: dict[int, int] = {}
        shifted: list[int] = []
        for i, msg in enumerate(tr):
            if msg.type == "note_on" and msg.velocity > 0 and lo_bound <= msg.note <= hi_bound:
                npitch = map_pitch(msg.note)
                active_map[msg.note] = npitch
                tr[i] = msg.copy(note=npitch)
                shifted.append(npitch)
            elif (msg.type == "note_off" or (msg.type == "note_on" and msg.velocity == 0)) and lo_bound <= msg.note <= hi_bound:
                npitch = active_map.pop(msg.note, map_pitch(msg.note))
                tr[i] = msg.copy(note=npitch)
        if shifted:
            print(
                f"  MIDI {tr.name:14s}: {len(shifted)} notes shifted by {format_shift(semitones)} -> "
                f"{midi_to_name(min(shifted))}..{midi_to_name(max(shifted))} (med={midi_to_name(int(np.median(shifted)))})"
            )

    mid.save(str(dst_mid))


def verify_transposed(src_dir: Path, dst_dir: Path, semitones: int) -> None:
    import librosa
    import mido
    import numpy as np
    import soundfile as sf

    print("\n=== Verification Audit ===")
    # 1. Stem frame sync
    frames_by_stem = {}
    for p in sorted(dst_dir.iterdir()):
        if p.is_file() and p.suffix.lower() in AUDIO_EXTS and p.stem.lower() != "preview":
            frames_by_stem[p.name] = sf.info(str(p)).frames
    if len(set(frames_by_stem.values())) != 1:
        raise RuntimeError(f"Stem frame mismatch: {frames_by_stem}")
    print(f"  [OK] All {len(frames_by_stem)} audio stems match exact frame count: {next(iter(frames_by_stem.values()))}")

    # 2. Verify actual pitch shift & zero RMS timing lag on vocals stem (if present)
    orig_vox = next((src_dir / f"vocals{ext}" for ext in (".ogg", ".opus", ".wav", ".mp3") if (src_dir / f"vocals{ext}").exists()), None)
    new_vox = (dst_dir / orig_vox.name) if orig_vox else None
    if orig_vox and new_vox and new_vox.exists():
        # Find an active vocal window (~15s long)
        y_full, sr_f = librosa.load(str(orig_vox), sr=22050, mono=True)
        rms_f = librosa.feature.rms(y=y_full, hop_length=2205)[0]  # 0.1s frames
        peak = float(rms_f.max()) if len(rms_f) else 0.0
        active = np.flatnonzero(rms_f >= max(0.015, peak * 0.15))
        start_s = float(active[0]) * 0.1 if len(active) else 0.0
        dur_s = min(18.0, max(5.0, len(y_full) / sr_f - start_s))
        y0, sr = librosa.load(str(orig_vox), sr=22050, mono=True, offset=start_s, duration=dur_s)
        y1, _ = librosa.load(str(new_vox), sr=22050, mono=True, offset=start_s, duration=dur_s)

        r0 = librosa.feature.rms(y=y0, hop_length=128)[0]
        r1 = librosa.feature.rms(y=y1, hop_length=128)[0]
        cc = np.correlate(r0 - r0.mean(), r1 - r1.mean(), mode="full")
        lag_ms = (np.argmax(cc) - (len(r0) - 1)) * 128 / sr * 1000.0

        f0_0, v0, _ = librosa.pyin(y0, fmin=70, fmax=700, sr=sr, hop_length=512)
        f0_1, v1, _ = librosa.pyin(y1, fmin=70, fmax=700, sr=sr, hop_length=512)
        both = v0 & v1 & np.isfinite(f0_0) & np.isfinite(f0_1)
        if both.sum() >= 20:
            meas_shift = float(np.median(12.0 * np.log2(f0_1[both] / f0_0[both])))
            print(f"  [OK] Vocals RMS lag={lag_ms:+.2f} ms | measured pitch shift={meas_shift:+.2f} semitones (target {semitones:+d}, n={int(both.sum())})")
            if abs(lag_ms) > 30.0:
                raise RuntimeError(f"Timing lag too large: {lag_ms:+.2f} ms")
            if abs(meas_shift - semitones) > 0.5:
                raise RuntimeError(f"Measured shift {meas_shift:+.2f} does not match target {semitones:+d}")
        else:
            print(f"  [OK] Vocals RMS lag={lag_ms:+.2f} ms (too few overlapping pyin frames for F0 check)")

    # 3. Verify MIDI integrity & voice-profile fit
    low_midi, high_midi = load_voice_profile()
    mid = mido.MidiFile(str(dst_dir / "notes.mid"))
    for tr in mid.tracks:
        if tr.name != "PART VOCALS" and not tr.name.startswith("HARM"):
            continue
        t = 0
        active = {}
        viol = 0
        vnotes = []
        lyrs = []
        for m in tr:
            t += m.time
            if m.type == "note_on" and m.velocity > 0 and m.note not in (105, 106, 116):
                if m.note in active:
                    viol += 1
                active[m.note] = t
            elif (m.type == "note_off" or (m.type == "note_on" and m.velocity == 0)) and m.note not in (105, 106, 116):
                if m.note in active:
                    st = active.pop(m.note)
                    if t == st:
                        viol += 1
                    vnotes.append((st, t, m.note))
            elif m.type == "lyrics":
                lyrs.append((t, m.text))
        nstarts = {s for s, _, _ in vnotes}
        unm = [x for x in lyrs if x[0] not in nstarts]
        perc96 = [x for x in vnotes if x[2] in (96, 97)]
        if unm or viol or perc96:
            raise RuntimeError(f"MIDI integrity failure in {tr.name}: unmatched={len(unm)}, viol={viol}, perc96={len(perc96)}")
        pitches = [n for _, _, n in vnotes if 36 <= n <= 84]
        cov = (sum(1 for p in pitches if low_midi <= p <= high_midi) / len(pitches) * 100.0) if pitches else 0.0
        extra = f" | profile_fit={cov:.1f}% in {midi_to_name(low_midi)}..{midi_to_name(high_midi)}" if tr.name == "PART VOCALS" else ""
        print(f"  [OK] {tr.name:12s}: {len(vnotes)} notes / {len(lyrs)} lyrics | unmatched=0 | viol=0 | perc96=0{extra}")


def main() -> int:
    parser = argparse.ArgumentParser(description="Transpose a YARG / Clone Hero custom song folder using Rubber Band 4.0.")
    parser.add_argument("--song-dir", required=True, help="Source YARG / Clone Hero song folder")
    parser.add_argument("--semitones", type=int, default=None, help="Explicit semitone shift (e.g. -4, +2)")
    parser.add_argument("--auto-fit", action="store_true", help="Auto-pick shift to fit VocalTrainer voice-profile.json")
    parser.add_argument("--analyze", action="store_true", help="Dry-run analysis of vocal pitch range and recommended shift")
    parser.add_argument("--output-dir", default=None, help="Destination folder (defaults to sibling '<Song> (<shift>)')")
    parser.add_argument("--name", default=None, help="Custom song name in song.ini (defaults to '<Name> (<shift>)')")
    parser.add_argument("--fold-outliers", dest="fold_outliers", action="store_true", default=None, help="Fold isolated harmonic octave-up spikes in vocals")
    parser.add_argument("--no-fold-outliers", dest="fold_outliers", action="store_false", help="Disable vocal harmonic outlier folding")
    parser.add_argument("--shift-pro-keys", action="store_true", help="Also transpose PART REAL_KEYS_* MIDI tracks")
    args = parser.parse_args()

    src_dir = Path(args.song_dir).expanduser().resolve()
    if not src_dir.is_dir() or not (src_dir / "notes.mid").exists():
        print(f"ERROR: Valid song folder with notes.mid not found at {src_dir}", file=sys.stderr)
        return 1

    rec_shift, use_fold = analyze_song(src_dir, args.fold_outliers)
    if args.analyze:
        return 0

    if args.semitones is not None:
        semitones = args.semitones
    elif args.auto_fit:
        semitones = rec_shift
    else:
        print("ERROR: Specify --semitones <int>, --auto-fit, or --analyze.", file=sys.stderr)
        return 1

    if semitones == 0:
        print("Target shift is 0 semitones — song already fits as-is; no copy created.")
        return 0
    if not (-12 <= semitones <= 12):
        print(f"ERROR: Semitones must be between -12 and +12 (got {semitones}).", file=sys.stderr)
        return 1
    if not RUBBERBAND_EXE.exists():
        print(f"ERROR: Rubber Band executable not found at {RUBBERBAND_EXE}", file=sys.stderr)
        return 1
    if not FFMPEG_EXE.exists():
        print(f"ERROR: FFmpeg executable not found at {FFMPEG_EXE}", file=sys.stderr)
        return 1

    shift_label = format_shift(semitones)
    dst_dir = Path(args.output_dir).expanduser().resolve() if args.output_dir else src_dir.parent / f"{src_dir.name} ({shift_label})"
    if dst_dir == src_dir:
        print("ERROR: Destination folder equals source folder; choose a new folder to preserve the original.", file=sys.stderr)
        return 1
    dst_dir.mkdir(parents=True, exist_ok=True)

    import soundfile as sf

    # Determine reference frame count (prefer drums.ogg, else first audio stem)
    audio_files = sorted(p for p in src_dir.iterdir() if p.is_file() and p.suffix.lower() in AUDIO_EXTS)
    ref_file = next((p for p in audio_files if p.stem.lower().startswith("drums")), audio_files[0] if audio_files else None)
    ref_frames = sf.info(str(ref_file)).frames if ref_file else None

    print(f"\n=== Transposing '{src_dir.name}' by {shift_label} semitones -> {dst_dir} ===")
    shift_jobs: list[tuple[Path, Path, bool]] = []
    for item in sorted(src_dir.iterdir()):
        if not item.is_file():
            continue
        if item.name.lower() in {"notes.mid", "song.ini"}:
            continue
        dst_item = dst_dir / item.name
        if item.suffix.lower() in AUDIO_EXTS:
            stem_low = item.stem.lower()
            if stem_low.startswith(UNSHIFTED_STEM_PREFIXES):
                shutil.copy2(item, dst_item)
                print(f"  [COPY unshifted] {item.name}")
            else:
                use_formant = stem_low.startswith(FORMANT_STEM_PREFIXES)
                shift_jobs.append((item, dst_item, use_formant))
        else:
            shutil.copy2(item, dst_item)

    t_all = time.time()
    with tempfile.TemporaryDirectory(prefix="yarg_transpose_") as tmpdir:
        tmp = Path(tmpdir)
        with ThreadPoolExecutor(max_workers=min(6, max(1, len(shift_jobs)))) as ex:
            futs = [
                ex.submit(shift_audio_stem, src_p, dst_p, tmp, semitones, fmt, ref_frames)
                for src_p, dst_p, fmt in shift_jobs
            ]
            for fut in as_completed(futs):
                fname, dt, rdiff, fframes, mb = fut.result()
                print(f"  [SHIFT {shift_label}] {fname:14s}: {dt:4.1f}s | rb_diff={rdiff:+d} -> frames={fframes} | {mb} MB", flush=True)
    print(f"  Finished {len(shift_jobs)} stem(s) in {time.time() - t_all:.1f}s")

    transpose_midi(src_dir / "notes.mid", dst_dir / "notes.mid", semitones, use_fold, args.shift_pro_keys)

    # Update song.ini cleanly
    ini_path = src_dir / "song.ini"
    if ini_path.exists():
        ini = read_song_ini(src_dir)
        orig_name = ini.get("name", src_dir.name)
        orig_charter = ini.get("charter", "STRUM")
        new_name = args.name if args.name else f"{orig_name} ({shift_label})"
        if orig_charter.strip() == "Gold Standard":
            new_charter = f"Gold Standard ({shift_label})"
        else:
            new_charter = f"{orig_charter} (Transposed {shift_label})"
        out_lines = []
        for line in ini_path.read_text(encoding="utf-8", errors="replace").splitlines():
            if re.match(r"^\s*name\s*=", line):
                out_lines.append(f"name = {new_name}")
            elif re.match(r"^\s*charter\s*=", line):
                out_lines.append(f"charter = {new_charter}")
            else:
                out_lines.append(line)
        (dst_dir / "song.ini").write_text("\n".join(out_lines) + "\n", encoding="utf-8")

    verify_transposed(src_dir, dst_dir, semitones)
    print(f"\n[DONE] Ready in YARG: {dst_dir}")
    print("       Click Settings -> Open Song Folder Manager -> Refresh All Caches in YARG.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
