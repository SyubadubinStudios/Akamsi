import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from akamsi_blender_lib import (
    PREFAB_DIR, BLEND_DIR, ensure_scene, make_mat, create_obj,
    add_box, add_cyl, add_sphere, add_lathe,
    export_hierarchy_to_akmesh,
)


def make_manasik_mats():
    return {
        "kiswah":       make_mat("MH_Kiswah",      (0.055, 0.055, 0.062), roughness=0.88, jitter=0.015),
        "kiswah_fold":  make_mat("MH_KiswahFold",  (0.075, 0.075, 0.085), roughness=0.84, jitter=0.015),
        "gold":         make_mat("MH_Gold",        (0.86, 0.68, 0.24),    roughness=0.22, metallic=0.88, emissive=0.06, jitter=0.01),
        "gold_bright":  make_mat("MH_GoldBright",  (0.95, 0.78, 0.30),    roughness=0.18, metallic=0.92, emissive=0.12, jitter=0.008),
        "silver":       make_mat("MH_Silver",      (0.86, 0.87, 0.90),    roughness=0.16, metallic=0.92, jitter=0.01),
        "black_stone":  make_mat("MH_BlackStone",  (0.11, 0.07, 0.06),    roughness=0.26, jitter=0.02),
        "marble":       make_mat("MH_Marble",      (0.94, 0.92, 0.88),    roughness=0.26, jitter=0.015),
        "marble_warm":  make_mat("MH_MarbleWarm",  (0.88, 0.84, 0.75),    roughness=0.34, jitter=0.02),
        "sandstone":    make_mat("MH_Sandstone",   (0.83, 0.77, 0.65),    roughness=0.68, jitter=0.03),
        "stone_dark":   make_mat("MH_StoneDark",   (0.56, 0.50, 0.43),    roughness=0.78, jitter=0.04),
        "granite_safa": make_mat("MH_GraniteSafa", (0.50, 0.43, 0.36),    roughness=0.92, jitter=0.06),
        "granite_dark": make_mat("MH_GraniteDark", (0.35, 0.30, 0.26),    roughness=0.94, jitter=0.06),
        "glass":        make_mat("MH_Glass",       (0.60, 0.78, 0.84),    roughness=0.06, metallic=0.15, jitter=0.008),
        "glass_dark":   make_mat("MH_GlassDark",   (0.14, 0.22, 0.28),    roughness=0.08, metallic=0.25, jitter=0.01),
        "steel":        make_mat("MH_Steel",       (0.76, 0.79, 0.82),    roughness=0.20, metallic=0.88, jitter=0.01),
        "bronze":       make_mat("MH_Bronze",      (0.46, 0.34, 0.18),    roughness=0.35, metallic=0.72, jitter=0.02),
        "mashrabiya":   make_mat("MH_Mashrabiya",  (0.36, 0.22, 0.12),    roughness=0.72, jitter=0.03),
        "emerald":      make_mat("MH_Emerald",     (0.10, 0.44, 0.28),    roughness=0.45, jitter=0.015),
        "clock_face":   make_mat("MH_ClockFace",   (0.88, 0.94, 0.88),    roughness=0.25, emissive=0.45, jitter=0.0),
        "clock_green":  make_mat("MH_ClockGreen",  (0.14, 0.68, 0.40),    roughness=0.25, emissive=0.55, jitter=0.0),
        "green_light":  make_mat("MH_GreenLight",  (0.12, 0.96, 0.36),    roughness=0.20, emissive=2.10, jitter=0.0),
        "lamp_warm":    make_mat("MH_LampWarm",    (1.00, 0.86, 0.56),    roughness=0.20, emissive=1.40, jitter=0.0),
        "sacred_stone": make_mat("MH_SacredStone", (0.64, 0.55, 0.42),    roughness=0.78, jitter=0.04),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def add_pointed_arch(name, span_w, arch_h, depth, thickness, segs, loc, rot, mat, parent):
    """Builds a real Islamic pointed arch rib/spandrel along X (thickness Z, extruded depth Y)."""
    bm = bmesh.new()
    hw = span_w * 0.5
    hd = depth * 0.5
    # Inner pointed arch profile (two circular arcs meeting at apex)
    inner_pts = []
    outer_top = arch_h + thickness
    for i in range(segs + 1):
        t = i / segs  # 0..1 from left (-hw) to right (+hw)
        x = -hw + t * span_w
        # Pointed Gothic/Islamic arch curve: smooth arch rising sharply to crisp apex at x=0
        u = 1.0 - abs(x) / hw  # 0 at piers, 1 at center
        z = arch_h * (u ** 0.58)
        inner_pts.append((x, z))

    # Build spandrel quads filling between inner arch curve and rectangular top lintel
    for i in range(segs):
        x0, z0 = inner_pts[i]
        x1, z1 = inner_pts[i + 1]
        # Front (-Y) and Back (+Y) quads
        f0 = bm.verts.new((x0, -hd, z0))
        f1 = bm.verts.new((x1, -hd, z1))
        f2 = bm.verts.new((x1, -hd, outer_top))
        f3 = bm.verts.new((x0, -hd, outer_top))
        b0 = bm.verts.new((x0,  hd, z0))
        b1 = bm.verts.new((x1,  hd, z1))
        b2 = bm.verts.new((x1,  hd, outer_top))
        b3 = bm.verts.new((x0,  hd, outer_top))
        bm.faces.new((f0, f1, f2, f3))
        bm.faces.new((b1, b0, b3, b2))
        bm.faces.new((f0, b0, b1, f1))  # underside soffit of arch
        bm.faces.new((f3, f2, b2, b3))  # top
    # Left & right vertical end caps
    xL, zL = inner_pts[0]
    xR, zR = inner_pts[-1]
    for x, z in ((xL, zL), (xR, zR)):
        v0 = bm.verts.new((x, -hd, z))
        v1 = bm.verts.new((x,  hd, z))
        v2 = bm.verts.new((x,  hd, outer_top))
        v3 = bm.verts.new((x, -hd, outer_top))
        bm.faces.new((v0, v1, v2, v3))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=False, parent=parent, location=loc, rotation=rot)


def add_crescent_finial(prefix, scale, loc, mat, parent):
    """Graceful Islamic crescent-and-orb minaret/dome finial."""
    root = make_root(prefix, loc)
    root.parent = parent
    add_cyl(f"{prefix}_rod", 0.04 * scale, 0.025 * scale, 1.8 * scale, segs=10, loc=(0, 0, 0.9 * scale), mat=mat, parent=root)
    for idx, (rz, rr) in enumerate([(0.35, 0.16), (0.85, 0.12), (1.30, 0.08)]):
        add_sphere(f"{prefix}_orb_{idx}", rr * scale, segs=10, rings=8, loc=(0, 0, rz * scale), mat=mat, parent=root)
    # Sculpted crescent horns curving upward at top
    bm = bmesh.new()
    segs = 14
    r_c = 0.24 * scale
    cz = 1.85 * scale
    rings = []
    for i in range(segs + 1):
        t = i / segs  # 0..1 along arc from -130 deg to +130 deg around bottom
        a = -math.pi * 0.72 + t * math.pi * 1.44
        cx = math.sin(a) * r_c
        pz = cz - math.cos(a) * r_c
        rad = math.sin(t * math.pi) * 0.055 * scale + 0.008 * scale
        ring = []
        for s in range(6):
            sa = s / 6 * math.tau
            dx = math.sin(a) * math.cos(sa) * rad
            dz = -math.cos(a) * math.cos(sa) * rad
            dy = math.sin(sa) * rad * 0.75
            ring.append(bm.verts.new((cx + dx, dy, pz + dz)))
        rings.append(ring)
    for i in range(segs):
        for s in range(6):
            s2 = (s + 1) % 6
            bm.faces.new((rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj(f"{prefix}_cresc", bm, mat=mat, smooth=True, parent=root)
    return root


# =====================================================================
# 1. KA'BAH (Authentic proportions 11.7m x 10.1m x 13.1m)
# Local orientation: door wall on -Y in Blender (+Z in Akamsi),
# Hajar Aswad at (-X, -Y) corner, Hijr Ismail side on +X!
# =====================================================================
def build_kabah(M, loc=(0, 0, 0)):
    root = make_root("kabah", loc)
    W, D, H = 11.70, 10.10, 13.10

    # 1. Syadzarwan (sloped white marble collar plinth anchored below floor)
    bm_sy = bmesh.new()
    bw, bd = (W + 1.05) * 0.5, (D + 1.05) * 0.5
    tw, td = (W + 0.24) * 0.5, (D + 0.24) * 0.5
    z_bot, z_mid, z_top = -0.15, 0.14, 0.48
    vb = [bm_sy.verts.new((-bw, -bd, z_bot)), bm_sy.verts.new((bw, -bd, z_bot)), bm_sy.verts.new((bw, bd, z_bot)), bm_sy.verts.new((-bw, bd, z_bot))]
    vm = [bm_sy.verts.new((-bw, -bd, z_mid)), bm_sy.verts.new((bw, -bd, z_mid)), bm_sy.verts.new((bw, bd, z_mid)), bm_sy.verts.new((-bw, bd, z_mid))]
    vt = [bm_sy.verts.new((-tw, -td, z_top)), bm_sy.verts.new((tw, -td, z_top)), bm_sy.verts.new((tw, td, z_top)), bm_sy.verts.new((-tw, td, z_top))]
    for i in range(4):
        j = (i + 1) % 4
        bm_sy.faces.new((vb[i], vb[j], vm[j], vm[i]))
        bm_sy.faces.new((vm[i], vm[j], vt[j], vt[i]))
    bm_sy.faces.new(vt)
    bmesh.ops.recalc_face_normals(bm_sy, faces=bm_sy.faces)
    create_obj("kb_syadzarwan", bm_sy, mat=M["marble"], parent=root)

    # Brass Kiswah tie-down rings along the Syadzarwan marble skirt
    for sx in (-1, 1):
        for k in range(5):
            y = -3.8 + k * 1.9
            add_cyl(f"kb_ring_s_{sx}_{k}", 0.08, 0.08, 0.08, segs=8, loc=(sx * (W * 0.5 + 0.30), y, 0.34), rot=(0, math.pi * 0.5, 0), mat=M["gold"], parent=root)
    for sy in (-1, 1):
        for k in range(5):
            x = -4.4 + k * 2.2
            add_cyl(f"kb_ring_f_{sy}_{k}", 0.08, 0.08, 0.08, segs=8, loc=(x, sy * (D * 0.5 + 0.30), 0.34), rot=(math.pi * 0.5, 0, 0), mat=M["gold"], parent=root)

    # 2. Main Kiswah black silk draped body with subtle vertical fabric ripples
    add_box("kb_core", (W, D, H - 0.35), loc=(0, 0, 0.35 + (H - 0.35) * 0.5), mat=M["kiswah"], parent=root, bevel=0.06)
    # Subtle vertical pleated drape strips along corners and mid-walls for rich silk shading
    for k in range(7):
        x = -4.8 + k * 1.6
        for sy in (-1, 1):
            add_box(f"kb_drape_y_{sy}_{k}", (0.14, 0.04, H - 1.1), loc=(x, sy * (D * 0.5 + 0.01), 6.8), mat=M["kiswah_fold"], parent=root)
    for k in range(6):
        y = -4.0 + k * 1.6
        for sx in (-1, 1):
            add_box(f"kb_drape_x_{sx}_{k}", (0.04, 0.14, H - 1.1), loc=(sx * (W * 0.5 + 0.01), y, 6.8), mat=M["kiswah_fold"], parent=root)

    # Roof marble parapet wall surrounding slightly recessed marble terrace
    for sx in (-1, 1):
        add_box(f"kb_rpar_x_{sx}", (0.35, D + 0.12, 0.36), loc=(sx * (W * 0.5 - 0.12), 0, H + 0.10), mat=M["marble_warm"], parent=root, bevel=0.02)
    for sy in (-1, 1):
        add_box(f"kb_rpar_y_{sy}", (W + 0.12, 0.35, 0.36), loc=(0, sy * (D * 0.5 - 0.12), H + 0.10), mat=M["marble_warm"], parent=root, bevel=0.02)
    add_box("kb_roof_deck", (W - 0.4, D - 0.4, 0.16), loc=(0, 0, H - 0.04), mat=M["marble"], parent=root)

    # 3. Iconic Embroidered Golden Hizam Belt (~9.2m) + upper/lower border strips + Samadiyyah calligraphic medallions!
    add_box("kb_hizam_bg", (W + 0.10, D + 0.10, 0.96), loc=(0, 0, 9.25), mat=M["gold"], parent=root, bevel=0.02)
    add_box("kb_hizam_top", (W + 0.14, D + 0.14, 0.10), loc=(0, 0, 9.80), mat=M["gold_bright"], parent=root)
    add_box("kb_hizam_bot", (W + 0.14, D + 0.14, 0.10), loc=(0, 0, 8.70), mat=M["gold_bright"], parent=root)
    # Sculpted calligraphic cartouche plaques around Hizam (4 plaques per face)
    for sy in (-1, 1):
        for k in range(4):
            x = -4.05 + k * 2.70
            add_box(f"kb_hcart_y_{sy}_{k}", (2.15, 0.05, 0.68), loc=(x, sy * (D * 0.5 + 0.06), 9.25), mat=M["gold_bright"], parent=root, bevel=0.015)
            # Small glowing Qandil lamp medallions beneath Hizam
            add_sphere(f"kb_med_y_{sy}_{k}", 0.34, segs=10, rings=8, scale=(1.2, 0.25, 0.85), loc=(x, sy * (D * 0.5 + 0.04), 7.85), mat=M["gold"], parent=root)
    for sx in (-1, 1):
        for k in range(4):
            y = -3.45 + k * 2.30
            add_box(f"kb_hcart_x_{sx}_{k}", (0.05, 1.85, 0.68), loc=(sx * (W * 0.5 + 0.06), y, 9.25), mat=M["gold_bright"], parent=root, bevel=0.015)
            add_sphere(f"kb_med_x_{sx}_{k}", 0.32, segs=10, rings=8, scale=(0.25, 1.2, 0.85), loc=(sx * (W * 0.5 + 0.04), y, 7.85), mat=M["gold"], parent=root)

    # Secondary lower embroidered verse band (7.2m) & corner diamond motifs
    add_box("kb_subband", (W + 0.08, D + 0.08, 0.12), loc=(0, 0, 8.35), mat=M["gold"], parent=root)

    # 4. Ornate Bab al-Ka'bah (Golden Double Door) & Burqa Embroidered Curtain on front wall (-Y, x=-3.25)
    dx, dy = -3.25, -(D * 0.5 + 0.04)
    # Full tall Sitara / Burqa embroidered curtain surrounding door
    add_box("kb_burqa_bg", (3.10, 0.06, 6.20), loc=(dx, dy, 4.95), mat=M["kiswah_fold"], parent=root, bevel=0.015)
    add_box("kb_burqa_frame_t", (3.16, 0.08, 0.16), loc=(dx, dy - 0.02, 8.05), mat=M["gold_bright"], parent=root)
    for sx in (-1, 1):
        add_box(f"kb_burqa_fl_{sx}", (0.14, 0.08, 6.25), loc=(dx + sx * 1.50, dy - 0.02, 4.95), mat=M["gold"], parent=root)
    # Ornate arched gold embroidered top panel above the door
    add_box("kb_burqa_arch", (2.60, 0.08, 1.35), loc=(dx, dy - 0.03, 7.15), mat=M["gold"], parent=root, bevel=0.02)
    add_sphere("kb_burqa_oval", 0.55, segs=12, rings=8, scale=(1.15, 0.2, 0.85), loc=(dx, dy - 0.06, 6.00), mat=M["gold_bright"], parent=root)
    # Solid Gold Bab al-Ka'bah double doors (elevated ~2.1m above floor)
    add_box("kb_door_frame", (2.15, 0.14, 3.35), loc=(dx, dy - 0.03, 3.78), mat=M["gold"], parent=root, bevel=0.03)
    for sx in (-1, 1):
        add_box(f"kb_dleaf_{sx}", (0.94, 0.10, 3.10), loc=(dx + sx * 0.49, dy - 0.07, 3.78), mat=M["gold_bright"], parent=root, bevel=0.02)
        # Raised geometric sunburst medallions on each door leaf
        add_sphere(f"kb_dmed1_{sx}", 0.28, segs=10, rings=8, scale=(1.0, 0.25, 1.0), loc=(dx + sx * 0.49, dy - 0.12, 4.45), mat=M["gold"], parent=root)
        add_sphere(f"kb_dmed2_{sx}", 0.24, segs=10, rings=8, scale=(1.0, 0.25, 1.0), loc=(dx + sx * 0.49, dy - 0.12, 3.20), mat=M["gold"], parent=root)

    # 5. Hajar Aswad (The Black Stone) in its iconic gleaming sculpted Silver Oval Frame (Ithar)
    # Located at eastern corner: local (-X, -Y) in Blender -> (-X, +Z) in Akamsi, height 1.50m
    hx, hy, hz = -(W * 0.5 + 0.04), -(D * 0.5 + 0.04), 1.50
    add_sphere("kb_hajar_silver", 0.36, segs=16, rings=12, scale=(0.82, 0.82, 1.24), loc=(hx, hy, hz), rot=(0, 0, math.pi * 0.25), mat=M["silver"], parent=root)
    add_sphere("kb_hajar_rim", 0.28, segs=14, rings=10, scale=(0.75, 0.75, 1.15), loc=(hx - 0.08, hy - 0.08, hz), rot=(0, 0, math.pi * 0.25), mat=M["silver"], parent=root)
    add_sphere("kb_hajar_stone", 0.18, segs=12, rings=10, scale=(0.72, 0.72, 1.05), loc=(hx - 0.14, hy - 0.14, hz), rot=(0, 0, math.pi * 0.25), mat=M["black_stone"], parent=root)

    # 6. Mizab al-Rahmah (Golden Rain Spout) projecting over Hijr Ismail (+X side, height 12.85m)
    add_box("kb_mizab_body", (2.15, 0.32, 0.24), loc=(W * 0.5 + 0.95, 0, 12.85), mat=M["gold_bright"], parent=root, bevel=0.025)
    add_box("kb_mizab_lip", (0.18, 0.38, 0.32), loc=(W * 0.5 + 2.02, 0, 12.88), mat=M["gold"], parent=root, bevel=0.02)
    return root


# =====================================================================
# 2. MAQAM IBRAHIM (Golden Filigree Cupola & Crystal Shrine)
# =====================================================================
def build_maqam_ibrahim(M, loc=(0, 0, 0)):
    root = make_root("maqam_ibrahim", loc)
    # Stepped octagonal marble plinth
    add_cyl("mi_base0", 1.15, 1.08, 0.22, segs=8, loc=(0, 0, 0.11), mat=M["marble"], parent=root, smooth=False)
    add_cyl("mi_base1", 0.92, 0.86, 0.26, segs=8, loc=(0, 0, 0.35), mat=M["marble_warm"], parent=root, smooth=False)
    # Brass pedestal collar
    add_cyl("mi_collar_b", 0.68, 0.65, 0.14, segs=12, loc=(0, 0, 0.54), mat=M["gold"], parent=root)
    # Inner sacred stone visible through glass
    add_cyl("mi_stone", 0.32, 0.28, 0.64, segs=10, loc=(0, 0, 0.92), mat=M["sacred_stone"], parent=root)
    # Crystal octagonal glass enclosure
    add_cyl("mi_glass", 0.54, 0.54, 1.38, segs=12, loc=(0, 0, 1.30), mat=M["glass"], parent=root)
    # Golden hexagonal filigree cage (6 vertical ornate ribs + 3 horizontal molded rings)
    for k in range(6):
        a = k / 6 * math.tau
        add_cyl(f"mi_rib_{k}", 0.032, 0.032, 1.46, segs=8, loc=(math.cos(a) * 0.60, math.sin(a) * 0.60, 1.32), mat=M["gold_bright"], parent=root)
    for rz in (0.68, 1.32, 1.98):
        add_cyl(f"mi_ring_{rz:.1f}", 0.64, 0.64, 0.09, segs=12, loc=(0, 0, rz), mat=M["gold"], parent=root)
    # Ribbed golden cupola dome & slender crescent finial
    add_lathe("mi_dome", [
        (0.66, 2.00), (0.64, 2.18), (0.52, 2.42), (0.30, 2.60), (0.10, 2.70), (0.0, 2.74)
    ], segs=16, mat=M["gold_bright"], parent=root)
    add_crescent_finial("mi_fin", 0.34, (0, 0, 2.72), M["gold_bright"], root)
    return root


# =====================================================================
# 3. TIANG MASJID (Masjidil Haram Veined Marble Column)
# =====================================================================
def build_tiang_masjid(M, loc=(0, 0, 0)):
    root = make_root("tiang_masjid", loc)
    # Stepped chamfered marble plinth (anchored slightly below 0)
    add_box("tm_base0", (1.16, 1.16, 0.42), loc=(0, 0, 0.14), mat=M["marble_warm"], parent=root, bevel=0.04)
    add_box("tm_base1", (0.94, 0.94, 0.34), loc=(0, 0, 0.50), mat=M["marble"], parent=root, bevel=0.035)
    add_cyl("tm_torus_b", 0.44, 0.38, 0.16, segs=16, loc=(0, 0, 0.74), mat=M["gold"], parent=root)
    # Tall polished marble shaft
    add_cyl("tm_shaft", 0.36, 0.34, 7.10, segs=16, loc=(0, 0, 4.35), mat=M["marble"], parent=root)
    # Decorative bronze/gold middle collar band
    add_cyl("tm_midband", 0.38, 0.38, 0.14, segs=16, loc=(0, 0, 3.80), mat=M["gold"], parent=root)
    # Carved gilded Islamic capital (muqarnas flare)
    add_lathe("tm_cap", [
        (0.35, 7.88), (0.42, 8.05), (0.50, 8.32), (0.56, 8.48), (0.58, 8.62)
    ], segs=16, mat=M["gold"], parent=root)
    add_box("tm_abacus", (1.22, 1.22, 0.24), loc=(0, 0, 8.74), mat=M["marble_warm"], parent=root, bevel=0.03)
    return root


# =====================================================================
# 4. RIWAQ HARAM (Authentic Ottoman Arched Colonnade Bay with Mini Dome!)
# Modeled directly from haram_sv1.jpg! Width 8.2m, Depth 5.2m, Height 10.6m
# =====================================================================
def build_riwaq_haram(M, loc=(0, 0, 0)):
    root = make_root("riwaq_haram", loc)
    W, D = 8.0, 4.8
    # Front marble piers on left & right (x = +-3.65, y = -2.0)
    for sx in (-1, 1):
        px = sx * 3.65
        add_box(f"rq_pb_{sx}", (1.05, 1.05, 0.55), loc=(px, -1.9, 0.18), mat=M["marble_warm"], parent=root, bevel=0.03)
        add_cyl(f"rq_col_{sx}", 0.34, 0.32, 5.10, segs=14, loc=(px, -1.9, 2.95), mat=M["marble"], parent=root)
        add_cyl(f"rq_cap_{sx}", 0.34, 0.48, 0.44, segs=12, loc=(px, -1.9, 5.65), mat=M["gold"], parent=root)
        # Rear support pier reaching solidly up to roof slab
        add_box(f"rq_rcol_{sx}", (0.85, 0.85, 9.15), loc=(px, 1.9, 4.55), mat=M["sandstone"], parent=root, bevel=0.02)

    # Graceful pointed Ottoman sandstone arch spanning the front bay!
    add_pointed_arch("rq_arch_f", 6.90, 2.45, 0.62, 0.85, 14, (0, -1.9, 5.80), (0, 0, 0), M["sandstone"], root)
    # Decorative gilded spandrel medallions above arch haunches
    for sx in (-1, 1):
        add_sphere(f"rq_med_{sx}", 0.36, segs=10, rings=8, scale=(1.0, 0.25, 1.0), loc=(sx * 2.45, -2.22, 7.65), mat=M["gold"], parent=root)

    # Cornice & crenellated Ottoman roof parapet
    add_box("rq_cornice", (W + 0.20, D + 0.30, 0.36), loc=(0, 0, 9.18), mat=M["marble_warm"], parent=root, bevel=0.03)
    for k in range(7):
        add_box(f"rq_merlon_{k}", (0.55, 0.26, 0.46), loc=(-3.3 + k * 1.10, -2.30, 9.56), mat=M["marble"], parent=root, bevel=0.02)

    # Characteristic small cream-gold Ottoman Qubbah (dome) crowning the arcade bay!
    add_cyl("rq_drum", 2.05, 1.98, 0.55, segs=16, loc=(0, 0, 9.55), mat=M["sandstone"], parent=root)
    add_lathe("rq_dome", [
        (2.00, 9.80), (1.92, 10.35), (1.52, 10.95), (0.85, 11.42), (0.24, 11.65), (0.0, 11.72)
    ], segs=16, mat=M["marble_warm"], parent=root)
    add_crescent_finial("rq_fin", 0.38, (0, 0, 11.70), M["gold"], root)

    # Warm glowing Ottoman brass hanging lantern beneath the arch!
    add_cyl("rq_lchain", 0.025, 0.025, 1.60, segs=6, loc=(0, -1.4, 7.60), mat=M["bronze"], parent=root)
    add_sphere("rq_lamp", 0.24, segs=10, rings=8, scale=(1.0, 1.0, 1.3), loc=(0, -1.4, 6.70), mat=M["lamp_warm"], parent=root)
    return root


# =====================================================================
# 5. MENARA MASJIDIL HARAM (90m Iconic Makkah Grand Mosque Minaret)
# =====================================================================
def build_menara(M, loc=(0, 0, 0)):
    root = make_root("menara", loc)
    # 1. Grand square sandstone base (z = -0.5..24m) with recessed pointed arch panels
    add_box("mn_base0", (7.4, 7.4, 24.5), loc=(0, 0, 11.75), mat=M["sandstone"], parent=root, bevel=0.14)
    add_box("mn_base_plinth", (8.2, 8.2, 3.2), loc=(0, 0, 1.1), mat=M["stone_dark"], parent=root, bevel=0.10)
    # Recessed dark arch windows on all 4 sides of base
    for rot_z in (0, math.pi * 0.5, math.pi, -math.pi * 0.5):
        ang_x, ang_y = math.sin(rot_z), -math.cos(rot_z)
        add_box(f"mn_bw_{rot_z:.1f}", (2.2, 0.22, 6.2), loc=(ang_x * 3.72, ang_y * 3.72, 15.5), rot=(0, 0, rot_z), mat=M["glass_dark"], parent=root)
    # First carved gallery balcony (z=24..27m)
    add_lathe("mn_bal1", [
        (3.8, 23.2), (4.6, 24.4), (4.9, 25.4), (4.9, 26.8), (4.5, 26.9)
    ], segs=8, mat=M["marble_warm"], parent=root, smooth=False)

    # 2. Lower octagonal shaft (z=26.5..54m) with vertical recessed fluting ribs
    add_cyl("mn_sh1", 3.25, 3.00, 28.0, segs=8, loc=(0, 0, 40.5), mat=M["marble"], parent=root, smooth=False)
    add_cyl("mn_band1", 3.30, 3.30, 1.4, segs=8, loc=(0, 0, 39.0), mat=M["sandstone"], parent=root, smooth=False)
    # Second carved gallery balcony (z=54..57.5m)
    add_lathe("mn_bal2", [
        (3.1, 53.5), (4.0, 54.8), (4.3, 55.8), (4.3, 57.2), (3.8, 57.3)
    ], segs=8, mat=M["marble_warm"], parent=root, smooth=False)

    # 3. Upper slender octagonal shaft (z=57..77m)
    add_cyl("mn_sh2", 2.45, 2.25, 20.5, segs=8, loc=(0, 0, 67.2), mat=M["marble"], parent=root, smooth=False)
    # Third upper balcony (z=77..80m)
    add_lathe("mn_bal3", [
        (2.3, 76.5), (3.1, 77.6), (3.3, 78.6), (3.3, 79.8), (2.8, 79.9)
    ], segs=8, mat=M["marble_warm"], parent=root, smooth=False)

    # 4. Open octagonal lantern pavilion (8 slender columns) + ribbed stone cupola dome!
    for k in range(8):
        a = k / 8 * math.tau
        add_cyl(f"mn_lcol_{k}", 0.22, 0.20, 6.2, segs=8, loc=(math.cos(a) * 1.95, math.sin(a) * 1.95, 83.0), mat=M["marble"], parent=root)
    add_cyl("mn_lcore", 1.15, 1.15, 5.8, segs=8, loc=(0, 0, 82.8), mat=M["lamp_warm"], parent=root)
    # Classic Makkah tapered ribbed dome (z=86..94.5m)
    add_lathe("mn_dome", [
        (2.35, 86.0), (2.25, 88.2), (1.75, 91.0), (0.95, 93.4), (0.28, 94.8), (0.0, 95.3)
    ], segs=16, mat=M["sandstone"], parent=root)
    # Tall gleaming golden crescent finial (z=95..103m)
    add_crescent_finial("mn_fin", 3.6, (0, 0, 95.0), M["gold_bright"], root)
    return root


# =====================================================================
# 6. MENARA JAM MAKKAH (Respectful Architectural Silhouette on Horizon)
# Scaled cleanly (~280m landmark on southern horizon, zero brand logos!)
# =====================================================================
def build_menara_jam(M, loc=(0, 0, 0)):
    root = make_root("menara_jam", loc)
    # Broad stepped cream-stone podium & flanking twin wings
    add_box("mj_pod", (78, 62, 54), loc=(0, 0, 26), mat=M["sandstone"], parent=root, bevel=0.8)
    for sx in (-1, 1):
        add_box(f"mj_wing_{sx}", (24, 48, 96), loc=(sx * 36, 4, 48), mat=M["marble_warm"], parent=root, bevel=0.6)
    # Central monumental stepped clock tower shaft
    add_box("mj_shaft1", (46, 44, 138), loc=(0, 0, 108), mat=M["marble"], parent=root, bevel=0.6)
    add_box("mj_shaft2", (36, 36, 56), loc=(0, 0, 196), mat=M["marble_warm"], parent=root, bevel=0.5)
    # Decorative vertical dark-bronze glass strips along shaft
    for sx in (-12, 0, 12):
        for sy in (-1, 1):
            add_box(f"mj_gls_{sx}_{sy}", (4.5, 0.8, 126), loc=(sx, sy * 22.1, 110), mat=M["glass_dark"], parent=root)

    # Iconic 4-sided Giant Illuminated Clock Faces (z=200m)!
    for rot_z in (0, math.pi * 0.5, math.pi, -math.pi * 0.5):
        nx, ny = math.sin(rot_z), -math.cos(rot_z)
        # Emerald architectural frame
        add_box(f"mj_cf_{rot_z:.1f}", (28, 1.4, 28), loc=(nx * 18.2, ny * 18.2, 200), rot=(0, 0, rot_z), mat=M["emerald"], parent=root, bevel=0.3)
        # Glowing circular clock dial
        add_cyl(f"mj_dial_{rot_z:.1f}", 11.5, 11.5, 1.8, segs=24, loc=(nx * 18.6, ny * 18.6, 200), rot=(math.pi * 0.5, 0, rot_z), mat=M["clock_face"], parent=root)
        # Clock hands
        add_box(f"mj_h1_{rot_z:.1f}", (1.1, 0.8, 8.5), loc=(nx * 19.6, ny * 19.6, 203.5), rot=(0, 0, rot_z), mat=M["stone_dark"], parent=root)
        add_box(f"mj_h2_{rot_z:.1f}", (6.5, 0.8, 1.1), loc=(nx * 19.6 + ny * 2.5, ny * 19.6 - nx * 2.5, 200), rot=(0, 0, rot_z), mat=M["stone_dark"], parent=root)
        # Illuminated emerald crest banner above clock
        add_box(f"mj_crest_{rot_z:.1f}", (22, 1.6, 5.2), loc=(nx * 18.4, ny * 18.4, 219), rot=(0, 0, rot_z), mat=M["clock_green"], parent=root)

    # Stepped jewel crown, glowing emerald spire, and colossal golden crescent!
    add_box("mj_crown1", (28, 28, 14), loc=(0, 0, 232), mat=M["gold"], parent=root, bevel=0.4)
    add_cyl("mj_crown2", 12.5, 8.5, 18, segs=8, loc=(0, 0, 248), mat=M["marble"], parent=root, smooth=False)
    add_cyl("mj_spire", 4.5, 1.6, 32, segs=12, loc=(0, 0, 273), mat=M["gold_bright"], parent=root)
    add_crescent_finial("mj_crescent", 11.5, (0, 0, 288), M["gold_bright"], root)
    return root


# =====================================================================
# 7. BUKIT SHAFA / MARWAH (Modeled directly from haram_sv2.jpg!)
# Craggy dark-tan granite bedrock outcrop behind curved steel-glass rail!
# =====================================================================
def build_bukit_safa(M, loc=(0, 0, 0)):
    root = make_root("bukit_safa", loc)
    # Raised polished marble terrace surround
    add_cyl("bs_pad", 5.2, 5.0, 0.24, segs=24, loc=(0, 0.4, 0.12), mat=M["marble"], parent=root)

    # Sculpted craggy angular Makkah granite rock outcrop (NO smooth spheres!)
    def add_crag(name, rad, scale, pos, seed, mat):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=rad)
        for v in bm.verts:
            p = v.co
            n = (
                math.sin(p.x * 2.1 + seed) * math.cos(p.y * 2.4 - seed * 1.3)
                + 0.65 * math.sin(p.z * 3.1 + p.x * 1.8 + seed * 2.1)
                + 0.35 * math.cos((p.x - p.y + p.z) * 4.2 + seed)
            )
            v.co *= (1.0 + n * 0.24)
            v.co.x *= scale[0]
            v.co.y *= scale[1]
            v.co.z *= scale[2]
            if v.co.z < -rad * scale[2] * 0.45:
                v.co.z = -rad * scale[2] * 0.45  # flat anchor base
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return create_obj(name, bm, mat=mat, smooth=False, parent=root, location=pos)

    add_crag("bs_rock_main", 2.8, (1.45, 1.15, 0.92), (0.0, 1.2, 1.35), 11, M["granite_safa"])
    add_crag("bs_rock_r",    2.0, (1.30, 1.05, 0.88), (2.2, 0.6, 1.05), 22, M["granite_dark"])
    add_crag("bs_rock_l",    2.1, (1.25, 1.10, 0.78), (-2.3, 0.8, 0.92), 33, M["granite_safa"])
    add_crag("bs_rock_top",  1.6, (1.35, 0.95, 0.80), (0.5, 1.6, 2.35), 44, M["granite_dark"])
    add_crag("bs_rock_f",    1.4, (1.50, 0.90, 0.55), (-0.4, -0.6, 0.58), 55, M["granite_safa"])

    # Sleek curved stainless-steel & glass protective enclosure railing (front -Y side, like haram_sv2.jpg!)
    segs = 10
    r_rail = 4.65
    for i in range(segs + 1):
        a = -math.pi * 0.86 + (i / segs) * math.pi * 0.72  # wide front arc around -Y
        px, py = math.cos(a) * r_rail, math.sin(a) * r_rail + 0.4
        add_cyl(f"bs_post_{i}", 0.055, 0.055, 1.25, segs=8, loc=(px, py, 0.72), mat=M["steel"], parent=root)
        if i < segs:
            a2 = -math.pi * 0.86 + ((i + 1) / segs) * math.pi * 0.72
            px2, py2 = math.cos(a2) * r_rail, math.sin(a2) * r_rail + 0.4
            mid = ((px + px2) * 0.5, (py + py2) * 0.5)
            d = math.hypot(px2 - px, py2 - py)
            ang = math.atan2(py2 - py, px2 - px)
            # Top stainless handrail
            add_cyl(f"bs_bar_{i}", 0.042, 0.042, d + 0.04, segs=8, loc=(mid[0], mid[1], 1.32), rot=(0, math.pi * 0.5, ang), mat=M["steel"], parent=root)
            # Tempered glass panel
            add_box(f"bs_gls_{i}", (d - 0.06, 0.04, 1.02), loc=(mid[0], mid[1], 0.74), rot=(0, 0, ang), mat=M["glass"], parent=root)
    return root


# =====================================================================
# 8. LAMPU HIJAU (Masjidil Haram Mil Akhdar Overhead Gantry)
# =====================================================================
def build_lampu_hijau(M, loc=(0, 0, 0)):
    root = make_root("lampu_hijau", loc)
    for sx in (-1, 1):
        px = sx * 7.2
        add_box(f"lh_base_{sx}", (0.90, 0.90, 0.45), loc=(px, 0, 0.22), mat=M["marble_warm"], parent=root, bevel=0.03)
        add_cyl(f"lh_col_{sx}", 0.30, 0.28, 9.2, segs=14, loc=(px, 0, 4.9), mat=M["marble"], parent=root)
        # Sleek vertical emerald light housings mounted on both columns
        add_box(f"lh_case_{sx}", (0.58, 0.58, 1.90), loc=(px, 0, 7.6), mat=M["steel"], parent=root, bevel=0.03)
        add_box(f"lh_glow_{sx}", (0.64, 0.64, 1.65), loc=(px, 0, 7.6), mat=M["green_light"], parent=root, bevel=0.02)
    # Overhead arch beam with glowing emerald strip across the Sa'i corridor
    add_box("lh_beam", (15.2, 0.52, 0.46), loc=(0, 0, 9.65), mat=M["marble_warm"], parent=root, bevel=0.04)
    add_box("lh_strip", (14.4, 0.58, 0.28), loc=(0, 0, 9.52), mat=M["green_light"], parent=root, bevel=0.02)
    return root


# =====================================================================
# 9. MASJID MIQAT DZULHULAIFAH (Bir Ali) — Arched Facade & Courtyard Pavilion
# Modeled directly from miqat_sv.jpg & miqat_sat.jpg!
# =====================================================================
def build_masjid_miqat(M, loc=(0, 0, 0)):
    root = make_root("masjid_miqat", loc)
    # Iconic Madinah Bir Ali cream-sandstone arched facade (38m wide x 14m deep x 11m tall)
    add_box("mq_plinth", (39.0, 15.0, 0.70), loc=(0, 0, 0.15), mat=M["marble_warm"], parent=root, bevel=0.04)
    # Front grand arcade: 7 pointed Islamic arches with wooden mashrabiya lattice lunettes!
    bay_w = 5.2
    for i in range(7):
        bx = (i - 3) * bay_w
        add_pointed_arch(f"mq_arch_{i}", bay_w - 0.55, 2.6, 0.72, 1.35, 12, (bx, -6.6, 4.6), (0, 0, 0), M["sandstone"], root)
        # Recessed wooden Mashrabiya lattice transom bars inside upper arch (as seen in miqat_sv.jpg!)
        add_box(f"mq_mash_b_{i}", (3.45, 0.14, 0.18), loc=(bx, -6.36, 4.65), mat=M["mashrabiya"], parent=root)
        add_box(f"mq_mash_t_{i}", (2.40, 0.14, 0.14), loc=(bx, -6.36, 5.45), mat=M["mashrabiya"], parent=root)
        for mx_off in (-1.05, -0.35, 0.35, 1.05):
            add_box(f"mq_mash_v_{i}_{mx_off:.2f}", (0.10, 0.12, 1.35), loc=(bx + mx_off, -6.34, 5.30), mat=M["mashrabiya"], parent=root)
        # Recessed warm-lit mosque portal
        add_box(f"mq_glow_{i}", (3.4, 0.12, 4.4), loc=(bx, -6.18, 2.7), mat=M["lamp_warm"] if i == 3 else M["glass_dark"], parent=root)
        # Medallion disc above each arch
        add_sphere(f"mq_med_{i}", 0.52, segs=10, rings=8, scale=(1.0, 0.25, 1.0), loc=(bx, -6.98, 7.85), mat=M["marble_warm"], parent=root)
    # 8 square arcade piers
    for i in range(8):
        px = -3.5 * bay_w + i * bay_w
        add_box(f"mq_pier_{i}", (0.72, 0.84, 8.6), loc=(px, -6.6, 4.7), mat=M["sandstone"], parent=root, bevel=0.03)

    # Main prayer hall volume behind the front arcade
    add_box("mq_hall", (37.6, 12.2, 8.4), loc=(0, 0.5, 4.6), mat=M["sandstone"], parent=root, bevel=0.06)
    # Iconic stepped crenellated Madinah battlements (merlons) along roofline (from miqat_sv.jpg!)
    add_box("mq_cornice", (38.8, 14.4, 0.42), loc=(0, -0.2, 8.95), mat=M["marble"], parent=root, bevel=0.03)
    for k in range(25):
        mx = -18.0 + k * 1.50
        add_box(f"mq_cren_{k}", (0.68, 0.30, 0.85), loc=(mx, -7.15, 9.55), mat=M["marble"], parent=root, bevel=0.02)

    # Central ribbed prayer-hall dome + graceful Madinah spiral/octagonal minaret on right corner!
    add_cyl("mq_ddrum", 4.6, 4.4, 1.4, segs=18, loc=(0, 0.5, 9.6), mat=M["marble_warm"], parent=root)
    add_lathe("mq_dome", [
        (4.4, 10.2), (4.1, 11.4), (3.1, 12.8), (1.6, 13.8), (0.4, 14.3), (0.0, 14.5)
    ], segs=18, mat=M["marble"], parent=root)
    add_crescent_finial("mq_dfin", 0.9, (0, 0.5, 14.4), M["gold"], root)

    # Iconic Masjid Bir Ali Minaret (height 34m on right-front corner)
    mx, my = 18.8, -6.2
    add_box("mq_mbase", (4.0, 4.0, 10.5), loc=(mx, my, 5.2), mat=M["sandstone"], parent=root, bevel=0.08)
    add_cyl("mq_msh1", 1.75, 1.45, 13.5, segs=12, loc=(mx, my, 17.0), mat=M["marble"], parent=root)
    add_lathe("mq_mbal", [(1.5, 23.4), (2.25, 24.1), (2.25, 25.0), (1.7, 25.1)], segs=12, loc=(mx, my, 0), mat=M["marble_warm"], parent=root)
    add_cyl("mq_msh2", 1.15, 0.95, 5.5, segs=12, loc=(mx, my, 27.6), mat=M["marble"], parent=root)
    add_lathe("mq_mdome", [(1.05, 30.2), (0.90, 31.6), (0.42, 33.2), (0.0, 34.0)], segs=12, loc=(mx, my, 0), mat=M["sandstone"], parent=root)
    add_crescent_finial("mq_mfin", 1.1, (mx, my, 33.9), M["gold_bright"], root)
    return root


# =====================================================================
# 10. TUGU MIQAT (Carved Madinah Marble Miqat Welcome Monument)
# =====================================================================
def build_tugu_miqat(M, loc=(0, 0, 0)):
    root = make_root("tugu_miqat", loc)
    # Stepped granite & marble pedestal
    add_box("tg_base0", (3.6, 1.6, 0.45), loc=(0, 0, 0.14), mat=M["stone_dark"], parent=root, bevel=0.03)
    add_box("tg_base1", (3.1, 1.25, 0.34), loc=(0, 0, 0.50), mat=M["marble_warm"], parent=root, bevel=0.03)
    # Twin carved marble flanking pilasters + pointed arch crown
    for sx in (-1, 1):
        add_box(f"tg_pil_{sx}", (0.42, 0.62, 2.95), loc=(sx * 1.15, 0, 2.12), mat=M["marble"], parent=root, bevel=0.025)
    add_pointed_arch("tg_arch", 1.96, 0.95, 0.54, 0.45, 10, (0, 0, 2.55), (0, 0, 0), M["marble"], root)
    # Recessed emerald calligraphy plaque (front & back) with gold frame
    add_box("tg_body", (2.00, 0.46, 2.45), loc=(0, 0, 1.88), mat=M["marble_warm"], parent=root, bevel=0.02)
    add_box("tg_frame", (1.68, 0.54, 1.56), loc=(0, 0, 1.98), mat=M["gold"], parent=root, bevel=0.02)
    add_box("tg_plaque", (1.50, 0.58, 1.38), loc=(0, 0, 1.98), mat=M["emerald"], parent=root, bevel=0.015)
    # Subtle golden calligraphy accent bars
    for rz in (2.30, 1.98, 1.66):
        add_box(f"tg_line_{rz:.1f}", (1.12, 0.62, 0.08), loc=(0, 0, rz), mat=M["gold_bright"], parent=root)
    # Top cornice & crescent finial
    add_box("tg_cap", (2.95, 0.72, 0.22), loc=(0, 0, 4.02), mat=M["marble_warm"], parent=root, bevel=0.025)
    add_crescent_finial("tg_fin", 0.32, (0, 0, 4.12), M["gold"], root)
    return root


def main():
    ensure_scene("Akamsi_Manasik_Landmarks")
    M = make_manasik_mats()

    builders = [
        ("kabah",         build_kabah,         (0, 0, 0),    True,  2.4),
        ("maqam_ibrahim", build_maqam_ibrahim, (14, 0, 0),   True,  1.0),
        ("tiang_masjid",  build_tiang_masjid,  (20, 0, 0),   True,  1.6),
        ("riwaq_haram",   build_riwaq_haram,   (30, 0, 0),   True,  2.4),
        ("menara",        build_menara,        (46, 0, 0),   False, 3.0),  # tall tower: clean vertex AO skipped for speed
        ("menara_jam",    build_menara_jam,    (115, 0, 0),  False, 6.0),
        ("bukit_safa",    build_bukit_safa,    (-20, 0, 0),  True,  1.8),
        ("lampu_hijau",   build_lampu_hijau,   (-38, 0, 0),  True,  1.5),
        ("masjid_miqat",  build_masjid_miqat,  (0, -35, 0),  True,  3.2),
        ("tugu_miqat",    build_tugu_miqat,    (-26, -35, 0),True,  1.2),
    ]

    for idx, (name, fn, loc, do_ao, ao_d) in enumerate(builders):
        root = fn(M, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=do_ao, ao_samples=12, ao_dist=ao_d, ao_strength=0.34,
            ground_ao=0.10, ground_ao_height=0.55, seed=400 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_manasik_landmarks.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
