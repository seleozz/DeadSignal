using UnityEngine;
using UnityEditor;
using System.Linq;
var toggles=Object.FindObjectsByType<DeadSignal.ToggleObjectInteractable>(FindObjectsInactive.Include,FindObjectsSortMode.None);
return toggles.Select(t=>new {name=t.name,target=new SerializedObject(t).FindProperty("target").objectReferenceValue?.name,path=AnimationUtility.CalculateTransformPath(t.transform,null)}).ToArray();
