using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
var bed=GameObject.Find("Furniture/Blender Bed");
var renderer=bed.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Bed_LOD0");
var collider=bed.GetComponent<BoxCollider>();var visual=renderer.bounds;var before=collider.bounds;
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Align bed collision with visible model");Undo.RecordObject(collider,"Fix misplaced bed collider");
// Compute the mesh bounds in the collider's coordinate space, including model offsets.
var filter=renderer.GetComponent<MeshFilter>();var meshBounds=filter.sharedMesh.bounds;Bounds local=new Bounds();bool first=true;
for(int i=0;i<8;i++){
 var v=meshBounds.center+Vector3.Scale(meshBounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
 var p=bed.transform.InverseTransformPoint(filter.transform.TransformPoint(v));if(first){local=new Bounds(p,Vector3.zero);first=false;}else local.Encapsulate(p);
}
collider.center=local.center;collider.size=local.size;
var lod=bed.GetComponent<LODGroup>();Undo.RecordObject(lod,"Update bed LOD bounds");lod.RecalculateBounds();Physics.SyncTransforms();
EditorSceneManager.MarkSceneDirty(bed.scene);PrefabUtility.SaveAsPrefabAsset(bed,"Assets/DeadSignal/Art/BlenderBed/Bed.prefab");AssetDatabase.SaveAssets();
if(!EditorSceneManager.SaveScene(bed.scene))throw new System.Exception("Save failed");
return new {before=before.ToString(),visual=visual.ToString(),after=collider.bounds.ToString(),saved=true};
