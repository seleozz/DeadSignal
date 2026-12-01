import bpy,json,os
from mathutils import Vector
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/BlenderBed'
os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/gamingroom_37540_autosave.blend')
root=bpy.data.objects['Bed 01']
source=[o for o in [root]+list(root.children_recursive) if o.type=='MESH']
dg=bpy.context.evaluated_depsgraph_get()
copies=[]
for o in source:
    mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
    c=bpy.data.objects.new(o.name+'_Export',mesh);bpy.context.collection.objects.link(c);c.matrix_world=o.matrix_world.copy();copies.append(c)
for o in list(bpy.data.objects):
    if o not in copies:bpy.data.objects.remove(o,do_unlink=True)
for o in copies:o.select_set(True)
bpy.context.view_layer.objects.active=copies[0]
bpy.ops.object.join();base=bpy.context.object
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
original=sum(len(p.vertices)-2 for p in base.data.polygons)
coords=[v.co.copy() for v in base.data.vertices]
lo=Vector([min(v[i] for v in coords) for i in range(3)]);hi=Vector([max(v[i] for v in coords) for i in range(3)])
print('SOURCE BOUNDS',list(hi-lo),flush=True)
# Center at floor level; keep the source proportions and a 2.2 m bed length.
scale=2.2/max((hi-lo).x,(hi-lo).y)
for v in base.data.vertices:v.co=(v.co-Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z)))*scale
dec=base.modifiers.new('Game reduction','DECIMATE');dec.ratio=min(1,18000/original);dec.use_collapse_triangulate=True;dec.delimit={'MATERIAL'}
bpy.ops.object.modifier_apply(modifier=dec.name)
# Bake Blender material colors into one portable atlas for one draw call per LOD.
if base.data.uv_layers.active:base.data.uv_layers.active.name='SourceUV'
for mat in base.data.materials:
    if not mat:continue
    mat.use_nodes=True
    for node in mat.node_tree.nodes:
        if node.type=='TEX_IMAGE':node.extension='REPEAT'
        if node.type=='UVMAP' and not node.uv_map:node.uv_map='SourceUV'
    # Keep existing texture coordinates on the original UV layer during baking.
    uv=mat.node_tree.nodes.new('ShaderNodeUVMap');uv.uv_map='SourceUV'
    for node in list(mat.node_tree.nodes):
        if node.type=='TEX_IMAGE' and not node.inputs['Vector'].is_linked:mat.node_tree.links.new(uv.outputs['UV'],node.inputs['Vector'])
base.data.uv_layers.new(name='GameAtlas');base.data.uv_layers.active_index=len(base.data.uv_layers)-1
base.data.uv_layers.active.active_render=True
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=0.015);bpy.ops.object.mode_set(mode='OBJECT')
image=bpy.data.images.new('Bed_BaseColor',width=1024,height=1024)
for mat in base.data.materials:
    if not mat:continue
    nodes=mat.node_tree.nodes;node=nodes.new('ShaderNodeTexImage');node.image=image;nodes.active=node
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1
scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True;scene.render.bake.margin=8
bpy.ops.object.bake(type='DIFFUSE')
image.filepath_raw=OUT+'/Bed_BaseColor.png';image.file_format='PNG';image.save()
mat=bpy.data.materials.new('Bed_Atlas');mat.use_nodes=True
bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=0.85
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
base.data.materials.clear();base.data.materials.append(mat)
for p in base.data.polygons:p.material_index=0
for layer in list(base.data.uv_layers):
    if layer.name!='GameAtlas':base.data.uv_layers.remove(layer)
base.data.uv_layers.active_index=0
base.data.uv_layers[0].active_render=True
report={'sourceObjects':len(source),'originalTriangles':original,'dimensionsMeters':list((hi-lo)*scale),'lods':[],'materialsPerLOD':1,'atlasSize':1024}
tri=sum(len(p.vertices)-2 for p in base.data.polygons)
for level,target in enumerate([18000,6000,1500]):
    o=base.copy();o.data=base.data.copy();bpy.context.collection.objects.link(o);o.name='Bed_LOD'+str(level);bpy.context.view_layer.objects.active=o
    if level:
        dec=o.modifiers.new('LOD reduction','DECIMATE');dec.ratio=target/tri;dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
    report['lods'].append({'name':o.name,'triangles':sum(len(p.vertices)-2 for p in o.data.polygons)})
bpy.data.objects.remove(base,do_unlink=True)
for o in bpy.context.scene.objects:o.select_set(o.type=='MESH')
bpy.ops.export_scene.fbx(filepath=OUT+'/Bed.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
open('D:/DeadSignal/Work/bed-optimization.json','w').write(json.dumps(report,indent=2))
print(json.dumps(report),flush=True)

