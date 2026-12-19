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
from build_characters import loft_rings, add_hair_lock


def make_manasik_char_mats():
    def mat_tint(name, preview_srgb, rough=0.72, tint_mul=1.0):
        m = make_mat(name, preview_srgb, roughness=rough, jitter=0.0)
        m["ak_fixed_color"] = False
        m["ak_tint_mul"] = float(tint_mul)
        return m

    def mat_fixed(name, srgb, rough=0.55, metallic=0.0, em=0.0):
        m = make_mat(name, srgb, roughness=rough, metallic=metallic, emissive=em, jitter=0.0)
        m["ak_fixed_color"] = True
        return m

    return {
        "cloth":       mat_tint("MC_Cloth",      (0.95, 0.94, 0.91), rough=0.82),
        "cloth_fold":  mat_tint("MC_ClothFold",  (0.86, 0.85, 0.82), rough=0.86, tint_mul=0.90),
        "skin":        mat_tint("MC_Skin",       (0.82, 0.62, 0.46), rough=0.58),
        "hair":        mat_tint("MC_Hair",       (0.14, 0.12, 0.10), rough=0.60),
        "ihram_belt":  mat_fixed("MC_IhramBelt", (0.14, 0.48, 0.30), rough=0.65),
        "belt_buckle": mat_fixed("MC_Buckle",    (0.82, 0.82, 0.84), rough=0.25, metallic=0.8),
        "sandal_sole": mat_fixed("MC_SandalSole",(0.18, 0.17, 0.16), rough=0.82),
        "sandal_strap":mat_fixed("MC_SandalStr", (0.28, 0.25, 0.22), rough=0.72),
        "ppih_navy":   mat_fixed("MC_PpihNavy",  (0.14, 0.24, 0.40), rough=0.72),
        "ppih_refl":   mat_fixed("MC_PpihRefl",  (0.92, 0.88, 0.26), rough=0.28, em=0.18),
        "ppih_silver": mat_fixed("MC_PpihSilv",  (0.84, 0.88, 0.92), rough=0.22, metallic=0.6),
        "id_red":      mat_fixed("MC_IdRed",     (0.86, 0.16, 0.16), rough=0.50),
        "id_white":    mat_fixed("MC_IdWhite",   (0.96, 0.96, 0.94), rough=0.50),
        "umb_white":   mat_fixed("MC_UmbWhite",  (0.95, 0.95, 0.93), rough=0.45),
        "umb_steel":   mat_fixed("MC_UmbSteel",  (0.68, 0.72, 0.76), rough=0.25, metallic=0.85),
        "umb_handle":  mat_fixed("MC_UmbHandle", (0.14, 0.14, 0.16), rough=0.65),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


# =====================================================================
# 1. MEN'S IHRAM RIDA (COVERED BOTH SHOULDERS) — origin = hip
# =====================================================================
def build_ihram_torso_covered(M, loc=(0, 0, 0)):
    root = make_root("char_ihram_torso_covered", loc)
    # Soft draped seamless terry-cloth wrap covering torso & both shoulders with diagonal fold!
    specs = [
        (0.01, 0.178, 0.122, 0.004),
        (0.10, 0.172, 0.118, 0.002),
        (0.20, 0.178, 0.124, -0.002),
        (0.32, 0.194, 0.132, -0.005),
        (0.42, 0.212, 0.126, -0.004),
        (0.49, 0.184, 0.106,  0.002),
        (0.535, 0.095, 0.088, 0.006),
    ]
    def rida_folds(th, zi, zf, x, y, z):
        # Soft organic diagonal cloth folds wrapping up toward left (+X) shoulder
        diag = math.sin(th * 5.0 + z * 16.0) * 0.025 + math.cos(th * 9.0 - z * 10.0) * 0.012
        return (x * (1.0 + diag), y * (1.0 + diag), z)

    loft_rings("ihc_wrap", specs, segs=24, mat=M["cloth"], parent=root, deform_fn=rida_folds)
    # Thick layered diagonal over-shoulder cloth fold draped from right hip (-X) over left shoulder (+X)
    add_hair_lock("ihc_drape", [
        ((-0.175, -0.115, 0.06), 0.056, 0.024),
        ((-0.055, -0.138, 0.22), 0.068, 0.026),
        (( 0.075, -0.132, 0.38), 0.072, 0.026),
        (( 0.145, -0.045, 0.495), 0.068, 0.026),
        (( 0.135,  0.085, 0.465), 0.066, 0.026),
        (( 0.020,  0.134, 0.28), 0.064, 0.024),
        ((-0.125,  0.124, 0.10), 0.056, 0.022),
        ((-0.175, -0.115, 0.06), 0.052, 0.020),
    ], M["cloth_fold"], root, segs=8)
    # Soft opposite-shoulder cloth shawl fold covering right shoulder (-X) too
    add_hair_lock("ihc_sh_r", [
        ((-0.155, -0.095, 0.34), 0.052, 0.022),
        ((-0.158, -0.015, 0.475), 0.058, 0.024),
        ((-0.145,  0.092, 0.38), 0.052, 0.022),
    ], M["cloth_fold"], root, segs=7)
    return root


# =====================================================================
# 2. MEN'S IHRAM RIDA (IDHTIBA — BARE RIGHT SHOULDER -X!) — origin = hip
# Split into two meshes so skin is tinted with a.Skin and cloth stays crisp white!
# - char_ihram_bare_torso (bare anatomical upper chest & right shoulder, tinted Skin)
# - char_ihram_rida_idhtiba (draped white Rida passing under right arm -X over left shoulder +X!)
# =====================================================================
def build_ihram_bare_torso(M, loc=(0, 0, 0)):
    root = make_root("char_ihram_bare_torso", loc)
    specs = [
        (0.02, 0.156, 0.106, 0.004),
        (0.14, 0.148, 0.100, 0.000),
        (0.26, 0.166, 0.112, -0.005),
        (0.37, 0.184, 0.116, -0.006),
        (0.44, 0.190, 0.104, -0.002),
        (0.49, 0.140, 0.084,  0.004),
        (0.54, 0.074, 0.070,  0.006),
    ]
    loft_rings("ihb_skin", specs, segs=22, mat=M["skin"], parent=root)
    return root


def build_ihram_rida_idhtiba(M, loc=(0, 0, 0)):
    """Seamless white Rida passing under bare right armpit (-X) and draped generously over left shoulder (+X)!"""
    root = make_root("char_ihram_rida_idhtiba", loc)
    # Lower diagonal cloth wrap hugging waist/ribs up to left armpit & sweeping steeply down under right armpit (-X)
    bm = bmesh.new()
    segs = 26
    rings_n = 10
    grid = []
    for j in range(rings_n):
        v = j / (rings_n - 1)  # 0 bottom waist .. 1 diagonal upper cloth edge
        row = []
        for i in range(segs):
            th = i / segs * math.tau  # cos(th) < 0 is RIGHT (-X), cos(th) > 0 is LEFT (+X)
            cx = math.cos(th)
            sy = math.sin(th)
            # Upper rim rises high over LEFT shoulder (+X, z=0.49) and dips low under RIGHT armpit (-X, z=0.28)!
            z_top = 0.375 + 0.125 * cx
            z = 0.02 + v * (z_top - 0.02)
            # Anatomical chest/waist radius + cloth thickness
            rx = (0.170 + 0.032 * (z / 0.48))
            ry = (0.116 + 0.018 * math.sin(min(1.0, z / 0.46) * math.pi))
            # Soft diagonal terry-cloth ripples
            ripple = 1.0 + 0.028 * math.sin(th * 6.0 + z * 18.0)
            row.append(bm.verts.new((cx * rx * ripple, sy * ry * ripple - 0.003, z)))
        grid.append(row)
    for j in range(rings_n - 1):
        for i in range(segs):
            i2 = (i + 1) % segs
            bm.faces.new((grid[j][i], grid[j][i2], grid[j + 1][i2], grid[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("ihi_body", bm, mat=M["cloth"], smooth=True, parent=root)

    # Thick signature diagonal Rida sash-fold sweeping from under right armpit (-X) cleanly over left shoulder (+X)!
    add_hair_lock("ihi_sash", [
        ((-0.186, -0.020, 0.275), 0.056, 0.026),
        ((-0.070, -0.135, 0.320), 0.078, 0.028),
        (( 0.085, -0.132, 0.415), 0.086, 0.030),
        (( 0.168, -0.035, 0.495), 0.088, 0.030),
        (( 0.162,  0.080, 0.465), 0.084, 0.028),
        (( 0.035,  0.135, 0.365), 0.078, 0.026),
        ((-0.120,  0.115, 0.290), 0.062, 0.024),
        ((-0.186, -0.020, 0.275), 0.056, 0.024),
    ], M["cloth_fold"], root, segs=8)
    # Extra cloth cape fold covering top of left shoulder (+X) smoothly
    add_sphere("ihi_lsh_cap", 0.082, segs=12, rings=10, scale=(1.05, 1.15, 0.72), loc=(0.182, 0.0, 0.445), mat=M["cloth"], parent=root)
    return root


# =====================================================================
# 3. MEN'S IHRAM IZAR (Seamless Lower Wrap + Green Hajj Waist Belt!)
# =====================================================================
def build_ihram_izar(M, loc=(0, 0, 0)):
    root = make_root("char_ihram_izar", loc)
    specs = [
        (-0.74, 0.196, 0.142, 0.004),  # mid-shin / above ankle (authentic Izar length!)
        (-0.52, 0.188, 0.136, 0.004),
        (-0.30, 0.184, 0.132, 0.004),
        (-0.12, 0.178, 0.126, 0.004),
        ( 0.00, 0.170, 0.118, 0.003),
        ( 0.05, 0.162, 0.112, 0.002),
    ]
    def izar_fold(th, zi, zf, x, y, z):
        drop = max(0.0, (0.04 - z) / 0.78)
        pleat = 1.0 + 0.038 * drop * math.sin(th * 7.0 + 0.8)
        # Front vertical folded overlap
        if abs(th + math.pi * 0.42) < 0.24:
            pleat += 0.045 * (1.0 - abs(th + math.pi * 0.42) / 0.24)
        return (x * pleat, y * pleat, z)
    loft_rings("izi_wrap", specs, segs=24, mat=M["cloth"], parent=root, deform_fn=izar_fold)

    # Authentic Green Hajj Ihram Waist Belt with Pocket Pouch & Silver Buckle!
    add_lathe("izi_belt", [(0.175, -0.004), (0.182, 0.002), (0.182, 0.044), (0.175, 0.050)], segs=22,
              loc=(0, 0.003, 0), scale_xy=(1.0, 0.70), mat=M["ihram_belt"], parent=root, cap_bottom=False, cap_top=False)
    add_box("izi_buckle", (0.062, 0.026, 0.048), loc=(0, -0.128, 0.022), mat=M["belt_buckle"], parent=root, bevel=0.006)
    add_box("izi_pouch",  (0.115, 0.036, 0.088), loc=(-0.105, -0.116, 0.012), rot=(0, 0, -0.45), mat=M["ihram_belt"], parent=root, bevel=0.010)
    return root


# =====================================================================
# 4. OPEN-TOE IHRAM SANDAL (Bare heel & ankle visible!) — origin = ankle
# =====================================================================
def build_sandal(M, loc=(0, 0, 0)):
    root = make_root("char_sandal", loc)
    # Flat dark rubber sandal sole
    add_box("snd_sole", (0.104, 0.256, 0.022), loc=(0, -0.052, -0.084), mat=M["sandal_sole"], parent=root, bevel=0.010)
    # Bare foot contour resting on sandal (tinted a.Skin via tintable material!)
    bm = bmesh.new()
    sec = [
        ( 0.064, 0.034, -0.072, -0.010),  # bare heel
        ( 0.020, 0.042, -0.072,  0.002),  # ankle base
        (-0.045, 0.044, -0.072, -0.022),  # instep
        (-0.125, 0.046, -0.072, -0.042),  # forefoot
        (-0.172, 0.036, -0.070, -0.052),  # toes
    ]
    segs_s = 10
    s_rings = []
    for y, hw, zb, zt in sec:
        zc, hz = (zb + zt) * 0.5, (zt - zb) * 0.5
        s_rings.append([bm.verts.new((math.cos(s / segs_s * math.tau) * hw, y, max(zb, zc + math.sin(s / segs_s * math.tau) * hz))) for s in range(segs_s)])
    for i in range(len(s_rings) - 1):
        for s in range(segs_s):
            s2 = (s + 1) % segs_s
            bm.faces.new((s_rings[i][s], s_rings[i][s2], s_rings[i + 1][s2], s_rings[i + 1][s]))
    bm.faces.new(list(reversed(s_rings[0])))
    bm.faces.new(s_rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("snd_foot", bm, mat=M["skin"], smooth=True, parent=root)
    # Open forefoot sandal straps (NO closed heel!)
    add_box("snd_str1", (0.106, 0.036, 0.044), loc=(0, -0.095, -0.052), mat=M["sandal_strap"], parent=root, bevel=0.008)
    add_box("snd_str2", (0.104, 0.030, 0.048), loc=(0, -0.040, -0.044), mat=M["sandal_strap"], parent=root, bevel=0.008)
    return root


# =====================================================================
# 5. MUSLIMAH MODEST GAMIS / ABAYA & LONG KHIMAR HIJAB
# =====================================================================
def build_abaya_pilgrim(M, loc=(0, 0, 0)):
    """Full-length modest flowing Muslimah Gamis/Abaya (hip origin, spans -0.82..+0.54)."""
    root = make_root("char_abaya_pilgrim", loc)
    specs = [
        (-0.82, 0.275, 0.215, 0.006),  # flowing ankle hem
        (-0.56, 0.242, 0.184, 0.006),
        (-0.28, 0.212, 0.156, 0.005),
        (-0.04, 0.188, 0.134, 0.004),
        ( 0.16, 0.172, 0.122, 0.002),  # gentle modest waist (not tight!)
        ( 0.34, 0.186, 0.128, -0.006),
        ( 0.44, 0.194, 0.108, -0.002),
        ( 0.495, 0.142, 0.088, 0.004),
        ( 0.54, 0.074, 0.070,  0.006),
    ]
    def abaya_pleat(th, zi, zf, x, y, z):
        drop = max(0.0, (0.20 - z) / 1.02)
        fold = 1.0 + 0.065 * drop * math.sin(th * 9.0 + 0.3) + 0.025 * drop * math.cos(th * 15.0)
        return (x * fold, y * fold, z)
    loft_rings("ab_dress", specs, segs=26, mat=M["cloth"], parent=root, deform_fn=abaya_pleat)
    return root


def build_hijab_khimar(M, loc=(0, 0, 0)):
    """Soft graceful Indonesian Muslimah Khimar/Bergo draping over shoulders & chest (head origin)."""
    root = make_root("char_hijab_khimar", loc)
    specs = [
        (-0.46, 0.258, 0.196,  0.004),  # flowing chest & upper-back khimar hem
        (-0.34, 0.236, 0.174,  0.004),
        (-0.22, 0.196, 0.148,  0.004),
        (-0.145, 0.118, 0.114, 0.006),  # neatly framing chin
        (-0.075, 0.112, 0.120, 0.018),
        ( 0.010, 0.124, 0.132, 0.018),
        ( 0.088, 0.128, 0.138, 0.014),
        ( 0.145, 0.108, 0.124, 0.010),
        ( 0.182, 0.062, 0.078, 0.008),
        ( 0.194, 0.000, 0.000, 0.006),
    ]
    def khimar_sculpt(th, zi, zf, x, y, z):
        front = max(0.0, -math.sin(th))
        if -0.12 < z < 0.075 and front > 0.35:
            y += 0.056 * (front ** 1.4)  # clear face opening
        if z < -0.14:
            drop = (-0.14 - z) / 0.34
            fold = 1.0 + 0.065 * drop * math.sin(th * 8.0 + 0.5)
            x *= fold; y *= fold
            if front > 0.35:
                z -= 0.065 * drop * front  # graceful triangular front drape
        return (x, y, z)
    loft_rings("kh_wrap", specs, segs=26, mat=M["cloth"], parent=root, deform_fn=khimar_sculpt)
    return root


# =====================================================================
# 6. PETUGAS PPIH INDONESIA FIELD VEST (origin = hip)
# =====================================================================
def build_vest_ppih(M, loc=(0, 0, 0)):
    root = make_root("char_vest_ppih", loc)
    # Sleeveless navy service vest worn cleanly over uniform shirt
    specs = [
        (0.00, 0.186, 0.128, 0.004),
        (0.14, 0.176, 0.122, 0.000),
        (0.28, 0.194, 0.130, -0.005),
        (0.40, 0.206, 0.132, -0.006),
        (0.47, 0.176, 0.110,  0.000),
        (0.52, 0.128, 0.094,  0.004),
    ]
    loft_rings("vp_body", specs, segs=22, mat=M["ppih_navy"], parent=root)
    # High-visibility reflective safety bands around waist & shoulders (front + back!)
    add_lathe("vp_ref1", [(0.185, 0.075), (0.190, 0.080), (0.190, 0.115), (0.185, 0.120)], segs=22,
              loc=(0, 0.002, 0), scale_xy=(1.0, 0.69), mat=M["ppih_refl"], parent=root, cap_bottom=False, cap_top=False)
    add_lathe("vp_ref2", [(0.194, 0.220), (0.199, 0.225), (0.199, 0.252), (0.194, 0.257)], segs=22,
              loc=(0, -0.002, 0), scale_xy=(1.0, 0.68), mat=M["ppih_silver"], parent=root, cap_bottom=False, cap_top=False)
    # Vertical reflective shoulder strips + front pockets
    for sx in (-1, 1):
        add_box(f"vp_sh_{sx}", (0.042, 0.215, 0.025), loc=(sx * 0.125, 0.0, 0.495), mat=M["ppih_refl"], parent=root)
        add_box(f"vp_pkt_{sx}", (0.088, 0.025, 0.105), loc=(sx * 0.095, -0.130, 0.175), mat=M["ppih_navy"], parent=root, bevel=0.006)
    # Merah-Putih Indonesian flag chest patch + hanging official PPIH ID card!
    add_box("vp_fl_r", (0.068, 0.018, 0.022), loc=(-0.092, -0.134, 0.365), mat=M["id_red"], parent=root)
    add_box("vp_fl_w", (0.068, 0.018, 0.022), loc=(-0.092, -0.134, 0.343), mat=M["id_white"], parent=root)
    add_box("vp_id",   (0.064, 0.016, 0.088), loc=( 0.078, -0.136, 0.315), mat=M["id_white"], parent=root, bevel=0.004)
    add_box("vp_id_t", (0.064, 0.020, 0.020), loc=( 0.078, -0.138, 0.350), mat=M["ihram_belt"], parent=root)
    return root


# =====================================================================
# 7. NEAT BEARD (for Ustaz Hasan & elder pilgrims) & 8. HAJJ SUN UMBRELLA
# =====================================================================
def build_beard(M, loc=(0, 0, 0)):
    root = make_root("char_beard", loc)
    # Trimmed sculpted jaw beard hugging char_head jawline (-Y front, z=-0.145..-0.055)
    add_hair_lock("bd_jaw", [
        ((-0.086, -0.028, -0.052), 0.014, 0.016),
        ((-0.064, -0.088, -0.102), 0.018, 0.020),
        (( 0.000, -0.102, -0.138), 0.026, 0.026),
        (( 0.064, -0.088, -0.102), 0.018, 0.020),
        (( 0.086, -0.028, -0.052), 0.014, 0.016),
    ], M["hair"], root, segs=8)
    add_hair_lock("bd_stache", [
        ((-0.032, -0.106, -0.044), 0.007, 0.007),
        (( 0.000, -0.118, -0.038), 0.009, 0.008),
        (( 0.032, -0.106, -0.044), 0.007, 0.007),
    ], M["hair"], root, segs=6)
    return root


def build_umbrella(M, loc=(0, 0, 0)):
    """White heat-reflective Hajj sun umbrella (origin at handle grip, extends upward along +Z in Blender / +Y in Akamsi)."""
    root = make_root("char_umbrella", loc)
    add_cyl("um_grip", 0.018, 0.016, 0.14, segs=10, loc=(0, 0, 0.0), mat=M["umb_handle"], parent=root)
    add_cyl("um_shaft", 0.010, 0.008, 0.96, segs=8, loc=(0, 0, 0.50), mat=M["umb_steel"], parent=root)
    # 8-ribbed domed white UV canopy at z = 0.78..0.98
    bm = bmesh.new()
    segs = 8
    rings = [
        (0.56, 0.74), (0.48, 0.84), (0.30, 0.92), (0.12, 0.96), (0.0, 0.98)
    ]
    v_rings = []
    for r, z in rings:
        if r <= 1e-4:
            v_rings.append([bm.verts.new((0, 0, z))])
        else:
            v_rings.append([bm.verts.new((math.cos(s / segs * math.tau) * r, math.sin(s / segs * math.tau) * r, z)) for s in range(segs)])
    # Top and underside shell (slightly offset so two-sided!)
    for i in range(len(v_rings) - 1):
        r0, r1 = v_rings[i], v_rings[i + 1]
        if len(r1) == 1:
            for s in range(segs):
                bm.faces.new((r0[s], r0[(s + 1) % segs], r1[0]))
        else:
            for s in range(segs):
                s2 = (s + 1) % segs
                bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("um_canopy", bm, mat=M["umb_white"], smooth=True, parent=root)
    add_cyl("um_tip", 0.010, 0.005, 0.09, segs=8, loc=(0, 0, 1.01), mat=M["umb_steel"], parent=root)
    return root


def main():
    ensure_scene("Akamsi_Manasik_Characters")
    M = make_manasik_char_mats()

    parts = [
        ("char_ihram_torso_covered", build_ihram_torso_covered(M, (0.0, 0, 0)), True),
        ("char_ihram_bare_torso",    build_ihram_bare_torso(M,    (0.8, 0, 0)), True),
        ("char_ihram_rida_idhtiba",  build_ihram_rida_idhtiba(M,  (1.6, 0, 0)), True),
        ("char_ihram_izar",          build_ihram_izar(M,          (2.4, 0, 0)), True),
        ("char_sandal",              build_sandal(M,              (3.2, 0, 0)), True),
        ("char_abaya_pilgrim",       build_abaya_pilgrim(M,       (4.0, 0, 0)), True),
        ("char_hijab_khimar",        build_hijab_khimar(M,        (4.8, 0, 0)), True),
        ("char_vest_ppih",           build_vest_ppih(M,           (5.6, 0, 0)), False),
        ("char_beard",               build_beard(M,               (6.4, 0, 0)), True),
        ("char_umbrella",            build_umbrella(M,            (7.2, 0, 0)), False),
    ]

    for idx, (name, root_obj, is_tint) in enumerate(parts):
        out_path = os.path.join(CHAR_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root_obj, out_path,
            bake_ao=True, ao_samples=12, ao_dist=0.35, ao_strength=0.22,
            ground_ao=0.0, tint_neutral=is_tint, seed=600 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_manasik_characters.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
