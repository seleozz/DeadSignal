using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
if(EditorApplication.isPlaying)throw new System.Exception("Cannot save during play mode");
var desk=GameObject.Find("Furniture/Streaming Desk").transform;
var chair=GameObject.Find("Furniture/Optimized Gaming Chair").transform;
var light=GameObject.Find("Magenta Desk Accent");
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Move computer desk left");
Undo.RecordObjects(new Object[]{desk,chair},"Move workstation");desk.position+=Vector3.left*.5f;
// Keep the chair aligned with the moved desk.
chair.position+=Vector3.left*.5f;
if(light!=null){Undo.RecordObject(light.transform,"Move desk lighting");light.transform.position+=Vector3.left*.5f;}
Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(desk.gameObject.scene);
if(!EditorSceneManager.SaveScene(desk.gameObject.scene))throw new System.Exception("Save failed");Selection.activeGameObject=desk.gameObject;
return new {desk=desk.position.ToString(),chair=chair.position.ToString(),saved=true};

