#!/usr/bin/env python3
"""Reusable Pitch-Guided pYIN Viterbi DP Aligner for Sheet-Music High-Fidelity YARG Vocals.

Aligns exact sheet-music vocal phrases [(start_sec, end_sec, midi_pitch, lyric), ...]
against vocals.ogg pYIN F0 and RMS envelopes so real singer rubato, ritardando endings,
and Harmonix-calibrated breathing gaps lock cleanly to audio while preserving 100% of
official sheet-music pitches, syllable hyphens, and melisma slide ('+') markers.
"""

from __future__ import annotations

import math
import mido
import numpy as np


def build_tempo_converters(mid: mido.MidiFile):
    """Return (tick_to_sec, sec_to_tick) exact tempo-map converters for a MIDI file."""
    tpb = mid.ticks_per_beat
    tempo_evs = []
    t = 0
    for msg in mid.tracks[0]:
        t += msg.time
        if msg.type == "set_tempo":
            tempo_evs.append((t, msg.tempo))
    if not tempo_evs:
        tempo_evs = [(0, 500000)]

    def tick_to_sec(tk: int) -> float:
        sec = 0.0
        lt = 0
        cur = tempo_evs[0][1]
        for tt, tp in tempo_evs:
            if tt >= tk:
                break
            sec += (tt - lt) / tpb * (cur / 1e6)
            lt = tt
            cur = tp
        sec += (tk - lt) / tpb * (cur / 1e6)
        return sec

    def sec_to_tick(target_sec: float) -> int:
        if target_sec <= 0.0:
            return 0
        sec = 0.0
        lt = 0
        cur = tempo_evs[0][1]
        for tt, tp in tempo_evs[1:]:
            seg_sec = (tt - lt) / tpb * (cur / 1e6)
            if sec + seg_sec >= target_sec:
                return int(round(lt + (target_sec - sec) / (cur / 1e6) * tpb))
            sec += seg_sec
            lt = tt
            cur = tp
        return int(round(lt + (target_sec - sec) / (cur / 1e6) * tpb))

    return tick_to_sec, sec_to_tick


def extract_vocals_pyin(vocals_ogg_path: str, hop_length: int = 256):
    """Load vocals.ogg and extract (times, midi_f0, rms, dt) for DP alignment & benchmarking."""
    import librosa
    import soundfile as sf

    y, sr = sf.read(vocals_ogg_path, always_2d=True)
    ym = y.mean(axis=1)
    f0, _, _ = librosa.pyin(
        ym,
        fmin=librosa.note_to_hz("C2"),
        fmax=librosa.note_to_hz("C6"),
        sr=sr,
        hop_length=hop_length,
    )
    times = librosa.frames_to_time(np.arange(len(f0)), sr=sr, hop_length=hop_length)
    dt = hop_length / sr
    rms = librosa.feature.rms(y=ym, hop_length=hop_length)[0]
    mf0 = np.where(np.isfinite(f0), librosa.hz_to_midi(f0), np.nan)
    return times, mf0, rms, dt


def align_phrase_notes_dp(
    phrase_notes: list[tuple[float, float, int, str]],
    times: np.ndarray,
    mf0: np.ndarray,
    rms: np.ndarray,
    dt: float,
    max_shift_sec: float = 0.55,
    word_gap_sec: float = 0.095,
    syll_gap_sec: float = 0.040,
) -> list[tuple[float, float, int, str]]:
    """Monotonic Viterbi DP aligning sheet-music notes to vocals.ogg pYIN + RMS."""
    n = len(phrase_notes)
    if n == 0:
        return []

    p_lo = max(0.0, phrase_notes[0][0] - max_shift_sec - 0.3)
    p_hi = min(float(times[-1]), phrase_notes[-1][1] + max_shift_sec + 0.5)
    pmask = (times >= p_lo) & (times <= p_hi)
    p_rms_p90 = float(np.percentile(rms[pmask], 90)) if pmask.any() else 0.05
    rms_floor = max(0.012, 0.14 * p_rms_p90)

    step = 2
    n_frames = len(times)
    cand_starts = []
    for s0, s1, pitch, lyr in phrase_notes:
        lo_t = max(0.0, s0 - max_shift_sec)
        hi_t = min(float(times[-1]) - 0.08, s0 + max_shift_sec)
        f_lo = int(np.searchsorted(times, lo_t))
        f_hi = int(np.searchsorted(times, hi_t))
        cand_starts.append(list(range(f_lo, max(f_lo + 1, f_hi + 1), step)))

    def note_window_score(start_f: int, dur_sec: float, pitch: int, ref_s0: float) -> float:
        dur_f = max(4, int(round(dur_sec / dt)))
        eval_f = max(4, min(dur_f, int(round(min(dur_sec * 0.85, 0.45) / dt))))
        end_f = min(n_frames, start_f + eval_f)
        if end_f <= start_f + 1:
            return -50.0
        seg_f0 = mf0[start_f:end_f]
        seg_rms = rms[start_f:end_f]
        mean_rms = float(np.mean(seg_rms))
        if mean_rms < rms_floor * 0.5:
            return -12.0 - 4.0 * abs(float(times[start_f]) - ref_s0)

        voiced = np.isfinite(seg_f0)
        if voiced.any():
            errs = np.abs(seg_f0[voiced] - pitch)
            w = seg_rms[voiced] + 1e-6
            med_err = float(np.average(np.minimum(errs, 6.0), weights=w))
            pitch_sc = 3.0 * math.exp(-0.5 * (med_err / 0.75) ** 2) - 0.8 * max(0.0, med_err - 1.0)
            pitch_sc *= 0.4 + 0.6 * float(np.mean(voiced))
        else:
            pitch_sc = -0.8

        rms_sc = 1.2 * min(1.0, mean_rms / max(1e-5, p_rms_p90 * 0.65))
        atk_sc = 0.0
        if start_f >= 3:
            prev_rms = float(np.mean(rms[start_f - 3 : start_f]))
            if mean_rms > prev_rms * 1.15:
                atk_sc += 0.35
            prev_f0 = mf0[start_f - 3 : start_f]
            if np.isfinite(prev_f0).any() and abs(float(np.nanmedian(prev_f0)) - pitch) >= 0.8:
                atk_sc += 0.45
        shift = float(times[start_f]) - ref_s0
        return pitch_sc + rms_sc + atk_sc - 0.9 * (shift ** 2)

    dp = []
    back = []
    for i in range(n):
        s0, s1, pitch, lyr = phrase_notes[i]
        dur = max(0.08, s1 - s0)
        cands = cand_starts[i]
        cur_dp = np.full(len(cands), -1e9, dtype=np.float64)
        cur_bk = np.full(len(cands), -1, dtype=np.int32)
        u_scores = [note_window_score(f, dur, pitch, s0) for f in cands]

        if i == 0:
            for j, us in enumerate(u_scores):
                cur_dp[j] = us
        else:
            prev_cands = cand_starts[i - 1]
            prev_dp = dp[i - 1]
            prev_s0 = phrase_notes[i - 1][0]
            nom_ioi = max(0.07, s0 - prev_s0)
            min_ioi = max(0.065, min(0.11, nom_ioi * 0.42))
            max_ioi = max(nom_ioi * 2.1, nom_ioi + 0.55)
            for j, f_cur in enumerate(cands):
                t_cur = float(times[f_cur])
                best_v = -1e9
                best_k = -1
                for k, f_prev in enumerate(prev_cands):
                    if prev_dp[k] < -1e8:
                        continue
                    ioi = t_cur - float(times[f_prev])
                    if ioi < min_ioi or ioi > max_ioi:
                        continue
                    ratio = (ioi - nom_ioi) / max(0.18, nom_ioi)
                    sh_prev = float(times[f_prev]) - prev_s0
                    sh_cur = t_cur - s0
                    trans = -1.8 * (ratio ** 2) - 3.5 * ((sh_cur - sh_prev) ** 2)
                    v = prev_dp[k] + trans + u_scores[j]
                    if v > best_v:
                        best_v = v
                        best_k = k
                cur_dp[j] = best_v
                cur_bk[j] = best_k
        dp.append(cur_dp)
        back.append(cur_bk)

    best_idx = int(np.argmax(dp[-1]))
    chosen_starts = [0] * n
    cur = best_idx
    for i in range(n - 1, -1, -1):
        chosen_starts[i] = cand_starts[i][cur] if cur >= 0 else cand_starts[i][len(cand_starts[i]) // 2]
        cur = int(back[i][cur]) if cur >= 0 else -1

    aligned = []
    for i, (s0, s1, pitch, lyr) in enumerate(phrase_notes):
        ns0 = float(times[chosen_starts[i]])
        nom_dur = max(0.08, s1 - s0)
        if i + 1 < n:
            next_ns0 = float(times[chosen_starts[i + 1]])
            is_conn = lyr.endswith("-") or phrase_notes[i + 1][3] == "+"
            min_gap = syll_gap_sec if is_conn else word_gap_sec
            max_end = max(ns0 + 0.060, next_ns0 - min_gap)
        else:
            max_end = min(float(times[-1]) - 0.05, ns0 + max(nom_dur * 1.35, nom_dur + 0.40))

        min_end = min(max_end, ns0 + min(0.11, nom_dur * 0.55))
        f_start = chosen_starts[i]
        f_min = int(np.searchsorted(times, min_end))
        f_max = int(np.searchsorted(times, max_end))
        core_hi = min(n_frames, max(f_min + 2, f_start + int(round(min(nom_dur, 0.35) / dt))))
        core_rms = float(np.max(rms[f_start:core_hi])) if core_hi > f_start else p_rms_p90
        cut_rms = max(rms_floor * 0.85, core_rms * 0.20)

        end_f = f_max
        low_streak = 0
        offpitch_streak = 0
        for f in range(max(f_start + 3, f_min), f_max):
            low_streak = (low_streak + 1) if rms[f] < cut_rms else 0
            offpitch_streak = (offpitch_streak + 1) if (np.isfinite(mf0[f]) and abs(mf0[f] - pitch) >= 2.0) else 0
            if low_streak >= 3:
                end_f = max(f_min, f - 2)
                break
            if offpitch_streak >= 6 and (float(times[f]) - ns0) >= min(0.35, nom_dur * 0.6):
                end_f = max(f_min, f - 5)
                break

        ns1 = max(ns0 + 0.060, min(float(times[min(end_f, n_frames - 1)]), max_end))
        aligned.append((ns0, ns1, max(36, min(84, int(pitch))), lyr))
    return aligned


def build_vocal_midi_track(
    track_name: str,
    aligned_phrases: list[list[tuple[float, float, int, str]]],
    sec_to_tick,
) -> mido.MidiTrack:
    """Build a strict monotonic, zero-overlap, perc96-free PART VOCALS or HARM1 track."""
    evs = []
    prev_p_end = -1
    for al in aligned_phrases:
        if not al:
            continue
        p_start = max(prev_p_end + 1, sec_to_tick(al[0][0]) - 20)
        p_end = sec_to_tick(al[-1][1]) + 20
        if p_end <= p_start:
            p_end = p_start + 60
        evs.append((p_start, 2, mido.Message("note_on", note=105, velocity=100, channel=0, time=0)))
        evs.append((p_end, 0, mido.Message("note_off", note=105, velocity=0, channel=0, time=0)))
        prev_n_end = p_start - 1
        for s0, s1, pitch, lyr in al:
            tk0 = max(prev_n_end + 1, sec_to_tick(s0))
            tk1 = max(tk0 + 30, sec_to_tick(s1))
            if tk1 > p_end - 5:
                p_end = tk1 + 20
                evs[-1] = (p_end, 0, mido.Message("note_off", note=105, velocity=0, channel=0, time=0))
            # Never emit vocal percussion note 96/97 — strict pitched range 36..84
            pitch_c = max(36, min(84, int(pitch)))
            evs.append((tk0, 3, mido.MetaMessage("lyrics", text=lyr, time=0)))
            evs.append((tk0, 4, mido.Message("note_on", note=pitch_c, velocity=100, channel=0, time=0)))
            evs.append((tk1, 1, mido.Message("note_off", note=pitch_c, velocity=0, channel=0, time=0)))
            prev_n_end = tk1
        prev_p_end = p_end

    evs.sort(key=lambda x: (x[0], x[1]))
    tr = mido.MidiTrack()
    tr.append(mido.MetaMessage("track_name", name=track_name, time=0))
    cur_t = 0
    for tk, _, msg in evs:
        msg.time = max(0, tk - cur_t)
        tr.append(msg)
        cur_t = tk
    tr.append(mido.MetaMessage("end_of_track", time=0))
    return tr


def benchmark_vocals_pyin(
    notes_flat: list[tuple[float, float, int, str]],
    times: np.ndarray,
    mf0: np.ndarray,
    rms: np.ndarray,
):
    """Return (voiced_count, med_err_st, pct_le_05, pct_ge_125, diff_list) vs vocals.ogg pYIN."""
    errs = []
    diffs = []
    for s0, s1, p, lyr in notes_flat:
        m = (times >= s0) & (times <= s1) & np.isfinite(mf0)
        if m.any():
            w = rms[m] + 1e-6
            vals = mf0[m]
            idx = np.argsort(vals)
            cdf = np.cumsum(w[idx]) / np.sum(w)
            med = float(vals[idx[np.searchsorted(cdf, 0.5)]])
            e = abs(p - med)
            errs.append(e)
            if e >= 1.25:
                diffs.append((s0, s1, lyr, p, med, e))
    arr = np.array(errs) if errs else np.array([0.0])
    return (
        len(errs),
        float(np.median(arr)),
        float(np.mean(arr <= 0.5) * 100.0),
        float(np.mean(arr >= 1.25) * 100.0),
        diffs,
    )
