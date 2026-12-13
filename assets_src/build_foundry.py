"""Author the Signal Foundry art set in Blender 5.3.

Run with Blender in background or execute this file through Blender MCP.
The original Unity assets are kept alongside these replacements.
"""

from math import acos, atan2, cos, degrees, hypot, pi, radians, sin
from pathlib import Path
import subprocess
import sys

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
OUTPUT = ROOT.parent / "Assets" / "Models" / "Foundry"
OUTPUT.mkdir(parents=True, exist_ok=True)


def reset():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.data.orphans_purge(do_recursive=True)
    bpy.context.scene.render.fps = 30


def material(name, color, metal=0.25, emission=0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Metallic"].default_value = metal
    shader.inputs["Roughness"].default_value = 0.37
    shader.inputs["Emission Color"].default_value = mat.diffuse_color
    shader.inputs["Emission Strength"].default_value = emission
    return mat


def pivot(name, location=(0, 0, 0), parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    obj.location = location
    obj.empty_display_size = 0.08
    return obj


def mesh(name, vertices, faces, location, mat, parent, bevel):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    obj.location = location
    obj.data.materials.append(mat)
    if bevel:
        modifier = obj.modifiers.new("Machined edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
        modifier.harden_normals = True
        obj.modifiers.new("Panel normals", "WEIGHTED_NORMAL")
    return obj


def loft(name, location, profiles, mat, parent, bevel=0.012, corner=(0.68, 0.58)):
    """Build an octagonal section with independently tapered ends."""
    vertices = []
    for z, width, depth, offset in profiles:
        x, y = width / 2, depth / 2
        cx, cy = corner
        vertices.extend((a, b + offset, z) for a, b in (
            (-cx*x, -y), (cx*x, -y), (x, -cy*y), (x, cy*y),
            (cx*x, y), (-cx*x, y), (-x, cy*y), (-x, -cy*y)))
    faces = [tuple(reversed(range(8)))]
    for lower in range(0, len(vertices) - 8, 8):
        for side in range(8):
            a, b = lower + side, lower + (side + 1) % 8
            faces.append((a, b, b + 8, a + 8))
    faces.append(tuple(range(len(vertices) - 8, len(vertices))))
    return mesh(name, vertices, faces, location, mat, parent, bevel)


def shell(name, location, size, mat, parent, sweep=0, profile=None):
    """Smooth elliptical sections with a swept centerline and flat mounting ends."""
    if profile is None:
        profile = ((-.50,.26),(-.46,.54),(-.34,.78),(-.14,.94),(.10,1),
                   (.28,.94),(.40,.78),(.47,.54),(.50,.25))
    count = 20
    w, d, h = size
    vertices = []
    faces = [tuple(reversed(range(count)))]
    for row, (z, radius) in enumerate(profile):
        for i in range(count):
            theta = 2*pi*i/count
            vertices.append((w*radius*cos(theta)/2, d*radius*sin(theta)/2 + sweep*z, h*z))
            if row:
                a = (row-1)*count+i
                b = (row-1)*count+(i+1)%count
                faces.append((a,b,b+count,a+count))
    faces.append(tuple(range(len(vertices)-count,len(vertices))))
    obj = mesh(name, vertices, faces, location, mat, parent, 0)
    for polygon in list(obj.data.polygons)[1:-1]:
        polygon.use_smooth = True
    return obj


def panel(name, location, size, mat, parent, taper=1, bevel=0.008):
    width, depth, height = size
    return loft(name, location, [
        (-height / 2, width, depth, 0),
        (height / 2, width * taper, depth * taper, 0),
    ], mat, parent, bevel)


def combine_panels(parts, name, mat, parent):
    """Batch unrotated, unbeveled panels on the same rigid joint."""
    vertices, faces = [], []
    for part in parts:
        base = len(vertices)
        vertices.extend(vertex.co + part.location for vertex in part.data.vertices)
        faces.extend(tuple(base + index for index in face.vertices) for face in part.data.polygons)
        bpy.data.objects.remove(part, do_unlink=True)
    return mesh(name, vertices, faces, (0, 0, 0), mat, parent, 0)


def ring(name, location, radius, thickness, height, mat, parent, segments=12):
    vertices = [(r*cos(2*pi*i/segments), r*sin(2*pi*i/segments), z)
                for r, z in ((radius, -height/2), (radius, height/2),
                             (radius-thickness, height/2), (radius-thickness, -height/2))
                for i in range(segments)]
    faces = []
    for row in range(4):
        for i in range(segments):
            a, b = row*segments, ((row+1) % 4)*segments
            j = (i+1) % segments
            faces.append((a+i, a+j, b+j, b+i))
    return mesh(name, vertices, faces, location, mat, parent, 0)


def save(name):
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / (name + ".blend")))


def export(name, animated=False):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=str(OUTPUT / (name + ".fbx")), use_selection=True,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", object_types={"EMPTY", "MESH"},
        add_leaf_bones=False, use_custom_props=False, bake_anim=animated,
        bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.5,
    )


def pose(joints, frame, angles, travel=(0, 0, 0)):
    for name, (joint, rest) in joints.items():
        joint.rotation_euler = tuple(radians(value) for value in angles.get(name, (0, 0, 0)))
        joint.keyframe_insert("rotation_euler", frame=frame)
        if name == "Model":
            joint.location = rest + Vector(travel)
            joint.keyframe_insert("location", frame=frame)


def actor(name, width, height, reach, armor_color, glow_color):
    """Rigid service machines with replaceable castings on a common actuator rig."""
    s = height / 1.9
    armor = material(name + "Body", armor_color, 0.54)
    dark = material(name + "Dark", (0.031, 0.043, 0.051), 0.72)
    glow = material(name + "Glow", glow_color, 0.18, 3)
    alloy = material("DroneAlloy", (0.40, 0.44, 0.44), 0.65)
    joints = {}

    def scaled(values):
        return tuple(x*s for x in values)

    def joint(label, parent, xyz):
        obj = pivot(label, scaled(xyz), parent)
        joints[label] = obj, obj.location.copy()
        return obj

    def casting(label, parent, xyz, size, finish, tilt=(0, 0, 0), sweep=0):
        obj = shell(label, scaled(xyz), scaled(size), finish, parent, sweep*s)
        obj.rotation_euler = tuple(map(radians, tilt))
        return obj

    def bearing(label, parent, xyz, radius, band, depth, finish, tilt=(90, 0, 0)):
        obj = ring(label, scaled(xyz), radius*s, band*s, depth*s, finish, parent, 16)
        obj.rotation_euler = tuple(map(radians, tilt))
        return obj

    heavy = name in {"Warden", "Bulwark"}
    scout = name in {"Runner", "Marksman"}
    root = joint("Model", None, (0, 0, 0))
    pivot("StrideEnd", scaled((0, -4*stride_reach(name), 0)), root)
    torso = joint("Torso", root, (0, 0, 0.89))
    head = joint("Head", torso, (0, -0.055, 0.61 if heavy else 0.66))
    casting("Floating pelvic collar", torso, (0, 0, 0.006), (width*0.89, 0.32, 0.21), armor)
    casting("Thoracic gearbox", torso, (0, 0.035, 0.31), (width*0.94, 0.38, 0.55), dark)
    for z in (0.09, 0.155):
        bearing("Vertebral gasket", torso, (0, 0, z), width*0.30, 0.04, 0.034, alloy, (0, 0, 0))

    # The optical assemblies identify the unit even when the lower body is behind cover.
    hood_w, hood_d, hood_h, optic = {
        "Trooper": (0.34, 0.34, 0.26, 0.063), "Runner": (0.22, 0.44, 0.20, 0.046),
        "Bulwark": (0.43, 0.34, 0.18, 0.055), "Marksman": (0.23, 0.42, 0.25, 0.096),
        "Elite": (0.28, 0.33, 0.30, 0.062), "Exploder": (0.26, 0.28, 0.19, 0.082),
        "Warden": (0.40, 0.36, 0.31, 0.082),
    }[name]
    casting("Optic hood", head, (0, 0, 0.14), (hood_w, hood_d, hood_h), armor, sweep=0.065)
    lenses = (-0.084, 0.084) if name in {"Trooper", "Bulwark", "Warden"} else (0,)
    for x in lenses:
        bearing("Optic focus collar", head, (x, -hood_d*0.48, 0.13), optic, optic*0.30, 0.092, alloy)
        casting("Photoreceptor", head, (x, -hood_d*0.48-0.049, 0.13),
                (optic*1.39, 0.026, optic*1.39), glow)
    core = 0.13 if heavy or name == "Exploder" else 0.076
    bearing("Service flange", torso, (0, -0.205, 0.345), core*1.23, core*0.25, 0.055, alloy)
    casting("ChestCoreGlow", torso, (0, -0.235, 0.345), (core*1.85, 0.055, core*1.85), glow)

    for side, sign in (("L", -1), ("R", 1)):
        x = sign*width
        casting("Split breastplate"+side, torso, (x*0.33, -0.125, 0.39),
                (width*0.42, 0.23, 0.40), armor, (12, sign*29, 0), sweep=0.085)
        for i in range(3):
            casting("Radiator louvre", torso, (x*0.35, -0.23, 0.36+i*0.044),
                    (width*0.23, 0.039, 0.018), alloy, (0, sign*15, 0))

        arm = joint("Arm"+side, torso, (sign*(width*0.54+0.055), 0, 0.54))
        elbow = joint("Elbow"+side, arm, (0, 0, -0.29*reach))
        for node, r in ((arm, 0.103), (elbow, 0.078)):
            bearing("Servo race", node, (0, 0, 0), r, r*0.38, 0.15, alloy, (0, 90, 0))
        casting("Deltoid fairing", arm, (sign*0.027, 0.016, 0.047),
                (width*(0.54 if heavy else 0.42), 0.31, 0.24), armor, (0, sign*26, 0), sweep=0.08)
        casting("Humeral link", arm, (0, 0, -0.15*reach), (0.10, 0.12, 0.28*reach), dark)
        casting("Manipulator shell", elbow, (0, 0, -0.175*reach),
                (0.13 if scout else 0.21, 0.21, 0.31*reach), armor, sweep=0.048)
        for finger in (-1, 1):
            casting("Pincer", elbow, (finger*0.045, -0.03, -0.35*reach),
                    (0.058, 0.08, 0.17), alloy, (-20, finger*12, 0), sweep=0.085)
        leg = joint("Leg"+side, root, (x*0.25, 0, 0.89))
        knee = joint("Knee"+side, leg, (0, -0.016, -0.415))
        foot = joint("Boot"+side, knee, (0, 0.016, -0.36))
        casting("Femur spar", leg, (0, 0, -0.21), (width*0.30, 0.18, 0.40), dark)
        casting("Thigh fairing", leg, (sign*0.018, -0.058, -0.19),
                (width*0.38, 0.20, 0.32), armor, (8, sign*5, 0))
        bearing("Knee axle", knee, (0, 0, 0), 0.092, 0.047, width*0.35, alloy, (0, 90, 0))
        casting("Exposed ram", knee, (0, 0.025, -0.18), (0.087, 0.11, 0.32), alloy)
        casting("Greave", knee, (0, -0.052, -0.17), (width*0.36, 0.17, 0.28), armor, (-12, 0, 0), sweep=0.08)
        casting("Rocker sole", foot, (0, -0.062, -0.045), (width*0.44, 0.35, 0.14), dark)
        casting("Toe cap", foot, (0, -0.132, -0.03), (width*0.39, 0.24, 0.102), armor)

        attachment = (x*0.58, 0.06, 0.68) if name == "Exploder" else (x*0.38, 0.13, 0.50)
        vane = joint("Vane"+side, torso, attachment)
        if name == "Exploder":
            casting("Capacitor vessel", vane, (sign*0.07, 0.06, -0.025), (0.24, 0.26, 0.62), glow)
            for z in (-0.27, -0.09, 0.11, 0.23):
                bearing("Cell crash band", vane, (sign*0.07, 0.06, z), 0.13, 0.03, 0.045, dark, (0, 0, 0))
        elif name in {"Elite", "Runner", "Warden"}:
            length = {"Elite": 0.52, "Runner": 0.41, "Warden": 0.39}[name]
            casting("Articulated dorsal blade", vane, (sign*0.065, 0.06, length*0.29),
                    (0.16 if heavy else 0.095, 0.25, length), armor, (-25, sign*24, 0), 0.18)
            casting("Blade indicator", vane, (sign*0.07, -0.045, length*0.30),
                    (0.042, 0.036, length*0.46), glow, (-25, sign*24, 0))
        else:
            casting("Intake cowl", vane, (0, 0.052, 0.026), (0.18, 0.21, 0.29), dark, (-19, 0, 0))
            bearing("Turbine rim", vane, (0, 0.085, 0.15), 0.086, 0.022, 0.03, alloy, (-19, 0, 0))

    left, right = joints["ElbowL"][0], joints["ElbowR"][0]
    if heavy:
        casting("Breaker shield", left, (-0.075, -0.14, -0.20), (width*0.81, 0.19, 0.85), dark)
        for sign in (-1, 1):
            casting("Shield cheek", left, (-0.075+sign*width*0.19, -0.226, -0.17),
                    (width*0.39, 0.115, 0.75), armor, (0, sign*7, 0))
        casting("Shield spine", left, (-0.075, -0.255, -0.13), (0.041, 0.042, 0.49), glow)
    if name in {"Marksman", "Warden"}:
        # Arm hangs along -Z at rest, so lifting it points the bore downrange.
        casting("Pulse projector", right, (0, -0.042, -0.24), (0.22, 0.23, 0.52), dark)
        for z in (-0.29, -0.38, -0.47):
            bearing("Accelerator winding", right, (0, -0.045, z), 0.119, 0.026, 0.034, alloy, (0, 0, 0))
        bearing("EmitterGlow", right, (0, -0.045, -0.508), 0.088, 0.026, 0.018, glow, (0, 0, 0))
    if name in {"Elite", "Runner"}:
        for side, sign in (("L", -1), ("R", 1)):
            casting("Hooked shear", joints["Elbow"+side][0], (sign*0.063, -0.06, -0.33),
                    (0.075, 0.19, 0.45), alloy, (-20, sign*8, 0), 0.15)
    if name == "Warden":
        bronze = material("WardenTrim", (0.52, 0.25, 0.08), 0.68)
        bearing("Reactor escutcheon", torso, (0, -0.245, 0.345), 0.153, 0.024, 0.040, bronze)
        for side, sign in (("L", -1), ("R", 1)):
            mantle = joints["Arm"+side][0]
            for i in range(3):
                casting("Overlapping mantle", mantle, (sign*(0.025+i*0.068), 0.008, 0.105-i*0.046),
                        (0.31, 0.39-i*0.035, 0.099), bronze if i == 0 else armor, (0, sign*19, 0))
            vane = joints["Vane"+side][0]
            casting("Furnace stack", vane, (sign*0.03, 0.15, 0.23), (0.20, 0.23, 0.57), dark,
                    (-8, sign*7, 0))
            bearing("Stack lip", vane, (sign*0.058, 0.185, 0.49), 0.114, 0.027, 0.059, bronze, (-8, sign*7, 0))
            for i in range(3):
                casting("Stack slit", vane, (sign*0.055, 0.038, 0.31+i*0.044),
                        (0.123, 0.032, 0.019), glow)
    if name == "Elite":
        for sign in (-1, 1):
            casting("Crown prong", head, (sign*0.13, 0.035, 0.25),
                    (0.055, 0.15, 0.30), alloy, (-13, sign*22, 0), 0.085)
    if name == "Runner":
        casting("Sensor beak", head, (0, -0.135, 0.105), (0.20, 0.33, 0.105), dark, (-9, 0, 0))
        for sign in (-1, 1):
            casting("Swept receiver", head, (sign*0.094, 0.11, 0.21),
                    (0.045, 0.12, 0.25), alloy, (-52, sign*10, 0))
    if name == "Trooper":
        casting("Ram knuckle", right, (0, -0.04, -0.28), (0.27, 0.30, 0.22), dark)
        for x in (-0.07, 0, 0.07):
            casting("Ram tooth", right, (x, -0.10, -0.36), (0.053, 0.12, 0.11), alloy)
    return joints


# Each take shares a neutral frame at its start unless the opening silhouette
# is part of a loop. Unity slices the baked FBX take at these frame numbers.
def timeline(joints, clips):
    scene = bpy.context.scene
    scene.frame_start = 0
    scene.frame_end = max(end for _, end, _ in clips)
    for start, end, keys in clips:
        pose(joints, start, {})
        pose(joints, end, {})
        for frame, angles, *travel in keys:
            pose(joints, start + frame, angles, *travel)
    scene.frame_set(0)


def position_keys(obj, start, keys):
    rest = obj.location.copy()
    for frame, offset in keys:
        obj.location = rest + Vector(offset)
        obj.keyframe_insert("location", frame=start + frame)
    bpy.context.scene.frame_set(0)


def stride_reach(name):
    return {"Runner": 0.31, "Bulwark": 0.245, "Warden": 0.27}.get(name, 0.28)


def locomotion(name, height, length):
    """Bake a symmetric walk from planted-foot targets and two-bone leg IK."""
    reach = stride_reach(name)
    scale = height / 1.9
    upper = hypot(0.415, 0.016)
    lower = hypot(0.36, 0.016)
    lift = {"Runner": 0.17, "Bulwark": 0.09, "Warden": 0.10}.get(name, 0.13)
    arm_swing = {"Runner": 26, "Bulwark": 12, "Warden": 14}.get(name, 19)

    for frame in range(length + 1):
        phase = (frame % length) / length
        weight = sin(2*pi*phase)
        counter = cos(2*pi*phase)
        pelvis = -0.076 + 0.031 * sin(2*pi*phase - 0.22)**2
        # Offset the chest and head so the upper body follows the hips instead
        # of all joints reversing together on the contact frame.
        shoulder_swing = cos(2*pi*phase - 0.28)
        head_follow = cos(2*pi*phase - 0.57)
        angles = {
            "Torso": (5 + (4 if name == "Runner" else 2)*sin(4*pi*phase - 0.25),
                      3.4*weight, 6*shoulder_swing),
            "Head": (-3 - 2*sin(4*pi*phase - 0.55), -2.5*weight, -4.8*head_follow),
        }
        for side, offset, sign in (("L", 0, -1), ("R", 0.5, 1)):
            cycle = (phase + offset) % 1
            swing = max(0, cycle * 2 - 1)
            if cycle < 0.5:
                forward = reach * (4*cycle - 1)
            else:
                forward = reach * cos(pi*swing)
            raised = lift * sin(pi*swing)**2
            drop = 0.779 + pelvis - raised
            distance = min(upper + lower - 0.0001, hypot(forward, drop))
            hip = atan2(forward, drop) - acos((upper**2 + distance**2 - lower**2)/(2*upper*distance))
            bend = pi - acos((upper**2 + lower**2 - distance**2)/(2*upper*lower))
            leg_angle = hip - atan2(-0.016, 0.415)
            knee_angle = hip + bend - leg_angle - atan2(0.016, 0.36)
            roll = 18 * sin(2*pi*swing) * sin(pi*swing)
            angles["Leg" + side] = (degrees(leg_angle), 0, 0)
            angles["Knee" + side] = (degrees(knee_angle), 0, 0)
            angles["Boot" + side] = (roll - degrees(leg_angle + knee_angle), 0, 0)
            angles["Arm" + side] = (-sign*shoulder_swing*arm_swing, sign*4*weight, sign*(8+2*counter))
            angles["Elbow" + side] = (-20 + 11*sign*cos(2*pi*phase - 0.52), 0, 0)
        yield (frame, angles, (0, 0, pelvis*scale))


def actor_clips(name, height):
    # Cock, strike and settle are keyed separately. Contact is frame 26 in Slam
    # and frame 19 in Volley; both are sampled by the combat controllers.
    shield = name in {"Bulwark", "Warden"}
    side = "L" if shield else "R"
    other = "R" if shield else "L"
    arm, elbow = "Arm"+side, "Elbow"+side
    # Torso pitch, guard angle, tracking sweep, strike twist, vane deployment.
    pitch, guard, scan, twist, open_angle = {
        "Trooper": (5, -26, 17, 18, 13), "Runner": (17, -42, 23, 32, 34),
        "Bulwark": (4, -14, 9, -13, 12), "Marksman": (1, -39, 30, 10, 16),
        "Elite": (6, -32, 13, 46, 38), "Exploder": (13, -16, 12, 13, 42),
        "Warden": (2, -20, 11, -25, 48),
    }[name]

    def vanes(angle):
        return {"VaneL": (0, -angle, 0), "VaneR": (0, angle, 0)}

    ready = {"Torso": (pitch, 0, 0), "Head": (-pitch, 0, 0),
             "ElbowR": (guard, 0, 0), "ElbowL": (-12 if shield else guard/2, 0, 0)}
    idle = []
    for f, yaw, lift, vane in ((0, -0.3, 0, 2), (12, -0.3, 2, 5), (17, 1, 2, 5),
                               (32, 1, -1, 1), (38, 0.1, -1, 2), (52, -0.3, 1, 4), (60, -0.3, 0, 2)):
        idle.append((f, {**ready, **vanes(vane), "Head": (-pitch-lift, -2*yaw, scan*yaw),
                         "Torso": (pitch+lift, 0, yaw*3)}, (0, 0, height*lift*0.002)))
    walk = []
    for f, angles, travel in locomotion(name, height, 30):
        beat = sin(2*pi*f/30)
        angles.update(vanes(5 + (5 if shield else 12)*beat**2))
        angles["Torso"] = (angles["Torso"][0]+pitch-4, *angles["Torso"][1:])
        angles["Head"] = (angles["Head"][0]-pitch+4, *angles["Head"][1:])
        if shield:
            angles["ArmL"] = (-19+4*beat, -6, -8)
        if name == "Marksman":
            angles["ElbowR"] = (-45+3*beat, 0, 0)
        walk.append((f, angles, travel))

    preload = {arm: (35, 0, twist/2), elbow: (-67, 0, 0), "Torso": (-11, 0, -twist),
               "Head": (10, 0, twist*0.7), "Arm"+other: (-23, 0, -12), **vanes(open_angle)}
    strike = {arm: (-111, -twist/2, -twist/2), elbow: (-4, 0, 0),
              "Torso": (24, 0, twist), "Head": (-19, 0, -twist*0.68),
              "Arm"+other: (22, 0, 7), **vanes(3)}
    if name == "Warden":
        preload.update(ArmL=(-138, -15, -13), ArmR=(-143, 18, 11))
        strike.update(ArmL=(-64, -9, 0), ArmR=(-71, 12, 0), Torso=(41, 0, -5))
    aim = {"ArmR": (-83, 0, 0), "ElbowR": (-7, 0, 0), "Torso": (0, 0, -5),
           "Head": (0, 0, 5), "ArmL": (-19, 0, -14), **vanes(19)}
    recoil = {**aim, "ArmR": (-96, 0, 1), "ElbowR": (-14, 0, 0), "Torso": (-8, 0, -7)}
    alarm = {"Torso": (-17, 0, 0), "Head": (-14, 0, 0), "ArmL": (-42, -40, -6),
             "ArmR": (-49, 40, 6), **vanes(open_angle)}
    folded = {"Model": (85, 4, twist/2), "Head": (19, 0, -14), "Torso": (9, 0, 0),
              "ElbowL": (-27, 0, 0), "ArmR": (-31, 13, 0), **vanes(-9)}
    return [
        (0, 60, idle), (62, 92, walk),
        (94, 153, [(0, ready), (13, preload), (23, preload), (26, strike),
                   (31, {**strike, elbow: (-12, 0, 0)}), (45, {**ready, "Head": (-8, 0, -twist/3)}), (59, ready)]),
        (155, 195, [(0, ready), (10, aim), (18, aim), (19, recoil), (25, aim), (40, ready)]),
        (197, 251, [(0, ready), (10, {**ready, "Torso": (19, 0, 0), **vanes(-5)}),
                    (17, alarm), (32, {**alarm, **vanes(open_angle*0.8)}), (43, alarm), (54, ready)]),
        (253, 269, [(0, ready), (2, {**ready, "Torso": (-16, -8, twist/2), "Head": (4, 0, 0)}),
                    (5, {**ready, "Head": (-17, 7, -13), **vanes(22)}),
                    (10, {**ready, "Torso": (pitch+3, 2, -4)}), (16, ready)]),
        (271, 397, [(0, ready), (6, {**alarm, "Head": (17, 0, -18)}),
                    (18, {"Torso": (21, 8, 4), "LegR": (-34, 0, 0), "KneeR": (72, 0, 0),
                          "Head": (23, 0, -16)}, (0, 0, -0.11*height)),
                    (39, folded, (0, -0.10*height, 0.14*height)),
                    (46, {**folded, "Model": (80, 5, twist/2)}, (0, -0.11*height, 0.15*height)),
                    (58, folded, (0, -0.11*height, 0.13*height)),
                    (126, folded, (0, -0.11*height, 0.13*height))]),
    ]


ACTORS = [
    ("Trooper", 0.53, 1.90, 0.93, (0.63, 0.22, 0.12), (1.0, 0.38, 0.10)),
    ("Runner", 0.37, 1.63, 1.18, (0.46, 0.23, 0.64), (1.0, 0.20, 0.66)),
    ("Bulwark", 0.77, 1.92, 0.90, (0.17, 0.33, 0.39), (0.12, 0.85, 1.0)),
    ("Marksman", 0.43, 1.91, 0.98, (0.24, 0.48, 0.35), (0.34, 1.0, 0.55)),
    ("Elite", 0.63, 2.02, 1.05, (0.74, 0.53, 0.22), (1.0, 0.64, 0.11)),
    ("Exploder", 0.51, 1.82, 0.91, (0.76, 0.45, 0.11), (1.0, 0.80, 0.11)),
    ("Warden", 0.78, 3.48, 1.08, (0.70, 0.24, 0.16), (1.0, 0.46, 0.13)),
]


def build_actors():
    for spec in ACTORS:
        reset()
        name = spec[0]
        filename = "BossWarden" if name == "Warden" else "Enemy" + name
        joints = actor(*spec)
        timeline(joints, actor_clips(name, spec[2]))
        save(filename)
        export(filename, True)


def export_viewmodel():
    # Run in the authored file so rig names and the Scene animation take stay stable.
    bpy.context.scene.use_preview_range = False
    bpy.context.scene.frame_set(0)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=str(OUTPUT / "PlayerView.fbx"), use_selection=True,
        object_types={"EMPTY", "MESH", "ARMATURE"}, apply_scale_options="FBX_SCALE_UNITS",
        add_leaf_bones=False, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.04, path_mode="COPY", embed_textures=True,
    )


def build_arena_kit():
    reset()
    frame = material("FoundryFrame", (0.048, 0.073, 0.088), 0.65)
    ceramic = material("FoundryCeramic", (0.44, 0.50, 0.50))
    floor = material("FoundryFloor", (0.17, 0.22, 0.24))
    floor_alt = material("FoundryFloorAlt", (0.148, 0.196, 0.217))
    signal = material("FoundrySignal", (0.07, 0.77, 0.72), 0.2, 3)
    warning = material("FoundryWarning", (0.96, 0.35, 0.07), 0.2, 1.5)
    roots = {name: pivot(name) for name in
             ("Ground", "Wall", "Cover", "Pillar", "Platform", "Ramp", "Pad", "Trim")}
    for name, obj in roots.items():
        if name == "Ramp":
            # The scene builder already applies the slope to the collider.
            panel("RampDeck", (0, 0, -0.060), (0.98, 0.98, 0.88), floor, obj, 0.98)
            for index in range(7):
                panel("RampGrip", (0, index/8 - 0.375, 0.397), (0.80, 0.025, 0.027),
                      frame, obj, bevel=0.002)
            continue
        if name == "Trim":
            panel("TrimSeat", (0, 0, 0), (0.99, 0.98, 0.92), frame, obj)
            panel("TrimSignal", (0, 0, 0.47), (0.92, 0.55, 0.06), signal, obj)
            continue
        deck = name in {"Ground", "Platform", "Pad"}
        frame_height = 0.94 if deck else 1
        panel(name + "Frame", (0, 0, (frame_height - 1)/2),
              (1, 1, frame_height), frame, obj, 0.99, 0.009)
        if name == "Ground":
            tile_count = 8
            tile_span = 1 / tile_count
            groups = {floor: [], floor_alt: []}
            for x in range(tile_count):
                for y in range(tile_count):
                    mat = floor_alt if (x + 2*y) % 5 == 0 else floor
                    center = ((x+0.5)*tile_span - 0.5, (y+0.5)*tile_span - 0.5, 0.467)
                    size = (tile_span - 0.00045, tile_span - 0.00045, 0.066)
                    # Narrow expansion joints, with a small chamfer on the slab corners.
                    w, d, h = size
                    groups[mat].append(loft("Tile", center,
                        [(-h/2, w, d, 0), (h/2, w, d, 0)], mat, obj,
                        bevel=0, corner=(0.992, 0.992)))
            for mat, parts in groups.items():
                combine_panels(parts, mat.name + "Panels", mat, obj)
        elif deck:
            for x in (-1, 1):
                for y in (-1, 1):
                    panel("DeckTile", (0.25*x, 0.25*y, 0.467), (0.487, 0.487, 0.066),
                          ceramic, obj, bevel=0.002)
        else:
            for sign in (-1, 1):
                panel("Armor", (0, sign*0.47, 0.02), (0.91, 0.051, 0.85),
                      ceramic, obj, 0.87)
                for i in range(3):
                    slash = panel("Signal", ((i-1)*0.18, sign*0.499, -0.21),
                                  (0.065, 0.018, 0.27), warning if name == "Cover" else signal, obj)
                    slash.rotation_euler.y = radians(-23)
    variants = list(roots.items())
    for i, (_, obj) in enumerate(variants):
        obj.location.x = i*1.35
    save("ArenaKit")
    bpy.ops.object.select_all(action="DESELECT")
    for name, obj in variants:
        obj.location.x = 0
        for part in (obj, *obj.children_recursive):
            part.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=str(OUTPUT / (name + ".fbx")), use_selection=True,
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z", axis_up="Y", add_leaf_bones=False, bake_anim=False)
        for part in (obj, *obj.children_recursive):
            part.select_set(False)


def build_pickup(name, color, is_health):
    reset()
    shell = material("FoundryFrame", (0.045, 0.064, 0.078), 0.5)
    glow = material(name + "Signal", color, emission=3)
    obj = pivot("Pickup")
    panel("Shell", (0, 0, 0), (0.46, 0.36, 0.32), shell, obj, 0.76)
    ring("SignalRim", (0, 0, 0.16), 0.185, 0.030, 0.026, glow, obj, 8)
    for sign in (-1, 1):
        if is_health:
            panel("CrossStem", (0, sign*0.18, 0), (0.05, 0.019, 0.17), glow, obj)
            panel("CrossBeam", (0, sign*0.18, 0), (0.18, 0.019, 0.05), glow, obj)
        else:
            for index in (-1, 0, 1):
                panel("ChargeCell", (index*0.075, sign*0.18, 0), (0.036, 0.018, 0.14),
                      glow, obj, 0.72)
    joints = {"Model": (obj, obj.location.copy())}
    timeline(joints, [(0, 72, [(0, {"Model": (0, 0, -180)}),
                                (18, {"Model": (0, 0, -90)}, (0, 0, 0.075)),
                                (36, {"Model": (0, 0, 0)}, (0, 0, 0.12)),
                                (54, {"Model": (0, 0, 90)}, (0, 0, 0.075)),
                                (72, {"Model": (0, 0, 180)})])])
    save(name)
    export(name, True)


def build_effect(name, color, radius, duration, rays):
    reset()
    glow = material(name + "Glow", color, emission=5)
    root = pivot("Effect")
    if name in {"ShockRing", "Explosion"}:
        ring("Wavefront", (0, 0, 0.02), radius, radius*0.09, 0.025, glow, root, 32)
    for i in range(rays):
        angle = 2*pi*i/rays
        group = pivot("Ray%02d" % i, parent=root)
        group.rotation_euler.z = angle
        length = radius*(0.46 + 0.14*(i % 3))
        blade = loft("Shard", (length*0.40, 0, 0.025),
                     [(-length/2, radius*0.095, radius*0.085, 0),
                      (-length/4, radius*0.14, radius*0.11, 0),
                      (length/2, radius*0.014, radius*0.011, 0)],
                     glow, group, 0)
        blade.rotation_euler.y = radians(62 if name != "ChargeFlash" else 42)
        for t, x in ((0, 0), (max(1, duration//4), radius*0.19), (duration, radius*0.85)):
            group.location = (x*cos(angle), x*sin(angle), x*0.28)
            group.keyframe_insert("location", frame=t)
    for frame, scale in ((0, 0.8), (1, 1.0), (duration-1, 1.3), (duration, 0.001)):
        root.scale = (scale,)*3
        root.keyframe_insert("scale", frame=frame)
    bpy.context.scene.frame_start = 0
    bpy.context.scene.frame_end = duration
    bpy.context.scene.frame_set(0)
    save(name)
    export(name, True)


def build_effects():
    for spec in (
        ("ChargeFlash", (0.26, 1.0, 0.78), 0.13, 5, 6),
        ("BreachFlash", (0.30, 0.82, 1.0), 0.19, 7, 8),
        ("ImpactSpark", (1.0, 0.84, 0.39), 0.25, 11, 7),
        ("Explosion", (1.0, 0.36, 0.11), 1.0, 19, 9),
        ("ShockRing", (1.0, 0.49, 0.15), 1.0, 24, 0),
        ("EnemyBolt", (1.0, 0.21, 0.08), 0.10, 9, 3),
        ("Tracer", (0.30, 0.96, 0.85), 0.16, 5, 4),
        ("DebrisShard", (0.57, 0.34, 0.19), 0.14, 18, 3),
    ):
        build_effect(*spec)


def build_secondary_models():
    for name in ("Conduit", "Hardware", "Drum", "SpentCell", "ImpactMark"):
        reset()
        finish = material("FoundryFrame", (0.038, 0.057, 0.067), 0.7)
        if name == "Conduit":
            loft(name, (0, 0, 0), [(-1, 0.84, 0.84, 0), (-0.83, 1, 1, 0),
                                   (0.83, 1, 1, 0), (1, 0.84, 0.84, 0)], finish, None)
        elif name == "Drum":
            loft(name, (0, 0, 0), [(-1, 0.91, 0.91, 0), (-0.90, 1, 1, 0),
                                   (-0.72, 0.87, 0.87, 0), (0.70, 0.87, 0.87, 0),
                                   (0.80, 1, 1, 0), (1, 0.91, 0.91, 0)], finish, None)
        elif name == "SpentCell":
            loft(name, (0, 0, 0), [(-0.50, 0.67, 0.67, 0), (-0.29, 1, 1, 0),
                                   (0.17, 1, 1, 0), (0.50, 0.71, 0.71, 0)], finish, None)
        elif name == "ImpactMark":
            ring(name, (0, 0, 0), 0.5, 0.13, 0.045, finish, None, 8)
        else:
            loft(name, (0, 0, 0), [(-0.5, 0.82, 0.82, 0), (-0.34, 1, 1, 0),
                                   (0.27, 1, 1, 0), (0.50, 0.75, 0.84, 0)], finish, None)
        save(name)
        export(name)


if __name__ == "__main__" and "--export-viewmodel" in sys.argv:
    export_viewmodel()
elif __name__ == "__main__":
    build_actors()
    subprocess.run([
        bpy.app.binary_path, "--background", str(ROOT / "PlayerView.blend"),
        "--python-exit-code", "1", "--python", __file__, "--", "--export-viewmodel",
    ], check=True)
    build_arena_kit()
    build_pickup("AmmoCache", (0.30, 0.82, 1.0), False)
    build_pickup("HealthCache", (0.26, 1.0, 0.54), True)
    build_effects()
    build_secondary_models()
