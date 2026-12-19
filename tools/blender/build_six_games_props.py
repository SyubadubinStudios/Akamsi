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


def make_prop_mats():
    return {
        "mud":          make_mat("SGP_Mud",          (0.42, 0.34, 0.22), roughness=0.92, jitter=0.055),
        "mud_wet":      make_mat("SGP_MudWet",       (0.28, 0.24, 0.16), roughness=0.58, jitter=0.04),
        "water_paddy":  make_mat("SGP_WaterPaddy",   (0.26, 0.46, 0.54), roughness=0.08, metallic=0.18, jitter=0.01),
        "water_pond":   make_mat("SGP_WaterPond",    (0.14, 0.42, 0.44), roughness=0.06, metallic=0.22, jitter=0.015),
        "padi_green":   make_mat("SGP_PadiGreen",    (0.36, 0.64, 0.20), roughness=0.68, jitter=0.06),
        "padi_gold":    make_mat("SGP_PadiGold",     (0.84, 0.72, 0.22), roughness=0.64, jitter=0.055),
        "leaf_bright":  make_mat("SGP_LeafBright",   (0.26, 0.58, 0.20), roughness=0.68, jitter=0.055),
        "leaf_mid":     make_mat("SGP_LeafMid",      (0.18, 0.44, 0.16), roughness=0.72, jitter=0.055),
        "leaf_deep":    make_mat("SGP_LeafDeep",     (0.12, 0.32, 0.12), roughness=0.76, jitter=0.055),
        "lotus_pink":   make_mat("SGP_LotusPink",    (0.95, 0.48, 0.64), roughness=0.48, jitter=0.02),
        "stone":        make_mat("SGP_Stone",        (0.48, 0.47, 0.44), roughness=0.90, jitter=0.06),
        "stone_moss":   make_mat("SGP_StoneMoss",    (0.32, 0.42, 0.28), roughness=0.90, jitter=0.06),
        "stone_dk":     make_mat("SGP_StoneDk",      (0.28, 0.27, 0.26), roughness=0.92, jitter=0.05),
        "bark":         make_mat("SGP_Bark",         (0.36, 0.25, 0.16), roughness=0.92, jitter=0.06),
        "bark_inner":   make_mat("SGP_BarkInner",    (0.68, 0.54, 0.36), roughness=0.80, jitter=0.04),
        "charcoal":     make_mat("SGP_Charcoal",     (0.11, 0.10, 0.10), roughness=0.94, jitter=0.04),
        "ember":        make_mat("SGP_Ember",        (0.98, 0.28, 0.06), roughness=0.45, emissive=1.90, jitter=0.02),
        "flame_out":    make_mat("SGP_FlameOut",     (1.00, 0.42, 0.08), roughness=0.22, emissive=2.35, jitter=0.0),
        "flame_mid":    make_mat("SGP_FlameMid",     (1.00, 0.72, 0.16), roughness=0.18, emissive=2.85, jitter=0.0),
        "flame_core":   make_mat("SGP_FlameCore",    (1.00, 0.94, 0.56), roughness=0.15, emissive=3.20, jitter=0.0),
        "smoke":        make_mat("SGP_Smoke",        (0.36, 0.35, 0.34), roughness=0.96, jitter=0.05),
        "smoke_lt":     make_mat("SGP_SmokeLt",      (0.52, 0.50, 0.48), roughness=0.96, jitter=0.05),
        "mushroom":     make_mat("SGP_Mushroom",     (0.84, 0.72, 0.52), roughness=0.72, jitter=0.03),
        "iron":         make_mat("SGP_Iron",         (0.16, 0.17, 0.19), roughness=0.42, metallic=0.75, jitter=0.02),
        "steel":        make_mat("SGP_Steel",        (0.74, 0.77, 0.81), roughness=0.20, metallic=0.88, jitter=0.01),
        "wood":         make_mat("SGP_Wood",         (0.58, 0.40, 0.22), roughness=0.74, jitter=0.04),
        "wood_dk":      make_mat("SGP_WoodDk",       (0.34, 0.22, 0.12), roughness=0.78, jitter=0.04),
        "bamboo":       make_mat("SGP_Bamboo",       (0.68, 0.66, 0.30), roughness=0.56, jitter=0.04),
        "rattan":       make_mat("SGP_Rattan",       (0.76, 0.60, 0.34), roughness=0.78, jitter=0.04),
        "glass":        make_mat("SGP_Glass",        (0.54, 0.74, 0.84), roughness=0.07, metallic=0.15, jitter=0.01),
        "glass_tint":   make_mat("SGP_GlassTint",    (0.12, 0.16, 0.22), roughness=0.06, metallic=0.25, jitter=0.01),
        "oil_gold":     make_mat("SGP_OilGold",      (0.92, 0.64, 0.12), roughness=0.10, metallic=0.15, jitter=0.02),
        "gorengan":     make_mat("SGP_Gorengan",     (0.84, 0.52, 0.14), roughness=0.68, jitter=0.05),
        "gold":         make_mat("SGP_Gold",         (0.92, 0.74, 0.22), roughness=0.22, metallic=0.88, jitter=0.015),
        "gold_glow":    make_mat("SGP_GoldGlow",     (1.00, 0.84, 0.34), roughness=0.18, emissive=1.80, jitter=0.0),
        "keris_blade":  make_mat("SGP_KerisBlade",   (0.72, 0.74, 0.78), roughness=0.18, metallic=0.92, emissive=0.45, jitter=0.02),
        "parchment":    make_mat("SGP_Parchment",    (0.92, 0.86, 0.68), roughness=0.74, emissive=0.22, jitter=0.02),
        "red":          make_mat("SGP_Red",          (0.86, 0.16, 0.15), roughness=0.42, jitter=0.015),
        "blue":         make_mat("SGP_Blue",         (0.16, 0.44, 0.80), roughness=0.42, jitter=0.015),
        "yellow":       make_mat("SGP_Yellow",       (0.96, 0.78, 0.16), roughness=0.42, jitter=0.015),
        "orange":       make_mat("SGP_Orange",       (0.96, 0.46, 0.10), roughness=0.42, jitter=0.015),
        "white":        make_mat("SGP_White",        (0.95, 0.95, 0.93), roughness=0.48, jitter=0.01),
        "rubber":       make_mat("SGP_Rubber",       (0.06, 0.06, 0.07), roughness=0.86, jitter=0.015),
        "bulb_warm":    make_mat("SGP_BulbWarm",     (1.00, 0.86, 0.44), roughness=0.15, emissive=2.40, jitter=0.0),
        "bulb_red":     make_mat("SGP_BulbRed",      (1.00, 0.28, 0.22), roughness=0.15, emissive=2.20, jitter=0.0),
        "bulb_cyan":    make_mat("SGP_BulbCyan",     (0.24, 0.88, 1.00), roughness=0.15, emissive=2.20, jitter=0.0),
        "bulb_green":   make_mat("SGP_BulbGreen",    (0.26, 0.96, 0.44), roughness=0.15, emissive=2.20, jitter=0.0),
        "tail_red":     make_mat("SGP_TailRed",      (0.96, 0.14, 0.12), roughness=0.18, emissive=0.90, jitter=0.0),
        "blueprint":    make_mat("SGP_Blueprint",    (0.16, 0.42, 0.76), roughness=0.52, emissive=0.25, jitter=0.01),
        "rope":         make_mat("SGP_Rope",         (0.74, 0.62, 0.38), roughness=0.90, jitter=0.03),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def add_rock(name, rad, scale, loc, seed, mat, parent, subdiv=2, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=rad)
    for v in bm.verts:
        p = v.co
        n = (
            math.sin(p.x * 2.3 + seed) * math.cos(p.y * 2.5 - seed * 1.4)
            + 0.55 * math.sin(p.z * 3.1 + p.x * 1.8 + seed * 2.1)
        )
        v.co *= (1.0 + n * 0.22)
        v.co.x *= scale[0]; v.co.y *= scale[1]; v.co.z *= scale[2]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc)


def add_tube(name, pts_rads, segs=8, mat=None, parent=None, smooth=True):
    bm = bmesh.new()
    rings = []
    n = len(pts_rads)
    for i, (pt, rad) in enumerate(pts_rads):
        p = Vector(pt)
        if i == 0: tan = (Vector(pts_rads[1][0]) - p).normalized()
        elif i == n - 1: tan = (p - Vector(pts_rads[i - 1][0])).normalized()
        else: tan = (Vector(pts_rads[i + 1][0]) - Vector(pts_rads[i - 1][0])).normalized()
        ref = Vector((0, 0, 1)) if abs(tan.z) < 0.9 else Vector((1, 0, 0))
        u = ref.cross(tan).normalized()
        v = tan.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(s / segs * math.tau) + v * math.sin(s / segs * math.tau)) * rad) for s in range(segs)])
    for i in range(n - 1):
        for s in range(segs):
            s2 = (s + 1) % segs
            bm.faces.new((rings[i][s], rings[i][s2], rings[i + 1][s2], rings[i + 1][s]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent)


# =====================================================================
# 1. SAWAH (Lush Stepped Indonesian Sawah Terasering with Rice Stalks!)
# Replaces flat green/blue rounded-box slab in Kerajaan Langit, Angkot Racing, Kampung Chaos!
# =====================================================================
def build_sawah(P, loc=(0, 0, 0)):
    root = make_root("sawah", loc)
    # 3 stepped earthen terrace tiers with deep slope skirts (-0.55m underground so never floats!)
    tiers = [
        (0.0,  -1.85, 7.6, 2.25, 0.16, P["padi_green"]),
        (0.0,   0.00, 7.2, 2.10, 0.34, P["padi_green"]),
        (0.0,   1.85, 6.8, 2.00, 0.52, P["padi_gold"]),
    ]
    bm_stalks_g = bmesh.new()
    bm_stalks_y = bmesh.new()

    for ti, (cx, cy, w, d, top_z, pmat) in enumerate(tiers):
        # Earthen bund (pematang) outer wall & recessed water basin
        add_box(f"sw_mud_{ti}", (w, d, top_z + 0.55), loc=(cx, cy, (top_z - 0.55) * 0.5), mat=P["mud"], parent=root, bevel=0.06)
        add_box(f"sw_water_{ti}", (w - 0.52, d - 0.46, 0.06), loc=(cx, cy, top_z - 0.01), mat=P["water_paddy"], parent=root)
        # Raised lush earthen bund lip borders
        add_box(f"sw_bund_f_{ti}", (w, 0.24, 0.10), loc=(cx, cy - d * 0.5 + 0.12, top_z + 0.04), mat=P["mud_wet"], parent=root, bevel=0.03)
        add_box(f"sw_bund_b_{ti}", (w, 0.24, 0.10), loc=(cx, cy + d * 0.5 - 0.12, top_z + 0.04), mat=P["mud_wet"], parent=root, bevel=0.03)
        for sx in (-1, 1):
            add_box(f"sw_bund_s_{ti}_{sx}", (0.24, d, 0.10), loc=(cx + sx * (w * 0.5 - 0.12), cy, top_z + 0.04), mat=P["mud_wet"], parent=root, bevel=0.03)

        # Dense sculpted tufts of waving Indonesian padi rice blades across each water terrace!
        bm_cur = bm_stalks_y if ti == 2 else bm_stalks_g
        cols = 11
        rows = 3
        for r in range(rows):
            for c in range(cols):
                px = cx - (w * 0.5 - 0.58) + c * ((w - 1.16) / (cols - 1)) + ((r % 2) * 0.18 - 0.09)
                py = cy - (d * 0.5 - 0.48) + r * ((d - 0.96) / (rows - 1))
                # Each rice tuft = 3 crossed tapering V-blades radiating outward (crisp & low-poly!)
                for k in range(3):
                    a = k * (math.tau / 3.0) + (c * 0.7 + r * 1.3)
                    ca, sa = math.cos(a), math.sin(a)
                    h = 0.46 + ((c + r + ti) % 3) * 0.07
                    spread = 0.22
                    v0 = bm_cur.verts.new((px - sa * 0.035, py + ca * 0.035, top_z))
                    v1 = bm_cur.verts.new((px + sa * 0.035, py - ca * 0.035, top_z))
                    v2 = bm_cur.verts.new((px + ca * spread, py + sa * spread, top_z + h))
                    bm_cur.faces.new((v0, v1, v2))
                    # Opposite face offset slightly for double-sided lighting
                    v0b = bm_cur.verts.new((px - sa * 0.035, py + ca * 0.035, top_z + 0.008))
                    v1b = bm_cur.verts.new((px + sa * 0.035, py - ca * 0.035, top_z + 0.008))
                    v2b = bm_cur.verts.new((px + ca * spread, py + sa * spread, top_z + h + 0.008))
                    bm_cur.faces.new((v2b, v1b, v0b))

    bmesh.ops.recalc_face_normals(bm_stalks_g, faces=bm_stalks_g.faces)
    bmesh.ops.recalc_face_normals(bm_stalks_y, faces=bm_stalks_y.faces)
    create_obj("sw_padi_g", bm_stalks_g, mat=P["padi_green"], smooth=False, parent=root)
    create_obj("sw_padi_y", bm_stalks_y, mat=P["padi_gold"], smooth=False, parent=root)
    # Traditional bamboo irrigation water spout (pancuran) cascading between top & middle tier!
    add_cyl("sw_spout", 0.055, 0.048, 0.85, segs=8, loc=(2.4, 0.95, 0.56), rot=(math.pi * 0.5 + 0.25, 0, 0), mat=P["bamboo"], parent=root)
    return root


# =====================================================================
# 2. KOLAM (Deep-Skirted Natural River Pool / Fish Pond with Rocks & Lotus!)
# Replaces floating grey disc in Penjaga Rimba & Kampung Chaos!
# =====================================================================
def build_kolam(P, loc=(0, 0, 0)):
    root = make_root("kolam", loc)
    # Deep earthen embankment skirt extending -1.1m down so it NEVER floats on sloped jungle hills!
    add_cyl("kl_skirt", 3.95, 3.65, 1.25, segs=22, loc=(0, 0, -0.52), mat=P["mud"], parent=root, smooth=True)
    # Glossy emerald-teal water surface disc
    add_cyl("kl_water", 3.35, 3.35, 0.14, segs=24, loc=(0, 0, 0.05), mat=P["water_pond"], parent=root)
    # Ring of natural mossy river boulders framing the shoreline
    for k in range(16):
        a = k / 16.0 * math.tau + (k % 3) * 0.08
        r = 3.45 + (k % 2) * 0.18
        rad = 0.42 + (k % 3) * 0.15
        mat_r = P["stone_moss"] if k % 2 == 0 else P["stone"]
        add_rock(f"kl_rk_{k}", rad, (1.25, 0.95, 0.65), (math.cos(a) * r, math.sin(a) * r, 0.12), 10 + k, mat_r, root, subdiv=1)
    # Floating green lotus pads & delicate pink lotus blossoms!
    pads = [(-1.3, 0.8, 0.36), (-0.7, 1.2, 0.28), (1.4, -0.9, 0.40), (0.8, -1.3, 0.30), (-0.4, -0.5, 0.32)]
    for pi, (px, py, pr) in enumerate(pads):
        add_cyl(f"kl_pad_{pi}", pr, pr, 0.03, segs=12, loc=(px, py, 0.135), mat=P["leaf_bright"], parent=root)
        if pi in (0, 2):
            for pet in range(5):
                pa = pet / 5.0 * math.tau
                add_sphere(f"kl_fl_{pi}_{pet}", 0.075, segs=6, rings=5, scale=(1.2, 0.6, 0.55),
                           loc=(px + math.cos(pa) * 0.07, py + math.sin(pa) * 0.07, 0.18), rot=(0, 0, pa), mat=P["lotus_pink"], parent=root)
    # Tall riverside reeds clustered on the far edge
    for ri in range(6):
        a = 1.9 + ri * 0.24
        rx, ry = math.cos(a) * 3.15, math.sin(a) * 3.15
        for st in range(3):
            add_cyl(f"kl_reed_{ri}_{st}", 0.022, 0.008, 0.95 + st * 0.18, segs=5,
                    loc=(rx + st * 0.08, ry - st * 0.06, 0.52), rot=(0.12 * (st - 1), 0.1, a), mat=P["leaf_mid"], parent=root)
    return root


# =====================================================================
# 3. API LIAR (Dramatic Sculpted Roaring Wildfire with Charred Logs & Smoke!)
# Replaces 3 yellow cones + 2 floating spheres in Penjaga Rimba!
# =====================================================================
def build_api_liar(P, loc=(0, 0, 0)):
    root = make_root("api_liar", loc)
    # Glowing charred ember ash bed
    add_cyl("al_ash", 1.15, 0.95, 0.16, segs=14, loc=(0, 0, 0.04), mat=P["charcoal"], parent=root)
    add_cyl("al_ember", 0.78, 0.68, 0.14, segs=12, loc=(0, 0, 0.10), mat=P["ember"], parent=root)
    # Crossed blackened charred timber logs
    logs = [
        ((-0.25, 0.10, 0.20), (0.12, 1.48, 0.35), 1.45),
        (( 0.22, -0.15, 0.22), (-0.15, 1.44, -0.65), 1.35),
        (( 0.05, 0.24, 0.28), (1.42, 0.15, 0.18), 1.25),
    ]
    for li, (lloc, lrot, llen) in enumerate(logs):
        add_cyl(f"al_log_{li}", 0.11, 0.09, llen, segs=8, loc=lloc, rot=lrot, mat=P["charcoal"], parent=root)
    # Multi-layered twisted roaring flame tongues (outer crimson-orange, mid gold, blazing core)
    flames = [
        ((0.0, 0.0, 0.16),  0.52, 1.65, 0.18, P["flame_out"]),
        ((0.36, 0.18, 0.14), 0.34, 1.20, -0.22, P["flame_out"]),
        ((-0.34, -0.20, 0.14), 0.36, 1.28, 0.25, P["flame_out"]),
        ((0.12, -0.28, 0.16), 0.30, 1.10, -0.15, P["flame_mid"]),
        ((-0.18, 0.24, 0.16), 0.28, 1.05, 0.18, P["flame_mid"]),
        ((0.02, 0.02, 0.18), 0.28, 1.18, 0.08, P["flame_core"]),
    ]
    for fi, ((fx, fy, fz), fr, fh, lean, fmat) in enumerate(flames):
        pts = [
            ((fx, fy, fz), fr * 0.72),
            ((fx + lean * 0.25, fy - lean * 0.15, fz + fh * 0.32), fr),
            ((fx - lean * 0.18, fy + lean * 0.22, fz + fh * 0.68), fr * 0.56),
            ((fx + lean * 0.32, fy + lean * 0.10, fz + fh), 0.02),
        ]
        add_tube(f"al_fl_{fi}", pts, segs=8, mat=fmat, parent=root)
    # Rising billowing sculpted smoke plumes drifting gently up!
    smokes = [
        ((0.08, 0.05, 2.25), 0.36, (1.1, 1.0, 0.85), P["smoke"], 31),
        ((-0.18, 0.16, 2.85), 0.48, (1.2, 1.1, 0.80), P["smoke_lt"], 32),
        ((0.14, 0.26, 3.45), 0.58, (1.3, 1.15, 0.78), P["smoke_lt"], 33),
    ]
    for si, (sloc, sr, ssc, smat, sd) in enumerate(smokes):
        add_rock(f"al_smk_{si}", sr, ssc, sloc, sd, smat, root, subdiv=2, smooth=True)
    return root


# =====================================================================
# 4. API UNGGUN (Stone-Ringed Survival Campfire & Tripod Cooking Pot!)
# For Penjaga Rimba! Replaces vertical bamboo obor torch!
# =====================================================================
def build_api_unggun(P, loc=(0, 0, 0)):
    root = make_root("api_unggun", loc)
    # Ring of 10 river cobble stones
    for k in range(10):
        a = k / 10.0 * math.tau
        add_rock(f"au_rk_{k}", 0.18, (1.1, 0.9, 0.75), (math.cos(a) * 0.62, math.sin(a) * 0.62, 0.10), 40 + k, P["stone"], root, subdiv=1)
    # Ash bed & crossed split firewood logs + warm hearth flames
    add_cyl("au_ember", 0.48, 0.44, 0.10, segs=12, loc=(0, 0, 0.05), mat=P["ember"], parent=root)
    for k in range(4):
        a = k / 4.0 * math.tau + 0.3
        add_cyl(f"au_log_{k}", 0.065, 0.055, 0.86, segs=7, loc=(math.cos(a) * 0.16, math.sin(a) * 0.16, 0.16),
                rot=(0.45, math.pi * 0.5, a), mat=P["bark"], parent=root)
    add_lathe("au_fl1", [(0.0, 0), (0.24, 0.12), (0.20, 0.34), (0.08, 0.58), (0.0, 0.74)], segs=10, loc=(0, 0, 0.14), mat=P["flame_out"], parent=root)
    add_lathe("au_fl2", [(0.0, 0), (0.14, 0.10), (0.10, 0.28), (0.0, 0.48)], segs=8, loc=(0.04, -0.03, 0.16), mat=P["flame_core"], parent=root)
    # Rustic wooden cooking tripod + hanging blackened iron camp kettle!
    for k in range(3):
        a = k / 3.0 * math.tau + 0.2
        add_tube(f"au_leg_{k}", [((math.cos(a) * 0.88, math.sin(a) * 0.88, -0.06), 0.042), ((0, 0, 1.56), 0.032)], segs=6, mat=P["wood_dk"], parent=root)
    add_cyl("au_chain", 0.015, 0.015, 0.68, segs=5, loc=(0, 0, 1.18), mat=P["iron"], parent=root)
    add_lathe("au_pot", [(0.16, 0.62), (0.25, 0.72), (0.25, 0.88), (0.20, 0.94), (0.18, 0.96)], segs=14, mat=P["iron"], parent=root)
    return root


# =====================================================================
# 5. KAYU TUMBANG (Mossy Fallen Rainforest Timber Log with Fungi!)
# For Penjaga Rimba! Replaces vertical standing pohon_mati!
# =====================================================================
def build_kayu_tumbang(P, loc=(0, 0, 0)):
    root = make_root("kayu_tumbang", loc)
    # Main fallen curved rainforest log lying naturally along X (-1.35..+1.35m)
    add_tube("kt_main", [
        ((-1.35, -0.06, 0.22), 0.25),
        ((-0.65,  0.04, 0.24), 0.23),
        (( 0.15,  0.08, 0.21), 0.21),
        (( 0.85, -0.02, 0.19), 0.18),
        (( 1.38, -0.10, 0.17), 0.15),
    ], segs=10, mat=P["bark"], parent=root)
    # Pale fresh cut/splintered wood end-grain discs
    add_cyl("kt_end_l", 0.22, 0.22, 0.03, segs=10, loc=(-1.36, -0.06, 0.22), rot=(0, math.pi * 0.5, 0), mat=P["bark_inner"], parent=root)
    add_cyl("kt_end_r", 0.14, 0.14, 0.03, segs=10, loc=( 1.39, -0.10, 0.17), rot=(0, math.pi * 0.5, 0), mat=P["bark_inner"], parent=root)
    # Broken side branches + second smaller fallen branch beside it
    add_tube("kt_br1", [((-0.35, 0.10, 0.28), 0.10), ((-0.15, 0.62, 0.55), 0.055), ((0.02, 0.92, 0.72), 0.025)], segs=7, mat=P["bark"], parent=root)
    add_tube("kt_br2", [((0.45, -0.06, 0.24), 0.08), ((0.72, -0.52, 0.42), 0.04)], segs=6, mat=P["bark"], parent=root)
    add_tube("kt_sub", [((-0.72, -0.46, 0.10), 0.10), ((0.18, -0.54, 0.09), 0.085), ((0.84, -0.44, 0.08), 0.06)], segs=7, mat=P["bark"], parent=root)
    # Lush green forest moss cushions & shelf fungi (jamur kayu)!
    add_rock("kt_moss1", 0.24, (1.5, 0.9, 0.32), (-0.42, 0.04, 0.44), 51, P["stone_moss"], root, subdiv=1)
    add_rock("kt_moss2", 0.20, (1.3, 0.8, 0.30), ( 0.55, 0.02, 0.38), 52, P["stone_moss"], root, subdiv=1)
    for mi, (mx, my, mz) in enumerate([(-0.85, -0.22, 0.26), (-0.72, -0.24, 0.32), (0.28, 0.22, 0.24)]):
        add_sphere(f"kt_mush_{mi}", 0.09, segs=8, rings=5, scale=(1.2, 0.9, 0.32), loc=(mx, my, mz), mat=P["mushroom"], parent=root)
    return root


# =====================================================================
# 6. WAJAN GORENGAN (Indonesian Street Fritter Stall Cart & Sizzling Wok!)
# For Warung Tycoon! Replaces bamboo obor torch!
# =====================================================================
def build_wajan_gorengan(P, loc=(0, 0, 0)):
    root = make_root("wajan_gorengan", loc)
    # Wooden frying counter & frame (1.9m x 0.9m)
    add_box("wg_cab", (1.85, 0.85, 0.86), loc=(0, 0, 0.48), mat=P["wood"], parent=root, bevel=0.02)
    add_box("wg_trim", (1.92, 0.92, 0.08), loc=(0, 0, 0.92), mat=P["wood_dk"], parent=root, bevel=0.015)
    add_box("wg_front", (1.72, 0.05, 0.42), loc=(0, -0.44, 0.54), mat=P["orange"], parent=root, bevel=0.01)
    # Giant seasoned black cast-iron Wajan wok on right side + glowing stove flame underneath!
    wx = 0.42
    add_cyl("wg_stove", 0.26, 0.28, 0.16, segs=12, loc=(wx, 0, 1.00), mat=P["iron"], parent=root)
    add_cyl("wg_flame", 0.18, 0.20, 0.08, segs=10, loc=(wx, 0, 1.08), mat=P["flame_mid"], parent=root)
    add_lathe("wg_wok", [
        (0.0, 1.06), (0.20, 1.09), (0.36, 1.18), (0.44, 1.32), (0.42, 1.33), (0.34, 1.20), (0.18, 1.12), (0.0, 1.10)
    ], segs=18, loc=(wx, 0, 0), mat=P["iron"], parent=root)
    # Shimmering golden cooking oil + frying banana/tofu fritters inside wok!
    add_cyl("wg_oil", 0.35, 0.35, 0.03, segs=16, loc=(wx, 0, 1.22), mat=P["oil_gold"], parent=root)
    for fi, (fx, fy) in enumerate([(-0.12, -0.06), (0.10, 0.08), (-0.02, 0.14), (0.14, -0.10)]):
        add_sphere(f"wg_fry_{fi}", 0.075, segs=8, rings=6, scale=(1.35, 0.85, 0.55), loc=(wx + fx, fy, 1.24), mat=P["gorengan"], parent=root)
    # Wire strainer handle (serok) resting on wok rim
    add_cyl("wg_serok", 0.014, 0.014, 0.48, segs=6, loc=(wx + 0.38, -0.10, 1.38), rot=(0, 0.95, 0), mat=P["steel"], parent=root)

    # Glass Gorengan display case on left side packed with stacked golden fritters!
    gx = -0.44
    add_box("wg_gtop", (0.82, 0.72, 0.05), loc=(gx, 0, 1.62), mat=P["wood_dk"], parent=root)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(f"wg_gp_{sx}_{sy}", (0.04, 0.04, 0.66), loc=(gx + sx * 0.38, sy * 0.33, 1.29), mat=P["wood_dk"], parent=root)
    add_box("wg_glass_f", (0.76, 0.02, 0.62), loc=(gx, -0.34, 1.29), mat=P["glass"], parent=root)
    add_box("wg_shelf", (0.72, 0.60, 0.03), loc=(gx, 0, 1.28), mat=P["steel"], parent=root)
    for row_z in (1.02, 1.34):
        for k in range(5):
            add_sphere(f"wg_snack_{row_z:.1f}_{k}", 0.08, segs=7, rings=5, scale=(1.3, 0.85, 0.65),
                       loc=(gx - 0.24 + k * 0.12, -0.08 + (k % 2) * 0.14, row_z), mat=P["gorengan"], parent=root)

    # Colorful striped Indonesian street-vendor parasol umbrella overhead!
    add_cyl("wg_upole", 0.03, 0.03, 2.38, segs=8, loc=(0, 0.36, 1.35), mat=P["steel"], parent=root)
    add_lathe("wg_umb", [(1.45, 2.18), (1.05, 2.42), (0.48, 2.58), (0.0, 2.66)], segs=12, loc=(0, 0.10, 0), mat=P["red"], parent=root, smooth=False)
    add_lathe("wg_umb_trim", [(1.48, 2.14), (1.46, 2.20), (1.38, 2.24)], segs=12, loc=(0, 0.10, 0), mat=P["yellow"], parent=root, smooth=False)
    return root


# =====================================================================
# 7. PECAHAN PUSAKA (Glowing Golden Heirloom Keris Shard on Carved Altar!)
# For Legenda Nusantara! Replaces flat petunjuk!
# =====================================================================
def build_pecahan_pusaka(P, loc=(0, 0, 0)):
    root = make_root("pecahan_pusaka", loc)
    # Carved ancient andesite stone relic pedestal
    add_cyl("pp_base", 0.52, 0.44, 0.28, segs=8, loc=(0, 0, 0.10), mat=P["stone_dk"], parent=root, smooth=False)
    add_cyl("pp_ped", 0.30, 0.36, 0.56, segs=8, loc=(0, 0, 0.52), mat=P["stone"], parent=root, smooth=False)
    # Glowing golden aura ring around the pedestal
    add_cyl("pp_ring", 0.58, 0.58, 0.05, segs=20, loc=(0, 0, 0.04), mat=P["gold_glow"], parent=root)
    # Mystical floating wavy-bladed Keris Pusaka shard (classic Indonesian luk waves!)
    bm = bmesh.new()
    segs_k = 10
    rings = []
    for i in range(segs_k + 1):
        t = i / segs_k
        z = 0.95 + t * 0.78
        wave_x = math.sin(t * math.pi * 3.0) * 0.065 * (1.0 - t * 0.4)
        w = 0.11 * (1.0 - t * 0.82)
        thick = 0.024 * (1.0 - t * 0.65)
        if i == segs_k:
            rings.append([bm.verts.new((wave_x, 0, z))])
        else:
            rings.append([
                bm.verts.new((wave_x - w, 0, z)),
                bm.verts.new((wave_x, -thick, z)),
                bm.verts.new((wave_x + w, 0, z)),
                bm.verts.new((wave_x,  thick, z)),
            ])
    for i in range(segs_k - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(4):
            s2 = (s + 1) % 4
            bm.faces.new((r0[s], r0[s2], r1[s2], r1[s]))
    for s in range(4):
        bm.faces.new((rings[segs_k - 1][s], rings[segs_k - 1][(s + 1) % 4], rings[segs_k][0]))
    bm.faces.new(list(reversed(rings[0])))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("pp_blade", bm, mat=P["keris_blade"], smooth=False, parent=root)
    # Ornate golden Keris crossguard (ganja) & hilt
    add_box("pp_guard", (0.26, 0.06, 0.07), loc=(0.02, 0, 0.94), rot=(0, 0.18, 0), mat=P["gold_glow"], parent=root, bevel=0.015)
    add_cyl("pp_hilt", 0.036, 0.045, 0.18, segs=8, loc=(0, 0, 0.82), rot=(0, -0.22, 0), mat=P["gold"], parent=root)
    return root


# =====================================================================
# 8. PETUNJUK (Antique Rolled Parchment Clue Scroll + Wax Seal!)
# Replaces flat rectangle in Malam Jumat!
# =====================================================================
def build_petunjuk(P, loc=(0, 0, 0)):
    root = make_root("petunjuk", loc)
    # Soft glowing discovery base glint + rolled parchment scroll with wooden dowels & red wax seal
    add_cyl("pt_glow", 0.34, 0.34, 0.02, segs=16, loc=(0, 0, 0.02), mat=P["gold_glow"], parent=root)
    add_box("pt_sheet", (0.44, 0.56, 0.025), loc=(0, 0, 0.42), rot=(0.24, 0, 0), mat=P["parchment"], parent=root, bevel=0.008)
    for sy in (-0.27, 0.27):
        add_cyl(f"pt_roll_{sy:.1f}", 0.042, 0.042, 0.48, segs=10, loc=(0, sy, 0.42 + sy * 0.24), rot=(0, math.pi * 0.5, 0), mat=P["parchment"], parent=root)
        add_cyl(f"pt_end_{sy:.1f}", 0.026, 0.026, 0.56, segs=8, loc=(0, sy, 0.42 + sy * 0.24), rot=(0, math.pi * 0.5, 0), mat=P["wood_dk"], parent=root)
    add_cyl("pt_seal", 0.055, 0.055, 0.028, segs=12, loc=(0.08, -0.10, 0.42), rot=(0.24, 0, 0), mat=P["red"], parent=root)
    return root


# =====================================================================
# 9. BOLA (Paneled Classic Soccer / Kampung Football!)
# =====================================================================
def build_bola(P, loc=(0, 0, 0)):
    root = make_root("bola", loc)
    add_sphere("bl_core", 0.22, segs=18, rings=12, loc=(0, 0, 0.22), mat=P["white"], parent=root)
    # Classic embossed black pentagon spots distributed via icosahedron vertices!
    phi = (1.0 + math.sqrt(5.0)) * 0.5
    dirs = [
        (0, 1, phi), (0, -1, phi), (0, 1, -phi), (0, -1, -phi),
        (1, phi, 0), (-1, phi, 0), (1, -phi, 0), (-1, -phi, 0),
        (phi, 0, 1), (-phi, 0, 1), (phi, 0, -1), (-phi, 0, -1),
    ]
    for di, d in enumerate(dirs):
        v = Vector(d).normalized()
        rot = Vector((0, 0, 1)).rotation_difference(v).to_euler()
        add_cyl(f"bl_p_{di}", 0.065, 0.058, 0.024, segs=5, loc=(v.x * 0.214, v.y * 0.214, 0.22 + v.z * 0.214),
                rot=rot, mat=P["rubber"], parent=root, smooth=False)
    return root


# =====================================================================
# 10. LAMPU PASAR MALAM (Festive Indonesian Night Market String-Light Arch!)
# For Pendekar Jalanan!
# =====================================================================
def build_lampu_pasar_malam(P, loc=(0, 0, 0)):
    root = make_root("lampu_pasar_malam", loc)
    span = 9.0
    for sx in (-1, 1):
        px = sx * (span * 0.5)
        add_cyl(f"lpm_p_{sx}", 0.06, 0.05, 4.4, segs=8, loc=(px, 0, 2.15), mat=P["bamboo"], parent=root)
        add_cyl(f"lpm_b_{sx}", 0.16, 0.14, 0.35, segs=8, loc=(px, 0, 0.12), mat=P["stone_dk"], parent=root)
    # Catenary sagging cable + 9 vibrant glowing Pasar Malam carnival bulbs!
    bulbs = [P["bulb_warm"], P["bulb_red"], P["bulb_cyan"], P["bulb_green"]]
    pts = []
    segs = 10
    for i in range(segs + 1):
        u = i / segs
        x = -span * 0.5 + u * span
        sag = math.sin(u * math.pi) * 0.72
        z = 4.25 - sag
        pts.append(((x, 0, z), 0.018))
        if 0 < i < segs:
            add_cyl(f"lpm_sock_{i}", 0.025, 0.025, 0.08, segs=6, loc=(x, 0, z - 0.05), mat=P["rubber"], parent=root)
            add_sphere(f"lpm_bulb_{i}", 0.105, segs=10, rings=8, loc=(x, 0, z - 0.16), mat=bulbs[i % len(bulbs)], parent=root)
    add_tube("lpm_wire", pts, segs=6, mat=P["rubber"], parent=root)
    return root


# =====================================================================
# 11. LAPAK PASAR MALAM (Vibrant Night-Market Martabak / Snack Tent Stall!)
# For Pendekar Jalanan!
# =====================================================================
def build_lapak_pasar_malam(P, loc=(0, 0, 0)):
    root = make_root("lapak_pasar_malam", loc)
    # Colorful market stall counter + martabak griddle & topping jars
    add_box("lm_cnt", (3.2, 0.95, 0.92), loc=(0, -0.35, 0.46), mat=P["blue"], parent=root, bevel=0.02)
    add_box("lm_top", (3.35, 1.05, 0.07), loc=(0, -0.35, 0.95), mat=P["wood"], parent=root, bevel=0.015)
    add_box("lm_skirt", (3.24, 0.04, 0.28), loc=(0, -0.84, 0.76), mat=P["yellow"], parent=root)
    # Round cast-iron martabak griddle pan + chocolate/cheese jars
    add_cyl("lm_pan", 0.34, 0.36, 0.10, segs=16, loc=(-0.75, -0.35, 1.03), mat=P["iron"], parent=root)
    add_cyl("lm_martabak", 0.30, 0.30, 0.04, segs=16, loc=(-0.75, -0.35, 1.08), mat=P["gorengan"], parent=root)
    for ji, (jx, jmat) in enumerate([(0.35, "red"), (0.62, "yellow"), (0.88, "blue"), (1.14, "white")]):
        add_cyl(f"lm_jar_{ji}", 0.08, 0.08, 0.24, segs=10, loc=(jx, -0.45, 1.10), mat=P[jmat], parent=root)
    # 4 corner steel tent poles + striped blue-and-yellow carnival tent canopy + warm hanging bulb!
    for sx in (-1.65, 1.65):
        for sy in (-0.95, 1.15):
            add_cyl(f"lm_p_{sx:.1f}_{sy:.1f}", 0.035, 0.035, 2.65, segs=8, loc=(sx, sy, 1.32), mat=P["steel"], parent=root)
    add_box("lm_roof", (3.85, 2.65, 0.10), loc=(0, 0.10, 2.75), rot=(0.14, 0, 0), mat=P["blue"], parent=root, bevel=0.02)
    for si in range(4):
        add_box(f"lm_st_{si}", (0.45, 2.68, 0.12), loc=(-1.35 + si * 0.90, 0.10, 2.76), rot=(0.14, 0, 0), mat=P["yellow"], parent=root)
    add_box("lm_val", (3.85, 0.06, 0.32), loc=(0, -1.20, 2.48), mat=P["red"], parent=root)
    add_sphere("lm_bulb", 0.11, segs=10, rings=8, loc=(0, -0.42, 2.34), mat=P["bulb_warm"], parent=root)
    return root


# =====================================================================
# 12. PATUNG SILAT (Traditional Woven-Rattan Pencak Silat Training Dummy!)
# For Pendekar Jalanan!
# =====================================================================
def build_patung_silat(P, loc=(0, 0, 0)):
    root = make_root("patung_silat", loc)
    # Heavy teak cross base
    add_box("ps_bx", (1.20, 0.20, 0.14), loc=(0, 0, 0.07), mat=P["wood_dk"], parent=root, bevel=0.02)
    add_box("ps_by", (0.20, 1.20, 0.14), loc=(0, 0, 0.07), mat=P["wood_dk"], parent=root, bevel=0.02)
    add_cyl("ps_post", 0.13, 0.12, 1.82, segs=12, loc=(0, 0, 0.98), mat=P["wood"], parent=root)
    # Woven rattan rope strike pads wrapped around torso & head zones
    for rz in (0.85, 1.25, 1.62):
        add_cyl(f"ps_pad_{rz:.1f}", 0.155, 0.155, 0.24, segs=14, loc=(0, 0, rz), mat=P["rattan"], parent=root)
    # Angled wooden silat blocking arms!
    add_cyl("ps_arm1", 0.042, 0.036, 0.62, segs=8, loc=(-0.18, -0.26, 1.32), rot=(1.25, 0, 0.35), mat=P["wood_dk"], parent=root)
    add_cyl("ps_arm2", 0.042, 0.036, 0.62, segs=8, loc=( 0.18, -0.26, 1.22), rot=(1.25, 0, -0.35), mat=P["wood_dk"], parent=root)
    add_cyl("ps_leg",  0.048, 0.042, 0.56, segs=8, loc=( 0.00, -0.26, 0.62), rot=(1.05, 0, 0), mat=P["wood_dk"], parent=root)
    return root


# =====================================================================
# 13. PEMBATAS BALAP (Racing Tire Stack Barrier & Traffic Cone!)
# For Angkot Racing!
# =====================================================================
def build_pembatas_balap(P, loc=(0, 0, 0)):
    root = make_root("pembatas_balap", loc)
    # 3 stacked red-and-white painted racing barrier tires
    for k, (tx, ty) in enumerate([(-0.68, 0), (0.0, 0), (0.68, 0)]):
        for tier in range(2):
            mat_t = P["red"] if (k + tier) % 2 == 0 else P["white"]
            add_lathe(f"pb_t_{k}_{tier}", [
                (0.18, 0.02), (0.34, 0.00), (0.36, 0.14), (0.34, 0.28), (0.18, 0.26)
            ], segs=14, loc=(tx, ty, tier * 0.27), mat=mat_t, parent=root, cap_bottom=False, cap_top=False)
    # Bright orange reflective traffic cone beside tires
    add_box("pb_cb", (0.38, 0.38, 0.06), loc=(1.32, 0, 0.03), mat=P["rubber"], parent=root, bevel=0.01)
    add_cyl("pb_cc", 0.15, 0.03, 0.64, segs=12, loc=(1.32, 0, 0.36), mat=P["orange"], parent=root)
    add_cyl("pb_cs", 0.105, 0.08, 0.14, segs=12, loc=(1.32, 0, 0.42), mat=P["white"], parent=root)
    return root


# =====================================================================
# 14. LAHAN BANGUN (Marked Sky-Kingdom Builder's Construction Plot!)
# For Kerajaan Langit! Replaces papan_info on empty plots!
# =====================================================================
def build_lahan_bangun(P, loc=(0, 0, 0)):
    root = make_root("lahan_bangun", loc)
    hw, hd = 2.2, 2.2
    # 4 carved corner timber stakes with gold caps & taut rope perimeter!
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_cyl(f"lb_st_{sx}_{sy}", 0.065, 0.055, 0.92, segs=8, loc=(sx * hw, sy * hd, 0.40), mat=P["wood_dk"], parent=root)
            add_sphere(f"lb_cp_{sx}_{sy}", 0.075, segs=8, rings=6, loc=(sx * hw, sy * hd, 0.88), mat=P["gold"], parent=root)
    for sy in (-hd, hd):
        add_cyl(f"lb_rx_{sy:.1f}", 0.018, 0.018, hw * 2, segs=5, loc=(0, sy, 0.68), rot=(0, math.pi * 0.5, 0), mat=P["rope"], parent=root)
    for sx in (-hw, hw):
        add_cyl(f"lb_ry_{sx:.1f}", 0.018, 0.018, hd * 2, segs=5, loc=(sx, 0, 0.68), rot=(math.pi * 0.5, 0, 0), mat=P["rope"], parent=root)
    # Central architectural blueprint lectern stand
    add_cyl("lb_ped", 0.08, 0.065, 1.15, segs=8, loc=(0, 0, 0.56), mat=P["wood"], parent=root)
    add_box("lb_board", (0.92, 0.66, 0.06), loc=(0, 0, 1.18), rot=(0.45, 0, 0), mat=P["wood_dk"], parent=root, bevel=0.012)
    add_box("lb_plan", (0.78, 0.52, 0.025), loc=(0, -0.01, 1.22), rot=(0.45, 0, 0), mat=P["blueprint"], parent=root)
    add_box("lb_grid", (0.58, 0.34, 0.015), loc=(0, -0.015, 1.24), rot=(0.45, 0, 0), mat=P["white"], parent=root)
    return root


# =====================================================================
# 15. PAKIS HUTAN (Lush Tropical Rainforest Fern Cluster!)
# For Penjaga Rimba & Legenda Nusantara!
# =====================================================================
def build_pakis_hutan(P, loc=(0, 0, 0)):
    root = make_root("pakis_hutan", loc)
    add_rock("pk_root", 0.24, (1.2, 1.2, 0.55), (0, 0, 0.06), 88, P["mud"], root, subdiv=1)
    bm_hi = bmesh.new()
    bm_lo = bmesh.new()
    for fi in range(10):
        a = fi / 10.0 * math.tau + (fi % 2) * 0.14
        ca, sa = math.cos(a), math.sin(a)
        side = Vector((-sa, ca, 0))
        dxy = Vector((ca, sa, 0))
        length = 1.05 if fi % 2 == 0 else 0.78
        pitch_h = 0.62 if fi % 2 == 0 else 0.85
        bm_cur = bm_hi if fi % 2 == 0 else bm_lo
        segs = 6
        for i in range(segs):
            t0, t1 = i / segs, (i + 1) / segs
            p0 = dxy * (t0 * length) + Vector((0, 0, 0.10 + math.sin(t0 * math.pi * 0.72) * pitch_h - (t0 ** 2.2) * 0.28))
            p1 = dxy * (t1 * length) + Vector((0, 0, 0.10 + math.sin(t1 * math.pi * 0.72) * pitch_h - (t1 ** 2.2) * 0.28))
            w0 = math.sin(t0 * math.pi) * 0.20 + 0.03
            w1 = math.sin(t1 * math.pi) * 0.20 + 0.02
            v0 = bm_cur.verts.new(p0 - side * w0 + Vector((0, 0, 0.008)))
            v1 = bm_cur.verts.new(p0 + side * w0 + Vector((0, 0, 0.008)))
            v2 = bm_cur.verts.new(p1 + side * w1 + Vector((0, 0, 0.008)))
            v3 = bm_cur.verts.new(p1 - side * w1 + Vector((0, 0, 0.008)))
            bm_cur.faces.new((v0, v1, v2, v3))
            v0b = bm_cur.verts.new(p0 - side * w0 - Vector((0, 0, 0.008)))
            v1b = bm_cur.verts.new(p0 + side * w0 - Vector((0, 0, 0.008)))
            v2b = bm_cur.verts.new(p1 + side * w1 - Vector((0, 0, 0.008)))
            v3b = bm_cur.verts.new(p1 - side * w1 - Vector((0, 0, 0.008)))
            bm_cur.faces.new((v3b, v2b, v1b, v0b))
    bmesh.ops.recalc_face_normals(bm_hi, faces=bm_hi.faces)
    bmesh.ops.recalc_face_normals(bm_lo, faces=bm_lo.faces)
    create_obj("pk_fronds_hi", bm_hi, mat=P["leaf_bright"], smooth=False, parent=root)
    create_obj("pk_fronds_lo", bm_lo, mat=P["leaf_mid"], smooth=False, parent=root)
    return root


# =====================================================================
# 16. ANGKOT BALAP (Sporty Tint-Ready Racing Angkot with Spoiler & Crisp Dark Glass/Tires!)
# White neutral base paint so every AI racer's livery tint looks vibrant while tires stay deep matte black!
# =====================================================================
def build_angkot_balap(P, loc=(0, 0, 0)):
    root = make_root("angkot_balap", loc)
    # Neutral white paint body -> multiplies cleanly by each racer's livery color (Yellow, Emerald, Crimson, Sky, Orange)!
    add_box("ab_lower", (1.88, 4.34, 0.72), loc=(0, 0, 0.72), mat=P["white"], parent=root, bevel=0.06, bevel_segs=2)
    bm = bmesh.new()
    pts_b = [(-0.92, -2.10, 1.06), (0.92, -2.10, 1.06), (0.92, 2.10, 1.06), (-0.92, 2.10, 1.06)]
    pts_t = [(-0.78, -1.52, 1.84), (0.78, -1.52, 1.84), (0.80, 1.96, 1.84), (-0.80, 1.96, 1.84)]
    vb = [bm.verts.new(p) for p in pts_b]
    vt = [bm.verts.new(p) for p in pts_t]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((vb[i], vb[j], vt[j], vt[i]))
    bm.faces.new(vt); bm.faces.new(list(reversed(vb)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("ab_cabin", bm, mat=P["white"], parent=root, bevel=0.07, bevel_segs=2)

    # Twin sporty racing stripes down the center & crisp dark race number panels
    add_box("ab_stripe_c", (0.34, 3.60, 0.04), loc=(0, 0.15, 1.86), mat=P["rubber"], parent=root)
    add_box("ab_skirt", (1.94, 4.40, 0.14), loc=(0, 0, 0.44), mat=P["rubber"], parent=root, bevel=0.02)
    # Sporty rear rooftop wing spoiler!
    for sx in (-0.64, 0.64):
        add_box(f"ab_sp_st_{sx:.1f}", (0.08, 0.22, 0.26), loc=(sx, 1.82, 1.95), mat=P["rubber"], parent=root)
    add_box("ab_spoiler", (1.76, 0.34, 0.08), loc=(0, 1.90, 2.10), rot=(-0.18, 0, 0), mat=P["rubber"], parent=root, bevel=0.02)

    # Deep dark tinted racing windows (stays sleek dark even under livery tint!)
    add_box("ab_wind", (1.46, 0.06, 0.68), loc=(0, -1.78, 1.46), rot=(-0.56, 0, 0), mat=P["glass_tint"], parent=root, bevel=0.015)
    add_box("ab_rear", (1.42, 0.06, 0.56), loc=(0, 2.05, 1.48), rot=(0.14, 0, 0), mat=P["glass_tint"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_box(f"ab_sw1_{sx}", (0.06, 1.05, 0.52), loc=(sx * 0.87, -0.95, 1.46), rot=(0, sx * 0.12, 0), mat=P["glass_tint"], parent=root)
        add_box(f"ab_sw2_{sx}", (0.06, 2.05, 0.52), loc=(sx * 0.87, 0.78, 1.46), rot=(0, sx * 0.12, 0), mat=P["glass_tint"], parent=root)
        add_cyl(f"ab_hl_{sx}", 0.13, 0.13, 0.08, segs=12, loc=(sx * 0.66, -2.16, 0.76), rot=(math.pi * 0.5, 0, 0), mat=P["bulb_warm"], parent=root)
        add_box(f"ab_tl_{sx}", (0.22, 0.06, 0.26), loc=(sx * 0.74, 2.18, 0.74), mat=P["tail_red"], parent=root)
    add_box("ab_grille", (1.08, 0.08, 0.24), loc=(0, -2.16, 0.74), mat=P["rubber"], parent=root)
    add_box("ab_sign", (0.78, 0.14, 0.22), loc=(0, -1.32, 1.96), mat=P["bulb_warm"], parent=root, bevel=0.015)

    # 4 Deep Matte-Black Racing Wheels with bright metallic rims
    for sx in (-1, 1):
        for sy, wy in ((-1, -1.34), (1, 1.32)):
            add_cyl(f"ab_tire_{sx}_{sy}", 0.36, 0.36, 0.24, segs=18, loc=(sx * 0.88, wy, 0.36), rot=(0, math.pi * 0.5, 0), mat=P["rubber"], parent=root)
            add_cyl(f"ab_rim_{sx}_{sy}", 0.21, 0.21, 0.26, segs=14, loc=(sx * 0.88, wy, 0.36), rot=(0, math.pi * 0.5, 0), mat=P["steel"], parent=root)
    return root


def main():
    ensure_scene("Akamsi_SixGames_Props")
    P = make_prop_mats()

    builders = [
        ("sawah",             build_sawah,             (0, 0, 0),     1.2),
        ("kolam",             build_kolam,             (10, 0, 0),    1.6),
        ("api_liar",          build_api_liar,          (18, 0, 0),    1.2),
        ("api_unggun",        build_api_unggun,        (22, 0, 0),    1.0),
        ("kayu_tumbang",      build_kayu_tumbang,      (26, 0, 0),    1.0),
        ("wajan_gorengan",    build_wajan_gorengan,    (30, 0, 0),    1.2),
        ("pecahan_pusaka",    build_pecahan_pusaka,    (34, 0, 0),    1.0),
        ("petunjuk",          build_petunjuk,          (37, 0, 0),    0.8),
        ("bola",              build_bola,              (39, 0, 0),    0.6),
        ("lampu_pasar_malam", build_lampu_pasar_malam, (0, -10, 0),   1.8),
        ("lapak_pasar_malam", build_lapak_pasar_malam, (10, -10, 0),  1.6),
        ("patung_silat",      build_patung_silat,      (16, -10, 0),  1.0),
        ("pembatas_balap",    build_pembatas_balap,    (20, -10, 0),  1.0),
        ("lahan_bangun",      build_lahan_bangun,      (26, -10, 0),  1.2),
        ("pakis_hutan",       build_pakis_hutan,       (32, -10, 0),  0.9),
        ("angkot_balap",      build_angkot_balap,      (38, -10, 0),  1.6),
    ]

    for idx, (name, fn, loc, ao_d) in enumerate(builders):
        root = fn(P, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=True, ao_samples=12, ao_dist=ao_d, ao_strength=0.35,
            ground_ao=0.12, ground_ao_height=0.40, seed=700 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_six_games_props.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
