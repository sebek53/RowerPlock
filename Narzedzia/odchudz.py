# Zmniejsza liczbę trójkątów postaci, bo przeglądarka wysyła jej siatkę do karty w każdej klatce.
# blender -b --factory-startup -P Narzedzia/odchudz.py -- wejscie.fbx wyjscie.fbx cel_trojkatow
import sys
from collections import Counter

import bpy

wejscie, wyjscie, cel = sys.argv[-3], sys.argv[-2], int(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=wejscie, automatic_bone_orientation=False)
cialo = next(o for o in bpy.data.objects if o.type == 'MESH')


def policz():
    c = Counter()
    for p in cialo.data.polygons:
        c[cialo.data.materials[p.material_index].name] += len(p.vertices) - 2
    return sum(c.values()), c.most_common()


ile, czesci = policz()
print('PRZED', ile, czesci, 'wierzcholki', len(cialo.data.vertices))
m = cialo.modifiers.new('Mniej', 'DECIMATE')
m.ratio = cel / ile
m.use_collapse_triangulate = True
bpy.context.view_layer.objects.active = cialo
while cialo.modifiers.find('Mniej') > 0:                 # przed szkieletem, żeby wagi kości zostały
    bpy.ops.object.modifier_move_up(modifier='Mniej')
bpy.ops.object.modifier_apply(modifier='Mniej')
ile, czesci = policz()
print('PO', ile, czesci, 'wierzcholki', len(cialo.data.vertices))
bpy.ops.export_scene.fbx(filepath=wyjscie, object_types={'MESH', 'ARMATURE'}, add_leaf_bones=False, bake_anim=False, mesh_smooth_type='OFF')
