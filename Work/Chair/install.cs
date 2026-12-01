using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
const string folder="Assets/DeadSignal/Art/GamingChair";
var source=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/GamingChair.fbx");
var furniture=GameObject.Find("Furniture").transform;
if(furniture.Find("Optimized Gaming Chair")!=null)throw new System.Exception("Already installed");
var holder=new GameObject("Optimized Gaming Chair");
Undo.RegisterCreatedObjectUndo(holder,"Install optimized gaming chair");
var model=(GameObject)PrefabUtility.InstantiatePrefab(source);
model.transform.SetParent(holder.transform,false);
var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
var bounds=renderers.Single(r=>r.name=="GamingChair_LOD0").bounds;
float scale=1.25f/bounds.size.y;
model.transform.localScale*=scale;
model.transform.localPosition=new Vector3(-bounds.center.x*scale,-bounds.min.y*scale,-bounds.center.z*scale);
var materials=new System.Collections.Generic.Dictionary<string,Material>();
foreach(var r in renderers){
 var mats=r.sharedMaterials;
 for(int i=0;i<mats.Length;i++){
  var key=mats[i].name;
  if(!materials.TryGetValue(key,out var mat)){
   mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=key};
   Color color=key=="outline"?new Color(.237f,.753f,1):key=="metal"?new Color(.65f,.65f,.65f):key=="black skin"?new Color(.065f,.065f,.07f):key=="Material.001"?new Color(.20f,.20f,.22f):new Color(.035f,.035f,.04f);
   mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",key=="metal"?.65f:key=="black skin"?.18f:.3f);mat.SetFloat("_Metallic",key=="metal"?.85f:0);
   AssetDatabase.CreateAsset(mat,folder+"/"+key.Replace(" ","_")+".mat");materials.Add(key,mat);
  }
  mats[i]=mat;
 }
 r.sharedMaterials=mats;
}
var lod=holder.AddComponent<LODGroup>();
lod.SetLODs(new[]{new LOD(.35f,new Renderer[]{renderers.Single(r=>r.name=="GamingChair_LOD0")}),new LOD(.13f,new Renderer[]{renderers.Single(r=>r.name=="GamingChair_LOD1")}),new LOD(.025f,new Renderer[]{renderers.Single(r=>r.name=="GamingChair_LOD2")})});
lod.fadeMode=LODFadeMode.None;lod.RecalculateBounds();
var seat=holder.AddComponent<BoxCollider>();seat.center=new Vector3(0,.47f,0);seat.size=new Vector3(.53f,.12f,.52f);
var back=holder.AddComponent<BoxCollider>();back.center=new Vector3(0,.87f,-.21f);back.size=new Vector3(.46f,.72f,.13f);
PrefabUtility.SaveAsPrefabAsset(holder,folder+"/GamingChair.prefab");
var old=furniture.Find("Gaming Chair Model");
if(old!=null){Undo.RecordObject(old.gameObject,"Replace old chair");old.gameObject.SetActive(false);}
var placeholder=furniture.Find("Gaming Chair");
holder.transform.SetParent(furniture,false);
holder.transform.position=placeholder.position;
holder.transform.rotation=placeholder.rotation;
EditorSceneManager.MarkSceneDirty(holder.scene);
EditorSceneManager.SaveScene(holder.scene);
AssetDatabase.SaveAssets();
Selection.activeGameObject=holder;
SceneView.lastActiveSceneView.LookAt(holder.transform.position+Vector3.up*.7f,Quaternion.Euler(12,160,0),1.6f);
return new {height=1.25f,originalBounds=bounds.ToString(),lods=lod.lodCount,prefab=folder+"/GamingChair.prefab",saved=true};
