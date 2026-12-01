using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
if(EditorApplication.isPlaying)throw new System.Exception("Cannot save during play mode");
const string folder="Assets/DeadSignal/Art/WallShelves";
AssetDatabase.Refresh();var mi=(ModelImporter)AssetImporter.GetAtPath(folder+"/Shelves.fbx");mi.importAnimation=false;mi.importCameras=false;mi.importLights=false;mi.isReadable=false;mi.SaveAndReimport();
var ti=(TextureImporter)AssetImporter.GetAtPath(folder+"/Shelves_BaseColor.png");ti.mipmapEnabled=true;ti.sRGBTexture=true;ti.maxTextureSize=1024;ti.anisoLevel=4;ti.SaveAndReimport();
var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Shelves"};mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/Shelves_BaseColor.png"));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Smoothness",.18f);AssetDatabase.CreateAsset(mat,folder+"/Shelves.mat");
var furniture=GameObject.Find("Furniture").transform;if(furniture.Find("Blender Wall Shelves")!=null)throw new System.Exception("Already installed");
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Install Blender wall shelves");
var holder=new GameObject("Blender Wall Shelves");Undo.RegisterCreatedObjectUndo(holder,"Add shelves");holder.transform.SetParent(furniture,false);
var asset=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Shelves.fbx");var model=(GameObject)PrefabUtility.InstantiatePrefab(asset);model.transform.SetParent(holder.transform,false);
foreach(var l in model.GetComponentsInChildren<LODGroup>(true))Object.DestroyImmediate(l);
var rs=model.GetComponentsInChildren<MeshRenderer>().OrderBy(r=>r.name).ToArray();foreach(var r in rs)r.sharedMaterial=mat;
// Match the source corner: three staggered shelves on the two adjoining walls.
model.transform.localRotation=Quaternion.Euler(0,180,0);
var lod=holder.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.24f,new Renderer[]{rs[0]}),new LOD(.012f,new Renderer[]{rs[1]})});lod.RecalculateBounds();
var centers=new[]{new Vector3(.17956388f,2.06641388f,-.50213027f),new Vector3(.17956388f,1.21031046f,-.50213027f),new Vector3(.60659003f,1.63734198f,-.18379015f)};
var sizes=new[]{new Vector3(.35912782f,.10477531f,.99898446f),new Vector3(.35912782f,.10477531f,.99898446f),new Vector3(1.00199199f,.10477531f,.36758029f)};
for(int i=0;i<3;i++){var col=holder.AddComponent<BoxCollider>();col.center=centers[i];col.size=sizes[i];}
holder.transform.localPosition=new Vector3(-3.97f,0,3.47f);
PrefabUtility.SaveAsPrefabAsset(holder,folder+"/WallShelves.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(holder.scene);if(!EditorSceneManager.SaveScene(holder.scene))throw new System.Exception("Save failed");Selection.activeGameObject=holder;
return new {position=holder.transform.position.ToString(),bounds=rs[0].bounds.ToString(),lods=lod.lodCount,triangles=rs[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length/3,saved=true};
