import bpy,json
bpy.ops.wm.open_mainfile(filepath='C:/Users/ibreu/AppData/Local/Temp/Room+#1_37540_autosave.blend')
rows=[]
for m in bpy.data.materials:
    if not m.use_nodes:continue
    images=[dict(node=n.name,name=n.image.name if n.image else None,path=n.image.filepath if n.image else None,outputs=[dict(socket=s.name,to=l.to_node.name,input=l.to_socket.name) for s in n.outputs for l in s.links]) for n in m.node_tree.nodes if n.type=='TEX_IMAGE']
    if images:rows.append(dict(material=m.name,images=images))
print(json.dumps(rows,indent=2))
