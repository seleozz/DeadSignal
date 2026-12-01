using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Exit play mode before saving power wiring");
var computer=GameObject.Find("Furniture/Streaming Desk/Computer");
var toggle=computer.GetComponent<DeadSignal.ToggleObjectInteractable>();
var right=computer.transform.Find("Monitor Right/Fnatic Monitor").GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Monitor Right Display").gameObject;
var serialized=new SerializedObject(toggle);
var links=serialized.FindProperty("additionalTargets");
if(links==null)throw new System.Exception("Waiting for script compilation");
Undo.RecordObject(toggle,"Connect right monitor power");
links.arraySize=1;links.GetArrayElementAtIndex(0).objectReferenceValue=right;serialized.ApplyModifiedProperties();
var target=(GameObject)serialized.FindProperty("target").objectReferenceValue;
var center=target.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Fnatic Powered Screen").gameObject;
bool initial=target.activeSelf;
bool offPassed=false,onPassed=false;
try {
 target.SetActive(true);right.SetActive(true);
 toggle.Interact();
 offPassed=!target.activeSelf&&!right.activeSelf&&!center.activeInHierarchy;
 toggle.Interact();
 onPassed=target.activeSelf&&right.activeSelf&&center.activeInHierarchy;
 if(!offPassed||!onPassed)throw new System.Exception("Monitor power test failed");
} finally {target.SetActive(initial);right.SetActive(initial);}
EditorSceneManager.MarkSceneDirty(computer.scene);
if(!EditorSceneManager.SaveScene(computer.scene))throw new System.Exception("Save failed");
return new {bothScreensTurnOff=offPassed,bothScreensTurnOn=onPassed,saved=true};
