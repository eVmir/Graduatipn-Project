"""Build the stylized goat factory worker and export Blender + Unity assets.

Run with:
    blender --background --python CreateGoatWorker.py
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector


HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(HERE)
MODEL_DIR = os.path.join(PROJECT_DIR, "Assets", "Characters", "GoatFactoryWorker", "Models")
os.makedirs(MODEL_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)


clear_scene()
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.0
scene.render.engine = "BLENDER_EEVEE_NEXT"
scene.render.resolution_x = 1200
scene.render.resolution_y = 1500
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.film_transparent = False
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "Medium High Contrast"
scene.view_settings.exposure = 0.0
scene.view_settings.gamma = 1.0
workbench = scene.display.shading
workbench.light = "STUDIO"
workbench.color_type = "MATERIAL"
workbench.show_shadows = False
workbench.show_cavity = False
workbench.show_object_outline = True
workbench.object_outline_color = (0.0, 0.0, 0.0)
workbench.background_type = "WORLD"


def make_collection(name):
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    return collection


model_collection = make_collection("GOAT WORKER - export meshes")
stage_collection = make_collection("PREVIEW STAGE - not exported")
MODEL_OBJECTS = []


def material(name, color, roughness=0.86, metallic=0.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    spec = bsdf.inputs.get("Specular IOR Level")
    if spec:
        spec.default_value = 0.16
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


# Warm, muted pigments keep the character close to a hand-painted storybook.
M = {
    "Fur": material("M_Fur", (0.78, 0.69, 0.53)),
    "Muzzle": material("M_Muzzle", (0.83, 0.75, 0.61)),
    "Horn": material("M_Horn", (0.91, 0.83, 0.67)),
    "HornShade": material("M_HornShade", (0.61, 0.49, 0.34)),
    "Ear": material("M_Ear", (0.67, 0.36, 0.32)),
    "EyeWhite": material("M_EyeWhite", (0.98, 0.93, 0.81)),
    "Iris": material("M_Iris", (0.29, 0.22, 0.17)),
    "Pupil": material("M_Pupil", (0.055, 0.050, 0.045)),
    "Brow": material("M_Brow", (0.33, 0.27, 0.21)),
    "Nose": material("M_Nose", (0.48, 0.25, 0.23)),
    "Mouth": material("M_Mouth", (0.25, 0.19, 0.16)),
    "Shirt": material("M_ShirtBlue", (0.31, 0.42, 0.47)),
    "ShirtLight": material("M_ShirtLight", (0.49, 0.58, 0.56)),
    "Vest": material("M_VestMustard", (0.64, 0.43, 0.18)),
    "VestLight": material("M_VestLight", (0.77, 0.57, 0.27)),
    "VestSeam": material("M_VestSeam", (0.36, 0.27, 0.17)),
    "Trouser": material("M_Trousers", (0.29, 0.31, 0.31)),
    "TrouserPatch": material("M_TrouserPatch", (0.43, 0.39, 0.33)),
    "Belt": material("M_BeltLeather", (0.28, 0.19, 0.14)),
    "Leather": material("M_Leather", (0.39, 0.27, 0.19)),
    "Buckle": material("M_Buckle", (0.68, 0.48, 0.22), metallic=0.28),
    "Shoe": material("M_WorkShoes", (0.24, 0.19, 0.16)),
    "Hoof": material("M_Hoof", (0.28, 0.25, 0.22)),
    "Metal": material("M_ToolMetal", (0.40, 0.44, 0.42), metallic=0.2),
    "DarkMetal": material("M_ToolDarkMetal", (0.22, 0.24, 0.23), metallic=0.18),
    "Patch": material("M_WorkPatch", (0.43, 0.33, 0.24)),
    "Outline": material("M_Outline", (0.045, 0.038, 0.034), roughness=1.0),
}


def register(obj, mat, collection=model_collection):
    for old in list(obj.users_collection):
        old.objects.unlink(obj)
    collection.objects.link(obj)
    if mat:
        obj.data.materials.clear()
        obj.data.materials.append(mat)
    if collection == model_collection:
        obj["GoatWorkerAsset"] = True
        MODEL_OBJECTS.append(obj)
    return obj


def recalc_normals(mesh):
    bm = bmesh.new()
    bm.from_mesh(mesh)
    if bm.faces:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def add_sphere(name, location, scale, mat, segments=40, rings=28):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    register(obj, mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def add_torus(name, location, major_radius, minor_radius, mat):
    bpy.ops.mesh.primitive_torus_add(major_segments=48, minor_segments=16, major_radius=major_radius, minor_radius=minor_radius, location=location)
    obj = bpy.context.object
    obj.name = name
    register(obj, mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def add_box(name, location, half_size, mat, bevel=0.025):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = tuple(value * 2.0 for value in half_size)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        modifier = obj.modifiers.new("Soft illustrated edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    register(obj, mat)
    return obj


def add_swept_tube(name, points, radii, mat, sides=12, collection=model_collection, caps=True):
    pts = [Vector(point) for point in points]
    if len(radii) == 1:
        radii = radii * len(pts)
    raw_radii = list(radii)
    component_count = 2 if isinstance(raw_radii[0], (tuple, list)) else 1

    def radius_value(index, component):
        value = raw_radii[index]
        return value[component] if component_count == 2 else value

    smooth_pts = []
    smooth_radii = []
    subdivisions = 4
    for segment in range(len(pts) - 1):
        p0 = pts[max(0, segment - 1)]
        p1 = pts[segment]
        p2 = pts[segment + 1]
        p3 = pts[min(len(pts) - 1, segment + 2)]
        for step in range(subdivisions):
            t = step / subdivisions
            t2 = t * t
            t3 = t2 * t
            point = 0.5 * ((2.0 * p1) + (-p0 + p2) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2 + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3)
            smooth_pts.append(point)
            values = []
            for component in range(component_count):
                r0 = radius_value(max(0, segment - 1), component)
                r1 = radius_value(segment, component)
                r2 = radius_value(segment + 1, component)
                r3 = radius_value(min(len(raw_radii) - 1, segment + 2), component)
                value = 0.5 * ((2.0 * r1) + (-r0 + r2) * t + (2.0 * r0 - 5.0 * r1 + 4.0 * r2 - r3) * t2 + (-r0 + 3.0 * r1 - 3.0 * r2 + r3) * t3)
                values.append(max(0.001, value))
            smooth_radii.append(tuple(values) if component_count == 2 else values[0])
    smooth_pts.append(pts[-1])
    smooth_radii.append(raw_radii[-1])
    pts = smooth_pts
    radii = smooth_radii
    verts = []
    faces = []
    for i, point in enumerate(pts):
        tangent = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        reference = Vector((0.0, 1.0, 0.0))
        if abs(tangent.dot(reference)) > 0.93:
            reference = Vector((0.0, 0.0, 1.0))
        axis_u = tangent.cross(reference).normalized()
        axis_v = tangent.cross(axis_u).normalized()
        radius = radii[i]
        if isinstance(radius, (tuple, list)):
            radius_u, radius_v = radius
        else:
            radius_u = radius_v = radius
        for j in range(sides):
            angle = (2.0 * math.pi * j) / sides
            vertex = point + axis_u * (math.cos(angle) * radius_u) + axis_v * (math.sin(angle) * radius_v)
            verts.append(tuple(vertex))
    for i in range(len(pts) - 1):
        for j in range(sides):
            a = i * sides + j
            b = i * sides + (j + 1) % sides
            c = (i + 1) * sides + (j + 1) % sides
            d = (i + 1) * sides + j
            faces.append((a, b, c, d))
    if caps:
        start_cap = len(verts)
        verts.append(tuple(pts[0]))
        end_cap = len(verts)
        verts.append(tuple(pts[-1]))
        for j in range(sides):
            faces.append((start_cap, (j + 1) % sides, j))
            last_ring = (len(pts) - 1) * sides
            faces.append((end_cap, last_ring + j, last_ring + (j + 1) % sides))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    recalc_normals(mesh)
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if mat:
        mesh.materials.append(mat)
    if collection == model_collection:
        obj["GoatWorkerAsset"] = True
        MODEL_OBJECTS.append(obj)
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def add_torso(name, profile, mat, segments=32):
    source_profile = list(profile)
    profile = []
    subdivisions = 4
    for segment in range(len(source_profile) - 1):
        p0 = source_profile[max(0, segment - 1)]
        p1 = source_profile[segment]
        p2 = source_profile[segment + 1]
        p3 = source_profile[min(len(source_profile) - 1, segment + 2)]
        for step in range(subdivisions):
            t = step / subdivisions
            t2 = t * t
            t3 = t2 * t
            profile.append(tuple(0.5 * ((2.0 * p1[i]) + (-p0[i] + p2[i]) * t + (2.0 * p0[i] - 5.0 * p1[i] + 4.0 * p2[i] - p3[i]) * t2 + (-p0[i] + 3.0 * p1[i] - 3.0 * p2[i] + p3[i]) * t3) for i in range(len(p1))))
    profile.append(source_profile[-1])
    verts = []
    faces = []
    for z, radius_x, radius_y, center_y in profile:
        for i in range(segments):
            angle = (2.0 * math.pi * i) / segments
            verts.append((radius_x * math.cos(angle), center_y + radius_y * math.sin(angle), z))
    for ring in range(len(profile) - 1):
        for i in range(segments):
            a = ring * segments + i
            b = ring * segments + (i + 1) % segments
            c = (ring + 1) * segments + (i + 1) % segments
            d = (ring + 1) * segments + i
            faces.append((a, b, c, d))
    bottom_cap = len(verts)
    verts.append((0.0, profile[0][3], profile[0][0]))
    top_cap = len(verts)
    verts.append((0.0, profile[-1][3], profile[-1][0]))
    for i in range(segments):
        faces.append((bottom_cap, (i + 1) % segments, i))
        top_start = (len(profile) - 1) * segments
        faces.append((top_cap, top_start + i, top_start + (i + 1) % segments))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    recalc_normals(mesh)
    obj = bpy.data.objects.new(name, mesh)
    model_collection.objects.link(obj)
    mesh.materials.append(mat)
    obj["GoatWorkerAsset"] = True
    MODEL_OBJECTS.append(obj)
    for poly in mesh.polygons:
        poly.use_smooth = True
    return obj


def add_ring(name, center, axis, major_radius, minor_radius, mat):
    axis = Vector(axis).normalized()
    reference = Vector((0.0, 0.0, 1.0))
    if abs(axis.dot(reference)) > 0.9:
        reference = Vector((0.0, 1.0, 0.0))
    u = axis.cross(reference).normalized()
    v = axis.cross(u).normalized()
    pts = []
    for i in range(17):
        angle = 2.0 * math.pi * i / 16
        pts.append(Vector(center) + u * math.cos(angle) * major_radius + v * math.sin(angle) * major_radius)
    # A small flattened tube around the path makes a soft cuff or decorative ring.
    return add_swept_tube(name, [tuple(p) for p in pts], [minor_radius] * len(pts), mat, sides=8)


def add_line(name, points, radius, mat):
    return add_swept_tube(name, points, [radius] * len(points), mat, sides=8)


# Trousers and sturdy work shoes.
add_swept_tube("Trouser_Leg_Left", [(-0.16, 0.015, 1.03), (-0.19, 0.005, 0.73), (-0.20, -0.035, 0.24)], [0.155, 0.125, 0.088], M["Trouser"], 16)
add_swept_tube("Trouser_Leg_Right", [(0.16, 0.018, 1.03), (0.205, 0.045, 0.72), (0.205, -0.035, 0.24)], [0.155, 0.125, 0.09], M["Trouser"], 16)
add_line("Trouser knee seam left", [(-0.25, -0.12, 0.63), (-0.14, -0.12, 0.63)], 0.004, M["TrouserPatch"])
add_line("Trouser knee seam right", [(0.15, -0.12, 0.62), (0.26, -0.12, 0.62)], 0.004, M["TrouserPatch"])
add_swept_tube("Left trouser cuff", [(-0.20, -0.03, 0.27), (-0.20, -0.03, 0.20)], [0.096, 0.096], M["TrouserPatch"], 16)
add_swept_tube("Right trouser cuff", [(0.205, -0.03, 0.27), (0.205, -0.03, 0.20)], [0.098, 0.098], M["TrouserPatch"], 16)
add_sphere("Left work shoe", (-0.20, -0.12, 0.13), (0.145, 0.24, 0.12), M["Shoe"])
add_sphere("Right work shoe", (0.205, -0.12, 0.13), (0.145, 0.24, 0.12), M["Shoe"])

# Shirt, soft underbody, and the mustard utility vest.
add_torso("Tailored mustard work vest", [
    (0.91, 0.275, 0.19, 0.025),
    (1.02, 0.315, 0.215, 0.018),
    (1.20, 0.345, 0.225, 0.015),
    (1.42, 0.365, 0.22, 0.005),
    (1.58, 0.335, 0.20, 0.0),
    (1.66, 0.205, 0.15, 0.0),
], M["Vest"])
add_torus("Soft shirt collar", (0.0, 0.0, 1.675), 0.165, 0.018, M["ShirtLight"])
add_box("Vest center seam", (0.0, -0.232, 1.34), (0.012, 0.012, 0.235), M["VestSeam"], 0.008)
for side in (-1, 1):
    x = side * 0.19
    add_box("Vest pocket " + ("L" if side < 0 else "R"), (x, -0.229, 1.34), (0.088, 0.024, 0.076), M["VestLight"], 0.018)
    add_box("Pocket flap " + ("L" if side < 0 else "R"), (x, -0.257, 1.392), (0.09, 0.014, 0.025), M["Vest"], 0.012)
    add_sphere("Vest pocket button " + str(side), (x, -0.273, 1.39), (0.010, 0.008, 0.010), M["Buckle"], 16, 10)
    add_line("Vest seam " + str(side), [(side * 0.095, -0.22, 1.59), (side * 0.12, -0.238, 1.44), (side * 0.14, -0.235, 1.17)], 0.004, M["VestSeam"])
for z in (1.26, 1.39, 1.52):
    add_sphere("Vest placket button", (0.0, -0.249, z), (0.012, 0.009, 0.012), M["Buckle"], 16, 10)

# Leather belt, dull brass buckle, tool pouch and its stitched flap.
add_sphere("Leather utility belt", (0.0, 0.015, 1.015), (0.33, 0.235, 0.06), M["Belt"])
add_box("Belt buckle frame", (0.0, -0.229, 1.02), (0.063, 0.018, 0.052), M["Buckle"], 0.015)
add_box("Buckle dark inset", (0.0, -0.25, 1.02), (0.036, 0.009, 0.031), M["Belt"], 0.008)
add_box("Belt tongue", (0.0, -0.261, 1.02), (0.028, 0.008, 0.007), M["Buckle"], 0.005)
add_box("Tool pouch", (0.265, -0.16, 0.99), (0.075, 0.07, 0.105), M["Leather"], 0.03)
add_box("Tool pouch flap", (0.265, -0.225, 1.045), (0.077, 0.017, 0.03), M["Belt"], 0.014)
add_sphere("Pouch brass stud", (0.265, -0.245, 1.045), (0.012, 0.008, 0.012), M["Buckle"], 16, 10)

# Slim, slightly uneven arms with rolled blue sleeves and pale goat hands.
add_swept_tube("Upper sleeve left", [(-0.30, 0.0, 1.59), (-0.43, -0.015, 1.45), (-0.48, -0.055, 1.31)], [0.125, 0.108, 0.096], M["Shirt"], 20)
add_swept_tube("Upper sleeve right", [(0.30, 0.0, 1.59), (0.45, -0.015, 1.44), (0.50, -0.08, 1.29)], [0.125, 0.108, 0.095], M["Shirt"], 20)
add_swept_tube("Rolled cuff left", [(-0.48, -0.055, 1.34), (-0.49, -0.075, 1.27)], [0.102, 0.102], M["ShirtLight"], 20)
add_swept_tube("Rolled cuff right", [(0.50, -0.08, 1.32), (0.515, -0.11, 1.25)], [0.100, 0.100], M["ShirtLight"], 20)
add_swept_tube("Bare forearm left", [(-0.49, -0.08, 1.25), (-0.50, -0.20, 1.10)], [0.073, 0.064], M["Fur"], 16)
add_swept_tube("Bare forearm right", [(0.515, -0.11, 1.23), (0.56, -0.245, 1.09)], [0.073, 0.064], M["Fur"], 16)
add_sphere("Left hand", (-0.50, -0.245, 1.07), (0.078, 0.070, 0.082), M["Fur"])
add_sphere("Right hand", (0.565, -0.29, 1.065), (0.078, 0.070, 0.082), M["Fur"])
add_sphere("Left thumb", (-0.566, -0.27, 1.075), (0.032, 0.034, 0.044), M["Fur"], 20, 14)
add_sphere("Right thumb", (0.626, -0.315, 1.07), (0.032, 0.034, 0.044), M["Fur"], 20, 14)

# Short neck and expressive, oversized goat head.
add_swept_tube("Neck", [(0.0, 0.0, 1.62), (0.0, -0.005, 1.85)], [0.19, 0.17], M["Fur"], 18)
add_sphere("Goat head", (0.0, -0.005, 2.12), (0.39, 0.335, 0.42), M["Fur"], 36, 28)
add_sphere("Long muzzle", (0.0, -0.295, 1.995), (0.205, 0.325, 0.15), M["Muzzle"], 40, 28)
add_sphere("Soft rose nose", (0.0, -0.605, 2.02), (0.105, 0.052, 0.075), M["Nose"], 32, 20)
for side in (-1, 1):
    add_sphere("Nostril", (side * 0.05, -0.65, 2.036), (0.012, 0.008, 0.014), M["Mouth"], 16, 10)
    # Whites, warm irises and pupils sit forward on the broad face.
    add_sphere("Eye white", (side * 0.15, -0.30, 2.205), (0.075, 0.05, 0.087), M["EyeWhite"])
    add_sphere("Warm iris", (side * 0.145, -0.346, 2.202), (0.039, 0.023, 0.053), M["Iris"], 24, 16)
    add_sphere("Round pupil", (side * 0.142, -0.365, 2.202), (0.023, 0.016, 0.038), M["Pupil"], 24, 16)
    add_sphere("Eye glint", (side * 0.13, -0.379, 2.22), (0.008, 0.006, 0.010), M["EyeWhite"], 16, 10)
    add_line("Soft eyebrow", [(side * 0.24, -0.322, 2.275), (side * 0.17, -0.355, 2.295), (side * 0.08, -0.345, 2.29)], 0.010, M["Brow"])

# Shy curved mouth, with a small lower lip highlight.
add_line("Mouth smile", [(-0.085, -0.51, 1.90), (-0.045, -0.56, 1.88), (0.0, -0.575, 1.878), (0.05, -0.56, 1.88), (0.09, -0.51, 1.90)], 0.009, M["Mouth"])
add_line("Lower lip", [(-0.06, -0.53, 1.856), (0.0, -0.55, 1.85), (0.06, -0.53, 1.856)], 0.006, M["Muzzle"])

# Curved horns, subtle rings, and long ears establish the distinctive silhouette.
for side in (-1, 1):
    sign = float(side)
    add_swept_tube("Curved horn " + ("L" if side < 0 else "R"),
                   [(sign * 0.22, -0.005, 2.39), (sign * 0.32, -0.005, 2.52), (sign * 0.385, 0.005, 2.68), (sign * 0.35, -0.012, 2.82), (sign * 0.23, -0.03, 2.92)],
                   [0.087, 0.073, 0.054, 0.029, 0.002], M["Horn"], 24, caps=False)
    add_swept_tube("Long ear " + str(side),
                   [(sign * 0.30, 0.005, 2.22), (sign * 0.43, 0.012, 2.26), (sign * 0.60, 0.025, 2.30)],
                   [0.082, 0.072, 0.014], M["Fur"], 14)
    add_swept_tube("Inner ear " + str(side),
                   [(sign * 0.345, -0.055, 2.235), (sign * 0.445, -0.050, 2.27), (sign * 0.56, -0.015, 2.295)],
                   [0.042, 0.035, 0.004], M["Ear"], 12)

# A little tail peeks out from the back of the vest.
add_swept_tube("Goat tail", [(0.0, 0.22, 1.19), (0.035, 0.36, 1.13), (0.065, 0.39, 1.03)], [0.07, 0.055, 0.025], M["Fur"], 12)
add_sphere("Tail tuft", (0.065, 0.39, 1.015), (0.075, 0.065, 0.085), M["Muzzle"], 18, 12)


def add_stage():
    # A paper-colored floor and soft studio lighting exist only for the preview.
    floor_mat = material("Preview - warm paper", (0.71, 0.65, 0.53), roughness=1.0)
    bpy.ops.mesh.primitive_plane_add(size=200.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.object
    floor.name = "Preview ground - not exported"
    register(floor, floor_mat, stage_collection)
    floor["GoatWorkerAsset"] = False

    world = bpy.data.worlds.new("Warm storybook world") if not bpy.data.worlds else bpy.data.worlds[0]
    scene.world = world
    world.color = (0.72, 0.66, 0.55)
    world.use_nodes = True
    background = world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (0.72, 0.66, 0.55, 1.0)
    background.inputs["Strength"].default_value = 0.55

    bpy.ops.object.light_add(type="AREA", location=(-3.6, -4.5, 6.2))
    key = bpy.context.object
    key.name = "Preview key light"
    key.data.energy = 470.0
    key.data.shape = "DISK"
    key.data.size = 4.5
    key.rotation_euler = (math.radians(26), 0.0, math.radians(-35))
    register(key, None, stage_collection)

    bpy.ops.object.light_add(type="AREA", location=(4.0, 1.5, 4.0))
    fill = bpy.context.object
    fill.name = "Preview fill light"
    fill.data.energy = 190.0
    fill.data.size = 4.0
    fill.rotation_euler = (math.radians(20), 0.0, math.radians(145))
    register(fill, None, stage_collection)

    bpy.ops.object.camera_add(location=(3.25, -6.8, 3.15))
    camera = bpy.context.object
    camera.name = "Preview isometric camera"
    target = Vector((0.0, -0.02, 1.47))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 3.55
    scene.camera = camera
    register(camera, None, stage_collection)


add_stage()

# The Blender preview and Unity prefab both use clean storybook contours.
scene.render.use_freestyle = True
view_layer = scene.view_layers[0]
view_layer.use_freestyle = True
line_set = view_layer.freestyle_settings.linesets[0]
line_set.name = "Storybook silhouette"
line_set.select_silhouette = True
line_set.select_border = False
line_set.select_crease = False
line_set.select_contour = False
line_set.linestyle.thickness = 2.0
line_set.linestyle.color = (0.035, 0.028, 0.023)

scene.render.filepath = os.path.join(MODEL_DIR, "GoatFactoryWorker_Preview.png")
bpy.ops.render.render(write_still=True)

# Save the editable Blender source, then export only the character meshes.
blend_path = os.path.join(HERE, "GoatFactoryWorker.blend")
fbx_path = os.path.join(MODEL_DIR, "GoatFactoryWorker.fbx")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

try:
    bpy.ops.preferences.addon_enable(module="io_scene_fbx")
except Exception:
    pass

bpy.ops.object.select_all(action="DESELECT")
for obj in MODEL_OBJECTS:
    obj.select_set(True)
bpy.context.view_layer.objects.active = MODEL_OBJECTS[0]
operator_properties = bpy.ops.export_scene.fbx.get_rna_type().properties
valid_properties = {prop.identifier for prop in operator_properties}
export_options = {
    "filepath": fbx_path,
    "use_selection": True,
    "object_types": {"MESH"},
    "axis_forward": "-Z",
    "axis_up": "Y",
    "apply_unit_scale": True,
    "bake_space_transform": False,
    "mesh_smooth_type": "FACE",
    "use_custom_props": False,
    "add_leaf_bones": False,
    "path_mode": "COPY",
}
bpy.ops.export_scene.fbx(**{key: value for key, value in export_options.items() if key in valid_properties})
print("Created:", blend_path)
print("Created:", fbx_path)
print("Model meshes:", len(MODEL_OBJECTS))
