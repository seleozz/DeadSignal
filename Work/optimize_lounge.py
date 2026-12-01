import bpy,json,os,bmesh
from mathutils import Vector
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/Lounge'
os.makedirs(OUT,exist_ok=True)
SOURCE='C:/Users/ibreu/AppData/Local/Temp/Room+#1_37540_autosave.blend'
jobs=[('Sofa',['Sofa','Book9'],[9000,3500,1000]),('CoffeeTable',['Tea Table','Coffee','Phone','PS4 Controller','PS4 Controller.001'],[10000,3000,800]),('TVCabinet',['Tv Cabinet','Dvd Player','PS4 Top','Remote']+['Book' if i==1 else 'Book'+str(i) for i in range(1,9)],[4500,1600,500]),('Television',['Television'],[1000,1000,1000]),('Soundbar',['Soundbar'],[2200,800,250])]
reports=[]
for label,roots,targets in jobs:
    bpy.ops.wm.open_mainfile(filepath=SOURCE)
    originals=set()
    for name in roots:
        root=bpy.data.objects[name];originals.update([root]+list(root.children_recursive))
    dg=bpy.context.evaluated_depsgraph_get();copies=[]
    for o in originals:
        if o.type!='MESH':continue
        world=[o.matrix_world @ Vector(v) for v in o.bound_box]
        extent=max(max(v[i] for v in world)-min(v[i] for v in world) for i in range(3))*.38
        if extent<.015:continue
        if o.name=='Plane.007' and label=='Sofa':continue
        mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
        c=bpy.data.objects.new(o.name+'_Export',mesh);bpy.context.collection.objects.link(c);c.matrix_world=o.matrix_world.copy();copies.append(c)
    for o in list(bpy.data.objects):
        if o not in copies:bpy.data.objects.remove(o,do_unlink=True)
    for o in copies:o.select_set(True)
    bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();base=bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    original=sum(len(p.vertices)-2 for p in base.data.polygons)
    lo=Vector([min(v.co[i] for v in base.data.vertices) for i in range(3)]);hi=Vector([max(v.co[i] for v in base.data.vertices) for i in range(3)])
    scale=.38
    for v in base.data.vertices:v.co=(v.co-Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z)))*scale
    bm=bmesh.new();bm.from_mesh(base.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0002);bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.00005);bm.to_mesh(base.data);bm.free()
    current=sum(len(p.vertices)-2 for p in base.data.polygons)
    dec=base.modifiers.new('Game mesh reduction','DECIMATE');dec.ratio=min(1,targets[0]/current);dec.use_collapse_triangulate=True;dec.delimit=set();bpy.ops.object.modifier_apply(modifier=dec.name)
    if base.data.uv_layers.active:base.data.uv_layers.active.name='SourceUV'
    else:base.data.uv_layers.new(name='SourceUV')
    fallback=[]
    for mat in base.data.materials:
        if not mat:continue
        mat.use_nodes=True;nodes=mat.node_tree.nodes;links=mat.node_tree.links
        # Source scene contains unavailable image files (magenta in the reference).
        # Replace just those missing images with neutral colors of the same surface.
        for node in list(nodes):
            if node.type=='TEX_IMAGE' and (not node.image or not node.image.has_data):
                color=(.035,.045,.065,1) if 'Display' in mat.name else (.07,.065,.06,1)
                rgb=nodes.new('ShaderNodeRGB');rgb.outputs[0].default_value=color
                for link in list(node.outputs['Color'].links):links.new(rgb.outputs[0],link.to_socket)
                fallback.append(mat.name)
        if mat.name in ['TVDisplay','TVBacklight']:
            nodes.clear();out=nodes.new('ShaderNodeOutputMaterial');bs=nodes.new('ShaderNodeBsdfPrincipled');bs.inputs['Base Color'].default_value=(.018,.027,.045,1);bs.inputs['Roughness'].default_value=.32;links.new(bs.outputs[0],out.inputs['Surface'])
        uv=nodes.new('ShaderNodeUVMap');uv.uv_map='SourceUV'
        for node in list(nodes):
            if node.type=='TEX_IMAGE' and not node.inputs['Vector'].is_linked:links.new(uv.outputs['UV'],node.inputs['Vector'])
            if node.type=='UVMAP' and not node.uv_map:node.uv_map='SourceUV'
    base.data.uv_layers.new(name='GameAtlas');base.data.uv_layers.active_index=len(base.data.uv_layers)-1;base.data.uv_layers.active.active_render=True
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.008);bpy.ops.object.mode_set(mode='OBJECT')
    image=bpy.data.images.new(label+'_BaseColor',width=1024,height=1024)
    for mat in base.data.materials:
        if mat:
            n=mat.node_tree.nodes.new('ShaderNodeTexImage');n.image=image;mat.node_tree.nodes.active=n
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1
    scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True;scene.render.bake.margin=4
    bpy.ops.object.bake(type='DIFFUSE');image.filepath_raw=OUT+'/'+label+'_BaseColor.png';image.file_format='PNG';image.save()
    mat=bpy.data.materials.new(label+'_Atlas');mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=.6
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    base.data.materials.clear();base.data.materials.append(mat)
    for p in base.data.polygons:p.material_index=0
    for layer in list(base.data.uv_layers):
        if layer.name!='GameAtlas':base.data.uv_layers.remove(layer)
    base.data.uv_layers.active_index=0;base.data.uv_layers[0].active_render=True
    report=dict(name=label,sourceObjects=len(copies),originalTriangles=original,dimensions=list((hi-lo)*scale),missingTextureFallbacks=list(set(fallback)),lods=[])
    tri=sum(len(p.vertices)-2 for p in base.data.polygons)
    levels=targets if tri>1000 else [targets[0]]
    for level,target in enumerate(levels):
        o=base.copy();o.data=base.data.copy();bpy.context.collection.objects.link(o);o.name=label+'_LOD'+str(level);bpy.context.view_layer.objects.active=o
        if level:
            dec=o.modifiers.new('LOD reduction','DECIMATE');dec.ratio=min(1,target/tri);dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
        report['lods'].append(sum(len(p.vertices)-2 for p in o.data.polygons))
    bpy.data.objects.remove(base,do_unlink=True)
    for o in bpy.context.scene.objects:o.select_set(o.type=='MESH')
    bpy.ops.export_scene.fbx(filepath=OUT+'/'+label+'.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
    reports.append(report);open('D:/DeadSignal/Work/lounge-optimization.json','w').write(json.dumps(reports,indent=2));print(json.dumps(report),flush=True)

