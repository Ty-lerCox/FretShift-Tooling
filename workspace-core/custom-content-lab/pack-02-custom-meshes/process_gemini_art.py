"""
Converts & upscales all 9 Gemini-generated assets from the conversation artifact folder
into exact Pack #2 specifications inside pack-02-custom-meshes:
  1. 4 Stage Noir Era Venue Backdrops -> exact 1920x1080 lossless PNGs in venues/
  2. 5 Gemini 2K PBR Albedo sheets    -> exact 2048x2048 lossless PNGs in textures/
  3. 5 Derived 2K Sobel Normal Maps   -> exact 2048x2048 tangent-space normal PNGs in textures/
"""

import os
import numpy as np
from PIL import Image, ImageFilter

BRAIN = r"C:\Users\tycox\.gemini\antigravity\brain\9a89c2e1-1ff1-4959-ad22-7178211238c4"
PACK = r"C:\Dev\YARG-Workspace\custom-content-lab\pack-02-custom-meshes"
VENUES_DIR = os.path.join(PACK, "venues")
TEX_DIR = os.path.join(PACK, "textures")
os.makedirs(VENUES_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)

VENUES = [
    ("venue_era1_basement_dive_1798498886360.jpg", "venue_era1_basement_dive.png"),
    ("venue_era2_neon_indie_club_1798498880297.jpg", "venue_era2_neon_indie_club.png"),
    ("venue_era3_festival_truss_arena_1798498885817.jpg", "venue_era3_festival_truss_arena.png"),
    ("venue_era4_obsidian_stadium_1798498877714.jpg", "venue_era4_obsidian_stadium.png"),
]

PBR_ALBEDOS = [
    ("flying_v_obsidian_molten_albedo_1798498877594.jpg", "flying_v_obsidian_molten", 2.2),
    ("explorer_gunmetal_carbon_albedo_final_1798498907277.jpg", "explorer_gunmetal_carbon", 2.4),
    ("semihollow_honey_spruce_albedo_v2_1798498892508.jpg", "semihollow_honey_spruce", 1.8),
    ("bass_midnight_swamp_ash_albedo_1798498881483.jpg", "bass_midnight_swamp_ash", 2.6),
    ("tortoise_celluloid_albedo_1798498879337.jpg", "tortoise_celluloid", 1.2),
]


def fit_16_9(im: Image.Image, target_w=1920, target_h=1080) -> Image.Image:
    im = im.convert("RGB")
    sw, sh = im.size
    target_ratio = target_w / target_h
    src_ratio = sw / sh
    if abs(src_ratio - target_ratio) > 0.01:
        if src_ratio > target_ratio:
            new_w = int(round(sh * target_ratio))
            x0 = (sw - new_w) // 2
            im = im.crop((x0, 0, x0 + new_w, sh))
        else:
            new_h = int(round(sw / target_ratio))
            y0 = (sh - new_h) // 2
            im = im.crop((0, y0, sw, y0 + new_h))
    out = im.resize((target_w, target_h), Image.Resampling.LANCZOS)
    out = out.filter(ImageFilter.UnsharpMask(radius=1.1, percent=65, threshold=2))
    return out


def sobel_normal_map(rgb_im: Image.Image, strength: float = 2.0) -> Image.Image:
    gray = np.asarray(rgb_im.convert("L"), dtype=np.float32) / 255.0
    # Periodic wrap padding for seamless normal calculation
    p = np.pad(gray, 1, mode="wrap")
    dx = (
        (p[:-2, 2:] + 2.0 * p[1:-1, 2:] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[1:-1, :-2] + p[2:, :-2])
    ) * strength
    dy = (
        (p[2:, :-2] + 2.0 * p[2:, 1:-1] + p[2:, 2:])
        - (p[:-2, :-2] + 2.0 * p[:-2, 1:-1] + p[:-2, 2:])
    ) * strength
    nx = -dx
    ny = dy  # OpenGL / Unity +Y tangent normal convention
    nz = np.ones_like(gray)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx /= norm
    ny /= norm
    nz /= norm
    out = np.stack([
        np.clip((nx * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((ny * 0.5 + 0.5) * 255.0, 0, 255),
        np.clip((nz * 0.5 + 0.5) * 255.0, 0, 255),
    ], axis=-1).astype(np.uint8)
    return Image.fromarray(out, mode="RGB")


def main():
    print("=== Processing 4 Stage Noir Era Venue Backdrops (1920x1080 PNG) ===")
    for src_name, dst_name in VENUES:
        src_path = os.path.join(BRAIN, src_name)
        dst_path = os.path.join(VENUES_DIR, dst_name)
        im = Image.open(src_path)
        src_sz = im.size
        out = fit_16_9(im, 1920, 1080)
        out.save(dst_path, format="PNG")
        print(f"  [VENUE] {dst_name}: src={src_sz} -> {out.size} ({os.path.getsize(dst_path):,} B)")

    print("\n=== Processing 5 Gemini 2K PBR Albedo + Sobel Normal Maps (2048x2048 PNG) ===")
    for src_name, stem, n_strength in PBR_ALBEDOS:
        src_path = os.path.join(BRAIN, src_name)
        alb_path = os.path.join(TEX_DIR, f"{stem}_albedo.png")
        nrm_path = os.path.join(TEX_DIR, f"{stem}_normal.png")
        im = Image.open(src_path).convert("RGB")
        src_sz = im.size
        alb = im.resize((2048, 2048), Image.Resampling.LANCZOS)
        alb = alb.filter(ImageFilter.UnsharpMask(radius=1.0, percent=55, threshold=2))
        alb.save(alb_path, format="PNG")
        nrm = sobel_normal_map(alb, strength=n_strength)
        nrm.save(nrm_path, format="PNG")
        print(f"  [PBR 2K] {stem}: src={src_sz} -> albedo+normal 2048x2048 ({os.path.getsize(alb_path):,} B / {os.path.getsize(nrm_path):,} B)")


if __name__ == "__main__":
    main()
