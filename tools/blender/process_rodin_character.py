"""
Akamsi Rodin 3D Character Post-Processor, Auto-Rigger & Animator (Blender 5.2 CLI)
Usage:
  blender --background --python tools/blender/process_rodin_character.py -- <input.glb> <output.glb> [height_m] [rig_type]

rig_type:
  humanoid  (default) - 12-bone articulated humanoid rig (Idle, Walk, Run, Cheer, Pray)
  stout               - broad-shouldered giant/stout rig (Buto Ijo, Pak RT, Bang Jago)
  shroud              - 4-bone spine rig for hopping/floating spirits (Pocong, Lelembut, Kuntilanak)
"""
import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Euler, Matrix

argv = sys.argv
args = argv[argv.index("--") + 1:] if "--" in argv else []
if len(args) < 2:
    print("Usage: ... -- <input.glb> <output.glb> [height_m] [rig_type]")
    sys.exit(1)

IN_GLB = os.path.abspath(args[0])
OUT_GLB = os.path.abspath(args[1])
TARGET_H = float(args[2]) if len(args) >= 3 else 1.74
RIG_TYPE = args[3] if len(args) >= 4 else "humanoid"
TARGET_TRIS = int(args[4]) if len(args) >= 5 else 5200
TEX_SIZE = int(args[5]) if len(args) >= 6 else 512

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=IN_GLB)

# 1. Join all imported mesh objects into one clean character mesh
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
if not meshes:
    raise RuntimeError(f"No mesh objects in {IN_GLB}")

bpy.ops.object.select_all(action='DESELECT')
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
mesh_obj = bpy.context.view_layer.objects.active
mesh_obj.name = "RodinChar"

# Clear parent & apply all transforms cleanly
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# Delete leftover empties/cameras/lights
for o in list(bpy.data.objects):
    if o != mesh_obj:
        bpy.data.objects.remove(o, do_unlink=True)

# 2. Normalize bounding box: feet at Z=0, centered X/Y, exact height = TARGET_H, facing -Y in Blender (= +Z in glTF/Raylib)
verts = mesh_obj.data.vertices
xs = [v.co.x for v in verts]
ys = [v.co.y for v in verts]
zs = [v.co.z for v in verts]
min_z, max_z = min(zs), max(zs)
cur_h = max(1e-4, max_z - min_z)
scale_f = TARGET_H / cur_h
cx = (min(xs) + max(xs)) * 0.5
cy = (min(ys) + max(ys)) * 0.5

for v in verts:
    v.co.x = (v.co.x - cx) * scale_f
    v.co.y = (v.co.y - cy) * scale_f
    v.co.z = (v.co.z - min_z) * scale_f
mesh_obj.data.update()

# 3. Clean UV-preserving Decimation so real-time CPU/GPU skinning is blazing fast while keeping crisp facial detail
tri_count = sum(max(1, len(p.vertices) - 2) for p in mesh_obj.data.polygons)
if tri_count > TARGET_TRIS:
    ratio = max(0.08, min(0.95, TARGET_TRIS / float(tri_count)))
    mod = mesh_obj.modifiers.new("Decimate", 'DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

# Clean degenerate geometry & recalculate smooth normals
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=0.0004)
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode='OBJECT')
for p in mesh_obj.data.polygons:
    p.use_smooth = True

# 4. Optimize material: keep ONLY downscaled crisp baseColor JPEG (removes heavy 2K normal/MR PNGs for ~200 KB GLBs!)
if mesh_obj.data.materials:
    mat = mesh_obj.data.materials[0]
    if mat and mat.use_nodes:
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        base_img = None
        if bsdf:
            # Find image linked to Base Color
            bc_in = bsdf.inputs.get("Base Color")
            if bc_in and bc_in.is_linked:
                src = bc_in.links[0].from_node
                if src.type == 'TEX_IMAGE' and src.image:
                    base_img = src.image
            # Remove normal / metallic-roughness / occlusion links so glTF only exports compact BaseColor!
            for inp_name in ("Metallic", "Roughness", "Normal", "Specular IOR Level"):
                inp = bsdf.inputs.get(inp_name)
                if inp:
                    for lk in list(inp.links):
                        nt.links.remove(lk)
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = 0.72
            if "Metallic" in bsdf.inputs:
                bsdf.inputs["Metallic"].default_value = 0.0
        # Remove unused image nodes
        for n in list(nt.nodes):
            if n.type == 'TEX_IMAGE' and n.image != base_img:
                nt.nodes.remove(n)
            elif n.type == 'NORMAL_MAP':
                nt.nodes.remove(n)
        # Resize base color image to TEX_SIZE x TEX_SIZE & pack as compact JPEG
        if base_img:
            if base_img.size[0] > TEX_SIZE or base_img.size[1] > TEX_SIZE:
                base_img.scale(TEX_SIZE, TEX_SIZE)
            base_img.file_format = 'JPEG'
            tmp_jpg = OUT_GLB + ".tmp_albedo.jpg"
            bpy.context.scene.render.image_settings.file_format = 'JPEG'
            bpy.context.scene.render.image_settings.quality = 88
            base_img.save_render(tmp_jpg) if False else None
            # Save resized pixels directly as JPEG via image.save_render or filepath_raw
            old_fmt = base_img.file_format
            base_img.filepath_raw = tmp_jpg
            base_img.file_format = 'JPEG'
            base_img.save()
            # Reload compact JPEG and pack it cleanly
            new_img = bpy.data.images.load(tmp_jpg)
            new_img.pack()
            for n in nt.nodes:
                if n.type == 'TEX_IMAGE':
                    n.image = new_img
            try:
                os.remove(tmp_jpg)
            except OSError:
                pass

# Purge orphan images
for img in list(bpy.data.images):
    if img.users == 0:
        bpy.data.images.remove(img)

# 5. Measure anatomical landmarks directly from the normalized mesh vertices!
vcoords = [v.co.copy() for v in mesh_obj.data.vertices]
H = TARGET_H

def slice_x_extent(z_lo, z_hi):
    pts = [p.x for p in vcoords if z_lo <= p.z <= z_hi]
    if not pts:
        return (-0.15 * H, 0.15 * H)
    return (min(pts), max(pts))

def slice_center_y(z_lo, z_hi, x_lim=None):
    pts = [p.y for p in vcoords if z_lo <= p.z <= z_hi and (x_lim is None or abs(p.x) <= x_lim)]
    return sum(pts) / len(pts) if pts else 0.0

# Estimate arm angle & shoulder/hip X from actual silhouette
arm_min_x, arm_max_x = slice_x_extent(0.45 * H, 0.72 * H)
hand_reach = max(abs(arm_min_x), abs(arm_max_x))
hip_min_x, hip_max_x = slice_x_extent(0.42 * H, 0.50 * H)
foot_min_x, foot_max_x = slice_x_extent(0.01 * H, 0.08 * H)

# 6. Build clean anatomical Armature
arm_data = bpy.data.armatures.new("CharRig")
arm_obj = bpy.data.objects.new("CharRig", arm_data)
bpy.context.scene.collection.objects.link(arm_obj)
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones

def add_bone(name, head, tail, parent=None, connect=False):
    b = eb.new(name)
    b.head = Vector(head)
    b.tail = Vector(tail)
    if parent:
        b.parent = eb[parent]
        b.use_connect = connect
    return b

if RIG_TYPE == "shroud":
    # 4-bone spine rig for Pocong / Lelembut / Kuntilanak
    add_bone("Hips",  (0, 0, 0.08 * H), (0, 0, 0.42 * H))
    add_bone("Spine", (0, 0, 0.42 * H), (0, 0, 0.72 * H), "Hips", True)
    add_bone("Chest", (0, 0, 0.72 * H), (0, 0, 0.84 * H), "Spine", True)
    add_bone("Head",  (0, 0, 0.84 * H), (0, 0, 0.99 * H), "Chest", True)
else:
    # Detect natural hip/shoulder/arm geometry for humanoid or stout giant!
    stout = (RIG_TYPE == "stout")
    hip_z   = (0.47 if not stout else 0.46) * H
    waist_z = (0.58 if not stout else 0.57) * H
    chest_z = (0.74 if not stout else 0.75) * H
    neck_z  = (0.80 if not stout else 0.80) * H
    head_z  = 0.98 * H
    knee_z  = 0.25 * H
    ankle_z = 0.05 * H

    sh_x = min(hand_reach * 0.48, (0.14 if not stout else 0.19) * H)
    el_x = min(hand_reach * 0.74, (0.21 if not stout else 0.26) * H)
    wr_x = min(hand_reach * 0.94, (0.28 if not stout else 0.31) * H)
    sh_z = (0.76 if not stout else 0.74) * H
    el_z = (0.61 if not stout else 0.59) * H
    wr_z = (0.48 if not stout else 0.45) * H

    leg_x = min(max(abs(foot_min_x), abs(foot_max_x)) * 0.52, (0.085 if not stout else 0.115) * H)
    cy_body = slice_center_y(0.45 * H, 0.75 * H, x_lim=sh_x * 0.8)

    add_bone("Hips",  (0, cy_body, hip_z),   (0, cy_body, waist_z))
    add_bone("Spine", (0, cy_body, waist_z), (0, cy_body, chest_z), "Hips", True)
    add_bone("Chest", (0, cy_body, chest_z), (0, cy_body, neck_z),  "Spine", True)
    add_bone("Head",  (0, cy_body, neck_z),  (0, cy_body, head_z),  "Chest", True)

    # Note: In Blender (+X is character's LEFT when facing -Y, -X is character's RIGHT!)
    for side, sx in (("L", 1.0), ("R", -1.0)):
        add_bone(f"UpperArm_{side}", (sx * sh_x, cy_body, sh_z), (sx * el_x, cy_body, el_z), "Chest", False)
        add_bone(f"Forearm_{side}",  (sx * el_x, cy_body, el_z), (sx * wr_x, cy_body - 0.02 * H, wr_z), f"UpperArm_{side}", True)
        add_bone(f"Thigh_{side}",    (sx * leg_x, cy_body, hip_z), (sx * leg_x * 1.05, cy_body, knee_z), "Hips", False)
        add_bone(f"Shin_{side}",     (sx * leg_x * 1.05, cy_body, knee_z), (sx * leg_x * 1.08, cy_body, ankle_z), f"Thigh_{side}", True)

bpy.ops.object.mode_set(mode='OBJECT')

# 7. Bind Mesh to Armature with ARMATURE_AUTO (heat weights!) + nearest-bone safety net for any unweighted verts!
bpy.ops.object.select_all(action='DESELECT')
mesh_obj.select_set(True)
arm_obj.select_set(True)
bpy.context.view_layer.objects.active = arm_obj
try:
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    auto_ok = True
except Exception as ex:
    print("ARMATURE_AUTO failed, falling back to envelope/nearest:", ex)
    bpy.ops.object.parent_set(type='ARMATURE_NAME')
    auto_ok = False

# Safety net: guarantee EVERY single vertex has total bone weight > 0 (prevents stray spikes!)
bone_segs = []
for b in arm_data.bones:
    bone_segs.append((b.name, b.head_local.copy(), b.tail_local.copy()))

def pt_seg_dist(p, a, b):
    ab = b - a
    l2 = ab.length_squared
    if l2 < 1e-8:
        return (p - a).length
    t = max(0.0, min(1.0, (p - a).dot(ab) / l2))
    return (p - (a + ab * t)).length

fixed_verts = 0
for v in mesh_obj.data.vertices:
    total_w = sum(g.weight for g in v.groups)
    if total_w < 0.01:
        best_b = min(bone_segs, key=lambda bs: pt_seg_dist(v.co, bs[1], bs[2]))[0]
        vg = mesh_obj.vertex_groups.get(best_b) or mesh_obj.vertex_groups.new(name=best_b)
        vg.add([v.index], 1.0, 'REPLACE')
        fixed_verts += 1

# Limit max bone influences per vertex to 4 (glTF/Raylib standard) & normalize!
bpy.context.view_layer.objects.active = mesh_obj
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
print(f"Rigged ({RIG_TYPE}): auto={auto_ok}, fixed_orphan_verts={fixed_verts}, verts={len(mesh_obj.data.vertices)}, tris={sum(max(1,len(p.vertices)-2) for p in mesh_obj.data.polygons)}")

# 8. Bake 5 crisp loopable animations into glTF Actions (Idle, Walk, Run, Cheer, Pray)!
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode='POSE')
for pb in arm_obj.pose.bones:
    pb.rotation_mode = 'XYZ'

FPS = 24
FRAMES = 24

def bake_action(act_name, pose_fn):
    act = bpy.data.actions.new(name=act_name)
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    for f in range(FRAMES + 1):
        bpy.context.scene.frame_set(f)
        t = (f % FRAMES) / float(FRAMES)  # 0..1 loopable (frame FRAMES == frame 0)
        for pb in arm_obj.pose.bones:
            pb.location = (0, 0, 0)
            pb.rotation_euler = (0, 0, 0)
            pb.scale = (1, 1, 1)
        pose_fn(arm_obj.pose.bones, t)
        for pb in arm_obj.pose.bones:
            pb.keyframe_insert(data_path="location", frame=f)
            pb.keyframe_insert(data_path="rotation_euler", frame=f)
    # Push onto NLA track so glTF exporter includes ALL actions cleanly!
    tr = arm_obj.animation_data.nla_tracks.new()
    tr.name = act_name
    st = tr.strips.new(act_name, 0, act)
    st.action_frame_end = FRAMES
    arm_obj.animation_data.action = None

if RIG_TYPE == "shroud":
    def anim_idle(pb, t):
        s = math.sin(t * math.tau)
        pb["Hips"].location = (0, 0, 0.03 * s)
        pb["Spine"].rotation_euler = (0.04 * s, 0, 0.03 * math.cos(t * math.tau))
        pb["Head"].rotation_euler = (-0.03 * s, 0, 0.04 * s)
    def anim_walk(pb, t):
        hop = abs(math.sin(t * math.tau))
        pb["Hips"].location = (0, 0, 0.16 * hop)
        pb["Hips"].rotation_euler = (0.12 * hop, 0, 0.05 * math.sin(t * math.tau))
        pb["Spine"].rotation_euler = (0.08 * hop, 0, 0)
    def anim_run(pb, t):
        hop = abs(math.sin(t * math.tau))
        pb["Hips"].location = (0, 0, 0.24 * hop)
        pb["Hips"].rotation_euler = (0.20 * hop, 0, 0)
    def anim_cheer(pb, t):
        s = math.sin(t * math.tau * 2)
        pb["Spine"].rotation_euler = (0.14 * s, 0, 0.12 * s)
    def anim_pray(pb, t):
        pb["Spine"].rotation_euler = (0.12, 0, 0)
else:
    # Note on bone local rotations in Blender for our A-pose armature:
    # Rotating UpperArm_L around local Z/Y brings arm down/forward; let's use WORLD-aligned axes via bone matrices!
    def rot_world(pbone, rx, ry, rz):
        # Apply desired world-space Euler (X=pitch fwd/back, Y=roll out/in, Z=yaw) cleanly to pose bone!
        m_world = Euler((rx, ry, rz), 'XYZ').to_matrix()
        bm = pbone.bone.matrix_local.to_3x3()
        m_local = bm.inverted() @ m_world @ bm
        pbone.rotation_euler = m_local.to_euler('XYZ')

    # How much to relax arms down from A-pose toward sides (in world Y roll: L is +X so +Y rolls arm down; R is -X so -Y rolls arm down!)
    arm_relax = 0.26 if RIG_TYPE != "stout" else 0.18

    def anim_idle(pb, t):
        s = math.sin(t * math.tau)
        pb["Hips"].location = (0, 0, 0.012 * s)
        rot_world(pb["Spine"], 0.02 * s, 0, 0)
        rot_world(pb["Head"], -0.02 * s, 0, 0.03 * math.sin(t * math.tau))
        rot_world(pb["UpperArm_L"], 0.04,  arm_relax + 0.02 * s, 0)
        rot_world(pb["UpperArm_R"], 0.04, -arm_relax - 0.02 * s, 0)
        rot_world(pb["Forearm_L"], -0.14, 0, 0)
        rot_world(pb["Forearm_R"], -0.14, 0, 0)

    def anim_walk(pb, t):
        s = math.sin(t * math.tau)
        c = math.cos(t * math.tau)
        bob = abs(s) * 0.032
        pb["Hips"].location = (0, 0, bob)
        rot_world(pb["Hips"], 0.04, 0.03 * s, 0.05 * s)
        rot_world(pb["Spine"], 0.04, 0, -0.07 * s)
        rot_world(pb["Head"], -0.04, 0, 0.02 * s)
        # Legs swing cleanly in world X (negative X pitch swings foot FORWARD toward -Y!)
        rot_world(pb["Thigh_L"], -0.44 * s, 0, 0)
        rot_world(pb["Thigh_R"],  0.44 * s, 0, 0)
        rot_world(pb["Shin_L"],  max(0.0, 0.52 * c), 0, 0)
        rot_world(pb["Shin_R"],  max(0.0, -0.52 * c), 0, 0)
        # Arms counter-swing naturally!
        rot_world(pb["UpperArm_L"],  0.42 * s,  arm_relax, 0)
        rot_world(pb["UpperArm_R"], -0.42 * s, -arm_relax, 0)
        rot_world(pb["Forearm_L"],  -0.25 - max(0.0, -0.25 * s), 0, 0)
        rot_world(pb["Forearm_R"],  -0.25 - max(0.0,  0.25 * s), 0, 0)

    def anim_run(pb, t):
        s = math.sin(t * math.tau)
        c = math.cos(t * math.tau)
        bob = abs(s) * 0.055
        pb["Hips"].location = (0, 0, bob)
        rot_world(pb["Hips"], 0.10, 0.04 * s, 0.07 * s)
        rot_world(pb["Spine"], 0.10, 0, -0.10 * s)
        rot_world(pb["Head"], -0.12, 0, 0)
        rot_world(pb["Thigh_L"], -0.72 * s, 0, 0)
        rot_world(pb["Thigh_R"],  0.72 * s, 0, 0)
        rot_world(pb["Shin_L"],  max(0.0, 0.88 * c) + 0.12, 0, 0)
        rot_world(pb["Shin_R"],  max(0.0, -0.88 * c) + 0.12, 0, 0)
        rot_world(pb["UpperArm_L"],  0.70 * s,  arm_relax, 0)
        rot_world(pb["UpperArm_R"], -0.70 * s, -arm_relax, 0)
        rot_world(pb["Forearm_L"],  -0.85, 0, 0)
        rot_world(pb["Forearm_R"],  -0.85, 0, 0)

    def anim_cheer(pb, t):
        s = math.sin(t * math.tau * 2)
        pb["Hips"].location = (0, 0, abs(math.sin(t * math.tau)) * 0.04)
        rot_world(pb["Spine"], -0.05, 0, 0)
        rot_world(pb["UpperArm_L"], -1.65, -0.25, 0)
        rot_world(pb["UpperArm_R"], -2.15 + 0.28 * s, 0.25, 0)
        rot_world(pb["Forearm_L"], -0.35, 0, 0)
        rot_world(pb["Forearm_R"], -0.45 + 0.20 * s, 0, 0)

    def anim_pray(pb, t):
        s = math.sin(t * math.tau)
        rot_world(pb["Spine"], 0.08, 0, 0)
        rot_world(pb["Head"], 0.16 + 0.03 * s, 0, 0)
        rot_world(pb["UpperArm_L"], -0.65,  arm_relax * 0.7, 0)
        rot_world(pb["UpperArm_R"], -0.65, -arm_relax * 0.7, 0)
        rot_world(pb["Forearm_L"],  -0.95, -0.20, 0)
        rot_world(pb["Forearm_R"],  -0.95,  0.20, 0)

bake_action("Idle",  anim_idle)
bake_action("Walk",  anim_walk)
bake_action("Run",   anim_run)
bake_action("Cheer", anim_cheer)
bake_action("Pray",  anim_pray)

bpy.ops.object.mode_set(mode='OBJECT')

# 9. Export compact skinned & animated GLB for Raylib 7.0!
os.makedirs(os.path.dirname(OUT_GLB), exist_ok=True)
bpy.ops.export_scene.gltf(
    filepath=OUT_GLB,
    export_format='GLB',
    export_yup=True,
    export_apply=False,
    export_texcoords=True,
    export_normals=True,
    export_materials='EXPORT',
    export_image_format='JPEG',
    export_image_quality=88,
    export_skins=True,
    export_animations=True,
    export_animation_mode='NLA_TRACKS',
    export_frame_range=True,
    export_optimize_animation_size=False,
    export_force_sampling=True,
)
sz_kb = os.path.getsize(OUT_GLB) / 1024.0
print(f"[RODIN->AKAMSI] Exported {OUT_GLB} ({sz_kb:.1f} KB)")
