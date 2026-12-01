import bpy,json,os
from mathutils import Vector
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/BlenderWindow'
os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/Gaming_Room(online)_37540_autosave.blend')
objects=[bpy.data.objects['Window.'+str(i).zfill(3)] for i in range(1,12)]
points=[o.matrix_world @ Vector(v) for o in objects for v in o.bound_box]
lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)])
pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
copies=[]
for o in objects:
    mesh=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()),depsgraph=bpy.context.evaluated_depsgraph_get())
    for v in mesh.vertices:v.co=o.matrix_world @ v.co-pivot
    c=bpy.data.objects.new(o.name,mesh);bpy.context.collection.objects.link(c);copies.append(c)
for o in list(bpy.data.objects):
    if o not in copies:bpy.data.objects.remove(o,do_unlink=True)
report={'dimensions':list(hi-lo),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in copies),'materials':{}}
for o in copies:
    for mat in o.data.materials:
        if mat:
            bs=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if mat.use_nodes else None
            report['materials'][mat.name]=list(bs.inputs['Base Color'].default_value) if bs else list(mat.diffuse_color)
for kind in ['Frame','Glass']:
    bpy.ops.object.select_all(action='DESELECT')
    group=[o for o in bpy.context.scene.objects if o.type=='MESH' and ('Glass' in o.data.materials[0].name)==(kind=='Glass')]
    for o in group:o.select_set(True)
    bpy.context.view_layer.objects.active=group[0];bpy.ops.object.join();bpy.context.object.name='Window'+kind
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUT+'/Window.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
open('D:/DeadSignal/Work/window-export.json','w').write(json.dumps(report,indent=2));print(json.dumps(report))

