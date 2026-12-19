import bpy
import bmesh
import math
import os
import struct
import random
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

AKAMSI_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PREFAB_DIR = os.path.join(AKAMSI_ROOT, "assets", "models", "prefabs")
CHAR_DIR = os.path.join(AKAMSI_ROOT, "assets", "models", "characters")
BLEND_DIR = os.path.join(AKAMSI_ROOT, "assets", "models")

os.makedirs(PREFAB_DIR, exist_ok=True)
os.makedirs(CHAR_DIR, exist_ok=True)


def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def ensure_scene(name):
    if name in bpy.data.scenes:
        sc = bpy.data.scenes[name]
    else:
        sc = bpy.data.scenes.new(name)
    bpy.context.window.scene = sc
    # Clear existing objects in this scene
    for obj in list(sc.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    # Setup nice preview lighting & camera
    world = bpy.data.worlds.get(f"{name}_World") or bpy.data.worlds.new(f"{name}_World")
    sc.world = world
    world.use_nodes = True
    bg = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
    if bg:
        bg.inputs[0].default_value = (0.35, 0.52, 0.78, 1.0)
        bg.inputs[1].default_value = 0.8

    sun_data = bpy.data.lights.new(f"{name}_Sun", type="SUN")
    sun_data.energy = 3.5
    sun_data.color = (1.0, 0.95, 0.86)
    sun_obj = bpy.data.objects.new(f"{name}_Sun", sun_data)
    sc.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = Euler((math.radians(48), math.radians(15), math.radians(-35)), "XYZ")

    fill_data = bpy.data.lights.new(f"{name}_Fill", type="SUN")
    fill_data.energy = 1.0
    fill_data.color = (0.65, 0.78, 1.0)
    fill_obj = bpy.data.objects.new(f"{name}_Fill", fill_data)
    sc.collection.objects.link(fill_obj)
    fill_obj.rotation_euler = Euler((math.radians(60), 0, math.radians(145)), "XYZ")

    cam_data = bpy.data.cameras.new(f"{name}_Cam")
    cam_obj = bpy.data.objects.new(f"{name}_Cam", cam_data)
    sc.collection.objects.link(cam_obj)
    sc.camera = cam_obj
    return sc


def make_mat(name, srgb, roughness=0.72, emissive=0.0, metallic=0.0, jitter=0.025):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    lin = (srgb_to_linear(srgb[0]), srgb_to_linear(srgb[1]), srgb_to_linear(srgb[2]), 1.0)
    bsdf.inputs["Base Color"].default_value = lin
    bsdf.inputs["Roughness"].default_value = roughness
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = metallic
    if emissive > 0.0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = lin
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emissive * 2.5
    mat["ak_r"] = float(srgb[0])
    mat["ak_g"] = float(srgb[1])
    mat["ak_b"] = float(srgb[2])
    mat["ak_rough"] = float(roughness)
    mat["ak_emissive"] = float(emissive)
    mat["ak_jitter"] = float(jitter)
    return mat


def create_obj(name, bm, mat=None, smooth=False, parent=None, location=(0, 0, 0), rotation=(0, 0, 0), bevel=0.0, bevel_segs=2, subsurf=0):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = location
    obj.rotation_euler = rotation
    if parent is not None:
        obj.parent = parent
    if mat is not None:
        obj.data.materials.append(mat)
    if smooth:
        for poly in mesh.polygons:
            poly.use_smooth = True
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = bevel_segs
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(32)
        mod.harden_normals = False
    if subsurf > 0:
        mod = obj.modifiers.new("Subsurf", "SUBSURF")
        mod.levels = subsurf
        mod.render_levels = subsurf
    return obj


def add_box(name, size, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, parent=None, bevel=0.0, bevel_segs=1, smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc, rotation=rot, bevel=bevel, bevel_segs=bevel_segs)


def add_cyl(name, radius_bottom, radius_top, depth, segs=16, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, parent=None, smooth=True, cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=radius_bottom, radius2=radius_top, depth=depth)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc, rotation=rot)


def add_sphere(name, radius, segs=16, rings=12, scale=(1, 1, 1), loc=(0, 0, 0), rot=(0, 0, 0), mat=None, parent=None, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc, rotation=rot)


def add_lathe(name, profile_rz, segs=18, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, parent=None, smooth=True, cap_bottom=True, cap_top=True, scale_xy=(1.0, 1.0)):
    """profile_rz: list of (radius, z) from bottom to top."""
    bm = bmesh.new()
    rings = []
    for r, z in profile_rz:
        if r <= 1e-5:
            v = bm.verts.new((0.0, 0.0, z))
            rings.append([v])
        else:
            ring = []
            for s in range(segs):
                a = s / segs * math.tau
                ring.append(bm.verts.new((math.cos(a) * r * scale_xy[0], math.sin(a) * r * scale_xy[1], z)))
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
    return create_obj(name, bm, mat=mat, smooth=smooth, parent=parent, location=loc, rotation=rot)


def add_prism_gable(name, width, depth, height, loc=(0, 0, 0), mat=None, parent=None):
    """Triangular gable wall / roof solid. Ridge along X (width), slopes along Y (depth), height along Z."""
    bm = bmesh.new()
    hw, hd = width * 0.5, depth * 0.5
    v0 = bm.verts.new((-hw, -hd, 0))
    v1 = bm.verts.new((hw, -hd, 0))
    v2 = bm.verts.new((hw, hd, 0))
    v3 = bm.verts.new((-hw, hd, 0))
    r0 = bm.verts.new((-hw, 0, height))
    r1 = bm.verts.new((hw, 0, height))
    bm.faces.new((v0, v1, r1, r0))
    bm.faces.new((v2, v3, r0, r1))
    bm.faces.new((v3, v0, r0))
    bm.faces.new((v1, v2, r1))
    bm.faces.new((v3, v2, v1, v0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=False, parent=parent, location=loc)


def add_tiled_slope(name, width, slope_len, tile_cols, tile_rows, tile_thick=0.055, mat=None, parent=None, loc=(0, 0, 0), rot=(0, 0, 0)):
    """Creates a realistic Indonesian corrugated terracotta clay-tile (genteng) roof slope plane."""
    bm = bmesh.new()
    hw = width * 0.5
    # Build wave profile across X and stepped laps along Y (slope)
    xs = tile_cols * 2
    ys = tile_rows
    grid_top = []
    grid_bot = []
    for j in range(ys + 1):
        v_frac = j / ys
        y = (v_frac - 0.5) * slope_len
        # Subtle tile-step undulation along slope
        step_z = (j % 2) * 0.012
        row_t = []
        row_b = []
        for i in range(xs + 1):
            u_frac = i / xs
            x = (u_frac - 0.5) * width
            wave = math.sin(u_frac * tile_cols * math.tau) * 0.044
            z_top = tile_thick * 0.5 + wave + step_z
            z_bot = -tile_thick * 0.5
            row_t.append(bm.verts.new((x, y, z_top)))
            row_b.append(bm.verts.new((x, y, z_bot)))
        grid_top.append(row_t)
        grid_bot.append(row_b)

    for j in range(ys):
        for i in range(xs):
            bm.faces.new((grid_top[j][i], grid_top[j][i + 1], grid_top[j + 1][i + 1], grid_top[j + 1][i]))
            bm.faces.new((grid_bot[j][i], grid_bot[j + 1][i], grid_bot[j + 1][i + 1], grid_bot[j][i + 1]))

    # Side borders
    for i in range(xs):
        bm.faces.new((grid_bot[0][i], grid_bot[0][i + 1], grid_top[0][i + 1], grid_top[0][i]))
        bm.faces.new((grid_top[ys][i], grid_top[ys][i + 1], grid_bot[ys][i + 1], grid_bot[ys][i]))
    for j in range(ys):
        bm.faces.new((grid_top[j][0], grid_top[j + 1][0], grid_bot[j + 1][0], grid_bot[j][0]))
        bm.faces.new((grid_bot[j][xs], grid_bot[j + 1][xs], grid_top[j + 1][xs], grid_top[j][xs]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return create_obj(name, bm, mat=mat, smooth=False, parent=parent, location=loc, rotation=rot)


def add_tiled_gable_roof(prefix, width, depth, height, eave_z, mat_tile, mat_ridge, mat_fascia, parent, tile_cols=16, tile_rows=6):
    """Complete two-slope tiled roof with ridge cap (bubungan) and fascia trim (lisplang)."""
    half_d = depth * 0.5
    slope_len = math.hypot(half_d, height)
    pitch = math.atan2(height, half_d)
    objs = []
    # Front slope (-Y side, tilting down toward -Y)
    objs.append(add_tiled_slope(
        f"{prefix}_front", width, slope_len, tile_cols, tile_rows,
        mat=mat_tile, parent=parent,
        loc=(0, -half_d * 0.5, eave_z + height * 0.5),
        rot=(pitch, 0, 0),
    ))
    # Back slope (+Y side, tilting down toward +Y)
    objs.append(add_tiled_slope(
        f"{prefix}_back", width, slope_len, tile_cols, tile_rows,
        mat=mat_tile, parent=parent,
        loc=(0, half_d * 0.5, eave_z + height * 0.5),
        rot=(-pitch, 0, 0),
    ))
    # Ridge cap (bubungan)
    objs.append(add_cyl(
        f"{prefix}_ridge", 0.13, 0.13, width + 0.12, segs=10,
        loc=(0, 0, eave_z + height + 0.04), rot=(0, math.pi * 0.5, 0),
        mat=mat_ridge, parent=parent, smooth=True
    ))
    # Fascia boards along eaves (front and back)
    objs.append(add_box(f"{prefix}_fascia_f", (width + 0.04, 0.06, 0.16), loc=(0, -half_d, eave_z - 0.03), mat=mat_fascia, parent=parent, bevel=0.01))
    objs.append(add_box(f"{prefix}_fascia_b", (width + 0.04, 0.06, 0.16), loc=(0, half_d, eave_z - 0.03), mat=mat_fascia, parent=parent, bevel=0.01))
    return objs


def add_window(prefix, loc, width, height, mat_frame, mat_glass, mat_shutter, mat_sill, parent, rot_z=0.0, shutters=True, canopy=True):
    """Detailed Indonesian wooden window with frame, mullions, glass, sill, shutters, and optional concrete topi/canopy."""
    root = bpy.data.objects.new(prefix, None)
    bpy.context.scene.collection.objects.link(root)
    root.parent = parent
    root.location = loc
    root.rotation_euler = (0, 0, rot_z)
    f = 0.08
    # Outer frame
    add_box(f"{prefix}_ft", (width, 0.14, f), loc=(0, 0, height * 0.5 - f * 0.5), mat=mat_frame, parent=root, bevel=0.008)
    add_box(f"{prefix}_fb", (width, 0.14, f), loc=(0, 0, -height * 0.5 + f * 0.5), mat=mat_frame, parent=root, bevel=0.008)
    add_box(f"{prefix}_fl", (f, 0.14, height), loc=(-width * 0.5 + f * 0.5, 0, 0), mat=mat_frame, parent=root, bevel=0.008)
    add_box(f"{prefix}_fr", (f, 0.14, height), loc=(width * 0.5 - f * 0.5, 0, 0), mat=mat_frame, parent=root, bevel=0.008)
    # Cross mullions
    add_box(f"{prefix}_mv", (0.045, 0.08, height - f), loc=(0, -0.01, 0), mat=mat_frame, parent=root)
    add_box(f"{prefix}_mh", (width - f, 0.08, 0.045), loc=(0, -0.01, 0.08), mat=mat_frame, parent=root)
    # Recessed glass pane
    add_box(f"{prefix}_glass", (width - f * 1.6, 0.03, height - f * 1.6), loc=(0, 0.02, 0), mat=mat_glass, parent=root)
    # Sill
    add_box(f"{prefix}_sill", (width + 0.16, 0.22, 0.07), loc=(0, -0.04, -height * 0.5 - 0.03), mat=mat_sill, parent=root, bevel=0.012)
    # Louvered side shutters
    if shutters:
        sw = width * 0.34
        for side in (-1, 1):
            add_box(f"{prefix}_sh_{side}", (sw, 0.05, height - 0.04),
                    loc=(side * (width * 0.5 + sw * 0.45), -0.07, 0),
                    rot=(0, 0, side * -0.18), mat=mat_shutter, parent=root, bevel=0.008)
    if canopy:
        add_box(f"{prefix}_canopy", (width + 0.26, 0.32, 0.08), loc=(0, -0.10, height * 0.5 + 0.10), rot=(0.18, 0, 0), mat=mat_sill, parent=root, bevel=0.012)
    return root


def add_door(prefix, loc, width, height, mat_frame, mat_panel, mat_brass, mat_glass, parent, rot_z=0.0, transom=True):
    """Detailed paneled Indonesian wooden door with frame, recessed panels, brass handle, and optional glass transom (bovenlicht)."""
    root = bpy.data.objects.new(prefix, None)
    bpy.context.scene.collection.objects.link(root)
    root.parent = parent
    root.location = loc
    root.rotation_euler = (0, 0, rot_z)
    f = 0.09
    add_box(f"{prefix}_fl", (f, 0.16, height), loc=(-width * 0.5 + f * 0.5, 0, height * 0.5), mat=mat_frame, parent=root, bevel=0.01)
    add_box(f"{prefix}_fr", (f, 0.16, height), loc=(width * 0.5 - f * 0.5, 0, height * 0.5), mat=mat_frame, parent=root, bevel=0.01)
    add_box(f"{prefix}_ft", (width + 0.08, 0.18, f), loc=(0, 0, height + f * 0.4), mat=mat_frame, parent=root, bevel=0.01)
    # Door leaf
    add_box(f"{prefix}_leaf", (width - f * 1.6, 0.07, height - 0.04), loc=(0, 0.01, height * 0.5), mat=mat_panel, parent=root, bevel=0.01)
    # Raised molding panels (upper & lower)
    pw = width - f * 2.8
    add_box(f"{prefix}_p1", (pw, 0.03, height * 0.36), loc=(0, -0.03, height * 0.72), mat=mat_frame, parent=root, bevel=0.008)
    add_box(f"{prefix}_p2", (pw, 0.03, height * 0.34), loc=(0, -0.03, height * 0.27), mat=mat_frame, parent=root, bevel=0.008)
    # Brass doorknob
    add_sphere(f"{prefix}_knob", 0.042, segs=10, rings=8, loc=(width * 0.32, -0.06, height * 0.48), mat=mat_brass, parent=root)
    # Transom vent (bovenlicht)
    if transom:
        th = 0.32
        add_box(f"{prefix}_tr_f", (width + 0.04, 0.14, th), loc=(0, 0.01, height + f + th * 0.5), mat=mat_frame, parent=root, bevel=0.008)
        add_box(f"{prefix}_tr_g", (width - 0.14, 0.04, th - 0.10), loc=(0, 0.02, height + f + th * 0.5), mat=mat_glass, parent=root)
    return root


def _fibonacci_hemisphere(n):
    dirs = []
    golden = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(n):
        z = (i + 0.5) / n  # 0..1
        r = math.sqrt(max(0.0, 1.0 - z * z))
        th = golden * i
        dirs.append(Vector((math.cos(th) * r, math.sin(th) * r, z)))
    return dirs


_HEMI_DIRS = {}


def get_hemi_dirs(n):
    if n not in _HEMI_DIRS:
        _HEMI_DIRS[n] = _fibonacci_hemisphere(n)
    return _HEMI_DIRS[n]


def collect_hierarchy_meshes(root_obj):
    out = []
    def walk(o):
        if o.type == "MESH":
            out.append(o)
        for ch in o.children:
            walk(ch)
    walk(root_obj)
    return out


def export_hierarchy_to_akmesh(
    root_obj,
    filepath,
    bake_ao=True,
    ao_samples=16,
    ao_dist=1.6,
    ao_strength=0.42,
    ground_ao=0.18,
    ground_ao_height=0.55,
    tint_neutral=False,
    seed=1,
):
    """
    Evaluates all modifiers in root_obj's hierarchy, converts from root_obj's local frame (or world)
    into Akamsi Y-up (+Z front) coordinates, bakes raytraced vertex Ambient Occlusion using BVHTree,
    and writes a compact binary AKM1 .akmesh file (<65535 verts).
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()
    mesh_objs = collect_hierarchy_meshes(root_obj)
    if not mesh_objs:
        raise RuntimeError(f"No mesh objects under {root_obj.name}")

    inv_root = root_obj.matrix_world.inverted()

    # Build combined bmesh for BVH AO raycasting (in root-local Blender Z-up space)
    bm_bvh = bmesh.new()
    # Collect evaluated triangles per mesh object
    raw_tris = []  # list of (p0, p1, p2, n0, n1, n2, rgb, emissive, rough, jitter)

    for obj in mesh_objs:
        eval_obj = obj.evaluated_get(depsgraph)
        me = eval_obj.to_mesh()
        if not me or len(me.polygons) == 0:
            if me:
                eval_obj.to_mesh_clear()
            continue

        # Local-to-root transform
        xf = inv_root @ obj.matrix_world
        nxf = xf.to_3x3().inverted().transposed()

        # Copy geometry into BVH bmesh
        bm_tmp = bmesh.new()
        bm_tmp.from_mesh(me)
        bmesh.ops.transform(bm_tmp, matrix=xf, verts=bm_tmp.verts)
        bmesh.ops.triangulate(bm_tmp, faces=bm_tmp.faces)
        for f in bm_tmp.faces:
            verts_bvh = [bm_bvh.verts.new(v.co) for v in f.verts]
            try:
                bm_bvh.faces.new(verts_bvh)
            except ValueError:
                pass
        bm_tmp.free()

        me.calc_loop_triangles()
        # Access loop normals (Blender 4.1+/5.x uses corner_normals)
        corner_normals = me.corner_normals if hasattr(me, "corner_normals") else None

        mats = eval_obj.data.materials
        for tri in me.loop_triangles:
            mat = mats[tri.material_index] if (mats and tri.material_index < len(mats)) else None
            if tint_neutral:
                mul = float(mat.get("ak_tint_mul", 1.0)) if mat else 1.0
                rgb = (mul, mul, mul)
                emissive = float(mat.get("ak_emissive", 0.0)) if mat else 0.0
                rough = float(mat.get("ak_rough", 0.65)) if mat else 0.65
                jitter = 0.0
                # Allow fixed accents (e.g. black belt/buttons/sclera) if mat has ak_fixed_color
                if mat and mat.get("ak_fixed_color", False):
                    rgb = (float(mat.get("ak_r", 1.0)), float(mat.get("ak_g", 1.0)), float(mat.get("ak_b", 1.0)))
            else:
                if mat is not None:
                    rgb = (float(mat.get("ak_r", 0.8)), float(mat.get("ak_g", 0.8)), float(mat.get("ak_b", 0.8)))
                    emissive = float(mat.get("ak_emissive", 0.0))
                    rough = float(mat.get("ak_rough", 0.72))
                    jitter = float(mat.get("ak_jitter", 0.02))
                else:
                    rgb = (0.8, 0.8, 0.8)
                    emissive = 0.0
                    rough = 0.72
                    jitter = 0.02

            ps = []
            ns = []
            for li, vi in zip(tri.loops, tri.vertices):
                p = xf @ me.vertices[vi].co
                if corner_normals is not None and tri.use_smooth:
                    n = (nxf @ corner_normals[li].vector).normalized()
                elif tri.use_smooth:
                    n = (nxf @ me.vertices[vi].normal).normalized()
                else:
                    n = (nxf @ tri.normal).normalized()
                if n.length < 1e-5:
                    n = Vector((0, 0, 1))
                ps.append(p)
                ns.append(n)
            raw_tris.append((ps[0], ps[1], ps[2], ns[0], ns[1], ns[2], rgb, emissive, rough, jitter))

        eval_obj.to_mesh_clear()

    bvh = BVHTree.FromBMesh(bm_bvh) if (bake_ao and len(bm_bvh.faces) > 0) else None
    bm_bvh.free()

    # Deduplicate vertices by quantized (pos, normal, rgb, mat) so mesh stays compact
    vert_map = {}
    verts_pos = []     # Blender Z-up for AO, then converted on write
    verts_nrm = []
    verts_rgb = []
    verts_mat = []
    verts_jit = []
    indices = []

    def add_vert(p, n, rgb, em, rough, jit):
        key = (
            round(p.x, 4), round(p.y, 4), round(p.z, 4),
            round(n.x, 2), round(n.y, 2), round(n.z, 2),
            round(rgb[0], 3), round(rgb[1], 3), round(rgb[2], 3),
            round(em, 2), round(rough, 2),
        )
        idx = vert_map.get(key)
        if idx is None:
            idx = len(verts_pos)
            vert_map[key] = idx
            verts_pos.append(p)
            verts_nrm.append(n)
            verts_rgb.append(rgb)
            verts_mat.append((em, rough))
            verts_jit.append(jit)
        return idx

    for p0, p1, p2, n0, n1, n2, rgb, em, rough, jit in raw_tris:
        i0 = add_vert(p0, n0, rgb, em, rough, jit)
        i1 = add_vert(p1, n1, rgb, em, rough, jit)
        i2 = add_vert(p2, n2, rgb, em, rough, jit)
        if i0 != i1 and i1 != i2 and i2 != i0:
            indices.extend((i0, i1, i2))

    vcount = len(verts_pos)
    if vcount > 65535:
        raise RuntimeError(f"Mesh {root_obj.name} has {vcount} verts (>65535 limit)! Reduce subdivision.")

    # Compute raytraced vertex AO + grounding darkening + subtle organic color variation
    hemi = get_hemi_dirs(ao_samples)
    rng = random.Random(seed)
    final_colors = []

    for i in range(vcount):
        p = verts_pos[i]
        n = verts_nrm[i]
        r, g, b = verts_rgb[i]
        em, rough = verts_mat[i]
        jit = verts_jit[i]

        ao = 1.0
        if bvh is not None and em < 0.05:
            # Build tangent basis around n
            up = Vector((0, 0, 1)) if abs(n.z) < 0.92 else Vector((1, 0, 0))
            t1 = up.cross(n).normalized()
            t2 = n.cross(t1).normalized()
            origin = p + n * 0.012
            occ = 0.0
            for hd in hemi:
                ray_dir = (t1 * hd.x + t2 * hd.y + n * hd.z).normalized()
                hit = bvh.ray_cast(origin, ray_dir, ao_dist)
                if hit[0] is not None:
                    d = hit[3]
                    occ += (1.0 - min(d / ao_dist, 1.0)) ** 1.4
            occ /= len(hemi)
            # Linear AO clamped to realistic soft shadow floor, then gamma-encoded for sRGB vertex color!
            ao_linear = max(0.56, 1.0 - occ * ao_strength * 1.15)
            ao = ao_linear ** (1.0 / 2.2)

        if ground_ao > 0.0 and em < 0.05 and p.z < ground_ao_height:
            gfrac = max(0.0, min(1.0, p.z / ground_ao_height))
            g_lin = 1.0 - (ground_ao * 0.75) * (1.0 - gfrac) ** 1.6
            ao *= (g_lin ** (1.0 / 2.2))

        if jit > 0.0 and em < 0.05:
            # Deterministic spatially-coherent jitter
            h = math.sin(p.x * 12.9898 + p.y * 78.233 + p.z * 37.719) * 43758.5453
            noise = (h - math.floor(h)) - 0.5
            ao *= (1.0 + noise * jit * 2.0)

        cr = max(0, min(255, int(r * ao * 255)))
        cg = max(0, min(255, int(g * ao * 255)))
        cb = max(0, min(255, int(b * ao * 255)))
        final_colors.append((cr, cg, cb, 255))

    # Write binary AKM1 transforming Blender (x, y, z) -> Akamsi Y-up (x, z, -y)
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    min_a = [1e9, 1e9, 1e9]
    max_a = [-1e9, -1e9, -1e9]
    with open(filepath, "wb") as f:
        f.write(b"AKM1")
        f.write(struct.pack("<II", vcount, len(indices)))
        for p in verts_pos:
            ax, ay, az = p.x, p.z, -p.y
            if ax < min_a[0]: min_a[0] = ax
            if ay < min_a[1]: min_a[1] = ay
            if az < min_a[2]: min_a[2] = az
            if ax > max_a[0]: max_a[0] = ax
            if ay > max_a[1]: max_a[1] = ay
            if az > max_a[2]: max_a[2] = az
            f.write(struct.pack("<fff", ax, ay, az))
        for n in verts_nrm:
            f.write(struct.pack("<fff", n.x, n.z, -n.y))
        for c in final_colors:
            f.write(struct.pack("<BBBB", c[0], c[1], c[2], c[3]))
        for em, rough in verts_mat:
            f.write(struct.pack("<ff", em, rough))
        for idx in indices:
            f.write(struct.pack("<H", idx))

    size_kb = os.path.getsize(filepath) / 1024.0
    print(f"[AKM1] {os.path.basename(filepath)}: {vcount} verts, {len(indices)//3} tris, {size_kb:.1f} KB, "
          f"bounds X[{min_a[0]:.2f},{max_a[0]:.2f}] Y[{min_a[1]:.2f},{max_a[1]:.2f}] Z[{min_a[2]:.2f},{max_a[2]:.2f}]")
    return vcount, len(indices) // 3
