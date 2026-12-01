import bpy,json
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/Gaming_Room(online)_37540_autosave.blend')
rows=[]
for o in bpy.context.scene.objects:
    if o.type not in ['MESH','EMPTY']:continue
    b=[o.matrix_world @ Vector(v) for v in o.bound_box]
    lo=[min(v[i] for v in b) for i in range(3)];hi=[max(v[i] for v in b) for i in range(3)]
    rows.append(dict(name=o.name,parent=o.parent.name if o.parent else None,bounds=[lo,hi],materials=[s.material.name if s.material else None for s in o.material_slots],vertices=len(o.data.vertices) if o.type=='MESH' else 0))
open('D:/DeadSignal/Work/window-source.json','w').write(json.dumps(rows,indent=2))
