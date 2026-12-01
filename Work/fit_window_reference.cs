using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
if(EditorApplication.isPlaying)throw new System.Exception("Cannot save during play mode");
var window=GameObject.Find("Blender Window");var parent=window.transform.parent;
const float center=.5f,width=1.778f,bottom=1.08f,height=1.2f;
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Fit window to reference rectangle");Undo.RecordObject(window.transform,"Move and resize window");
window.transform.position=new Vector3(4.04f,bottom,center);var scale=window.transform.localScale;scale.y=height/1.0668f;window.transform.localScale=scale;
var south=parent.Find("Wall South of Window");var north=parent.Find("Wall North of Window");var below=parent.Find("Wall Below Window");var above=parent.Find("Wall Above Window");
Undo.RecordObjects(new Object[]{south,north,below,above},"Fit wall opening");float left=center-width/2,right=center+width/2;
south.position=new Vector3(4.09f,1.4f,(-3.5f+left)/2);south.localScale=new Vector3(.18f,2.8f,left+3.5f);
north.position=new Vector3(4.09f,1.4f,(3.5f+right)/2);north.localScale=new Vector3(.18f,2.8f,3.5f-right);
below.position=new Vector3(4.09f,bottom/2,center);below.localScale=new Vector3(.18f,bottom,width);
above.position=new Vector3(4.09f,(bottom+height+2.8f)/2,center);above.localScale=new Vector3(.18f,2.8f-bottom-height,width);
var light=GameObject.Find("Cool Window Fill");if(light!=null){Undo.RecordObject(light.transform,"Move window light");var p=light.transform.position;p.z=center+.05f;light.transform.position=p;}
Physics.SyncTransforms();PrefabUtility.SaveAsPrefabAsset(window,"Assets/DeadSignal/Art/BlenderWindow/Window.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(window.scene);if(!EditorSceneManager.SaveScene(window.scene))throw new System.Exception("Save failed");Selection.activeGameObject=window;
return new {position=window.transform.position.ToString(),width,height,saved=true};
