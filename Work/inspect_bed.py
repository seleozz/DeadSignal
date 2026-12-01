import bpy, json
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/gamingroom_37540_autosave.blend')
root=bpy.data.objects['Bed 01']
result=[]
for o in [root]+list(root.children_recursive):
    if o.type!='MESH': continue
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=e.to_mesh()
    result.append(dict(name=o.name,triangles=sum(len(p.vertices)-2 for p in m.polygons),materials=[s.material.name if s.material else None for s in o.material_slots],modifiers=[(x.name,x.type) for x in o.modifiers]))
    e.to_mesh_clear()
open('D:/DeadSignal/Work/bed-inspection.json','w').write(json.dumps(result,indent=2))




