import bpy,json,os
from mathutils import Vector
from array import array
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/Lounge'
TEX='D:/DeadSignal/Work/LoungeTextures/TEXTURES'
SOURCE='C:/Users/ibreu/AppData/Local/Temp/Room+#1_37540_autosave.blend'
jobs=[('Sofa',['Sofa','Book9']),('CoffeeTable',['Tea Table','Coffee','Phone','PS4 Controller','PS4 Controller.001']),('TVCabinet',['Tv Cabinet','Dvd Player','PS4 Top','Remote']+['Book' if i==1 else 'Book'+str(i) for i in range(1,9)])]
jobs=[j for j in jobs if j[0]=='CoffeeTable']
report=[]
for label,roots in jobs:
    bpy.ops.wm.open_mainfile(filepath=SOURCE)
    affected=set();restored=[]
    for mat in bpy.data.materials:
        if not mat.use_nodes:continue
        if mat.name != 'Tea Table ':continue
        for node in mat.node_tree.nodes:
            if node.type!='TEX_IMAGE' or not node.image:continue
            old=node.image.filepath.replace('\\','/')
            if '/TEXTURES/' not in old:continue
            rel=old.split('/TEXTURES/',1)[1]
            if rel.startswith(('Phone/','TV Display/')):continue
            if mat.name=='Tea Table ' and rel=='Tea Table/Wood.jpg':rel='Tea Table/afrormosia-1_d.jpg'
            path=TEX+'/'+rel
            if os.path.isfile(path):
                node.image=bpy.data.images.load(path,check_existing=True)
                if 'Normal' in rel or 'Roughness' in rel:node.image.colorspace_settings.name='Non-Color'
                affected.add(mat.name);restored.append(rel)
        if mat.name=='Cabinet':
            bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
            rough=next(n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'Roughness' in n.image.filepath)
            mat.node_tree.links.new(rough.outputs['Color'],bs.inputs['Roughness'])
    originals=set()
    for name in roots:
        root=bpy.data.objects[name];originals.update([root]+list(root.children_recursive))
    dg=bpy.context.evaluated_depsgraph_get();sources=[];points=[]
    for o in originals:
        if o.type!='MESH':continue
        world=[o.matrix_world @ Vector(v) for v in o.bound_box]
        if max(max(v[i] for v in world)-min(v[i] for v in world) for i in range(3))*.38<.015:continue
        if label=='Sofa' and o.name=='Plane.007':continue
        mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
        for v in mesh.vertices:v.co=o.matrix_world @ v.co;points.append(v.co.copy())
        c=bpy.data.objects.new(o.name+'_Source',mesh);bpy.context.collection.objects.link(c);sources.append(c)
    lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)])
    pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for o in sources:
        for v in o.data.vertices:v.co=(v.co-pivot)*.38
    for o in list(bpy.data.objects):
        if o not in sources:bpy.data.objects.remove(o,do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=OUT+'/'+label+'.fbx')
    targets=[o for o in bpy.context.scene.objects if o not in sources and o.type=='MESH']
    target=next(o for o in targets if o.name.startswith(label+'_LOD0'))
    for o in list(bpy.data.objects):
        if o not in sources and o!=target:bpy.data.objects.remove(o,do_unlink=True)
    oldimage=bpy.data.images.load(OUT+'/'+label+'_BaseColor.png',check_existing=False)
    oldpixels=array('f',oldimage.pixels[:]);size=oldimage.size[0]
    tm=bpy.data.materials.new('BakeTarget');tm.use_nodes=True;target.data.materials.clear();target.data.materials.append(tm)
    for p in target.data.polygons:p.material_index=0
    node=tm.node_tree.nodes.new('ShaderNodeTexImage');tm.node_tree.nodes.active=node
    def image(name,noncolor=False):
        im=bpy.data.images.new(label+'_'+name,width=size,height=size,alpha=True)
        if noncolor:im.colorspace_settings.name='Non-Color'
        node.image=im
        return im
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1
    scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.04;scene.render.bake.max_ray_distance=.08;scene.render.bake.margin=4
    scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True
    bpy.ops.object.select_all(action='DESELECT')
    for o in sources+[target]:o.select_set(True)
    bpy.context.view_layer.objects.active=target
    color=image('RestoredColor');bpy.ops.object.bake(type='DIFFUSE')
    normal=None
    if label=='TVCabinet':
        normal=image('Normal',True);bpy.ops.object.bake(type='NORMAL')
    # Bake a source-material mask. Pixels of the phone and every unrelated surface
    # are copied from the old atlas, rather than rebaked or recolored.
    mats=set(m for o in sources for m in o.data.materials if m)
    outputs={}
    rough=image('Roughness',True)
    for m in mats:
        out=next(n for n in m.node_tree.nodes if n.type=='OUTPUT_MATERIAL');outputs[m]=out.inputs['Surface'].links[0].from_socket if out.inputs['Surface'].is_linked else None
        bs=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        emit=m.node_tree.nodes.new('ShaderNodeEmission')
        if bs and bs.inputs['Roughness'].is_linked:m.node_tree.links.new(bs.inputs['Roughness'].links[0].from_socket,emit.inputs['Color'])
        else:emit.inputs['Color'].default_value=(bs.inputs['Roughness'].default_value if bs else .8,)*3+(1,)
        m.node_tree.links.new(emit.outputs[0],out.inputs['Surface'])
    bpy.ops.object.bake(type='EMIT')
    mask=image('MaterialMask',True)
    for m in mats:
        out=next(n for n in m.node_tree.nodes if n.type=='OUTPUT_MATERIAL');emit=m.node_tree.nodes.new('ShaderNodeEmission');emit.inputs['Color'].default_value=(1,1,1,1) if m.name in affected else (0,0,0,1);m.node_tree.links.new(emit.outputs[0],out.inputs['Surface'])
    bpy.ops.object.bake(type='EMIT')
    cp=array('f',color.pixels[:]);mp=array('f',mask.pixels[:]);rp=array('f',rough.pixels[:]);np=array('f',normal.pixels[:]) if normal else None
    result=array('f',oldpixels);packed=array('f',[0])*len(result);norm=array('f',[0])*len(result) if normal else None
    changed=0
    for p in range(0,len(result),4):
        w=max(0,min(1,mp[p]))
        if w>.01:changed+=1
        for c in range(3):result[p+c]=oldpixels[p+c]*(1-w)+cp[p+c]*w
        result[p+3]=oldpixels[p+3]
        packed[p+3]=.2*(1-w)+(1-max(0,min(1,rp[p])))*w
        if normal:
            for c in range(3):norm[p+c]=(.5 if c<2 else 1)*(1-w)+np[p+c]*w
            norm[p+3]=1
    def save(name,pixels,noncolor=False):
        im=bpy.data.images.new(label+'_'+name+'_Final',width=size,height=size,alpha=True)
        if noncolor:im.colorspace_settings.name='Non-Color'
        im.pixels[:]=pixels;im.filepath_raw=OUT+'/'+label+'_'+name+'.png';im.file_format='PNG';im.save()
    save('BaseColor',result);save('MetallicSmoothness',packed,True)
    if normal:save('Normal',norm,True)
    row=dict(part=label,changedPixels=changed,totalPixels=size*size,textureFiles=sorted(set(restored)),preservedExcludedSurfaces=True)
    report.append(row);open('D:/DeadSignal/Work/coffee-table-warm-wood.json','w').write(json.dumps(report,indent=2));print(json.dumps(row),flush=True)

