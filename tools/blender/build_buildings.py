import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Euler

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from akamsi_blender_lib import (
    PREFAB_DIR, BLEND_DIR, ensure_scene, make_mat, create_obj,
    add_box, add_cyl, add_sphere, add_lathe, add_prism_gable,
    add_tiled_slope, add_tiled_gable_roof, add_window, add_door,
    export_hierarchy_to_akmesh,
)


def make_palette():
    return {
        "stone":        make_mat("M_Stone",        (0.50, 0.49, 0.46), roughness=0.88, jitter=0.04),
        "stone_dark":   make_mat("M_StoneDark",    (0.32, 0.31, 0.30), roughness=0.90, jitter=0.045),
        "concrete":     make_mat("M_Concrete",     (0.76, 0.75, 0.72), roughness=0.84, jitter=0.025),
        "cream":        make_mat("M_Cream",        (0.93, 0.88, 0.77), roughness=0.80, jitter=0.022),
        "cream_dado":   make_mat("M_CreamDado",    (0.76, 0.72, 0.63), roughness=0.82, jitter=0.025),
        "white":        make_mat("M_White",        (0.94, 0.94, 0.92), roughness=0.72, jitter=0.015),
        "tile_terra":   make_mat("M_TileTerra",    (0.70, 0.31, 0.19), roughness=0.62, jitter=0.05),
        "tile_ridge":   make_mat("M_TileRidge",    (0.58, 0.24, 0.15), roughness=0.65, jitter=0.03),
        "tile_dark":    make_mat("M_TileDark",     (0.28, 0.21, 0.19), roughness=0.78, jitter=0.05),
        "wood":         make_mat("M_Wood",         (0.56, 0.38, 0.22), roughness=0.70, jitter=0.035),
        "wood_dark":    make_mat("M_WoodDark",     (0.32, 0.20, 0.12), roughness=0.74, jitter=0.035),
        "wood_teak":    make_mat("M_Teak",         (0.46, 0.27, 0.14), roughness=0.58, jitter=0.035),
        "wood_rotten":  make_mat("M_WoodRotten",   (0.26, 0.22, 0.18), roughness=0.88, jitter=0.05),
        "bamboo":       make_mat("M_Bamboo",       (0.68, 0.66, 0.34), roughness=0.55, jitter=0.04),
        "bamboo_dark":  make_mat("M_BambooDark",   (0.50, 0.46, 0.24), roughness=0.62, jitter=0.04),
        "rope":         make_mat("M_Rope",         (0.18, 0.15, 0.12), roughness=0.92, jitter=0.02),
        "teal":         make_mat("M_Teal",         (0.16, 0.52, 0.50), roughness=0.62, jitter=0.02),
        "teal_dark":    make_mat("M_TealDark",     (0.12, 0.38, 0.38), roughness=0.65, jitter=0.02),
        "red":          make_mat("M_Red",          (0.82, 0.17, 0.16), roughness=0.55, jitter=0.02),
        "red_emissive": make_mat("M_RedEmissive",  (0.90, 0.20, 0.18), roughness=0.35, emissive=0.45, jitter=0.0),
        "blue":         make_mat("M_Blue",         (0.15, 0.38, 0.74), roughness=0.50, jitter=0.015),
        "yellow":       make_mat("M_Yellow",       (0.96, 0.78, 0.18), roughness=0.48, jitter=0.015),
        "yellow_em":    make_mat("M_YellowEm",     (1.00, 0.84, 0.26), roughness=0.30, emissive=0.65, jitter=0.0),
        "green_leaf":   make_mat("M_Leaf",         (0.22, 0.46, 0.20), roughness=0.72, jitter=0.05),
        "vine_dark":    make_mat("M_VineDark",     (0.16, 0.26, 0.14), roughness=0.80, jitter=0.05),
        "glass":        make_mat("M_Glass",        (0.42, 0.62, 0.74), roughness=0.10, metallic=0.15, jitter=0.01),
        "glass_shop":   make_mat("M_GlassShop",    (0.58, 0.76, 0.84), roughness=0.08, metallic=0.12, jitter=0.01),
        "glass_dark":   make_mat("M_GlassDark",    (0.08, 0.10, 0.12), roughness=0.15, jitter=0.01),
        "glass_eerie":  make_mat("M_GlassEerie",   (0.92, 0.68, 0.30), roughness=0.25, emissive=0.55, jitter=0.0),
        "metal":        make_mat("M_Metal",        (0.62, 0.65, 0.69), roughness=0.28, metallic=0.75, jitter=0.015),
        "metal_dark":   make_mat("M_MetalDark",    (0.24, 0.26, 0.28), roughness=0.42, metallic=0.60, jitter=0.02),
        "brass":        make_mat("M_Brass",        (0.84, 0.68, 0.28), roughness=0.24, metallic=0.85, jitter=0.01),
        "lamp_warm":    make_mat("M_LampWarm",     (1.00, 0.86, 0.56), roughness=0.20, emissive=1.35, jitter=0.0),
        "lamp_white":   make_mat("M_LampWhite",    (0.98, 0.98, 0.94), roughness=0.20, emissive=1.05, jitter=0.0),
        "aged_plaster": make_mat("M_AgedPlaster",  (0.48, 0.48, 0.43), roughness=0.90, jitter=0.06),
        "aged_damp":    make_mat("M_AgedDamp",     (0.32, 0.34, 0.29), roughness=0.92, jitter=0.06),
        "black":        make_mat("M_Black",        (0.06, 0.06, 0.07), roughness=0.85, jitter=0.0),
        "orange":       make_mat("M_Orange",       (0.86, 0.44, 0.16), roughness=0.62, jitter=0.03),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


# =====================================================================
# 1. RUMAH KAMPUNG
# =====================================================================
def build_rumah_kampung(P, loc=(0, 0, 0)):
    root = make_root("rumah_kampung", loc)
    # Anchored stone plinth + front veranda deck
    add_box("rk_plinth", (6.5, 5.5, 0.58), loc=(0, -0.15, 0.04), mat=P["stone"], parent=root, bevel=0.03)
    add_box("rk_veranda_floor", (6.3, 1.3, 0.10), loc=(0, -2.55, 0.34), mat=P["concrete"], parent=root, bevel=0.015)
    # Front steps
    add_box("rk_step1", (1.8, 0.45, 0.18), loc=(0, -3.10, 0.09), mat=P["stone"], parent=root, bevel=0.015)
    add_box("rk_step2", (1.5, 0.35, 0.16), loc=(0, -2.90, 0.24), mat=P["concrete"], parent=root, bevel=0.015)

    # Main plastered house body
    add_box("rk_wall", (6.0, 4.4, 2.82), loc=(0, 0.25, 1.72), mat=P["cream"], parent=root, bevel=0.02)
    # Lower painted dado band
    add_box("rk_dado", (6.08, 4.48, 0.72), loc=(0, 0.25, 0.68), mat=P["cream_dado"], parent=root, bevel=0.015)
    # Top cornice band
    add_box("rk_cornice", (6.18, 4.58, 0.14), loc=(0, 0.25, 3.08), mat=P["white"], parent=root, bevel=0.015)
    # Corner pilasters
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(f"rk_pil_{sx}_{sy}", (0.24, 0.24, 2.86), loc=(sx * 2.96, 0.25 + sy * 2.16, 1.74), mat=P["white"], parent=root, bevel=0.015)

    # Gable triangles (gunungan) + slatted wooden vents
    add_prism_gable("rk_gable", 5.96, 4.38, 1.62, loc=(0, 0.25, 3.12), mat=P["cream"], parent=root)
    for sx in (-1, 1):
        add_box(f"rk_vent_{sx}", (0.10, 0.90, 0.42), loc=(sx * 2.98, 0.25, 3.62), mat=P["wood_dark"], parent=root, bevel=0.01)
        for k in range(3):
            add_box(f"rk_vl_{sx}_{k}", (0.14, 0.78, 0.05), loc=(sx * 2.98, 0.25, 3.48 + k * 0.13), mat=P["wood"], parent=root)

    # Corrugated terracotta clay-tile gable roof (genteng)
    add_tiled_gable_roof("rk_roof", 7.05, 5.60, 1.72, 3.06, P["tile_terra"], P["tile_ridge"], P["teal"], root, tile_cols=22, tile_rows=7)
    # Move main roof to align with house body y=0.25
    for ch in root.children:
        if ch.name.startswith("rk_roof"):
            ch.location.y += 0.25

    # Veranda canopy overhang roof (tilted terracotta awning)
    add_tiled_slope("rk_porch_roof", 6.55, 1.65, 20, 4, tile_thick=0.05, mat=P["tile_terra"], parent=root,
                    loc=(0, -2.55, 2.82), rot=(0.24, 0, 0))
    add_box("rk_porch_fascia", (6.60, 0.07, 0.18), loc=(0, -3.32, 2.60), mat=P["teal"], parent=root, bevel=0.01)

    # Front veranda pillars + low porch wing walls
    for sx in (-1, 1):
        add_box(f"rk_col_base_{sx}", (0.34, 0.34, 0.55), loc=(sx * 2.75, -2.95, 0.62), mat=P["stone_dark"], parent=root, bevel=0.02)
        add_box(f"rk_col_{sx}", (0.20, 0.20, 1.72), loc=(sx * 2.75, -2.95, 1.68), mat=P["white"], parent=root, bevel=0.015)
        add_box(f"rk_col_cap_{sx}", (0.28, 0.28, 0.10), loc=(sx * 2.75, -2.95, 2.54), mat=P["teal"], parent=root, bevel=0.01)
        # Low porch divider rail
        add_box(f"rk_rail_{sx}", (1.75, 0.16, 0.52), loc=(sx * 1.85, -2.95, 0.62), mat=P["cream_dado"], parent=root, bevel=0.015)
        add_box(f"rk_railcap_{sx}", (1.82, 0.22, 0.06), loc=(sx * 1.85, -2.95, 0.90), mat=P["concrete"], parent=root, bevel=0.01)

    # Front door + windows + side windows
    add_door("rk_door", (0, -1.96, 0.35), 1.05, 2.02, P["wood_dark"], P["wood"], P["brass"], P["glass"], root, transom=True)
    add_window("rk_win_fl", (-1.82, -1.96, 1.65), 1.12, 1.08, P["wood_dark"], P["glass"], P["teal_dark"], P["concrete"], root, shutters=True, canopy=False)
    add_window("rk_win_fr", (1.82, -1.96, 1.65), 1.12, 1.08, P["wood_dark"], P["glass"], P["teal_dark"], P["concrete"], root, shutters=True, canopy=False)
    # Side windows
    add_window("rk_win_l", (-3.02, 0.25, 1.65), 1.05, 1.02, P["wood_dark"], P["glass"], P["teal_dark"], P["concrete"], root, rot_z=-math.pi * 0.5, shutters=True, canopy=True)
    add_window("rk_win_r", (3.02, 0.25, 1.65), 1.05, 1.02, P["wood_dark"], P["glass"], P["teal_dark"], P["concrete"], root, rot_z=math.pi * 0.5, shutters=True, canopy=True)

    # Porch wall lamp + potted plant
    add_box("rk_lamp_bk", (0.14, 0.08, 0.22), loc=(0.82, -2.00, 2.25), mat=P["metal_dark"], parent=root)
    add_sphere("rk_lamp_bulb", 0.09, segs=10, rings=8, loc=(0.82, -2.10, 2.25), mat=P["lamp_warm"], parent=root)
    add_cyl("rk_pot", 0.14, 0.20, 0.32, segs=12, loc=(-2.30, -2.60, 0.54), mat=P["tile_terra"], parent=root)
    add_sphere("rk_plant", 0.26, segs=10, rings=8, scale=(1.0, 1.0, 1.25), loc=(-2.30, -2.60, 0.88), mat=P["green_leaf"], parent=root)
    return root


# =====================================================================
# 2. RUMAH JOGLO (Traditional Javanese Pendopo Joglo)
# =====================================================================
def add_hipped_tiled_layer(prefix, bot_w, bot_d, top_w, top_d, z0, z1, tile_cols, tile_rows, mat_tile, mat_ridge, parent):
    """4-sided hipped terracotta roof layer (used for both lower penanggap & upper brunjung of Joglo)."""
    objs = []
    # Front (-Y) and Back (+Y) trapezoids, Left (-X) and Right (+X) trapezoids
    def add_trap_face(name, p0, p1, p2, p3, cols, rows):
        bm = bmesh.new()
        grid_t = []
        grid_b = []
        # Outward normal
        e1 = Vector(p1) - Vector(p0)
        e2 = Vector(p3) - Vector(p0)
        nrm = e1.cross(e2).normalized()
        for j in range(rows + 1):
            v = j / rows
            a = Vector(p0).lerp(Vector(p3), v)
            b = Vector(p1).lerp(Vector(p2), v)
            step = (j % 2) * 0.012
            rt, rb = [], []
            for i in range(cols + 1):
                u = i / cols
                pt = a.lerp(b, u)
                wave = math.sin(u * (cols * 0.5) * math.tau) * 0.028
                rt.append(bm.verts.new(pt + nrm * (0.045 + wave + step)))
                rb.append(bm.verts.new(pt - nrm * 0.035))
            grid_t.append(rt)
            grid_b.append(rb)
        for j in range(rows):
            for i in range(cols):
                bm.faces.new((grid_t[j][i], grid_t[j][i + 1], grid_t[j + 1][i + 1], grid_t[j + 1][i]))
                bm.faces.new((grid_b[j][i], grid_b[j + 1][i], grid_b[j + 1][i + 1], grid_b[j][i + 1]))
        for i in range(cols):
            bm.faces.new((grid_b[0][i], grid_b[0][i + 1], grid_t[0][i + 1], grid_t[0][i]))
            bm.faces.new((grid_t[rows][i], grid_t[rows][i + 1], grid_b[rows][i + 1], grid_b[rows][i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return create_obj(name, bm, mat=mat_tile, smooth=False, parent=parent)

    bw, bd = bot_w * 0.5, bot_d * 0.5
    tw, td = top_w * 0.5, top_d * 0.5
    b_fl = (-bw, -bd, z0)
    b_fr = (bw, -bd, z0)
    b_br = (bw, bd, z0)
    b_bl = (-bw, bd, z0)
    t_fl = (-tw, -td, z1)
    t_fr = (tw, -td, z1)
    t_br = (tw, td, z1)
    t_bl = (-tw, td, z1)

    objs.append(add_trap_face(f"{prefix}_f", b_fl, b_fr, t_fr, t_fl, tile_cols, tile_rows))
    objs.append(add_trap_face(f"{prefix}_b", b_br, b_bl, t_bl, t_br, tile_cols, tile_rows))
    objs.append(add_trap_face(f"{prefix}_l", b_bl, b_fl, t_fl, t_bl, tile_cols, tile_rows))
    objs.append(add_trap_face(f"{prefix}_r", b_fr, b_br, t_br, t_fr, tile_cols, tile_rows))

    # Corner hip ridges (jurai)
    for idx, (bp, tp) in enumerate([(b_fl, t_fl), (b_fr, t_fr), (b_br, t_br), (b_bl, t_bl)]):
        v0, v1 = Vector(bp), Vector(tp)
        mid = (v0 + v1) * 0.5 + Vector((0, 0, 0.06))
        d = v1 - v0
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        objs.append(add_cyl(f"{prefix}_hip_{idx}", 0.09, 0.08, d.length, segs=8, loc=mid, rot=q.to_euler(), mat=mat_ridge, parent=parent))
    return objs


def build_rumah_joglo(P, loc=(0, 0, 0)):
    root = make_root("rumah_joglo", loc)
    # Multi-tiered dark andesite stone pendopo platform
    add_box("jg_base0", (9.6, 9.6, 0.50), loc=(0, 0, 0.0), mat=P["stone_dark"], parent=root, bevel=0.03)
    add_box("jg_base1", (9.1, 9.1, 0.28), loc=(0, 0, 0.38), mat=P["stone"], parent=root, bevel=0.025)
    # Wide ceremonial front stone stairs
    add_box("jg_st1", (3.2, 0.55, 0.22), loc=(0, -4.90, 0.11), mat=P["stone_dark"], parent=root, bevel=0.015)
    add_box("jg_st2", (2.8, 0.45, 0.20), loc=(0, -4.65, 0.32), mat=P["stone"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_box(f"jg_cheek_{sx}", (0.28, 0.95, 0.45), loc=(sx * 1.65, -4.78, 0.30), mat=P["stone_dark"], parent=root, bevel=0.02)

    # Inner carved teak house (Dalem) shifted slightly back so front is an open Pendopo
    add_box("jg_dalem", (6.6, 5.4, 2.75), loc=(0, 1.35, 1.88), mat=P["wood_teak"], parent=root, bevel=0.02)
    # Carved wooden Gebyok vertical framing & panels on front face of Dalem (y=-1.35)
    for x in (-3.2, -2.0, -0.95, 0.95, 2.0, 3.2):
        add_box(f"jg_geb_p_{x:.1f}", (0.14, 0.14, 2.75), loc=(x, -1.36, 1.88), mat=P["wood_dark"], parent=root, bevel=0.01)
    add_box("jg_geb_beam", (6.7, 0.18, 0.22), loc=(0, -1.36, 3.12), mat=P["wood_dark"], parent=root, bevel=0.015)

    # Carved double Gebyok doors + lattice windows
    add_door("jg_door_l", (-0.42, -1.38, 0.52), 0.84, 2.15, P["wood_dark"], P["wood_teak"], P["brass"], P["glass"], root, transom=False)
    add_door("jg_door_r", (0.42, -1.38, 0.52), 0.84, 2.15, P["wood_dark"], P["wood_teak"], P["brass"], P["glass"], root, transom=False)
    add_box("jg_door_crown", (1.95, 0.18, 0.32), loc=(0, -1.42, 2.82), mat=P["brass"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        add_window(f"jg_win_f_{sx}", (sx * 2.55, -1.38, 1.85), 0.96, 1.15, P["wood_dark"], P["glass_eerie"], P["wood_teak"], P["wood_dark"], root, shutters=False, canopy=False)
        add_window(f"jg_win_s_{sx}", (sx * 3.32, 1.35, 1.85), 1.25, 1.10, P["wood_dark"], P["glass"], P["wood_dark"], P["wood_teak"], root, rot_z=sx * math.pi * 0.5, shutters=True, canopy=False)

    # 4 Soko Guru (inner carved pillars) + perimeter Pendopo pillars on stone umpak bases
    pillar_coords = [
        (-4.05, -4.05), (-1.55, -4.05), (1.55, -4.05), (4.05, -4.05),
        (-4.05, -1.35), (4.05, -1.35),
        (-4.05, 1.55), (4.05, 1.55),
        (-4.05, 4.05), (4.05, 4.05),
    ]
    for idx, (px, py) in enumerate(pillar_coords):
        # Tapered stone umpak plinth
        add_cyl(f"jg_umpak_{idx}", 0.26, 0.19, 0.30, segs=8, loc=(px, py, 0.67), mat=P["stone_dark"], parent=root, smooth=False)
        # Carved teak pillar
        add_box(f"jg_col_{idx}", (0.24, 0.24, 2.45), loc=(px, py, 2.02), mat=P["wood_dark"], parent=root, bevel=0.02)
        # Stepped capital bracket (konsol)
        add_box(f"jg_cap_{idx}", (0.42, 0.42, 0.16), loc=(px, py, 3.16), mat=P["wood_teak"], parent=root, bevel=0.015)

    # Perimeter ring beam (blandar)
    add_box("jg_beam_f", (8.4, 0.24, 0.24), loc=(0, -4.05, 3.24), mat=P["wood_dark"], parent=root, bevel=0.015)
    add_box("jg_beam_b", (8.4, 0.24, 0.24), loc=(0, 4.05, 3.24), mat=P["wood_dark"], parent=root, bevel=0.015)
    add_box("jg_beam_l", (0.24, 8.4, 0.24), loc=(-4.05, 0, 3.24), mat=P["wood_dark"], parent=root, bevel=0.015)
    add_box("jg_beam_r", (0.24, 8.4, 0.24), loc=(4.05, 0, 3.24), mat=P["wood_dark"], parent=root, bevel=0.015)

    # Low carved wooden railings on front-left & front-right of pendopo
    for sx in (-1, 1):
        add_box(f"jg_rail_top_{sx}", (2.4, 0.12, 0.08), loc=(sx * 2.8, -4.05, 1.15), mat=P["wood_dark"], parent=root, bevel=0.01)
        add_box(f"jg_rail_bot_{sx}", (2.4, 0.10, 0.08), loc=(sx * 2.8, -4.05, 0.66), mat=P["wood_dark"], parent=root, bevel=0.01)
        for k in range(7):
            bx = sx * (1.85 + k * 0.32)
            add_box(f"jg_bal_{sx}_{k}", (0.06, 0.06, 0.48), loc=(bx, -4.05, 0.90), mat=P["wood_teak"], parent=root)

    # Iconic 2-Tier Javanese Joglo Roof!
    # Lower flared hip roof (Penanggap)
    add_hipped_tiled_layer("jg_roof_low", 10.7, 10.7, 5.2, 5.2, 3.12, 4.45, 22, 5, P["tile_terra"], P["tile_ridge"], root)
    # Steep upper Joglo pyramid crown (Brunjung)
    add_hipped_tiled_layer("jg_roof_high", 5.4, 5.4, 1.65, 0.22, 4.35, 6.45, 14, 5, P["tile_terra"], P["tile_ridge"], root)
    # Ridge beam & decorative Javanese Makuta roof finials
    add_cyl("jg_ridge", 0.14, 0.14, 1.95, segs=10, loc=(0, 0, 6.50), rot=(0, math.pi * 0.5, 0), mat=P["tile_ridge"], parent=root)
    for sx in (-1, 1):
        add_lathe(f"jg_finial_{sx}", [(0.14, 0.0), (0.08, 0.12), (0.16, 0.24), (0.06, 0.40), (0.01, 0.55)], segs=10,
                  loc=(sx * 0.85, 0, 6.52), mat=P["brass"], parent=root)
    add_lathe("jg_finial_mid", [(0.16, 0.0), (0.10, 0.15), (0.20, 0.30), (0.07, 0.48), (0.01, 0.65)], segs=10,
              loc=(0, 0, 6.52), mat=P["tile_ridge"], parent=root)

    # Hanging antique brass Pendopo lantern
    add_cyl("jg_lamp_rod", 0.025, 0.025, 0.95, segs=8, loc=(0, -2.75, 3.15), mat=P["brass"], parent=root)
    add_cyl("jg_lamp_cap", 0.28, 0.10, 0.18, segs=10, loc=(0, -2.75, 2.75), mat=P["brass"], parent=root)
    add_sphere("jg_lamp_globe", 0.16, segs=12, rings=10, loc=(0, -2.75, 2.58), mat=P["lamp_warm"], parent=root)
    return root


# =====================================================================
# 3. WARUNG (Indonesian Roadside Food Stall)
# =====================================================================
def build_warung(P, loc=(0, 0, 0)):
    root = make_root("warung", loc)
    # Timber base deck
    add_box("wr_deck", (4.0, 2.8, 0.34), loc=(0, 0.10, -0.05), mat=P["wood_dark"], parent=root, bevel=0.02)

    # Back & side wooden plank walls
    add_box("wr_back", (3.85, 0.16, 2.65), loc=(0, 1.30, 1.44), mat=P["cream"], parent=root, bevel=0.015)
    add_box("wr_back_dado", (3.90, 0.20, 1.05), loc=(0, 1.30, 0.64), mat=P["teal"], parent=root, bevel=0.015)
    for sx in (-1, 1):
        add_box(f"wr_side_{sx}", (0.14, 2.0, 1.05), loc=(sx * 1.88, 0.35, 0.64), mat=P["teal"], parent=root, bevel=0.015)
        add_box(f"wr_side_top_{sx}", (0.12, 1.1, 1.55), loc=(sx * 1.88, 0.80, 1.94), mat=P["cream"], parent=root, bevel=0.01)

    # Front serving counter with plank slats & thick varnished wooden top
    add_box("wr_counter", (3.80, 0.82, 0.96), loc=(0, -0.58, 0.60), mat=P["teal"], parent=root, bevel=0.02)
    for k in range(5):
        add_box(f"wr_cstrip_{k}", (3.84, 0.04, 0.06), loc=(0, -0.99, 0.24 + k * 0.18), mat=P["teal_dark"], parent=root)
    add_box("wr_top", (4.05, 1.08, 0.09), loc=(0, -0.62, 1.11), mat=P["wood"], parent=root, bevel=0.015)

    # Glass Etalase (iconic Indonesian food display case) on left counter
    ex, ey, ez = -0.95, -0.55, 1.16
    add_box("wr_et_base", (1.28, 0.56, 0.05), loc=(ex, ey, ez + 0.025), mat=P["metal"], parent=root)
    add_box("wr_et_top", (1.28, 0.50, 0.05), loc=(ex, ey + 0.03, ez + 0.68), mat=P["metal"], parent=root)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(f"wr_et_p_{sx}_{sy}", (0.04, 0.04, 0.68), loc=(ex + sx * 0.62, ey + sy * 0.24, ez + 0.34), mat=P["metal"], parent=root)
    add_box("wr_et_glass_f", (1.20, 0.02, 0.62), loc=(ex, ey - 0.25, ez + 0.35), rot=(-0.08, 0, 0), mat=P["glass_shop"], parent=root)
    add_box("wr_et_shelf", (1.20, 0.44, 0.025), loc=(ex, ey, ez + 0.34), mat=P["metal"], parent=root)
    # Food platters inside etalase (gorengan, nasi, rendang)
    for i, col in enumerate([P["yellow"], P["orange"], P["tile_terra"]]):
        add_cyl(f"wr_dish_{i}", 0.14, 0.16, 0.06, segs=12, loc=(ex - 0.36 + i * 0.36, ey, ez + 0.08), mat=P["white"], parent=root)
        add_sphere(f"wr_food_{i}", 0.12, segs=10, rings=8, scale=(1.0, 1.0, 0.6), loc=(ex - 0.36 + i * 0.36, ey, ez + 0.14), mat=col, parent=root)

    # Iconic Kerupuk Jar (Toples Kerupuk), Thermos, Sauce bottles & Bowls on right counter
    add_box("wr_kerupuk", (0.30, 0.30, 0.38), loc=(0.35, -0.52, 1.35), mat=P["glass_shop"], parent=root, bevel=0.02)
    add_cyl("wr_kerupuk_lid", 0.13, 0.13, 0.06, segs=12, loc=(0.35, -0.52, 1.56), mat=P["red"], parent=root)
    add_sphere("wr_kerupuk_in", 0.11, segs=8, rings=6, loc=(0.35, -0.52, 1.32), mat=P["cream"], parent=root)
    add_cyl("wr_thermos", 0.10, 0.09, 0.36, segs=12, loc=(0.82, -0.45, 1.34), mat=P["red"], parent=root)
    add_cyl("wr_thermos_cap", 0.07, 0.06, 0.07, segs=12, loc=(0.82, -0.45, 1.54), mat=P["white"], parent=root)
    add_cyl("wr_bottle1", 0.045, 0.025, 0.24, segs=10, loc=(1.18, -0.60, 1.28), mat=P["red"], parent=root)
    add_cyl("wr_bottle2", 0.045, 0.025, 0.24, segs=10, loc=(1.32, -0.56, 1.28), mat=P["wood_dark"], parent=root)

    # Back kitchen shelf with colorful jars & snack sachets
    add_box("wr_bshelf", (3.2, 0.34, 0.06), loc=(0, 1.05, 1.68), mat=P["wood"], parent=root)
    for k, col in enumerate([P["red"], P["yellow"], P["blue"], P["orange"], P["green_leaf"], P["red"], P["yellow"]]):
        add_box(f"wr_pack_{k}", (0.24, 0.18, 0.28), loc=(-1.2 + k * 0.40, 1.06, 1.85), mat=col, parent=root, bevel=0.015)

    # Support posts & timber roof framing
    for sx in (-1, 1):
        add_box(f"wr_post_f_{sx}", (0.14, 0.14, 2.52), loc=(sx * 1.84, -1.06, 1.38), mat=P["wood_dark"], parent=root, bevel=0.01)
        add_box(f"wr_post_b_{sx}", (0.14, 0.14, 2.95), loc=(sx * 1.84, 1.26, 1.58), mat=P["wood_dark"], parent=root, bevel=0.01)
    add_box("wr_header_f", (4.0, 0.14, 0.14), loc=(0, -1.06, 2.60), mat=P["wood_dark"], parent=root)

    # Sloped corrugated metal/tile shed roof (cleanly above header & banner)
    add_tiled_slope("wr_roof", 4.65, 3.60, 18, 5, tile_thick=0.055, mat=P["red"], parent=root,
                    loc=(0, 0.05, 2.96), rot=(0.17, 0, 0))
    # Iconic striped warung spanduk valance hanging under front eave
    add_box("wr_banner_bg", (4.10, 0.04, 0.38), loc=(0, -1.24, 2.40), mat=P["yellow"], parent=root, bevel=0.008)
    add_box("wr_banner_stripe", (3.85, 0.05, 0.14), loc=(0, -1.25, 2.42), mat=P["red"], parent=root)

    # Hanging bare warung bulb
    add_cyl("wr_cord", 0.015, 0.015, 0.45, segs=6, loc=(0, -0.45, 2.55), mat=P["black"], parent=root)
    add_cyl("wr_shade", 0.16, 0.05, 0.08, segs=12, loc=(0, -0.45, 2.34), mat=P["metal_dark"], parent=root)
    add_sphere("wr_bulb", 0.07, segs=10, rings=8, loc=(0, -0.45, 2.26), mat=P["lamp_warm"], parent=root)

    # Wooden customer bench tucked in front
    add_box("wr_bench_top", (2.6, 0.34, 0.06), loc=(0, -1.52, 0.46), mat=P["wood"], parent=root, bevel=0.01)
    for sx in (-1, 1):
        add_box(f"wr_bleg_{sx}", (0.08, 0.28, 0.44), loc=(sx * 1.05, -1.52, 0.22), mat=P["wood_dark"], parent=root)
    return root


# =====================================================================
# 4. MINIMARKET SERBAADA
# =====================================================================
def build_minimarket(P, loc=(0, 0, 0)):
    root = make_root("minimarket", loc)
    # Tiled terrace plinth + front entry step & yellow safety curb
    add_box("mm_plinth", (7.6, 6.8, 0.54), loc=(0, -0.20, 0.01), mat=P["concrete"], parent=root, bevel=0.02)
    add_box("mm_step", (5.2, 0.42, 0.16), loc=(0, -3.72, 0.08), mat=P["stone"], parent=root, bevel=0.015)
    add_box("mm_curb", (7.55, 0.12, 0.04), loc=(0, -3.54, 0.28), mat=P["yellow"], parent=root)

    # Building shell: back wall, left/right side walls, roof slab, parapet
    add_box("mm_back", (7.2, 0.28, 3.45), loc=(0, 2.86, 2.00), mat=P["white"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        add_box(f"mm_side_{sx}", (0.28, 5.8, 3.45), loc=(sx * 3.46, 0.10, 2.00), mat=P["white"], parent=root, bevel=0.02)
        add_box(f"mm_pier_{sx}", (0.88, 0.34, 3.45), loc=(sx * 3.16, -2.72, 2.00), mat=P["concrete"], parent=root, bevel=0.02)
    # Interior ceiling + floor + rooftop parapet
    add_box("mm_roof", (7.35, 6.1, 0.28), loc=(0, 0.10, 3.74), mat=P["concrete"], parent=root, bevel=0.02)
    add_box("mm_parapet", (7.45, 6.2, 0.24), loc=(0, 0.10, 3.96), mat=P["blue"], parent=root, bevel=0.02)

    # Visible brightly-lit interior behind glass!
    add_box("mm_int_floor", (6.7, 5.4, 0.06), loc=(0, 0.10, 0.31), mat=P["white"], parent=root)
    # Ceiling fluorescent light strips
    for x in (-1.8, 0.0, 1.8):
        add_box(f"mm_light_{x:.1f}", (0.22, 4.4, 0.06), loc=(x, 0.15, 3.56), mat=P["lamp_white"], parent=root)
    # 3 Stocked colorful minimarket product aisles
    shelf_colors = [P["red"], P["blue"], P["yellow"], P["orange"], P["green_leaf"]]
    for ai, ax in enumerate((-2.05, 0.0, 2.05)):
        add_box(f"mm_rack_{ai}", (0.55, 3.4, 1.95), loc=(ax, 0.65, 1.32), mat=P["metal"], parent=root)
        for lvl in range(4):
            add_box(f"mm_prod_{ai}_{lvl}", (0.62, 3.1, 0.24), loc=(ax, 0.65, 0.72 + lvl * 0.42),
                    mat=shelf_colors[(ai + lvl) % len(shelf_colors)], parent=root)
    # Checkout cashier counter near front-left
    add_box("mm_cashier", (1.65, 0.58, 0.95), loc=(-1.75, -1.65, 0.82), mat=P["blue"], parent=root, bevel=0.015)
    add_box("mm_pos", (0.36, 0.26, 0.34), loc=(-1.55, -1.65, 1.44), mat=P["metal_dark"], parent=root)

    # Recessed Aluminum-Framed Glass Storefront & Double Sliding Doors
    add_box("mm_glass_l", (1.85, 0.04, 2.45), loc=(-1.82, -2.72, 1.56), mat=P["glass_shop"], parent=root)
    add_box("mm_glass_r", (1.85, 0.04, 2.45), loc=(1.82, -2.72, 1.56), mat=P["glass_shop"], parent=root)
    add_box("mm_door_l", (0.84, 0.05, 2.25), loc=(-0.44, -2.68, 1.46), mat=P["glass_shop"], parent=root)
    add_box("mm_door_r", (0.84, 0.05, 2.25), loc=(0.44, -2.68, 1.46), mat=P["glass_shop"], parent=root)
    # Aluminum mullions & push bars
    for mx in (-2.74, -0.88, 0.0, 0.88, 2.74):
        add_box(f"mm_mul_{mx:.1f}", (0.07, 0.12, 2.55), loc=(mx, -2.72, 1.58), mat=P["metal"], parent=root)
    add_box("mm_transom_bar", (5.55, 0.12, 0.08), loc=(0, -2.72, 2.82), mat=P["metal"], parent=root)
    for sx in (-1, 1):
        add_box(f"mm_handle_{sx}", (0.04, 0.08, 0.65), loc=(sx * 0.12, -2.75, 1.35), mat=P["metal"], parent=root)

    # Bold Iconic 3-Stripe Illuminated Canopy Signboard ("SerbaAda")
    add_box("mm_canopy_body", (7.65, 1.25, 0.88), loc=(0, -3.15, 3.30), mat=P["blue"], parent=root, bevel=0.025)
    add_box("mm_band_red", (7.70, 0.08, 0.30), loc=(0, -3.77, 3.45), mat=P["red_emissive"], parent=root, bevel=0.01)
    add_box("mm_band_yel", (7.70, 0.08, 0.18), loc=(0, -3.77, 3.16), mat=P["yellow_em"], parent=root, bevel=0.01)
    add_box("mm_band_blu", (7.70, 0.08, 0.16), loc=(0, -3.77, 2.97), mat=P["blue"], parent=root, bevel=0.01)
    # Raised central glowing logo plaque
    add_box("mm_logo_bg", (3.4, 0.14, 0.56), loc=(0, -3.82, 3.34), mat=P["white"], parent=root, bevel=0.02)
    add_box("mm_logo_bar1", (2.8, 0.06, 0.14), loc=(0, -3.90, 3.44), mat=P["red_emissive"], parent=root)
    add_box("mm_logo_bar2", (2.2, 0.06, 0.12), loc=(0, -3.90, 3.22), mat=P["blue"], parent=root)
    # Recessed under-canopy downlights
    for lx in (-2.4, -0.8, 0.8, 2.4):
        add_cyl(f"mm_downl_{lx:.1f}", 0.12, 0.12, 0.04, segs=12, loc=(lx, -3.25, 2.85), mat=P["lamp_white"], parent=root)

    # Outdoor AC condenser unit on right wall + rooftop unit + trash bin outside
    add_box("mm_ac_box", (0.38, 0.86, 0.62), loc=(3.78, -0.80, 2.35), mat=P["white"], parent=root, bevel=0.02)
    add_cyl("mm_ac_fan", 0.22, 0.22, 0.06, segs=14, loc=(3.97, -0.92, 2.35), rot=(0, math.pi * 0.5, 0), mat=P["metal_dark"], parent=root)
    add_box("mm_hvac_roof", (1.4, 1.2, 0.65), loc=(-1.8, 1.2, 4.18), mat=P["metal"], parent=root, bevel=0.02)
    # Front recycling trash bin
    add_box("mm_bin_b", (0.38, 0.36, 0.62), loc=(3.10, -3.15, 0.60), mat=P["blue"], parent=root, bevel=0.02)
    add_box("mm_bin_y", (0.38, 0.36, 0.62), loc=(3.52, -3.15, 0.60), mat=P["yellow"], parent=root, bevel=0.02)
    return root


# =====================================================================
# 5. POS RONDA (Traditional Bamboo Night-Watch Hut)
# =====================================================================
def add_bamboo_pole(name, radius, length, loc, rot, mat_body, mat_node, parent):
    """Segmented bamboo stalk with distinct nodal rings."""
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.parent = parent
    root.location = loc
    root.rotation_euler = rot
    add_cyl(f"{name}_c", radius, radius * 0.94, length, segs=10, mat=mat_body, parent=root)
    nodes = max(2, int(length / 0.55))
    for i in range(1, nodes):
        z = -length * 0.5 + i * (length / nodes)
        add_cyl(f"{name}_n{i}", radius * 1.12, radius * 1.12, 0.035, segs=10, loc=(0, 0, z), mat=mat_node, parent=root)
    return root


def build_pos_ronda(P, loc=(0, 0, 0)):
    root = make_root("pos_ronda", loc)
    # 4 stone footings + elevated bamboo bale-bale platform
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_cyl(f"pr_foot_{sx}_{sy}", 0.16, 0.13, 0.65, segs=8, loc=(sx * 1.10, sy * 0.92, 0.08), mat=P["stone_dark"], parent=root, smooth=False)
            add_bamboo_pole(f"pr_post_{sx}_{sy}", 0.075, 2.55, (sx * 1.10, sy * 0.92, 1.48), (0, 0, 0), P["bamboo"], P["bamboo_dark"], root)
            # Rope lashings at platform & roof beam joints
            add_cyl(f"pr_lash_b_{sx}_{sy}", 0.095, 0.095, 0.12, segs=10, loc=(sx * 1.10, sy * 0.92, 0.56), mat=P["rope"], parent=root)
            add_cyl(f"pr_lash_t_{sx}_{sy}", 0.095, 0.095, 0.12, segs=10, loc=(sx * 1.10, sy * 0.92, 2.52), mat=P["rope"], parent=root)

    # Slatted bamboo floor deck
    add_box("pr_frame_sub", (2.35, 1.98, 0.10), loc=(0, 0, 0.50), mat=P["wood_dark"], parent=root, bevel=0.01)
    for k in range(10):
        y = -0.88 + k * 0.195
        add_cyl(f"pr_slat_{k}", 0.048, 0.048, 2.38, segs=8, loc=(0, y, 0.59), rot=(0, math.pi * 0.5, 0), mat=P["bamboo"], parent=root)
    # Front bamboo entry step with grounded side legs
    add_box("pr_step", (1.10, 0.34, 0.09), loc=(0, -1.24, 0.28), mat=P["wood"], parent=root, bevel=0.01)
    for sx in (-1, 1):
        add_box(f"pr_sleg_{sx}", (0.09, 0.24, 0.50), loc=(sx * 0.44, -1.24, 0.03), mat=P["wood_dark"], parent=root)

    # Woven bamboo (gedek) half-walls on back & sides + wooden rail
    add_box("pr_gedek_b", (2.15, 0.06, 0.82), loc=(0, 0.92, 1.04), mat=P["bamboo_dark"], parent=root, bevel=0.01)
    add_bamboo_pole("pr_rail_b", 0.055, 2.25, (0, 0.92, 1.48), (0, math.pi * 0.5, 0), P["bamboo"], P["bamboo_dark"], root)
    for sx in (-1, 1):
        add_box(f"pr_gedek_{sx}", (0.06, 1.78, 0.68), loc=(sx * 1.10, 0.02, 0.96), mat=P["bamboo_dark"], parent=root, bevel=0.01)
        add_bamboo_pole(f"pr_rail_{sx}", 0.055, 1.88, (sx * 1.10, 0.02, 1.32), (math.pi * 0.5, 0, 0), P["bamboo"], P["bamboo_dark"], root)

    # Top bamboo beams & diagonal braces
    for sy in (-1, 1):
        add_bamboo_pole(f"pr_tbeam_x_{sy}", 0.06, 2.55, (0, sy * 0.92, 2.54), (0, math.pi * 0.5, 0), P["bamboo"], P["bamboo_dark"], root)
    for sx in (-1, 1):
        add_bamboo_pole(f"pr_tbeam_y_{sx}", 0.06, 2.20, (sx * 1.10, 0, 2.58), (math.pi * 0.5, 0, 0), P["bamboo"], P["bamboo_dark"], root)

    # Hipped tiled roof
    add_hipped_tiled_layer("pr_roof", 3.25, 2.85, 0.85, 0.12, 2.48, 3.38, 14, 5, P["tile_terra"], P["tile_ridge"], root)
    add_cyl("pr_ridge", 0.10, 0.10, 1.00, segs=8, loc=(0, 0, 3.42), rot=(0, math.pi * 0.5, 0), mat=P["tile_ridge"], parent=root)

    # Iconic hanging wooden Kentongan (night-watch slit drum) on front-right beam
    kx, ky, kz = 1.34, -0.92, 1.85
    add_cyl("pr_k_arm", 0.045, 0.045, 0.55, segs=8, loc=(1.22, ky, 2.42), rot=(0, math.pi * 0.5, 0), mat=P["bamboo"], parent=root)
    add_cyl("pr_k_rope", 0.015, 0.015, 0.36, segs=6, loc=(kx, ky, 2.24), mat=P["rope"], parent=root)
    add_lathe("pr_kentongan", [(0.08, -0.36), (0.11, -0.22), (0.115, 0.0), (0.11, 0.22), (0.075, 0.34), (0.04, 0.40)], segs=12,
              loc=(kx, ky, kz), mat=P["wood_dark"], parent=root)
    add_box("pr_k_slit", (0.04, 0.06, 0.44), loc=(kx, ky - 0.10, kz), mat=P["black"], parent=root)
    # Striker baton hanging beside it
    add_cyl("pr_k_stick", 0.025, 0.02, 0.36, segs=8, loc=(kx + 0.14, ky - 0.02, kz - 0.05), rot=(0, 0.22, 0), mat=P["wood"], parent=root)

    # Schedule board ("Jadwal Ronda") mounted on vertical bamboo battens + glowing bulb + coffee mug
    for sx in (-1, 1):
        add_cyl(f"pr_bpost_{sx}", 0.025, 0.025, 1.15, segs=8, loc=(sx * 0.26, 0.90, 1.95), mat=P["bamboo_dark"], parent=root)
    add_box("pr_board", (0.72, 0.04, 0.52), loc=(0, 0.86, 1.92), mat=P["white"], parent=root, bevel=0.008)
    add_box("pr_board_hdr", (0.66, 0.05, 0.10), loc=(0, 0.85, 2.10), mat=P["red"], parent=root)
    add_sphere("pr_bulb", 0.07, segs=10, rings=8, loc=(0, -0.15, 2.44), mat=P["lamp_warm"], parent=root)
    add_cyl("pr_mug", 0.055, 0.055, 0.11, segs=10, loc=(-0.78, -0.52, 0.69), mat=P["teal"], parent=root)
    return root


# =====================================================================
# 6. RUMAH KOSONG (Haunted Abandoned Colonial-Kampung House)
# =====================================================================
def build_rumah_kosong(P, loc=(0, 0, 0)):
    root = make_root("rumah_kosong", loc)
    # Cracked dark stone foundation + broken porch steps
    add_box("rh_plinth", (8.7, 7.5, 0.66), loc=(0, -0.10, 0.08), mat=P["stone_dark"], parent=root, bevel=0.035)
    add_box("rh_st1", (2.3, 0.55, 0.22), loc=(0, -4.08, 0.10), rot=(0.02, -0.02, 0.02), mat=P["stone_dark"], parent=root, bevel=0.02)
    add_box("rh_st2", (2.0, 0.44, 0.20), loc=(0.06, -3.86, 0.28), rot=(-0.01, 0.02, 0), mat=P["stone"], parent=root, bevel=0.02)

    # Aged peeling plaster main house + dark damp-stained lower band
    add_box("rh_wall", (8.0, 6.2, 3.40), loc=(0, 0.45, 2.08), mat=P["aged_plaster"], parent=root, bevel=0.03)
    add_box("rh_damp", (8.08, 6.28, 1.05), loc=(0, 0.45, 0.90), mat=P["aged_damp"], parent=root, bevel=0.02)
    # Colonial corner pilasters & weathered cornice
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(f"rh_pil_{sx}_{sy}", (0.34, 0.34, 3.46), loc=(sx * 3.94, 0.45 + sy * 3.04, 2.10), mat=P["aged_damp"], parent=root, bevel=0.02)
    add_box("rh_cornice", (8.25, 6.45, 0.18), loc=(0, 0.45, 3.74), mat=P["aged_damp"], parent=root, bevel=0.02)

    # Colonial triangular front & side gables
    add_prism_gable("rh_gable", 7.96, 6.18, 2.05, loc=(0, 0.45, 3.76), mat=P["aged_plaster"], parent=root)
    # Steep aged dark tiled roof
    add_tiled_gable_roof("rh_roof", 9.15, 7.65, 2.15, 3.68, P["tile_dark"], P["wood_rotten"], P["wood_rotten"], root, tile_cols=26, tile_rows=8)
    for ch in root.children:
        if ch.name.startswith("rh_roof"):
            ch.location.y += 0.45

    # Front colonial porch overhang & weathered posts (one slightly leaning!)
    add_tiled_slope("rh_porch_roof", 8.4, 1.65, 22, 4, tile_thick=0.055, mat=P["tile_dark"], parent=root,
                    loc=(0, -3.22, 3.32), rot=(0.25, 0, -0.015))
    post_xs = (-3.75, -1.40, 1.40, 3.75)
    for idx, px in enumerate(post_xs):
        lean = 0.06 if idx == 1 else (-0.03 if idx == 2 else 0.0)
        add_box(f"rh_ppost_{idx}", (0.22, 0.22, 2.75), loc=(px, -3.65, 1.75), rot=(0, lean, 0), mat=P["wood_rotten"], parent=root, bevel=0.015)

    # Tall dark colonial double doorway with left door ominously cracked ajar
    add_box("rh_door_void", (1.42, 0.20, 2.48), loc=(0, -2.62, 1.65), mat=P["black"], parent=root)
    add_box("rh_dframe_l", (0.14, 0.22, 2.56), loc=(-0.76, -2.68, 1.68), mat=P["wood_rotten"], parent=root)
    add_box("rh_dframe_r", (0.14, 0.22, 2.56), loc=(0.76, -2.68, 1.68), mat=P["wood_rotten"], parent=root)
    add_box("rh_dframe_t", (1.72, 0.24, 0.16), loc=(0, -2.68, 2.98), mat=P["wood_rotten"], parent=root)
    # Right door leaf closed, left door leaf ajar inward
    add_box("rh_dleaf_r", (0.68, 0.08, 2.44), loc=(0.35, -2.68, 1.64), mat=P["wood_dark"], parent=root, bevel=0.01)
    add_box("rh_dleaf_l", (0.68, 0.08, 2.44), loc=(-0.38, -2.56, 1.64), rot=(0, 0, 0.34), mat=P["wood_dark"], parent=root, bevel=0.01)

    # Left window: dark shattered glass boarded up with crooked planks
    add_window("rh_win_l", (-2.55, -2.66, 2.02), 1.32, 1.35, P["wood_rotten"], P["glass_dark"], P["wood_rotten"], P["stone_dark"], root, shutters=False, canopy=True)
    add_box("rh_board1", (1.72, 0.07, 0.16), loc=(-2.55, -2.76, 2.18), rot=(0, 0.18, 0), mat=P["wood_dark"], parent=root, bevel=0.008)
    add_box("rh_board2", (1.68, 0.07, 0.16), loc=(-2.52, -2.79, 1.82), rot=(0, -0.26, 0), mat=P["wood"], parent=root, bevel=0.008)
    add_box("rh_board3", (1.55, 0.07, 0.14), loc=(-2.58, -2.81, 2.42), rot=(0, -0.09, 0), mat=P["wood_rotten"], parent=root, bevel=0.008)

    # Right window: eerie glowing amber window with crooked hanging shutter
    add_window("rh_win_r", (2.55, -2.66, 2.02), 1.32, 1.35, P["wood_rotten"], P["glass_eerie"], P["wood_dark"], P["stone_dark"], root, shutters=False, canopy=True)
    add_box("rh_shutter_askew", (0.46, 0.06, 1.32), loc=(3.34, -2.74, 1.94), rot=(0.05, 0.14, -0.22), mat=P["wood_dark"], parent=root, bevel=0.01)

    # Side dark windows
    for sx in (-1, 1):
        add_window(f"rh_swin_{sx}", (sx * 4.02, 0.45, 2.02), 1.25, 1.30, P["wood_rotten"], P["glass_dark"], P["wood_rotten"], P["stone_dark"], root, rot_z=sx * math.pi * 0.5, shutters=True, canopy=True)

    # Creeping gnarled vines climbing up the left corner & porch eaves (twisted stem + flattened leaf tufts)
    stem_pts = [
        (-3.82, -3.55, 0.35), (-3.88, -3.62, 0.95), (-3.74, -3.66, 1.55),
        (-3.84, -3.64, 2.20), (-3.70, -3.66, 2.85), (-3.25, -3.72, 3.12), (-2.55, -3.76, 3.16),
    ]
    for si in range(len(stem_pts) - 1):
        p0, p1 = Vector(stem_pts[si]), Vector(stem_pts[si + 1])
        d = p1 - p0
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        add_cyl(f"rh_vstem_{si}", 0.045, 0.035, d.length + 0.04, segs=6, loc=(p0 + p1) * 0.5, rot=q.to_euler(), mat=P["wood_rotten"], parent=root)
    leaf_tufts = [
        (-3.84, -3.68, 0.72, (0.20, 0.08, 0.14), (0.2, 0.3, 0.1)),
        (-3.72, -3.70, 1.28, (0.22, 0.08, 0.16), (-0.1, -0.4, 0.2)),
        (-3.88, -3.70, 1.85, (0.24, 0.09, 0.18), (0.1, 0.2, -0.3)),
        (-3.72, -3.72, 2.48, (0.26, 0.10, 0.18), (-0.2, 0.3, 0.1)),
        (-3.55, -3.74, 2.98, (0.28, 0.10, 0.20), (0.2, -0.2, 0.4)),
        (-3.05, -3.78, 3.14, (0.30, 0.10, 0.16), (0.1, 0.1, -0.2)),
        (-2.55, -3.80, 3.16, (0.24, 0.09, 0.15), (-0.1, 0.2, 0.2)),
    ]
    for vi, (vx, vy, vz, sc, rt) in enumerate(leaf_tufts):
        add_sphere(f"rh_vleaf_{vi}", 1.0, segs=7, rings=5, scale=sc, loc=(vx, vy, vz), rot=rt, mat=P["vine_dark"], parent=root)
    return root


# =====================================================================
# 7. GAPURA 17-AN (Indonesian Kampung Independence Welcome Gate)
# =====================================================================
def build_gapura(P, loc=(0, 0, 0)):
    root = make_root("gapura", loc)
    # Twin stepped Merah-Putih masonry pillars with candi-inspired tiered crowns
    for sx in (-1, 1):
        px = sx * 2.55
        # Anchored dark stone base
        add_box(f"gp_base0_{sx}", (1.15, 1.15, 0.65), loc=(px, 0, 0.08), mat=P["stone_dark"], parent=root, bevel=0.03)
        add_box(f"gp_base1_{sx}", (0.98, 0.98, 0.35), loc=(px, 0, 0.56), mat=P["red"], parent=root, bevel=0.02)
        # Main white shaft
        add_box(f"gp_shaft_{sx}", (0.82, 0.82, 2.85), loc=(px, 0, 2.15), mat=P["white"], parent=root, bevel=0.025)
        # Decorative red recessed bands
        add_box(f"gp_band1_{sx}", (0.88, 0.88, 0.16), loc=(px, 0, 1.25), mat=P["red"], parent=root, bevel=0.015)
        add_box(f"gp_band2_{sx}", (0.88, 0.88, 0.16), loc=(px, 0, 2.95), mat=P["red"], parent=root, bevel=0.015)
        # Molded capital cornice
        add_box(f"gp_cap0_{sx}", (1.06, 1.06, 0.22), loc=(px, 0, 3.68), mat=P["white"], parent=root, bevel=0.02)
        add_box(f"gp_cap1_{sx}", (0.90, 0.90, 0.24), loc=(px, 0, 3.92), mat=P["red"], parent=root, bevel=0.02)
        add_box(f"gp_cap2_{sx}", (0.64, 0.64, 0.22), loc=(px, 0, 4.15), mat=P["white"], parent=root, bevel=0.02)
        add_box(f"gp_cap3_{sx}", (0.40, 0.40, 0.20), loc=(px, 0, 4.36), mat=P["red"], parent=root, bevel=0.02)
        # Glowing gate globe lantern on top of each pillar
        add_cyl(f"gp_lneck_{sx}", 0.10, 0.12, 0.12, segs=10, loc=(px, 0, 4.52), mat=P["brass"], parent=root)
        add_sphere(f"gp_globe_{sx}", 0.20, segs=14, rings=10, loc=(px, 0, 4.74), mat=P["lamp_warm"], parent=root)

        # Decorative angled bamboo flagpoles with Merah-Putih mini flags on outer edges
        add_cyl(f"gp_fpole_{sx}", 0.035, 0.025, 2.6, segs=8, loc=(px + sx * 0.62, 0, 3.25), rot=(0, sx * 0.24, 0), mat=P["bamboo"], parent=root)
        add_box(f"gp_flag_r_{sx}", (0.68, 0.03, 0.22), loc=(px + sx * 1.18, 0, 4.30), rot=(0, sx * 0.12, 0), mat=P["red"], parent=root)
        add_box(f"gp_flag_w_{sx}", (0.68, 0.03, 0.22), loc=(px + sx * 1.18, 0, 4.08), rot=(0, sx * 0.12, 0), mat=P["white"], parent=root)

    # Overhead arched/stepped Merah-Putih lintel beam
    add_box("gp_lintel_r", (5.95, 0.78, 0.64), loc=(0, 0, 3.92), mat=P["red"], parent=root, bevel=0.03)
    add_box("gp_lintel_w", (5.65, 0.66, 0.30), loc=(0, 0, 4.38), mat=P["white"], parent=root, bevel=0.025)
    add_box("gp_lintel_top", (4.20, 0.54, 0.22), loc=(0, 0, 4.62), mat=P["red"], parent=root, bevel=0.02)
    # Corner curved arch brackets beneath lintel
    for sx in (-1, 1):
        add_box(f"gp_arch_{sx}", (0.65, 0.56, 0.65), loc=(sx * 1.88, 0, 3.35), rot=(0, sx * 0.78, 0), mat=P["red"], parent=root, bevel=0.02)
    # Central golden 17-an emblem medallion on front & back
    for sy in (-1, 1):
        add_cyl(f"gp_med_outer_{sy}", 0.42, 0.42, 0.10, segs=18, loc=(0, sy * 0.40, 4.02), rot=(math.pi * 0.5, 0, 0), mat=P["brass"], parent=root)
        add_cyl(f"gp_med_inner_{sy}", 0.30, 0.30, 0.12, segs=18, loc=(0, sy * 0.42, 4.02), rot=(math.pi * 0.5, 0, 0), mat=P["white"], parent=root)
        add_sphere(f"gp_med_star_{sy}", 0.14, segs=10, rings=8, scale=(1.0, 0.4, 1.0), loc=(0, sy * 0.48, 4.02), mat=P["red"], parent=root)
    return root


def main():
    ensure_scene("Akamsi_Buildings")
    P = make_palette()

    builders = [
        ("rumah_kampung", build_rumah_kampung, (-18, 0, 0)),
        ("rumah_joglo",   build_rumah_joglo,   (-6, 0, 0)),
        ("warung",        build_warung,        (6, 0, 0)),
        ("minimarket",    build_minimarket,    (16, 0, 0)),
        ("pos_ronda",     build_pos_ronda,     (-12, -12, 0)),
        ("rumah_kosong",  build_rumah_kosong,  (0, -12, 0)),
        ("gapura",        build_gapura,        (12, -12, 0)),
    ]

    for idx, (name, fn, loc) in enumerate(builders):
        root = fn(P, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=True, ao_samples=16, ao_dist=2.2, ao_strength=0.42,
            ground_ao=0.16, ground_ao_height=0.65, seed=100 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_buildings.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
