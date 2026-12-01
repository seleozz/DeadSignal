using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
AssetDatabase.Refresh();
var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeadSignal/Art/FnaticMonitors/FnaticMonitors.deadmesh");
if(asset==null) throw new System.Exception("Monitor export missing");
var computer=GameObject.Find("Furniture/Streaming Desk/Computer").transform;
var powered=computer.parent.Find("Powered Displays and PC Accent");
Undo.IncrementCurrentGroup();
Undo.SetCurrentGroupName("Install Blender monitors");
foreach(var pair in new[]{("Center","Landscape"),("Right","Portrait")}) {
 var dest=computer.Find("Monitor "+pair.Item1);
 if(dest.Find("Fnatic Monitor")!=null) continue;
 var old=dest.GetComponentsInChildren<Renderer>(true);
 var source=asset.transform.Find(pair.Item2);
 var group=new GameObject("Fnatic Monitor").transform; group.SetParent(dest,false);
 Undo.RegisterCreatedObjectUndo(group.gameObject,"Add monitor");
 var copy=Object.Instantiate(source.gameObject,group,false); copy.name=pair.Item2;
 var fs=copy.GetComponentsInChildren<MeshFilter>();
 Bounds b=fs[0].sharedMesh.bounds; foreach(var f in fs.Skip(1))b.Encapsulate(f.sharedMesh.bounds);
 // Uniform scaling preserves the original housing and stand proportions.
 float scale=0.55f/b.size.y; group.localScale=Vector3.one*scale;
 group.localPosition=new Vector3(-b.center.x*scale,-b.min.y*scale,-b.center.z*scale);
 foreach(var r in old){Undo.RecordObject(r,"Hide old monitor");r.enabled=false;}
 // Keep the existing powered display hierarchy and computer interaction.
 var display=powered.Find("Monitor "+pair.Item1+" Display");
 if(display!=null){
  Undo.RecordObject(display,"Align powered display");
  var offset=dest.position-display.position;
  display.position=dest.position;
 }
}
var left=computer.Find("Monitor Left");
Undo.RecordObject(left.gameObject,"Use two monitors"); left.gameObject.SetActive(false);
var ld=powered.Find("Monitor Left Display"); if(ld!=null){Undo.RecordObject(ld.gameObject,"Use two displays");ld.gameObject.SetActive(false);}
EditorSceneManager.MarkSceneDirty(computer.gameObject.scene);
EditorSceneManager.SaveScene(computer.gameObject.scene);
Selection.activeGameObject=computer.gameObject;
return "Installed Landscape and Portrait from Blender";
