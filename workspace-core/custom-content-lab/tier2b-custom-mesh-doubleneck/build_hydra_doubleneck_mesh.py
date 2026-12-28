"""
Procedural CAD-precision 3D mesh generator for the "FretShift Hydra Twin-Neck"
(Custom 12-String + 6-String Double-Neck Electric Guitar) targeting YARG's
.yarginst pipeline (Unity 6000.3.5f2).

Coordinate frame matches DefaultGuitar.prefab WORLD SPACE 1:1:
  +Y : Front face (facing audience)
  -Y : Back surface (against guitarist chest / MountPoint)
  -Z : Headstock / neck direction (pointing left on character)
  +Z : Bridge / tail direction (pointing right on character)
  +X : UPPER / BASS side (toward guitarist chin -> Upper 12-String Neck)
  -X : LOWER / TREBLE side (toward floor -> Lower 6-String Playable Neck)

Produces:
  - mesh/fretshift_hydra_doubleneck.obj  (watertight multi-material mesh, ~20k tris)
  - renders/mesh_preview_ortho.png       (instant top/side/anchor verification plot)
  - textures/hydra_fretboard_lower_*.png (exact fret-aligned cyan fretboard albedo + emission)
  - textures/hydra_fretboard_upper_*.png (exact fret-aligned gold fretboard albedo + emission)
"""

import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"C:\Dev\YARG-Workspace\custom-content-lab\tier2b-custom-mesh-doubleneck"
MESH_DIR = os.path.join(ROOT, "mesh")
TEX_DIR = os.path.join(ROOT, "textures")
RENDER_DIR = os.path.join(ROOT, "renders")
os.makedirs(MESH_DIR, exist_ok=True)
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# DefaultGuitar.prefab exact world-space IK anchors (verified from inspect_report.txt)
# ---------------------------------------------------------------------------
ANCHORS_WORLD = {
    "MountPoint": np.array([-0.002, -0.008, -0.016]),
    "Fret1": np.array([-0.068, -0.073, -0.487]),
    "Fret20": np.array([-0.054, -0.060, -0.190]),
    "StrumTarget": np.array([0.036, 0.067, 0.036]),
    "KnuckleFret1": np.array([-0.068, 0.012, -0.487]),
    "KnuckleFret20": np.array([-0.054, 0.025, -0.190]),
    "PickTarget": np.array([-0.024, 0.067, -0.024]),
}

# Neck geometry constants
X_LOWER = -0.045
X_UPPER = +0.105
Z_NUT_LOWER = -0.514
Z_NUT_UPPER = -0.528
SCALE_LEN = 0.476  # Matches Fret1=-0.4873 and Fret20=-0.1879 to < 2 mm!
NUM_FRETS = 22
BODY_HALF_THICK = 0.020  # Y in [-0.020, +0.020] + subtle carved top dome


def fret_z(z_nut: float, n: float) -> float:
    """Exact logarithmic fret position matching GuitarInstrumentAnchors.UseLogarithmicFretSpacing."""
    return z_nut + SCALE_LEN * (1.0 - (2.0 ** (-n / 12.0)))


# ---------------------------------------------------------------------------
# Mesh Builder Helpers (Watertight, Clean Normals, Explicit UVs)
# ---------------------------------------------------------------------------
class MeshBuilder:
    def __init__(self):
        self.verts = []   # list of (x, y, z)
        self.uvs = []     # list of (u, v)
        self.groups = {}  # mat_name -> list of ((v0,uv0), (v1,uv1), (v2,uv2))

    def add_vert(self, p, uv=(0.0, 0.0)):
        idx = len(self.verts)
        self.verts.append((float(p[0]), float(p[1]), float(p[2])))
        self.uvs.append((float(uv[0]), float(uv[1])))
        return idx

    def add_tri(self, mat, a, b, c):
        # Ensure non-degenerate triangle
        pa = np.array(self.verts[a])
        pb = np.array(self.verts[b])
        pc = np.array(self.verts[c])
        if np.linalg.norm(np.cross(pb - pa, pc - pa)) < 1e-12:
            return
        self.groups.setdefault(mat, []).append((a, b, c))

    def add_quad(self, mat, a, b, c, d):
        self.add_tri(mat, a, b, c)
        self.add_tri(mat, a, c, d)

    def add_box(self, mat, center, size, rot_x=0.0, rot_y=0.0, rot_z=0.0, bevel=0.0):
        """Watertight oriented box (optionally chamfered along top edges)."""
        cx, cy, cz = center
        sx, sy, sz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        R = euler_matrix(rot_x, rot_y, rot_z)

        if bevel > 0.0:
            b = min(bevel, sx * 0.4, sy * 0.4, sz * 0.4)
            # 3 rings: bottom (-sy), mid-top (sy - b), top (sy)
            r0 = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz)]
            r1 = [(-sx, sy - b, -sz), (sx, sy - b, -sz), (sx, sy - b, sz), (-sx, sy - b, sz)]
            r2 = [(-sx + b, sy, -sz + b), (sx - b, sy, -sz + b), (sx - b, sy, sz - b), (-sx + b, sy, sz - b)]
            rings = [r0, r1, r2]
            vrings = []
            for ri, ring in enumerate(rings):
                vr = []
                for p in ring:
                    wp = R @ np.array(p) + np.array([cx, cy, cz])
                    uv = ((p[0] / (2 * sx) + 0.5), (p[2] / (2 * sz) + 0.5))
                    vr.append(self.add_vert(wp, uv))
                vrings.append(vr)
            # Bottom cap (outward normal -Y)
            self.add_quad(mat, vrings[0][0], vrings[0][1], vrings[0][2], vrings[0][3])
            # Top cap (outward normal +Y)
            self.add_quad(mat, vrings[2][0], vrings[2][3], vrings[2][2], vrings[2][1])
            # Side bands (outward)
            for k in range(2):
                a, b_r = vrings[k], vrings[k + 1]
                for i in range(4):
                    j = (i + 1) % 4
                    self.add_quad(mat, a[i], b_r[i], b_r[j], a[j])
            return

        # Standard 8-corner watertight box with outward CCW winding
        local = [
            (-sx, -sy, -sz), (sx, -sy, -sz), (sx, -sy, sz), (-sx, -sy, sz),
            (-sx, +sy, -sz), (sx, +sy, -sz), (sx, +sy, sz), (-sx, +sy, sz),
        ]
        # Duplicate vertices per face for crisp flat normals on hard-surface hardware
        faces = [
            ((4, 7, 6, 5), (0, 1, 0)),   # +Y top
            ((0, 1, 2, 3), (0, -1, 0)),  # -Y bottom
            ((1, 5, 6, 2), (1, 0, 0)),   # +X
            ((0, 3, 7, 4), (-1, 0, 0)),  # -X
            ((3, 2, 6, 7), (0, 0, 1)),   # +Z
            ((0, 4, 5, 1), (0, 0, -1)),  # -Z
        ]
        uvs_q = [(0, 0), (1, 0), (1, 1), (0, 1)]
        for idxs, _ in faces:
            vs = []
            for k, li in enumerate(idxs):
                wp = R @ np.array(local[li]) + np.array([cx, cy, cz])
                vs.append(self.add_vert(wp, uvs_q[k]))
            self.add_quad(mat, vs[0], vs[1], vs[2], vs[3])

    def add_cylinder(self, mat, p0, p1, r0, r1=None, segs=16, cap0=True, cap1=True):
        """Watertight cylinder/frustum between arbitrary 3D points p0 and p1."""
        if r1 is None:
            r1 = r0
        p0 = np.array(p0, dtype=float)
        p1 = np.array(p1, dtype=float)
        axis = p1 - p0
        length = np.linalg.norm(axis)
        if length < 1e-8:
            return
        z_dir = axis / length
        ref = np.array([0.0, 1.0, 0.0]) if abs(z_dir[1]) < 0.9 else np.array([1.0, 0.0, 0.0])
        x_dir = np.cross(ref, z_dir)
        x_dir /= np.linalg.norm(x_dir)
        y_dir = np.cross(z_dir, x_dir)

        ring0, ring1 = [], []
        for i in range(segs):
            ang = 2.0 * math.pi * i / segs
            ca, sa = math.cos(ang), math.sin(ang)
            radial = ca * x_dir + sa * y_dir
            ring0.append(self.add_vert(p0 + r0 * radial, (i / segs, 0.0)))
            ring1.append(self.add_vert(p1 + r1 * radial, (i / segs, 1.0)))

        for i in range(segs):
            j = (i + 1) % segs
            # Outward normal = radial (since x_dir x y_dir = z_dir)
            self.add_quad(mat, ring0[i], ring0[j], ring1[j], ring1[i])

        if cap0:
            c0 = self.add_vert(p0, (0.5, 0.5))
            c0_ring = [self.add_vert(self.verts[idx], (0.5, 0.5)) for idx in ring0]
            for i in range(segs):
                j = (i + 1) % segs
                self.add_tri(mat, c0, c0_ring[j], c0_ring[i])
        if cap1:
            c1 = self.add_vert(p1, (0.5, 0.5))
            c1_ring = [self.add_vert(self.verts[idx], (0.5, 0.5)) for idx in ring1]
            for i in range(segs):
                j = (i + 1) % segs
                self.add_tri(mat, c1, c1_ring[i], c1_ring[j])

    def add_sphere(self, mat, center, radius, rings=8, segs=12):
        center = np.array(center, dtype=float)
        grid = []
        for r in range(rings + 1):
            phi = math.pi * r / rings
            y = math.cos(phi)
            sr = math.sin(phi)
            row = []
            for s in range(segs):
                theta = 2.0 * math.pi * s / segs
                p = center + radius * np.array([sr * math.cos(theta), y, sr * math.sin(theta)])
                row.append(self.add_vert(p, (s / segs, r / rings)))
            grid.append(row)
        for r in range(rings):
            for s in range(segs):
                sn = (s + 1) % segs
                self.add_quad(mat, grid[r][s], grid[r + 1][s], grid[r + 1][sn], grid[r][sn])

    def write_obj(self, obj_path: str, mtl_filename: str):
        """
        Compute smooth per-material-group vertex normals (with crease separation across groups)
        and write standard Wavefront OBJ + placeholder MTL for Unity import.
        Note: Unity imports OBJ flipping X -> -X by default? WAIT!
        Unity's ModelImporter flips X on OBJ import (right-handed -> left-handed)!
        To guarantee Unity world (x, y, z) == our exact (x, y, z), we negate X when writing OBJ
        AND reverse triangle winding so outward normals remain outward in Unity!
        Let's verify this in Unity immediately after import!
        """
        verts = np.array(self.verts, dtype=np.float64)
        # Convert Unity left-handed (X, Y, Z) -> Wavefront OBJ right-handed (-X, Y, Z)
        obj_verts = verts.copy()
        obj_verts[:, 0] = -obj_verts[:, 0]

        # Compute per-vertex smooth normals in OBJ space (with flipped winding (a, c, b))
        vnorm = np.zeros_like(obj_verts)
        for mat, tris in self.groups.items():
            for a, b, c in tris:
                pa, pb, pc = obj_verts[a], obj_verts[c], obj_verts[b]
                n = np.cross(pb - pa, pc - pa)
                vnorm[a] += n
                vnorm[b] += n
                vnorm[c] += n
        lens = np.linalg.norm(vnorm, axis=1, keepdims=True)
        lens[lens < 1e-12] = 1.0
        vnorm /= lens

        with open(obj_path, "w", encoding="utf-8") as f:
            f.write(f"# FretShift Hydra Twin-Neck (12-String + 6-String) Custom 3D Mesh\n")
            f.write(f"mtllib {mtl_filename}\n")
            f.write("o FretShiftHydraTwinNeck\n")
            for v in obj_verts:
                f.write(f"v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n")
            for uv in self.uvs:
                f.write(f"vt {uv[0]:.6f} {uv[1]:.6f}\n")
            for n in vnorm:
                f.write(f"vn {n[0]:.6f} {n[1]:.6f} {n[2]:.6f}\n")
            for mat, tris in self.groups.items():
                f.write(f"g {mat}\n")
                f.write(f"usemtl {mat}\n")
                for a, b, c in tris:
                    # Reverse winding (a, c, b) to match X-mirroring -> outward normals in Unity!
                    ia, ib, ic = a + 1, c + 1, b + 1
                    f.write(f"f {ia}/{ia}/{ia} {ib}/{ib}/{ib} {ic}/{ic}/{ic}\n")

        mtl_path = os.path.join(os.path.dirname(obj_path), mtl_filename)
        with open(mtl_path, "w", encoding="utf-8") as mf:
            mf.write("# FretShift Hydra Twin-Neck Material Slots\n")
            for mat in self.groups.keys():
                mf.write(f"newmtl {mat}\nKd 0.5 0.5 0.5\nKs 0.3 0.3 0.3\nNs 64\n\n")

        total_tris = sum(len(t) for t in self.groups.values())
        return len(self.verts), total_tris


def euler_matrix(rx, ry, rz):
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)
    Rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    Ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    Rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return Rz @ Ry @ Rx


def catmull_rom_closed(ctrl_pts, samples_per_seg=10):
    """Smooth closed centripetal Catmull-Rom spline in 2D."""
    pts = [np.array(p, dtype=float) for p in ctrl_pts]
    n = len(pts)
    out = []
    for i in range(n):
        p0 = pts[(i - 1) % n]
        p1 = pts[i]
        p2 = pts[(i + 1) % n]
        p3 = pts[(i + 2) % n]
        for s in range(samples_per_seg):
            t = s / samples_per_seg
            t2 = t * t
            t3 = t2 * t
            p = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(p)
    return np.array(out)


def signed_area_2d(poly):
    x, z = poly[:, 0], poly[:, 1]
    return 0.5 * np.sum(x * np.roll(z, -1) - np.roll(x, -1) * z)


def ear_clip_triangulate(poly2d):
    """Exact ear-clipping triangulation for arbitrary non-convex 2D simple polygons (no external deps)."""
    pts = np.array(poly2d, dtype=float)
    # Work in CCW orientation in (x, z)
    if signed_area_2d(pts) < 0:
        indices = list(range(len(pts) - 1, -1, -1))
    else:
        indices = list(range(len(pts)))

    def cross2(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    def pt_in_tri(p, a, b, c):
        c1 = cross2(a, b, p)
        c2 = cross2(b, c, p)
        c3 = cross2(c, a, p)
        return (c1 >= -1e-10) and (c2 >= -1e-10) and (c3 >= -1e-10)

    tris = []
    guard = 0
    max_guard = len(indices) * len(indices) + 100
    while len(indices) > 3 and guard < max_guard:
        guard += 1
        ear_found = False
        m = len(indices)
        for i in range(m):
            ia = indices[(i - 1) % m]
            ib = indices[i]
            ic = indices[(i + 1) % m]
            a, b, c = pts[ia], pts[ib], pts[ic]
            if cross2(a, b, c) <= 1e-10:
                continue
            contains = False
            for j in range(m):
                ij = indices[j]
                if ij in (ia, ib, ic):
                    continue
                if pt_in_tri(pts[ij], a, b, c):
                    contains = True
                    break
            if not contains:
                tris.append((ia, ib, ic))
                indices.pop(i)
                ear_found = True
                break
        if not ear_found:
            # Relax tolerance slightly for nearly collinear vertices
            best_i = 0
            best_area = -1e9
            for i in range(m):
                ia, ib, ic = indices[(i - 1) % m], indices[i], indices[(i + 1) % m]
                ar = cross2(pts[ia], pts[ib], pts[ic])
                if ar > best_area:
                    best_area = ar
                    best_i = i
            ia, ib, ic = indices[(best_i - 1) % m], indices[best_i], indices[(best_i + 1) % m]
            tris.append((ia, ib, ic))
            indices.pop(best_i)
    if len(indices) == 3:
        tris.append((indices[0], indices[1], indices[2]))
    return tris


def inset_polygon_2d(poly, dist):
    """Smooth inward offset of a CCW 2D polygon using averaged miter normals."""
    n = len(poly)
    ccw = signed_area_2d(poly) > 0
    out = np.zeros_like(poly)
    for i in range(n):
        p_prev = poly[(i - 1) % n]
        p_curr = poly[i]
        p_next = poly[(i + 1) % n]
        e1 = p_curr - p_prev
        e2 = p_next - p_curr
        l1 = np.linalg.norm(e1) + 1e-12
        l2 = np.linalg.norm(e2) + 1e-12
        e1 /= l1
        e2 /= l2
        # Inward normal for CCW polygon is (-ez, ex)
        if ccw:
            n1 = np.array([-e1[1], e1[0]])
            n2 = np.array([-e2[1], e2[0]])
        else:
            n1 = np.array([e1[1], -e1[0]])
            n2 = np.array([e2[1], -e2[0]])
        avg = n1 + n2
        al = np.linalg.norm(avg)
        if al < 1e-6:
            inward = n1
        else:
            inward = avg / al
            # Clamp miter factor to prevent sharp-corner overshoot
            miter = min(1.0 / max(np.dot(inward, n1), 0.45), 1.65)
            inward = inward * miter
        out[i] = p_curr + dist * inward
    return out


# ---------------------------------------------------------------------------
# 1. Sculpted Double-Neck Hydra Body + 3D Glowing Electric-Cyan Binding
# ---------------------------------------------------------------------------
def point_in_poly_2d(pt, poly):
    x, z = pt
    inside = False
    n = len(poly)
    for i in range(n):
        x1, z1 = poly[i]
        x2, z2 = poly[(i + 1) % n]
        if ((z1 > z) != (z2 > z)) and (x < (x2 - x1) * (z - z1) / (z2 - z1 + 1e-15) + x1):
            inside = not inside
    return inside


def build_hydra_body(mb: MeshBuilder):
    """
    Sculpted EDS-1275 / Stage Noir asymmetric double-cutaway body with:
      - Swept upper bass horn framing the 12-string neck (+X)
      - Sharp center Hydra fang cleft between the two necks
      - Deep treble cutaway & lower horn for Fret 20+ access (-X)
      - Smooth non-self-intersecting rounded perimeter bevel (top + bottom)
      - Dedicated 3D electric-cyan contour binding ribbon around the top chamfer!
    """
    # Control points in (X, Z) traced CCW around the silhouette:
    # Gently rounded horn radii (>= 12mm curvature) guarantee 100% clean non-crossing bevel insets!
    ctrl = [
        # Tail bout (broad muscular rear)
        (+0.030, +0.232),
        (+0.118, +0.228),
        (+0.194, +0.196),
        (+0.230, +0.130),
        # Upper waist (subtle taut tuck)
        (+0.214, +0.042),
        (+0.198, -0.042),
        # Upper bass horn (swept modern horn framing 12-string neck)
        (+0.224, -0.130),
        (+0.222, -0.192),
        (+0.196, -0.218),   # Upper horn crown (strap button here)
        (+0.168, -0.196),
        (+0.150, -0.146),
        # Upper 12-string neck pocket
        (+0.132, -0.142),
        (+0.078, -0.142),
        # Center Hydra Fang Cleft between the two necks (smooth sculpted peak!)
        (+0.056, -0.172),
        (+0.031, -0.196),   # Center sculpted Hydra peak
        (+0.006, -0.172),
        # Lower 6-string neck pocket
        (-0.018, -0.142),
        (-0.072, -0.142),
        # Lower treble cutaway & horn
        (-0.098, -0.122),
        (-0.128, -0.164),
        (-0.156, -0.176),   # Lower horn crown
        (-0.168, -0.142),
        (-0.148, -0.058),
        # Lower ergonomic waist & rear treble bout
        (-0.144, +0.018),
        (-0.172, +0.105),
        (-0.164, +0.180),
        (-0.106, +0.222),
        (-0.035, +0.232),
    ]
    poly = catmull_rom_closed(ctrl, samples_per_seg=8)
    if signed_area_2d(poly) < 0:
        poly = poly[::-1]

    min_x, max_x = poly[:, 0].min(), poly[:, 0].max()
    min_z, max_z = poly[:, 1].min(), poly[:, 1].max()
    span = max(max_x - min_x, max_z - min_z)

    def body_uv(x, z):
        # Bookmatched flame grain: center seam aligned along guitar centerline X=+0.03 -> u=0.5!
        u = 0.5 + (x - 0.030) / (span * 0.96)
        v = (z - min_z) / span
        return (u, v)

    # Compact, mathematically guaranteed non-self-intersecting chamfer profile (max inset = 4.6mm << 12mm horn radius!)
    H = BODY_HALF_THICK
    profile = [
        (0.0044, -H,           "Mat_BodyFlameMaple"),  # 0: bottom flat edge
        (0.0020, -H + 0.0018,  "Mat_BodyFlameMaple"),  # 1: bottom chamfer 1
        (0.0004, -H + 0.0046,  "Mat_BodyFlameMaple"),  # 2: bottom chamfer 2
        (0.0000, -H + 0.0085,  "Mat_BodyFlameMaple"),  # 3: lower side wall
        (0.0000, +H - 0.0085,  "Mat_BodyFlameMaple"),  # 4: upper side wall
        (0.0004, +H - 0.0046,  "Mat_BindingCyan"),     # 5: start of 3D cyan edge binding!
        (0.0020, +H - 0.0014,  "Mat_BindingCyan"),     # 6: top corner of cyan binding!
        (0.0044, +H + 0.0004,  "Mat_BodyFlameMaple"),  # 7: inner edge of cyan binding -> top face!
    ]

    n = len(poly)
    rings_2d = [inset_polygon_2d(poly, p[0]) if p[0] > 0 else poly for p in profile]
    # Validate every inset ring stays strictly inside the outer polygon with positive area!
    for ri, r2 in enumerate(rings_2d):
        assert signed_area_2d(r2) > 0.05, f"Inset ring {ri} collapsed!"

    ring_v_idx = []
    for r_i, (inset_m, y_val, _) in enumerate(profile):
        pts2 = rings_2d[r_i]
        v_ids = []
        for i in range(n):
            x, z = pts2[i]
            y_adj = y_val
            # Subtle ergonomic forearm contour bevel on lower rear bout (-X, +Z)
            if r_i >= 5 and x < -0.105 and z > 0.045:
                drop = min(1.0, ((-0.105 - x) / 0.075) * ((z - 0.045) / 0.14))
                y_adj -= 0.0024 * drop
            v_ids.append(mb.add_vert((x, y_adj, z), body_uv(x, z)))
        ring_v_idx.append(v_ids)

    for r_i in range(len(profile) - 1):
        mat = profile[r_i][2]
        r_low = ring_v_idx[r_i]
        r_high = ring_v_idx[r_i + 1]
        for i in range(n):
            j = (i + 1) % n
            mb.add_quad(mat, r_low[i], r_high[i], r_high[j], r_low[j])

    # Top face cap using exact ear-clipping + strict interior centroid check!
    top_poly = rings_2d[-1]
    top_tris = ear_clip_triangulate(top_poly)
    top_cap_verts = []
    for i in range(n):
        x, z = top_poly[i]
        y_adj = profile[-1][1]
        if x < -0.105 and z > 0.045:
            drop = min(1.0, ((-0.105 - x) / 0.075) * ((z - 0.045) / 0.14))
            y_adj -= 0.0024 * drop
        top_cap_verts.append(mb.add_vert((x, y_adj, z), body_uv(x, z)))

    outside_top = 0
    for ia, ib, ic in top_tris:
        cen = (top_poly[ia] + top_poly[ib] + top_poly[ic]) / 3.0
        if not point_in_poly_2d(cen, poly):
            outside_top += 1
            continue
        mb.add_tri("Mat_BodyFlameMaple", top_cap_verts[ia], top_cap_verts[ic], top_cap_verts[ib])
    assert outside_top == 0, f"Top body triangulation leaked {outside_top} triangles outside silhouette!"

    # Bottom face cap (flat at -H, normal -Y)
    bot_poly = rings_2d[0]
    bot_tris = ear_clip_triangulate(bot_poly)
    bot_cap_verts = [mb.add_vert((bot_poly[i][0], -H, bot_poly[i][1]), body_uv(bot_poly[i][0], bot_poly[i][1])) for i in range(n)]
    outside_bot = 0
    for ia, ib, ic in bot_tris:
        cen = (bot_poly[ia] + bot_poly[ib] + bot_poly[ic]) / 3.0
        if not point_in_poly_2d(cen, poly):
            outside_bot += 1
            continue
        mb.add_tri("Mat_BodyFlameMaple", bot_cap_verts[ia], bot_cap_verts[ib], bot_cap_verts[ic])
    assert outside_bot == 0, f"Bottom body triangulation leaked {outside_bot} triangles outside silhouette!"

    return poly


# ---------------------------------------------------------------------------
# 2. Custom Neck + Radiused Fretboard + 22 3D Frets + Angled Headstock + Tuners
# ---------------------------------------------------------------------------
def build_neck_assembly(
    mb: MeshBuilder,
    x_center: float,
    z_nut: float,
    nut_width: float,
    heel_width: float,
    fb_mat: str,
    num_strings: int,
    headstock_len: float,
    headstock_width: float,
):
    """
    Builds a complete watertight guitar neck:
      - Sculpted C-profile satin ebony neck shaft tapering smoothly from nut to body heel
      - Radiused arched ebony fretboard (with exact [0..1] UVs aligned 1:1 to fret spacing!)
      - 22 crowned 3D nickel-silver fretwires
      - Precision slotted graphite nut
      - Sculpted Stage Noir arrowhead angled headstock (11° back-tilt in -Y!) with cyan perimeter pinstripe
      - 6 (3+3) or 12 (6+6) individual 3D brushed-gold tuning machines (posts, hex bushings, gears, keystone buttons)
      - 6 or 12 individual 3D tensioned metallic strings running from tuners -> nut -> bridge -> stopbar!
    """
    z_fb_end = fret_z(z_nut, NUM_FRETS) + 0.016  # slight overhang past fret 22
    z_heel_end = z_fb_end + 0.032              # mortise cleanly into body!

    y_fb_base = BODY_HALF_THICK + 0.0010       # flush with top of body (+0.021 m)
    fb_thick = 0.0046                          # fretboard edge thickness
    fb_crown = 0.0014                          # 12" fingerboard radius crown

    def half_w(z):
        t = np.clip((z - z_nut) / (z_fb_end - z_nut), 0.0, 1.0)
        return 0.5 * (nut_width * (1.0 - t) + heel_width * t)

    def neck_depth(z):
        t = np.clip((z - z_nut) / (z_fb_end - z_nut), 0.0, 1.0)
        # Smooth modern thin-C profile: 19.5 mm at nut -> 23 mm at 12th -> deeper heel blend
        base = 0.0195 + 0.0035 * t
        if t > 0.80:
            ht = (t - 0.80) / 0.20
            base += 0.014 * (ht * ht)  # graceful heel transition into body back (-0.020)
        return base

    # --- A. Sculpted C-Profile Neck Shaft (watertight closed tube along Z) ---
    n_z = 22
    n_prof = 12  # half-ellipse around the back (-Y) of the neck
    zs = np.linspace(z_nut, z_heel_end, n_z)
    neck_rings = []
    for iz, z in enumerate(zs):
        hw = half_w(z)
        d = neck_depth(z)
        ring = []
        # Trace around C-profile from treble edge (-hw) through back (-Y) to bass edge (+hw), then back across top under fretboard
        for k in range(n_prof + 1):
            ang = math.pi * k / n_prof  # 0 -> pi
            lx = -hw * math.cos(ang)
            ly = y_fb_base - d * (math.sin(ang) ** 0.82)
            ring.append(mb.add_vert((x_center + lx, ly, z), (k / n_prof, iz / (n_z - 1))))
        neck_rings.append(ring)

    # Outer C-shell (normal points outward/downward -Y and +-X!)
    # Check winding: r0[k]->r0[k+1] goes from -X through -Y to +X (tangent +X at bottom),
    # r0[k]->r1[k] goes +Z. In Unity LH coords, cross(+X, +Z) = -Y (OUTWARD!)
    for iz in range(n_z - 1):
        r0, r1 = neck_rings[iz], neck_rings[iz + 1]
        for k in range(n_prof):
            mb.add_quad("Mat_NeckEbonySatin", r0[k], r0[k + 1], r1[k + 1], r1[k])

    # Cap nut end (z_nut, normal -Z) & heel end (z_heel_end, normal +Z) & flat top under fretboard (+Y)
    for iz in range(n_z - 1):
        mb.add_quad("Mat_NeckEbonySatin", neck_rings[iz][0], neck_rings[iz + 1][0], neck_rings[iz + 1][-1], neck_rings[iz][-1])
    c_nut = mb.add_vert((x_center, y_fb_base - 0.008, z_nut), (0.5, 0.0))
    for k in range(n_prof):
        mb.add_tri("Mat_NeckEbonySatin", c_nut, neck_rings[0][k + 1], neck_rings[0][k])
    c_heel = mb.add_vert((x_center, y_fb_base - 0.014, z_heel_end), (0.5, 1.0))
    for k in range(n_prof):
        mb.add_tri("Mat_NeckEbonySatin", c_heel, neck_rings[-1][k], neck_rings[-1][k + 1])

    # --- B. Radiused Ebony Fretboard Slab (exact UV [0..1] across width & length!) ---
    fb_zs = np.linspace(z_nut, z_fb_end, 26)
    fb_x_segs = 8
    top_grid = []
    bot_grid = []
    for iz, z in enumerate(fb_zs):
        hw = half_w(z)
        v_uv = (z - z_nut) / (z_fb_end - z_nut)  # 0 at nut, 1 at fret 22 end!
        t_row, b_row = [], []
        for ix in range(fb_x_segs + 1):
            u_uv = ix / fb_x_segs  # 0 at -X (treble), 1 at +X (bass)
            lx = -hw + 2.0 * hw * u_uv
            arch = fb_crown * (1.0 - (2.0 * u_uv - 1.0) ** 2)
            t_row.append(mb.add_vert((x_center + lx, y_fb_base + fb_thick + arch, z), (u_uv, v_uv)))
            b_row.append(mb.add_vert((x_center + lx, y_fb_base, z), (u_uv, v_uv)))
        top_grid.append(t_row)
        bot_grid.append(b_row)

    # Top arched fretboard surface (normal +Y)
    for iz in range(len(fb_zs) - 1):
        for ix in range(fb_x_segs):
            # cross(+X, +Z) = -Y, so cross(+Z, +X) = +Y!
            mb.add_quad(fb_mat, top_grid[iz][ix], top_grid[iz + 1][ix], top_grid[iz + 1][ix + 1], top_grid[iz][ix + 1])
    # Bottom surface under fretboard (normal -Y, dark ebony so inlays NEVER appear on underside!)
    for iz in range(len(fb_zs) - 1):
        for ix in range(fb_x_segs):
            mb.add_quad("Mat_NeckEbonySatin", bot_grid[iz][ix], bot_grid[iz][ix + 1], bot_grid[iz + 1][ix + 1], bot_grid[iz + 1][ix])
    # Treble (-X) & Bass (+X) fretboard side edges
    for iz in range(len(fb_zs) - 1):
        mb.add_quad(fb_mat, bot_grid[iz][0], top_grid[iz][0], top_grid[iz + 1][0], bot_grid[iz + 1][0])
        mb.add_quad(fb_mat, bot_grid[iz][-1], bot_grid[iz + 1][-1], top_grid[iz + 1][-1], top_grid[iz][-1])
    # Nut & heel end caps of fretboard
    for ix in range(fb_x_segs):
        mb.add_quad(fb_mat, bot_grid[0][ix], bot_grid[0][ix + 1], top_grid[0][ix + 1], top_grid[0][ix])
        mb.add_quad(fb_mat, bot_grid[-1][ix], top_grid[-1][ix], top_grid[-1][ix + 1], bot_grid[-1][ix + 1])

    # --- C. 22 Crowned 3D Nickel-Silver Fretwires + Slotted Graphite Nut ---
    y_fb_crown_top = y_fb_base + fb_thick + fb_crown
    # Graphite Nut right at z_nut
    nw = half_w(z_nut) * 2.0
    mb.add_box("Mat_HardwareDarkMetal", (x_center, y_fb_base + fb_thick + 0.0022, z_nut - 0.0018), (nw + 0.0006, 0.0046, 0.0040), bevel=0.0007)

    for f_idx in range(1, NUM_FRETS + 1):
        zf = fret_z(z_nut, f_idx)
        hw = half_w(zf) - 0.0005
        # Subtle arched fretwire bar built as a 3-segment crown following fingerboard radius
        f_segs = 4
        for s in range(f_segs):
            u0 = -1.0 + 2.0 * s / f_segs
            u1 = -1.0 + 2.0 * (s + 1) / f_segs
            p0 = (x_center + hw * u0, y_fb_base + fb_thick + fb_crown * (1.0 - u0 * u0) + 0.0006, zf)
            p1 = (x_center + hw * u1, y_fb_base + fb_thick + fb_crown * (1.0 - u1 * u1) + 0.0006, zf)
            mb.add_cylinder("Mat_FretNickelSilver", p0, p1, 0.00095, 0.00095, segs=6, cap0=(s == 0), cap1=(s == f_segs - 1))

    # --- D. Sculpted Angled Stage Noir Arrowhead Headstock (11° back-angle in -Y) ---
    pitch = math.radians(11.0)
    hs_thick = 0.0155
    hs_w_base = half_w(z_nut) * 0.98
    hs_w_mid = headstock_width * 0.50
    hs_w_tip = headstock_width * 0.34

    # Symmetric sculpted 2D headstock outline in local (lx, lz) where lz goes 0 -> -headstock_len
    hs_ctrl = [
        (+hs_w_base, +0.004),
        (+hs_w_mid * 0.96, -headstock_len * 0.22),
        (+hs_w_mid,        -headstock_len * 0.62),
        (+hs_w_tip * 1.15, -headstock_len * 0.88),
        (+0.010,           -headstock_len * 0.96),
        (0.000,            -headstock_len * 1.00),  # sharp Stage Noir crown apex
        (-0.010,           -headstock_len * 0.96),
        (-hs_w_tip * 1.15, -headstock_len * 0.88),
        (-hs_w_mid,        -headstock_len * 0.62),
        (-hs_w_mid * 0.96, -headstock_len * 0.22),
        (-hs_w_base, +0.004),
    ]
    hs_poly = catmull_rom_closed(hs_ctrl, samples_per_seg=4)
    if signed_area_2d(hs_poly) < 0:
        hs_poly = hs_poly[::-1]

    def hs_world(lx, ly_local, lz_local):
        # Rotate around X by +pitch so negative lz drops downward into -Y (authentic angled headstock!)
        y_rot = ly_local * math.cos(pitch) + lz_local * math.sin(pitch)
        z_rot = -ly_local * math.sin(pitch) + lz_local * math.cos(pitch)
        return (x_center + lx, y_fb_base + fb_thick - 0.0020 + y_rot, z_nut - 0.004 + z_rot)

    hs_profile = [
        (0.0020, -hs_thick,          "Mat_NeckEbonySatin"),
        (0.0000, -hs_thick + 0.0025, "Mat_NeckEbonySatin"),
        (0.0000, -0.0026,            "Mat_BindingCyan"),
        (0.0014,  0.0000,            "Mat_BodyFlameMaple"),
    ]
    nh = len(hs_poly)
    hs_rings_2d = [inset_polygon_2d(hs_poly, p[0]) if p[0] > 0 else hs_poly for p in hs_profile]
    hs_rings_v = []
    for ri, (_, ly_l, _) in enumerate(hs_profile):
        pts2 = hs_rings_2d[ri]
        v_ids = []
        for i in range(nh):
            lx, lz = pts2[i]
            uv = ((lx / headstock_width) + 0.5, (-lz / headstock_len))
            v_ids.append(mb.add_vert(hs_world(lx, ly_l, lz), uv))
        hs_rings_v.append(v_ids)

    for ri in range(len(hs_profile) - 1):
        mat = hs_profile[ri][2]
        r0, r1 = hs_rings_v[ri], hs_rings_v[ri + 1]
        for i in range(nh):
            j = (i + 1) % nh
            mb.add_quad(mat, r0[i], r1[i], r1[j], r0[j])

    hs_top_tris = ear_clip_triangulate(hs_rings_2d[-1])
    for ia, ib, ic in hs_top_tris:
        mb.add_tri("Mat_BodyFlameMaple", hs_rings_v[-1][ia], hs_rings_v[-1][ic], hs_rings_v[-1][ib])
    hs_bot_tris = ear_clip_triangulate(hs_rings_2d[0])
    for ia, ib, ic in hs_bot_tris:
        mb.add_tri("Mat_NeckEbonySatin", hs_rings_v[0][ia], hs_rings_v[0][ib], hs_rings_v[0][ic])

    # Recessed gold-accented truss rod cover at base of headstock
    tr_center = hs_world(0.0, 0.0010, -0.022)
    mb.add_box("Mat_HardwareDarkMetal", tr_center, (0.015, 0.0022, 0.032), rot_x=-pitch, bevel=0.0005)
    mb.add_box("Mat_HardwareGold", hs_world(0.0, 0.0023, -0.022), (0.004, 0.0008, 0.018), rot_x=-pitch)

    # --- E. Individual 3D Brushed-Gold Tuning Machines (3+3 for 6-str, 6+6 for 12-str!) ---
    per_side = num_strings // 2  # 3 or 6
    tuner_posts = []  # store (string_anchor_3d) for exact string routing!
    z_first = -0.028
    z_last = -headstock_len * 0.82
    tuner_zs = np.linspace(z_first, z_last, per_side)

    for side in (-1, +1):  # -1 = treble side, +1 = bass side
        for ti, tz in enumerate(tuner_zs):
            # Follow headstock edge width nicely
            frac = ti / max(1, per_side - 1)
            lx_post = side * (hs_w_mid * (0.64 - 0.08 * frac))
            lx_edge = side * (hs_w_mid * (0.98 - 0.06 * frac))

            # Hex bushing on headstock face + vertical tuning post
            p_base = hs_world(lx_post, 0.000, tz)
            p_bush = hs_world(lx_post, 0.0032, tz)
            p_top = hs_world(lx_post, 0.0145, tz)
            p_wrap = hs_world(lx_post, 0.0095, tz)
            mb.add_cylinder("Mat_HardwareGold", p_base, p_bush, 0.0046, 0.0042, segs=6)
            mb.add_cylinder("Mat_HardwareGold", p_bush, p_top, 0.0024, 0.0024, segs=10)
            tuner_posts.append((side, ti, p_wrap))

            # Rear gear housing under headstock + sleek compact peg shaft + beveled keystone button
            p_gear = hs_world(lx_post, -hs_thick - 0.0040, tz)
            mb.add_box("Mat_HardwareGold", p_gear, (0.010, 0.008, 0.011), rot_x=-pitch, bevel=0.001)
            p_shaft0 = hs_world(lx_post, -hs_thick * 0.55, tz)
            p_shaft1 = hs_world(lx_edge + side * 0.010, -hs_thick * 0.55, tz)
            mb.add_cylinder("Mat_HardwareGold", p_shaft0, p_shaft1, 0.0018, 0.0018, segs=8)
            p_btn = hs_world(lx_edge + side * 0.014, -hs_thick * 0.55, tz)
            mb.add_box("Mat_HardwareGold", p_btn, (0.0085, 0.0046, 0.0115), rot_x=-pitch, bevel=0.0014)

    # --- F. Dual Humbuckers + Tune-O-Matic Bridge + Stopbar Tailpiece ---
    pu_w = heel_width + 0.016  # pickup width across X
    for z_pu in (-0.106, +0.024):
        build_humbucker(mb, x_center, y_fb_base, z_pu, pu_w, num_strings)

    z_bridge = +0.092
    z_stopbar = +0.146
    build_tom_bridge_and_stopbar(mb, x_center, y_fb_base, z_bridge, z_stopbar, heel_width + 0.026)

    # --- G. Tensioned 3D Metallic Strings (6 single OR 12 paired courses!) ---
    y_nut_str = y_fb_crown_top + 0.0022
    y_brg_str = y_fb_base + 0.0128
    y_stp_str = y_fb_base + 0.0072
    s_nut_span = nut_width * 0.78
    s_brg_span = heel_width * 0.86

    # Order tuner posts cleanly from treble (-X) to bass (+X)
    treble_posts = [p for s, _, p in sorted(tuner_posts, key=lambda t: t[1]) if s == -1]
    bass_posts = [p for s, _, p in sorted(tuner_posts, key=lambda t: t[1], reverse=True) if s == +1]
    ordered_posts = treble_posts + bass_posts

    if num_strings == 6:
        for si in range(6):
            f = si / 5.0 - 0.5  # -0.5 (treble) .. +0.5 (bass)
            xn = x_center + f * s_nut_span
            xb = x_center + f * s_brg_span
            r_str = 0.00048 + 0.00045 * (si / 5.0)
            p_post = ordered_posts[si]
            p_nut = (xn, y_nut_str, z_nut)
            p_brg = (xb, y_brg_str, z_bridge)
            p_stp = (xb, y_stp_str, z_stopbar)
            mb.add_cylinder("Mat_StringsSteel", p_post, p_nut, r_str, r_str, segs=6, cap0=False, cap1=False)
            mb.add_cylinder("Mat_StringsSteel", p_nut, p_brg, r_str, r_str, segs=6, cap0=False, cap1=False)
            mb.add_cylinder("Mat_StringsSteel", p_brg, p_stp, r_str, r_str, segs=6, cap0=False, cap1=False)
    else:
        # 12-string: 6 paired courses (each pair separated by 2.3 mm for unmistakable double-course look!)
        pair_dx = 0.00115
        for ci in range(6):
            f = ci / 5.0 - 0.5
            xn_c = x_center + f * (s_nut_span * 0.94)
            xb_c = x_center + f * (s_brg_span * 0.94)
            for sub in (0, 1):
                si = ci * 2 + sub
                dx = -pair_dx if sub == 0 else +pair_dx
                r_str = 0.00042 + 0.00038 * (ci / 5.0) * (1.0 if sub == 0 else 0.72)
                p_post = ordered_posts[si]
                p_nut = (xn_c + dx, y_nut_str, z_nut)
                p_brg = (xb_c + dx * 1.1, y_brg_str, z_bridge)
                p_stp = (xb_c + dx * 1.1, y_stp_str, z_stopbar)
                mb.add_cylinder("Mat_StringsSteel", p_post, p_nut, r_str, r_str, segs=6, cap0=False, cap1=False)
                mb.add_cylinder("Mat_StringsSteel", p_nut, p_brg, r_str, r_str, segs=6, cap0=False, cap1=False)
                mb.add_cylinder("Mat_StringsSteel", p_brg, p_stp, r_str, r_str, segs=6, cap0=False, cap1=False)


def build_humbucker(mb: MeshBuilder, xc: float, y_top: float, zc: float, width_x: float, num_strings: int):
    """Beveled mounting ring + twin dark bobbins + 24K gold pole-piece screws + gold cover rim."""
    # Outer beveled mounting ring
    mb.add_box("Mat_HardwareDarkMetal", (xc, y_top + 0.0032, zc), (width_x + 0.014, 0.0064, 0.044), bevel=0.0012)
    # 4 tiny gold mounting ring corner screws
    for sx in (-1, 1):
        for sz in (-1, 1):
            mb.add_cylinder(
                "Mat_HardwareGold",
                (xc + sx * (width_x * 0.5 + 0.0035), y_top + 0.0060, zc + sz * 0.0185),
                (xc + sx * (width_x * 0.5 + 0.0035), y_top + 0.0074, zc + sz * 0.0185),
                0.0014, 0.0014, segs=8
            )
    # Twin bobbins (neck-side and bridge-side coils) with crisp recessed gold accent frame
    mb.add_box("Mat_HardwareGold", (xc, y_top + 0.0058, zc), (width_x + 0.003, 0.0034, 0.036), bevel=0.0006)
    for cz in (-0.0084, +0.0084):
        mb.add_box("Mat_HardwareDarkMetal", (xc, y_top + 0.0086, zc + cz), (width_x - 0.001, 0.0056, 0.0152), bevel=0.0012)
        # 6 gold pole pieces per coil rising slightly proud of dark bobbin
        for pi in range(6):
            f = pi / 5.0 - 0.5
            px = xc + f * (width_x - 0.014)
            mb.add_cylinder(
                "Mat_HardwareGold",
                (px, y_top + 0.0112, zc + cz),
                (px, y_top + 0.0126, zc + cz),
                0.0021, 0.0021, segs=8
            )


def build_tom_bridge_and_stopbar(mb: MeshBuilder, xc: float, y_top: float, z_bridge: float, z_stopbar: float, width_x: float):
    """24K brushed gold Tune-O-Matic bridge (slightly canted 3°) + heavy stopbar tailpiece with studs."""
    yaw = math.radians(-3.0)
    # TOM bridge bar
    mb.add_box("Mat_HardwareGold", (xc, y_top + 0.0082, z_bridge), (width_x, 0.0086, 0.0125), rot_y=yaw, bevel=0.0012)
    # 2 bridge posts + thumbwheels
    for sx in (-1, 1):
        px = xc + sx * (width_x * 0.44)
        pz = z_bridge + sx * math.sin(yaw) * (width_x * 0.44)
        mb.add_cylinder("Mat_HardwareGold", (px, y_top, pz), (px, y_top + 0.0135, pz), 0.0032, 0.0032, segs=10)
        mb.add_cylinder("Mat_HardwareGold", (px, y_top + 0.002, pz), (px, y_top + 0.005, pz), 0.0062, 0.0062, segs=12)
    # 6 bright metallic saddles
    for si in range(6):
        f = si / 5.0 - 0.5
        sx_p = xc + f * (width_x * 0.72)
        sz_p = z_bridge + f * math.sin(yaw) * (width_x * 0.72)
        mb.add_box("Mat_FretNickelSilver", (sx_p, y_top + 0.0124, sz_p), (0.0055, 0.0034, 0.0068), rot_y=yaw, bevel=0.0006)

    # Heavy curved stopbar tailpiece (horizontal cylinder + 2 slotted stud anchors)
    p0 = (xc - width_x * 0.46, y_top + 0.0068, z_stopbar)
    p1 = (xc + width_x * 0.46, y_top + 0.0068, z_stopbar)
    mb.add_cylinder("Mat_HardwareGold", p0, p1, 0.0065, 0.0065, segs=14)
    for sx in (-1, 1):
        px = xc + sx * (width_x * 0.44)
        mb.add_cylinder("Mat_HardwareGold", (px, y_top, z_stopbar), (px, y_top + 0.0110, z_stopbar), 0.0058, 0.0058, segs=12)


# ---------------------------------------------------------------------------
# 3. Twin Custom Sculpted Carbon-Fiber Pickguards + Controls + Switches + Strap Pins
# ---------------------------------------------------------------------------
def build_pickguards_and_controls(mb: MeshBuilder):
    y_top = BODY_HALF_THICK + 0.0010
    pg_h = 0.0024

    def add_pickguard_plate(ctrl_pts):
        poly = catmull_rom_closed(ctrl_pts, samples_per_seg=6)
        if signed_area_2d(poly) < 0:
            poly = poly[::-1]
        min_x, max_x = poly[:, 0].min(), poly[:, 0].max()
        min_z, max_z = poly[:, 1].min(), poly[:, 1].max()
        sp = max(max_x - min_x, max_z - min_z)
        n = len(poly)
        inner = inset_polygon_2d(poly, 0.0018)

        r_bot = [mb.add_vert((poly[i][0], y_top - 0.0004, poly[i][1]), ((poly[i][0] - min_x) / sp, (poly[i][1] - min_z) / sp)) for i in range(n)]
        r_top = [mb.add_vert((inner[i][0], y_top + pg_h, inner[i][1]), ((inner[i][0] - min_x) / sp, (inner[i][1] - min_z) / sp)) for i in range(n)]
        # Crisp gold-beveled perimeter edge on carbon pickguard!
        for i in range(n):
            j = (i + 1) % n
            mb.add_quad("Mat_HardwareGold", r_bot[i], r_top[i], r_top[j], r_bot[j])
        tris = ear_clip_triangulate(inner)
        for ia, ib, ic in tris:
            mb.add_tri("Mat_PickguardCarbon", r_top[ia], r_top[ic], r_top[ib])
            mb.add_tri("Mat_PickguardCarbon", r_bot[ia], r_bot[ib], r_bot[ic])

    # Lower Treble Wing Pickguard (modern sculpted EDS-1275 lower wing!)
    pg_lower = [
        (-0.088, -0.118),
        (-0.084, -0.042),
        (-0.088, +0.056),
        (-0.116, +0.058),
        (-0.132, +0.008),
        (-0.132, -0.072),
        (-0.118, -0.115),
    ]
    add_pickguard_plate(pg_lower)

    # Center Twin-Neck Bridge Guard (sweeping carbon shield between the two necks!)
    pg_center = [
        (+0.062, -0.135),
        (+0.060, -0.020),
        (+0.056, +0.062),
        (+0.030, +0.074),
        (+0.002, +0.062),
        (-0.002, -0.020),
        (-0.004, -0.135),
        (+0.030, -0.172),
    ]
    add_pickguard_plate(pg_center)

    # Upper Bass Wing Pickguard Accent (sleek chamfered guard tucked cleanly inside upper bout!)
    pg_upper = [
        (+0.148, -0.118),
        (+0.180, -0.145),
        (+0.190, -0.095),
        (+0.178, -0.020),
        (+0.182, +0.056),
        (+0.150, +0.054),
        (+0.148, -0.040),
    ]
    add_pickguard_plate(pg_upper)

    # --- 4 Knurled 24K Gold Speed Knobs (2 Vol + 2 Tone along lower rear arc!) ---
    knob_coords = [
        (-0.122, +0.082),
        (-0.138, +0.126),
        (-0.098, +0.132),
        (-0.114, +0.174),
    ]
    for kx, kz in knob_coords:
        # Base skirt washer
        mb.add_cylinder("Mat_HardwareDarkMetal", (kx, y_top, kz), (kx, y_top + 0.0020, kz), 0.0112, 0.0112, segs=16)
        # Main brushed gold knurled speed knob body
        mb.add_cylinder("Mat_HardwareGold", (kx, y_top + 0.0020, kz), (kx, y_top + 0.0145, kz), 0.0102, 0.0092, segs=18)
        # Top recessed obsidian pointer cap
        mb.add_cylinder("Mat_HardwareDarkMetal", (kx, y_top + 0.0145, kz), (kx, y_top + 0.0154, kz), 0.0070, 0.0070, segs=14)

    # --- 3-Way NECK SELECTOR Toggle Switch (hero centerpiece between necks on carbon shield!) ---
    # Plus 3-Way Pickup Selector Switch near lower controls!
    for sx, sz, tilt_x in ((+0.030, +0.025, 0.22), (-0.118, +0.024, -0.18)):
        mb.add_cylinder("Mat_HardwareDarkMetal", (sx, y_top + pg_h, sz), (sx, y_top + pg_h + 0.0014, sz), 0.0115, 0.0115, segs=16)
        mb.add_cylinder("Mat_HardwareGold", (sx, y_top + pg_h + 0.0014, sz), (sx, y_top + pg_h + 0.0052, sz), 0.0052, 0.0046, segs=6)
        p0 = (sx, y_top + pg_h + 0.0045, sz)
        p1 = (sx + math.sin(tilt_x) * 0.017, y_top + pg_h + 0.0045 + math.cos(tilt_x) * 0.017, sz)
        mb.add_cylinder("Mat_FretNickelSilver", p0, p1, 0.0016, 0.0014, segs=8)
        mb.add_sphere("Mat_HardwareGold", p1, 0.0042, rings=6, segs=10)

    # --- Recessed Oval Gold Output Jack Plate (lower rear edge!) ---
    jx, jz = -0.072, +0.188
    mb.add_cylinder("Mat_HardwareGold", (jx, y_top, jz), (jx, y_top + 0.0022, jz), 0.0135, 0.0128, segs=16)
    mb.add_cylinder("Mat_HardwareDarkMetal", (jx, y_top + 0.0022, jz), (jx, y_top + 0.0038, jz), 0.0068, 0.0068, segs=12)

    # --- Dual Heavy 24K Gold Strap Buttons (Upper Horn Tip + Rear Tail Center!) ---
    # Upper horn strap button pointing along (-Z)
    mb.add_cylinder("Mat_HardwareGold", (+0.198, 0.0, -0.219), (+0.198, 0.0, -0.233), 0.0045, 0.0075, segs=12)
    # Rear tail strap button pointing along (+Z)
    mb.add_cylinder("Mat_HardwareGold", (+0.030, 0.0, +0.231), (+0.030, 0.0, +0.246), 0.0045, 0.0075, segs=12)


# ---------------------------------------------------------------------------
# 4. Exact Fret-Aligned Dual Emissive Fretboard Textures (Cyan Lower + Gold Upper)
# ---------------------------------------------------------------------------
def generate_fretboard_textures(z_nut: float, prefix: str, accent_rgb: tuple, style: str):
    """
    Generates crisp 1024x2048 UV-matched jet-ebony fretboard Albedo + Emission maps
    where every inlay lands at the exact midpoint between logarithmic frets (3, 5, 7, 9, 12, 15, 17, 19, 21)!
    UV convention: U in [0..1] across width, V in [0..1] from z_nut (0) to z_fb_end (1).
    Note PIL y=0 is TOP of image (V=1 in Unity!), y=H-1 is BOTTOM of image (V=0 in Unity!).
    """
    W, H = 1024, 2048
    z_fb_end = fret_z(z_nut, NUM_FRETS) + 0.016

    # Dark jet-ebony fine woodgrain base
    rng = np.random.default_rng(42 if style == "cyan" else 99)
    grain_x = rng.normal(0, 1.0, (1, W))
    # Smooth vertical streak wood pores
    grain = np.repeat(grain_x, H, axis=0)
    fine = rng.normal(0, 0.35, (H, W))
    # Subtle sinusoidal figure
    yy = np.linspace(0, 18 * math.pi, H)[:, None]
    xx = np.linspace(0, 10 * math.pi, W)[None, :]
    wave = np.sin(xx + 0.6 * np.sin(yy * 0.2)) * 0.35
    val = np.clip(16.0 + 4.5 * grain + 2.5 * fine + 3.0 * wave, 8, 34)

    alb_arr = np.zeros((H, W, 3), dtype=np.uint8)
    alb_arr[:, :, 0] = np.clip(val * 0.92, 0, 255).astype(np.uint8)
    alb_arr[:, :, 1] = np.clip(val * 0.96, 0, 255).astype(np.uint8)
    alb_arr[:, :, 2] = np.clip(val * 1.15, 0, 255).astype(np.uint8)

    alb = Image.fromarray(alb_arr, mode="RGB")
    emis = Image.new("RGB", (W, H), (0, 0, 0))
    da = ImageDraw.Draw(alb)
    de = ImageDraw.Draw(emis)

    ac = accent_rgb
    ac_dim = tuple(int(c * 0.48) for c in ac)
    ac_bright = tuple(min(255, int(c * 1.15 + 30)) for c in ac)

    # Crisp anodized edge binding strips along left & right fretboard borders
    bw = 26
    da.rectangle([0, 0, bw, H], fill=ac_dim)
    da.rectangle([W - bw, 0, W, H], fill=ac_dim)
    da.rectangle([bw - 8, 0, bw, H], fill=ac)
    da.rectangle([W - bw, 0, W - bw + 8, H], fill=ac)
    de.rectangle([bw - 8, 0, bw, H], fill=ac_dim)
    de.rectangle([W - bw, 0, W - bw + 8, H], fill=ac_dim)

    # Exact fret-midpoint inlays!
    inlay_frets = [3, 5, 7, 9, 12, 15, 17, 19, 21]
    for fn in inlay_frets:
        z_prev = z_nut if fn == 1 else fret_z(z_nut, fn - 1)
        z_curr = fret_z(z_nut, fn)
        z_mid = 0.5 * (z_prev + z_curr)
        v_mid = (z_mid - z_nut) / (z_fb_end - z_nut)
        v_span = (z_curr - z_prev) / (z_fb_end - z_nut)

        # Unity V=0 is bottom (y=H-1), V=1 is top (y=0)
        cy = int(round((1.0 - v_mid) * (H - 1)))
        ry = max(14, int(round(v_span * H * 0.30)))
        rx = int(W * (0.24 if fn == 12 else 0.17))

        if style == "cyan":
            # Lower 6-string: Stage Noir split-diamond / razor chevron inlays!
            if fn == 12:
                # Double twin-diamonds at 12th fret
                for ox in (-W * 0.21, +W * 0.21):
                    cx = int(W * 0.5 + ox)
                    pts = [(cx, cy - ry), (cx + rx * 0.55, cy), (cx, cy + ry), (cx - rx * 0.55, cy)]
                    da.polygon(pts, fill=ac_bright, outline=ac)
                    de.polygon(pts, fill=ac)
            else:
                cx = W // 2
                pts = [(cx, cy - ry), (cx + rx, cy), (cx, cy + ry), (cx - rx, cy)]
                da.polygon(pts, fill=ac_bright, outline=ac)
                de.polygon(pts, fill=ac)
                # Sleek dark micro-core slit inside diamond
                pts_in = [(cx, cy - int(ry * 0.42)), (cx + int(rx * 0.42), cy), (cx, cy + int(ry * 0.42)), (cx - int(rx * 0.42), cy)]
                da.polygon(pts_in, fill=(10, 18, 30))
                de.polygon(pts_in, fill=(0, 0, 0))
        else:
            # Upper 12-string: Prestige Forge Gold twin-crown / split-trapezoid inlays!
            if fn == 12:
                # Iconic 3-peak gold Hydra crown emblem at 12th fret (tall peaks so it reads sharply on the 1:7.6 fretboard!)
                cx = W // 2
                cw = int(W * 0.34)
                ch = max(28, int(ry * 1.55))
                pts = [
                    (cx - cw, cy + int(ch * 0.75)),
                    (cx - cw, cy - int(ch * 0.85)),
                    (cx - cw // 2, cy + int(ch * 0.05)),
                    (cx, cy - int(ch * 1.25)),
                    (cx + cw // 2, cy + int(ch * 0.05)),
                    (cx + cw, cy - int(ch * 0.85)),
                    (cx + cw, cy + int(ch * 0.75)),
                ]
                da.polygon(pts, fill=ac_bright, outline=ac)
                de.polygon(pts, fill=ac)
            else:
                cx = W // 2
                w_top = int(rx * 1.35)
                w_bot = int(rx * 0.95)
                # Split twin-bar gold blocks (instantly distinct from lower cyan diamonds!)
                gap = 22
                for sign in (-1, +1):
                    x0 = cx + sign * gap
                    x1 = cx + sign * (gap + w_top)
                    x2 = cx + sign * (gap + w_bot)
                    pts = [(x0, cy - ry), (x1, cy - int(ry * 0.7)), (x2, cy + int(ry * 0.7)), (x0, cy + ry)]
                    da.polygon(pts, fill=ac_bright, outline=ac)
                    de.polygon(pts, fill=ac)

    # Subtle bloom blur on emission map for lush emissive bleed
    emis_glow = emis.filter(ImageFilter.GaussianBlur(radius=6))
    emis = Image.fromarray(np.clip(np.array(emis, dtype=np.int16) + (np.array(emis_glow, dtype=np.int16) * 0.65).astype(np.int16), 0, 255).astype(np.uint8))

    alb_path = os.path.join(TEX_DIR, f"{prefix}_albedo.png")
    emis_path = os.path.join(TEX_DIR, f"{prefix}_emission.png")
    alb.save(alb_path, format="PNG")
    emis.save(emis_path, format="PNG")
    return alb_path, emis_path


# ---------------------------------------------------------------------------
# 5. Instant 2D Orthographic Silhouette & Anchor Verification Plot
# ---------------------------------------------------------------------------
def render_ortho_preview(mb: MeshBuilder, body_poly: np.ndarray):
    W, H = 1800, 900
    im = Image.new("RGB", (W, H), (7, 11, 20))
    draw = ImageDraw.Draw(im)

    # Map Z in [-0.78, +0.28] -> px [80 .. 1720]; X in [-0.24, +0.28] -> py [820 .. 80] (+X UP!)
    def to_px(x, z):
        u = (z - (-0.78)) / (0.28 - (-0.78))
        v = (x - (-0.24)) / (0.28 - (-0.24))
        return (int(80 + u * (W - 160)), int(H - 80 - v * (H - 160)))

    # Subtle 10cm grid
    for zg in np.arange(-0.7, 0.3, 0.1):
        p0, p1 = to_px(-0.24, zg), to_px(0.28, zg)
        draw.line([p0, p1], fill=(18, 27, 44), width=1)
    for xg in np.arange(-0.2, 0.3, 0.1):
        p0, p1 = to_px(xg, -0.78), to_px(xg, 0.28)
        draw.line([p0, p1], fill=(18, 27, 44), width=1)

    # Reference DefaultGuitar world bounds box (dashed-like outline)
    dg_box = [to_px(-0.15, -0.69), to_px(+0.16, -0.69), to_px(+0.16, +0.23), to_px(-0.15, +0.23)]
    draw.polygon(dg_box, outline=(100, 116, 139))

    mat_colors = {
        "Mat_BodyFlameMaple": (110, 26, 48),
        "Mat_BindingCyan": (0, 211, 255),
        "Mat_NeckEbonySatin": (38, 44, 58),
        "Mat_FretboardLowerCyan": (18, 56, 74),
        "Mat_FretboardUpperGold": (76, 62, 22),
        "Mat_PickguardCarbon": (28, 36, 52),
        "Mat_HardwareGold": (250, 204, 21),
        "Mat_HardwareDarkMetal": (20, 24, 34),
        "Mat_FretNickelSilver": (210, 222, 238),
        "Mat_StringsSteel": (235, 245, 255),
    }

    draw_order = [
        "Mat_NeckEbonySatin",
        "Mat_BodyFlameMaple",
        "Mat_BindingCyan",
        "Mat_PickguardCarbon",
        "Mat_FretboardLowerCyan",
        "Mat_FretboardUpperGold",
        "Mat_HardwareDarkMetal",
        "Mat_HardwareGold",
        "Mat_FretNickelSilver",
        "Mat_StringsSteel",
    ]
    verts = mb.verts
    for mat in draw_order:
        tris = mb.groups.get(mat, [])
        col = mat_colors.get(mat, (180, 180, 180))
        for a, b, c in tris:
            pa, pb, pc = verts[a], verts[b], verts[c]
            # Only draw front-facing (+Y) or outline tris for clean top-down preview
            n = np.cross(np.array(pb) - np.array(pa), np.array(pc) - np.array(pa))
            if n[1] >= -1e-6 or mat in ("Mat_StringsSteel", "Mat_FretNickelSilver", "Mat_BindingCyan", "Mat_HardwareGold"):
                pts = [to_px(pa[0], pa[2]), to_px(pb[0], pb[2]), to_px(pc[0], pc[2])]
                draw.polygon(pts, fill=col)

    # Overlay DefaultGuitar IK Anchors!
    anchor_styles = [
        ("MountPoint", (34, 197, 94), 10),
        ("KnuckleFret1", (0, 211, 255), 11),
        ("KnuckleFret20", (0, 211, 255), 11),
        ("PickTarget", (250, 204, 21), 11),
        ("StrumTarget", (249, 115, 22), 8),
    ]
    # Fret line between KnuckleFret1 and KnuckleFret20
    draw.line(
        [
            to_px(ANCHORS_WORLD["KnuckleFret1"][0], ANCHORS_WORLD["KnuckleFret1"][2]),
            to_px(ANCHORS_WORLD["KnuckleFret20"][0], ANCHORS_WORLD["KnuckleFret20"][2]),
        ],
        fill=(0, 211, 255),
        width=3,
    )
    for name, col, r in anchor_styles:
        p = ANCHORS_WORLD[name]
        px, py = to_px(p[0], p[2])
        draw.ellipse([px - r, py - r, px + r, py + r], fill=col, outline=(255, 255, 255), width=2)
        draw.text((px + 14, py - 8), name, fill=col)

    out_png = os.path.join(RENDER_DIR, "mesh_preview_ortho.png")
    im.save(out_png)
    return out_png


def main():
    mb = MeshBuilder()

    # 1. Sculpted Asymmetric Double-Neck Body + 3D Electric-Cyan Binding
    body_poly = build_hydra_body(mb)

    # 2. Lower 6-String Playable Neck (exact DefaultGuitar IK alignment!)
    build_neck_assembly(
        mb=mb,
        x_center=X_LOWER,
        z_nut=Z_NUT_LOWER,
        nut_width=0.042,
        heel_width=0.054,
        fb_mat="Mat_FretboardLowerCyan",
        num_strings=6,
        headstock_len=0.168,
        headstock_width=0.072,
    )

    # 3. Upper 12-String Second Neck (parallel +15cm above playable neck!)
    build_neck_assembly(
        mb=mb,
        x_center=X_UPPER,
        z_nut=Z_NUT_UPPER,
        nut_width=0.048,
        heel_width=0.058,
        fb_mat="Mat_FretboardUpperGold",
        num_strings=12,
        headstock_len=0.214,
        headstock_width=0.082,
    )

    # 4. Twin Custom Carbon Pickguards + Controls + Toggle Switches + Strap Buttons
    build_pickguards_and_controls(mb)

    # 5. Export Wavefront OBJ + MTL
    obj_path = os.path.join(MESH_DIR, "fretshift_hydra_doubleneck.obj")
    n_verts, n_tris = mb.write_obj(obj_path, "fretshift_hydra_doubleneck.mtl")

    # 6. Generate exact fret-aligned dual emissive fretboard textures
    fb_lo_a, fb_lo_e = generate_fretboard_textures(Z_NUT_LOWER, "hydra_fretboard_lower_cyan", (0, 211, 255), "cyan")
    fb_hi_a, fb_hi_e = generate_fretboard_textures(Z_NUT_UPPER, "hydra_fretboard_upper_gold", (250, 204, 21), "gold")

    # 7. Instant orthographic silhouette & anchor preview
    ortho_png = render_ortho_preview(mb, body_poly)

    verts_arr = np.array(mb.verts)
    vmin = verts_arr.min(axis=0)
    vmax = verts_arr.max(axis=0)
    vsize = vmax - vmin
    print(f"BUILT CUSTOM MESH: {obj_path}")
    print(f"  Vertices: {n_verts:,} | Triangles: {n_tris:,} | Material Slots: {len(mb.groups)}")
    print(f"  Bounds min=({vmin[0]:+.3f}, {vmin[1]:+.3f}, {vmin[2]:+.3f}) max=({vmax[0]:+.3f}, {vmax[1]:+.3f}, {vmax[2]:+.3f})")
    print(f"  Size   = ({vsize[0]:.3f}, {vsize[1]:.3f}, {vsize[2]:.3f}) m  [DefaultGuitar=(0.310, 0.040, 0.920) m]")
    for mat, tris in mb.groups.items():
        print(f"    {mat:24s}: {len(tris):5d} tris")
    print(f"  Lower Fretboard Textures: {fb_lo_a}, {fb_lo_e}")
    print(f"  Upper Fretboard Textures: {fb_hi_a}, {fb_hi_e}")
    print(f"  Ortho Preview: {ortho_png}")


if __name__ == "__main__":
    main()
