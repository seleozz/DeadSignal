using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
var root=GameObject.Find("Furniture/Lounge Area");var t=root.transform;var sofa=t.Find("Sofa");
var anchor=sofa.position;float beforeWidth=sofa.GetComponent<BoxCollider>().bounds.size.z;
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Widen lounge by thirty percent");Undo.RecordObject(t,"Widen lounge");
// All furniture faces along world X; its horizontal width runs along world Z.
var scale=t.localScale;scale.z*=1.3f;t.localScale=scale;t.position+=anchor-sofa.position;
Physics.SyncTransforms();
foreach(var lod in root.GetComponentsInChildren<LODGroup>()){Undo.RecordObject(lod,"Update widened furniture LOD bounds");lod.RecalculateBounds();}
PrefabUtility.SaveAsPrefabAsset(root,"Assets/DeadSignal/Art/Lounge/LoungeArea.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.scene);
if(!EditorSceneManager.SaveScene(root.scene))throw new System.Exception("Save failed");Selection.activeGameObject=root;
return new {beforeWidth,afterWidth=sofa.GetComponent<BoxCollider>().bounds.size.z,scale=t.localScale.ToString(),saved=true};
