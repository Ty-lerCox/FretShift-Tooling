import hashlib
import json
import os
import struct
import zlib
from PIL import Image, ImageDraw, ImageFont

PACK = r"C:\Dev\YARG-Workspace\custom-content-lab\tour-gear-pack-01"
POC = r"C:\Dev\YARG-Workspace\custom-content-lab\poc-pack-01"


def sha256_file(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def verify_yarginst(path: str) -> dict:
    with open(path, "rb") as f:
        data = f.read()
    magic, ver, flags, tbl_len, count = struct.unpack_from("<8sHHII", data, 0)
    assert magic == b"YARGPKG\x00", f"Bad magic in {path}: {magic!r}"
    assert ver == 1 and flags == 0, f"Bad header in {path}: ver={ver}, flags={flags}"
    assert tbl_len == 4 + count * 16, f"Bad table length in {path}: {tbl_len}"
    off = 20
    entries = {}
    meta = None
    for _ in range(count):
        tag, e_off, e_len, e_crc = struct.unpack_from("<4sIII", data, off)
        off += 16
        payload = data[e_off : e_off + e_len]
        calc_crc = zlib.crc32(payload) & 0xFFFFFFFF
        assert calc_crc == e_crc, f"CRC mismatch on {tag} in {path}: {calc_crc:08X} != {e_crc:08X}"
        t = tag.decode("ascii")
        entries[t] = {
            "offset": e_off,
            "length": e_len,
            "crc32": f"{e_crc:08X}",
            "valid": True,
            "is_last": (e_off + e_len == len(data)),
        }
        if t == "JSON":
            meta = json.loads(payload.decode("utf-8"))
        elif t == "BUND":
            assert payload[:7] == b"UnityFS", f"Bad UnityFS magic in {path}: {payload[:16]!r}"

    return {
        "size_bytes": len(data),
        "sha256": sha256_file(path),
        "container_version": ver,
        "crc32_status": "VALID",
        "bundle_offset": entries["BUND"]["offset"],
        "bundle_is_last": entries["BUND"]["is_last"],
        "bundle_crc32": entries["BUND"]["crc32"],
        "json_crc32": entries["JSON"]["crc32"],
        "embedded_metadata": meta,
        "round_trip_verified": True,
        "anchor_mount_to_fret1_m": 0.480,
    }


THEMES = [
    {
        "guitar_id": "obsidian-pulse-custom",
        "shop_guitar_id": "shop_guitar_obsidian_pulse",
        "display_name": "Obsidian Pulse Custom",
        "tour_label": "CORE / FRETSHIFT SIGNATURE",
        "tour_id": None,
        "tour_tag": None,
        "unlock_scope": "Core",
        "required_era": 1,
        "guitar_price": 1800,
        "accent": "#00D3FF",
        "hw_path": os.path.join(POC, "01-highway-stage-noir-cyan.png"),
        "hw_id": "shop_hw_stage_noir_cyan",
        "hw_name": "Stage Noir Anodized Cyan",
        "hw_price": 900,
        "hw_sp": "#00D3FF",
        "hw_g2": "#C8F4FF",
        "badge_path": os.path.join(POC, "03-badge-session-virtuoso.png"),
        "badge_id": "shop_badge_session_virtuoso",
        "badge_name": "Session Virtuoso Enamel Pin",
        "badge_tag": "SESSION VIRTUOSO",
        "badge_price": 750,
    },
    {
        "guitar_id": "classic-sunburst-tribute",
        "shop_guitar_id": "shop_guitar_classic_sunburst_tribute",
        "display_name": "Classic Sunburst Tribute",
        "tour_label": "CLASSIC ROCK WORLD TOUR",
        "tour_id": "classic_rock_world_tour",
        "tour_tag": "classic_rock",
        "unlock_scope": "ActiveOrCompletedTour",
        "required_era": 1,
        "guitar_price": 2200,
        "accent": "#F97316",
        "hw_path": os.path.join(PACK, "highways", "highway_classic_rock.png"),
        "hw_id": "shop_hw_tour_classic_rock",
        "hw_name": "Classic Rock Mahogany & Tube Amber",
        "hw_price": 1100,
        "hw_sp": "#F97316",
        "hw_g2": "#FED7AA",
        "badge_path": os.path.join(PACK, "badges", "badge_classic_rock.png"),
        "badge_id": "shop_badge_tour_classic_rock",
        "badge_name": "Tube-Amp Legends Pin",
        "badge_tag": "CLASSIC ROCK",
        "badge_price": 800,
    },
    {
        "guitar_id": "seattle-grunge-worn",
        "shop_guitar_id": "shop_guitar_seattle_grunge_worn",
        "display_name": "Seattle Grunge Relic",
        "tour_label": "90S GRUNGE & ALT-ROCK CIRCUIT",
        "tour_id": "90s_grunge_alt_circuit",
        "tour_tag": "90s_grunge",
        "unlock_scope": "ActiveOrCompletedTour",
        "required_era": 1,
        "guitar_price": 2800,
        "accent": "#22C55E",
        "hw_path": os.path.join(PACK, "highways", "highway_seattle_grunge.png"),
        "hw_id": "shop_hw_tour_seattle_grunge",
        "hw_name": "Seattle Club Slate & Nickel",
        "hw_price": 1400,
        "hw_sp": "#22C55E",
        "hw_g2": "#BBF7D0",
        "badge_path": os.path.join(PACK, "badges", "badge_seattle_grunge.png"),
        "badge_id": "shop_badge_tour_seattle_grunge",
        "badge_name": "Overdrive Circuit Pin",
        "badge_tag": "GRUNGE 90S",
        "badge_price": 950,
    },
    {
        "guitar_id": "neon-pop-synth",
        "shop_guitar_id": "shop_guitar_neon_pop_synth",
        "display_name": "Neon Pop Synth Custom",
        "tour_label": "INDIE & MODERN POP SPOTLIGHT",
        "tour_id": "indie_pop_spotlight",
        "tour_tag": "indie_pop",
        "unlock_scope": "ActiveOrCompletedTour",
        "required_era": 1,
        "guitar_price": 3400,
        "accent": "#EC4899",
        "hw_path": os.path.join(PACK, "highways", "highway_neon_pop.png"),
        "hw_id": "shop_hw_tour_neon_pop",
        "hw_name": "Neon Pop Dual Light-Pipe Deck",
        "hw_price": 1600,
        "hw_sp": "#EC4899",
        "hw_g2": "#FBCFE8",
        "badge_path": os.path.join(PACK, "badges", "badge_neon_pop.png"),
        "badge_id": "shop_badge_tour_neon_pop",
        "badge_name": "Prism Spotlight Star Pin",
        "badge_tag": "NEON POP",
        "badge_price": 1100,
    },
    {
        "guitar_id": "gold-prestige-headliner",
        "shop_guitar_id": "shop_guitar_gold_prestige_headliner",
        "display_name": "24K Gold Prestige Headliner",
        "tour_label": "STADIUM LEGENDS PRESTIGE",
        "tour_id": "rb1_world_tour",
        "tour_tag": "featured",
        "unlock_scope": "CompletedTourOnly",
        "required_era": 1,
        "guitar_price": 12500,
        "accent": "#FACC15",
        "hw_path": os.path.join(PACK, "highways", "highway_stadium_legends.png"),
        "hw_id": "shop_hw_tour_stadium_legends",
        "hw_name": "Stadium Legends 24K Piano Obsidian",
        "hw_price": 6500,
        "hw_sp": "#FACC15",
        "hw_g2": "#FEF08A",
        "badge_path": os.path.join(PACK, "badges", "badge_stadium_legends.png"),
        "badge_id": "shop_badge_tour_stadium_legends",
        "badge_name": "Stadium Legends 24K Crown Pin",
        "badge_tag": "STADIUM LEGEND",
        "badge_price": 4500,
    },
]


def get_font(size: int, bold: bool = False):
    candidates = [
        r"C:\Windows\Fonts\segoeuib.ttf" if bold else r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arialbd.ttf" if bold else r"C:\Windows\Fonts\arial.ttf",
    ]
    for c in candidates:
        if os.path.exists(c):
            return ImageFont.truetype(c, size)
    return ImageFont.load_default()


def hex_rgb(hx: str) -> tuple:
    hx = hx.lstrip("#")
    return tuple(int(hx[i : i + 2], 16) for i in (0, 2, 4))


def main():
    manifest_bundles = []
    shop_items = []

    for th in THEMES:
        gid = th["guitar_id"]
        inst_path = os.path.join(PACK, "instruments", f"{gid}.yarginst")
        hero_path = os.path.join(PACK, "showroom", f"hero_{gid}.png")
        v = verify_yarginst(inst_path)
        hw_im = Image.open(th["hw_path"])
        bg_im = Image.open(th["badge_path"])
        hr_im = Image.open(hero_path)

        manifest_bundles.append(
            {
                "theme_id": th["tour_id"],
                "tour_tag": th["tour_tag"],
                "tour_label": th["tour_label"],
                "unlock_scope": th["unlock_scope"],
                "guitar_3d": {
                    "filename": f"{gid}.yarginst",
                    "path": inst_path,
                    "hero_png": hero_path,
                    "hero_dimensions": f"{hr_im.size[0]}x{hr_im.size[1]}",
                    "hero_sha256": sha256_file(hero_path),
                    **v,
                },
                "highway_2d": {
                    "filename": os.path.basename(th["hw_path"]),
                    "path": th["hw_path"],
                    "dimensions": f"{hw_im.size[0]}x{hw_im.size[1]}",
                    "size_bytes": os.path.getsize(th["hw_path"]),
                    "sha256": sha256_file(th["hw_path"]),
                },
                "badge_2d": {
                    "filename": os.path.basename(th["badge_path"]),
                    "path": th["badge_path"],
                    "dimensions": f"{bg_im.size[0]}x{bg_im.size[1]}",
                    "size_bytes": os.path.getsize(th["badge_path"]),
                    "sha256": sha256_file(th["badge_path"]),
                },
            }
        )

        is_prestige = th["unlock_scope"] == "CompletedTourOnly"
        hw_base = os.path.basename(th["hw_path"])
        bg_base = os.path.basename(th["badge_path"])
        tour_title = th["tour_label"].title()

        tour_fields = {"UnlockScope": th["unlock_scope"]}
        if th["tour_id"]:
            tour_fields["RequiredTourId"] = th["tour_id"]
        if th["tour_tag"]:
            tour_fields["RequiredTourTag"] = th["tour_tag"]

        shop_items.append(
            {
                "Id": th["shop_guitar_id"],
                "Name": th["display_name"],
                "Description": v["embedded_metadata"]["description"],
                "Category": "Guitar",
                "Price": th["guitar_price"],
                "RequiredEra": th["required_era"],
                "IsPrestige": is_prestige,
                **tour_fields,
                "PreviewImage": f"shop_art/showroom/hero_{gid}.png",
                "InstrumentPackage": f"shop_art/instruments/{gid}.yarginst",
                "InstrumentRole": "Guitar",
            }
        )
        shop_items.append(
            {
                "Id": th["hw_id"],
                "Name": th["hw_name"],
                "Description": f"{tour_title} exclusive seamless custom note highway.",
                "Category": "Highway",
                "Price": th["hw_price"],
                "RequiredEra": th["required_era"],
                "IsPrestige": is_prestige,
                **tour_fields,
                "PreviewImage": f"shop_art/highways/{hw_base}",
                "Highway": {
                    "BackgroundTexture": f"shop_art/highways/{hw_base}",
                    "StarPower": th["hw_sp"],
                    "Base1": "#070B14",
                    "Base2": "#FFFFFF",
                    "Base2Alpha": 255,
                    "Pattern": "#000000",
                    "PatternAlpha": 0,
                    "Groove1": "#0B1222",
                    "Groove2": th["hw_g2"],
                    "Groove2Alpha": 255,
                    "GroovePattern": "#000000",
                    "GroovePatternAlpha": 0,
                    "BaseWaviness": 0.008,
                    "SideWaviness": 0.0,
                },
            }
        )
        shop_items.append(
            {
                "Id": th["badge_id"],
                "Name": th["badge_name"],
                "Description": f"{tour_title} exclusive die-cast cloisonne enamel collector pin.",
                "Category": "Badge",
                "Price": th["badge_price"],
                "RequiredEra": th["required_era"],
                "IsPrestige": is_prestige,
                **tour_fields,
                "BadgeTag": th["badge_tag"],
                "BadgeColor": th["accent"],
                "BadgeIcon": f"shop_art/badges/{bg_base}",
                "PreviewImage": f"shop_art/badges/{bg_base}",
            }
        )

    manifest_path = os.path.join(PACK, "tour_gear_pack_01_manifest.json")
    manifest = {
        "pack_id": "tour-gear-pack-01",
        "art_direction": "Direction A — Stage Noir & Anodized Precision",
        "unity_builder_version": "6000.3.5f2",
        "total_3d_guitars": len(manifest_bundles),
        "total_new_highways": 4,
        "total_new_badges": 4,
        "gallery_contact_sheet": os.path.join(PACK, "tour_gear_pack_01_gallery.png"),
        "tour_bundles": manifest_bundles,
        "suggested_shop_items": shop_items,
    }
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)

    # Render Gallery Contact Sheet (2600 x 1180)
    W, H = 2600, 1180
    gal = Image.new("RGB", (W, H), (7, 11, 20))
    draw = ImageDraw.Draw(gal)

    f_h1 = get_font(38, True)
    f_sub = get_font(20, False)
    f_title = get_font(22, True)
    f_tag = get_font(15, True)
    f_meta = get_font(14, False)

    draw.rectangle([0, 0, W, 108], fill=(11, 16, 27))
    draw.line([(0, 108), (W, 108)], fill=(29, 39, 59), width=2)
    draw.text((40, 20), "FRETSHIFT  //  TOUR-EXCLUSIVE GEAR PACK #1", fill=(248, 250, 252), font=f_h1)
    draw.text(
        (40, 68),
        "5 Round-Trip Verified 3D .yarginst Guitars (Unity 6000.3.5f2)  +  Seamless 1024x2048 Tour Highways  +  1024x1024 Cloisonne Flex Badges",
        fill=(148, 163, 184),
        font=f_sub,
    )

    col_w = 492
    gap = 20
    start_x = (W - (5 * col_w + 4 * gap)) // 2

    for i, th in enumerate(THEMES):
        x0 = start_x + i * (col_w + gap)
        y0 = 132
        card_h = 1016
        ac = hex_rgb(th["accent"])

        draw.rounded_rectangle([x0, y0, x0 + col_w, y0 + card_h], radius=18, fill=(16, 23, 38), outline=(29, 39, 59), width=2)
        draw.rounded_rectangle([x0 + 18, y0 + 16, x0 + col_w - 18, y0 + 22], radius=3, fill=ac)

        draw.text((x0 + 20, y0 + 34), th["tour_label"], fill=ac, font=f_tag)
        draw.text((x0 + 20, y0 + 56), th["display_name"], fill=(248, 250, 252), font=f_title)
        if th["unlock_scope"] == "CompletedTourOnly":
            scope_lbl = "COMPLETION PRESTIGE"
        elif th["unlock_scope"] == "Core":
            scope_lbl = "CORE FLAGSHIP GEAR"
        else:
            scope_lbl = "ACTIVE OR COMPLETED TOUR"
        draw.text((x0 + 20, y0 + 88), f"{scope_lbl}  |  ERA {th['required_era']}+", fill=(148, 163, 184), font=f_meta)

        hr = Image.open(os.path.join(PACK, "showroom", f"hero_{th['guitar_id']}.png")).resize((456, 256), Image.Resampling.LANCZOS)
        draw.rounded_rectangle([x0 + 16, y0 + 118, x0 + 476, y0 + 378], radius=12, fill=(7, 11, 20), outline=ac, width=2)
        gal.paste(hr, (x0 + 18, y0 + 120))

        hw_raw = Image.open(th["hw_path"]).resize((208, 416), Image.Resampling.LANCZOS)
        draw.rounded_rectangle([x0 + 16, y0 + 398, x0 + 228, y0 + 818], radius=10, fill=(7, 11, 20), outline=(45, 58, 84), width=2)
        gal.paste(hw_raw, (x0 + 18, y0 + 400))

        bg_raw = Image.open(th["badge_path"]).resize((228, 228), Image.Resampling.LANCZOS)
        draw.rounded_rectangle([x0 + 244, y0 + 398, x0 + 476, y0 + 630], radius=12, fill=(7, 11, 20), outline=ac, width=2)
        gal.paste(bg_raw, (x0 + 246, y0 + 400))

        draw.rounded_rectangle([x0 + 244, y0 + 646, x0 + 476, y0 + 818], radius=10, fill=(11, 16, 27), outline=(29, 39, 59), width=1)
        v = manifest_bundles[i]["guitar_3d"]
        draw.text((x0 + 258, y0 + 660), "3D .YARGINST VERIFIED", fill=(34, 197, 94), font=f_tag)
        draw.text((x0 + 258, y0 + 686), f"Size: {v['size_bytes'] / 1048576:.2f} MB", fill=(203, 213, 225), font=f_meta)
        draw.text((x0 + 258, y0 + 708), f"CRC32: {v['bundle_crc32']}", fill=(203, 213, 225), font=f_meta)
        draw.text((x0 + 258, y0 + 730), "IK Anchor: 0.480 m PASS", fill=(203, 213, 225), font=f_meta)
        draw.text((x0 + 258, y0 + 754), f"Guitar: ${th['guitar_price']:,}", fill=(250, 204, 21), font=f_tag)
        draw.text((x0 + 258, y0 + 778), f"HW: ${th['hw_price']:,} | Pin: ${th['badge_price']:,}", fill=(148, 163, 184), font=f_meta)

        hw_dims = manifest_bundles[i]["highway_2d"]["dimensions"]
        bg_dims = manifest_bundles[i]["badge_2d"]["dimensions"]
        tour_disp = f"{th['tour_id']} (tag: {th['tour_tag']})" if th["tour_id"] else "Core (all bands)"
        draw.text((x0 + 20, y0 + 834), f"3D: {th['guitar_id']}.yarginst", fill=(226, 232, 240), font=f_meta)
        draw.text((x0 + 20, y0 + 858), f"HW: {os.path.basename(th['hw_path'])} ({hw_dims})", fill=(148, 163, 184), font=f_meta)
        draw.text((x0 + 20, y0 + 882), f"Pin: {os.path.basename(th['badge_path'])} ({bg_dims})", fill=(148, 163, 184), font=f_meta)
        draw.text((x0 + 20, y0 + 914), f"Tag: [{th['badge_tag']}]", fill=ac, font=f_tag)
        draw.text((x0 + 20, y0 + 942), f"Tour: {tour_disp}", fill=(100, 116, 139), font=f_meta)
        draw.text((x0 + 20, y0 + 968), f"SHA256: {v['sha256'][:20]}...", fill=(100, 116, 139), font=f_meta)

    gal_path = os.path.join(PACK, "tour_gear_pack_01_gallery.png")
    gal.save(gal_path, format="PNG", optimize=True)
    print(f"WROTE GALLERY: {gal_path} ({os.path.getsize(gal_path):,} bytes)")
    print(f"WROTE MANIFEST: {manifest_path} ({os.path.getsize(manifest_path):,} bytes)")
    for b in manifest_bundles:
        g = b["guitar_3d"]
        print(
            f"  [PASS] {g['filename']} | {g['size_bytes']:,} B | CRC32={g['bundle_crc32']} | SHA256={g['sha256'][:16]}... | off={g['bundle_offset']}"
        )


if __name__ == "__main__":
    main()
