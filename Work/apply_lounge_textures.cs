using UnityEngine;
using UnityEditor;
using System.Linq;
const string folder="Assets/DeadSignal/Art/Lounge/";
AssetDatabase.Refresh();
foreach(var name in new[]{"Sofa","CoffeeTable","TVCabinet"}){
 string path=folder+name;
 var ti=(TextureImporter)AssetImporter.GetAtPath(path+"_BaseColor.png");ti.sRGBTexture=true;ti.mipmapEnabled=true;ti.maxTextureSize=1024;ti.anisoLevel=4;ti.SaveAndReimport();
 var mat=AssetDatabase.LoadAssetAtPath<Material>(path+".mat");Undo.RecordObject(mat,"Restore lounge source textures");mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+"_BaseColor.png"));
 if(name!="Sofa"){
  var packed=(TextureImporter)AssetImporter.GetAtPath(path+"_MetallicSmoothness.png");packed.sRGBTexture=false;packed.mipmapEnabled=true;packed.maxTextureSize=1024;packed.SaveAndReimport();
  mat.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+"_MetallicSmoothness.png"));mat.SetFloat("_Smoothness",1);mat.SetFloat("_SmoothnessTextureChannel",0);mat.EnableKeyword("_METALLICSPECGLOSSMAP");
 }
 if(name=="TVCabinet"){
  var normal=(TextureImporter)AssetImporter.GetAtPath(path+"_Normal.png");normal.textureType=TextureImporterType.NormalMap;normal.sRGBTexture=false;normal.mipmapEnabled=true;normal.maxTextureSize=1024;normal.SaveAndReimport();
  mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path+"_Normal.png"));mat.SetFloat("_BumpScale",.35f);mat.EnableKeyword("_NORMALMAP");
 }
 EditorUtility.SetDirty(mat);
}
AssetDatabase.SaveAssets();
return new {updated=new[]{"Sofa book cover","Coffee table wood","TV cabinet wood, books and remote"},excluded=new[]{"Television","Phone"}};
