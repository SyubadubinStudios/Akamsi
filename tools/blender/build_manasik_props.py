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


def make_props_mats():
    return {
        "marble":       make_mat("MP_Marble",       (0.93, 0.91, 0.87), roughness=0.28, jitter=0.015),
        "marble_warm":  make_mat("MP_MarbleWarm",   (0.86, 0.82, 0.74), roughness=0.36, jitter=0.02),
        "concrete":     make_mat("MP_Concrete",     (0.76, 0.74, 0.70), roughness=0.80, jitter=0.025),
        "stone_jamrah": make_mat("MP_StoneJamrah",  (0.68, 0.65, 0.60), roughness=0.78, jitter=0.03),
        "stone_band":   make_mat("MP_StoneBand",    (0.56, 0.53, 0.49), roughness=0.82, jitter=0.03),
        "pit_dark":     make_mat("MP_PitDark",      (0.24, 0.22, 0.20), roughness=0.95, jitter=0.04),
        "canvas":       make_mat("MP_Canvas",       (0.96, 0.95, 0.92), roughness=0.82, jitter=0.015),
        "ptfe":         make_mat("MP_Ptfe",         (0.97, 0.97, 0.95), roughness=0.62, jitter=0.01),
        "emerald":      make_mat("MP_Emerald",      (0.10, 0.46, 0.30), roughness=0.48, jitter=0.015),
        "teal":         make_mat("MP_Teal",         (0.14, 0.56, 0.54), roughness=0.45, jitter=0.015),
        "blue":         make_mat("MP_Blue",         (0.16, 0.42, 0.76), roughness=0.42, jitter=0.015),
        "red":          make_mat("MP_Red",          (0.84, 0.16, 0.16), roughness=0.44, jitter=0.015),
        "burgundy":     make_mat("MP_Burgundy",     (0.54, 0.12, 0.15), roughness=0.88, jitter=0.02),
        "gold":         make_mat("MP_Gold",         (0.86, 0.68, 0.24), roughness=0.26, metallic=0.82, jitter=0.01),
        "white":        make_mat("MP_White",        (0.95, 0.95, 0.93), roughness=0.35, jitter=0.01),
        "cream":        make_mat("MP_Cream",        (0.92, 0.88, 0.78), roughness=0.65, jitter=0.02),
        "steel":        make_mat("MP_Steel",        (0.72, 0.75, 0.78), roughness=0.22, metallic=0.85, jitter=0.01),
        "metal_dark":   make_mat("MP_MetalDark",    (0.24, 0.26, 0.28), roughness=0.38, metallic=0.65, jitter=0.015),
        "bronze":       make_mat("MP_Bronze",       (0.42, 0.32, 0.20), roughness=0.38, metallic=0.65, jitter=0.02),
        "rubber":       make_mat("MP_Rubber",       (0.10, 0.10, 0.11), roughness=0.84, jitter=0.02),
        "glass":        make_mat("MP_Glass",        (0.26, 0.42, 0.52), roughness=0.07, metallic=0.20, jitter=0.01),
        "glass_bright": make_mat("MP_GlassBright",  (0.54, 0.72, 0.80), roughness=0.08, metallic=0.14, jitter=0.01),
        "lamp_warm":    make_mat("MP_LampWarm",     (1.00, 0.88, 0.58), roughness=0.18, emissive=1.55, jitter=0.0),
        "lamp_white":   make_mat("MP_LampWhite",    (0.98, 0.98, 0.95), roughness=0.18, emissive=1.35, jitter=0.0),
        "tail_red":     make_mat("MP_TailRed",      (0.95, 0.15, 0.12), roughness=0.18, emissive=0.75, jitter=0.0),
        "beacon_gold":  make_mat("MP_BeaconGold",   (1.00, 0.82, 0.34), roughness=0.20, emissive=1.30, jitter=0.0),
        "palm_bark":    make_mat("MP_PalmBark",     (0.46, 0.35, 0.24), roughness=0.90, jitter=0.055),
        "palm_leaf":    make_mat("MP_PalmLeaf",     (0.28, 0.46, 0.24), roughness=0.68, jitter=0.05),
        "palm_leaf_lt": make_mat("MP_PalmLeafLt",   (0.36, 0.54, 0.28), roughness=0.66, jitter=0.05),
        "date_gold":    make_mat("MP_DateGold",     (0.84, 0.58, 0.14), roughness=0.45, jitter=0.03),
        "neem_bark":    make_mat("MP_NeemBark",     (0.38, 0.30, 0.23), roughness=0.90, jitter=0.05),
        "neem_leaf1":   make_mat("MP_NeemLeaf1",    (0.20, 0.44, 0.19), roughness=0.72, jitter=0.05),
        "neem_leaf2":   make_mat("MP_NeemLeaf2",    (0.28, 0.52, 0.22), roughness=0.70, jitter=0.05),
        "granite1":     make_mat("MP_Granite1",     (0.46, 0.39, 0.33), roughness=0.94, jitter=0.06),
        "granite2":     make_mat("MP_Granite2",     (0.34, 0.29, 0.25), roughness=0.95, jitter=0.06),
        "pebble":       make_mat("MP_Pebble",       (0.44, 0.40, 0.35), roughness=0.92, jitter=0.05),
        "plaque_dark":  make_mat("MP_PlaqueDark",   (0.18, 0.20, 0.24), roughness=0.52, jitter=0.015),
    }


def make_root(name, loc=(0, 0, 0)):
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    root.location = loc
    return root


def add_tube_curve(name, pts_rads, segs=10, mat=None, parent=None, smooth=True):
    bm = bmesh.new()
    rings = []
    n = len(pts_rads)
    for i, (pt, rad) in enumerate(pts_rads):
        p = Vector(pt)
        if i == 0:
            tan = (Vector(pts_rads[1][0]) - p).normalized()
        elif i == n - 1:
            tan = (p - Vector(pts_rads[i - 1][0])).normalized()
        else:
            tan = (Vector(pts_rads[i + 1][0]) - Vector(pts_rads[i - 1][0])).normalized()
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


def add_rock_mass(name, rad, scale, pos, seed, mat, parent, subdiv=2, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=rad)
    for v in bm.verts:
        p = v.co
        n = (
            math.sin(p.x * 2.2 + seed) * math.cos(p.y * 2.5 - seed * 1.4)
            + 0.6 * math.sin(p.z * 3.0 + p.x * 1.7 + seed * 2.0)
            + 0.35 * math.cos((p.x + p.y - p.z) * 4.0 + seed)
        )
        v.co *= (1.0 + n * 0.24)
        v.co.x *= scale[0]
        v.co.y *= scale[1]
        v.co.z *= scale[2]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=pos)


def add_oval_wall(name, straight_len, radius, z0, z1, segs_end, mat, parent, smooth=True):
    """Stadium / racetrack-shaped solid (smooth rounded ends + straight sides, exact shape of real Jamrah wall & basin!)."""
    bm = bmesh.new()
    pts = []
    hl = straight_len * 0.5
    # Right semicircle (+hl)
    for i in range(segs_end + 1):
        a = -math.pi * 0.5 + (i / segs_end) * math.pi
        pts.append((hl + math.cos(a) * radius, math.sin(a) * radius))
    # Left semicircle (-hl)
    for i in range(segs_end + 1):
        a = math.pi * 0.5 + (i / segs_end) * math.pi
        pts.append((-hl + math.cos(a) * radius, math.sin(a) * radius))
    vb = [bm.verts.new((x, y, z0)) for x, y in pts]
    vt = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((vb[i], vb[j], vt[j], vt[i]))
    bm.faces.new(vt)
    bm.faces.new(list(reversed(vb)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent)


# =====================================================================
# 1. JAMRAH (Authentic Modern Jamarat Monument + Overhead Bridge Canopy!)
# Modeled directly from mina_sv.jpg & mina_sat.jpg!
# =====================================================================
def build_jamrah(M, loc=(0, 0, 0)):
    root = make_root("jamrah", loc)
    # 1. Wide elliptical marble pebble-catching basin (Hawd): 31m x 8.4m, height 1.25m
    add_oval_wall("jm_basin_base", 22.8, 4.35, -0.20, 1.18, 12, M["marble_warm"], root)
    # Rounded marble parapet rim coping around basin edge
    add_oval_wall("jm_basin_rim",  22.8, 4.55, 1.12, 1.32, 12, M["marble"], root)
    # Recessed dark pebble-pit floor inside basin
    add_oval_wall("jm_basin_pit",  22.2, 3.65, 1.18, 1.34, 12, M["pit_dark"], root)

    # 2. Authentic 26m smooth oval-ended Jamrah stoning pillar clad in travertine stone bands!
    add_oval_wall("jm_wall", 23.6, 1.05, 1.20, 13.4, 12, M["stone_jamrah"], root)
    for bz in (3.2, 6.2, 9.2, 12.2):
        add_oval_wall(f"jm_band_{bz:.0f}", 23.6, 1.12, bz, bz + 0.32, 12, M["stone_band"], root)
    add_oval_wall("jm_cap", 23.8, 1.24, 13.2, 13.7, 12, M["marble"], root)

    # 3. Soaring Modern Jamarat Bridge Overhead Ribbed Hall Ceiling & Massive Piers (from mina_sv.jpg!)
    # Twin rows of arched ribs + overhead bright white LED strips spanning 28m across the stoning hall!
    for idx, rx in enumerate((-15.0, -9.0, -3.0, 3.0, 9.0, 15.0)):
        # Curved overhead concrete bridge rib along Y (-13m..+13m)
        rib_pts = []
        for s in range(9):
            t = (s / 8.0) * 2.0 - 1.0  # -1..1
            y = t * 13.5
            z = 13.2 - (t * t) * 1.45
            rib_pts.append(((rx, y, z), 0.34))
        add_tube_curve(f"jm_rib_{idx}", rib_pts, segs=6, mat=M["concrete"], parent=root, smooth=False)
        # Sleek recessed glowing LED ceiling strip parallel to rib
        add_box(f"jm_led_{idx}", (0.28, 22.0, 0.14), loc=(rx + 1.5 if idx < 5 else rx - 1.5, 0, 12.65), mat=M["lamp_white"], parent=root)
    # Longitudinal skylight ceiling spine beams
    for sy in (-12.5, 12.5):
        add_box(f"jm_edge_beam_{sy:.0f}", (36.0, 1.1, 1.3), loc=(0, sy, 11.4), mat=M["marble"], parent=root, bevel=0.06)
        # Massive cylindrical bridge support columns well clear of the stoning walkway (y = +-13.5)
        for sx in (-15.0, 15.0):
            add_cyl(f"jm_pier_{sx:.0f}_{sy:.0f}", 0.95, 0.95, 12.0, segs=12, loc=(sx, sy, 5.8), mat=M["marble_warm"], parent=root)
    return root


# =====================================================================
# 2. TENDA ARAFAH (White Ridged Canvas Maktab Tent with AC & Green Trim)
# =====================================================================
def build_tenda_arafah(M, loc=(0, 0, 0)):
    root = make_root("tenda_arafah", loc)
    W, D, wallH, ridgeH = 8.2, 6.2, 2.55, 1.45
    # Ground carpet floor mat extending slightly into doorway
    add_box("ta_floor", (W + 0.1, D + 0.8, 0.14), loc=(0, -0.35, 0.02), mat=M["burgundy"], parent=root)
    # White canvas side & back walls with subtle ribbed seams
    add_box("ta_body", (W, D, wallH), loc=(0, 0, wallH * 0.5 + 0.05), mat=M["canvas"], parent=root, bevel=0.04)
    # Pitched canvas roof (slightly drooping ridge catenary)
    bm = bmesh.new()
    hw, hd = (W + 0.45) * 0.5, (D + 0.45) * 0.5
    z0, z1 = wallH + 0.02, wallH + ridgeH
    v0 = bm.verts.new((-hw, -hd, z0)); v1 = bm.verts.new((hw, -hd, z0))
    v2 = bm.verts.new((hw,  hd, z0)); v3 = bm.verts.new((-hw,  hd, z0))
    r0 = bm.verts.new((-hw + 0.35, 0, z1)); r1 = bm.verts.new((hw - 0.35, 0, z1))
    bm.faces.new((v0, v1, r1, r0)); bm.faces.new((v2, v3, r0, r1))
    bm.faces.new((v3, v0, r0)); bm.faces.new((v1, v2, r1))
    bm.faces.new((v3, v2, v1, v0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("ta_roof", bm, mat=M["ptfe"], parent=root)
    # Corner aluminum frame poles
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_cyl(f"ta_pole_{sx}_{sy}", 0.06, 0.06, wallH + 0.2, segs=8, loc=(sx * (W * 0.5 + 0.05), sy * (D * 0.5 + 0.05), wallH * 0.5), mat=M["steel"], parent=root)
    # Indonesian Maktab green fascia banner & parted entry doorway (-Y front)
    add_box("ta_valance", (W + 0.42, 0.08, 0.34), loc=(0, -(D * 0.5 + 0.22), wallH - 0.08), mat=M["emerald"], parent=root)
    add_box("ta_door_dark", (2.10, 0.08, 2.15), loc=(0, -(D * 0.5 + 0.01), 1.12), mat=M["pit_dark"], parent=root)
    for sx in (-1, 1):
        add_box(f"ta_flap_{sx}", (0.45, 0.12, 2.18), loc=(sx * 1.18, -(D * 0.5 + 0.06), 1.14), rot=(0, 0, sx * -0.22), mat=M["emerald"], parent=root, bevel=0.01)
    # Side desert AC cooler box
    add_box("ta_ac", (0.72, 1.15, 0.95), loc=(W * 0.5 + 0.38, 0.6, 0.52), mat=M["steel"], parent=root, bevel=0.03)
    add_cyl("ta_acfan", 0.34, 0.34, 0.06, segs=12, loc=(W * 0.5 + 0.74, 0.6, 0.54), rot=(0, math.pi * 0.5, 0), mat=M["metal_dark"], parent=root)
    return root


# =====================================================================
# 3. TENDA MINA (Iconic Fireproof Concave Tensioned Peak Fiberglass Tent!)
# =====================================================================
def build_tenda_mina(M, loc=(0, 0, 0)):
    root = make_root("tenda_mina", loc)
    W = 6.2
    wallH = 2.40
    # Crisp white fireproof composite walls
    add_box("tm_walls", (W, W, wallH), loc=(0, 0, wallH * 0.5), mat=M["canvas"], parent=root, bevel=0.04)
    # Blue/teal Mina sector stripe band
    add_box("tm_band", (W + 0.06, W + 0.06, 0.24), loc=(0, 0, wallH - 0.14), mat=M["blue"], parent=root)
    # Iconic tensioned hyperbolic-concave pyramidal PTFE roof!
    bm = bmesh.new()
    rings_n = 7
    segs_side = 4  # 4-sided square per ring
    eave = W * 0.5 + 0.32
    peak_z = wallH + 2.35
    rings = []
    for j in range(rings_n):
        t = j / (rings_n - 1)  # 0 at eave .. 1 at peak
        # Concave swooping curve (hyperbolic tension membrane!)
        r = eave * ((1.0 - t) ** 1.35)
        z = wallH + (t ** 1.45) * (peak_z - wallH)
        if j == rings_n - 1:
            rings.append([bm.verts.new((0, 0, peak_z))])
        else:
            # 12 points around square perimeter for smooth concave sag between corners
            ring = []
            corners = [(-r, -r), (r, -r), (r, r), (-r, r)]
            for ci in range(4):
                p0 = Vector(corners[ci])
                p1 = Vector(corners[(ci + 1) % 4])
                for s in range(3):
                    u = s / 3.0
                    pt = p0.lerp(p1, u)
                    sag = -0.14 * math.sin(u * math.pi) * (1.0 - t)
                    ring.append(bm.verts.new((pt.x, pt.y, z + sag)))
            rings.append(ring)
    for j in range(rings_n - 1):
        r0, r1 = rings[j], rings[j + 1]
        if len(r1) == 1:
            for i in range(len(r0)):
                bm.faces.new((r0[i], r0[(i + 1) % len(r0)], r1[0]))
        else:
            for i in range(len(r0)):
                i2 = (i + 1) % len(r0)
                bm.faces.new((r0[i], r0[i2], r1[i2], r1[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("tm_roof", bm, mat=M["ptfe"], smooth=True, parent=root)
    # Central steel spire mast & vent cap
    add_cyl("tm_mast", 0.08, 0.05, 0.85, segs=10, loc=(0, 0, peak_z + 0.35), mat=M["steel"], parent=root)
    add_cyl("tm_vcap", 0.32, 0.14, 0.22, segs=12, loc=(0, 0, peak_z + 0.06), mat=M["steel"], parent=root)
    # Steel framed front doorway (-Y) & side AC unit
    add_box("tm_dframe", (1.85, 0.14, 2.08), loc=(0, -(W * 0.5 + 0.02), 1.04), mat=M["steel"], parent=root)
    add_box("tm_door",   (1.62, 0.16, 1.96), loc=(0, -(W * 0.5 + 0.03), 1.00), mat=M["blue"], parent=root)
    add_box("tm_ac",     (0.65, 0.95, 0.88), loc=(W * 0.5 + 0.34, 0.5, 0.48), mat=M["steel"], parent=root, bevel=0.025)
    return root


# =====================================================================
# 4. TUGU JABAL RAHMAH (Iconic White Summit Pillar, from arafah_sv.jpg!)
# =====================================================================
def build_tugu_jabal_rahmah(M, loc=(0, 0, 0)):
    root = make_root("tugu_jabal_rahmah", loc)
    # Rugged granite boulder summit platform
    for bi, (rad, sc, pos, mat) in enumerate([
        (3.2, (1.4, 1.3, 0.55), (0.0, 0.0, 0.45), M["granite1"]),
        (2.1, (1.2, 1.1, 0.60), (-2.4, 1.4, 0.35), M["granite2"]),
        (2.0, (1.3, 1.0, 0.55), (2.3, -1.2, 0.30), M["granite2"]),
        (1.7, (1.1, 1.2, 0.50), (1.4, 2.1, 0.25), M["granite1"]),
    ]):
        add_rock_mass(f"jr_rock_{bi}", rad, sc, pos, 80 + bi, mat, root)
    # Low stone retaining parapet wall & summit concrete terrace
    add_box("jr_terrace", (4.6, 4.6, 0.55), loc=(0, 0, 1.15), mat=M["concrete"], parent=root, bevel=0.04)
    # Iconic tall white square Jabal Rahmah summit pillar (4.5m tall!)
    add_box("jr_pillar", (1.25, 1.25, 4.20), loc=(0, 0, 3.45), mat=M["white"], parent=root, bevel=0.08)
    # Rounded pyramidal cap at summit of pillar (exact shape from arafah_sv.jpg!)
    add_lathe("jr_cap", [(0.84, 5.50), (0.64, 5.82), (0.28, 6.04), (0.0, 6.12)], segs=4, rot=(0, 0, math.pi * 0.25), mat=M["white"], parent=root, smooth=False)
    # Recessed dark info plaques on all 4 faces
    for rot_z in (0, math.pi * 0.5, math.pi, -math.pi * 0.5):
        nx, ny = math.sin(rot_z), -math.cos(rot_z)
        add_box(f"jr_pl_{rot_z:.1f}", (0.82, 0.06, 1.35), loc=(nx * 0.63, ny * 0.63, 3.85), rot=(0, 0, rot_z), mat=M["plaque_dark"], parent=root)
    # Flanking teal PA loudspeaker pole (just like arafah_sv.jpg!)
    add_cyl("jr_spole", 0.045, 0.038, 4.4, segs=8, loc=(2.1, -1.7, 3.2), mat=M["teal"], parent=root)
    add_cyl("jr_horn", 0.22, 0.06, 0.36, segs=10, loc=(2.1, -1.9, 5.1), rot=(math.pi * 0.5 + 0.25, 0, 0), mat=M["white"], parent=root)
    return root


# =====================================================================
# 5. BUS JAMAAH (Sleek Modern Saudi/Indonesian Hajj Coach Bus, 11.6m!)
# =====================================================================
def build_bus_jamaah(M, loc=(0, 0, 0)):
    root = make_root("bus_jamaah", loc)
    # Front faces -Y in Blender (+Z in Akamsi), total length 11.6m, width 2.6m, height 3.6m
    # Main sculpted streamlined coach body
    add_box("bs_body", (2.56, 11.4, 2.86), loc=(0, 0, 2.02), mat=M["white"], parent=root, bevel=0.18, bevel_segs=2)
    # Lower dark chassis skirt & bumpers
    add_box("bs_skirt", (2.52, 11.46, 0.42), loc=(0, 0, 0.68), mat=M["metal_dark"], parent=root, bevel=0.06)
    add_box("bs_bump_f", (2.58, 0.28, 0.38), loc=(0, -5.66, 0.72), mat=M["white"], parent=root, bevel=0.07)
    add_box("bs_bump_r", (2.58, 0.24, 0.38), loc=(0,  5.66, 0.72), mat=M["white"], parent=root, bevel=0.07)

    # Indonesian Hajj Emerald-Green & Gold sweeping livery stripe along both sides & rear
    add_box("bs_liv_g", (2.60, 11.15, 0.36), loc=(0, 0.05, 1.48), mat=M["emerald"], parent=root, bevel=0.02)
    add_box("bs_liv_y", (2.61, 10.95, 0.11), loc=(0, 0.05, 1.72), mat=M["gold"], parent=root, bevel=0.01)

    # Continuous dark tinted panoramic passenger window band on both sides
    add_box("bs_swins", (2.60, 10.35, 1.05), loc=(0, 0.15, 2.48), mat=M["glass"], parent=root, bevel=0.03)
    # Subtle window pillar mullions along side
    for k in range(7):
        wy = -4.2 + k * 1.42
        add_box(f"bs_mul_{k}", (2.62, 0.08, 1.04), loc=(0, wy, 2.48), mat=M["metal_dark"], parent=root)

    # Large curved panoramic front windshield + destination display + side mirrors!
    add_box("bs_wind", (2.34, 0.12, 1.56), loc=(0, -5.66, 2.42), rot=(-0.10, 0, 0), mat=M["glass"], parent=root, bevel=0.04)
    add_box("bs_dest", (1.65, 0.08, 0.22), loc=(0, -5.70, 3.16), mat=M["beacon_gold"], parent=root)
    add_box("bs_grille", (1.35, 0.08, 0.36), loc=(0, -5.74, 1.18), mat=M["metal_dark"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        # Swept-forward coach mirrors
        add_box(f"bs_marm_{sx}", (0.14, 0.38, 0.06), loc=(sx * 1.32, -5.74, 2.52), mat=M["metal_dark"], parent=root)
        add_box(f"bs_mir_{sx}",  (0.14, 0.10, 0.38), loc=(sx * 1.38, -5.88, 2.34), mat=M["metal_dark"], parent=root, bevel=0.02)
        # Glowing LED headlights & red rear taillights
        add_box(f"bs_hl_{sx}", (0.36, 0.08, 0.16), loc=(sx * 0.94, -5.74, 1.12), mat=M["lamp_warm"], parent=root, bevel=0.02)
        add_box(f"bs_tl_{sx}", (0.26, 0.08, 0.44), loc=(sx * 1.02,  5.72, 1.35), mat=M["tail_red"], parent=root, bevel=0.02)

    # Twin streamlined rooftop HVAC air-conditioning pods (essential for Saudi heat!)
    add_box("bs_ac1", (1.85, 3.4, 0.32), loc=(0, -1.6, 3.55), mat=M["white"], parent=root, bevel=0.08)
    add_box("bs_ac2", (1.85, 3.0, 0.32), loc=(0,  2.4, 3.55), mat=M["white"], parent=root, bevel=0.08)

    # 6 Realistic Coach Wheels (1 front axle, 2 rear tandem axles)
    for wy in (-3.65, 2.85, 4.15):
        for sx in (-1, 1):
            add_cyl(f"bs_t_{sx}_{wy:.1f}", 0.50, 0.50, 0.32, segs=16, loc=(sx * 1.18, wy, 0.50), rot=(0, math.pi * 0.5, 0), mat=M["rubber"], parent=root)
            add_cyl(f"bs_r_{sx}_{wy:.1f}", 0.28, 0.28, 0.35, segs=12, loc=(sx * 1.18, wy, 0.50), rot=(0, math.pi * 0.5, 0), mat=M["steel"], parent=root)
    return root


# =====================================================================
# 6. POHON KURMA (Authentic Arabian Date Palm — Phoenix dactylifera!)
# =====================================================================
def add_date_frond(name, root_pt, yaw, rise, droop, length, mat_stem, mat_leaf, parent):
    bm_st = bmesh.new()
    bm_lf = bmesh.new()
    segs = 8
    d_xy = Vector((math.cos(yaw), math.sin(yaw), 0))
    s_xy = Vector((-math.sin(yaw), math.cos(yaw), 0))
    org = Vector(root_pt)
    pts = [org + d_xy * (i / segs * length) + Vector((0, 0, math.sin(i / segs * math.pi * 0.72) * rise - ((i / segs) ** 2.0) * droop)) for i in range(segs + 1)]
    for i in range(segs):
        p0, p1 = pts[i], pts[i + 1]
        w = 0.042 * (1.0 - i / segs * 0.68)
        bm_st.faces.new((bm_st.verts.new(p0 - s_xy * w), bm_st.verts.new(p0 + s_xy * w), bm_st.verts.new(p1 + s_xy * w), bm_st.verts.new(p1 - s_xy * w)))
    for i in range(1, segs):
        t = i / segs
        pa = pts[i - 1].lerp(pts[i], 0.25)
        pb = pts[i].lerp(pts[min(segs, i + 1)], 0.75)
        bw = math.sin(t * math.pi) * 0.56 + 0.14
        for side in (-1, 1):
            ta = pa + s_xy * (side * bw) + d_xy * 0.18 + Vector((0, 0, -bw * 0.28 + 0.06))
            tb = pb + s_xy * (side * bw * 0.88) + d_xy * 0.20 + Vector((0, 0, -bw * 0.30 + 0.05))
            bm_lf.faces.new((bm_lf.verts.new(pa + Vector((0, 0, 0.01))), bm_lf.verts.new(pb + Vector((0, 0, 0.01))), bm_lf.verts.new(tb + Vector((0, 0, 0.005))), bm_lf.verts.new(ta + Vector((0, 0, 0.005)))))
            bm_lf.faces.new((bm_lf.verts.new(ta - Vector((0, 0, 0.01))), bm_lf.verts.new(tb - Vector((0, 0, 0.01))), bm_lf.verts.new(pb - Vector((0, 0, 0.005))), bm_lf.verts.new(pa - Vector((0, 0, 0.005)))))
    bmesh.ops.recalc_face_normals(bm_st, faces=bm_st.faces)
    create_obj(f"{name}_st", bm_st, mat=mat_stem, smooth=True, parent=parent)
    create_obj(f"{name}_lf", bm_lf, mat=mat_leaf, smooth=False, parent=parent)


def build_pohon_kurma(M, loc=(0, 0, 0)):
    root = make_root("pohon_kurma", loc)
    # Stout fibrous diamond-textured Arabian date palm trunk (thicker & straighter than beach coconut palm)
    trunk_pts = [
        ((0.0, 0.0, -0.25), 0.38), ((0.01, 0.0, 0.8), 0.32), ((0.04, 0.01, 2.0), 0.30),
        ((0.07, 0.02, 3.4), 0.29), ((0.08, 0.02, 4.8), 0.29), ((0.06, 0.01, 6.0), 0.34),
    ]
    add_tube_curve("dk_trunk", trunk_pts, segs=10, mat=M["palm_bark"], parent=root, smooth=False)
    # Fibrous leaf-base crown rings along trunk
    for i in range(1, 10):
        z = 0.55 * i
        add_cyl(f"dk_ring_{i}", 0.34, 0.31, 0.16, segs=8, loc=(0.05 * (i / 10), 0.01, z), mat=M["neem_bark"], parent=root, smooth=False)

    crown = (0.06, 0.01, 6.02)
    # 4 Golden hanging date fruit bunches (kurma)
    for k in range(4):
        a = k / 4 * math.tau + 0.3
        add_sphere(f"dk_dates_{k}", 0.24, segs=8, rings=6, scale=(0.85, 0.85, 1.55),
                   loc=(crown[0] + math.cos(a) * 0.44, crown[1] + math.sin(a) * 0.44, crown[2] - 0.36), mat=M["date_gold"], parent=root)

    # Dense 14-frond Date Palm crown (lower drooping, mid arching, upper rising!)
    for k in range(8):
        add_date_frond(f"dk_lo_{k}", crown, k / 8 * math.tau, rise=0.65, droop=1.45, length=3.1, mat_stem=M["palm_bark"], mat_leaf=M["palm_leaf"], parent=root)
    for k in range(6):
        add_date_frond(f"dk_hi_{k}", (crown[0], crown[1], crown[2] + 0.16), k / 6 * math.tau + 0.4, rise=1.15, droop=0.55, length=2.4, mat_stem=M["palm_leaf"], mat_leaf=M["palm_leaf_lt"], parent=root)
    return root


# =====================================================================
# 7. POHON NIMBA (Arabian Neem Shade Tree — Arafah & Muzdalifah!)
# =====================================================================
def build_pohon_nimba(M, loc=(0, 0, 0)):
    root = make_root("pohon_nimba", loc)
    add_tube_curve("nm_trunk", [
        ((0, 0, -0.20), 0.28), ((0.03, 0, 0.9), 0.22), ((0.06, -0.02, 2.0), 0.17), ((0.02, 0, 2.8), 0.12)
    ], segs=8, mat=M["neem_bark"], parent=root)
    for bi, tip in enumerate([(1.05, 0.55, 3.2), (-1.10, -0.45, 3.1), (0.25, -1.05, 3.15), (-0.45, 1.0, 3.25)]):
        add_tube_curve(f"nm_br_{bi}", [((0.04, 0, 2.05), 0.12), (tip, 0.06)], segs=6, mat=M["neem_bark"], parent=root)
    for ci, (pos, rad, sc, mat, sd) in enumerate([
        ((0.0, 0.0, 4.1),  1.75, (1.28, 1.25, 0.72), M["neem_leaf1"], 31),
        ((1.2, 0.6, 3.6),  1.20, (1.20, 1.15, 0.72), M["neem_leaf2"], 32),
        ((-1.2, -0.5, 3.5),1.25, (1.15, 1.20, 0.74), M["neem_leaf1"], 33),
        ((0.3, -1.1, 3.6), 1.15, (1.22, 1.12, 0.70), M["neem_leaf2"], 34),
        ((-0.5, 1.1, 3.7), 1.15, (1.15, 1.22, 0.72), M["neem_leaf1"], 35),
    ]):
        add_rock_mass(f"nm_can_{ci}", rad, sc, pos, sd, mat, root, subdiv=2, smooth=True)
    return root


# =====================================================================
# 8. BATU GURUN (Hejaz Granite Desert Boulders)
# =====================================================================
def build_batu_gurun(M, loc=(0, 0, 0)):
    root = make_root("batu_gurun", loc)
    add_rock_mass("bg_1", 1.35, (1.35, 1.05, 0.72), (0, 0, 0.55), 91, M["granite1"], root, subdiv=2, smooth=False)
    add_rock_mass("bg_2", 0.85, (1.15, 0.95, 0.68), (1.15, 0.55, 0.34), 92, M["granite2"], root, subdiv=2, smooth=False)
    add_rock_mass("bg_3", 0.62, (1.20, 1.00, 0.58), (-0.95, -0.48, 0.24), 93, M["granite1"], root, subdiv=1, smooth=False)
    return root


# =====================================================================
# 9. DISPENSER ZAMZAM (Iconic Masjidil Haram Zamzam Cooler Drum)
# =====================================================================
def build_dispenser_zamzam(M, loc=(0, 0, 0)):
    root = make_root("dispenser_zamzam", loc)
    # Carved cream-marble pedestal cabinet + stainless drip basin
    add_box("zm_stand", (0.86, 0.68, 0.88), loc=(0, 0, 0.44), mat=M["marble_warm"], parent=root, bevel=0.03)
    add_box("zm_top",   (0.92, 0.74, 0.08), loc=(0, 0, 0.90), mat=M["marble"], parent=root, bevel=0.02)
    add_box("zm_drip",  (0.34, 0.22, 0.04), loc=(0, -0.26, 0.95), mat=M["steel"], parent=root)
    # Iconic cylindrical beige-white Zamzam insulated drum + blue lid + tap
    add_cyl("zm_drum",  0.30, 0.30, 0.74, segs=18, loc=(-0.06, 0.04, 1.31), mat=M["cream"], parent=root)
    add_cyl("zm_ring",  0.315, 0.315, 0.06, segs=18, loc=(-0.06, 0.04, 1.65), mat=M["marble"], parent=root)
    add_cyl("zm_lid",   0.31, 0.29, 0.09, segs=18, loc=(-0.06, 0.04, 1.72), mat=M["blue"], parent=root)
    add_cyl("zm_tap",   0.035, 0.030, 0.14, segs=8, loc=(-0.06, -0.28, 1.08), rot=(math.pi * 0.5, 0, 0), mat=M["steel"], parent=root)
    # Stacked disposable paper cup dispenser tube beside the drum!
    add_cyl("zm_cups",  0.075, 0.075, 0.48, segs=12, loc=(0.30, -0.08, 1.18), mat=M["white"], parent=root)
    add_cyl("zm_cupcap",0.082, 0.082, 0.04, segs=12, loc=(0.30, -0.08, 1.43), mat=M["blue"], parent=root)
    return root


# =====================================================================
# 10. KIPAS MISTING (Real Makkah / Mina High-Pressure Misting Fan Tower!)
# =====================================================================
def build_kipas_misting(M, loc=(0, 0, 0)):
    root = make_root("kipas_misting", loc)
    # Concrete base plinth + tall steel mast + water feed pipe
    add_cyl("km_base", 0.38, 0.30, 0.56, segs=8, loc=(0, 0, 0.24), mat=M["concrete"], parent=root, smooth=False)
    add_cyl("km_pole", 0.09, 0.075, 4.30, segs=12, loc=(0, 0, 2.45), mat=M["steel"], parent=root)
    add_cyl("km_pipe", 0.022, 0.022, 4.10, segs=6, loc=(0.11, 0, 2.35), mat=M["bronze"], parent=root)
    # Sleek hooded industrial axial fan housing facing -Y (+Z in Akamsi)
    add_cyl("km_shroud", 0.56, 0.52, 0.52, segs=18, loc=(0, -0.18, 4.42), rot=(math.pi * 0.5, 0, 0), mat=M["white"], parent=root)
    add_cyl("km_motor",  0.18, 0.16, 0.56, segs=12, loc=(0, -0.14, 4.42), rot=(math.pi * 0.5, 0, 0), mat=M["metal_dark"], parent=root)
    # 5 Industrial fan blades inside shroud
    for k in range(5):
        a = k / 5 * math.tau
        add_box(f"km_bl_{k}", (0.14, 0.04, 0.44), loc=(math.cos(a) * 0.24, -0.26, 4.42 + math.sin(a) * 0.24),
                rot=(0.35, a + math.pi * 0.5, 0), mat=M["metal_dark"], parent=root)
    # Brass misting nozzle halo ring around front lip
    for k in range(8):
        a = k / 8 * math.tau
        add_sphere(f"km_noz_{k}", 0.032, segs=6, rings=5, loc=(math.cos(a) * 0.48, -0.46, 4.42 + math.sin(a) * 0.48), mat=M["gold"], parent=root)
    return root


# =====================================================================
# 11. TEMPAT WUDHU (Authentic Miqat Marble Ablution Pavilion)
# =====================================================================
def build_tempat_wudhu(M, loc=(0, 0, 0)):
    root = make_root("tempat_wudhu", loc)
    # Tiled marble floor deck + water trough + back splash wall
    add_box("tw_deck",   (4.5, 1.9, 0.26), loc=(0, 0, 0.06), mat=M["marble_warm"], parent=root, bevel=0.02)
    add_box("tw_trough", (4.2, 0.72, 0.72), loc=(0, 0.28, 0.52), mat=M["marble"], parent=root, bevel=0.03)
    add_box("tw_drain",  (3.9, 0.44, 0.05), loc=(0, 0.28, 0.88), mat=M["steel"], parent=root)
    add_box("tw_wall",   (4.3, 0.18, 1.48), loc=(0, 0.68, 0.90), mat=M["marble_warm"], parent=root, bevel=0.02)
    # 4 Curved stainless steel faucets + 4 seated marble wudhu stools in front!
    for idx, fx in enumerate((-1.5, -0.5, 0.5, 1.5)):
        add_cyl(f"tw_tapv_{idx}", 0.025, 0.025, 0.24, segs=8, loc=(fx, 0.52, 1.06), mat=M["steel"], parent=root)
        add_cyl(f"tw_taph_{idx}", 0.022, 0.022, 0.22, segs=8, loc=(fx, 0.42, 1.15), rot=(math.pi * 0.5, 0, 0), mat=M["steel"], parent=root)
        add_cyl(f"tw_stool_{idx}", 0.20, 0.22, 0.46, segs=12, loc=(fx, -0.52, 0.40), mat=M["marble"], parent=root)
    # Overhead emerald-trimmed shade canopy
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_cyl(f"tw_post_{sx}_{sy}", 0.075, 0.075, 2.75, segs=10, loc=(sx * 2.08, sy * 0.78, 1.54), mat=M["marble"], parent=root)
    add_box("tw_canopy", (4.7, 2.2, 0.18), loc=(0, 0, 2.94), mat=M["marble"], parent=root, bevel=0.03)
    add_box("tw_trim",   (4.74, 2.24, 0.10), loc=(0, 0, 2.86), mat=M["emerald"], parent=root)
    return root


# =====================================================================
# 12. KIOS CUKUR (Makkah / Mina Barber Booth)
# =====================================================================
def build_kios_cukur(M, loc=(0, 0, 0)):
    root = make_root("kios_cukur", loc)
    add_box("kc_base",   (3.5, 2.8, 0.34), loc=(0, 0, 0.06), mat=M["marble_warm"], parent=root, bevel=0.02)
    add_box("kc_back",   (3.2, 0.20, 2.55), loc=(0, 1.22, 1.48), mat=M["marble"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        add_box(f"kc_side_{sx}", (0.20, 2.6, 2.55), loc=(sx * 1.52, 0.0, 1.48), mat=M["marble"], parent=root, bevel=0.02)
    # Clean interior mirror, counter & barber chair visible through glass!
    add_box("kc_mirror", (1.8, 0.06, 1.10), loc=(0, 1.08, 1.58), mat=M["glass_bright"], parent=root)
    add_box("kc_shelf",  (2.0, 0.34, 0.08), loc=(0, 0.94, 0.92), mat=M["marble_warm"], parent=root)
    add_cyl("kc_cbase",  0.28, 0.24, 0.52, segs=12, loc=(0, 0.15, 0.48), mat=M["steel"], parent=root)
    add_box("kc_cseat",  (0.58, 0.54, 0.12), loc=(0, 0.15, 0.78), mat=M["metal_dark"], parent=root, bevel=0.03)
    add_box("kc_cback",  (0.56, 0.12, 0.62), loc=(0, 0.42, 1.12), mat=M["metal_dark"], parent=root, bevel=0.03)
    # Storefront glass + emerald awning canopy + rotating barber pole!
    add_box("kc_glass",  (2.75, 0.05, 2.22), loc=(0, -1.24, 1.36), mat=M["glass_bright"], parent=root)
    add_box("kc_roof",   (3.75, 3.25, 0.32), loc=(0, -0.18, 2.86), mat=M["emerald"], parent=root, bevel=0.03)
    add_box("kc_gold",   (3.80, 0.08, 0.10), loc=(0, -1.78, 2.86), mat=M["gold"], parent=root)
    # Iconic striped barber pole on front-right corner
    add_cyl("kc_bp_cap1",0.11, 0.11, 0.10, segs=12, loc=(1.55, -1.36, 2.02), mat=M["steel"], parent=root)
    add_cyl("kc_bp_cap2",0.11, 0.11, 0.10, segs=12, loc=(1.55, -1.36, 1.04), mat=M["steel"], parent=root)
    for bi, (bz, bmat) in enumerate([(1.20, M["red"]), (1.42, M["white"]), (1.64, M["blue"]), (1.86, M["red"])]):
        add_cyl(f"kc_bp_{bi}", 0.095, 0.095, 0.22, segs=12, loc=(1.55, -1.36, bz), mat=bmat, parent=root)
    return root


# =====================================================================
# 13. LAMPU MENARA (Tall Muzdalifah / Arafah Floodlight Mast — from muzdalifah_sv.jpg!)
# =====================================================================
def build_lampu_menara(M, loc=(0, 0, 0)):
    root = make_root("lampu_menara", loc)
    # Heavy square concrete anchor block + tall tapered grey steel mast with white & teal bands!
    add_box("lm_base",  (1.05, 1.05, 0.72), loc=(0, 0, 0.24), mat=M["concrete"], parent=root, bevel=0.04)
    add_cyl("lm_mast",  0.18, 0.11, 11.5, segs=12, loc=(0, 0, 6.25), mat=M["steel"], parent=root)
    add_cyl("lm_bandw", 0.195, 0.185, 1.40, segs=12, loc=(0, 0, 1.55), mat=M["white"], parent=root)
    add_cyl("lm_bandt", 0.190, 0.185, 0.45, segs=12, loc=(0, 0, 2.45), mat=M["teal"], parent=root)
    # Crown crossbars with 4 warm high-output stadium floodlights + 2 PA horns!
    add_cyl("lm_ring",  0.75, 0.75, 0.12, segs=12, loc=(0, 0, 11.85), mat=M["metal_dark"], parent=root)
    for k in range(4):
        a = k / 4 * math.tau + math.pi * 0.25
        fx, fy = math.cos(a) * 0.75, math.sin(a) * 0.75
        add_box(f"lm_flb_{k}", (0.42, 0.22, 0.28), loc=(fx, fy, 11.95), rot=(0.45, 0, a + math.pi * 0.5), mat=M["metal_dark"], parent=root)
        add_box(f"lm_flg_{k}", (0.36, 0.08, 0.22), loc=(fx * 1.06, fy * 1.06, 11.86), rot=(0.45, 0, a + math.pi * 0.5), mat=M["lamp_warm"], parent=root)
    return root


# =====================================================================
# 14–18: PAPAN INFO, BENDERA ROMBONGAN, TIKAR, KERIKIL, PENANDA RITUAL
# =====================================================================
def build_papan_info(M, loc=(0, 0, 0)):
    root = make_root("papan_info", loc)
    add_box("pi_plinth", (2.15, 0.48, 0.24), loc=(0, 0, 0.08), mat=M["marble_warm"], parent=root, bevel=0.02)
    for sx in (-1, 1):
        add_cyl(f"pi_post_{sx}", 0.055, 0.055, 2.35, segs=10, loc=(sx * 0.92, 0, 1.24), mat=M["bronze"], parent=root)
    add_box("pi_frame", (1.96, 0.10, 1.22), loc=(0, 0, 1.78), mat=M["emerald"], parent=root, bevel=0.02)
    add_box("pi_face",  (1.74, 0.13, 0.92), loc=(0, 0, 1.72), mat=M["cream"], parent=root)
    add_box("pi_hdr",   (1.74, 0.14, 0.18), loc=(0, 0, 2.22), mat=M["gold"], parent=root)
    return root


def build_bendera_rombongan(M, loc=(0, 0, 0)):
    root = make_root("bendera_rombongan", loc)
    add_cyl("br_base", 0.22, 0.14, 0.16, segs=12, loc=(0, 0, 0.08), mat=M["metal_dark"], parent=root)
    add_cyl("br_pole", 0.032, 0.024, 3.45, segs=10, loc=(0, 0, 1.76), mat=M["steel"], parent=root)
    add_sphere("br_fin", 0.06, segs=10, rings=8, loc=(0, 0, 3.52), mat=M["gold"], parent=root)
    # Gently waving Indonesian KBIHU rombongan flag!
    bm = bmesh.new()
    cols, rows = 8, 3
    gf, gb = [], []
    for j in range(rows + 1):
        v = j / rows
        z = 2.62 + v * 0.72
        rf, rb = [], []
        for i in range(cols + 1):
            u = i / cols
            x = 0.03 + u * 1.10
            y = math.sin(u * math.tau * 0.9) * 0.065 * u
            rf.append(bm.verts.new((x, y - 0.012, z)))
            rb.append(bm.verts.new((x, y + 0.012, z)))
        gf.append(rf); gb.append(rb)
    for j in range(rows):
        for i in range(cols):
            bm.faces.new((gf[j][i], gf[j][i + 1], gf[j + 1][i + 1], gf[j + 1][i]))
            bm.faces.new((gb[j][i], gb[j + 1][i], gb[j + 1][i + 1], gb[j][i + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    create_obj("br_cloth", bm, mat=M["emerald"], smooth=True, parent=root)
    add_box("br_emblem", (0.28, 0.06, 0.28), loc=(0.56, 0.0, 2.98), mat=M["gold"], parent=root, bevel=0.01)
    # Subtle red-white Indonesian ribbon tie at top of flagstaff
    add_box("br_id_r", (0.22, 0.05, 0.06), loc=(0.14, 0, 3.40), mat=M["red"], parent=root)
    add_box("br_id_w", (0.22, 0.05, 0.06), loc=(0.14, 0, 3.34), mat=M["white"], parent=root)
    return root


def build_tikar(M, loc=(0, 0, 0)):
    root = make_root("tikar", loc)
    # Woven burgundy & gold Indonesian/Persian Sajadah with mihrab arch trim
    add_box("tk_mat",    (1.22, 2.20, 0.036), loc=(0, 0, 0.018), mat=M["burgundy"], parent=root, bevel=0.008)
    add_box("tk_border", (1.06, 2.02, 0.042), loc=(0, 0, 0.021), mat=M["gold"], parent=root)
    add_box("tk_inner",  (0.92, 1.86, 0.045), loc=(0, 0, 0.023), mat=M["burgundy"], parent=root)
    add_box("tk_mihrab", (0.68, 0.44, 0.048), loc=(0, -0.58, 0.025), mat=M["gold"], parent=root)
    for sy in (-1, 1):
        add_box(f"tk_fringe_{sy}", (1.18, 0.08, 0.018), loc=(0, sy * 1.14, 0.010), mat=M["cream"], parent=root)
    return root


def build_kerikil(M, loc=(0, 0, 0)):
    root = make_root("kerikil", loc)
    # Cluster of 7 sculpted chickpea-sized desert pebbles + subtle golden halo ring so easy to spot at night
    offsets = [(0, 0, 0.04, 0.065), (0.11, 0.06, 0.035, 0.055), (-0.09, 0.09, 0.035, 0.052),
               (0.05, -0.11, 0.032, 0.050), (-0.12, -0.05, 0.034, 0.048), (0.14, -0.04, 0.030, 0.044), (-0.02, 0.14, 0.030, 0.045)]
    for i, (x, y, z, r) in enumerate(offsets):
        add_rock_mass(f"kr_p_{i}", r, (1.15, 0.92, 0.72), (x, y, z), 150 + i, M["pebble"], root, subdiv=1, smooth=False)
    # Subtle golden ring (hollow torus-like ring via lathe, not blinding flat disc!)
    add_lathe("kr_halo", [(0.26, 0.012), (0.34, 0.016), (0.34, 0.008), (0.26, 0.006)], segs=20, mat=M["beacon_gold"], parent=root, cap_bottom=False, cap_top=False)
    return root


def build_penanda_ritual(M, loc=(0, 0, 0)):
    root = make_root("penanda_ritual", loc)
    # Sleek translucent-looking golden target ring + slender floating compass diamond (tasteful & crisp!)
    add_lathe("pr_ring_o", [(1.25, 0.02), (1.42, 0.04), (1.42, 0.01), (1.25, 0.01)], segs=28, mat=M["beacon_gold"], parent=root, cap_bottom=False, cap_top=False)
    add_lathe("pr_ring_i", [(0.65, 0.02), (0.76, 0.035), (0.76, 0.01), (0.65, 0.01)], segs=24, mat=M["emerald"], parent=root, cap_bottom=False, cap_top=False)
    add_cyl("pr_beam", 0.045, 0.022, 2.8, segs=10, loc=(0, 0, 1.45), mat=M["beacon_gold"], parent=root)
    add_lathe("pr_gem", [(0.0, 2.65), (0.22, 2.95), (0.0, 3.25)], segs=6, mat=M["beacon_gold"], parent=root, smooth=False)
    return root


def main():
    ensure_scene("Akamsi_Manasik_Props")
    M = make_props_mats()

    builders = [
        ("jamrah",            build_jamrah,            (0, 0, 0),     True, 2.6),
        ("tenda_arafah",      build_tenda_arafah,      (26, 0, 0),    True, 1.8),
        ("tenda_mina",        build_tenda_mina,        (38, 0, 0),    True, 1.8),
        ("tugu_jabal_rahmah", build_tugu_jabal_rahmah, (48, 0, 0),    True, 1.8),
        ("bus_jamaah",        build_bus_jamaah,        (-24, 0, 0),   True, 1.6),
        ("pohon_kurma",       build_pohon_kurma,       (-14, -14, 0), True, 1.6),
        ("pohon_nimba",       build_pohon_nimba,       (-6, -14, 0),  True, 1.6),
        ("batu_gurun",        build_batu_gurun,        (2, -14, 0),   True, 1.2),
        ("dispenser_zamzam",  build_dispenser_zamzam,  (8, -14, 0),   True, 0.9),
        ("kipas_misting",     build_kipas_misting,     (12, -14, 0),  True, 1.2),
        ("tempat_wudhu",      build_tempat_wudhu,      (18, -14, 0),  True, 1.6),
        ("kios_cukur",        build_kios_cukur,        (26, -14, 0),  True, 1.6),
        ("lampu_menara",      build_lampu_menara,      (34, -14, 0),  False, 1.5),
        ("papan_info",        build_papan_info,        (40, -14, 0),  True, 1.0),
        ("bendera_rombongan", build_bendera_rombongan, (44, -14, 0),  True, 0.8),
        ("tikar",             build_tikar,             (48, -14, 0),  False, 0.5),
        ("kerikil",           build_kerikil,           (52, -14, 0),  True, 0.4),
        ("penanda_ritual",    build_penanda_ritual,    (56, -14, 0),  False, 0.5),
    ]

    for idx, (name, fn, loc, do_ao, ao_d) in enumerate(builders):
        root = fn(M, loc=loc)
        out_path = os.path.join(PREFAB_DIR, f"{name}.akmesh")
        export_hierarchy_to_akmesh(
            root, out_path,
            bake_ao=do_ao, ao_samples=12, ao_dist=ao_d, ao_strength=0.34,
            ground_ao=0.10, ground_ao_height=0.45, seed=500 + idx
        )

    blend_path = os.path.join(BLEND_DIR, "akamsi_manasik_props.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"Saved Blender file: {blend_path}")


if __name__ == "__main__":
    main()
