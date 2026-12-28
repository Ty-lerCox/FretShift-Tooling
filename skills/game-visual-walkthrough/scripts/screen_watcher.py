import argparse
import ctypes
import json
import os
import signal
import subprocess
import sys
import time
from ctypes import wintypes

import cv2
import numpy as np
from PIL import ImageGrab

CACHE_DIR = r"C:\Users\tycox\.gemini\antigravity\brain\game_watch_cache"
PID_FILE = os.path.join(CACHE_DIR, "watcher.pid")
STATE_FILE = os.path.join(CACHE_DIR, "state.json")
LATEST_JPG = os.path.join(CACHE_DIR, "latest.jpg")

user32 = ctypes.WinDLL("user32", use_last_error=True)


class RECT(ctypes.Structure):
    _fields_ = [
        ("left", wintypes.LONG),
        ("top", wintypes.LONG),
        ("right", wintypes.LONG),
        ("bottom", wintypes.LONG),
    ]


def get_foreground_info():
    hwnd = user32.GetForegroundWindow()
    r = RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    buf = ctypes.create_unicode_buffer(256)
    user32.GetWindowTextW(hwnd, buf, 256)
    return hwnd, buf.value, (r.left, r.top, r.right, r.bottom)


def is_pid_alive(pid: int) -> bool:
    try:
        out = subprocess.check_output(
            ["tasklist", "/FI", f"PID eq {pid}", "/NH"],
            text=True,
            stderr=subprocess.DEVNULL,
        )
        return str(pid) in out
    except Exception:
        return False


def stop_watcher() -> None:
    if not os.path.exists(PID_FILE):
        print("Watcher not running (no pid file).")
        return
    try:
        with open(PID_FILE, "r", encoding="utf-8") as f:
            pid = int(f.read().strip())
        if is_pid_alive(pid):
            subprocess.run(["taskkill", "/F", "/PID", str(pid)], capture_output=True)
            print(f"Stopped watcher PID {pid}.")
        else:
            print(f"Watcher PID {pid} already exited.")
    except Exception as e:
        print(f"Stop error: {e}")
    finally:
        try:
            os.remove(PID_FILE)
        except OSError:
            pass


def run_loop(interval: float, keep: int, width: int, height: int, diff_thresh: float) -> None:
    os.makedirs(CACHE_DIR, exist_ok=True)
    with open(PID_FILE, "w", encoding="utf-8") as f:
        f.write(str(os.getpid()))

    running = True

    def handle_sig(_signum, _frame):
        nonlocal running
        running = False

    signal.signal(signal.SIGTERM, handle_sig)
    signal.signal(signal.SIGINT, handle_sig)

    prev_thumb = None
    seq = 0

    while running:
        t0 = time.perf_counter()
        try:
            _, title, (l, t, r, b) = get_foreground_info()
            w, h = r - l, b - t
            if w >= 800 and h >= 600:
                pil_img = ImageGrab.grab(bbox=(l, t, r, b), all_screens=True)
            else:
                pil_img = ImageGrab.grab(bbox=(0, 0, 3840, 2160))

            arr_rgb = np.asarray(pil_img)
            arr_bgr = cv2.cvtColor(arr_rgb, cv2.COLOR_RGB2BGR)
            small = cv2.resize(arr_bgr, (width, height), interpolation=cv2.INTER_AREA)
            thumb = cv2.resize(cv2.cvtColor(small, cv2.COLOR_BGR2GRAY), (64, 36))

            diff_score = 999.0 if prev_thumb is None else float(np.mean(cv2.absdiff(thumb, prev_thumb)))
            if diff_score >= diff_thresh or not os.path.exists(LATEST_JPG):
                # Rotate rolling history: frame_3 -> frame_4, etc.
                for idx in range(keep - 1, 1, -1):
                    src_p = os.path.join(CACHE_DIR, f"frame_{idx - 1}.jpg")
                    dst_p = os.path.join(CACHE_DIR, f"frame_{idx}.jpg")
                    if os.path.exists(src_p):
                        os.replace(src_p, dst_p)
                if os.path.exists(LATEST_JPG) and keep >= 2:
                    os.replace(LATEST_JPG, os.path.join(CACHE_DIR, "frame_1.jpg"))

                tmp_jpg = os.path.join(CACHE_DIR, "latest.tmp.jpg")
                cv2.imwrite(tmp_jpg, small, [int(cv2.IMWRITE_JPEG_QUALITY), 82])
                os.replace(tmp_jpg, LATEST_JPG)
                prev_thumb = thumb
                seq += 1

                state = {
                    "pid": os.getpid(),
                    "seq": seq,
                    "timestamp": time.strftime("%Y-%m-%d %H:%M:%S"),
                    "window": title,
                    "source_size": [w, h],
                    "capture_size": [width, height],
                    "diff_score": round(diff_score, 2),
                }
                tmp_state = STATE_FILE + ".tmp"
                with open(tmp_state, "w", encoding="utf-8") as sf:
                    json.dump(state, sf)
                os.replace(tmp_state, STATE_FILE)
        except Exception:
            pass

        elapsed = time.perf_counter() - t0
        time.sleep(max(0.2, interval - elapsed))

    try:
        os.remove(PID_FILE)
    except OSError:
        pass


def main():
    p = argparse.ArgumentParser()
    sub = p.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("start")
    s.add_argument("--interval", type=float, default=1.5)
    s.add_argument("--keep", type=int, default=5)
    s.add_argument("--width", type=int, default=1280)
    s.add_argument("--height", type=int, default=720)
    s.add_argument("--diff", type=float, default=1.8)
    sub.add_parser("run").add_argument("--interval", type=float, default=1.5)
    sub.add_parser("stop")
    sub.add_parser("status")

    args = p.parse_args()
    if args.cmd == "stop":
        stop_watcher()
    elif args.cmd == "status":
        alive = False
        pid = None
        if os.path.exists(PID_FILE):
            with open(PID_FILE, "r", encoding="utf-8") as f:
                pid = int(f.read().strip())
            alive = is_pid_alive(pid)
        state = {}
        if os.path.exists(STATE_FILE):
            with open(STATE_FILE, "r", encoding="utf-8") as f:
                state = json.load(f)
        print(json.dumps({"alive": alive, "pid": pid, "state": state}, indent=2))
    elif args.cmd == "start":
        if os.path.exists(PID_FILE):
            try:
                with open(PID_FILE, "r", encoding="utf-8") as f:
                    old_pid = int(f.read().strip())
                if is_pid_alive(old_pid):
                    print(f"Already running PID {old_pid}")
                    return
            except Exception:
                pass
        os.makedirs(CACHE_DIR, exist_ok=True)
        flags = 0x00000008 | 0x00000200  # DETACHED_PROCESS | CREATE_NEW_PROCESS_GROUP
        proc = subprocess.Popen(
            [
                sys.executable,
                os.path.abspath(__file__),
                "run",
                "--interval",
                str(args.interval),
            ],
            creationflags=flags,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            stdin=subprocess.DEVNULL,
        )
        time.sleep(1.0)
        print(f"Started screen_watcher PID {proc.pid} -> {LATEST_JPG}")
    elif args.cmd == "run":
        run_loop(args.interval, 5, 1280, 720, 1.8)


if __name__ == "__main__":
    main()
