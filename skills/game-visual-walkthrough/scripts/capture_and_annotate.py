import argparse, ctypes, os
from ctypes import wintypes
from PIL import Image, ImageDraw, ImageGrab


def capture(out_path: str, width: int = 1280, height: int = 720, quality: int = 85) -> None:
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    user32 = ctypes.WinDLL("user32", use_last_error=True)

    class RECT(ctypes.Structure):
        _fields_ = [
            ("left", wintypes.LONG),
            ("top", wintypes.LONG),
            ("right", wintypes.LONG),
            ("bottom", wintypes.LONG),
        ]

    hwnd = user32.GetForegroundWindow()
    r = RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    if r.right - r.left >= 800 and r.bottom - r.top >= 600:
        img = ImageGrab.grab(bbox=(r.left, r.top, r.right, r.bottom), all_screens=True)
    else:
        img = ImageGrab.grab(bbox=(0, 0, 3840, 2160))

    img = img.convert("RGB").resize((width, height), Image.Resampling.LANCZOS)
    img.save(out_path, quality=quality)
    print(f"Captured {out_path} ({width}x{height})")


def annotate(in_path: str, out_path: str, x: int, y: int, r: int = 36, label: str = "") -> None:
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    img = Image.open(in_path).convert("RGB")
    draw = ImageDraw.Draw(img)
    stroke = max(4, r // 7)
    draw.ellipse((x - r, y - r, x + r, y + r), outline=(255, 40, 40), width=stroke)
    if label:
        tx, ty = x + r + 10, max(10, y - 14)
        bbox = draw.textbbox((tx, ty), label)
        draw.rectangle((bbox[0] - 6, bbox[1] - 4, bbox[2] + 6, bbox[3] + 4), fill=(20, 20, 20))
        draw.text((tx, ty), label, fill=(255, 230, 80))
    img.save(out_path, quality=90)
    print(f"Annotated {out_path}")


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    sub = p.add_subparsers(dest="cmd", required=True)
    c = sub.add_parser("capture")
    c.add_argument("--out", required=True)
    c.add_argument("--width", type=int, default=1280)
    c.add_argument("--height", type=int, default=720)
    a = sub.add_parser("annotate")
    a.add_argument("--in", dest="src", required=True)
    a.add_argument("--out", required=True)
    a.add_argument("--x", type=int, required=True)
    a.add_argument("--y", type=int, required=True)
    a.add_argument("--r", type=int, default=36)
    a.add_argument("--label", default="")
    args = p.parse_args()
    if args.cmd == "capture":
        capture(args.out, args.width, args.height)
    else:
        annotate(args.src, args.out, args.x, args.y, args.r, args.label)
