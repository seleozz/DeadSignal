using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var wall=GameObject.Find("South Wall and Doorway").transform;
var west=wall.Find("Wall West of Doorway");var east=wall.Find("Wall East of Doorway");
const float shift=-1f;
if(west.localScale.x+shift<=0)throw new System.Exception("Not enough wall for shift");
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Move doorway one metre left");
Undo.RecordObjects(new Object[]{west,east},"Resize wall around doorway");
west.localPosition+=new Vector3(shift/2,0,0);west.localScale+=new Vector3(shift,0,0);
east.localPosition+=new Vector3(shift/2,0,0);east.localScale-=new Vector3(shift,0,0);
foreach(Transform child in wall){
 if(!child.name.StartsWith("Door "))continue;
 Undo.RecordObject(child,"Move door frame");child.position+=Vector3.right*shift;
}
var landing=GameObject.Find("Exit Landing").transform;
var light=GameObject.Find("Landing Light").transform;
Undo.RecordObjects(new Object[]{landing,light},"Align exit landing");landing.position+=Vector3.right*shift;light.position+=Vector3.right*shift;
Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(wall.gameObject.scene);
if(!EditorSceneManager.SaveScene(wall.gameObject.scene))throw new System.Exception("Scene save failed");Selection.activeGameObject=wall.gameObject;
return new {doorCenter=wall.Find("Door Header").position.ToString(),landingCenter=landing.Find("Landing Floor").position.ToString(),openingWidth=east.position.x-east.localScale.x/2-(west.position.x+west.localScale.x/2),saved=true};
