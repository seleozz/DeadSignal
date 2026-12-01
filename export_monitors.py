import bpy,json
from mathutils import Vector
parts=[]
for rootname,label in [('Cube.003','Landscape'),('Cube.006','Portrait')]:
 root=bpy.data.objects[rootname]
 surfaces=[]
 for obj in [root]+list(root.children_recursive):
  if obj.type!='MESH': continue
  ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get()); mesh=ev.to_mesh(); mesh.calc_loop_triangles()
  for mi in set(p.material_index for p in mesh.polygons):
   pos=[];norm=[];uv=[];idx=[]
   for tri in mesh.loop_triangles:
    if tri.material_index!=mi: continue
    for li in reversed(tri.loops):
     loop=mesh.loops[li]; v=obj.matrix_world @ mesh.vertices[loop.vertex_index].co
     n=obj.matrix_world.to_3x3().inverted().transposed() @ loop.normal
     pos.extend([v.y,v.z,-v.x]);norm.extend([n.y,n.z,-n.x]); uv.extend(list(mesh.uv_layers.active.data[li].uv) if mesh.uv_layers.active else [0,0]);idx.append(len(idx))
   mat=obj.material_slots[mi].material if mi<len(obj.material_slots) else None
   color=list(mat.diffuse_color) if mat else [.035,.035,.035,1]
   surfaces.append(dict(name=obj.name+'_'+str(mi),color=color,positions=pos,normals=norm,uv=uv,indices=idx))
  ev.to_mesh_clear()
 parts.append(dict(name=label,surfaces=surfaces))
open('D:/DeadSignal/DeadSignal/Assets/DeadSignal/Art/FnaticMonitors/FnaticMonitors.deadmesh','w').write(json.dumps(dict(parts=parts)))
