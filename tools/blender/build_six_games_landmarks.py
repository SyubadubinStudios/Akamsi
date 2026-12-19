import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from akamsi_blender_lib import (
    PREFAB_DIR, BLEND_DIR, ensure_scene, make_mat, create_obj,
    add_box, add_cyl, add_sphere, add_lathe, add_tiled_gable_roof,
    export_hierarchy_to_akmesh,
)


def make_landmark_mats():
    return {
        "andesite":      make_mat("SG_Andesite",      (0.36, 0.35, 0.34), roughness=0.90, jitter=0.055),
        "andesite_dk":   make_mat("SG_AndesiteDk",    (0.24, 0.23, 0.23), roughness=0.92, jitter=0.05),
        "andesite_lt":   make_mat("SG_AndesiteLt",    (0.48, 0.46, 0.43), roughness=0.88, jitter=0.05),
        "moss":          make_mat("SG_Moss",          (0.24, 0.44, 0.20), roughness=0.88, jitter=0.06),
        "limestone":     make_mat("SG_Limestone",     (0.68, 0.65, 0.59), roughness=0.90, jitter=0.055),
        "limestone_dk":  make_mat("SG_LimestoneDk",   (0.44, 0.42, 0.38), roughness=0.92, jitter=0.055),
        "cave_void":     make_mat("SG_CaveVoid",      (0.06, 0.06, 0.08), roughness=0.98, jitter=0.01),
        "marble":        make_mat("SG_Marble",        (0.94, 0.92, 0.87), roughness=0.30, jitter=0.015),
        "marble_warm":   make_mat("SG_MarbleWarm",    (0.86, 0.82, 0.74), roughness=0.38, jitter=0.02),
        "gold":          make_mat("SG_Gold",          (0.88, 0.69, 0.24), roughness=0.24, metallic=0.85, jitter=0.015),
        "gold_glow":     make_mat("SG_GoldGlow",      (1.00, 0.82, 0.34), roughness=0.20, emissive=1.15, jitter=0.0),
        "turquoise":     make_mat("SG_Turquoise",     (0.14, 0.54, 0.62), roughness=0.42, jitter=0.02),
        "turquoise_dk":  make_mat("SG_TurquoiseDk",   (0.09, 0.36, 0.44), roughness=0.46, jitter=0.02),
        "wind_crystal":  make_mat("SG_WindCrystal",   (0.42, 0.86, 1.00), roughness=0.10, emissive=1.85, jitter=0.0),
        "teak":          make_mat("SG_Teak",          (0.42, 0.26, 0.14), roughness=0.72, jitter=0.04),
        "teak_lt":       make_mat("SG_TeakLt",        (0.60, 0.41, 0.23), roughness=0.72, jitter=0.04),
        "bamboo":        make_mat("SG_Bamboo",        (0.66, 0.66, 0.32), roughness=0.58, jitter=0.045),
        "bamboo_woven":  make_mat("SG_BambooWoven",   (0.74, 0.62, 0.38), roughness=0.78, jitter=0.05),
        "thatch":        make_mat("SG_Thatch",        (0.46, 0.36, 0.20), roughness=0.92, jitter=0.06),
        "thatch_dk":     make_mat("SG_ThatchDk",      (0.30, 0.24, 0.16), roughness=0.94, jitter=0.055),
        "shingle":       make_mat("SG_Shingle",       (0.48, 0.25, 0.16), roughness=0.72, jitter=0.04),
        "steel":         make_mat("SG_Steel",         (0.68, 0.72, 0.76), roughness=0.26, metallic=0.80, jitter=0.015),
        "steel_dk":      make_mat("SG_SteelDk",       (0.24, 0.27, 0.32), roughness=0.38, metallic=0.65, jitter=0.02),
        "halte_blue":    make_mat("SG_HalteBlue",     (0.14, 0.44, 0.76), roughness=0.38, jitter=0.015),
        "yellow":        make_mat("SG_Yellow",        (0.96, 0.78, 0.16), roughness=0.40, jitter=0.015),
        "red":           make_mat("SG_Red",           (0.84, 0.16, 0.16), roughness=0.42, jitter=0.015),
        "white":         make_mat("SG_White",         (0.95, 0.95, 0.92), roughness=0.55, jitter=0.01),
        "black":         make_mat("SG_Black",         (0.10, 0.10, 0.12), roughness=0.65, jitter=0.015),
        "concrete":      make_mat("SG_Concrete",      (0.66, 0.65, 0.62), roughness=0.84, jitter=0.03),
        "rope":          make_mat("SG_Rope",          (0.68, 0.56, 0.34), roughness=0.90, jitter=0.03),
        "leaf":          make_mat("SG_Leaf",          (0.22, 0.48, 0.18), roughness=0.72, jitter=0.05),
        "lamp_warm":     make_mat("SG_LampWarm",      (1.00, 0.86, 0.50), roughness=0.18, emissive=1.95, jitter=0.0),
        "lamp_red":      make_mat("SG_LampRed",       (1.00, 0.22, 0.16), roughness=0.18, emissive=1.80, jitter=0.0),
        "lamp_green":    make_mat("SG_LampGreen",     (0.22, 0.96, 0.42), roughness=0.18, emissive=1.80, jitter=0.0),
        "flame":         make_mat("SG_Flame",         (1.00, 0.54, 0.12), roughness=0.20, emissive=2.40, jitter=0.0),
        "sail_cream":    make_mat("SG_SailCream",     (0.96, 0.93, 0.84), roughness=0.72, jitter=0.02),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def add_rock_crag(name, radius, scale, loc, seed, mat, parent, subdiv=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    for v in bm.verts:
        p = v.co
        n = (
            math.sin(p.x * 2.1 + seed) * math.cos(p.y * 2.3 - seed * 1.3)
            + 0.6 * math.sin(p.z * 2.9 + p.x * 1.7 + seed * 2.0)
            + 0.32 * math.cos((p.x - p.y + p.z) * 4.0 + seed)
        )
        v.co *= (1.0 + n * 0.24)
        v.co.x *= scale[0]
        v.co.y *= scale[1]
        v.co.z *= scale[2]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=False, parent=parent, location=loc)


def add_curved_pagoda_tier(name, width, depth, z0, height, overhang, mat_roof, mat_trim, parent):
    """Authentic Nusantara/Javanese Meru pagoda roof tier with upturned sweeping eaves!"""
    bm = bmesh.new()
    hw0, hd0 = width * 0.5, depth * 0.5
    hw1, hd1 = (width - overhang * 2) * 0.5, (depth - overhang * 2) * 0.5
    # Bottom outer eave corners lift slightly upward (classic Javanese/Balinese silhouette!)
    flare = 0.22
    v_bot = [
        bm.verts.new((-hw0, -hd0, z0 + flare)),
        bm.verts.new((0.0,  -hd0 * 0.96, z0)),
        bm.verts.new((hw0,  -hd0, z0 + flare)),
        bm.verts.new((hw0 * 0.96, 0.0, z0)),
        bm.verts.new((hw0,   hd0, z0 + flare)),
        bm.verts.new((0.0,   hd0 * 0.96, z0)),
        bm.verts.new((-hw0,  hd0, z0 + flare)),
        bm.verts.new((-hw0 * 0.96, 0.0, z0)),
    ]
    v_top = [
        bm.verts.new((-hw1, -hd1, z0 + height)),
        bm.verts.new((0.0,  -hd1, z0 + height)),
        bm.verts.new((hw1,  -hd1, z0 + height)),
        bm.verts.new((hw1,   0.0, z0 + height)),
        bm.verts.new((hw1,   hd1, z0 + height)),
        bm.verts.new((0.0,   hd1, z0 + height)),
        bm.verts.new((-hw1,  hd1, z0 + height)),
        bm.verts.new((-hw1,  0.0, z0 + height)),
    ]
    for i in range(8):
        j = (i + 1) % 8
        bm.faces.new((v_bot[i], v_bot[j], v_top[j], v_top[i]))
    bm.faces.new(v_top)
    bm.faces.new(list(reversed(v_bot)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj(name, bm, mat=mat_roof, smooth=False, parent=parent)
    # Corner gold ridge finials
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_sphere(f"{name}_fin_{sx}_{sy}", 0.16, segs=8, rings=6, scale=(0.8, 0.8, 1.5),
                       loc=(sx * (hw0 + 0.04), sy * (hd0 + 0.04), z0 + flare + 0.12), mat=mat_trim, parent=parent)


# =====================================================================
# 1. CANDI TUA (Ancient Javanese Volcanic-Andesite Candi Bentar & Temple)
# For Legenda Nusantara! Replaces red-white August 17th gapura!
# =====================================================================
def build_candi_tua(M, loc=(0, 0, 0)):
    root = make_root("candi_tua", loc)
    # Broad stepped temple stone terrace (skirt sinks -0.45m for slope grounding)
    add_box("ct_ter0", (11.6, 5.2, 0.90), loc=(0, 0, -0.05), mat=M["andesite_dk"], parent=root, bevel=0.06)
    add_box("ct_ter1", (10.4, 4.4, 0.42), loc=(0, 0, 0.56), mat=M["andesite"], parent=root, bevel=0.05)
    # Central stone entrance steps leading through the split gate
    for s in range(3):
        add_box(f"ct_step_f_{s}", (3.4, 0.42, 0.24), loc=(0, -2.35 - s * 0.34, 0.58 - s * 0.22), mat=M["andesite_lt"], parent=root, bevel=0.02)
        add_box(f"ct_step_b_{s}", (3.4, 0.42, 0.24), loc=(0,  2.35 + s * 0.34, 0.58 - s * 0.22), mat=M["andesite_lt"], parent=root, bevel=0.02)

    # Twin authentic Javanese Candi Bentar split gate towers (sheer flat inner face, richly stepped outer profile!)
    for sx in (-1, 1):
        inner_x = sx * 2.15  # clean 4.3m wide walk-through passage in center
        # 8 ascending sculpted andesite tiers tapering dramatically upward (z=0.75..9.6m)
        tiers = [
            (0.75, 2.55, 2.75, 0.85, "andesite"),
            (1.60, 2.20, 2.35, 0.65, "andesite_dk"),
            (2.25, 2.45, 2.55, 0.50, "andesite_lt"),
            (2.75, 1.95, 2.05, 1.20, "andesite"),
            (3.95, 2.25, 2.32, 0.42, "andesite_lt"),
            (4.37, 1.72, 1.82, 0.95, "andesite"),
            (5.32, 1.92, 1.98, 0.36, "andesite_dk"),
            (5.68, 1.38, 1.48, 0.85, "andesite"),
            (6.53, 1.50, 1.56, 0.30, "andesite_lt"),
            (6.83, 1.02, 1.10, 0.72, "andesite"),
            (7.55, 0.72, 0.78, 0.65, "andesite_dk"),
        ]
        for ti, (z0, w_x, d_y, h, matk) in enumerate(tiers):
            cx = inner_x + sx * (w_x * 0.5)
            add_box(f"ct_t_{sx}_{ti}", (w_x, d_y, h), loc=(cx, 0, z0 + h * 0.5), mat=M[matk], parent=root, bevel=0.03)
            # Corner miniature ratna/stupa antefix ornaments on major ledges
            if ti in (2, 4, 6):
                outer_x = inner_x + sx * (w_x - 0.22)
                for sy in (-1, 1):
                    add_cyl(f"ct_ant_{sx}_{ti}_{sy}", 0.16, 0.04, 0.42, segs=6,
                            loc=(outer_x, sy * (d_y * 0.5 - 0.22), z0 + h + 0.18), mat=M["andesite_lt"], parent=root, smooth=False)
        # Crown Ratna pinnacle finial on each tower
        top_x = inner_x + sx * 0.34
        add_lathe(f"ct_crown_{sx}", [
            (0.32, 8.20), (0.38, 8.45), (0.26, 8.80), (0.30, 9.05), (0.14, 9.40), (0.0, 9.75)
        ], segs=8, loc=(top_x, 0, 0), mat=M["andesite_lt"], parent=root, smooth=False)

        # Ancient stone guardian brazier pedestal flanking front entrance
        bx = sx * 3.85
        add_box(f"ct_ped_{sx}", (0.95, 0.95, 1.15), loc=(bx, -2.55, 0.75), mat=M["andesite"], parent=root, bevel=0.04)
        add_cyl(f"ct_bowl_{sx}", 0.26, 0.42, 0.32, segs=10, loc=(bx, -2.55, 1.46), mat=M["andesite_dk"], parent=root)
        add_lathe(f"ct_fl_{sx}", [(0.0, 0), (0.20, 0.12), (0.14, 0.34), (0.0, 0.58)], segs=8, loc=(bx, -2.55, 1.56), mat=M["flame"], parent=root)

        # Lush ancient forest moss patches clinging organically to temple ledges
        add_rock_crag(f"ct_moss1_{sx}", 0.55, (1.4, 1.1, 0.35), (inner_x + sx * 1.4, -1.1, 2.75), 11 + sx, M["moss"], root, subdiv=1)
        add_rock_crag(f"ct_moss2_{sx}", 0.45, (1.2, 1.0, 0.32), (inner_x + sx * 1.1,  0.9, 4.38), 22 + sx, M["moss"], root, subdiv=1)
    return root


# =====================================================================
# 2. ISTANA LANGIT (Celestial Nusantara Sky Palace)
# For Kerajaan Langit! Replaces plain brown rumah_joglo!
# =====================================================================
def build_istana_langit(M, loc=(0, 0, 0)):
    root = make_root("istana_langit", loc)
    # Grand ivory-marble stepped celestial foundation
    add_box("il_base0", (12.8, 12.8, 1.20), loc=(0, 0, 0.05), mat=M["marble_warm"], parent=root, bevel=0.08)
    add_box("il_base1", (11.2, 11.2, 0.55), loc=(0, 0, 0.88), mat=M["marble"], parent=root, bevel=0.06)
    add_box("il_gold_band", (11.35, 11.35, 0.14), loc=(0, 0, 1.12), mat=M["gold"], parent=root)
    # Front ceremonial grand stairway (-Y front)
    for s in range(4):
        add_box(f"il_st_{s}", (3.6, 0.52, 0.26), loc=(0, -5.85 - s * 0.42, 0.96 - s * 0.24), mat=M["marble"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        add_box(f"il_srail_{sx}", (0.34, 1.9, 0.65), loc=(sx * 1.95, -6.4, 0.68), rot=(0.42, 0, 0), mat=M["gold"], parent=root, bevel=0.03)
        add_sphere(f"il_orb_{sx}", 0.24, segs=12, rings=8, loc=(sx * 1.95, -7.25, 0.68), mat=M["wind_crystal"], parent=root)

    # Ornate carved inner palace hall & gilded perimeter colonnade (12 slender teak-and-gold columns)
    add_box("il_hall", (7.4, 7.4, 3.6), loc=(0, 0, 2.95), mat=M["marble"], parent=root, bevel=0.06)
    add_box("il_door_frame", (2.3, 0.24, 2.8), loc=(0, -3.72, 2.55), mat=M["gold"], parent=root, bevel=0.03)
    add_box("il_door_leaf", (1.85, 0.16, 2.55), loc=(0, -3.70, 2.45), mat=M["teak"], parent=root)
    # Warm glowing palace windows
    for sx in (-1, 1):
        add_box(f"il_win_{sx}", (1.35, 0.18, 1.45), loc=(sx * 2.35, -3.72, 2.95), mat=M["lamp_warm"], parent=root, bevel=0.02)
        add_box(f"il_win_s_{sx}", (0.18, 2.2, 1.45), loc=(sx * 3.72, 0, 2.95), mat=M["lamp_warm"], parent=root, bevel=0.02)
    col_coords = [(-4.8, -4.8), (-1.8, -4.8), (1.8, -4.8), (4.8, -4.8),
                  (-4.8, 4.8), (-1.8, 4.8), (1.8, 4.8), (4.8, 4.8),
                  (-4.8, -1.6), (-4.8, 1.6), (4.8, -1.6), (4.8, 1.6)]
    for ci, (cx, cy) in enumerate(col_coords):
        add_box(f"il_cb_{ci}", (0.52, 0.52, 0.36), loc=(cx, cy, 1.32), mat=M["marble_warm"], parent=root, bevel=0.02)
        add_cyl(f"il_cp_{ci}", 0.17, 0.15, 3.35, segs=10, loc=(cx, cy, 3.15), mat=M["teak"], parent=root)
        add_cyl(f"il_cc_{ci}", 0.24, 0.28, 0.24, segs=10, loc=(cx, cy, 4.78), mat=M["gold"], parent=root)

    # Iconic triple-tiered turquoise & gold Nusantara Meru pagoda roofs with upturned eaves!
    add_curved_pagoda_tier("il_r1", 12.6, 12.6, 4.75, 1.85, 2.1, M["turquoise"], M["gold"], root)
    add_box("il_drum1", (7.4, 7.4, 1.15), loc=(0, 0, 7.05), mat=M["marble_warm"], parent=root, bevel=0.04)
    add_box("il_glow1", (6.8, 6.8, 0.45), loc=(0, 0, 7.12), mat=M["lamp_warm"], parent=root)
    add_curved_pagoda_tier("il_r2", 9.4, 9.4, 7.55, 1.65, 1.8, M["turquoise_dk"], M["gold"], root)
    add_box("il_drum2", (4.8, 4.8, 0.90), loc=(0, 0, 9.55), mat=M["gold"], parent=root, bevel=0.04)
    add_curved_pagoda_tier("il_r3", 6.2, 6.2, 9.95, 1.85, 2.2, M["turquoise"], M["gold"], root)
    # Celestial Mustaka golden spire + levitating sky crystal
    add_lathe("il_spire", [
        (0.75, 11.75), (0.55, 12.25), (0.28, 12.70), (0.36, 13.05), (0.12, 13.65), (0.0, 14.15)
    ], segs=12, mat=M["gold_glow"], parent=root)
    add_sphere("il_crystal", 0.42, segs=8, rings=6, scale=(0.8, 0.8, 1.55), loc=(0, 0, 14.85), mat=M["wind_crystal"], parent=root, smooth=False)
    return root


# =====================================================================
# 3. GERBANG ANGIN (Monumental Celestial Wind Gate Finale!)
# For Kerajaan Langit! Replaces red-white August 17th gapura!
# =====================================================================
def build_gerbang_angin(M, loc=(0, 0, 0)):
    root = make_root("gerbang_angin", loc)
    add_box("ga_plinth", (9.8, 3.2, 0.85), loc=(0, 0, 0.05), mat=M["marble_warm"], parent=root, bevel=0.06)
    for sx in (-1, 1):
        px = sx * 3.1
        # Stepped ivory-and-gold celestial gate towers
        add_box(f"ga_p0_{sx}", (1.9, 2.0, 1.2), loc=(px, 0, 1.05), mat=M["marble"], parent=root, bevel=0.05)
        add_box(f"ga_p1_{sx}", (1.5, 1.6, 3.8), loc=(px, 0, 3.55), mat=M["marble"], parent=root, bevel=0.05)
        add_box(f"ga_pgold_{sx}", (1.62, 1.72, 0.24), loc=(px, 0, 2.6), mat=M["gold"], parent=root)
        add_box(f"ga_pgold2_{sx}", (1.62, 1.72, 0.24), loc=(px, 0, 4.8), mat=M["gold"], parent=root)
        # Sculpted sweeping Garuda wind-wings flaring dramatically outward!
        for wi in range(4):
            wlen = 2.4 - wi * 0.35
            wz = 3.2 + wi * 0.85
            add_box(f"ga_wing_{sx}_{wi}", (wlen, 0.22, 0.42),
                    loc=(px + sx * (0.85 + wlen * 0.42), 0, wz),
                    rot=(0, sx * (-0.34 - wi * 0.06), 0), mat=M["gold"] if wi % 2 == 0 else M["turquoise"], parent=root, bevel=0.04)
        # Crown finial atop each pillar
        add_lathe(f"ga_cap_{sx}", [(0.75, 5.45), (0.92, 5.80), (0.50, 6.40), (0.18, 6.95), (0.0, 7.35)],
                  segs=8, loc=(px, 0, 0), mat=M["gold"], parent=root, smooth=False)
    # Grand arched celestial lintel beam + radiant cerulean Wind Crystal halo!
    add_box("ga_beam1", (8.2, 1.45, 0.72), loc=(0, 0, 5.65), mat=M["turquoise"], parent=root, bevel=0.06)
    add_box("ga_beam2", (8.6, 1.65, 0.28), loc=(0, 0, 6.12), mat=M["gold"], parent=root, bevel=0.04)
    # Sweeping central gable crest
    add_curved_pagoda_tier("ga_roof", 7.6, 2.4, 6.20, 1.45, 0.85, M["turquoise_dk"], M["gold"], root)
    # Glowing Wind Gate crystal diamond suspended at arch heart
    add_sphere("ga_gem", 0.65, segs=6, rings=4, scale=(0.85, 0.45, 1.45), loc=(0, 0, 4.45), mat=M["wind_crystal"], parent=root, smooth=False)
    add_cyl("ga_halo", 1.15, 1.15, 0.14, segs=18, loc=(0, 0, 4.45), rot=(math.pi * 0.5, 0, 0), mat=M["gold_glow"], parent=root, cap=False)
    return root


# =====================================================================
# 4. MENARA ANGIN (Nusantara Wind-Shield Watchtower)
# For Kerajaan Langit! Replaces tiang_pinang greased pole!
# =====================================================================
def build_menara_angin(M, loc=(0, 0, 0)):
    root = make_root("menara_angin", loc)
    # Heavy carved stone octagonal base
    add_cyl("ma_b0", 1.85, 1.60, 1.20, segs=8, loc=(0, 0, 0.35), mat=M["andesite"], parent=root, smooth=False)
    add_cyl("ma_b1", 1.45, 1.10, 4.80, segs=8, loc=(0, 0, 3.30), mat=M["marble_warm"], parent=root, smooth=False)
    for rz in (1.6, 3.2, 4.8):
        add_cyl(f"ma_ring_{rz:.0f}", 1.42 - rz * 0.05, 1.42 - rz * 0.05, 0.18, segs=8, loc=(0, 0, rz), mat=M["gold"], parent=root, smooth=False)
    # Cantilevered teak viewing gallery balcony
    add_cyl("ma_bal", 1.75, 1.95, 0.45, segs=8, loc=(0, 0, 5.85), mat=M["teak"], parent=root, smooth=False)
    for k in range(8):
        a = k / 8 * math.tau
        add_cyl(f"ma_post_{k}", 0.09, 0.08, 2.25, segs=8, loc=(math.cos(a) * 1.45, math.sin(a) * 1.45, 7.15), mat=M["teak"], parent=root)
    # Conical turquoise pagoda lantern cap
    add_lathe("ma_roof", [(2.15, 8.20), (1.75, 8.75), (1.05, 9.55), (0.35, 10.35), (0.0, 10.80)],
              segs=8, mat=M["turquoise"], parent=root, smooth=False)
    # Glowing Wind-Ward Sapphire Crystal floating inside open gallery + gold beacon tip
    add_sphere("ma_core", 0.52, segs=6, rings=4, scale=(0.85, 0.85, 1.55), loc=(0, 0, 7.15), mat=M["wind_crystal"], parent=root, smooth=False)
    add_sphere("ma_tip", 0.28, segs=8, rings=6, loc=(0, 0, 11.05), mat=M["gold_glow"], parent=root)
    # 4 Graceful Wooden & Cream-Cloth Wind-Turbine Sails radiating around the upper gallery!
    for k in range(4):
        a = k / 4 * math.tau + 0.4
        ca, sa = math.cos(a), math.sin(a)
        add_cyl(f"ma_spar_{k}", 0.06, 0.04, 2.45, segs=6,
                loc=(ca * 2.15, sa * 2.15, 6.75), rot=(0, math.pi * 0.5, a), mat=M["teak_lt"], parent=root)
        add_box(f"ma_sail_{k}", (1.65, 0.06, 1.10),
                loc=(ca * 2.35, sa * 2.35, 7.15), rot=(0.35, 0, a), mat=M["sail_cream"], parent=root, bevel=0.015)
        add_box(f"ma_sedge_{k}", (1.68, 0.09, 0.10),
                loc=(ca * 2.35, sa * 2.35, 7.65), rot=(0.35, 0, a), mat=M["gold"], parent=root)
    return root


# =====================================================================
# 5. PONDOK RIMBA (Raised Rainforest Stilt Ranger Shelter!)
# For Penjaga Rimba! Replaces suburban rumah_kampung!
# =====================================================================
def build_pondok_rimba(M, loc=(0, 0, 0)):
    root = make_root("pondok_rimba", loc)
    # 6 sturdy rough-hewn jungle timber stilt posts anchored deep (-0.4m)
    for sx in (-1.9, 0.0, 1.9):
        for sy in (-1.6, 1.6):
            add_cyl(f"pr_stilt_{sx:.0f}_{sy:.0f}", 0.13, 0.11, 1.65, segs=8, loc=(sx, sy, 0.42), mat=M["teak"], parent=root)
    # Cross floor joists & elevated wooden plank platform deck (z=1.18m)
    add_box("pr_deck", (4.4, 3.8, 0.14), loc=(0, 0, 1.18), mat=M["teak_lt"], parent=root, bevel=0.02)
    # Front wooden ladder climbing onto porch (-Y front)
    for sx in (-0.38, 0.38):
        add_cyl(f"pr_lad_{sx:.1f}", 0.045, 0.045, 1.48, segs=6, loc=(sx, -2.18, 0.56), rot=(-0.40, 0, 0), mat=M["bamboo"], parent=root)
    for ri in range(4):
        z = 0.25 + ri * 0.28
        y = -2.42 + ri * 0.11
        add_cyl(f"pr_rung_{ri}", 0.032, 0.032, 0.80, segs=6, loc=(0, y, z), rot=(0, math.pi * 0.5, 0), mat=M["bamboo"], parent=root)
    # Porch bamboo balustrade rail
    for sx in (-1, 1):
        add_cyl(f"pr_rail_{sx}", 0.04, 0.04, 1.45, segs=6, loc=(sx * 1.35, -1.82, 1.82), rot=(0, math.pi * 0.5, 0), mat=M["bamboo"], parent=root)
        add_cyl(f"pr_ppost_{sx}", 0.08, 0.075, 2.35, segs=8, loc=(sx * 2.05, -1.80, 2.38), mat=M["teak"], parent=root)
    # Woven bamboo cabin walls (rear 2.6m)
    add_box("pr_cabin", (4.0, 2.5, 2.25), loc=(0, 0.45, 2.36), mat=M["bamboo_woven"], parent=root, bevel=0.03)
    # Doorway opening & warm lantern window
    add_box("pr_door", (0.95, 0.10, 1.75), loc=(0, -0.80, 2.12), mat=M["teak"], parent=root, bevel=0.015)
    add_box("pr_win_l", (0.80, 0.12, 0.72), loc=(-1.25, -0.80, 2.45), mat=M["lamp_warm"], parent=root)
    add_box("pr_win_r", (0.80, 0.12, 0.72), loc=( 1.25, -0.80, 2.45), mat=M["lamp_warm"], parent=root)
    # Steep overhanging nipa/ijuk palm-thatch pitched roof (protects against tropical rain!)
    bm = bmesh.new()
    hw, hd = 2.85, 2.55
    z0, z1 = 3.35, 5.25
    v0 = bm.verts.new((-hw, -hd, z0)); v1 = bm.verts.new((hw, -hd, z0))
    v2 = bm.verts.new((hw,  hd, z0)); v3 = bm.verts.new((-hw,  hd, z0))
    r0 = bm.verts.new((-hw - 0.15, 0, z1)); r1 = bm.verts.new((hw + 0.15, 0, z1))
    bm.faces.new((v0, v1, r1, r0)); bm.faces.new((v2, v3, r0, r1))
    bm.faces.new((v3, v0, r0)); bm.faces.new((v1, v2, r1))
    bm.faces.new((v3, v2, v1, v0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("pr_roof", bm, mat=M["thatch"], smooth=False, parent=root)
    add_cyl("pr_ridge", 0.18, 0.18, 6.05, segs=8, loc=(0, 0, z1 + 0.04), rot=(0, math.pi * 0.5, 0), mat=M["thatch_dk"], parent=root)
    # Hanging warm porch oil lantern
    add_cyl("pr_lan_s", 0.015, 0.015, 0.42, segs=5, loc=(1.1, -1.65, 3.22), mat=M["rope"], parent=root)
    add_cyl("pr_lan_g", 0.10, 0.12, 0.22, segs=8, loc=(1.1, -1.65, 2.94), mat=M["lamp_warm"], parent=root)
    return root


# =====================================================================
# 6. GUA KAPUR (Dramatic Indonesian Karst Limestone Cave Archway!)
# For Penjaga Rimba! Replaces giant plain batu!
# =====================================================================
def build_gua_kapur(M, loc=(0, 0, 0)):
    root = make_root("gua_kapur", loc)
    # Stratified towering pale-limestone karst arch crags framing a dark cavern mouth (-Y front)
    add_rock_crag("gk_left1",  2.4, (1.15, 1.35, 1.45), (-3.1, 0.4, 2.2), 101, M["limestone"], root, subdiv=2)
    add_rock_crag("gk_right1", 2.5, (1.20, 1.30, 1.50), ( 3.2, 0.3, 2.3), 102, M["limestone"], root, subdiv=2)
    add_rock_crag("gk_left2",  1.8, (1.30, 1.15, 0.95), (-4.4, -0.8, 1.1), 103, M["limestone_dk"], root, subdiv=2)
    add_rock_crag("gk_right2", 1.9, (1.25, 1.20, 1.05), ( 4.3, -0.6, 1.2), 104, M["limestone_dk"], root, subdiv=2)
    add_rock_crag("gk_arch",   2.6, (1.85, 1.30, 0.85), ( 0.0, 0.5, 4.7), 105, M["limestone"], root, subdiv=2)
    add_rock_crag("gk_crown",  2.0, (1.45, 1.15, 0.90), (-0.6, 1.2, 5.9), 106, M["limestone_dk"], root, subdiv=2)
    add_rock_crag("gk_back",   3.0, (1.60, 1.10, 1.35), ( 0.0, 2.6, 2.5), 107, M["limestone_dk"], root, subdiv=2)
    # Deep dark cavern interior backing
    add_box("gk_void", (4.4, 1.8, 3.8), loc=(0, 1.15, 1.75), mat=M["cave_void"], parent=root)
    # Hanging limestone stalactites across the cave mouth!
    for si, (sx, slen) in enumerate([(-1.3, 0.95), (-0.55, 1.25), (0.25, 0.88), (1.05, 1.15)]):
        add_cyl(f"gk_stal_{si}", 0.03, 0.22, slen, segs=7, loc=(sx, -0.55, 3.65 - slen * 0.4), mat=M["limestone"], parent=root, smooth=False)
    # Lush mossy karst jungle crest foliage
    for fi, (fx, fy, fz, fr) in enumerate([(-2.2, -0.4, 4.9, 1.05), (1.8, 0.2, 5.2, 1.15), (-0.4, 0.4, 6.6, 1.25)]):
        add_rock_crag(f"gk_moss_{fi}", fr, (1.25, 1.1, 0.55), (fx, fy, fz), 120 + fi, M["moss"], root, subdiv=1)
    return root


# =====================================================================
# 7. HALTE ANGKOT (Indonesian Street-Side Transit Shelter!)
# For Angkot Racing! Replaces bamboo pos_ronda!
# =====================================================================
def build_halte_angkot(M, loc=(0, 0, 0)):
    root = make_root("halte_angkot", loc)
    # Concrete raised sidewalk curb
    add_box("ha_pad", (4.4, 2.1, 0.36), loc=(0, 0, 0.04), mat=M["concrete"], parent=root, bevel=0.03)
    # Steel support columns & back shelter windbreak panel
    for sx in (-1.85, 0.0, 1.85):
        add_cyl(f"ha_col_{sx:.1f}", 0.06, 0.06, 2.55, segs=10, loc=(sx, 0.72, 1.48), mat=M["steel_dk"], parent=root)
    add_box("ha_back", (3.75, 0.08, 1.45), loc=(0, 0.74, 1.38), mat=M["halte_blue"], parent=root, bevel=0.015)
    add_box("ha_stripe", (3.78, 0.10, 0.26), loc=(0, 0.72, 1.88), mat=M["yellow"], parent=root)
    # Curved cantilevered steel canopy roof
    add_box("ha_roof", (4.5, 2.25, 0.12), loc=(0, -0.08, 2.74), rot=(-0.10, 0, 0), mat=M["halte_blue"], parent=root, bevel=0.03)
    add_box("ha_rfascia", (4.54, 0.12, 0.24), loc=(0, -1.16, 2.64), mat=M["yellow"], parent=root, bevel=0.015)
    add_box("ha_light", (2.6, 0.12, 0.06), loc=(0, -0.10, 2.66), mat=M["lamp_warm"], parent=root)
    # Passenger waiting bench (steel frame + warm teak seat slats)
    for sx in (-1.3, 0, 1.3):
        add_box(f"ha_bleg_{sx:.1f}", (0.08, 0.42, 0.46), loc=(sx, 0.34, 0.44), mat=M["steel_dk"], parent=root)
    add_box("ha_bench", (3.1, 0.46, 0.07), loc=(0, 0.34, 0.68), mat=M["teak_lt"], parent=root, bevel=0.015)
    # Tall street-side "HALTE ANGKOT" lollipop route sign + yellow safety bollards
    add_cyl("ha_spole", 0.045, 0.045, 2.95, segs=8, loc=(2.35, -0.55, 1.55), mat=M["steel"], parent=root)
    add_box("ha_sboard", (0.72, 0.10, 0.82), loc=(2.35, -0.55, 2.75), mat=M["halte_blue"], parent=root, bevel=0.02)
    add_box("ha_sbadge", (0.58, 0.12, 0.30), loc=(2.35, -0.55, 2.90), mat=M["yellow"], parent=root)
    for bx in (-2.05, 1.95):
        add_cyl(f"ha_bol_{bx:.1f}", 0.08, 0.07, 0.78, segs=10, loc=(bx, -0.92, 0.56), mat=M["yellow"], parent=root)
        add_cyl(f"ha_bolb_{bx:.1f}", 0.085, 0.085, 0.14, segs=10, loc=(bx, -0.92, 0.72), mat=M["black"], parent=root)
    return root


# =====================================================================
# 8. GERBANG BALAP (Festive Street-Racing Checkered Start/Finish Arch!)
# For Angkot Racing! Replaces plain gapura!
# =====================================================================
def build_gerbang_balap(M, loc=(0, 0, 0)):
    root = make_root("gerbang_balap", loc)
    # Twin sturdy truss gantry towers spanning an 11m race track!
    for sx in (-1, 1):
        px = sx * 5.6
        add_box(f"gb_base_{sx}", (1.35, 1.35, 0.85), loc=(px, 0, 0.25), mat=M["concrete"], parent=root, bevel=0.04)
        add_box(f"gb_col_{sx}", (0.85, 0.85, 5.2), loc=(px, 0, 3.25), mat=M["red"], parent=root, bevel=0.04)
        add_box(f"gb_st1_{sx}", (0.90, 0.90, 0.35), loc=(px, 0, 1.8), mat=M["white"], parent=root)
        add_box(f"gb_st2_{sx}", (0.90, 0.90, 0.35), loc=(px, 0, 3.6), mat=M["white"], parent=root)
        add_box(f"gb_st3_{sx}", (0.90, 0.90, 0.35), loc=(px, 0, 5.2), mat=M["yellow"], parent=root)
        # Racing flag poles atop towers
        add_cyl(f"gb_fp_{sx}", 0.04, 0.03, 1.65, segs=6, loc=(px, 0, 6.75), mat=M["steel"], parent=root)
        add_box(f"gb_fl_{sx}", (0.85, 0.04, 0.52), loc=(px + sx * 0.44, 0, 7.25), mat=M["yellow"] if sx < 0 else M["red"], parent=root)
    # Overhead checkered racing gantry banner beam
    add_box("gb_beam", (12.4, 0.95, 1.25), loc=(0, 0, 5.85), mat=M["white"], parent=root, bevel=0.05)
    # Crisp checkered black-and-white racing tiles across front & back of banner!
    for i in range(12):
        for r in range(2):
            if (i + r) % 2 == 0:
                cx = -4.95 + i * 0.90
                cz = 5.55 + r * 0.56
                add_box(f"gb_chk_{i}_{r}", (0.84, 1.02, 0.50), loc=(cx, 0, cz), mat=M["black"], parent=root)
    # Central overhead Start/Countdown traffic light housing!
    add_box("gb_lbox", (2.4, 0.55, 0.65), loc=(0, -0.52, 4.88), mat=M["steel_dk"], parent=root, bevel=0.03)
    for li, (lx, lmat) in enumerate([(-0.75, "lamp_red"), (0.0, "lamp_warm"), (0.75, "lamp_green")]):
        add_cyl(f"gb_lamp_{li}", 0.20, 0.20, 0.14, segs=12, loc=(lx, -0.80, 4.88), rot=(math.pi * 0.5, 0, 0), mat=M[lmat], parent=root)
    return root


# =====================================================================
# 9. TAMBANG BATU (Terraced Stone Quarry with Timber Hoist Crane!)
# For Kerajaan Langit! Replaces plain batu!
# =====================================================================
def build_tambang_batu(M, loc=(0, 0, 0)):
    root = make_root("tambang_batu", loc)
    # Stepped rock-cut quarry terrace + craggy backing cliff
    add_box("tb_pad", (5.2, 4.4, 0.50), loc=(0, 0, 0.05), mat=M["andesite_dk"], parent=root, bevel=0.04)
    add_rock_crag("tb_cliff1", 1.85, (1.45, 0.95, 1.25), (-0.8, 1.15, 1.55), 201, M["andesite"], root, subdiv=2)
    add_rock_crag("tb_cliff2", 1.55, (1.20, 0.90, 1.10), ( 1.4, 1.05, 1.25), 202, M["andesite_lt"], root, subdiv=2)
    # Wooden A-frame hoist crane lifting a cut stone block!
    add_cyl("tb_mast", 0.11, 0.09, 3.6, segs=8, loc=(-0.2, 0.25, 1.95), mat=M["teak"], parent=root)
    add_cyl("tb_boom", 0.08, 0.06, 2.8, segs=8, loc=(0.65, -0.65, 3.15), rot=(0.55, 0.55, 0.4), mat=M["teak_lt"], parent=root)
    add_cyl("tb_rope", 0.02, 0.02, 1.55, segs=6, loc=(1.25, -1.25, 2.35), mat=M["rope"], parent=root)
    add_box("tb_hang", (0.72, 0.62, 0.58), loc=(1.25, -1.25, 1.48), mat=M["limestone"], parent=root, bevel=0.03)
    # Neatly stacked freshly dressed stone blocks ready for Sky Kingdom construction!
    for bi, (bx, by, bz) in enumerate([(-1.6, -1.1, 0.58), (-0.85, -1.1, 0.58), (-1.22, -1.1, 1.10), (-1.45, -0.35, 0.58)]):
        add_box(f"tb_blk_{bi}", (0.68, 0.56, 0.50), loc=(bx, by, bz), mat=M["limestone"] if bi % 2 == 0 else M["andesite_lt"], parent=root, bevel=0.025)
    return root


# =====================================================================
# 10. PONDOK PENEBANG (Nusantara Timber Woodcutter Lodge & Log Stack!)
# For Kerajaan Langit! Replaces rumah_kampung!
# =====================================================================
def build_pondok_penebang(M, loc=(0, 0, 0)):
    root = make_root("pondok_penebang", loc)
    add_box("pp_base", (5.4, 4.2, 0.50), loc=(0, 0, 0.05), mat=M["andesite"], parent=root, bevel=0.04)
    # Cozy timber cabin on left + covered log-storage lean-to on right
    add_box("pp_wall", (3.0, 3.2, 2.25), loc=(-0.95, 0.1, 1.38), mat=M["teak_lt"], parent=root, bevel=0.03)
    add_box("pp_door", (0.90, 0.12, 1.72), loc=(-0.95, -1.52, 1.15), mat=M["teak"], parent=root, bevel=0.015)
    add_box("pp_win", (0.75, 0.12, 0.70), loc=(-1.95, -1.52, 1.55), mat=M["lamp_warm"], parent=root)
    # Steep wooden shingle gable roof covering cabin + lean-to
    add_tiled_gable_roof("pp_roof", 5.8, 4.1, 1.45, 2.50, M["shingle"], M["teak"], M["teak_lt"], root, tile_cols=12, tile_rows=5)
    # Lean-to support posts on right side
    for sy in (-1.55, 1.55):
        add_cyl(f"pp_post_{sy:.1f}", 0.09, 0.08, 2.35, segs=8, loc=(2.15, sy, 1.38), mat=M["teak"], parent=root)
    # Neatly stacked cut timber logs under the lean-to!
    for row in range(3):
        count = 4 - row
        for c in range(count):
            lx = 1.05 + (c - (count - 1) * 0.5) * 0.34
            lz = 0.48 + row * 0.28
            add_cyl(f"pp_log_{row}_{c}", 0.15, 0.15, 2.15, segs=9, loc=(lx, 0.2, lz), rot=(math.pi * 0.5, 0, 0), mat=M["teak"] if (row + c) % 2 == 0 else M["teak_lt"], parent=root)
    # Chopping stump & iron axe in front!
    add_cyl("pp_stump", 0.32, 0.30, 0.62, segs=10, loc=(1.35, -1.55, 0.55), mat=M["teak"], parent=root)
    add_cyl("pp_axeh", 0.025, 0.022, 0.68, segs=6, loc=(1.42, -1.55, 1.05), rot=(0, 0.38, 0), mat=M["teak_lt"], parent=root)
    add_box("pp_axeb", (0.24, 0.05, 0.15), loc=(1.28, -1.55, 0.92), rot=(0, 0.38, 0), mat=M["steel"], parent=root, bevel=0.01)
    return root


def main():
    ensure_scene("Akamsi_SixGames_Landmarks")
    M = make_landmark_mats()

    builders = [
        ("candi_tua",       build_candi_tua,       (0, 0, 0),    2.6),
        ("istana_langit",   build_istana_langit,   (18, 0, 0),   2.8),
        ("gerbang_angin",   build_gerbang_angin,   (34, 0, 0),   2.4),
        ("menara_angin",    build_menara_angin,    (46, 0, 0),   2.2),
        ("pondok_rimba",    build_pondok_rimba,    (0, -16, 0),  2.0),
        ("gua_kapur",       build_gua_kapur,       (14, -16, 0), 2.8),
        ("halte_angkot",    build_halte_angkot,    (28, -16, 0), 1.8),
        ("gerbang_balap",   build_gerbang_balap,   (44, -16, 0), 2.4),
        ("tambang_batu",    build_tambang_batu,    (0, -30, 0),  2.0),
        ("pondok_penebang", build_pondok_penebang, (12, -30, 0), 2.0),
    ]

    for idx, (name, fn, loc, ao_d) in enumerate(builders):
        root = fn(M, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=True, ao_samples=12, ao_dist=ao_d, ao_strength=0.36,
            ground_ao=0.14, ground_ao_height=0.55, seed=600 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_six_games_landmarks.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
