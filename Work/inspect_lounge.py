import bpy,json
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/Room+#1_37540_autosave.blend')
rows=[]
for o in bpy.context.scene.objects:
    r=dict(name=o.name,type=o.type,parent=o.parent.name if o.parent else None,location=list(o.matrix_world.translation),dimensions=list(o.dimensions))
    if o.type=='MESH':
        e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();r['triangles']=sum(len(p.vertices)-2 for p in m.polygons);e.to_mesh_clear()
        r['materials']=[s.material.name if s.material else None for s in o.material_slots]
    rows.append(r)
open('D:/DeadSignal/Work/lounge-source.json','w').write(json.dumps(rows,indent=2))
print(json.dumps(rows))
