import bpy,json,os
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath='D:/DeadSignal/Work/Chair/source.glb')
objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in bpy.context.selected_objects:o.select_set(False)
for o in objs:o.select_set(True)
bpy.context.view_layer.objects.active=objs[0]
bpy.ops.object.convert(target='MESH')
bpy.ops.object.join()
base=bpy.context.object
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
original=sum(len(p.vertices)-2 for p in base.data.polygons)
report={'originalTriangles':original,'originalObjects':len(objs),'lods':[],'materials':len(base.data.materials)}
# Keep material seams while reducing the tessellation of the cushions and piping.
for level,target in enumerate([24000,8000,2000]):
 obj=base.copy();obj.data=base.data.copy();bpy.context.collection.objects.link(obj)
 obj.name='GamingChair_LOD'+str(level)
 bpy.context.view_layer.objects.active=obj
 dec=obj.modifiers.new('Game mesh reduction','DECIMATE');dec.decimate_type='COLLAPSE';dec.ratio=min(1,target/original);dec.use_collapse_triangulate=True;dec.delimit={'MATERIAL'}
 bpy.ops.object.modifier_apply(modifier=dec.name)
 report['lods'].append({'name':obj.name,'triangles':sum(len(p.vertices)-2 for p in obj.data.polygons),'vertices':len(obj.data.vertices)})
bpy.data.objects.remove(base,do_unlink=True)
for o in bpy.context.scene.objects:o.select_set(o.type=='MESH')
os.makedirs('D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/GamingChair',exist_ok=True)
bpy.ops.export_scene.fbx(filepath='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/GamingChair/GamingChair.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
open('D:/DeadSignal/Work/Chair/optimization.json','w').write(json.dumps(report,indent=2))
print(json.dumps(report))
