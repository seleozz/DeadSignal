import bpy,json
from mathutils import Vector
bpy.ops.wm.open_mainfile(filepath='D:/DeadSignal/Work/wardrobe-source.blend')
root=bpy.data.objects['pCube77'];points=[root.matrix_world @ Vector(v) for v in root.bound_box]
lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)])
rows=[]
for o in bpy.context.scene.objects:
    if o.type!='MESH':continue
    points=[o.matrix_world @ Vector(v) for v in o.bound_box]
    a=Vector([min(v[i] for v in points) for i in range(3)]);b=Vector([max(v[i] for v in points) for i in range(3)])
    if any(a[i]<lo[i]-.2 or b[i]>hi[i]+.2 for i in range(3)):continue
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get());m=e.to_mesh();tri=sum(len(p.vertices)-2 for p in m.polygons);e.to_mesh_clear()
    rows.append(dict(name=o.name,parent=o.parent.name if o.parent else None,lo=list(a),hi=list(b),triangles=tri,materials=[s.material.name if s.material else None for s in o.material_slots]))
print('ROOT',list(lo),list(hi),list(hi-lo));print(json.dumps(rows,indent=2));open('D:/DeadSignal/Work/wardrobe-inspection.json','w').write(json.dumps(dict(lo=list(lo),hi=list(hi),objects=rows),indent=2))
