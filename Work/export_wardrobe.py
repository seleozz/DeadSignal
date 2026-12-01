import bpy,json,os
from mathutils import Vector
OUT='D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/BlenderWardrobe'
os.makedirs(OUT,exist_ok=True)
spec=json.load(open('D:/DeadSignal/Work/wardrobe-inspection.json'))
bpy.ops.wm.open_mainfile(filepath='D:/DeadSignal/Work/wardrobe-source.blend')
lo=Vector(spec['lo']);hi=Vector(spec['hi']);scale=2.15/(hi.z-lo.z);pivot=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
dg=bpy.context.evaluated_depsgraph_get();copies=[]
colors={'cupboard':(.16,.085,.044,1),'small_box':(.08,.095,.115,1),'old_fm':(.12,.115,.10,1),'small_generator':(.07,.075,.08,1),'air_purifier':(.25,.26,.27,1)}
materials={}
for row in spec['objects']:
    o=bpy.data.objects[row['name']];mesh=bpy.data.meshes.new_from_object(o.evaluated_get(dg),depsgraph=dg)
    for v in mesh.vertices:v.co=(o.matrix_world @ v.co-pivot)*scale
    c=bpy.data.objects.new(o.name+'_Export',mesh);bpy.context.collection.objects.link(c);copies.append(c)
    key=row['parent']
    if row['name']=='poster':key='Paper'
    elif row['name'].startswith('pCylinder'):key='Knobs'
    elif row['name'] in ['pCube95','pCube99']:key='DarkPanel'
    if key not in materials:
        mat=bpy.data.materials.new(key);mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=colors.get(key,(.32,.30,.25,1) if key=='Paper' else (.025,.028,.032,1));bs.inputs['Roughness'].default_value=.65
        if key=='cupboard':
            noise=mat.node_tree.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=4
            coords=mat.node_tree.nodes.new('ShaderNodeTexCoord');mapping=mat.node_tree.nodes.new('ShaderNodeVectorMath');mapping.operation='MULTIPLY';mapping.inputs[1].default_value=(3,3,80);mat.node_tree.links.new(coords.outputs['Generated'],mapping.inputs[0]);mat.node_tree.links.new(mapping.outputs[0],noise.inputs['Vector'])
            ramp=mat.node_tree.nodes.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].color=(.075,.035,.017,1);ramp.color_ramp.elements[1].color=(.21,.12,.064,1);mat.node_tree.links.new(noise.outputs['Fac'],ramp.inputs[0]);mat.node_tree.links.new(ramp.outputs['Color'],bs.inputs['Base Color'])
        materials[key]=mat
    mesh.materials.clear();mesh.materials.append(materials[key])
    for p in mesh.polygons:p.material_index=0
for o in list(bpy.data.objects):
    if o not in copies:bpy.data.objects.remove(o,do_unlink=True)
for o in copies:o.select_set(True)
bpy.context.view_layer.objects.active=copies[0];bpy.ops.object.join();base=bpy.context.object;base.name='Wardrobe'
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(island_margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
image=bpy.data.images.new('Wardrobe_BaseColor',width=1024,height=1024)
for mat in base.data.materials:
    n=mat.node_tree.nodes.new('ShaderNodeTexImage');n.image=image;mat.node_tree.nodes.active=n
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=1;scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True;scene.render.bake.margin=6
bpy.ops.object.bake(type='DIFFUSE');image.filepath_raw=OUT+'/Wardrobe_BaseColor.png';image.file_format='PNG';image.save()
mat=bpy.data.materials.new('Wardrobe_Atlas');mat.use_nodes=True;tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;mat.node_tree.links.new(tex.outputs['Color'],mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color']);base.data.materials.clear();base.data.materials.append(mat)
for p in base.data.polygons:p.material_index=0
while len(base.data.uv_layers)>1:base.data.uv_layers.remove(base.data.uv_layers[-1])
bpy.ops.export_scene.fbx(filepath=OUT+'/Wardrobe.fbx',use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
report=dict(sourceObjects=len(copies),triangles=sum(len(p.vertices)-2 for p in base.data.polygons),bodyDimensions=list((hi-lo)*scale),materials=1)
open('D:/DeadSignal/Work/wardrobe-export.json','w').write(json.dumps(report,indent=2));print(json.dumps(report),flush=True)
