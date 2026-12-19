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
from build_characters import make_root, loft_rings, add_hair_lock, add_hair_cap


def make_six_char_mats():
    def mat_tint(name, preview_srgb, rough=0.65, em=0.0, tint_mul=1.0):
        m = make_mat(name, preview_srgb, roughness=rough, emissive=em, jitter=0.0)
        m["ak_fixed_color"] = False
        m["ak_tint_mul"] = float(tint_mul)
        return m

    def mat_fixed(name, srgb, rough=0.55, em=0.0, metallic=0.0, jitter=0.02):
        m = make_mat(name, srgb, roughness=rough, emissive=em, metallic=metallic, jitter=jitter)
        m["ak_fixed_color"] = True
        return m

    return {
        # Tintable materials
        "cloth":          mat_tint("S6_Cloth",       (0.86, 0.24, 0.20), rough=0.76),
        "cloth_shade":    mat_tint("S6_ClothShade",  (0.68, 0.18, 0.15), rough=0.80, tint_mul=0.78),
        "hair":           mat_tint("S6_Hair",        (0.14, 0.11, 0.09), rough=0.52),

        # Fixed materials: Buto Ijo (Javanese emerald folklore giant)
        "buto_skin":      mat_fixed("S6_ButoSkin",      (0.16, 0.48, 0.24), rough=0.58, jitter=0.03),
        "buto_skin_dark": mat_fixed("S6_ButoSkinDark",  (0.11, 0.34, 0.17), rough=0.64, jitter=0.02),
        "buto_mane":      mat_fixed("S6_ButoMane",      (0.08, 0.13, 0.10), rough=0.62, jitter=0.02),
        "buto_dodot":     mat_fixed("S6_ButoDodot",     (0.56, 0.12, 0.10), rough=0.75, jitter=0.03),
        "buto_batik":     mat_fixed("S6_ButoBatik",     (0.32, 0.16, 0.08), rough=0.78, jitter=0.03),
        "buto_tusk":      mat_fixed("S6_ButoTusk",      (0.95, 0.92, 0.80), rough=0.28, jitter=0.01),
        "buto_eye":       mat_fixed("S6_ButoEye",       (1.00, 0.78, 0.18), rough=0.12, em=0.65, jitter=0.0),
        "buto_pupil":     mat_fixed("S6_ButoPupil",     (0.10, 0.04, 0.03), rough=0.10, jitter=0.0),
        "buto_ruby":      mat_fixed("S6_ButoRuby",      (0.92, 0.14, 0.16), rough=0.14, em=0.35, jitter=0.0),
        "gold":           mat_fixed("S6_Gold",          (0.92, 0.74, 0.24), rough=0.22, metallic=0.85, jitter=0.01),
        "gold_dark":      mat_fixed("S6_GoldDark",      (0.68, 0.50, 0.16), rough=0.32, metallic=0.75, jitter=0.01),

        # Fixed materials: Lelembut Hutan (mystical forest spirit)
        "spirit_cloak":   mat_fixed("S6_SpiritCloak",   (0.14, 0.44, 0.36), rough=0.74, jitter=0.04),
        "spirit_mist":    mat_fixed("S6_SpiritMist",    (0.32, 0.76, 0.62), rough=0.45, em=0.25, jitter=0.03),
        "spirit_core":    mat_fixed("S6_SpiritCore",    (0.45, 0.98, 0.78), rough=0.20, em=0.90, jitter=0.0),
        "spirit_mask":    mat_fixed("S6_SpiritMask",    (0.76, 0.72, 0.58), rough=0.48, jitter=0.02),
        "spirit_eye":     mat_fixed("S6_SpiritEye",     (1.00, 0.84, 0.28), rough=0.10, em=1.35, jitter=0.0),
        "spirit_leaf":    mat_fixed("S6_SpiritLeaf",    (0.24, 0.68, 0.32), rough=0.52, jitter=0.03),

        # Fixed materials: Blangkon (Javanese sogan batik)
        "blangkon_base":  mat_fixed("S6_BlangkonBase",  (0.34, 0.20, 0.11), rough=0.80, jitter=0.03),
        "blangkon_trim":  mat_fixed("S6_BlangkonTrim",  (0.76, 0.58, 0.30), rough=0.74, jitter=0.02),
        "blangkon_dark":  mat_fixed("S6_BlangkonDark",  (0.18, 0.11, 0.07), rough=0.84, jitter=0.02),

        # Fixed materials: Keris Pusaka & Sunglasses
        "teak":           mat_fixed("S6_Teak",          (0.42, 0.24, 0.12), rough=0.42, jitter=0.02),
        "teak_dark":      mat_fixed("S6_TeakDark",      (0.26, 0.14, 0.08), rough=0.48, jitter=0.02),
        "shades_frame":   mat_fixed("S6_ShadesFrame",   (0.10, 0.10, 0.12), rough=0.28, metallic=0.45, jitter=0.0),
        "shades_lens":    mat_fixed("S6_ShadesLens",    (0.06, 0.08, 0.12), rough=0.05, metallic=0.30, jitter=0.0),
    }


# =====================================================================
# 1. BUTO IJO (Iconic Javanese Folklore Giant Guardian — Child-Safe!)
# =====================================================================
def build_buto_ijo(M, loc=(0, 0, 0)):
    """
    Sculpted emerald-green Javanese folklore giant (~2.45m tall in local space, facing -Y).
    Features broad muscular torso, ornate red/gold Javanese dodot waistcloth, golden jamang
    crown with temple sumping wings, curved upward ivory tusks, wild dark mane, and golden armlets!
    """
    root = make_root("char_buto_ijo", loc)

    # ---- Sturdy Muscular Legs & Feet (planted wide, z = 0.00..0.98) ----
    for sx in (-1, 1):
        # Broad bare foot
        add_box(f"bi_foot_{sx}", (0.24, 0.38, 0.11), loc=(sx * 0.26, -0.06, 0.055),
                rot=(0, 0, sx * -0.14), mat=M["buto_skin_dark"], parent=root, bevel=0.045, bevel_segs=2)
        # Golden ankle bangle (gelang kaki)
        add_lathe(f"bi_ank_{sx}", [(0.118, 0.12), (0.132, 0.15), (0.132, 0.20), (0.118, 0.22)],
                  segs=16, loc=(sx * 0.25, 0.0, 0.0), mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
        # Muscular calf & knee -> thigh
        leg_specs = [
            (0.11, 0.105, 0.110, 0.00),
            (0.28, 0.130, 0.138, 0.015),  # strong calf
            (0.46, 0.126, 0.132, 0.005),  # knee
            (0.68, 0.162, 0.168, -0.005), # thick thigh
            (0.95, 0.175, 0.172, 0.00),
        ]
        leg = loft_rings(f"bi_leg_{sx}", leg_specs, segs=16, mat=M["buto_skin"], parent=root)
        leg.location = (sx * 0.24, 0.0, 0.0)

    # ---- Ornate Javanese Dodot / Kain Batik Waistcloth (z = 0.56..1.16) ----
    dodot_specs = [
        (0.54, 0.45, 0.34, 0.01),
        (0.70, 0.43, 0.32, 0.01),
        (0.88, 0.41, 0.30, 0.00),
        (1.04, 0.39, 0.28, 0.00),
        (1.16, 0.37, 0.26, 0.00),
    ]
    def dodot_pleats(th, zi, zf, x, y, z):
        pleat = 1.0 + 0.045 * math.sin(th * 10.0)
        return (x * pleat, y * pleat, z)
    loft_rings("bi_dodot", dodot_specs, segs=24, mat=M["buto_dodot"], parent=root, deform_fn=dodot_pleats)

    # Lower batik border & central hanging front sash (kain sampur)
    add_lathe("bi_dodot_hem", [(0.455, 0.52), (0.468, 0.56), (0.462, 0.65), (0.445, 0.66)],
              segs=24, scale_xy=(1.0, 0.76), mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
    add_box("bi_sash_front", (0.24, 0.06, 0.58), loc=(0, -0.32, 0.74), rot=(0.08, 0, 0),
            mat=M["buto_batik"], parent=root, bevel=0.02)
    add_box("bi_sash_trim", (0.26, 0.065, 0.08), loc=(0, -0.34, 0.48), rot=(0.08, 0, 0),
            mat=M["gold"], parent=root, bevel=0.015)

    # Ornate golden waist belt (pending) with central ruby clasp
    add_lathe("bi_belt", [(0.395, 1.04), (0.422, 1.07), (0.422, 1.18), (0.395, 1.20)],
              segs=24, scale_xy=(1.0, 0.74), mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
    add_sphere("bi_buckle", 0.095, segs=12, rings=8, scale=(1.25, 0.48, 0.95),
               loc=(0, -0.315, 1.12), mat=M["gold"], parent=root)
    add_sphere("bi_buckle_gem", 0.048, segs=10, rings=8, scale=(1.1, 0.5, 1.1),
               loc=(0, -0.352, 1.12), mat=M["buto_ruby"], parent=root)

    # ---- Massive Muscular Barrel Torso & Shoulders (z = 1.12..1.96) ----
    torso_specs = [
        (1.12, 0.36, 0.25, 0.00),
        (1.28, 0.39, 0.28, -0.01),  # strong belly
        (1.48, 0.45, 0.31, -0.02),  # lower chest
        (1.68, 0.51, 0.33, -0.02),  # broad heroic barrel chest
        (1.82, 0.52, 0.28, -0.01),  # powerful shoulders
        (1.92, 0.32, 0.21,  0.01),  # thick trapezius
        (2.02, 0.17, 0.16,  0.01),  # thick neck
    ]
    def torso_muscle(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        if 1.50 < z < 1.80 and front > 0.25:
            # Pectoral shelves
            pec = math.sin(((z - 1.50) / 0.30) * math.pi)
            mid_dip = 1.0 - 0.35 * math.exp(-((x / 0.08) ** 2))
            y -= 0.045 * pec * mid_dip * (front ** 1.4)
        if 1.20 < z < 1.48 and front > 0.35:
            # Round mighty belly
            bel = math.sin(((z - 1.20) / 0.28) * math.pi)
            y -= 0.040 * bel * (front ** 1.4)
        return (x, y, z)
    loft_rings("bi_torso", torso_specs, segs=24, mat=M["buto_skin"], parent=root, deform_fn=torso_muscle)

    # Ornate Javanese golden pectoral collar (kalung sungsang)
    add_lathe("bi_collar_1", [(0.24, 1.84), (0.31, 1.88), (0.29, 1.94), (0.21, 1.93)],
              segs=20, loc=(0, -0.02, 0), scale_xy=(1.15, 0.92), mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
    for k in range(7):
        ang = -math.pi * 0.82 + (k / 6.0) * math.pi * 0.64
        gx = math.cos(ang) * 0.30
        gy = math.sin(ang) * 0.26 - 0.02
        add_sphere(f"bi_pend_{k}", 0.036, segs=8, rings=6, scale=(0.9, 0.6, 1.45),
                   loc=(gx, gy, 1.81), mat=M["gold_dark"], parent=root)

    # ---- Massive Sculpted Continuous Muscular Arms, Golden Armlets & Clenched Fists ----
    for sx in (-1, 1):
        # Continuous organic sculpted arm from deltoid -> bicep -> elbow -> forearm -> wrist!
        add_hair_lock(f"bi_arm_{sx}", [
            ((sx * 0.48,  0.00, 1.78), 0.175, 0.165),  # broad deltoid shoulder
            ((sx * 0.58, -0.01, 1.56), 0.145, 0.140),  # muscular bicep
            ((sx * 0.62, -0.02, 1.34), 0.128, 0.125),  # elbow joint (seamless!)
            ((sx * 0.63, -0.10, 1.13), 0.122, 0.118),  # thick forearm angled forward
            ((sx * 0.61, -0.18, 0.96), 0.095, 0.095),  # wrist
        ], M["buto_skin"], root, segs=14)
        # Golden bicep armlet (kelat bahu) wrapped snugly around bicep
        add_cyl(f"bi_armlet_{sx}", 0.156, 0.150, 0.088, segs=16,
                loc=(sx * 0.58, -0.01, 1.56), rot=(0.04, sx * -0.18, 0), mat=M["gold"], parent=root)
        add_sphere(f"bi_armgem_{sx}", 0.044, segs=8, rings=6,
                   loc=(sx * 0.72, -0.02, 1.57), mat=M["buto_ruby"], parent=root)
        # Golden wrist cuff (gelang) wrapped snugly around wrist
        add_cyl(f"bi_cuff_{sx}", 0.108, 0.106, 0.078, segs=14,
                loc=(sx * 0.62, -0.16, 1.00), rot=(0.42, sx * 0.08, 0), mat=M["gold"], parent=root)
        # Powerful clenched giant fist seamlessly joined at wrist
        add_sphere(f"bi_fist_{sx}", 0.132, segs=12, rings=10, scale=(0.95, 1.08, 1.02),
                   loc=(sx * 0.60, -0.21, 0.90), mat=M["buto_skin_dark"], parent=root)

    # ---- Expressive Folklore Head, Ivory Tusks, Wild Mane & Golden Jamang Crown ----
    head_z = 2.18
    head_specs = [
        (head_z - 0.19, 0.00, 0.00, -0.03),
        (head_z - 0.16, 0.14, 0.15, -0.03),  # broad heavy jaw
        (head_z - 0.07, 0.18, 0.18, -0.02),  # full cheeks
        (head_z + 0.04, 0.19, 0.19, -0.01),  # strong brow
        (head_z + 0.15, 0.17, 0.18,  0.01),  # cranium
        (head_z + 0.23, 0.11, 0.12,  0.01),
        (head_z + 0.26, 0.00, 0.00,  0.01),
    ]
    loft_rings("bi_head", head_specs, segs=20, mat=M["buto_skin"], parent=root)

    # Broad sculpted folklore nose & furrowed expressive brow
    add_sphere("bi_nose", 0.062, segs=12, rings=8, scale=(1.25, 0.85, 0.82),
               loc=(0, -0.195, head_z - 0.02), mat=M["buto_skin_dark"], parent=root)
    for sx in (-1, 1):
        # Expressive golden-amber glowing eyes
        add_sphere(f"bi_eye_{sx}", 0.042, segs=12, rings=8, scale=(1.1, 0.55, 0.92),
                   loc=(sx * 0.078, -0.172, head_z + 0.045), mat=M["buto_eye"], parent=root)
        add_sphere(f"bi_pup_{sx}", 0.020, segs=10, rings=6, scale=(1.0, 0.45, 1.05),
                   loc=(sx * 0.078, -0.192, head_z + 0.044), mat=M["buto_pupil"], parent=root)
        # Furrowed fierce-but-stylized eyebrow
        add_box(f"bi_brow_{sx}", (0.105, 0.045, 0.032),
                loc=(sx * 0.082, -0.182, head_z + 0.092), rot=(0, sx * 0.24, sx * -0.16),
                mat=M["buto_mane"], parent=root, bevel=0.012)
        # Pointed folklore ears with golden sumping wing ornaments!
        add_sphere(f"bi_ear_{sx}", 0.046, segs=10, rings=8, scale=(0.55, 0.85, 1.35),
                   loc=(sx * 0.195, 0.01, head_z + 0.01), mat=M["buto_skin_dark"], parent=root)
        add_hair_lock(f"bi_sumping_{sx}", [
            ((sx * 0.20, 0.02, head_z + 0.02), 0.022, 0.016),
            ((sx * 0.27, 0.07, head_z + 0.13), 0.030, 0.014),
            ((sx * 0.30, 0.12, head_z + 0.24), 0.018, 0.010),
            ((sx * 0.29, 0.14, head_z + 0.29), 0.000, 0.000),
        ], M["gold"], root, segs=6)

    # Expressive wide mouth + iconic twin chunky outward-curving ivory tusks (taring)!
    add_box("bi_mouth", (0.18, 0.045, 0.046), loc=(0, -0.175, head_z - 0.098),
            mat=M["buto_pupil"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_hair_lock(f"bi_tusk_{sx}", [
            ((sx * 0.075, -0.178, head_z - 0.106), 0.024, 0.022),
            ((sx * 0.118, -0.214, head_z - 0.082), 0.019, 0.018),
            ((sx * 0.142, -0.226, head_z - 0.046), 0.010, 0.010),
            ((sx * 0.148, -0.224, head_z - 0.026), 0.000, 0.000),
        ], M["buto_tusk"], root, segs=8)

    # Ornate Javanese golden Jamang crown headband with ruby center
    add_lathe("bi_jamang", [(0.195, head_z + 0.10), (0.218, head_z + 0.14), (0.212, head_z + 0.22), (0.175, head_z + 0.24)],
              segs=20, loc=(0, -0.005, 0), scale_xy=(1.0, 1.05), mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
    # Central crown crest spire + ruby
    add_hair_lock("bi_crown_crest", [
        ((0, -0.205, head_z + 0.12), 0.068, 0.024),
        ((0, -0.215, head_z + 0.23), 0.052, 0.020),
        ((0, -0.205, head_z + 0.34), 0.022, 0.014),
        ((0, -0.195, head_z + 0.40), 0.000, 0.000),
    ], M["gold"], root, segs=8)
    add_sphere("bi_crown_gem", 0.040, segs=10, rings=8, scale=(1.0, 0.5, 1.25),
               loc=(0, -0.226, head_z + 0.20), mat=M["buto_ruby"], parent=root)

    # Wild flowing dark mane sweeping down behind head & upper back
    for mi in range(9):
        frac = (mi - 4) / 4.0  # -1..1
        ang = frac * 1.35
        mx = math.sin(ang) * 0.19
        my = math.cos(ang) * 0.18 + 0.03
        add_hair_lock(f"bi_mane_{mi}", [
            ((mx * 0.85, my * 0.85, head_z + 0.20), 0.062, 0.042),
            ((mx * 1.25, my * 1.28, head_z + 0.02), 0.068, 0.045),
            ((mx * 1.48, my * 1.55, head_z - 0.24), 0.058, 0.036),
            ((mx * 1.35, my * 1.68, head_z - 0.52), 0.032, 0.022),
            ((mx * 1.25, my * 1.65, head_z - 0.66), 0.000, 0.000),
        ], M["buto_mane"], root, segs=6)

    return root


# =====================================================================
# 2. LELEMBUT HUTAN (Mystical Ethereal Nusantara Forest Spirit)
# =====================================================================
def build_lelembut(M, loc=(0, 0, 0)):
    """
    Ethereal floating Nusantara forest spirit (~2.0m tall, hovering cleanly above z=0.22, facing -Y).
    Flowing fluted emerald veil cloak, swirling mist trails, carved antique forest mask with
    warm glowing golden eyes, glowing jade spirit core, and floating leaf-crown halo!
    """
    root = make_root("char_lelembut", loc)

    # ---- Swirling Hooded Spectral Cloak (z = 0.22..1.90) ----
    cloak_specs = [
        (0.22, 0.42, 0.36, 0.08),   # floating tattered wispy lower rim
        (0.48, 0.34, 0.28, 0.04),
        (0.80, 0.27, 0.22, 0.01),   # slender ethereal waist
        (1.12, 0.32, 0.24, 0.00),   # draped shoulders
        (1.36, 0.28, 0.23, 0.00),
        (1.48, 0.19, 0.19, 0.00),   # cowl neck
        (1.64, 0.24, 0.25, 0.01),   # deep mysterious hood
        (1.78, 0.20, 0.22, 0.02),
        (1.88, 0.11, 0.13, 0.05),   # pointed draped hood tip curving back
        (1.94, 0.00, 0.00, 0.10),
    ]
    def spirit_drape(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        # Flowing organic spectral flutes & gentle spiral twist toward bottom
        twist = (1.0 - zf) * 0.55
        fold = 1.0 + 0.12 * (1.0 - zf) * math.sin(th * 6.0 + twist * 4.0) + 0.05 * math.cos(th * 11.0)
        # Tattered uneven mist hem at bottom ring
        tz = z + (0.09 * math.sin(th * 7.0) if zi == 0 else 0.0)
        # Open deep hood face recess (z = 1.50..1.76, front)
        ty = y * fold
        if 1.48 < z < 1.78 and front > 0.52:
            op = math.sin(((z - 1.48) / 0.30) * math.pi)
            ty += 0.085 * op * ((front - 0.52) / 0.48)
        return (x * fold, ty, tz)

    cloak = loft_rings("lel_cloak", cloak_specs, segs=26, mat=M["spirit_cloak"], parent=root,
                       deform_fn=spirit_drape, cap_bottom=False)
    mod = cloak.modifiers.new("Subsurf", "SUBSURF")
    mod.levels = 1
    mod.render_levels = 1

    # Glowing faceted jade spirit crystal brooch & golden collar medallion at chest
    add_cyl("lel_collar_ring", 0.21, 0.23, 0.04, segs=18, loc=(0, -0.01, 1.38), mat=M["gold"], parent=root)
    add_sphere("lel_core_frame", 0.095, segs=6, rings=4, scale=(0.95, 0.45, 1.45),
               loc=(0, -0.21, 1.18), mat=M["gold"], parent=root)
    add_sphere("lel_core", 0.072, segs=6, rings=4, scale=(0.88, 0.55, 1.38),
               loc=(0, -0.23, 1.18), mat=M["spirit_core"], parent=root)

    # Flowing spectral draped sleeves reaching gracefully forward
    for sx in (-1, 1):
        add_hair_lock(f"lel_sleeve_{sx}", [
            ((sx * 0.24, -0.02, 1.32), 0.10, 0.09),
            ((sx * 0.34, -0.14, 1.08), 0.11, 0.08),
            ((sx * 0.32, -0.26, 0.88), 0.07, 0.05),
            ((sx * 0.28, -0.32, 0.72), 0.00, 0.00),
        ], M["spirit_cloak"], root, segs=8)
        # Glowing misty spectral hand-wisps
        add_sphere(f"lel_wisp_{sx}", 0.045, segs=10, rings=8, scale=(0.85, 1.2, 0.9),
                   loc=(sx * 0.30, -0.28, 0.94), mat=M["spirit_mist"], parent=root)

    # Two spiraling misty aura ribbons orbiting the lower cloak
    for ri in range(2):
        pts = []
        base_ang = ri * math.pi
        for k in range(11):
            t = k / 10.0
            a = base_ang + t * math.pi * 1.45
            rad = 0.46 - t * 0.11
            pz = 0.32 + t * 0.82
            w = 0.042 * math.sin(t * math.pi) + 0.005
            pts.append(((math.cos(a) * rad, math.sin(a) * rad, pz), w, w * 0.45))
        add_hair_lock(f"lel_ribbon_{ri}", pts, M["spirit_mist"], root, segs=6)

    # ---- Carved Mystical Nusantara Mask inside the Hood (z = 1.62) ----
    add_sphere("lel_mask", 0.115, segs=16, rings=12, scale=(0.94, 0.56, 1.24),
               loc=(0, -0.135, 1.63), mat=M["spirit_mask"], parent=root)
    # Golden carved forehead crest on mask
    add_box("lel_mask_crest", (0.042, 0.022, 0.088), loc=(0, -0.194, 1.71),
            mat=M["gold"], parent=root, bevel=0.008)
    # Warm glowing golden crescent spirit eyes
    for sx in (-1, 1):
        add_sphere(f"lel_eye_{sx}", 0.028, segs=10, rings=8, scale=(1.35, 0.45, 0.72),
                   loc=(sx * 0.044, -0.194, 1.648), rot=(0, 0, sx * 0.22),
                   mat=M["spirit_eye"], parent=root)
    # Subtle serene carved smile line
    add_box("lel_smile", (0.052, 0.015, 0.012), loc=(0, -0.194, 1.565),
            mat=M["gold_dark"], parent=root, bevel=0.004)

    # ---- Floating Forest-Leaf & Firefly Halo hovering above the hood (z = 1.98) ----
    halo_z = 1.98
    add_lathe("lel_halo_ring", [(0.22, halo_z - 0.012), (0.245, halo_z), (0.22, halo_z + 0.012), (0.20, halo_z)],
              segs=20, mat=M["gold"], parent=root, cap_bottom=False, cap_top=False)
    for li in range(8):
        a = li / 8.0 * math.tau
        lx = math.cos(a) * 0.23
        ly = math.sin(a) * 0.23
        add_hair_lock(f"lel_leaf_{li}", [
            ((lx, ly, halo_z), 0.028, 0.008),
            ((lx * 1.28, ly * 1.28, halo_z + 0.075), 0.036, 0.008),
            ((lx * 1.45, ly * 1.45, halo_z + 0.14), 0.000, 0.000),
        ], M["spirit_leaf"], root, segs=6)
        if li % 2 == 0:
            add_sphere(f"lel_orb_{li}", 0.024, segs=8, rings=6,
                       loc=(math.cos(a + 0.4) * 0.32, math.sin(a + 0.4) * 0.32, halo_z + 0.06),
                       mat=M["spirit_eye"], parent=root)

    return root


# =====================================================================
# 3. JAVANESE BLANGKON (HairStyle.Blangkon — origin = head center)
# =====================================================================
def build_hair_blangkon(M, loc=(0, 0, 0)):
    """Authentic pleated Javanese Sogan Batik Blangkon with rear mondolan knot & neat base hair."""
    root = make_root("char_hair_blangkon", loc)

    # Subtle peeking hairline at nape/sideburns (tinted by character's hair color)
    add_hair_cap("blk_hair", M["hair"], root, crown_boost=0.002)

    # Main fitted batik headcloth crown (z = 0.060..0.180, snug above brow & ears)
    blk_specs = [
        (0.056, 0.124, 0.142, 0.005),
        (0.088, 0.128, 0.146, 0.005),
        (0.125, 0.122, 0.140, 0.005),
        (0.158, 0.100, 0.118, 0.005),
        (0.178, 0.056, 0.068, 0.005),
        (0.184, 0.000, 0.000, 0.005),
    ]
    def blangkon_shape(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        # Subtle upward arch right above the center forehead (authentic Javanese V-pleat)
        if zi <= 1 and front > 0.65:
            z += 0.012 * ((front - 0.65) / 0.35)
        # Gentle cloth pleat texture around lower headband
        pleat = 1.0 + 0.018 * math.sin(th * 12.0) * (1.0 - zf)
        return (x * pleat, y * pleat, z)
    loft_rings("blk_dome", blk_specs, segs=24, mat=M["blangkon_base"], parent=root, deform_fn=blangkon_shape)

    # Twin crossed diagonal pleated front bands (wiron) in golden-cream sogan batik!
    for sx in (-1, 1):
        add_hair_lock(f"blk_wiron_{sx}", [
            ((0.0, -0.142, 0.072), 0.022, 0.012),
            ((sx * 0.068, -0.124, 0.095), 0.026, 0.014),
            ((sx * 0.126, -0.048, 0.082), 0.024, 0.014),
            ((sx * 0.124,  0.045, 0.072), 0.022, 0.013),
            ((sx * 0.055,  0.132, 0.064), 0.020, 0.012),
        ], M["blangkon_trim"], root, segs=8)
        # Upper contrast dark batik accent fold
        add_hair_lock(f"blk_fold_{sx}", [
            ((0.0, -0.140, 0.104), 0.015, 0.010),
            ((sx * 0.072, -0.118, 0.122), 0.018, 0.011),
            ((sx * 0.122, -0.025, 0.106), 0.016, 0.010),
        ], M["blangkon_dark"], root, segs=6)

    # Iconic rounded Javanese rear Mondolan knot!
    add_sphere("blk_mondolan", 0.056, segs=14, rings=10, scale=(1.08, 0.92, 0.98),
               loc=(0, 0.160, 0.056), mat=M["blangkon_base"], parent=root)
    add_cyl("blk_mondo_ring", 0.048, 0.048, 0.022, segs=14,
            loc=(0, 0.146, 0.056), rot=(math.pi * 0.5, 0, 0),
            mat=M["blangkon_trim"], parent=root)
    # Twin small crisp rear cloth tabs (cetik)
    for sx in (-1, 1):
        add_hair_lock(f"blk_tab_{sx}", [
            ((sx * 0.022, 0.155, 0.045), 0.016, 0.008),
            ((sx * 0.052, 0.165, -0.008), 0.018, 0.007),
            ((sx * 0.058, 0.162, -0.036), 0.000, 0.000),
        ], M["blangkon_trim"], root, segs=6)

    return root


# =====================================================================
# 4. PENDEKAR SILAT HEADBAND (char_acc_ikat_kepala — origin = head center)
# =====================================================================
def build_acc_ikat_kepala(M, loc=(0, 0, 0)):
    """Indonesian Pendekar Silat cloth headband wrapping brow with knot & twin dynamic rear tails!"""
    root = make_root("char_acc_ikat_kepala", loc)

    # Snug cloth headband wrapping cleanly around forehead & hair cap (z = 0.058..0.108)
    band_specs = [
        (0.058, 0.126, 0.144, 0.004),
        (0.076, 0.132, 0.150, 0.004),
        (0.094, 0.131, 0.149, 0.004),
        (0.110, 0.124, 0.142, 0.004),
    ]
    def band_wrinkle(th, zi, zf, x, y, z):
        w = 1.0 + 0.022 * math.sin(th * 9.0 + zf * 2.5)
        return (x * w, y * w, z)
    loft_rings("ik_band", band_specs, segs=24, mat=M["cloth"], parent=root,
               deform_fn=band_wrinkle, cap_bottom=False, cap_top=False)

    # Folded accent crease along top/bottom rim
    add_lathe("ik_crease", [(0.131, 0.074), (0.135, 0.082), (0.131, 0.090)],
              segs=24, loc=(0, 0.004, 0), scale_xy=(1.0, 1.14),
              mat=M["cloth_shade"], parent=root, cap_bottom=False, cap_top=False)

    # Rear tie knot at back of head
    add_sphere("ik_knot", 0.032, segs=12, rings=8, scale=(1.15, 0.85, 0.95),
               loc=(0, 0.156, 0.082), mat=M["cloth_shade"], parent=root)

    # Two sweeping flowing cloth tails trailing dynamically behind the Pendekar!
    add_hair_lock("ik_tail_l", [
        ((-0.012, 0.158, 0.078), 0.024, 0.008),
        ((-0.058, 0.215, 0.015), 0.028, 0.007),
        ((-0.095, 0.265, -0.078), 0.026, 0.006),
        ((-0.118, 0.295, -0.172), 0.016, 0.005),
        ((-0.125, 0.305, -0.215), 0.000, 0.000),
    ], M["cloth"], root, segs=6)
    add_hair_lock("ik_tail_r", [
        ((0.014, 0.158, 0.076), 0.024, 0.008),
        ((0.052, 0.208, 0.002), 0.026, 0.007),
        ((0.072, 0.242, -0.095), 0.024, 0.006),
        ((0.082, 0.258, -0.165), 0.014, 0.005),
        ((0.086, 0.262, -0.198), 0.000, 0.000),
    ], M["cloth_shade"], root, segs=6)

    return root


# =====================================================================
# 5. STREET BANDANA + COOL SHADES (char_acc_bandana — origin = head center)
# =====================================================================
def build_acc_bandana(M, loc=(0, 0, 0)):
    """Street-gang skull bandana (tinted by Accent) paired with sleek dark sunglasses!"""
    root = make_root("char_acc_bandana", loc)

    # Fitted street skull bandana covering upper head & brow
    bnd_specs = [
        (0.056, 0.126, 0.144, 0.005),
        (0.092, 0.130, 0.148, 0.005),
        (0.136, 0.118, 0.135, 0.005),
        (0.168, 0.086, 0.100, 0.005),
        (0.184, 0.036, 0.044, 0.005),
        (0.188, 0.000, 0.000, 0.005),
    ]
    loft_rings("bn_cap", bnd_specs, segs=22, mat=M["cloth"], parent=root)
    # Rear bandana knot & short street tails
    add_sphere("bn_knot", 0.030, segs=10, rings=8, loc=(0, 0.154, 0.072), mat=M["cloth_shade"], parent=root)
    for sx in (-1, 1):
        add_hair_lock(f"bn_tail_{sx}", [
            ((sx * 0.014, 0.154, 0.068), 0.020, 0.008),
            ((sx * 0.048, 0.192, 0.010), 0.022, 0.007),
            ((sx * 0.062, 0.205, -0.055), 0.000, 0.000),
        ], M["cloth_shade"], root, segs=6)

    # Cool dark wraparound street sunglasses (fixed dark frame & glossy black lenses!)
    for sx in (-1, 1):
        add_box(f"bn_rim_{sx}", (0.072, 0.014, 0.044),
                loc=(sx * 0.044, -0.126, 0.016), rot=(0, 0, sx * -0.10),
                mat=M["shades_frame"], parent=root, bevel=0.006)
        add_box(f"bn_lens_{sx}", (0.060, 0.016, 0.034),
                loc=(sx * 0.044, -0.128, 0.016), rot=(0, 0, sx * -0.10),
                mat=M["shades_lens"], parent=root, bevel=0.004)
        add_box(f"bn_arm_{sx}", (0.009, 0.135, 0.012),
                loc=(sx * 0.095, -0.058, 0.018), rot=(0, 0, sx * -0.12),
                mat=M["shades_frame"], parent=root)
    add_box("bn_bridge", (0.040, 0.012, 0.011), loc=(0, -0.129, 0.026), mat=M["shades_frame"], parent=root)

    return root


# =====================================================================
# 6. KERIS PUSAKA AT WAIST (char_acc_keris — origin = hip/torsoRoot 0,0,0)
# =====================================================================
def build_acc_keris(M, loc=(0, 0, 0)):
    """
    Traditional Javanese Keris Pusaka in carved teak & golden pendok warangka sheath,
    tucked diagonally across the lower back (y = +0.145) — visible cleanly behind the player!
    """
    root = make_root("char_acc_keris", loc)

    # Create a tilted local holder angled 40 deg diagonally across lower back
    k_holder = make_root("keris_tilt", (0.0, 0.145, 0.06))
    k_holder.parent = root
    k_holder.rotation_euler = (0.08, -0.68, 0.0)  # hilt rises up toward +X (left-back), tip down toward -X

    # Lower tapered golden-brass Pendok sheath casing (z = -0.26..+0.08)
    sheath_specs = [
        (-0.27, 0.000, 0.000, 0),
        (-0.25, 0.016, 0.010, 0),
        (-0.14, 0.024, 0.013, 0),
        ( 0.00, 0.030, 0.015, 0),
        ( 0.08, 0.036, 0.017, 0),
    ]
    loft_rings("kr_pendok", sheath_specs, segs=12, mat=M["gold"], parent=k_holder)

    # Carved wooden front opening stripe on sheath
    add_box("kr_gandar_inlay", (0.022, 0.036, 0.28), loc=(0, 0, -0.09),
            mat=M["teak"], parent=k_holder, bevel=0.005)

    # Iconic boat-shaped Javanese Warangka Gayaman / Ladrang crosspiece (z = 0.08..0.15)
    add_hair_lock("kr_warangka", [
        ((-0.095, 0.0, 0.135), 0.016, 0.015),
        ((-0.048, 0.0, 0.102), 0.032, 0.022),
        (( 0.000, 0.0, 0.096), 0.036, 0.024),
        (( 0.056, 0.0, 0.112), 0.028, 0.020),
        (( 0.105, 0.0, 0.148), 0.014, 0.012),
        (( 0.118, 0.0, 0.162), 0.000, 0.000),
    ], M["teak"], k_holder, segs=8)

    # Golden jeweled Mendak collar ring between sheath & hilt
    add_cyl("kr_mendak", 0.024, 0.018, 0.024, segs=12, loc=(0, 0, 0.135), mat=M["gold"], parent=k_holder)

    # Sculpted curved Javanese Ukiran wooden hilt (z = 0.145..0.275)
    add_hair_lock("kr_hilt", [
        ((0.000, 0.000, 0.145), 0.018, 0.016),
        ((0.006, 0.010, 0.195), 0.024, 0.020),
        ((0.024, 0.022, 0.245), 0.026, 0.022),
        ((0.042, 0.028, 0.278), 0.018, 0.016),
        ((0.048, 0.030, 0.290), 0.000, 0.000),
    ], M["teak_dark"], k_holder, segs=8)

    # Small golden waist-sash strap securing the Keris cleanly to the belt
    add_lathe("kr_waist_strap", [(0.172, 0.00), (0.180, 0.02), (0.180, 0.06), (0.172, 0.08)],
              segs=20, loc=(0, 0.004, 0), scale_xy=(1.0, 0.72),
              mat=M["gold_dark"], parent=root, cap_bottom=False, cap_top=False)

    return root


def main():
    ensure_scene("Akamsi_SixGames_Characters")
    M = make_six_char_mats()

    parts = [
        ("char_buto_ijo",        build_buto_ijo(M,        (0.0, 0.0, 0.0)), False),
        ("char_lelembut",        build_lelembut(M,        (2.6, 0.0, 0.0)), False),
        ("char_hair_blangkon",   build_hair_blangkon(M,   (4.4, 0.0, 1.55)), True),
        ("char_acc_ikat_kepala", build_acc_ikat_kepala(M, (5.2, 0.0, 1.55)), True),
        ("char_acc_bandana",     build_acc_bandana(M,     (6.0, 0.0, 1.55)), True),
        ("char_acc_keris",       build_acc_keris(M,       (6.9, 0.0, 1.00)), True),
    ]

    for idx, (name, root_obj, is_tint) in enumerate(parts):
        out_path = os.path.join(CHAR_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root_obj, out_path,
            bake_ao=True, ao_samples=12, ao_dist=0.45,
            ao_strength=0.22 if is_tint else 0.34,
            ground_ao=0.0 if is_tint else 0.18,
            tint_neutral=is_tint, seed=820 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_six_games_characters.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
