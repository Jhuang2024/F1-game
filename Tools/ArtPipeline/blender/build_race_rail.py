"""blender -b --factory-startup -P Tools/ArtPipeline/blender/build_race_rail.py

Six metre, double-sided W-beam. The player uses the checked-in OBJ.
"""
from pathlib import Path
from math import pi
import bpy

output = Path(__file__).resolve().parents[3] / 'Assets/Game/Resources/RaceRail.obj'
bpy.ops.wm.read_factory_settings(use_empty=True)


def box(location, size):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    bpy.context.object.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)


for x in (-2, 0, 2):
    box((x, 0, .405), (.115, .13, .89))
    box((x, 0, .85), (.14, .15, .042))

# The folded returns hide open edges and catch long highlights.
section = [(.080, -.163), (.110, -.156), (.155, -.093), (.155, -.060),
           (.093, -.022), (.093, .022), (.155, .060), (.155, .093),
           (.110, .156), (.080, .163)]
for side in (-1, 1):
    for z in (.36, .69):
        profile = section + [(d - .012, h) for d, h in reversed(section)]
        verts = [(x, side*d, z+h) for x in (-3.02, 3.02) for d, h in profile]
        n = len(profile)
        faces = [(i, (i+1) % n, (i+1) % n+n, i+n) for i in range(n)]
        faces.extend([list(reversed(range(n))), list(range(n, 2*n))])
        mesh = bpy.data.meshes.new('Beam')
        mesh.from_pydata(verts, [], faces)
        obj = bpy.data.objects.new('Beam', mesh)
        bpy.context.collection.objects.link(obj)
        for x in (-2, 0, 2):
            bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.029, depth=.025,
                location=(x, side*.102, z), rotation=(pi/2, 0, 0))

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
bpy.ops.object.join()
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.context.object.name = 'RaceRail'
bpy.ops.object.editmode_toggle()
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.uv.cube_project(cube_size=2)
bpy.ops.object.editmode_toggle()
bpy.ops.wm.obj_export(filepath=str(output), forward_axis='NEGATIVE_Z', up_axis='Y',
    export_materials=False, export_triangulated_mesh=True, export_normals=True)
