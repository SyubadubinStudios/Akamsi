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
from build_six_games_props import make_root, add_rock, add_tube


def make_env_mats():
    return {
        "grass_hi":     make_mat("ENV_GrassHi",     (0.32, 0.64, 0.22), roughness=0.72, jitter=0.06),
        "grass_mid":    make_mat("ENV_GrassMid",    (0.22, 0.50, 0.18), roughness=0.76, jitter=0.06),
        "grass_deep":   make_mat("ENV_GrassDeep",   (0.14, 0.36, 0.14), roughness=0.80, jitter=0.05),
        "flower_gold":  make_mat("ENV_FlowerGold",  (0.98, 0.82, 0.24), roughness=0.45, emissive=0.12, jitter=0.02),
        "flower_white": make_mat("ENV_FlowerWhite", (0.97, 0.96, 0.90), roughness=0.48, emissive=0.08, jitter=0.02),
        "bougain_pink": make_mat("ENV_BougainPink", (0.90, 0.18, 0.48), roughness=0.52, jitter=0.04),
        "bougain_or":   make_mat("ENV_BougainOr",   (0.96, 0.46, 0.18), roughness=0.52, jitter=0.04),
        "terracotta":   make_mat("ENV_Terracotta",  (0.72, 0.34, 0.20), roughness=0.78, jitter=0.04),
        "soil":         make_mat("ENV_Soil",        (0.34, 0.24, 0.15), roughness=0.92, jitter=0.05),
        "rock":         make_mat("ENV_Rock",        (0.46, 0.44, 0.42), roughness=0.90, jitter=0.06),
        "rock_dark":    make_mat("ENV_RockDark",    (0.30, 0.29, 0.28), roughness=0.92, jitter=0.05),
        "rock_moss":    make_mat("ENV_RockMoss",    (0.28, 0.44, 0.24), roughness=0.88, jitter=0.06),
        "cloud_w":      make_mat("ENV_CloudWhite",  (0.96, 0.97, 0.99), roughness=0.85, emissive=0.22, jitter=0.015),
        "cloud_warm":   make_mat("ENV_CloudWarm",   (0.98, 0.92, 0.84), roughness=0.86, emissive=0.18, jitter=0.015),
        "marble":       make_mat("ENV_Marble",      (0.93, 0.91, 0.86), roughness=0.42, jitter=0.02),
        "teal":         make_mat("ENV_Teal",        (0.14, 0.58, 0.62), roughness=0.38, jitter=0.02),
        "gold":         make_mat("ENV_Gold",        (0.92, 0.75, 0.24), roughness=0.22, metallic=0.85, jitter=0.015),
        "crystal":      make_mat("ENV_Crystal",     (0.42, 0.96, 1.00), roughness=0.12, emissive=2.10, jitter=0.0),
        "flame":        make_mat("ENV_Flame",       (1.00, 0.72, 0.20), roughness=0.16, emissive=2.85, jitter=0.0),
        "wood":         make_mat("ENV_Wood",        (0.50, 0.34, 0.20), roughness=0.82, jitter=0.05),
        "wood_wet":     make_mat("ENV_WoodWet",     (0.30, 0.21, 0.14), roughness=0.72, jitter=0.04),
        "boat_blue":    make_mat("ENV_BoatBlue",    (0.16, 0.44, 0.76), roughness=0.48, jitter=0.02),
        "boat_red":     make_mat("ENV_BoatRed",     (0.84, 0.20, 0.18), roughness=0.48, jitter=0.02),
        "rope":         make_mat("ENV_Rope",        (0.74, 0.62, 0.38), roughness=0.90, jitter=0.03),
    }


# =====================================================================
# 1. RUMPUT LIAR (Lush Swaying Indonesian Meadow Grass & Wildflowers)
# =====================================================================
def build_rumput_liar(E, loc=(0, 0, 0)):
    root = make_root("rumput_liar", loc)
    bm_hi = bmesh.new()
    bm_lo = bmesh.new()
    # 18 arched natural grass blades fanning out organically across a 1.3m clump
    for i in range(18):
        a = i / 18.0 * math.tau + (i % 3) * 0.21
        rad = 0.08 + (i % 4) * 0.14
        bx, by = math.cos(a) * rad, math.sin(a) * rad
        ca, sa = math.cos(a + 0.18), math.sin(a + 0.18)
        h = 0.36 + (i % 5) * 0.09
        reach = 0.24 + (i % 3) * 0.08
        w = 0.045
        bm = bm_hi if i % 2 == 0 else bm_lo
        p0 = Vector((bx, by, -0.02))
        p1 = Vector((bx + ca * reach * 0.5, by + sa * reach * 0.5, h * 0.58))
        p2 = Vector((bx + ca * reach, by + sa * reach, h))
        side = Vector((-sa, ca, 0))
        v0 = bm.verts.new(p0 - side * w)
        v1 = bm.verts.new(p0 + side * w)
        v2 = bm.verts.new(p1 + side * (w * 0.65))
        v3 = bm.verts.new(p1 - side * (w * 0.65))
        vt = bm.verts.new(p2)
        bm.faces.new((v0, v1, v2, v3))
        bm.faces.new((v3, v2, vt))
        # Backface offset slightly so blades read cleanly from every camera angle
        off = Vector((0, 0, 0.006))
        u0 = bm.verts.new(p0 - side * w + off)
        u1 = bm.verts.new(p0 + side * w + off)
        u2 = bm.verts.new(p1 + side * (w * 0.65) + off)
        u3 = bm.verts.new(p1 - side * (w * 0.65) + off)
        ut = bm.verts.new(p2 + off)
        bm.faces.new((u3, u2, u1, u0))
        bm.faces.new((ut, u2, u3))
    bmesh.ops.recalc_face_normals(bm_hi, faces=bm_hi.faces)
    bmesh.ops.recalc_face_normals(bm_lo, faces=bm_lo.faces)
    create_obj("rmp_hi", bm_hi, mat=E["grass_hi"], smooth=False, parent=root)
    create_obj("rmp_lo", bm_lo, mat=E["grass_mid"], smooth=False, parent=root)
    # 4 tiny sunlit tropical wildflower blossoms nestled in the blades
    for fi, (fx, fy, fz, fm) in enumerate([
        ( 0.22, -0.14, 0.42, "flower_gold"),
        (-0.26,  0.18, 0.48, "flower_white"),
        ( 0.08,  0.30, 0.38, "flower_gold"),
        (-0.14, -0.28, 0.44, "flower_white"),
    ]):
        add_sphere(f"rmp_fl_{fi}", 0.055, segs=7, rings=5, scale=(1.1, 1.1, 0.6), loc=(fx, fy, fz), mat=E[fm], parent=root)
    return root


# =====================================================================
# 2. BUNGA KAMPUNG (Vibrant Bougainvillea / Tropical Flowering Shrub)
# =====================================================================
def build_bunga_kampung(E, loc=(0, 0, 0)):
    root = make_root("bunga_kampung", loc)
    # Carved warm terracotta kampung planter base
    add_lathe("bk_pot", [
        (0.30, 0.00), (0.42, 0.36), (0.46, 0.44), (0.44, 0.48), (0.36, 0.46), (0.34, 0.38)
    ], segs=16, mat=E["terracotta"], parent=root, smooth=True)
    add_cyl("bk_soil", 0.36, 0.36, 0.06, segs=14, loc=(0, 0, 0.40), mat=E["soil"], parent=root)
    # Woody branching stems + lush multi-lobed green foliage dome
    for si in range(3):
        a = si / 3.0 * math.tau + 0.4
        add_tube(f"bk_st_{si}", [((0, 0, 0.38), 0.045), ((math.cos(a) * 0.25, math.sin(a) * 0.25, 0.95), 0.025)], segs=6, mat=E["wood"], parent=root)
    foliage = [
        ((0.0, 0.0, 0.92), 0.56, (1.15, 1.10, 0.92), E["grass_deep"], 11),
        ((0.36, -0.22, 0.78), 0.40, (1.05, 1.0, 0.85), E["grass_mid"], 12),
        ((-0.34, 0.24, 0.86), 0.42, (1.0, 1.05, 0.90), E["grass_mid"], 13),
        ((0.05, 0.32, 1.18), 0.36, (1.05, 0.95, 0.88), E["grass_hi"], 14),
    ]
    for li, (floc, fr, fsc, fmat, fsd) in enumerate(foliage):
        add_rock(f"bk_lf_{li}", fr, fsc, floc, fsd, fmat, root, subdiv=2, smooth=False)
    # Radiant clusters of magenta-pink & coral-gold Bougainvillea bracts!
    blossoms = [
        (( 0.42, -0.30, 1.05), 0.19, "bougain_pink"),
        ((-0.44, -0.18, 0.96), 0.21, "bougain_pink"),
        (( 0.12, -0.45, 0.88), 0.18, "bougain_or"),
        ((-0.12,  0.44, 1.18), 0.20, "bougain_pink"),
        (( 0.34,  0.28, 1.24), 0.17, "bougain_or"),
        ((-0.24, -0.26, 1.34), 0.18, "bougain_pink"),
        (( 0.08,  0.04, 1.46), 0.16, "bougain_or"),
        (( 0.52,  0.06, 0.84), 0.16, "bougain_pink"),
    ]
    for bi, (bloc, br, bm) in enumerate(blossoms):
        add_rock(f"bk_bl_{bi}", br, (1.15, 1.05, 0.85), bloc, 30 + bi, E[bm], root, subdiv=1, smooth=False)
    return root


# =====================================================================
# 3. PULAU AWAN (Floating Celestial Sky-Island Rock Islet with Tree & Clouds!)
# =====================================================================
def build_pulau_awan(E, loc=(0, 0, 0)):
    root = make_root("pulau_awan", loc)
    # Inverted tapered stratified cliff spire floating in mid-air (z = -3.4..+0.4)
    add_rock("pa_spire_bot", 1.35, (0.75, 0.72, 1.65), (0, 0, -2.0), 41, E["rock_dark"], root, subdiv=2, smooth=False)
    add_rock("pa_spire_mid", 2.25, (1.12, 1.04, 0.85), (0, 0, -0.6), 42, E["rock"], root, subdiv=2, smooth=False)
    add_rock("pa_spire_side", 1.25, (1.05, 0.95, 1.15), (1.35, -0.65, -0.95), 43, E["rock_dark"], root, subdiv=2, smooth=False)
    # Lush emerald hilltop grass cap
    add_rock("pa_grass", 2.55, (1.12, 1.05, 0.34), (0, 0, 0.26), 44, E["grass_hi"], root, subdiv=2, smooth=False)
    add_rock("pa_moss", 1.75, (1.10, 1.02, 0.26), (-0.45, 0.35, 0.44), 45, E["grass_mid"], root, subdiv=1, smooth=False)
    # Sculpted windswept sky-island tree & golden sky shrine stone atop the islet!
    add_tube("pa_trunk", [((-0.3, 0.1, 0.35), 0.26), ((-0.1, 0.05, 1.45), 0.19), ((0.25, -0.1, 2.55), 0.12)], segs=8, mat=E["wood"], parent=root)
    add_rock("pa_can1", 1.25, (1.25, 1.15, 0.72), (0.35, -0.12, 3.05), 46, E["grass_hi"], root, subdiv=2, smooth=False)
    add_rock("pa_can2", 0.92, (1.15, 1.05, 0.68), (-0.45, 0.35, 2.65), 47, E["grass_mid"], root, subdiv=2, smooth=False)
    add_cyl("pa_crystal", 0.18, 0.02, 0.85, segs=6, loc=(1.15, -0.35, 0.85), mat=E["crystal"], parent=root, smooth=False)
    # Hanging emerald vines draping beneath the floating rock cliff!
    for vi in range(5):
        a = vi / 5.0 * math.tau + 0.5
        vx, vy = math.cos(a) * 2.15, math.sin(a) * 1.95
        add_tube(f"pa_vine_{vi}", [((vx, vy, 0.10), 0.06), ((vx * 0.96, vy * 0.96, -1.05), 0.045), ((vx * 0.92, vy * 0.92, -2.10 - (vi % 2) * 0.5), 0.02)], segs=5, mat=E["grass_deep"], parent=root)
    # Ring of soft luminous white-gold cumulus cloud puffs cradling the floating island!
    clouds = [
        (( 2.4,  1.2, -1.2), 1.05, (1.45, 1.15, 0.58), E["cloud_w"], 51),
        ((-2.5,  0.9, -1.4), 1.15, (1.35, 1.20, 0.55), E["cloud_warm"], 52),
        (( 0.4, -2.6, -1.1), 1.10, (1.50, 1.10, 0.52), E["cloud_w"], 53),
        ((-1.2, -2.0, -1.8), 0.85, (1.30, 1.10, 0.50), E["cloud_warm"], 54),
        (( 1.6,  2.1, -1.7), 0.95, (1.35, 1.15, 0.52), E["cloud_w"], 55),
    ]
    for ci, (cloc, cr, csc, cmat, csd) in enumerate(clouds):
        add_rock(f"pa_cld_{ci}", cr, csc, cloc, csd, cmat, root, subdiv=2, smooth=True)
    return root


# =====================================================================
# 4. LENTERA CANDI (Carved Javanese Andesite Stone Temple Lantern!)
# =====================================================================
def build_lentera_candi(E, loc=(0, 0, 0)):
    root = make_root("lentera_candi", loc)
    # Stepped carved volcanic-andesite stone pedestal
    add_box("lc_b0", (0.86, 0.86, 0.24), loc=(0, 0, 0.08), mat=E["rock_dark"], parent=root, bevel=0.03)
    add_box("lc_b1", (0.64, 0.64, 0.22), loc=(0, 0, 0.29), mat=E["rock"], parent=root, bevel=0.025)
    # Tapered carved octagonal lantern shaft + mossy collar
    add_cyl("lc_shaft", 0.22, 0.17, 1.02, segs=8, loc=(0, 0, 0.88), mat=E["rock"], parent=root, smooth=False)
    add_box("lc_deck", (0.62, 0.62, 0.14), loc=(0, 0, 1.44), mat=E["rock_moss"], parent=root, bevel=0.02)
    # Open 4-pillar fire chamber with warm glowing golden sacred flame inside!
    for sx in (-0.21, 0.21):
        for sy in (-0.21, 0.21):
            add_box(f"lc_p_{sx:.1f}_{sy:.1f}", (0.08, 0.08, 0.44), loc=(sx, sy, 1.72), mat=E["rock_dark"], parent=root, bevel=0.01)
    add_sphere("lc_flame", 0.14, segs=10, rings=8, scale=(0.9, 0.9, 1.35), loc=(0, 0, 1.70), mat=E["flame"], parent=root)
    # Tiered Javanese Meru-style carved stone temple capstone roof
    add_box("lc_cap1", (0.76, 0.76, 0.14), loc=(0, 0, 2.00), mat=E["rock"], parent=root, bevel=0.025)
    add_box("lc_cap2", (0.54, 0.54, 0.14), loc=(0, 0, 2.13), mat=E["rock_moss"], parent=root, bevel=0.02)
    add_box("lc_cap3", (0.34, 0.34, 0.14), loc=(0, 0, 2.26), mat=E["rock"], parent=root, bevel=0.015)
    add_cyl("lc_fin", 0.12, 0.02, 0.28, segs=8, loc=(0, 0, 2.46), mat=E["rock_dark"], parent=root, smooth=False)
    return root


# =====================================================================
# 5. LENTERA LANGIT (Celestial Marble & Gold Wind-Crystal Pillar Lantern!)
# =====================================================================
def build_lentera_langit(E, loc=(0, 0, 0)):
    root = make_root("lentera_langit", loc)
    # Ivory marble stepped pedestal & gold band
    add_cyl("ll_b0", 0.44, 0.38, 0.26, segs=8, loc=(0, 0, 0.10), mat=E["marble"], parent=root, smooth=False)
    add_cyl("ll_g0", 0.39, 0.35, 0.08, segs=8, loc=(0, 0, 0.26), mat=E["gold"], parent=root, smooth=False)
    # Fluted marble & turquoise sky pillar
    add_cyl("ll_shaft", 0.20, 0.16, 1.75, segs=8, loc=(0, 0, 1.15), mat=E["marble"], parent=root, smooth=False)
    add_cyl("ll_band", 0.21, 0.21, 0.18, segs=8, loc=(0, 0, 1.20), mat=E["teal"], parent=root, smooth=False)
    add_cyl("ll_cap", 0.28, 0.36, 0.18, segs=8, loc=(0, 0, 2.08), mat=E["gold"], parent=root, smooth=False)
    # Twin curved teal-and-gold celestial wing brackets cradling a hovering crystal!
    for sx in (-1, 1):
        add_tube(f"ll_wing_{sx}", [
            ((sx * 0.24, 0, 2.15), 0.055),
            ((sx * 0.42, 0, 2.46), 0.045),
            ((sx * 0.32, 0, 2.82), 0.032),
            ((sx * 0.18, 0, 2.94), 0.015),
        ], segs=6, mat=E["teal"], parent=root)
    # Faceted glowing sapphire-cyan wind crystal hovering cleanly in the cradle!
    add_sphere("ll_cryst", 0.20, segs=6, rings=4, scale=(0.85, 0.85, 1.65), loc=(0, 0, 2.58), mat=E["crystal"], parent=root)
    add_lathe("ll_halo", [(0.24, 2.56), (0.28, 2.58), (0.24, 2.60)], segs=16, mat=E["gold"], parent=root, cap_bottom=False, cap_top=False)
    return root


# =====================================================================
# 6. DERMAGA KAYU (Wooden Coastal Pier + Traditional Perahu Fishing Boat!)
# =====================================================================
def build_dermaga_kayu(E, loc=(0, 0, 0)):
    root = make_root("dermaga_kayu", loc)
    # Sturdy timber walkway planks (2.6m wide x 7.4m long extending along -Y = +Z in Akamsi!)
    for pi in range(18):
        py = 3.2 - pi * 0.40
        add_box(f"dk_pl_{pi}", (2.55, 0.34, 0.09), loc=(0, py, 0.62), mat=E["wood"] if pi % 3 != 0 else E["wood_wet"], parent=root, bevel=0.012)
    # Twin longitudinal timber stringers & 10 pilings anchored deep (-1.5m into water!)
    for sx in (-1.05, 1.05):
        add_box(f"dk_str_{sx:.1f}", (0.18, 7.2, 0.18), loc=(sx, -0.2, 0.48), mat=E["wood_wet"], parent=root)
        for yi in range(5):
            py = 3.0 - yi * 1.65
            add_cyl(f"dk_pile_{sx:.1f}_{yi}", 0.14, 0.12, 2.8, segs=8, loc=(sx * 1.15, py, -0.15), mat=E["wood_wet"], parent=root)
            if yi in (0, 2, 4):
                add_cyl(f"dk_rope_{sx:.1f}_{yi}", 0.155, 0.155, 0.14, segs=10, loc=(sx * 1.15, py, 0.96), mat=E["rope"], parent=root)
    # Warm glowing harbor timber lantern post at end of jetty!
    add_cyl("dk_lpost", 0.07, 0.06, 2.4, segs=8, loc=(-1.18, -3.55, 1.75), mat=E["wood_wet"], parent=root)
    add_box("dk_larm", (0.55, 0.07, 0.07), loc=(-0.95, -3.55, 2.88), mat=E["wood_wet"], parent=root)
    add_sphere("dk_lbulb", 0.13, segs=10, rings=8, loc=(-0.72, -3.55, 2.70), mat=E["flame"], parent=root)

    # Traditional colorful Indonesian wooden Perahu boat moored cleanly beside the pier (x = +2.65)!
    bx, by, bz = 2.65, -1.2, 0.02
    bm = bmesh.new()
    # Sculpted curved Nusantara perahu hull cross-sections along Y
    hull_sec = [
        (-2.35, 0.06, 0.06, 0.68),  # upturned bow prow
        (-1.65, 0.46, 0.00, 0.56),
        (-0.55, 0.74, -0.08, 0.50),
        ( 0.55, 0.74, -0.08, 0.50),
        ( 1.65, 0.46, 0.00, 0.56),
        ( 2.35, 0.06, 0.06, 0.66),  # upturned stern
    ]
    h_rings = []
    for sy, hw, zb, zt in hull_sec:
        ring = [
            bm.verts.new((bx, by + sy, bz + zb)),
            bm.verts.new((bx + hw * 0.78, by + sy, bz + (zb + zt) * 0.35)),
            bm.verts.new((bx + hw, by + sy, bz + zt)),
            bm.verts.new((bx - hw, by + sy, bz + zt)),
            bm.verts.new((bx - hw * 0.78, by + sy, bz + (zb + zt) * 0.35)),
        ]
        h_rings.append(ring)
    for i in range(len(h_rings) - 1):
        r0, r1 = h_rings[i], h_rings[i + 1]
        for s in range(5):
            s2 = (s + 1) % 5
            bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    bm.faces.new(list(reversed(h_rings[0])))
    bm.faces.new(h_rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("dk_boat_hull", bm, mat=E["boat_blue"], smooth=True, parent=root)
    # Red gunwale trim rails along port & starboard + wooden benches cleanly visible inside perahu!
    add_box("dk_b_seat1", (1.28, 0.28, 0.06), loc=(bx, by - 0.6, bz + 0.42), mat=E["wood"], parent=root)
    add_box("dk_b_seat2", (1.28, 0.28, 0.06), loc=(bx, by + 0.6, bz + 0.42), mat=E["wood"], parent=root)
    for sx in (-0.68, 0.68):
        add_box(f"dk_b_trim_{sx:.1f}", (0.10, 2.8, 0.11), loc=(bx + sx, by, bz + 0.50), mat=E["boat_red"], parent=root, bevel=0.02)
    # Classic Nusantara bamboo outrigger pole on starboard side
    add_cyl("dk_outrig", 0.065, 0.055, 3.6, segs=8, loc=(bx + 1.55, by, bz + 0.08), rot=(math.pi * 0.5, 0, 0), mat=E["rope"], parent=root)
    for oy in (-0.85, 0.85):
        add_cyl(f"dk_ob_{oy:.1f}", 0.04, 0.04, 1.55, segs=6, loc=(bx + 0.85, by + oy, bz + 0.32), rot=(0, math.pi * 0.5 + 0.25, 0), mat=E["wood"], parent=root)
    return root


def main():
    ensure_scene("Akamsi_SixGames_Environment")
    E = make_env_mats()

    builders = [
        ("rumput_liar",    build_rumput_liar,    (0, 0, 0),    0.6),
        ("bunga_kampung",  build_bunga_kampung,  (3, 0, 0),    0.8),
        ("pulau_awan",     build_pulau_awan,     (9, 0, 3.6),  1.8),
        ("lentera_candi",  build_lentera_candi,  (15, 0, 0),   1.0),
        ("lentera_langit", build_lentera_langit, (18, 0, 0),   1.0),
        ("dermaga_kayu",   build_dermaga_kayu,   (24, 0, 0),   1.6),
    ]

    for idx, (name, fn, loc, ao_d) in enumerate(builders):
        root = fn(E, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=True, ao_samples=12, ao_dist=ao_d, ao_strength=0.34,
            ground_ao=0.0 if name == "pulau_awan" else 0.14,
            ground_ao_height=0.35, seed=910 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_six_games_environment.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
