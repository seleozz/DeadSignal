using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var c=GameObject.Find("Furniture/Streaming Desk/Computer").transform;
var p=c.parent.Find("Powered Displays and PC Accent");
foreach(var n in new[]{"Center","Right"}) {
 var d=c.Find("Monitor "+n); var display=p.Find("Monitor "+n+" Display");
 var old=display.GetComponentsInChildren<Renderer>(true);
 var mat=old.FirstOrDefault(r=>r.name=="Screen")?.sharedMaterial ?? old.First().sharedMaterial;
 foreach(var r in old) r.enabled=false;
 var art=d.Find("Fnatic Monitor");
 var screen=art.GetComponentsInChildren<MeshRenderer>().First(r=>r.name==(n=="Center"?"Cube.003_1":"Cube.006_1"));
 var on=Object.Instantiate(screen.gameObject,screen.transform.parent,false); on.name="Fnatic Powered Screen";
 on.GetComponent<Renderer>().sharedMaterial=mat;
 on.transform.position+=d.TransformDirection(Vector3.back)*0.001f;
 on.transform.SetParent(display,true);
 Undo.RegisterCreatedObjectUndo(on,"Connect powered monitor");
}
Selection.activeGameObject=c.gameObject;
SceneView.lastActiveSceneView.LookAt(c.position+new Vector3(0,1.1f,0),Quaternion.Euler(12,0,0),2.2f);
EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
EditorSceneManager.SaveScene(c.gameObject.scene);
return "Two powered screens connected; scene saved";
