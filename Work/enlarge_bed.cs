using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var bed=GameObject.Find("Furniture/Blender Bed");
if(bed==null)throw new System.Exception("Bed missing");
Physics.SyncTransforms();var collider=bed.GetComponent<BoxCollider>();var before=collider.bounds.size;float floor=collider.bounds.min.y;
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Enlarge bed by twenty percent");Undo.RecordObject(bed.transform,"Enlarge bed");
bed.transform.localScale*=1.2f;Physics.SyncTransforms();
var b=collider.bounds;var offset=new Vector3(Mathf.Max(0,-3.96f-b.min.x),floor-b.min.y,Mathf.Max(0,-3.46f-b.min.z));bed.transform.position+=offset;Physics.SyncTransforms();
bed.GetComponent<LODGroup>().RecalculateBounds();
var overlaps=new System.Collections.Generic.List<string>();
var lounge=GameObject.Find("Furniture/Lounge Area");

if(overlaps.Count>0){Undo.RevertAllDownToGroup(Undo.GetCurrentGroup());throw new System.Exception("Bed overlaps: "+string.Join(", ",overlaps));}
PrefabUtility.SaveAsPrefabAsset(bed,"Assets/DeadSignal/Art/BlenderBed/Bed.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(bed.scene);
if(!EditorSceneManager.SaveScene(bed.scene))throw new System.Exception("Save failed");Selection.activeGameObject=bed;
return new {before=before.ToString(),after=collider.bounds.size.ToString(),position=bed.transform.position.ToString(),overlaps=overlaps,saved=true};

