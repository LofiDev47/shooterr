"""Build the Foundry catwalk kit and drone.

Run from the project root with Blender in background:
    blender -b --factory-startup --python assets_src/build_traversal_art.py
"""

from math import cos, pi, radians, sin
from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))

from build_foundry import OUTPUT, export, loft, material, mesh, panel, pivot, reset, ring, save, shell, timeline


def block(name, location, size, mat, parent, bevel=0.012):
    x, y, z = (dimension / 2 for dimension in size)
    vertices = [(-x, -y, -z), (x, -y, -z), (x, y, -z), (-x, y, -z),
                (-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)]
    faces = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5),
             (2, 3, 7, 6), (3, 0, 4, 7)]
    return mesh(name, vertices, faces, location, mat, parent, bevel)


def strut(name, start, end, width, depth, mat, parent):
    start, end = Vector(start), Vector(end)
    axis = end - start
    part = block(name, (start + end) / 2, (width, depth, axis.length), mat, parent, 0.009)
    part.rotation_euler = axis.to_track_quat("Z", "Y").to_euler()


def batch_meshes(root):
    """Bake the machined edges and batch static pieces by finish."""
    groups = {}
    for part in root.children:
        groups.setdefault(part.data.materials[0], []).append(part)

    for finish, parts in groups.items():
        bpy.ops.object.select_all(action="DESELECT")
        for part in parts:
            part.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.convert(target="MESH")
        bpy.ops.object.join()
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bpy.context.object.name = finish.name + " Mesh"


def export_modules(modules):
    bpy.ops.object.select_all(action="DESELECT")
    for root in modules:
        authored_location = root.location.copy()
        root.location = (0, 0, 0)
        for part in (root, *root.children):
            part.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=str(OUTPUT / (root.name + ".fbx")), use_selection=True,
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z", axis_up="Y", object_types={"EMPTY", "MESH"},
            add_leaf_bones=False, bake_anim=False,
        )
        for part in (root, *root.children):
            part.select_set(False)
        root.location = authored_location


def build_catwalk():
    reset()
    frame = material("FoundryFrame", (0.048, 0.073, 0.088), 0.65)
    ceramic = material("FoundryCeramic", (0.44, 0.50, 0.50))
    floor = material("FoundryFloor", (0.17, 0.22, 0.24))
    grip = material("FoundryFloorAlt", (0.148, 0.196, 0.217))
    signal = material("CatwalkMarkerGlow", (0.09, 0.56, 0.53), 0.2, 2)
    safety = material("CatwalkSafetyPaint", (0.58, 0.27, 0.065), 0.12)

    # Physical dimensions. Origin is on the walking surface, at midspan.
    span = pivot("CatwalkSpan")
    block("Deck chassis", (0, 0, -0.135), (1.94, 3.895, 0.21), frame, span, 0.02)
    for longitudinal in (-1.461, -0.487, 0.487, 1.461):
        for side in (-1, 1):
            block("Pressed steel tread", (side * 0.505, longitudinal, -0.036),
                  (0.993, 0.953, 0.072), floor, span, 0.012)
            for offset in (-0.29, 0, 0.29):
                block("Recessed grip bar", (side * 0.505, longitudinal + offset, 0.001),
                      (0.76, 0.027, 0.009), grip, span, 0.003)

    for side in (-1, 1):
        x = side * 1.09
        block("Folded edge", (x, 0, -0.043), (0.21, 3.895, 0.098), ceramic, span, 0.014)
        block("Lower truss chord", (x, 0, -0.34), (0.18, 3.87, 0.10), frame, span, 0.014)
        for index in range(4):
            start = index * 0.96 - 1.92
            end = start + 0.96
            z0, z1 = (-0.14, -0.33) if index % 2 == 0 else (-0.33, -0.14)
            strut("Diagonal web", (x, start, z0), (x, end, z1), 0.105, 0.115, ceramic, span)
        for y in (-1.89, 0, 1.89):
            block("Splice plate", (side * 1.16, y, -0.185), (0.07, 0.105, 0.285),
                  frame, span)
        for y in (-0.96, 0.96):
            block("Recessed marker housing", (side * 1.16, y, -0.122), (0.08, 0.61, 0.095),
                  frame, span)
            block("Cyan position marker", (side * 1.203, y, -0.122), (0.014, 0.41, 0.029),
                  signal, span, 0.004)
        for y in (-1.52, 1.52):
            block("Edge hazard marking", (x, y, 0.008), (0.13, 0.24, 0.008), safety, span, 0.002)

    # x = across the deck, -Y = away from the high end toward the corner platform.
    landing = pivot("CatwalkLanding")
    for y, height in ((-0.27, 0.4), (-0.83, 0.2)):
        block("Stair tread", (0, y, height / 2), (2.38, 0.56, height), frame, landing)
        block("Pressed steel tread cap", (0, y + 0.009, height - 0.025),
              (2.34, 0.526, 0.05), floor, landing, 0.009)
        block("Safety nosing", (0, y - 0.266, height - 0.025), (2.08, 0.032, 0.038),
              safety, landing, 0.004)
        for side in (-1, 1):
            block("Folded stair cheek", (side * 1.12, y, height / 2), (0.14, 0.54, height - 0.025),
                  ceramic, landing)

    # One column assembly joins the deck to the floor at the existing cover location.
    pier = pivot("CatwalkPier")
    block("Anchor shoe", (0, 0, 0.09), (0.77, 1.81, 0.18), frame, pier, 0.025)
    block("Structural core", (0, 0, 1.22), (0.66, 1.70, 2.18), frame, pier, 0.04)
    block("Saddle cap", (0, 0, 2.27), (0.87, 1.82, 0.26), frame, pier, 0.02)
    for side in (-1, 1):
        for y in (-0.61, 0.61):
            block("Ceramic column guard", (0.328 * side, y, 1.13), (0.09, 0.40, 1.83),
                  ceramic, pier, 0.026)
        block("Recessed signal housing", (0.34 * side, 0, 1.15), (0.045, 0.38, 1.24), grip, pier)
        block("Warning stripe", (0.365 * side, 0, 0.53), (0.012, 0.28, 0.089), safety, pier, 0.003)

    modules = (span, landing, pier)
    for module, position in zip(modules, ((0, 0, 0.45), (3.4, 0, 0), (5.5, 0, 0))):
        module.location = position
    save("CatwalkKit")
    for module in modules:
        batch_meshes(module)
    export_modules(modules)


def build_drone():
    reset()
    armor = material("DroneArmor", (0.31, 0.42, 0.47), 0.5)
    frame = material("DroneGraphite", (0.040, 0.055, 0.070), 0.65)
    alloy = material("DroneAlloy", (0.40, 0.44, 0.44), 0.55)
    optic = material("DroneOpticGlow", (1.0, 0.24, 0.052), 0.2, 3)
    exhaust = material("DroneThrustGlow", (0.19, 0.70, 1.0), 0.2, 2.4)
    joints = {}

    def joint(name, location, parent=None):
        obj = pivot(name, location, parent)
        joints[name] = obj, obj.location.copy()
        return obj

    model = joint("Model", (0, 0, 0))
    hull = joint("Airframe", (0, 0, 0.47), model)
    shell("Keel", (0, 0.035, -0.011), (0.49, 0.80, 0.39), frame, hull, sweep=0.10)
    shell("Dorsal shell", (0, 0.07, 0.12), (0.49, 0.77, 0.28), armor, hull, sweep=0.16)
    eye = joint("Scanner", (0, -0.29, 0.035), hull)
    shell("Gimbal cassette", (0, -0.05, 0), (0.27, 0.23, 0.20), alloy, eye)
    ring("Iris bezel", (0, -0.16, 0), 0.102, 0.025, 0.08, frame, eye, 18).rotation_euler.x = radians(90)
    shell("Iris glow", (0, -0.201, 0), (0.138, 0.019, 0.13), optic, eye)
    shell("Underslung emitter", (0, -0.32, -0.08), (0.14, 0.46, 0.12), armor, hull)
    ring("Pulse aperture", (0, -0.555, -0.075), 0.048, 0.012, 0.018, optic, hull).rotation_euler.x = radians(90)
    for side, sign in (("L", -1), ("R", 1)):
        strut("Outrigger", (sign*0.13, 0.07, 0.04), (sign*0.43, 0.13, 0.09), 0.086, 0.12, alloy, hull)
        pod = joint("Pod"+side, (sign*0.435, 0.12, 0.08), hull)
        ring("Armored lift duct", (0, 0, 0), 0.216, 0.039, 0.135, armor, pod, 24)
        ring("Lift stator", (0, 0, -0.063), 0.189, 0.016, 0.028, exhaust, pod, 24)
        rotor = joint("Rotor"+side, (0, 0, 0), pod)
        for i in range(5):
            angle = i*2*pi/5
            blade = panel("Impeller blade", (0.101*cos(angle), 0.101*sin(angle), 0),
                          (0.15, 0.055, 0.019), frame, rotor, 0.75, 0.002)
            blade.rotation_euler = (radians(15), 0, angle-0.19)
        shell("Motor hub", (0, 0, 0), (0.08, 0.08, 0.061), alloy, rotor)
        fin = panel("Fork tail", (sign*0.123, 0.30, 0.15), (0.046, 0.30, 0.18), armor, hull, 0.69)
        fin.rotation_euler = (radians(-31), sign*radians(22), 0)

    clips = []
    # Pose tuples give airframe pitch, bank, scanner yaw and pod vector angle.
    takes = [
        (0, 60, [(0,0,1,-9,2),(16,2,-3,-9,-5),(23,2,-3,17,-5),(42,-2,3,17,5),(60,0,1,-9,2)]),
        (62,92, [(0,10,3,0,-13),(8,12,-2,3,-18),(16,8,-3,0,-12),(23,9,2,-3,-15),(30,10,3,0,-13)]),
        (94,153, [(0,0,0,0,0),(22,-13,-9,8,23),(26,25,8,0,-31),(40,6,3,0,-7),(59,0,0,0,0)]),
        (155,195, [(0,0,2,-8,1),(10,0,0,0,15),(18,0,0,0,15),(19,-12,0,0,-24),(25,3,1,0,4),(40,0,0,0,0)]),
        (197,251, [(0,0,0,0,0),(14,-8,4,-10,15),(28,9,-7,15,-14),(54,0,0,0,0)]),
        (253,269, [(0,0,0,0,0),(3,-9,24,-13,20),(8,4,-9,8,-8),(16,0,0,0,0)]),
        (271,397, [(0,0,0,0,0),(8,-12,22,18,36),(28,17,80,-24,61),(44,21,141,-32,74),(126,21,141,-32,74)]),
    ]
    for start, end, poses in takes:
        keys = []
        for f, pitch, bank, yaw, vector in poses:
            keys.append((f, {"Airframe": (pitch, bank, 0), "Scanner": (-pitch*0.6, 0, yaw),
                             "PodL": (vector, -bank*0.45, 0), "PodR": (vector, -bank*0.45, 0)}))
        clips.append((start, end, keys))
    timeline(joints, clips)
    # Explicit sub-turn increments preserve spin direction in the baked FBX.
    for start, end, _ in takes:
        for f in range(end-start+1):
            turns = (min(f, 36) if start == 271 else f) / (end-start)
            for side, sign in (("L", -1), ("R", 1)):
                rotor = joints["Rotor"+side][0]
                rotor.rotation_euler.z = sign*turns*2*pi*max(1, round((end-start)/8))
                rotor.keyframe_insert("rotation_euler", frame=start+f)
    bpy.context.scene.frame_set(0)
    save("EnemyDrone")
    export("EnemyDrone", True)


if __name__ == "__main__":
    build_catwalk()
    build_drone()
