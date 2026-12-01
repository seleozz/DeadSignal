using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
const string folder="Assets/DeadSignal/Art/Lounge";
AssetDatabase.Refresh();
var furniture=GameObject.Find("Furniture").transform;
if(furniture.Find("Lounge Area")!=null)Object.DestroyImmediate(furniture.Find("Lounge Area").gameObject);
var root=new GameObject("Lounge Area");root.transform.SetParent(furniture,false);
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Install optimized lounge furniture");Undo.RegisterCreatedObjectUndo(root,"Install lounge");
var names=new[]{"Sofa","CoffeeTable","TVCabinet","Television","Soundbar"};
var positions=new[]{new Vector3(-1.83f,0,.95f),new Vector3(-2.81f,0,.95f),new Vector3(-3.70f,0,.95f),new Vector3(-3.88f,1.05f,.95f),new Vector3(-3.86f,.77f,.95f)};
var sizes=new System.Collections.Generic.List<object>();
for(int i=0;i<names.Length;i++){
 string name=names[i];string path=folder+"/"+name;
 var ti=(TextureImporter)AssetImporter.GetAtPath(path+"_BaseColor.png");ti.mipmapEnabled=true;ti.sRGBTexture=true;ti.maxTextureSize=1024;ti.anisoLevel=4;ti.SaveAndReimport();
 var mi=(ModelImporter)AssetImporter.GetAtPath(path+".fbx");mi.importAnimation=false;mi.importCameras=false;mi.importLights=false;mi.isReadable=false;mi.addCollider=false;mi.SaveAndReimport();
 var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path+".mat");}
 mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+"_BaseColor.png"));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Smoothness",name=="Sofa"?.32f:name=="Television"?.45f:.2f);
 var holder=new GameObject(name);holder.transform.SetParent(root.transform,false);
 var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path+".fbx");var model=(GameObject)PrefabUtility.InstantiatePrefab(asset);model.transform.SetParent(holder.transform,false);
 foreach(var old in model.GetComponentsInChildren<LODGroup>(true))Object.DestroyImmediate(old);
 var renderers=model.GetComponentsInChildren<MeshRenderer>(true).OrderBy(r=>r.name).ToArray();foreach(var r in renderers)r.sharedMaterial=mat;
 
 var near=renderers.FirstOrDefault(r=>r.name==name+"_LOD0") ?? renderers[0];var b=near.bounds;
 model.transform.localPosition+=new Vector3(-b.center.x,-b.min.y,-b.center.z);
 var lod=holder.AddComponent<LODGroup>();lod.SetLODs(renderers.Select((r,j)=>new LOD(j==0?.32f:j==1?.12f:.012f,new Renderer[]{r})).ToArray());lod.RecalculateBounds();
 var col=holder.AddComponent<BoxCollider>();col.center=holder.transform.InverseTransformPoint(near.bounds.center);col.size=near.bounds.size;
 // The sofa faces the TV on the west wall; the TV and cabinet face east.
 holder.transform.rotation=Quaternion.Euler(0,90,0);holder.transform.position=positions[i];
 PrefabUtility.SaveAsPrefabAsset(holder,path+".prefab");sizes.Add(new {name,center=near.bounds.center.ToString(),size=near.bounds.size.ToString(),triangles=near.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3});
}
PrefabUtility.SaveAsPrefabAsset(root,folder+"/LoungeArea.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.scene);if(!EditorSceneManager.SaveScene(root.scene))throw new System.Exception("Scene save failed");Selection.activeGameObject=root;
return sizes;


