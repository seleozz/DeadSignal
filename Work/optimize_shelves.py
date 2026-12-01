import bpy,json,os,bmesh
from mathutils import Vector
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/WallShelves'
os.makedirs(OUT,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/Downloads/GAMING+ROOM+LOW+POLY+LE+STRIX.blend')
names=['Plane.017','Plane.018','Plane.019','Plane.046','Plane.047','Plane.048','Plane.033']+['Plane.'+str(i).zfill(3) for i in [71,73,74,75,76,77,78,79]]+['GA_cactus','GA_clay_pot','GA_ground_pot','GA_stones','GA_vase']
anchor=Vector((-.310576588,.999875188,0));scale=3
report={'sourceObjects':len(names),'colliders':[],'lods':[]}
for name in ['Plane.017','Plane.018','Plane.019']:
    o=bpy.data.objects[name];points=[o.matrix_world @ Vector(v) for v in o.bound_box]
    lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)])
    c=((lo+hi)/2-anchor)*scale;s=(hi-lo)*scale
    report['colliders'].append({'name':name,'center':[c.x,c.z,c.y],'size':[s.x,s.z,s.y]})
dg=bpy.context.evaluated_depsgraph_get();copies=[]
palette=[(.12,.19,.24,1),(.29,.12,.08,1),(.15,.19,.10,1),(.32,.23,.12,1),(.16,.12,.20,1),(.08,.14,.18,1)]
for idx,name in enumerate(names):
    o=bpy.data.objects[name];mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
    for v in mesh.vertices:v.co=(o.matrix_world @ v.co-anchor)*scale
    c=bpy.data.objects.new(name+'_Export',mesh);bpy.context.collection.objects.link(c);copies.append(c)
    if not mesh.materials or all(m is None for m in mesh.materials):
        mat=bpy.data.materials.new(name+'_Book');mat.diffuse_color=palette[idx%len(palette)];mat.use_nodes=True;mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=mat.diffuse_color;mesh.materials.clear();mesh.materials.append(mat)
    for mat in mesh.materials:
        if mat:
            mat.use_nodes=True
            colors={'cactus_gasteria':(.06,.19,.055,1),'clay_pot':(.34,.14,.065,1),'ground_pot5':(.045,.025,.012,1),'stones':(.19,.18,.15,1),'vase_gasteria':(.28,.11,.045,1)}
            if mat.name in colors and any(n.type=='TEX_IMAGE' and (not n.image or not n.image.has_data) for n in mat.node_tree.nodes):
                mat.node_tree.nodes.clear();out=mat.node_tree.nodes.new('ShaderNodeOutputMaterial');bs=mat.node_tree.nodes.new('ShaderNodeBsdfPrincipled');bs.inputs['Base Color'].default_value=colors[mat.name];bs.inputs['Roughness'].default_value=.8;mat.node_tree.links.new(bs.outputs[0],out.inputs['Surface'])
            bs=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
            if bs and not bs.inputs['Base Color'].is_linked:
                # Preserve flat colors from the original low-poly scene.
                if mat.name=='black':bs.inputs['Base Color'].default_value=(.018,.02,.025,1)
for o in list(bpy.data.objects):
    if o not in copies:bpy.data.objects.remove(o,do_unlink=True)
for o in copies:o.select_set(True)
bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();base=bpy.context.object
report['originalTriangles']=sum(len(p.vertices)-2 for p in base.data.polygons)
bm=bmesh.new();bm.from_mesh(base.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00015);bm.to_mesh(base.data);bm.free()
tri=sum(len(p.vertices)-2 for p in base.data.polygons)
dec=base.modifiers.new('Game mesh reduction','DECIMATE');dec.ratio=min(1,6500/tri);dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
if base.data.uv_layers.active:base.data.uv_layers.active.name='SourceUV'
else:base.data.uv_layers.new(name='SourceUV')
for mat in base.data.materials:
    if not mat:continue
    mat.use_nodes=True;uv=mat.node_tree.nodes.new('ShaderNodeUVMap');uv.uv_map='SourceUV'
    for node in list(mat.node_tree.nodes):
        if node.type=='TEX_IMAGE' and not node.inputs['Vector'].is_linked:mat.node_tree.links.new(uv.outputs['UV'],node.inputs['Vector'])
base.data.uv_layers.new(name='GameAtlas');base.data.uv_layers.active_index=len(base.data.uv_layers)-1;base.data.uv_layers.active.active_render=True
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.008);bpy.ops.object.mode_set(mode='OBJECT')
image=bpy.data.images.new('Shelves_BaseColor',width=1024,height=1024)
for mat in base.data.materials:
    if mat:
        node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;mat.node_tree.nodes.active=node
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1;scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True;scene.render.bake.margin=4
bpy.ops.object.bake(type='DIFFUSE');image.filepath_raw=OUT+'/Shelves_BaseColor.png';image.file_format='PNG';image.save()
mat=bpy.data.materials.new('Shelves_Atlas');mat.use_nodes=True;tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;mat.node_tree.links.new(tex.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
base.data.materials.clear();base.data.materials.append(mat)
for p in base.data.polygons:p.material_index=0
for layer in list(base.data.uv_layers):
    if layer.name!='GameAtlas':base.data.uv_layers.remove(layer)
base.data.uv_layers.active_index=0;base.data.uv_layers[0].active_render=True
tri=sum(len(p.vertices)-2 for p in base.data.polygons)
for level,target in enumerate([6500,2500]):
    o=base.copy();o.data=base.data.copy();bpy.context.collection.objects.link(o);o.name='Shelves_LOD'+str(level);bpy.context.view_layer.objects.active=o
    if level:
        dec=o.modifiers.new('LOD reduction','DECIMATE');dec.ratio=min(1,target/tri);dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
    report['lods'].append(sum(len(p.vertices)-2 for p in o.data.polygons))
bpy.data.objects.remove(base,do_unlink=True)
for o in bpy.context.scene.objects:o.select_set(o.type=='MESH')
bpy.ops.export_scene.fbx(filepath=OUT+'/Shelves.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
open('D:/DeadSignal/Work/shelves-optimization.json','w').write(json.dumps(report,indent=2));print(json.dumps(report),flush=True)

