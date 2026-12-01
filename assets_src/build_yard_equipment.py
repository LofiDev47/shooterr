"""Build the static foundry yard props with Blender in background mode."""
from math import pi
from pathlib import Path
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_foundry import material, pivot, reset, ring
from build_traversal_art import batch_meshes, block, export_modules, strut


def cylinder(name, pos, radius, depth, finish, root, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=radius, depth=depth, location=pos)
    part = bpy.context.object
    part.name, part.parent, part.rotation_euler = name, root, rotation
    part.data.materials.append(finish)
    bevel = part.modifiers.new("Turned lip", "BEVEL")
    bevel.width, bevel.segments = 0.012, 2
    part.modifiers.new("Face normals", "WEIGHTED_NORMAL")
    return part


def stencil(root, pos, label, size):
    bpy.ops.object.text_add(location=pos, rotation=(pi / 2, 0, 0))
    obj = bpy.context.object
    obj.parent = root
    obj.data.body, obj.data.size = label, size
    obj.data.materials.append(enamel)
    bpy.ops.object.convert(target="MESH")


def receiver():
    root = pivot("AirReceiver")
    for x in (-0.8, 0.8):
        block("Saddle foot", (x, 0, .09), (.34, 1.26, .18), frame, root)
        block("Saddle", (x, 0, .38), (.20, .8, .56), frame, root)
    cylinder("Pressure vessel", (0, 0, .92), .56, 2.32, teal, root, (0, pi/2, 0))
    for side in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=12, location=(side*1.14, 0, .92))
        cap = bpy.context.object
        cap.scale, cap.parent = (.25, .556, .556), root
        cap.data.materials.append(teal)
        cylinder("Weld flange", (side*1.14, 0, .92), .58, .055, steel, root, (0, pi/2, 0))
    cylinder("Valve stem", (.65, 0, 1.56), .065, .35, steel, root)
    ring("Handwheel", (.65, 0, 1.73), .22, .034, .045, ochre, root, 24)
    for angle in (0, pi/3, -pi/3):
        spoke = block("Spoke", (.65, 0, 1.73), (.40, .023, .023), ochre, root)
        spoke.rotation_euler.z = angle
    cylinder("Gauge stem", (-.66, 0, 1.52), .04, .25, steel, root)
    cylinder("Gauge bezel", (-.66, 0, 1.73), .16, .12, frame, root, (pi/2, 0, 0))
    cylinder("Gauge dial", (-.66, -.062, 1.73), .133, .01, enamel, root, (pi/2, 0, 0))
    strut("Pointer", (-.66, -.073, 1.73), (-.59, -.073, 1.79), .012, .01, frame, root)
    block("Data plate", (0, -.553, .94), (.94, .023, .22), frame, root)
    stencil(root, (-.42, -.568, .89), "AIR  /  08 BAR", .12)
    return root


def pipe_rack():
    root = pivot("StockRack")
    for x in (-1.08, 1.08):
        block("Sleeper", (x, 0, .12), (.24, 1.62, .24), frame, root)
        for y in (-.74, .74):
            block("Retainer", (x, y, .50), (.13, .13, .96), ochre, root)
    for y, z in [(-.44,.47), (0,.47), (.44,.47), (-.22,.85), (.22,.85)]:
        tube = ring("Hollow stock", (0,y,z), .222, .032, 3.12, steel, root, 32)
        tube.rotation_euler.y = pi/2
        for x in (-1.47, 1.47):
            band = ring("Stock grade band", (x,y,z), .224, .004, .060, ochre, root, 32)
            band.rotation_euler.y = pi/2
    return root


def switchgear():
    root = pivot("Switchgear")
    block("Concrete curb", (0,0,.12), (2.42,.99,.24), brick, root, .045)
    block("Cabinet", (0,0,1.1), (2.24,.82,1.84), frame, root, .04)
    for x in (-.54,.54):
        block("Access door", (x,-.42,1.13), (1.04,.06,1.66), teal, root)
        for i in range(6):
            block("Folded louvre", (x,-.465,.60+i*.076), (.77,.055,.029), frame, root)
        block("Latch", (x+.38,-.49,1.32), (.04,.07,.20), steel, root)
    block("Header", (0,-.46,1.78), (1.92,.03,.21), frame, root)
    stencil(root, (-.88,-.483,1.73), "SUBSTATION   /   LV-04", .135)
    for i in range(3):
        cylinder("Breaker status", (-.84+i*.13,-.471,1.42), .035,.03, lamp,root,(pi/2,0,0))
    return root


reset()
teal = material("Mill Enamel", (.12,.34,.31))
frame = material("Blackened Iron", (.16,.18,.19))
steel = material("Rolled Steel", (.42,.46,.46))
ochre = material("Safety Ochre", (.80,.50,.12))
enamel = material("Kiln Ivory", (.75,.72,.60))
brick = material("Fireclay", (.50,.32,.22))
lamp = material("Pilot Glass", (.17,.72,.61), emission=1)
modules = [receiver(), pipe_rack(), switchgear()]
for module in modules:
    batch_meshes(module)
export_modules(modules)
