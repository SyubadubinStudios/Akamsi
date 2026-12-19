import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from akamsi_blender_lib import (
    CHAR_DIR, BLEND_DIR, ensure_scene, make_mat, create_obj,
    add_box, add_cyl, add_sphere, add_lathe,
    export_hierarchy_to_akmesh,
)


def make_char_mats():
    # Neutral white tintable materials (runtime colDiffuse tints to Skin/Shirt/Pants/Hair/Accent)
    # Plus fixed-color accent materials for details like shoe soles, belt buckles, visor glass, pocong ropes!
    def mat_tint(name, preview_srgb, rough=0.65, em=0.0, tint_mul=1.0):
        m = make_mat(name, preview_srgb, roughness=rough, emissive=em, jitter=0.0)
        m["ak_fixed_color"] = False
        m["ak_tint_mul"] = float(tint_mul)
        return m

    def mat_fixed(name, srgb, rough=0.55, em=0.0, metallic=0.0):
        m = make_mat(name, srgb, roughness=rough, emissive=em, metallic=metallic, jitter=0.0)
        m["ak_fixed_color"] = True
        return m

    return {
        "skin":        mat_tint("C_Skin",       (0.84, 0.66, 0.52), rough=0.58),
        "cloth":       mat_tint("C_Cloth",      (0.88, 0.88, 0.86), rough=0.78),
        "cloth_shade": mat_tint("C_ClothShade", (0.70, 0.70, 0.68), rough=0.80, tint_mul=0.82),
        "hair":        mat_tint("C_Hair",       (0.16, 0.13, 0.11), rough=0.52),
        "helmet":      mat_tint("C_Helmet",     (0.18, 0.65, 0.34), rough=0.22),
        "eye_white":   mat_tint("C_EyeWhite",   (0.98, 0.98, 0.97), rough=0.08),
        "pupil":       mat_fixed("C_Pupil",     (0.08, 0.06, 0.05), rough=0.06),
        "lip":         mat_fixed("C_Lip",       (0.76, 0.56, 0.52), rough=0.48),
        "sole":        mat_fixed("C_Sole",      (0.86, 0.85, 0.82), rough=0.72),
        "belt":        mat_fixed("C_Belt",      (0.22, 0.16, 0.12), rough=0.55),
        "buckle":      mat_fixed("C_Buckle",    (0.82, 0.72, 0.42), rough=0.22, metallic=0.8),
        "peci_velvet": mat_fixed("C_Peci",      (0.09, 0.09, 0.11), rough=0.88),
        "visor":       mat_fixed("C_Visor",     (0.16, 0.22, 0.26), rough=0.06, metallic=0.2),
        "glass_lens":  mat_fixed("C_Lens",      (0.14, 0.18, 0.22), rough=0.06, metallic=0.25),
        "frame_dark":  mat_fixed("C_FrameDark", (0.12, 0.12, 0.14), rough=0.35, metallic=0.5),
        "metal_gold":  mat_fixed("C_Gold",      (0.92, 0.76, 0.24), rough=0.22, metallic=0.85),
        "kafan":       mat_fixed("C_Kafan",     (0.91, 0.90, 0.84), rough=0.85),
        "kafan_rope":  mat_fixed("C_KafanRope", (0.64, 0.60, 0.52), rough=0.92),
        "ghost_face":  mat_fixed("C_GhostFace", (0.56, 0.58, 0.54), rough=0.75),
        "ghost_eye":   mat_fixed("C_GhostEye",  (0.04, 0.04, 0.05), rough=0.15),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def loft_rings(name, ring_specs, segs=18, mat=None, parent=None, smooth=True, cap_bottom=True, cap_top=True, deform_fn=None):
    """
    ring_specs: list of (z, rx, ry, y_offset) from bottom to top in Blender Z-up (-Y front).
    Optional deform_fn(theta, z_idx, z_frac, x, y, z) -> (x, y, z) for anatomical sculpting!
    """
    bm = bmesh.new()
    rings = []
    n = len(ring_specs)
    for zi, (z, rx, ry, yoff) in enumerate(ring_specs):
        zf = zi / max(1, n - 1)
        if rx <= 1e-5 and ry <= 1e-5:
            p = (0.0, yoff, z)
            if deform_fn:
                p = deform_fn(0.0, zi, zf, p[0], p[1], p[2])
            rings.append([bm.verts.new(p)])
        else:
            ring = []
            for s in range(segs):
                th = s / segs * math.tau
                x = math.cos(th) * rx
                y = math.sin(th) * ry + yoff
                pz = z
                if deform_fn:
                    x, y, pz = deform_fn(th, zi, zf, x, y, pz)
                ring.append(bm.verts.new((x, y, pz)))
            rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        if len(r0) == 1 and len(r1) > 1:
            for s in range(segs):
                bm.faces.new((r0[0], r1[(s + 1) % segs], r1[s]))
        elif len(r0) > 1 and len(r1) == 1:
            for s in range(segs):
                bm.faces.new((r0[s], r0[(s + 1) % segs], r1[0]))
        elif len(r0) > 1 and len(r1) > 1:
            for s in range(segs):
                s2 = (s + 1) % segs
                bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))

    if cap_bottom and len(rings[0]) > 2:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top and len(rings[-1]) > 2:
        bm.faces.new(rings[-1])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent)


def add_hair_lock(name, pts_widths, mat, parent, segs=6):
    """Sculpts a curved tapering hair strand/ribbon along ((x,y,z), width_x, thick_y)."""
    bm = bmesh.new()
    rings = []
    n = len(pts_widths)
    for i, (pt, wx, ty) in enumerate(pts_widths):
        p = Vector(pt)
        if i == 0:
            tan = (Vector(pts_widths[1][0]) - p).normalized()
        elif i == n - 1:
            tan = (p - Vector(pts_widths[i - 1][0])).normalized()
        else:
            tan = (Vector(pts_widths[i + 1][0]) - Vector(pts_widths[i - 1][0])).normalized()
        ref = Vector((0, -1, 0)) if abs(tan.y) < 0.85 else Vector((1, 0, 0))
        u = ref.cross(tan).normalized()
        v = tan.cross(u).normalized()
        if wx <= 1e-4 and ty <= 1e-4:
            rings.append([bm.verts.new(p)])
        else:
            ring = []
            for s in range(segs):
                a = s / segs * math.tau
                ring.append(bm.verts.new(p + u * (math.cos(a) * wx) + v * (math.sin(a) * ty)))
            rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        if len(r0) > 1 and len(r1) == 1:
            for s in range(segs):
                bm.faces.new((r0[s], r0[(s + 1) % segs], r1[0]))
        elif len(r0) == 1 and len(r1) > 1:
            for s in range(segs):
                bm.faces.new((r0[0], r1[(s + 1) % segs], r1[s]))
        elif len(r0) > 1 and len(r1) > 1:
            for s in range(segs):
                s2 = (s + 1) % segs
                bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    if len(rings[0]) > 2:
        bm.faces.new(list(reversed(rings[0])))
    if len(rings[-1]) > 2:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=True, parent=parent)


# =====================================================================
# 1. SCULPTED HUMAN HEAD + NECK + EARS + NOSE (origin = head center)
# =====================================================================
def build_head(M, loc=(0, 0, 0)):
    root = make_root("char_head", loc)
    # Head spans roughly z = -0.14 (chin) to z = +0.16 (crown), width ~0.22, depth ~0.24
    # Front of face is -Y!
    # Ring specs: (z, rx, ry, yoff)
    head_specs = [
        (-0.142, 0.000, 0.000, -0.022),  # chin bottom tip
        (-0.130, 0.044, 0.056, -0.018),  # chin contour
        (-0.105, 0.068, 0.084, -0.014),  # jawline lower
        (-0.070, 0.088, 0.104, -0.010),  # jaw / mouth level
        (-0.032, 0.100, 0.114, -0.006),  # cheeks / nose base
        ( 0.008, 0.106, 0.118, -0.004),  # cheekbones / eye level
        ( 0.048, 0.106, 0.120,  0.000),  # brow / temples
        ( 0.092, 0.103, 0.120,  0.004),  # forehead / upper skull
        ( 0.128, 0.088, 0.106,  0.006),  # upper cranium
        ( 0.152, 0.056, 0.072,  0.004),  # crown
        ( 0.162, 0.000, 0.000,  0.002),  # top apex
    ]

    def head_sculpt(th, zi, zf, x, y, z):
        # Front is sin(th) < 0 (y < 0); back is sin(th) > 0 (y > 0)
        front = max(0.0, -math.sin(th))
        back = max(0.0, math.sin(th))
        ax = abs(x)
        # Taper chin/jaw slightly narrower in front for natural oval/heart face
        if z < -0.04:
            taper = (-0.04 - z) / 0.10
            x *= (1.0 - 0.18 * taper * front)
            # Subtle chin prominence
            if -0.135 < z < -0.095:
                y -= 0.009 * (front ** 3)
        # Subtle eye socket depression around z = 0.015, x = +-0.044
        eye_dz = (z - 0.016) / 0.028
        eye_dx = (ax - 0.044) / 0.026
        eye_d2 = eye_dz * eye_dz + eye_dx * eye_dx
        if front > 0.35 and eye_d2 < 1.2:
            y += 0.010 * math.exp(-eye_d2 * 1.8) * front
        # Subtle brow ridge at z = 0.048
        brow_dz = (z - 0.048) / 0.018
        if front > 0.45 and abs(brow_dz) < 1.5 and ax < 0.075:
            y -= 0.007 * math.exp(-brow_dz * brow_dz * 1.6) * front
        # Subtle cheekbone fullness at z = -0.012, x = +-0.068
        chk_dz = (z + 0.012) / 0.028
        chk_dx = (ax - 0.068) / 0.028
        if front > 0.25 and (chk_dz * chk_dz + chk_dx * chk_dx) < 1.3:
            y -= 0.006 * math.exp(-(chk_dz * chk_dz + chk_dx * chk_dx) * 1.5)
        # Occipital back-of-skull fullness
        if 0.0 < z < 0.11 and back > 0.3:
            y += 0.010 * math.sin((z / 0.11) * math.pi) * back
        return (x, y, z)

    loft_rings("ch_skull", head_specs, segs=24, mat=M["skin"], parent=root, deform_fn=head_sculpt)

    # Sculpted anatomical nose (bridge + tip + nostril wings)
    bm_n = bmesh.new()
    nose_specs = [
        (-0.036, 0.016, 0.014, -0.122),  # base / nostrils
        (-0.025, 0.014, 0.018, -0.130),  # tip
        (-0.004, 0.010, 0.013, -0.122),  # mid bridge
        ( 0.022, 0.009, 0.008, -0.115),  # upper bridge into brow
    ]
    # Build via loft_rings
    loft_rings("ch_nose", nose_specs, segs=12, mat=M["skin"], parent=root)

    # Sculpted ears on left & right sides (x = +-0.104)
    for sx in (-1, 1):
        add_sphere(f"ch_ear_{sx}", 0.024, segs=10, rings=8, scale=(0.45, 0.85, 1.38),
                   loc=(sx * 0.104, 0.008, -0.004), rot=(0.08, sx * -0.18, sx * 0.22), mat=M["skin"], parent=root)

    # Contoured anatomical neck tapering smoothly into clavicle base
    neck_specs = [
        (-0.225, 0.064, 0.058, 0.006),
        (-0.185, 0.052, 0.052, 0.008),
        (-0.140, 0.049, 0.050, 0.010),
        (-0.095, 0.054, 0.054, 0.010),
    ]
    loft_rings("ch_neck", neck_specs, segs=16, mat=M["skin"], parent=root)
    return root


def build_face_parts(M, base_x=0.0):
    # Eye (smooth glossy sclera nestled cleanly into socket + subtle upper lash lid)
    r_eye = make_root("char_eye", (base_x, 0, 0))
    add_sphere("ce_ball", 0.020, segs=14, rings=10, scale=(1.12, 0.42, 0.96), mat=M["eye_white"], parent=r_eye)
    add_hair_lock("ce_lid", [
        ((-0.021, -0.002, 0.008), 0.0035, 0.0035),
        (( 0.000, -0.008, 0.017), 0.0045, 0.0040),
        (( 0.021, -0.002, 0.008), 0.0035, 0.0035),
    ], M["pupil"], r_eye, segs=6)

    # Pupil / Iris (rich dark iris with corneal gloss)
    r_pup = make_root("char_pupil", (base_x + 0.25, 0, 0))
    add_sphere("cp_iris", 0.0125, segs=12, rings=8, scale=(1.0, 0.36, 1.06), mat=M["pupil"], parent=r_pup)

    # Sculpted arched eyebrow
    r_brow = make_root("char_brow", (base_x + 0.5, 0, 0))
    add_hair_lock("cb_arch", [
        ((-0.022, 0.003, -0.002), 0.004, 0.004),
        ((-0.005, -0.002, 0.004), 0.0055, 0.0045),
        (( 0.011, -0.001, 0.003), 0.005, 0.004),
        (( 0.024,  0.004, -0.003), 0.0025, 0.003),
    ], M["hair"], r_brow, segs=6)

    # Expressive curved smile mouth / lips
    r_mouth = make_root("char_mouth", (base_x + 0.75, 0, 0))
    add_hair_lock("cm_smile", [
        ((-0.024,  0.004,  0.004), 0.004, 0.004),
        ((-0.010, -0.002, -0.002), 0.007, 0.0055),
        (( 0.010, -0.002, -0.002), 0.007, 0.0055),
        (( 0.024,  0.004,  0.004), 0.004, 0.004),
    ], M["lip"], r_mouth, segs=8)
    return [r_eye, r_pup, r_brow, r_mouth]


# =====================================================================
# 2. SCULPTED TORSOS, PELVIS, SKIRTS & GHOST DRESS
# =====================================================================
def build_torso_casual(M, loc=(0, 0, 0)):
    """Fitted anatomical t-shirt torso (origin at hip y=0, spans z=0.00..0.54)."""
    root = make_root("char_torso_casual", loc)
    specs = [
        (0.02, 0.168, 0.114, 0.004),  # shirt hem cleanly above/around belt
        (0.08, 0.158, 0.108, 0.002),  # lower waist
        (0.16, 0.154, 0.106, 0.000),  # natural waist taper
        (0.27, 0.172, 0.118, -0.005), # lower ribcage
        (0.37, 0.190, 0.122, -0.006), # full chest
        (0.44, 0.196, 0.108, -0.002), # smooth rounded shoulders
        (0.49, 0.144, 0.088,  0.004), # trapezius slope
        (0.54, 0.076, 0.072,  0.006), # crew neck opening
    ]
    def torso_sculpt(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        back = max(0.0, math.sin(th))
        # Subtle pectoral / chest fullness
        if 0.28 < z < 0.43 and front > 0.2:
            y -= 0.012 * math.sin(((z - 0.28) / 0.15) * math.pi) * (front ** 1.5)
        # Subtle shoulder-blade / spine contour on back
        if 0.25 < z < 0.45 and back > 0.4:
            y += 0.008 * math.sin(abs(math.cos(th)) * math.pi) * back
        # Gentle waist fabric folds
        if 0.02 < z < 0.16:
            r_mod = 1.0 + 0.016 * math.sin(th * 6.0 + z * 22.0)
            x *= r_mod
            y *= r_mod
        return (x, y, z)

    loft_rings("ct_body", specs, segs=24, mat=M["cloth"], parent=root, deform_fn=torso_sculpt)
    # Ribbed crew-neck collar ring
    add_lathe("ct_collar", [(0.074, 0.515), (0.084, 0.525), (0.082, 0.550), (0.068, 0.552)], segs=18,
              loc=(0, 0.006, 0), scale_xy=(1.05, 0.96), mat=M["cloth_shade"], parent=root)
    return root


def build_torso_jacket(M, loc=(0, 0, 0)):
    """Structured collared jacket / uniform shirt with collar lapels, front placket & pockets."""
    root = make_root("char_torso_jacket", loc)
    specs = [
        (0.01, 0.176, 0.120, 0.004),
        (0.09, 0.166, 0.114, 0.002),
        (0.18, 0.164, 0.112, 0.000),
        (0.30, 0.182, 0.122, -0.005),
        (0.39, 0.196, 0.124, -0.006),
        (0.45, 0.202, 0.110, -0.001),
        (0.50, 0.148, 0.092,  0.004),
        (0.545, 0.080, 0.074, 0.006),
    ]
    loft_rings("cj_body", specs, segs=24, mat=M["cloth"], parent=root)
    # Crisp folded shirt/jacket collar
    add_lathe("cj_collar", [(0.086, 0.51), (0.098, 0.53), (0.094, 0.575), (0.074, 0.575)], segs=18,
              loc=(0, 0.008, 0), scale_xy=(1.06, 0.95), mat=M["cloth"], parent=root)
    # Front vertical placket & twin breast pockets + subtle buttons
    add_box("cj_placket", (0.044, 0.025, 0.46), loc=(0, -0.120, 0.26), mat=M["cloth_shade"], parent=root, bevel=0.006)
    for sx in (-1, 1):
        add_box(f"cj_pkt_{sx}", (0.088, 0.022, 0.095), loc=(sx * 0.088, -0.120, 0.33), rot=(0, 0, sx * -0.16), mat=M["cloth_shade"], parent=root, bevel=0.006)
    for k in range(4):
        add_sphere(f"cj_btn_{k}", 0.011, segs=8, rings=6, loc=(0, -0.132, 0.12 + k * 0.105), mat=M["buckle"], parent=root)
    return root


def build_torso_kebaya(M, loc=(0, 0, 0)):
    """Fitted traditional Indonesian Kebaya / Batik tunic with flared waist hem & lapel."""
    root = make_root("char_torso_kebaya", loc)
    specs = [
        (-0.08, 0.198, 0.138, 0.005),  # gracefully flared kebaya peplum hem cleanly outside sarong
        ( 0.02, 0.178, 0.124, 0.004),
        ( 0.14, 0.146, 0.102, 0.000),  # defined tapered waist
        ( 0.26, 0.162, 0.114, -0.006),
        ( 0.36, 0.180, 0.124, -0.010), # bust contour
        ( 0.44, 0.186, 0.104, -0.002), # graceful rounded shoulders
        ( 0.49, 0.136, 0.084,  0.004),
        ( 0.54, 0.072, 0.068,  0.006),
    ]
    def kebaya_fold(th, zi, zf, x, y, z):
        if z < 0.08:
            amp = (0.08 - z) / 0.16
            r_mod = 1.0 + 0.04 * amp * math.sin(th * 8.0)
            x *= r_mod
            y *= r_mod
        return (x, y, z)

    loft_rings("ck_body", specs, segs=24, mat=M["cloth"], parent=root, deform_fn=kebaya_fold)
    # Front kutubaru panel & golden brooch (bros kebaya)
    add_box("ck_kutubaru", (0.075, 0.024, 0.38), loc=(0, -0.120, 0.24), mat=M["cloth_shade"], parent=root, bevel=0.006)
    add_sphere("ck_brooch", 0.022, segs=10, rings=8, scale=(1.0, 0.45, 1.3), loc=(0, -0.132, 0.38), mat=M["metal_gold"], parent=root)
    return root


def build_pelvis_pants(M, loc=(0, 0, 0)):
    """Anatomical hips & trouser waistband with belt + buckle (origin at hip y=0)."""
    root = make_root("char_pelvis_pants", loc)
    specs = [
        (-0.11, 0.156, 0.108, 0.004),
        (-0.04, 0.168, 0.115, 0.005),
        ( 0.02, 0.164, 0.112, 0.004),
        ( 0.05, 0.150, 0.102, 0.003),
    ]
    loft_rings("cp_hips", specs, segs=22, mat=M["cloth"], parent=root)
    # Leather belt & metallic buckle sitting cleanly at trouser waistband (z = 0.00..0.038)
    add_lathe("cp_belt", [(0.173, -0.002), (0.178, 0.002), (0.178, 0.036), (0.173, 0.040)], segs=22,
              loc=(0, 0.004, 0), scale_xy=(1.0, 0.69), mat=M["belt"], parent=root, cap_bottom=False, cap_top=False)
    add_box("cp_buckle", (0.054, 0.024, 0.042), loc=(0, -0.124, 0.019), mat=M["buckle"], parent=root, bevel=0.005)
    return root


def build_skirt_sarong(M, loc=(0, 0, 0)):
    """Traditional draped Indonesian Sarong / Kain Batik wrap skirt with cloth pleats."""
    root = make_root("char_skirt_sarong", loc)
    specs = [
        (-0.78, 0.212, 0.154, 0.006),  # ankle hem
        (-0.56, 0.198, 0.142, 0.006),
        (-0.34, 0.188, 0.132, 0.005),
        (-0.14, 0.178, 0.124, 0.005),
        (-0.02, 0.162, 0.112, 0.004),
        ( 0.04, 0.146, 0.100, 0.002),  # tucked smoothly under kebaya/shirt waist
    ]
    def sarong_folds(th, zi, zf, x, y, z):
        drop = max(0.0, (0.02 - z) / 0.80)
        # Soft vertical drapery pleats
        pleat = 1.0 + 0.045 * drop * math.sin(th * 9.0 + 0.5)
        # Characteristic overlapping front batik fold (wiru)
        if abs(th + math.pi * 0.5) < 0.28:
            pleat += 0.04 * (1.0 - abs(th + math.pi * 0.5) / 0.28)
        return (x * pleat, y * pleat, z)

    loft_rings("cs_sarong", specs, segs=26, mat=M["cloth"], parent=root, deform_fn=sarong_folds)
    return root


def build_dress_kunti(M, loc=(0, 0, 0)):
    """Eerie long flowing tattered Kuntilanak white gown hanging from hip/torso down."""
    root = make_root("char_dress_kunti", loc)
    specs = [
        (-1.12, 0.34, 0.28, 0.04),
        (-0.82, 0.28, 0.22, 0.02),
        (-0.50, 0.23, 0.17, 0.01),
        (-0.20, 0.19, 0.13, 0.00),
        ( 0.05, 0.16, 0.11, 0.00),
    ]
    def kunti_drape(th, zi, zf, x, y, z):
        drop = max(0.0, (0.05 - z) / 1.18)
        fold = 1.0 + 0.14 * drop * math.sin(th * 7.0 + drop * 2.0) + 0.07 * drop * math.cos(th * 13.0)
        # Tattered uneven lower hem
        z_tatter = z + (0.08 * math.sin(th * 11.0) if zi == 0 else 0.0)
        return (x * fold, y * fold, z_tatter)

    loft_rings("ck_dress", specs, segs=28, mat=M["cloth"], parent=root, deform_fn=kunti_drape, cap_bottom=False)
    return root


# =====================================================================
# 3. ANATOMICAL LIMBS, HANDS & SHOES
# =====================================================================
def build_limbs(M, base_x=0.0):
    roots = []

    # Upper arm (short sleeve shirt cap + upper arm muscle; origin at shoulder 0,0,0 -> hangs to z=-0.27)
    r_uas = make_root("char_upper_arm_short", (base_x, 0, 0))
    loft_rings("cuas_sleeve", [
        (-0.17, 0.058, 0.058, 0),  # sleeve cuff
        (-0.13, 0.062, 0.062, 0),
        (-0.05, 0.064, 0.062, 0),  # natural deltoid
        ( 0.00, 0.058, 0.056, 0),  # smooth rounded shoulder cap
        ( 0.032, 0.034, 0.034, 0),
        ( 0.044, 0.000, 0.000, 0),
    ], segs=16, mat=M["cloth"], parent=r_uas)
    roots.append(r_uas)

    # Bare upper arm lower half (skin below short sleeve, z=-0.13..-0.28)
    r_uab = make_root("char_upper_arm_bare", (base_x + 0.3, 0, 0))
    loft_rings("cuab_arm", [
        (-0.29, 0.000, 0.000, 0),
        (-0.27, 0.045, 0.045, 0),  # elbow
        (-0.20, 0.050, 0.051, 0),  # bicep/tricep
        (-0.13, 0.054, 0.054, 0),
    ], segs=14, mat=M["skin"], parent=r_uab)
    roots.append(r_uab)

    # Full long sleeve upper arm (z=0.044..-0.28)
    r_ual = make_root("char_upper_arm_long", (base_x + 0.6, 0, 0))
    loft_rings("cual_arm", [
        (-0.29, 0.000, 0.000, 0),
        (-0.27, 0.050, 0.050, 0),  # elbow
        (-0.16, 0.056, 0.056, 0),
        (-0.05, 0.062, 0.060, 0),  # natural deltoid
        ( 0.00, 0.056, 0.054, 0),
        ( 0.030, 0.032, 0.032, 0),
        ( 0.044, 0.000, 0.000, 0),
    ], segs=16, mat=M["cloth"], parent=r_ual)
    roots.append(r_ual)

    # Forearm (origin at elbow 0,0,0 -> hangs to wrist z=-0.24)
    r_fa = make_root("char_forearm", (base_x + 0.9, 0, 0))
    loft_rings("cfa_arm", [
        (-0.25, 0.000, 0.000, 0),
        (-0.24, 0.036, 0.032, 0),  # slender wrist
        (-0.15, 0.044, 0.042, 0),  # mid forearm
        (-0.05, 0.052, 0.050, 0),  # upper forearm muscle
        ( 0.02, 0.048, 0.048, 0),  # elbow joint cap
        ( 0.04, 0.000, 0.000, 0),
    ], segs=14, mat=M["skin"], parent=r_fa)
    roots.append(r_fa)

    # Sculpted Left & Right Hands (palm + thumb + curved fingers! Origin at wrist 0,0,0 -> hangs to z=-0.14)
    for side, name in ((-1, "char_hand_l"), (1, "char_hand_r")):
        r_h = make_root(name, (base_x + (1.2 if side < 0 else 1.5), 0, 0))
        # Palm
        loft_rings(f"{name}_palm", [
            (-0.078, 0.036, 0.020, 0),
            (-0.040, 0.038, 0.022, 0),
            (-0.005, 0.030, 0.020, 0),
            ( 0.012, 0.000, 0.000, 0),
        ], segs=12, mat=M["skin"], parent=r_h)
        # Gently curled grouped fingers (index, middle, ring, pinky contour)
        add_hair_lock(f"{name}_fingers", [
            ((0.0, 0.0, -0.072), 0.034, 0.016),
            ((0.0, -0.008, -0.112), 0.030, 0.013),
            ((0.0, -0.018, -0.142), 0.022, 0.009),
            ((0.0, -0.020, -0.150), 0.000, 0.000),
        ], M["skin"], r_h, segs=8)
        # Opposable thumb angled slightly inward & forward
        tx = -side * 0.036  # inward toward front-center
        add_hair_lock(f"{name}_thumb", [
            ((tx * 0.7, -0.010, -0.032), 0.013, 0.012),
            ((tx * 1.15, -0.028, -0.068), 0.011, 0.010),
            ((tx * 1.05, -0.042, -0.095), 0.008, 0.008),
            ((tx * 1.00, -0.045, -0.102), 0.000, 0.000),
        ], M["skin"], r_h, segs=6)
        roots.append(r_h)

    # Thigh (origin at hip 0,0,0 -> hangs to knee z=-0.42)
    r_th = make_root("char_thigh", (base_x + 1.8, 0, 0))
    loft_rings("cth_leg", [
        (-0.44, 0.000, 0.000, 0),
        (-0.42, 0.066, 0.068, 0),   # knee
        (-0.28, 0.076, 0.080, -0.003), # mid thigh
        (-0.12, 0.088, 0.092, -0.002), # upper thigh
        ( 0.02, 0.086, 0.088, 0.000),  # hip cap
        ( 0.06, 0.000, 0.000, 0.000),
    ], segs=16, mat=M["cloth"], parent=r_th)
    roots.append(r_th)

    # Shin / Calf (origin at knee 0,0,0 -> hangs to ankle z=-0.39)
    r_sh = make_root("char_shin", (base_x + 2.1, 0, 0))
    loft_rings("csh_leg", [
        (-0.40, 0.000, 0.000, 0),
        (-0.38, 0.050, 0.052, 0.000),  # ankle / pant cuff
        (-0.26, 0.058, 0.062, 0.004),  # lower calf
        (-0.14, 0.068, 0.074, 0.008),  # muscular calf curve
        (-0.02, 0.066, 0.068, 0.000),  # knee joint cap
        ( 0.04, 0.000, 0.000, 0.000),
    ], segs=16, mat=M["cloth"], parent=r_sh)
    roots.append(r_sh)

    # Sculpted Sneaker / Shoe (origin at ankle 0,0,0; ground at z=-0.095, toe points -Y!)
    r_shoe = make_root("char_shoe", (base_x + 2.4, 0, 0))
    # Contoured shoe upper (lofted from heel +0.06 to toe -0.18 along Y via custom mesh)
    bm = bmesh.new()
    # Cross-sections along Y (back heel to front toe): (y, half_w, z_bot, z_top)
    shoe_sec = [
        ( 0.072, 0.036, -0.068,  0.004),  # heel back
        ( 0.035, 0.048, -0.072,  0.012),  # ankle collar
        (-0.025, 0.050, -0.072, -0.006),  # instep / tongue
        (-0.095, 0.052, -0.072, -0.024),  # forefoot
        (-0.155, 0.044, -0.070, -0.038),  # toe box
        (-0.182, 0.022, -0.062, -0.046),  # rounded toe tip
    ]
    segs_s = 12
    s_rings = []
    for y, hw, zb, zt in shoe_sec:
        zc = (zb + zt) * 0.5
        hz = (zt - zb) * 0.5
        ring = []
        for s in range(segs_s):
            a = s / segs_s * math.tau
            sx = math.cos(a) * hw
            sz = zc + math.sin(a) * hz
            if sz < zb + 0.008:
                sz = zb  # flat bottom
            ring.append(bm.verts.new((sx, y, sz)))
        s_rings.append(ring)
    for i in range(len(s_rings) - 1):
        r0, r1 = s_rings[i], s_rings[i + 1]
        for s in range(segs_s):
            s2 = (s + 1) % segs_s
            bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    bm.faces.new(list(reversed(s_rings[0])))
    bm.faces.new(s_rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("cshoe_upper", bm, mat=M["cloth"], smooth=True, parent=r_shoe)
    # Crisp white rubber sneaker sole
    add_box("cshoe_sole", (0.104, 0.252, 0.028), loc=(0, -0.052, -0.081), mat=M["sole"], parent=r_shoe, bevel=0.012, bevel_segs=2)
    roots.append(r_shoe)

    return roots


# =====================================================================
# 4. SCULPTED HAIRSTYLES & INDONESIAN HEADWEAR (origin = head center)
# =====================================================================
def add_hair_cap(name, mat, parent, cover_back=True, crown_boost=0.015, low_z=-0.03):
    """Natural fitted base hair volume hugging the cranium above the hairline (never clips face!)."""
    bm = bmesh.new()
    segs = 22
    rings_z = 9
    grid = []
    for j in range(rings_z):
        v = j / (rings_z - 1)  # 0 bottom rim .. 1 top crown
        row = []
        for i in range(segs):
            th = i / segs * math.tau  # sin(th)<0 is front (-Y), sin(th)>0 is back (+Y)
            front = max(0.0, -math.sin(th))
            back = max(0.0, math.sin(th))
            # Natural hairline: higher in front (forehead z=0.068), wraps behind ears (z=0.01), lower at nape (z=-0.06)
            z_rim = 0.068 * front + (-0.065 if cover_back else -0.025) * back + 0.015 * (1.0 - front - back)
            # Sideburns near temples
            if abs(math.cos(th)) > 0.85 and math.sin(th) < 0.2:
                z_rim -= 0.022
            z = z_rim + v * (0.168 + crown_boost - z_rim)
            # Cranium radius profile matching char_head + generous hair thickness so skull never pokes through
            dome = math.sqrt(max(0.0, 1.0 - max(0.0, (z - 0.040) / (0.138 + crown_boost)) ** 2))
            rx = (0.123 + 0.008 * (1.0 - v)) * dome
            ry = (0.140 + 0.008 * (1.0 - v)) * dome
            if j == rings_z - 1:
                rx = ry = 0.0
            # Slight organic layered hair wave
            wave = 1.0 + 0.028 * math.sin(th * 8.0 + v * 3.0) * (1.0 - v)
            x = math.cos(th) * rx * wave
            y = math.sin(th) * ry * wave + 0.005
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(rings_z - 1):
        for i in range(segs):
            i2 = (i + 1) % segs
            bm.faces.new((grid[j][i], grid[j][i2], grid[j + 1][i2], grid[j + 1][i]))
    # Close underside rim slightly inward so no hollow gap shows
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=True, parent=parent)


def build_hairstyles(M, base_x=0.0):
    roots = []

    # 1. Short sculpted side-part hair
    r_sh = make_root("char_hair_short", (base_x, 0, 0))
    add_hair_cap("chs_cap", M["hair"], r_sh, crown_boost=0.018)
    # Sculpted swept front fringe / bangs
    for li, (x0, x1, z0, z1, w) in enumerate([
        (-0.075, -0.02, 0.115, 0.068, 0.030),
        (-0.025,  0.035, 0.125, 0.074, 0.034),
        ( 0.030,  0.080, 0.115, 0.066, 0.028),
    ]):
        add_hair_lock(f"chs_fr_{li}", [
            ((x0, -0.080, z0 + 0.018), w * 0.9, 0.022),
            (((x0 + x1) * 0.5, -0.118, (z0 + z1) * 0.5), w, 0.020),
            ((x1, -0.115, z1), w * 0.45, 0.010),
            ((x1 + 0.008, -0.110, z1 - 0.008), 0.0, 0.0),
        ], M["hair"], r_sh)
    roots.append(r_sh)

    # 2. Spiky textured natural locks (NO floating cones!)
    r_sp = make_root("char_hair_spiky", (base_x + 0.4, 0, 0))
    add_hair_cap("chsp_cap", M["hair"], r_sp, crown_boost=0.015)
    tufts = [
        (( 0.00, -0.07, 0.13), ( 0.01, -0.11, 0.20), ( 0.02, -0.13, 0.24), 0.032),
        ((-0.05, -0.06, 0.12), (-0.08, -0.10, 0.18), (-0.11, -0.11, 0.21), 0.028),
        (( 0.05, -0.06, 0.12), ( 0.08, -0.09, 0.19), ( 0.11, -0.10, 0.22), 0.028),
        (( 0.00,  0.01, 0.14), ( 0.01,  0.03, 0.21), ( 0.02,  0.05, 0.24), 0.034),
        ((-0.06,  0.02, 0.12), (-0.10,  0.04, 0.18), (-0.13,  0.06, 0.20), 0.028),
        (( 0.06,  0.02, 0.12), ( 0.10,  0.04, 0.18), ( 0.13,  0.06, 0.20), 0.028),
        (( 0.00,  0.08, 0.11), ( 0.00,  0.13, 0.16), ( 0.00,  0.16, 0.18), 0.030),
        ((-0.04, -0.10, 0.09), (-0.06, -0.13, 0.07), (-0.07, -0.13, 0.04), 0.022),
        (( 0.04, -0.10, 0.09), ( 0.06, -0.13, 0.07), ( 0.07, -0.13, 0.04), 0.022),
    ]
    for ti, (p0, p1, p2, w) in enumerate(tufts):
        add_hair_lock(f"chsp_t_{ti}", [(p0, w, w * 0.7), (p1, w * 0.72, w * 0.5), (p2, 0.0, 0.0)], M["hair"], r_sp)
    roots.append(r_sp)

    # 3. Long flowing parted hair (cascading over shoulders & back)
    r_lg = make_root("char_hair_long", (base_x + 0.8, 0, 0))
    add_hair_cap("chlg_cap", M["hair"], r_lg, crown_boost=0.020)
    # Soft side-swept curtain bangs framing face
    for sx in (-1, 1):
        add_hair_lock(f"chlg_bang_{sx}", [
            ((sx * 0.015, -0.075, 0.145), 0.028, 0.020),
            ((sx * 0.082, -0.105, 0.072), 0.032, 0.020),
            ((sx * 0.112, -0.062, -0.035), 0.030, 0.022),
            ((sx * 0.118, -0.032, -0.185), 0.024, 0.018),
            ((sx * 0.112, -0.015, -0.290), 0.000, 0.000),
        ], M["hair"], r_lg)
    # Lush layered back waves cascading down
    for bi in range(7):
        frac = (bi - 3) / 3.0  # -1..1
        ang = frac * 1.15
        sx = math.sin(ang) * 0.112
        sy = math.cos(ang) * 0.118 + 0.012
        add_hair_lock(f"chlg_bk_{bi}", [
            ((sx * 0.9, sy * 0.9, 0.105), 0.042, 0.026),
            ((sx * 1.12, sy * 1.14, -0.030), 0.046, 0.028),
            ((sx * 1.18, sy * 1.24, -0.195), 0.042, 0.024),
            ((sx * 1.10, sy * 1.28, -0.345), 0.028, 0.016),
            ((sx * 1.05, sy * 1.25, -0.410), 0.000, 0.000),
        ], M["hair"], r_lg)
    roots.append(r_lg)

    # 4. Kuntilanak eerie extra-long hair (cascading past waist + tangled face locks!)
    r_kt = make_root("char_hair_kunti", (base_x + 1.2, 0, 0))
    add_hair_cap("chkt_cap", M["hair"], r_kt, crown_boost=0.016)
    for bi in range(9):
        frac = (bi - 4) / 4.0
        ang = frac * 1.35
        sx = math.sin(ang) * 0.116
        sy = math.cos(ang) * 0.122 + 0.012
        add_hair_lock(f"chkt_bk_{bi}", [
            ((sx * 0.9, sy * 0.9, 0.10), 0.042, 0.026),
            ((sx * 1.15, sy * 1.18, -0.10), 0.045, 0.026),
            ((sx * 1.24, sy * 1.32, -0.38), 0.038, 0.022),
            ((sx * 1.18, sy * 1.38, -0.68), 0.024, 0.014),
            ((sx * 1.14, sy * 1.36, -0.82), 0.000, 0.000),
        ], M["hair"], r_kt)
    # Eerie ragged locks draping over cheeks & partially veiling face
    for fi, fx in enumerate((-0.088, -0.046, 0.042, 0.088)):
        add_hair_lock(f"chkt_fr_{fi}", [
            ((fx * 0.7, -0.092, 0.132), 0.024, 0.016),
            ((fx * 1.02, -0.124, 0.015), 0.022, 0.014),
            ((fx * 1.08, -0.122, -0.165), 0.018, 0.012),
            ((fx * 1.05, -0.110, -0.360), 0.000, 0.000),
        ], M["hair"], r_kt)
    roots.append(r_kt)

    # 5. Bun / Traditional Javanese Konde (Sanggul)
    r_bn = make_root("char_hair_bun", (base_x + 1.6, 0, 0))
    add_hair_cap("chbn_cap", M["hair"], r_bn, crown_boost=0.015)
    # Coiled bun at back of head + decorative hairpin
    add_sphere("chbn_bun", 0.074, segs=16, rings=12, scale=(1.15, 0.88, 0.92), loc=(0, 0.145, 0.045), mat=M["hair"], parent=r_bn)
    add_cyl("chbn_pin", 0.006, 0.004, 0.18, segs=8, loc=(0, 0.142, 0.055), rot=(0, 1.25, 0), mat=M["metal_gold"], parent=r_bn)
    add_sphere("chbn_pin_h", 0.014, segs=8, rings=6, loc=(0.086, 0.142, 0.082), mat=M["metal_gold"], parent=r_bn)
    roots.append(r_bn)

    # 6. Draped Indonesian Hijab / Jilbab (wraps neatly around face & drapes softly over shoulders!)
    r_hj = make_root("char_hair_hijab", (base_x + 2.0, 0, 0))
    # Outer hijab hood hugging cranium, wrapping cleanly around chin & framing face
    hj_specs = [
        (-0.34, 0.228, 0.168,  0.004),  # generous chest/shoulder shawl drape cleanly over torso
        (-0.24, 0.198, 0.150,  0.004),  # collarbone drape
        (-0.155, 0.118, 0.112, 0.004),  # tucked smoothly under chin/neck
        (-0.085, 0.108, 0.118, 0.016),  # cheek framing (shifted +Y so face peeks cleanly!)
        ( 0.005, 0.122, 0.130, 0.018),  # sides of face
        ( 0.085, 0.126, 0.136, 0.014),  # forehead arch
        ( 0.142, 0.106, 0.122, 0.010),  # crown
        ( 0.178, 0.062, 0.078, 0.008),
        ( 0.190, 0.000, 0.000, 0.006),
    ]
    def hijab_sculpt(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        # Pull the face opening gently back on front mid-face so eyes/nose/mouth are completely clear!
        if -0.12 < z < 0.075 and front > 0.35:
            y += 0.055 * (front ** 1.4)
        # Soft cloth shawl folds on lower drape
        if z < -0.14:
            drop = (-0.14 - z) / 0.22
            fold = 1.0 + 0.06 * drop * math.sin(th * 7.0 + 0.4)
            x *= fold
            y *= fold
            # Longer graceful triangular point in front over chest
            if front > 0.4:
                z -= 0.055 * drop * front
        return (x, y, z)

    loft_rings("chhj_wrap", hj_specs, segs=26, mat=M["cloth"], parent=r_hj, deform_fn=hijab_sculpt)
    roots.append(r_hj)

    # 7. Authentic Indonesian Black Velvet Peci / Songkok over neat short hair
    r_pc = make_root("char_hair_peci", (base_x + 2.4, 0, 0))
    add_hair_cap("chpc_hair", M["hair"], r_pc, crown_boost=0.005)
    # Classic boat-oval velvet Peci (narrower X, longer Y, slight central crease on top)
    pc_specs = [
        (0.068, 0.112, 0.132, 0.004),
        (0.115, 0.108, 0.134, 0.004),
        (0.168, 0.098, 0.132, 0.004),
        (0.182, 0.072, 0.115, 0.004),
        (0.176, 0.000, 0.000, 0.004),  # classic gentle inward crease on peci top!
    ]
    def peci_shape(th, zi, zf, x, y, z):
        # Slightly pinched front & back boat tips like authentic Songkok
        y *= (1.0 + 0.08 * (math.sin(th) ** 2))
        return (x, y, z)
    loft_rings("chpc_songkok", pc_specs, segs=24, mat=M["peci_velvet"], parent=r_pc, deform_fn=peci_shape)
    roots.append(r_pc)

    return roots


# =====================================================================
# 5. SCULPTED ACCESSORIES (Helmet, Cap, Glasses, Apron, Sash, Whistle)
# =====================================================================
def build_accessories(M, base_x=0.0):
    roots = []

    # 1. Ojol Half-Face Motorcycle Helmet with Glossy Shell & Tinted Visor
    r_hlm = make_root("char_acc_helmet", (base_x, 0, 0))
    hlm_specs = [
        (-0.045, 0.128, 0.138,  0.016),
        ( 0.025, 0.138, 0.152,  0.010),
        ( 0.095, 0.136, 0.152,  0.005),
        ( 0.152, 0.112, 0.132,  0.004),
        ( 0.188, 0.064, 0.082,  0.004),
        ( 0.200, 0.000, 0.000,  0.004),
    ]
    def hlm_cut(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        if z < 0.065 and front > 0.3:
            z = max(z, 0.062 * front + z * (1.0 - front))
        return (x, y, z)
    loft_rings("cah_shell", hlm_specs, segs=24, mat=M["helmet"], parent=r_hlm, deform_fn=hlm_cut)
    # Curved tinted front visor
    bm_v = bmesh.new()
    v_cols, v_rows = 12, 4
    vg = []
    for j in range(v_rows + 1):
        vf = j / v_rows
        z = -0.015 + vf * 0.088
        row = []
        for i in range(v_cols + 1):
            uf = i / v_cols
            a = -math.pi * 0.85 + uf * math.pi * 0.70  # front arc around -Y
            x = math.cos(a) * 0.140
            y = math.sin(a) * 0.154 + 0.002
            row.append(bm_v.verts.new((x, y, z)))
        vg.append(row)
    for j in range(v_rows):
        for i in range(v_cols):
            bm_v.faces.new((vg[j][i], vg[j][i + 1], vg[j + 1][i + 1], vg[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm_v, faces=bm_v.faces)
    create_obj("cah_visor", bm_v, mat=M["visor"], smooth=True, parent=r_hlm)
    roots.append(r_hlm)

    # 2. Baseball Cap with Curved Brim
    r_cap = make_root("char_acc_cap", (base_x + 0.45, 0, 0))
    loft_rings("cac_crown", [
        (0.062, 0.118, 0.132, 0.004),
        (0.112, 0.116, 0.130, 0.004),
        (0.154, 0.094, 0.108, 0.004),
        (0.178, 0.048, 0.056, 0.004),
        (0.184, 0.000, 0.000, 0.004),
    ], segs=20, mat=M["cloth"], parent=r_cap)
    add_sphere("cac_btn", 0.012, segs=8, rings=6, loc=(0, 0.004, 0.186), mat=M["cloth_shade"], parent=r_cap)
    # Curved visor brim pointing -Y
    bm_b = bmesh.new()
    b_cols, b_rows = 10, 3
    bg_t, bg_b = [], []
    for j in range(b_rows + 1):
        vf = j / b_rows
        rt, rb = [], []
        for i in range(b_cols + 1):
            uf = (i / b_cols) * 2.0 - 1.0  # -1..1
            x = uf * (0.106 - vf * 0.022)
            y = -0.112 - vf * (0.092 * (1.0 - 0.32 * uf * uf))
            z = 0.072 - vf * 0.016 - (uf * uf) * 0.014
            rt.append(bm_b.verts.new((x, y, z + 0.005)))
            rb.append(bm_b.verts.new((x, y, z - 0.005)))
        bg_t.append(rt)
        bg_b.append(rb)
    for j in range(b_rows):
        for i in range(b_cols):
            bm_b.faces.new((bg_t[j][i], bg_t[j][i + 1], bg_t[j + 1][i + 1], bg_t[j + 1][i]))
            bm_b.faces.new((bg_b[j][i], bg_b[j + 1][i], bg_b[j + 1][i + 1], bg_b[j][i + 1]))
    bmesh.ops.recalc_face_normals(bm_b, faces=bm_b.faces)
    create_obj("cac_brim", bm_b, mat=M["cloth_shade"], smooth=True, parent=r_cap)
    roots.append(r_cap)

    # 3. Stylish Eyeglasses / Sunglasses (origin = head center)
    r_gl = make_root("char_acc_glasses", (base_x + 0.90, 0, 0))
    for sx in (-1, 1):
        add_cyl(f"cag_rim_{sx}", 0.036, 0.036, 0.012, segs=16, loc=(sx * 0.044, -0.124, 0.018), rot=(math.pi * 0.5, 0, 0), mat=M["frame_dark"], parent=r_gl)
        add_cyl(f"cag_lens_{sx}", 0.030, 0.030, 0.014, segs=16, loc=(sx * 0.044, -0.124, 0.018), rot=(math.pi * 0.5, 0, 0), mat=M["glass_lens"], parent=r_gl)
        # Temple arms resting over ears
        add_box(f"cag_arm_{sx}", (0.008, 0.135, 0.008), loc=(sx * 0.092, -0.058, 0.018), rot=(0, 0, sx * -0.12), mat=M["frame_dark"], parent=r_gl)
    add_box("cag_bridge", (0.036, 0.010, 0.008), loc=(0, -0.126, 0.024), mat=M["frame_dark"], parent=r_gl)
    roots.append(r_gl)

    # 4. Warung / Bakso Apron (origin = hip y=0)
    r_ap = make_root("char_acc_apron", (base_x + 1.35, 0, 0))
    add_box("caa_bib", (0.24, 0.022, 0.28), loc=(0, -0.132, 0.26), mat=M["cloth"], parent=r_ap, bevel=0.006)
    add_box("caa_skirt", (0.34, 0.026, 0.34), loc=(0, -0.134, -0.04), mat=M["cloth"], parent=r_ap, bevel=0.008)
    add_box("caa_pkt", (0.18, 0.018, 0.12), loc=(0, -0.148, 0.02), mat=M["cloth_shade"], parent=r_ap, bevel=0.005)
    add_lathe("caa_tie", [(0.174, 0.10), (0.178, 0.115), (0.174, 0.13)], segs=20, loc=(0, 0.002, 0), scale_xy=(1.0, 0.72), mat=M["cloth_shade"], parent=r_ap, cap_bottom=False, cap_top=False)
    roots.append(r_ap)

    # 5. Ceremonial Diagonal Selendang / Sash (origin = hip y=0)
    r_sa = make_root("char_acc_sash", (base_x + 1.80, 0, 0))
    add_hair_lock("cas_band", [
        ((-0.175, -0.112, 0.04), 0.044, 0.014),
        ((-0.075, -0.132, 0.18), 0.048, 0.014),
        (( 0.045, -0.136, 0.33), 0.048, 0.014),
        (( 0.145, -0.095, 0.47), 0.044, 0.014),
        (( 0.145,  0.065, 0.48), 0.044, 0.014),
        (( 0.025,  0.128, 0.32), 0.046, 0.014),
        ((-0.120,  0.120, 0.14), 0.044, 0.014),
        ((-0.175, -0.112, 0.04), 0.044, 0.014),
    ], M["cloth"], r_sa, segs=6)
    roots.append(r_sa)

    # 6. Parking Attendant Whistle
    r_wh = make_root("char_acc_whistle", (base_x + 2.25, 0, 0))
    add_cyl("caw_body", 0.022, 0.022, 0.032, segs=12, rot=(0, math.pi * 0.5, 0), mat=M["metal_gold"], parent=r_wh)
    add_box("caw_mouth", (0.022, 0.048, 0.018), loc=(0, -0.030, 0.008), mat=M["metal_gold"], parent=r_wh, bevel=0.004)
    roots.append(r_wh)

    return roots


# =====================================================================
# 6. HERO FOLKLORE GHOST: POCONG (Authentic Sculpted Shrouded Figure)
# =====================================================================
def build_pocong(M, loc=(0, 0, 0)):
    """Authentic sculpted Indonesian Pocong with cinched kain kafan folds, ropes, topknot & gaunt face!"""
    root = make_root("char_pocong", loc)
    # Full shrouded body from z=0.00 (tied feet) to z=1.96 (tied crown), pinched tightly at 3 rope bindings!
    shroud_specs = [
        (0.00, 0.000, 0.000, 0.00),
        (0.04, 0.115, 0.095, 0.00),  # bottom tucked shroud
        (0.16, 0.148, 0.125, 0.00),
        (0.24, 0.118, 0.102, 0.00),  # ROPE CINCH 1 (ankles)
        (0.36, 0.178, 0.145, 0.00),  # calves
        (0.58, 0.195, 0.158, 0.00),  # knees
        (0.76, 0.152, 0.126, 0.00),  # ROPE CINCH 2 (thighs/waist)
        (0.98, 0.242, 0.188, 0.00),  # draped elbows / torso
        (1.22, 0.260, 0.198, -0.004),# shoulders wrapped tightly
        (1.36, 0.205, 0.162, 0.00),
        (1.44, 0.126, 0.116, 0.00),  # ROPE CINCH 3 (neck)
        (1.56, 0.168, 0.166, 0.00),  # shrouded head
        (1.70, 0.172, 0.170, 0.00),
        (1.83, 0.128, 0.126, 0.00),
        (1.90, 0.056, 0.056, 0.00),  # ROPE CINCH 4 (topknot tie!)
        (1.98, 0.095, 0.085, 0.00),  # flared folded fabric topknot (pocongan)
        (2.14, 0.118, 0.072, 0.00),
        (2.22, 0.000, 0.000, 0.00),
    ]
    def kafan_folds(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        # Natural cloth wrinkles & vertical drapery creases
        wrinkle = 1.0 + 0.055 * math.sin(th * 8.0 + z * 5.0) + 0.025 * math.cos(th * 13.0 - z * 7.0)
        # Flared bunny-ear-like twisted cloth knot on top
        if z > 1.92:
            wrinkle += 0.22 * (math.cos(th) ** 2) * ((z - 1.92) / 0.30)
        # Subtle recessed face opening on front of head (z=1.54..1.74)
        if 1.52 < z < 1.76 and front > 0.55:
            open_z = math.sin(((z - 1.52) / 0.24) * math.pi)
            y += 0.042 * open_z * ((front - 0.55) / 0.45)
        return (x * wrinkle, y * wrinkle, z)

    shroud_obj = loft_rings("poc_shroud", shroud_specs, segs=26, mat=M["kafan"], parent=root, deform_fn=kafan_folds)
    mod = shroud_obj.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 1
    mod.render_levels = 1

    # 4 Authentic twisted cloth binding ropes (tali pocong) cleanly outside the subsurfed shroud
    for ri, (rz, rx, ry) in enumerate([
        (0.24, 0.148, 0.128),
        (0.76, 0.184, 0.156),
        (1.44, 0.156, 0.144),
        (1.90, 0.084, 0.082),
    ]):
        add_lathe(f"poc_rope_{ri}", [(rx * 0.94, rz - 0.026), (rx * 1.07, rz), (rx * 0.94, rz + 0.026)],
                  segs=20, scale_xy=(1.0, ry / rx), mat=M["kafan_rope"], parent=root, cap_bottom=False, cap_top=False)

    # Pale gaunt sculpted face inside recessed hood opening
    add_sphere("poc_face", 0.105, segs=14, rings=12, scale=(0.95, 0.55, 1.15), loc=(0, -0.112, 1.635), mat=M["ghost_face"], parent=root)
    # Sunken dark hollow eyes & ghostly mouth
    for sx in (-1, 1):
        add_sphere(f"poc_eye_{sx}", 0.025, segs=10, rings=8, scale=(1.1, 0.5, 0.9), loc=(sx * 0.038, -0.164, 1.662), mat=M["ghost_eye"], parent=root)
    add_sphere("poc_nose", 0.015, segs=8, rings=6, scale=(0.8, 0.9, 1.3), loc=(0, -0.172, 1.632), mat=M["ghost_face"], parent=root)
    add_sphere("poc_mouth", 0.024, segs=10, rings=6, scale=(1.2, 0.4, 0.6), loc=(0, -0.162, 1.585), mat=M["ghost_eye"], parent=root)
    return root


# =====================================================================
# ASSEMBLE A FULL PREVIEW SHOWCASE IN BLENDER FOR VISUAL QA!
# =====================================================================
def build_preview_character(name, loc, M, torso_type, hair_type, skirt=False, acc_type=None):
    """Instantiates an assembled preview dummy in Blender so `look` can inspect exact fit & proportions!"""
    root = make_root(name, loc)
    # Build fresh copies at assembled anatomical coordinates
    # Hips at z=0.90, head at z=1.58, shoulders at (+-0.215, -0.005, 1.365)
    hip_z = 0.90
    if skirt:
        s = build_skirt_sarong(M, (0, 0, hip_z)); s.parent = root
    else:
        p = build_pelvis_pants(M, (0, 0, hip_z)); p.parent = root
        for sx in (-1, 1):
            t = build_limbs(M, 0)  # don't duplicate everything; we'll link meshes directly below!
            break
    return root


def main():
    ensure_scene("Akamsi_Characters")
    M = make_char_mats()

    # Build all canonical modular character parts at origin (or spaced out cleanly; exporter uses root-local coords!)
    all_parts = []
    all_parts.append(("char_head",            build_head(M, (0, 0, 0)), True))
    for r in build_face_parts(M, 0.5):
        all_parts.append((r.name, r, True))

    all_parts.append(("char_torso_casual",    build_torso_casual(M, (2.0, 0, 0)), True))
    all_parts.append(("char_torso_jacket",    build_torso_jacket(M, (2.8, 0, 0)), True))
    all_parts.append(("char_torso_kebaya",    build_torso_kebaya(M, (3.6, 0, 0)), True))
    all_parts.append(("char_pelvis_pants",    build_pelvis_pants(M, (4.4, 0, 0)), True))
    all_parts.append(("char_skirt_sarong",    build_skirt_sarong(M, (5.2, 0, 0)), True))
    all_parts.append(("char_dress_kunti",     build_dress_kunti(M, (6.0, 0, 0)), True))

    for r in build_limbs(M, 7.0):
        all_parts.append((r.name, r, True))

    for r in build_hairstyles(M, 10.0):
        all_parts.append((r.name, r, True))

    for r in build_accessories(M, 13.5):
        all_parts.append((r.name, r, True))

    # Pocong uses baked fixed kafan/rope/face colors (tint_neutral=False)
    all_parts.append(("char_pocong",          build_pocong(M, (17.0, 0, 0)), False))

    # Export every character part to assets/models/characters/<name>.akmesh
    for idx, (name, root_obj, is_tint) in enumerate(all_parts):
        out_path = os.path.join(CHAR_DIR, f"{name}.akmesh")
        # Gentle soft AO on character parts so faces & clothing look sculpturally shaded without harsh dark smudges
        export_hierarchy_to_akmesh(
            root_obj, out_path,
            bake_ao=True, ao_samples=12, ao_dist=0.35, ao_strength=0.22 if is_tint else 0.34,
            ground_ao=0.0, tint_neutral=is_tint, seed=300 + idx
        )

    # Create a clean 4-character assembled showcase row in front (y=-3.0) so we can visually inspect with `look`!
    showcase_root = make_root("Showcase_Lineup", (0, -3.5, 0))
    part_dict = {name: obj for name, obj, _ in all_parts}

    def clone_part(part_name, parent, loc, rot=(0, 0, 0), override_mat=None):
        src_root = part_dict[part_name]
        holder = bpy.data.objects.new(f"sh_{part_name}", None)
        bpy.context.scene.collection.objects.link(holder)
        holder.parent = parent
        holder.location = loc
        holder.rotation_euler = rot
        for ch in src_root.children:
            dup = ch.copy()
            dup.data = ch.data.copy()
            bpy.context.scene.collection.objects.link(dup)
            dup.parent = holder
            if override_mat is not None and not (dup.data.materials and dup.data.materials[0].get("ak_fixed_color", False)):
                dup.data.materials.clear()
                dup.data.materials.append(override_mat)
        return holder

    mat_skin_id = make_mat("SH_Skin", (0.82, 0.62, 0.46), 0.58)
    mat_batik = make_mat("SH_Batik", (0.68, 0.24, 0.16), 0.72)
    mat_jeans = make_mat("SH_Jeans", (0.18, 0.26, 0.42), 0.80)
    mat_ojol = make_mat("SH_Ojol", (0.12, 0.62, 0.30), 0.45)
    mat_hijab = make_mat("SH_Hijab", (0.20, 0.54, 0.48), 0.76)
    mat_kebaya = make_mat("SH_Kebaya", (0.86, 0.48, 0.20), 0.72)
    mat_shoe = make_mat("SH_Shoe", (0.16, 0.16, 0.18), 0.65)
    mat_hair = make_mat("SH_Hair", (0.10, 0.08, 0.07), 0.55)
    mat_white = make_mat("SH_White", (0.94, 0.94, 0.90), 0.78)

    def assemble_char(cname, x, torso_p, hair_p, shirt_m, pants_m, hair_m, acc_m=None, skirt=False, acc_p=None):
        ch = make_root(cname, (x, 0, 0))
        ch.parent = showcase_root
        hip_z = 0.90
        if skirt:
            clone_part("char_skirt_sarong", ch, (0, 0, hip_z), override_mat=pants_m)
        else:
            clone_part("char_pelvis_pants", ch, (0, 0, hip_z), override_mat=pants_m)
            for sx in (-1, 1):
                clone_part("char_thigh", ch, (sx * 0.102, 0, hip_z), override_mat=pants_m)
                clone_part("char_shin", ch, (sx * 0.102, 0, hip_z - 0.42), override_mat=pants_m)
        for sx in (-1, 1):
            clone_part("char_shoe", ch, (sx * 0.102, 0, 0.095), override_mat=mat_shoe)
        clone_part(torso_p, ch, (0, 0, hip_z), override_mat=shirt_m)
        for sx in (-1, 1):
            sh_loc = (sx * 0.196, -0.004, hip_z + 0.432)
            clone_part("char_upper_arm_long", ch, sh_loc, rot=(0, sx * -0.08, 0), override_mat=shirt_m)
            clone_part("char_forearm", ch, (sx * 0.218, -0.004, hip_z + 0.165), rot=(0.10, sx * -0.05, 0), override_mat=mat_skin_id)
            clone_part("char_hand_l" if sx < 0 else "char_hand_r", ch, (sx * 0.230, -0.028, hip_z - 0.072), override_mat=mat_skin_id)
        head_z = hip_z + 0.675
        clone_part("char_head", ch, (0, 0, head_z), override_mat=mat_skin_id)
        for sx in (-1, 1):
            clone_part("char_eye", ch, (sx * 0.042, -0.101, head_z + 0.012), override_mat=mat_white)
            clone_part("char_pupil", ch, (sx * 0.041, -0.111, head_z + 0.011))
            clone_part("char_brow", ch, (sx * 0.044, -0.112, head_z + 0.046), override_mat=hair_m)
        clone_part("char_mouth", ch, (0, -0.107, head_z - 0.050))
        clone_part(hair_p, ch, (0, 0, head_z), override_mat=hair_m)
        if acc_p:
            clone_part(acc_p, ch, (0, 0, head_z), override_mat=acc_m or hair_m)

    # 1. Pak RT (Peci + Jacket + Glasses)
    assemble_char("Show_PakRT", -2.2, "char_torso_jacket", "char_hair_peci", mat_batik, mat_jeans, mat_hair, acc_p="char_acc_glasses")
    # 2. Bu RT / Sari (Hijab + Kebaya + Sarong)
    assemble_char("Show_Ibu",   -0.8, "char_torso_kebaya", "char_hair_hijab", mat_kebaya, mat_batik, mat_hijab, skirt=True)
    # 3. Youth / Ojol (Spiky + Jacket + Helmet)
    assemble_char("Show_Ojol",   0.6, "char_torso_jacket", "char_hair_spiky", mat_ojol, mat_jeans, mat_hair, acc_m=mat_ojol, acc_p="char_acc_helmet")
    # 4. Youth Casual (Short hair + T-shirt + Cap)
    assemble_char("Show_Youth",  2.0, "char_torso_casual", "char_hair_short", mat_white, mat_jeans, mat_hair)
    # 5. Pocong!
    clone_part("char_pocong", showcase_root, (3.4, 0, 0))

    blend_path = os.path.join(BLEND_DIR, "akamsi_characters.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
