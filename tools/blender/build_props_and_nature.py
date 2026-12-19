import bpy
import bmesh
import math
import os
import sys
import random
from mathutils import Vector, Matrix, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from akamsi_blender_lib import (
    PREFAB_DIR, BLEND_DIR, ensure_scene, make_mat, create_obj,
    add_box, add_cyl, add_sphere, add_lathe,
    export_hierarchy_to_akmesh,
)


def make_palette():
    return {
        "red":          make_mat("P_Red",          (0.84, 0.16, 0.15), roughness=0.45, jitter=0.02),
        "red_dark":     make_mat("P_RedDark",      (0.56, 0.11, 0.11), roughness=0.60, jitter=0.02),
        "angkot_blue":  make_mat("P_AngkotBlue",   (0.11, 0.56, 0.74), roughness=0.32, metallic=0.25, jitter=0.015),
        "blue":         make_mat("P_Blue",         (0.16, 0.40, 0.78), roughness=0.48, jitter=0.02),
        "yellow":       make_mat("P_Yellow",       (0.96, 0.78, 0.18), roughness=0.45, jitter=0.02),
        "orange":       make_mat("P_Orange",       (0.92, 0.48, 0.14), roughness=0.50, jitter=0.02),
        "white":        make_mat("P_White",        (0.94, 0.94, 0.91), roughness=0.62, jitter=0.015),
        "cream":        make_mat("P_Cream",        (0.91, 0.85, 0.72), roughness=0.75, jitter=0.02),
        "wood":         make_mat("P_Wood",         (0.56, 0.38, 0.22), roughness=0.72, jitter=0.04),
        "wood_dark":    make_mat("P_WoodDark",     (0.32, 0.20, 0.12), roughness=0.76, jitter=0.04),
        "bark":         make_mat("P_Bark",         (0.38, 0.28, 0.20), roughness=0.90, jitter=0.06),
        "bark_palm":    make_mat("P_BarkPalm",     (0.46, 0.36, 0.25), roughness=0.86, jitter=0.05),
        "bark_dead":    make_mat("P_BarkDead",     (0.24, 0.21, 0.19), roughness=0.92, jitter=0.05),
        "bamboo":       make_mat("P_Bamboo",       (0.64, 0.66, 0.30), roughness=0.52, jitter=0.04),
        "bamboo_dark":  make_mat("P_BambooDark",   (0.45, 0.47, 0.20), roughness=0.60, jitter=0.04),
        "rope":         make_mat("P_Rope",         (0.18, 0.15, 0.11), roughness=0.92, jitter=0.02),
        "leaf_bright":  make_mat("P_LeafBright",   (0.30, 0.58, 0.22), roughness=0.68, jitter=0.055),
        "leaf_mid":     make_mat("P_LeafMid",      (0.21, 0.46, 0.18), roughness=0.72, jitter=0.055),
        "leaf_deep":    make_mat("P_LeafDeep",     (0.14, 0.34, 0.14), roughness=0.76, jitter=0.055),
        "coconut":      make_mat("P_Coconut",      (0.38, 0.44, 0.14), roughness=0.60, jitter=0.04),
        "mango":        make_mat("P_Mango",        (0.90, 0.68, 0.14), roughness=0.45, jitter=0.03),
        "stone":        make_mat("P_Stone",        (0.48, 0.48, 0.45), roughness=0.90, jitter=0.06),
        "stone_moss":   make_mat("P_StoneMoss",    (0.36, 0.42, 0.32), roughness=0.90, jitter=0.06),
        "metal":        make_mat("P_Metal",        (0.66, 0.69, 0.73), roughness=0.25, metallic=0.80, jitter=0.015),
        "metal_dark":   make_mat("P_MetalDark",    (0.22, 0.24, 0.27), roughness=0.38, metallic=0.65, jitter=0.02),
        "chrome":       make_mat("P_Chrome",       (0.84, 0.86, 0.90), roughness=0.14, metallic=0.95, jitter=0.01),
        "rubber":       make_mat("P_Rubber",       (0.10, 0.10, 0.11), roughness=0.82, jitter=0.02),
        "glass":        make_mat("P_Glass",        (0.36, 0.52, 0.64), roughness=0.08, metallic=0.18, jitter=0.01),
        "glass_clear":  make_mat("P_GlassClear",   (0.62, 0.78, 0.86), roughness=0.07, metallic=0.12, jitter=0.01),
        "lamp_warm":    make_mat("P_LampWarm",     (1.00, 0.84, 0.48), roughness=0.18, emissive=1.75, jitter=0.0),
        "flame_outer":  make_mat("P_FlameOuter",   (1.00, 0.48, 0.10), roughness=0.20, emissive=2.20, jitter=0.0),
        "flame_core":   make_mat("P_FlameCore",    (1.00, 0.90, 0.42), roughness=0.15, emissive=3.00, jitter=0.0),
        "tail_red":     make_mat("P_TailRed",      (0.95, 0.16, 0.12), roughness=0.20, emissive=0.75, jitter=0.0),
        "trash_bag":    make_mat("P_TrashBag",     (0.14, 0.28, 0.20), roughness=0.24, jitter=0.03),
        "plastic_blue": make_mat("P_PlasticBlue",  (0.45, 0.74, 0.92), roughness=0.15, jitter=0.01),
        "rattan":       make_mat("P_Rattan",       (0.76, 0.62, 0.36), roughness=0.76, jitter=0.04),
        "brass":        make_mat("P_Brass",        (0.82, 0.66, 0.26), roughness=0.24, metallic=0.85, jitter=0.01),
        "crimson":      make_mat("P_Crimson",      (0.58, 0.10, 0.12), roughness=0.80, jitter=0.02),
        "grease_pole":  make_mat("P_GreasePole",   (0.54, 0.40, 0.24), roughness=0.16, jitter=0.03),
        "flower_pink":  make_mat("P_FlowerPink",   (0.92, 0.36, 0.50), roughness=0.60, jitter=0.02),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def add_tube_curve(name, points_and_radii, segs=10, mat=None, parent=None, smooth=True, cap_end=True):
    """Lofts a smooth curved tube along a list of ((x,y,z), radius) points."""
    bm = bmesh.new()
    rings = []
    n = len(points_and_radii)
    for i, (pt, rad) in enumerate(points_and_radii):
        p = Vector(pt)
        if i == 0:
            tangent = (Vector(points_and_radii[1][0]) - p).normalized()
        elif i == n - 1:
            tangent = (p - Vector(points_and_radii[i - 1][0])).normalized()
        else:
            tangent = (Vector(points_and_radii[i + 1][0]) - Vector(points_and_radii[i - 1][0])).normalized()
        ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.9 else Vector((1, 0, 0))
        u = ref.cross(tangent).normalized()
        v = tangent.cross(u).normalized()
        ring = []
        for s in range(segs):
            a = s / segs * math.tau
            off = (u * math.cos(a) + v * math.sin(a)) * rad
            ring.append(bm.verts.new(p + off))
        rings.append(ring)
    for i in range(n - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            s2 = (s + 1) % segs
            bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent)


def add_organic_blob(name, radius, scale=(1, 1, 1), loc=(0, 0, 0), rot=(0, 0, 0), subdiv=2, amp=0.18, freq=2.4, seed=1, mat=None, parent=None, smooth=True):
    """Creates a bumpy organic sculpted rock/canopy/bush mass (never looks like a smooth plastic sphere!)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    for v in bm.verts:
        p = v.co
        # Deterministic trigonometric displacement for natural organic lumps
        d = (
            math.sin(p.x * freq + seed * 1.7) * math.cos(p.y * freq * 1.1 + seed * 2.3)
            + 0.6 * math.sin(p.z * freq * 1.5 - seed * 3.1) * math.cos(p.x * freq * 1.3 + p.y * freq)
            + 0.35 * math.sin((p.x + p.y + p.z) * freq * 2.1 + seed)
        )
        v.co *= (1.0 + d * amp)
        v.co.x *= scale[0]
        v.co.y *= scale[1]
        v.co.z *= scale[2]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc, rotation=rot)


def add_wheel(prefix, radius, width, loc, rot, mat_tire, mat_rim, parent, spokes=6):
    root = bpy.data.objects.new(prefix, None)
    bpy.context.scene.collection.objects.link(root)
    root.parent = parent
    root.location = loc
    root.rotation_euler = rot
    # Tire (cylinder with beveled profile via lathe)
    r_out = radius
    r_in = radius * 0.62
    hw = width * 0.5
    add_lathe(f"{prefix}_tire", [
        (r_in, -hw * 0.85), (r_out * 0.94, -hw), (r_out, -hw * 0.65),
        (r_out, hw * 0.65), (r_out * 0.94, hw), (r_in, hw * 0.85),
    ], segs=18, mat=mat_tire, parent=root, cap_bottom=False, cap_top=False)
    # Rim disc + hub
    add_cyl(f"{prefix}_rim", r_in * 1.02, r_in * 1.02, width * 0.65, segs=16, mat=mat_rim, parent=root)
    add_cyl(f"{prefix}_hub", r_in * 0.32, r_in * 0.32, width * 0.95, segs=12, mat=mat_rim, parent=root)
    return root


# =====================================================================
# 1. GEROBAK BAKSO (Indonesian Meatball Pushcart)
# =====================================================================
def build_gerobak_bakso(P, loc=(0, 0, 0)):
    root = make_root("gerobak_bakso", loc)
    # Main wooden lower cabinet (painted red & blue accents)
    add_box("gb_body", (1.58, 0.78, 0.78), loc=(0, 0, 0.86), mat=P["red"], parent=root, bevel=0.02)
    add_box("gb_trim_b", (1.64, 0.82, 0.14), loc=(0, 0, 0.52), mat=P["wood_dark"], parent=root, bevel=0.015)
    add_box("gb_trim_t", (1.66, 0.84, 0.08), loc=(0, 0, 1.26), mat=P["wood"], parent=root, bevel=0.015)
    # Decorative painted yellow front stripe
    add_box("gb_stripe", (1.44, 0.04, 0.24), loc=(0, -0.40, 0.90), mat=P["yellow"], parent=root, bevel=0.008)

    # Glass noodle & bakso display cabinet on left side of top
    add_box("gb_case_frame_t", (0.76, 0.72, 0.05), loc=(-0.38, 0, 1.84), mat=P["wood"], parent=root)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(f"gb_cp_{sx}_{sy}", (0.045, 0.045, 0.56), loc=(-0.38 + sx * 0.35, sy * 0.33, 1.56), mat=P["wood_dark"], parent=root)
    add_box("gb_glass_f", (0.68, 0.02, 0.52), loc=(-0.38, -0.34, 1.56), mat=P["glass_clear"], parent=root)
    add_box("gb_glass_s", (0.02, 0.64, 0.52), loc=(-0.74, 0, 1.56), mat=P["glass_clear"], parent=root)
    # Bowls, noodles & sauce bottles inside display
    add_cyl("gb_bowl1", 0.11, 0.14, 0.08, segs=12, loc=(-0.54, 0, 1.34), mat=P["white"], parent=root)
    add_sphere("gb_noodle", 0.10, segs=8, rings=6, scale=(1, 1, 0.6), loc=(-0.54, 0, 1.40), mat=P["yellow"], parent=root)
    add_cyl("gb_bowl2", 0.11, 0.14, 0.08, segs=12, loc=(-0.22, 0, 1.34), mat=P["white"], parent=root)
    add_cyl("gb_sauce", 0.035, 0.02, 0.20, segs=8, loc=(-0.38, -0.18, 1.40), mat=P["red"], parent=root)

    # Steaming Stainless Steel Bakso Pot (Dandang) on right side
    add_cyl("gb_pot", 0.24, 0.25, 0.34, segs=16, loc=(0.40, 0, 1.42), mat=P["chrome"], parent=root)
    add_cyl("gb_pot_lid", 0.26, 0.22, 0.05, segs=16, loc=(0.40, 0, 1.60), mat=P["metal"], parent=root)
    add_sphere("gb_pot_knob", 0.04, segs=8, rings=6, loc=(0.40, 0, 1.65), mat=P["wood_dark"], parent=root)
    # Ladle handle sticking out
    add_cyl("gb_ladle", 0.015, 0.015, 0.34, segs=6, loc=(0.56, -0.05, 1.62), rot=(0, 0.45, 0), mat=P["chrome"], parent=root)

    # Metal canopy posts & sloped yellow-and-red overhead canopy
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_cyl(f"gb_rpost_{sx}_{sy}", 0.025, 0.025, 0.80, segs=8, loc=(sx * 0.76, sy * 0.36, 1.66), mat=P["metal"], parent=root)
    add_box("gb_roof", (1.92, 1.12, 0.07), loc=(0, 0, 2.06), rot=(0.06, 0, 0), mat=P["yellow"], parent=root, bevel=0.015)
    add_box("gb_roof_trim", (1.96, 1.16, 0.06), loc=(0, 0, 2.01), rot=(0.06, 0, 0), mat=P["red"], parent=root, bevel=0.01)

    # Push handles on left side + front folding kickstand leg + 2 large spoked wheels
    for sy in (-1, 1):
        add_cyl(f"gb_handle_{sy}", 0.028, 0.028, 0.56, segs=8, loc=(-1.04, sy * 0.32, 1.05), rot=(0, math.pi * 0.5, 0), mat=P["wood_dark"], parent=root)
        add_box(f"gb_stand_{sy}", (0.06, 0.06, 0.48), loc=(0.66, sy * 0.30, 0.24), mat=P["wood_dark"], parent=root)
    add_cyl("gb_axle", 0.03, 0.03, 1.02, segs=10, loc=(-0.18, 0, 0.36), rot=(math.pi * 0.5, 0, 0), mat=P["metal_dark"], parent=root)
    add_wheel("gb_wl", 0.36, 0.09, (-0.18, -0.46, 0.36), (math.pi * 0.5, 0, 0), P["rubber"], P["metal"], root)
    add_wheel("gb_wr", 0.36, 0.09, (-0.18, 0.46, 0.36), (math.pi * 0.5, 0, 0), P["rubber"], P["metal"], root)
    return root


# =====================================================================
# 2. ANGKOT (Indonesian City Minibus)
# =====================================================================
def build_angkot(P, loc=(0, 0, 0)):
    root = make_root("angkot", loc)
    # Note: in PrefabCatalog, angkot faces +Z in Akamsi -> -Y in Blender!
    # Lower body chassis
    add_box("ak_lower", (1.84, 4.30, 0.72), loc=(0, 0, 0.72), mat=P["angkot_blue"], parent=root, bevel=0.06, bevel_segs=2)
    # Upper cabin (slightly tapered inward for realistic van silhouette)
    bm = bmesh.new()
    # Bottom ring z=1.06, top ring z=1.84
    pts_b = [(-0.90, -2.08, 1.06), (0.90, -2.08, 1.06), (0.90, 2.08, 1.06), (-0.90, 2.08, 1.06)]
    pts_t = [(-0.78, -1.55, 1.86), (0.78, -1.55, 1.86), (0.80, 1.96, 1.86), (-0.80, 1.96, 1.86)]
    vb = [bm.verts.new(p) for p in pts_b]
    vt = [bm.verts.new(p) for p in pts_t]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((vb[i], vb[j], vt[j], vt[i]))
    bm.faces.new(vt)
    bm.faces.new(list(reversed(vb)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("ak_cabin", bm, mat=P["angkot_blue"], parent=root, bevel=0.07, bevel_segs=2)

    # White & yellow iconic angkot route livery stripes
    add_box("ak_stripe_w", (1.89, 4.34, 0.14), loc=(0, 0, 0.62), mat=P["white"], parent=root, bevel=0.015)
    add_box("ak_stripe_y", (1.90, 4.34, 0.08), loc=(0, 0, 0.76), mat=P["yellow"], parent=root, bevel=0.01)

    # Sloped front windshield + rear window + side passenger windows with pillars
    add_box("ak_windshield", (1.46, 0.06, 0.68), loc=(0, -1.80, 1.46), rot=(-0.56, 0, 0), mat=P["glass"], parent=root, bevel=0.015)
    add_box("ak_rearwin", (1.42, 0.06, 0.56), loc=(0, 2.04, 1.48), rot=(0.14, 0, 0), mat=P["glass"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_box(f"ak_swin1_{sx}", (0.06, 1.05, 0.52), loc=(sx * 0.85, -0.95, 1.46), rot=(0, sx * 0.12, 0), mat=P["glass"], parent=root)
        add_box(f"ak_swin2_{sx}", (0.06, 2.05, 0.52), loc=(sx * 0.85, 0.78, 1.46), rot=(0, sx * 0.12, 0), mat=P["glass"], parent=root)
        # Side mirrors
        add_box(f"ak_mir_{sx}", (0.12, 0.08, 0.18), loc=(sx * 1.00, -1.62, 1.24), mat=P["metal_dark"], parent=root, bevel=0.015)

    # Front grille, chrome bumper, headlights, turn signals, license plate
    add_box("ak_grille", (1.05, 0.08, 0.24), loc=(0, -2.14, 0.74), mat=P["metal_dark"], parent=root, bevel=0.015)
    add_box("ak_bumper_f", (1.88, 0.18, 0.18), loc=(0, -2.18, 0.42), mat=P["metal_dark"], parent=root, bevel=0.03)
    add_box("ak_bumper_r", (1.88, 0.16, 0.18), loc=(0, 2.18, 0.42), mat=P["metal_dark"], parent=root, bevel=0.03)
    add_box("ak_plate_f", (0.44, 0.04, 0.12), loc=(0, -2.27, 0.42), mat=P["yellow"], parent=root)
    add_box("ak_plate_r", (0.44, 0.04, 0.12), loc=(0, 2.26, 0.42), mat=P["yellow"], parent=root)
    for sx in (-1, 1):
        add_cyl(f"ak_hl_{sx}", 0.12, 0.12, 0.08, segs=14, loc=(sx * 0.66, -2.14, 0.76), rot=(math.pi * 0.5, 0, 0), mat=P["lamp_warm"], parent=root)
        add_box(f"ak_tl_{sx}", (0.20, 0.06, 0.26), loc=(sx * 0.74, 2.16, 0.74), mat=P["tail_red"], parent=root, bevel=0.01)

    # Rooftop route sign board + luggage rack rails
    add_box("ak_sign", (0.76, 0.12, 0.20), loc=(0, -1.35, 1.96), mat=P["yellow"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_cyl(f"ak_rack_{sx}", 0.025, 0.025, 2.6, segs=8, loc=(sx * 0.66, 0.35, 1.94), rot=(math.pi * 0.5, 0, 0), mat=P["chrome"], parent=root)

    # 4 Wheels
    for sx in (-1, 1):
        for sy, wy in ((-1, -1.34), (1, 1.32)):
            add_wheel(f"ak_w_{sx}_{sy}", 0.34, 0.22, (sx * 0.86, wy, 0.34), (0, math.pi * 0.5, 0), P["rubber"], P["chrome"], root)
    return root


# =====================================================================
# 3. MOTOR BEBEK (Indonesian Commuter Scooter)
# =====================================================================
def build_motor_bebek(P, loc=(0, 0, 0)):
    root = make_root("motor_bebek", loc)
    # Faces -Y in Blender (+Z in Akamsi)
    # Front & rear wheels
    add_wheel("mb_wf", 0.28, 0.10, (0, -0.64, 0.28), (0, math.pi * 0.5, 0), P["rubber"], P["chrome"], root)
    add_wheel("mb_wr", 0.28, 0.11, (0, 0.62, 0.28), (0, math.pi * 0.5, 0), P["rubber"], P["chrome"], root)
    # Front fork & fender
    for sx in (-1, 1):
        add_cyl(f"mb_fork_{sx}", 0.022, 0.024, 0.68, segs=8, loc=(sx * 0.09, -0.54, 0.60), rot=(-0.26, 0, 0), mat=P["chrome"], parent=root)
    add_box("mb_fender", (0.15, 0.34, 0.06), loc=(0, -0.62, 0.56), rot=(-0.22, 0, 0), mat=P["red"], parent=root, bevel=0.02)
    # Front leg shield / fairing (classic bebek silhouette)
    add_box("mb_shield", (0.42, 0.14, 0.56), loc=(0, -0.44, 0.72), rot=(-0.24, 0, 0), mat=P["red"], parent=root, bevel=0.03)
    add_box("mb_neck", (0.22, 0.24, 0.36), loc=(0, -0.42, 0.88), rot=(-0.20, 0, 0), mat=P["red"], parent=root, bevel=0.03)
    # Handlebar cowl, headlight, grips & mirrors
    add_box("mb_cowl", (0.34, 0.22, 0.18), loc=(0, -0.42, 1.08), mat=P["red"], parent=root, bevel=0.03)
    add_box("mb_hlight", (0.20, 0.06, 0.12), loc=(0, -0.53, 1.08), mat=P["lamp_warm"], parent=root, bevel=0.015)
    add_cyl("mb_hbar", 0.018, 0.018, 0.72, segs=8, loc=(0, -0.40, 1.08), rot=(0, math.pi * 0.5, 0), mat=P["metal_dark"], parent=root)
    for sx in (-1, 1):
        add_cyl(f"mb_mstem_{sx}", 0.01, 0.01, 0.20, segs=6, loc=(sx * 0.24, -0.40, 1.20), rot=(0, sx * 0.25, 0), mat=P["metal_dark"], parent=root)
        add_box(f"mb_mir_{sx}", (0.11, 0.03, 0.07), loc=(sx * 0.28, -0.40, 1.28), mat=P["metal_dark"], parent=root, bevel=0.01)
    # Lower frame, engine block & exhaust muffler
    add_box("mb_frame", (0.26, 0.82, 0.26), loc=(0, 0.05, 0.54), mat=P["red"], parent=root, bevel=0.04)
    add_box("mb_rearbody", (0.32, 0.78, 0.26), loc=(0, 0.38, 0.72), rot=(0.14, 0, 0), mat=P["red"], parent=root, bevel=0.04)
    add_box("mb_engine", (0.28, 0.32, 0.24), loc=(0, -0.04, 0.34), mat=P["metal_dark"], parent=root, bevel=0.02)
    add_cyl("mb_exhaust", 0.048, 0.032, 0.76, segs=10, loc=(0.18, 0.34, 0.34), rot=(math.pi * 0.5 - 0.15, 0, 0), mat=P["chrome"], parent=root)
    # Sculpted leather seat & taillight
    add_box("mb_seat", (0.28, 0.72, 0.13), loc=(0, 0.28, 0.86), rot=(0.05, 0, 0), mat=P["rubber"], parent=root, bevel=0.045, bevel_segs=2)
    add_box("mb_tlight", (0.16, 0.06, 0.10), loc=(0, 0.80, 0.78), mat=P["tail_red"], parent=root, bevel=0.015)
    return root


# =====================================================================
# 4. POHON KELAPA (Curved Coconut Palm with Feathered Fronds!)
# =====================================================================
def add_palm_frond(name, root_pt, yaw, droop, length, mat_stem, mat_leaf, parent):
    """Arched curved palm frond with real V-angled feathered leaflet blades!"""
    bm_stem = bmesh.new()
    bm_leaf = bmesh.new()
    segs = 8
    ca, sa = math.cos(yaw), math.sin(yaw)
    dir_xy = Vector((ca, sa, 0))
    side_xy = Vector((-sa, ca, 0))
    origin = Vector(root_pt)

    pts = []
    for i in range(segs + 1):
        t = i / segs
        r_out = t * length
        # Natural graceful palm arch: rises slightly then droops down
        z_off = math.sin(t * math.pi * 0.65) * 0.55 - (t ** 2.1) * droop
        pts.append(origin + dir_xy * r_out + Vector((0, 0, z_off)))

    # Midrib stem
    for i in range(segs):
        p0, p1 = pts[i], pts[i + 1]
        w = 0.045 * (1.0 - i / segs * 0.7)
        s = side_xy * w
        up = Vector((0, 0, w))
        v0 = bm_stem.verts.new(p0 - s)
        v1 = bm_stem.verts.new(p0 + s)
        v2 = bm_stem.verts.new(p1 + s)
        v3 = bm_stem.verts.new(p1 - s)
        bm_stem.faces.new((v0, v1, v2, v3))

    # Feathered leaflets along both sides of midrib
    for i in range(1, segs):
        t = i / segs
        p_a = pts[i - 1].lerp(pts[i], 0.3)
        p_b = pts[i].lerp(pts[min(segs, i + 1)], 0.7)
        blade_w = math.sin(t * math.pi) * 0.68 + 0.14
        for side in (-1, 1):
            tip_a = p_a + side_xy * (side * blade_w) + dir_xy * 0.16 - Vector((0, 0, blade_w * 0.42))
            tip_b = p_b + side_xy * (side * blade_w * 0.88) + dir_xy * 0.18 - Vector((0, 0, blade_w * 0.46))
            va = bm_leaf.verts.new(p_a + Vector((0, 0, 0.01)))
            vb = bm_leaf.verts.new(p_b + Vector((0, 0, 0.01)))
            vc = bm_leaf.verts.new(tip_b + Vector((0, 0, 0.005)))
            vd = bm_leaf.verts.new(tip_a + Vector((0, 0, 0.005)))
            bm_leaf.faces.new((va, vb, vc, vd))
            # Underside blade slightly below for crisp two-sided shading
            va2 = bm_leaf.verts.new(p_a - Vector((0, 0, 0.01)))
            vb2 = bm_leaf.verts.new(p_b - Vector((0, 0, 0.01)))
            vc2 = bm_leaf.verts.new(tip_b - Vector((0, 0, 0.005)))
            vd2 = bm_leaf.verts.new(tip_a - Vector((0, 0, 0.005)))
            bm_leaf.faces.new((vd2, vc2, vb2, va2))

    bmesh.ops.recalc_face_normals(bm_stem, faces=bm_stem.faces)
    create_obj(f"{name}_st", bm_stem, mat=mat_stem, smooth=True, parent=parent)
    create_obj(f"{name}_lf", bm_leaf, mat=mat_leaf, smooth=False, parent=parent)


def build_pohon_kelapa(P, loc=(0, 0, 0)):
    root = make_root("pohon_kelapa", loc)
    # Continuous gracefully curving ringed coconut trunk (0..6.1m)
    trunk_pts = [
        ((0.00, 0.00, -0.20), 0.25),
        ((0.02, 0.00, 0.45),  0.20),
        ((0.08, 0.02, 1.35),  0.18),
        ((0.18, 0.05, 2.35),  0.165),
        ((0.30, 0.08, 3.40),  0.15),
        ((0.38, 0.10, 4.45),  0.14),
        ((0.40, 0.10, 5.45),  0.135),
        ((0.38, 0.09, 6.05),  0.16),
    ]
    add_tube_curve("pk_trunk", trunk_pts, segs=10, mat=P["bark_palm"], parent=root, smooth=True)
    # Bark rings along trunk
    for i in range(1, len(trunk_pts) - 1):
        pt, rad = trunk_pts[i]
        add_cyl(f"pk_ring_{i}", rad * 1.12, rad * 1.06, 0.09, segs=10, loc=pt, mat=P["bark"], parent=root)

    crown = (0.38, 0.09, 6.02)
    # Coconut cluster tucked under fronds
    for k in range(5):
        a = k / 5 * math.tau + 0.4
        add_sphere(f"pk_nut_{k}", 0.14, segs=8, rings=6, scale=(0.95, 0.95, 1.12),
                   loc=(crown[0] + math.cos(a) * 0.22, crown[1] + math.sin(a) * 0.22, crown[2] - 0.18),
                   mat=P["coconut"], parent=root)

    # 9 lush arched feathered fronds in two tiers!
    for k in range(6):
        yaw = k / 6 * math.tau + 0.2
        mat_l = P["leaf_bright"] if k % 2 == 0 else P["leaf_mid"]
        add_palm_frond(f"pk_fr_lo_{k}", crown, yaw, droop=1.35, length=2.85, mat_stem=P["bamboo_dark"], mat_leaf=mat_l, parent=root)
    for k in range(4):
        yaw = k / 4 * math.tau + 0.55
        add_palm_frond(f"pk_fr_hi_{k}", (crown[0], crown[1], crown[2] + 0.12), yaw, droop=0.75, length=2.25, mat_stem=P["bamboo"], mat_leaf=P["leaf_bright"], parent=root)
    return root


# =====================================================================
# 5. POHON BERINGIN (Sacred Banyan Tree with Buttresses & Aerial Roots)
# =====================================================================
def build_pohon_beringin(P, loc=(0, 0, 0)):
    root = make_root("pohon_beringin", loc)
    # Fluted buttressed ancient trunk
    add_tube_curve("pb_trunk", [
        ((0, 0, -0.25), 0.95), ((0, 0, 0.6), 0.72), ((0.06, -0.04, 1.8), 0.58), ((0.04, 0.02, 3.2), 0.54)
    ], segs=12, mat=P["bark"], parent=root)
    # Flared buttress roots around base
    for k in range(5):
        a = k / 5 * math.tau + 0.3
        add_tube_curve(f"pb_root_{k}", [
            ((math.cos(a) * 0.45, math.sin(a) * 0.45, 1.45), 0.24),
            ((math.cos(a) * 0.85, math.sin(a) * 0.85, 0.45), 0.22),
            ((math.cos(a) * 1.25, math.sin(a) * 1.25, -0.20), 0.14),
        ], segs=7, mat=P["bark"], parent=root)
    # Spreading main boughs + hanging aerial roots (akar gantung)
    boughs = [
        ((1.8, 0.9, 4.2), (2.2, 1.1, 4.0)),
        ((-1.9, 0.6, 4.3), (-2.3, 0.8, 4.1)),
        ((0.4, -1.9, 4.1), (0.5, -2.2, 3.9)),
        ((-0.6, 1.8, 4.4), (-0.8, 2.1, 4.2)),
    ]
    for bi, (mid, tip) in enumerate(boughs):
        add_tube_curve(f"pb_bough_{bi}", [((0, 0, 2.9), 0.36), (mid, 0.24), (tip, 0.16)], segs=8, mat=P["bark"], parent=root)
        # Hanging aerial roots draping down from each bough
        for rj in range(2):
            rx = mid[0] * (0.75 + rj * 0.32)
            ry = mid[1] * (0.75 + rj * 0.32)
            add_tube_curve(f"pb_aroot_{bi}_{rj}", [
                ((rx, ry, mid[2] - 0.1), 0.05),
                ((rx + 0.06, ry - 0.04, mid[2] * 0.5), 0.042),
                ((rx - 0.02, ry + 0.03, 0.45 if rj == 1 else -0.15), 0.035),
            ], segs=6, mat=P["wood_dark"], parent=root)

    # Multi-layered sculpted irregular canopy masses (NO smooth giant sphere!)
    canopy = [
        ((0.0, 0.0, 5.4),  2.25, (1.15, 1.10, 0.78), P["leaf_deep"], 11),
        ((1.9, 0.8, 4.7),  1.55, (1.15, 1.05, 0.75), P["leaf_mid"],  12),
        ((-2.0, 0.5, 4.8), 1.65, (1.10, 1.15, 0.76), P["leaf_mid"],  13),
        ((0.5, -1.8, 4.6), 1.50, (1.15, 1.05, 0.75), P["leaf_bright"], 14),
        ((-0.6, 1.8, 4.9), 1.55, (1.10, 1.10, 0.78), P["leaf_deep"], 15),
        ((1.1, -0.7, 5.8), 1.35, (1.15, 1.05, 0.72), P["leaf_bright"], 16),
        ((-1.0, -0.8, 5.6), 1.30, (1.05, 1.15, 0.74), P["leaf_mid"], 17),
    ]
    for ci, (cloc, rad, sc, mat, sd) in enumerate(canopy):
        add_organic_blob(f"pb_can_{ci}", rad, scale=sc, loc=cloc, subdiv=3, amp=0.14, freq=2.6, seed=sd, mat=mat, parent=root)
    return root


# =====================================================================
# 6. POHON MANGGA (Mango Tree)
# =====================================================================
def build_pohon_mangga(P, loc=(0, 0, 0)):
    root = make_root("pohon_mangga", loc)
    add_tube_curve("pm_trunk", [
        ((0, 0, -0.20), 0.28), ((0.03, 0, 0.8), 0.22), ((0.08, -0.02, 1.9), 0.18), ((0.04, 0, 2.6), 0.14)
    ], segs=10, mat=P["bark"], parent=root)
    for bi, (bx, by, bz) in enumerate([(0.75, 0.4, 2.85), (-0.75, -0.3, 2.75), (0.15, -0.75, 2.80)]):
        add_tube_curve(f"pm_br_{bi}", [((0.05, 0, 1.95), 0.13), ((bx, by, bz), 0.08)], segs=7, mat=P["bark"], parent=root)
    clusters = [
        ((0.0, 0.0, 3.65), 1.35, (1.15, 1.15, 0.85), P["leaf_mid"], 21),
        ((0.95, 0.45, 3.25), 0.98, (1.1, 1.05, 0.82), P["leaf_bright"], 22),
        ((-0.90, -0.35, 3.20), 1.02, (1.05, 1.1, 0.85), P["leaf_deep"], 23),
        ((0.15, -0.85, 3.30), 0.95, (1.1, 1.05, 0.80), P["leaf_mid"], 24),
        ((-0.25, 0.80, 3.40), 0.92, (1.05, 1.1, 0.82), P["leaf_bright"], 25),
    ]
    for ci, (cloc, rad, sc, mat, sd) in enumerate(clusters):
        add_organic_blob(f"pm_can_{ci}", rad, scale=sc, loc=cloc, subdiv=3, amp=0.15, freq=2.8, seed=sd, mat=mat, parent=root)
    # Hanging golden mangoes
    for mi, mp in enumerate([(0.95, -0.55, 2.65), (-0.82, 0.55, 2.62), (0.45, 0.88, 2.70), (-0.42, -0.85, 2.68)]):
        add_sphere(f"pm_fruit_{mi}", 0.11, segs=8, rings=6, scale=(0.82, 0.82, 1.25), loc=mp, mat=P["mango"], parent=root)
    return root


# =====================================================================
# 7. RUMPUN BAMBU (Arching Bamboo Grove)
# =====================================================================
def build_rumpun_bambu(P, loc=(0, 0, 0)):
    root = make_root("rumpun_bambu", loc)
    stalks = [
        (0.0, 0.0, 0.35, 0.15, 5.8, 0.075),
        (0.38, 0.22, 0.75, 0.42, 5.4, 0.068),
        (-0.35, 0.26, -0.70, 0.38, 5.1, 0.065),
        (0.20, -0.38, 0.45, -0.72, 6.1, 0.072),
        (-0.30, -0.28, -0.62, -0.55, 4.8, 0.062),
        (0.48, -0.10, 0.92, -0.18, 4.4, 0.058),
    ]
    for si, (x0, y0, dx, dy, h, rad) in enumerate(stalks):
        pts = [
            ((x0, y0, -0.20), rad),
            ((x0 + dx * 0.15, y0 + dy * 0.15, h * 0.32), rad * 0.92),
            ((x0 + dx * 0.48, y0 + dy * 0.48, h * 0.68), rad * 0.78),
            ((x0 + dx, y0 + dy, h), rad * 0.52),
        ]
        add_tube_curve(f"rb_s_{si}", pts, segs=8, mat=P["bamboo"] if si % 2 == 0 else P["bamboo_dark"], parent=root)
        # Leafy sprays at top
        top = pts[-1][0]
        add_organic_blob(f"rb_lf_{si}", 0.75, scale=(1.2, 1.2, 0.65), loc=(top[0], top[1], top[2] - 0.15),
                         subdiv=2, amp=0.22, freq=3.2, seed=40 + si, mat=P["leaf_bright"] if si % 2 == 0 else P["leaf_mid"], parent=root)
    return root


# =====================================================================
# 8. POHON MATI (Gnarled Dead Tree for Malam Jumat)
# =====================================================================
def build_pohon_mati(P, loc=(0, 0, 0)):
    root = make_root("pohon_mati", loc)
    add_tube_curve("pd_trunk", [
        ((0, 0, -0.22), 0.34), ((0.06, 0.02, 0.85), 0.24), ((0.18, -0.05, 1.95), 0.19),
        ((0.12, 0.04, 3.15), 0.13), ((0.22, 0.08, 4.15), 0.05)
    ], segs=8, mat=P["bark_dead"], parent=root)
    branches = [
        [((0.14, -0.02, 2.2), 0.12), ((0.75, 0.25, 2.85), 0.07), ((1.28, 0.42, 3.55), 0.025)],
        [((0.15, 0.0, 2.65), 0.10), ((-0.55, -0.22, 3.25), 0.06), ((-1.15, -0.35, 3.72), 0.02)],
        [((0.14, 0.02, 3.05), 0.08), ((0.32, -0.62, 3.62), 0.045), ((0.55, -1.05, 4.12), 0.018)],
        [((0.75, 0.25, 2.85), 0.055), ((1.05, -0.18, 3.22), 0.02)],
    ]
    for bi, bpts in enumerate(branches):
        add_tube_curve(f"pd_br_{bi}", bpts, segs=6, mat=P["bark_dead"], parent=root)
    return root


# =====================================================================
# 9. SEMAK (Tropical Bush) & 10. BATU (Weathered Rock Cluster)
# =====================================================================
def build_semak(P, loc=(0, 0, 0)):
    root = make_root("semak", loc)
    add_organic_blob("sm_a", 0.56, scale=(1.15, 1.05, 0.78), loc=(0, 0, 0.36), subdiv=2, amp=0.20, freq=3.0, seed=51, mat=P["leaf_mid"], parent=root)
    add_organic_blob("sm_b", 0.42, scale=(1.1, 1.1, 0.75), loc=(0.44, 0.22, 0.28), subdiv=2, amp=0.20, freq=3.2, seed=52, mat=P["leaf_deep"], parent=root)
    add_organic_blob("sm_c", 0.36, scale=(1.1, 1.0, 0.80), loc=(-0.38, -0.18, 0.26), subdiv=2, amp=0.20, freq=3.4, seed=53, mat=P["leaf_bright"], parent=root)
    for fi, fp in enumerate([(0.12, -0.35, 0.58), (-0.25, 0.28, 0.54), (0.48, 0.10, 0.46)]):
        add_sphere(f"sm_fl_{fi}", 0.065, segs=6, rings=5, loc=fp, mat=P["flower_pink"], parent=root)
    return root


def build_batu(P, loc=(0, 0, 0)):
    root = make_root("batu", loc)
    add_organic_blob("bt_a", 0.62, scale=(1.18, 0.92, 0.68), loc=(0, 0, 0.26), subdiv=2, amp=0.22, freq=2.4, seed=61, mat=P["stone"], parent=root, smooth=False)
    add_organic_blob("bt_b", 0.38, scale=(1.05, 0.88, 0.62), loc=(0.50, 0.26, 0.15), subdiv=2, amp=0.22, freq=2.8, seed=62, mat=P["stone_moss"], parent=root, smooth=False)
    add_organic_blob("bt_c", 0.24, scale=(1.1, 0.95, 0.55), loc=(-0.44, -0.22, 0.09), subdiv=1, amp=0.22, freq=3.0, seed=63, mat=P["stone"], parent=root, smooth=False)
    return root


# =====================================================================
# 11. LAMPU JALAN (Gooseneck Street Lamp)
# =====================================================================
def build_lampu_jalan(P, loc=(0, 0, 0)):
    root = make_root("lampu_jalan", loc)
    add_cyl("lj_base", 0.22, 0.16, 0.52, segs=8, loc=(0, 0, 0.14), mat=P["stone"], parent=root, smooth=False)
    add_cyl("lj_pole", 0.08, 0.055, 3.65, segs=12, loc=(0, 0, 2.15), mat=P["metal"], parent=root)
    # Curved gooseneck arm toward +X
    add_tube_curve("lj_arm", [
        ((0.0, 0, 3.85), 0.048), ((0.18, 0, 4.08), 0.042),
        ((0.52, 0, 4.18), 0.036), ((0.82, 0, 4.05), 0.032),
    ], segs=8, mat=P["metal"], parent=root)
    # Cobra head housing + glowing diffuser
    add_box("lj_hood", (0.42, 0.22, 0.10), loc=(0.86, 0, 4.02), rot=(0, 0.14, 0), mat=P["metal_dark"], parent=root, bevel=0.025)
    add_sphere("lj_lens", 0.15, segs=12, rings=8, scale=(1.2, 0.72, 0.48), loc=(0.88, 0, 3.94), mat=P["lamp_warm"], parent=root)
    return root


# =====================================================================
# 12. MEJA KURSI (Warung Table & Twin Benches)
# =====================================================================
def build_meja_kursi(P, loc=(0, 0, 0)):
    root = make_root("meja_kursi", loc)
    # Planked tabletop
    for k in range(4):
        add_box(f"mk_plank_{k}", (1.64, 0.18, 0.05), loc=(0, -0.285 + k * 0.19, 0.76), mat=P["wood"], parent=root, bevel=0.008)
    for sx in (-1, 1):
        add_box(f"mk_leg_{sx}", (0.09, 0.66, 0.74), loc=(sx * 0.64, 0, 0.37), mat=P["wood_dark"], parent=root, bevel=0.01)
    add_box("mk_brace", (1.30, 0.08, 0.09), loc=(0, 0, 0.24), mat=P["wood_dark"], parent=root)
    # Two benches
    for sy in (-1, 1):
        by = sy * 0.76
        add_box(f"mk_btop_{sy}", (1.60, 0.32, 0.05), loc=(0, by, 0.44), mat=P["wood"], parent=root, bevel=0.008)
        for sx in (-1, 1):
            add_box(f"mk_bleg_{sy}_{sx}", (0.07, 0.26, 0.42), loc=(sx * 0.62, by, 0.21), mat=P["wood_dark"], parent=root)
    return root


# =====================================================================
# 13. PAGAR BAMBU (Traditional Bamboo Fence)
# =====================================================================
def build_pagar_bambu(P, loc=(0, 0, 0)):
    root = make_root("pagar_bambu", loc)
    for px in (-1.42, 0.0, 1.42):
        add_cyl(f"pg_post_{px:.1f}", 0.055, 0.05, 1.32, segs=10, loc=(px, 0, 0.56), mat=P["bamboo_dark"], parent=root)
        add_cyl(f"pg_cap_{px:.1f}", 0.06, 0.06, 0.04, segs=10, loc=(px, 0, 1.18), mat=P["rope"], parent=root)
    for rz in (0.34, 0.82):
        add_cyl(f"pg_rail_{rz:.1f}", 0.036, 0.036, 3.02, segs=8, loc=(0, 0.02, rz), rot=(0, math.pi * 0.5, 0), mat=P["bamboo"], parent=root)
    # Split vertical bamboo pickets
    for i in range(13):
        x = -1.26 + i * 0.21
        add_box(f"pg_pick_{i}", (0.075, 0.024, 1.04), loc=(x, -0.02, 0.54), mat=P["bamboo"] if i % 2 == 0 else P["bamboo_dark"], parent=root, bevel=0.004)
    return root


# =====================================================================
# 14. OBOR (Bamboo Torch) & 15. LILIN (Melting Candle)
# =====================================================================
def build_obor(P, loc=(0, 0, 0)):
    root = make_root("obor", loc)
    add_cyl("ob_pole", 0.042, 0.048, 1.68, segs=10, loc=(0, 0, 0.76), mat=P["bamboo"], parent=root)
    add_cyl("ob_ring1", 0.054, 0.054, 0.04, segs=10, loc=(0, 0, 0.55), mat=P["bamboo_dark"], parent=root)
    add_cyl("ob_ring2", 0.056, 0.056, 0.04, segs=10, loc=(0, 0, 1.12), mat=P["bamboo_dark"], parent=root)
    add_cyl("ob_cup", 0.052, 0.085, 0.24, segs=10, loc=(0, 0, 1.62), mat=P["bamboo_dark"], parent=root)
    add_cyl("ob_bind", 0.07, 0.07, 0.07, segs=10, loc=(0, 0, 1.54), mat=P["rope"], parent=root)
    # Sculpted teardrop flame (outer orange + bright inner core)
    add_lathe("ob_fl_o", [(0.0, 0.0), (0.09, 0.06), (0.11, 0.16), (0.06, 0.30), (0.0, 0.44)], segs=10, loc=(0, 0, 1.70), mat=P["flame_outer"], parent=root)
    add_lathe("ob_fl_i", [(0.0, 0.0), (0.055, 0.06), (0.06, 0.14), (0.02, 0.24), (0.0, 0.30)], segs=8, loc=(0, 0, 1.72), mat=P["flame_core"], parent=root)
    return root


def build_lilin(P, loc=(0, 0, 0)):
    root = make_root("lilin", loc)
    add_cyl("ll_saucer", 0.08, 0.11, 0.025, segs=14, loc=(0, 0, 0.012), mat=P["ceramic" if "ceramic" in P else "stone"], parent=root)
    add_lathe("ll_wax", [(0.046, 0.02), (0.042, 0.12), (0.044, 0.20), (0.038, 0.25), (0.025, 0.24)], segs=12, loc=(0, 0, 0), mat=P["white"], parent=root)
    add_cyl("ll_wick", 0.004, 0.004, 0.03, segs=6, loc=(0, 0, 0.26), mat=P["rubber"], parent=root)
    add_lathe("ll_flame", [(0.0, 0.0), (0.026, 0.025), (0.022, 0.06), (0.0, 0.11)], segs=10, loc=(0, 0, 0.27), mat=P["flame_core"], parent=root)
    return root


# =====================================================================
# 16. MEJA RITUAL & 17. KURSI GOYANG (Malam Jumat Horror Props)
# =====================================================================
def build_meja_ritual(P, loc=(0, 0, 0)):
    root = make_root("meja_ritual", loc)
    add_box("mr_top", (1.62, 1.02, 0.08), loc=(0, 0, 0.88), mat=P["wood_dark"], parent=root, bevel=0.015)
    add_box("mr_apron", (1.44, 0.84, 0.14), loc=(0, 0, 0.78), mat=P["wood_dark"], parent=root)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_lathe(f"mr_leg_{sx}_{sy}", [(0.04, 0), (0.055, 0.22), (0.04, 0.45), (0.06, 0.65), (0.055, 0.84)],
                      segs=10, loc=(sx * 0.68, sy * 0.38, 0), mat=P["wood_dark"], parent=root)
    # Embroidered crimson cloth runner draping over front & back
    add_box("mr_cloth", (0.86, 1.08, 0.025), loc=(0, 0, 0.93), mat=P["crimson"], parent=root, bevel=0.008)
    for sy in (-1, 1):
        add_box(f"mr_drape_{sy}", (0.86, 0.025, 0.30), loc=(0, sy * 0.53, 0.78), mat=P["crimson"], parent=root, bevel=0.008)
    # Brass incense burner (pedupaan) + ceramic flower bowl + twin candles
    add_lathe("mr_burner", [(0.10, 0), (0.06, 0.08), (0.14, 0.16), (0.12, 0.22)], segs=14, loc=(0, 0, 0.94), mat=P["brass"], parent=root)
    add_sphere("mr_ember", 0.08, segs=8, rings=6, scale=(1, 1, 0.4), loc=(0, 0, 1.15), mat=P["flame_outer"], parent=root)
    add_cyl("mr_bowl", 0.11, 0.15, 0.08, segs=12, loc=(-0.44, -0.10, 0.96), mat=P["cream"], parent=root)
    add_sphere("mr_flowers", 0.12, segs=8, rings=6, scale=(1, 1, 0.45), loc=(-0.44, -0.10, 1.01), mat=P["flower_pink"], parent=root)
    for cx, cy in ((0.54, -0.26), (-0.54, 0.26)):
        add_cyl(f"mr_c_{cx:.1f}", 0.036, 0.034, 0.24, segs=10, loc=(cx, cy, 1.05), mat=P["white"], parent=root)
        add_lathe(f"mr_f_{cx:.1f}", [(0, 0), (0.022, 0.025), (0, 0.095)], segs=8, loc=(cx, cy, 1.18), mat=P["flame_core"], parent=root)
    return root


def build_kursi_goyang(P, loc=(0, 0, 0)):
    root = make_root("kursi_goyang", loc)
    # Curved wooden rocker runners
    for sx in (-1, 1):
        rx = sx * 0.30
        add_tube_curve(f"kg_rock_{sx}", [
            ((rx, -0.48, 0.14), 0.028), ((rx, -0.24, 0.045), 0.028),
            ((rx, 0.0, 0.028), 0.028), ((rx, 0.24, 0.045), 0.028), ((rx, 0.48, 0.14), 0.028),
        ], segs=8, mat=P["wood_dark"], parent=root)
        # Front & back legs + armrests
        add_cyl(f"kg_lf_{sx}", 0.028, 0.028, 0.46, segs=8, loc=(rx, -0.24, 0.26), mat=P["wood_dark"], parent=root)
        add_cyl(f"kg_lb_{sx}", 0.028, 0.028, 0.96, segs=8, loc=(rx, 0.26, 0.50), rot=(-0.14, 0, 0), mat=P["wood_dark"], parent=root)
        add_box(f"kg_arm_{sx}", (0.06, 0.54, 0.04), loc=(rx, 0.0, 0.68), mat=P["wood"], parent=root, bevel=0.01)
        add_cyl(f"kg_apost_{sx}", 0.022, 0.022, 0.22, segs=8, loc=(rx, -0.24, 0.58), mat=P["wood_dark"], parent=root)
    # Woven rattan seat & slatted backrest
    add_box("kg_sframe", (0.64, 0.56, 0.06), loc=(0, 0.0, 0.48), mat=P["wood_dark"], parent=root, bevel=0.01)
    add_box("kg_rattan", (0.52, 0.44, 0.03), loc=(0, 0.0, 0.50), mat=P["rattan"], parent=root, bevel=0.005)
    add_box("kg_btop", (0.66, 0.05, 0.14), loc=(0, 0.34, 0.98), rot=(-0.14, 0, 0), mat=P["wood_dark"], parent=root, bevel=0.015)
    for k in range(5):
        add_box(f"kg_slat_{k}", (0.05, 0.025, 0.44), loc=(-0.22 + k * 0.11, 0.30, 0.72), rot=(-0.14, 0, 0), mat=P["rattan"], parent=root)
    return root


# =====================================================================
# 18. SAMPAH, 19. SPANDUK, 20. TIANG PINANG, 21. GAWANG
# =====================================================================
def build_sampah(P, loc=(0, 0, 0)):
    root = make_root("sampah", loc)
    # Crinkled tied plastic trash bag
    add_organic_blob("sp_bag", 0.28, scale=(1.05, 0.96, 0.85), loc=(0, 0, 0.22), subdiv=2, amp=0.16, freq=5.5, seed=71, mat=P["trash_bag"], parent=root)
    add_cyl("sp_neck", 0.08, 0.06, 0.10, segs=10, loc=(0.02, 0, 0.44), mat=P["trash_bag"], parent=root)
    for sx in (-1, 1):
        add_cyl(f"sp_ear_{sx}", 0.055, 0.015, 0.16, segs=8, loc=(0.02 + sx * 0.06, 0, 0.52), rot=(0, sx * 0.42, 0), mat=P["trash_bag"], parent=root)
    # Crushed plastic water bottle + crumpled paper beside bag
    add_cyl("sp_bot", 0.042, 0.042, 0.20, segs=10, loc=(0.38, -0.10, 0.042), rot=(0.2, math.pi * 0.5, 0.4), mat=P["plastic_blue"], parent=root)
    add_cyl("sp_cap", 0.022, 0.022, 0.03, segs=8, loc=(0.48, -0.05, 0.042), rot=(0.2, math.pi * 0.5, 0.4), mat=P["blue"], parent=root)
    add_organic_blob("sp_paper", 0.075, scale=(1.1, 0.9, 0.75), loc=(-0.34, -0.14, 0.055), subdiv=1, amp=0.28, freq=6.0, seed=72, mat=P["white"], parent=root, smooth=False)
    return root


def build_spanduk(P, loc=(0, 0, 0)):
    root = make_root("spanduk", loc)
    for sx in (-1, 1):
        add_cyl(f"sn_pole_{sx}", 0.042, 0.035, 2.55, segs=8, loc=(sx * 1.62, 0, 1.22), mat=P["bamboo"], parent=root)
    # Gently billowing banner cloth
    bm = bmesh.new()
    cols, rows = 10, 3
    grid_f = []
    grid_b = []
    for j in range(rows + 1):
        v = j / rows
        z = 1.38 + v * 0.92
        rf, rb = [], []
        for i in range(cols + 1):
            u = i / cols
            x = -1.56 + u * 3.12
            y = math.sin(u * math.pi) * 0.08 * math.sin(v * math.pi + 0.3)
            rf.append(bm.verts.new((x, y - 0.012, z)))
            rb.append(bm.verts.new((x, y + 0.012, z)))
        grid_f.append(rf)
        grid_b.append(rb)
    for j in range(rows):
        for i in range(cols):
            bm.faces.new((grid_f[j][i], grid_f[j][i + 1], grid_f[j + 1][i + 1], grid_f[j + 1][i]))
            bm.faces.new((grid_b[j][i], grid_b[j + 1][i], grid_b[j + 1][i + 1], grid_b[j][i + 1]))
    create_obj("sn_cloth", bm, mat=P["yellow"], smooth=True, parent=root)
    add_box("sn_stripe_r", (2.60, 0.05, 0.24), loc=(0, -0.04, 1.94), mat=P["red"], parent=root)
    add_box("sn_stripe_b", (2.10, 0.05, 0.14), loc=(0, -0.04, 1.64), mat=P["blue"], parent=root)
    return root


def build_tiang_pinang(P, loc=(0, 0, 0)):
    root = make_root("tiang_pinang", loc)
    add_cyl("tp_pole", 0.16, 0.11, 8.2, segs=14, loc=(0, 0, 4.0), mat=P["grease_pole"], parent=root)
    # Bamboo prize wheel ring at top
    for k in range(8):
        a = k / 8 * math.tau
        add_cyl(f"tp_sp_{k}", 0.03, 0.03, 2.2, segs=6, loc=(0, 0, 7.65), rot=(0, math.pi * 0.5, a), mat=P["bamboo"], parent=root)
        # Hanging prizes (buckets, boxes, bags)
        px, py = math.cos(a) * 0.95, math.sin(a) * 0.95
        add_cyl(f"tp_str_{k}", 0.01, 0.01, 0.45, segs=5, loc=(px, py, 7.42), mat=P["rope"], parent=root)
        pmat = [P["red"], P["yellow"], P["blue"], P["orange"]][k % 4]
        if k % 2 == 0:
            add_cyl(f"tp_bkt_{k}", 0.13, 0.18, 0.28, segs=10, loc=(px, py, 7.12), mat=pmat, parent=root)
        else:
            add_box(f"tp_box_{k}", (0.28, 0.22, 0.24), loc=(px, py, 7.12), mat=pmat, parent=root, bevel=0.015)
    # Red-and-white mini flag on very top
    add_cyl("tp_toppole", 0.025, 0.02, 0.85, segs=8, loc=(0, 0, 8.45), mat=P["bamboo"], parent=root)
    add_box("tp_fr", (0.55, 0.03, 0.18), loc=(0.28, 0, 8.76), mat=P["red"], parent=root)
    add_box("tp_fw", (0.55, 0.03, 0.18), loc=(0.28, 0, 8.58), mat=P["white"], parent=root)
    return root


def build_gawang(P, loc=(0, 0, 0)):
    root = make_root("gawang", loc)
    # Front posts & crossbar
    for sx in (-1, 1):
        add_cyl(f"gw_p_{sx}", 0.055, 0.055, 2.35, segs=12, loc=(sx * 2.5, 0, 1.12), mat=P["white"], parent=root)
        # Rear angled net support frame
        add_cyl(f"gw_rt_{sx}", 0.032, 0.032, 1.0, segs=8, loc=(sx * 2.5, 0.5, 2.24), rot=(math.pi * 0.5, 0, 0), mat=P["white"], parent=root)
        add_cyl(f"gw_rb_{sx}", 0.032, 0.032, 1.4, segs=8, loc=(sx * 2.5, 0.7, 0.04), rot=(math.pi * 0.5, 0, 0), mat=P["white"], parent=root)
        add_cyl(f"gw_rd_{sx}", 0.032, 0.032, 2.30, segs=8, loc=(sx * 2.5, 1.2, 1.12), rot=(-0.18, 0, 0), mat=P["white"], parent=root)
    add_cyl("gw_bar", 0.055, 0.055, 5.12, segs=12, loc=(0, 0, 2.24), rot=(0, math.pi * 0.5, 0), mat=P["white"], parent=root)
    add_cyl("gw_rbar_t", 0.032, 0.032, 5.05, segs=8, loc=(0, 1.0, 2.24), rot=(0, math.pi * 0.5, 0), mat=P["white"], parent=root)
    add_cyl("gw_rbar_b", 0.032, 0.032, 5.05, segs=8, loc=(0, 1.4, 0.04), rot=(0, math.pi * 0.5, 0), mat=P["white"], parent=root)
    # Crisp light net strands across back
    for i in range(11):
        x = -2.25 + i * 0.45
        add_cyl(f"gw_nv_{i}", 0.008, 0.008, 2.24, segs=4, loc=(x, 1.2, 1.12), rot=(-0.18, 0, 0), mat=P["cream"], parent=root)
    for j in range(5):
        z = 0.36 + j * 0.44
        y = 1.4 - (z / 2.24) * 0.4
        add_cyl(f"gw_nh_{j}", 0.008, 0.008, 5.0, segs=4, loc=(0, y, z), rot=(0, math.pi * 0.5, 0), mat=P["cream"], parent=root)
    return root


def main():
    ensure_scene("Akamsi_Props")
    P = make_palette()

    builders = [
        ("gerobak_bakso",  build_gerobak_bakso,  (-16, 0, 0)),
        ("angkot",         build_angkot,         (-10, 0, 0)),
        ("motor_bebek",    build_motor_bebek,    (-5, 0, 0)),
        ("pohon_kelapa",   build_pohon_kelapa,   (2, 0, 0)),
        ("pohon_beringin", build_pohon_beringin, (11, 0, 0)),
        ("pohon_mangga",   build_pohon_mangga,   (20, 0, 0)),
        ("rumpun_bambu",   build_rumpun_bambu,   (-16, -10, 0)),
        ("pohon_mati",     build_pohon_mati,     (-10, -10, 0)),
        ("semak",          build_semak,          (-5, -10, 0)),
        ("batu",           build_batu,           (-1, -10, 0)),
        ("lampu_jalan",    build_lampu_jalan,    (3, -10, 0)),
        ("meja_kursi",     build_meja_kursi,     (7, -10, 0)),
        ("pagar_bambu",    build_pagar_bambu,    (12, -10, 0)),
        ("obor",           build_obor,           (16, -10, 0)),
        ("lilin",          build_lilin,          (18, -10, 0)),
        ("meja_ritual",    build_meja_ritual,    (-12, -18, 0)),
        ("kursi_goyang",   build_kursi_goyang,   (-8, -18, 0)),
        ("sampah",         build_sampah,         (-4, -18, 0)),
        ("spanduk",        build_spanduk,        (1, -18, 0)),
        ("tiang_pinang",   build_tiang_pinang,   (7, -18, 0)),
        ("gawang",         build_gawang,         (14, -18, 0)),
    ]

    for idx, (name, fn, loc) in enumerate(builders):
        root = fn(P, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        ao_s = 12 if name.startswith("pohon_") else 16
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=True, ao_samples=ao_s, ao_dist=1.6, ao_strength=0.38,
            ground_ao=0.14, ground_ao_height=0.45, seed=200 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_props.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
