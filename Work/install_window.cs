using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System.Linq;
if(EditorApplication.isPlaying)throw new System.Exception("Exit play mode before installing window");
const string folder="Assets/DeadSignal/Art/BlenderWindow";
AssetDatabase.Refresh();
var source=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Window.fbx");if(source==null)throw new System.Exception("Window FBX missing");
var parent=GameObject.Find("East Wall and Window").transform;
if(parent.Find("Blender Window")!=null)throw new System.Exception("Window already installed");
var mi=(ModelImporter)AssetImporter.GetAtPath(folder+"/Window.fbx");mi.importAnimation=false;mi.importLights=false;mi.importCameras=false;mi.isReadable=false;mi.SaveAndReimport();
source=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Window.fbx");
var frame=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="WindowFrame"};frame.SetColor("_BaseColor",new Color(.075f,.075f,.078f));frame.SetFloat("_Metallic",.65f);frame.SetFloat("_Smoothness",.42f);AssetDatabase.CreateAsset(frame,folder+"/Frame.mat");
var glass=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="WindowGlass"};glass.SetColor("_BaseColor",new Color(.18f,.25f,.34f,.23f));glass.SetFloat("_Surface",1);glass.SetFloat("_Blend",0);glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);glass.SetFloat("_ZWrite",0);glass.SetFloat("_Smoothness",.92f);glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");glass.SetOverrideTag("RenderType","Transparent");glass.renderQueue=3000;AssetDatabase.CreateAsset(glass,folder+"/Glass.mat");
Undo.IncrementCurrentGroup();Undo.SetCurrentGroupName("Replace and move window away from bed");
foreach(Transform child in parent){if(child.name.StartsWith("Wall "))continue;Undo.RecordObject(child.gameObject,"Replace old window");child.gameObject.SetActive(false);}
const float center=1.55f,width=1.778f,bottom=1.15f,height=1.0668f;
var south=parent.Find("Wall South of Window");var north=parent.Find("Wall North of Window");var below=parent.Find("Wall Below Window");var above=parent.Find("Wall Above Window");
Undo.RecordObjects(new Object[]{south,north,below,above},"Fit wall to new window");
float left=center-width/2,right=center+width/2;
south.position=new Vector3(4.09f,1.4f,(-3.5f+left)/2);south.localScale=new Vector3(.18f,2.8f,left+3.5f);
north.position=new Vector3(4.09f,1.4f,(3.5f+right)/2);north.localScale=new Vector3(.18f,2.8f,3.5f-right);
below.position=new Vector3(4.09f,bottom/2,center);below.localScale=new Vector3(.18f,bottom,width);
above.position=new Vector3(4.09f,(bottom+height+2.8f)/2,center);above.localScale=new Vector3(.18f,2.8f-bottom-height,width);
var holder=new GameObject("Blender Window");Undo.RegisterCreatedObjectUndo(holder,"Add Blender window");holder.transform.SetParent(parent,false);
var model=(GameObject)PrefabUtility.InstantiatePrefab(source);model.transform.SetParent(holder.transform,false);
foreach(var r in model.GetComponentsInChildren<MeshRenderer>())r.sharedMaterial=r.name.Contains("Glass")?glass:frame;
holder.transform.rotation=Quaternion.Euler(0,90,0);holder.transform.position=new Vector3(4.04f,bottom,center);
var col=holder.AddComponent<BoxCollider>();col.center=new Vector3(0,height/2,0);col.size=new Vector3(width,height,.0978f);
// Dark exterior behind the transparent panes, without an extra collision surface.
var exterior=GameObject.CreatePrimitive(PrimitiveType.Cube);exterior.name="Night Exterior";Object.DestroyImmediate(exterior.GetComponent<BoxCollider>());exterior.transform.SetParent(holder.transform,false);exterior.transform.localPosition=new Vector3(0,height/2,.15f);exterior.transform.localScale=new Vector3(width,height,.01f);exterior.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/DeadSignal/Art/Materials/Blockout/EveningSky.mat");exterior.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
var light=GameObject.Find("Cool Window Fill");if(light!=null){Undo.RecordObject(light.transform,"Move window fill light");var p=light.transform.position;p.z=center+.05f;light.transform.position=p;}
PrefabUtility.SaveAsPrefabAsset(holder,folder+"/Window.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(parent.gameObject.scene);if(!EditorSceneManager.SaveScene(parent.gameObject.scene))throw new System.Exception("Save failed");Selection.activeGameObject=holder;
return new {width,height,center,bottom,saved=true};
