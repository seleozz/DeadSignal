using UnityEngine;
using UnityEditor;
using System.Linq;
var root=GameObject.Find("Furniture/Lounge Area");var lods=root.GetComponentsInChildren<LODGroup>();foreach(var l in lods)l.ForceLOD(0);
var go=new GameObject("Temporary lounge preview camera");var cam=go.AddComponent<Camera>();
cam.transform.position=new Vector3(-1.1f,1.9f,-.5f);cam.transform.LookAt(new Vector3(-2.8f,.35f,-1.9f));cam.fieldOfView=48;cam.nearClipPlane=.03f;cam.farClipPlane=25;
var rt=new RenderTexture(1200,850,24);cam.targetTexture=rt;cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;
var tex=new Texture2D(1200,850,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,850),0,0);tex.Apply();System.IO.File.WriteAllBytes("D:/DeadSignal/Work/coffee-table-preview.png",tex.EncodeToPNG());
RenderTexture.active=prev;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);foreach(var l in lods)l.ForceLOD(-1);
Physics.SyncTransforms();var cs=root.GetComponentsInChildren<BoxCollider>();var overlap=new System.Collections.Generic.List<string>();for(int i=0;i<cs.Length;i++)for(int j=i+1;j<cs.Length;j++)if(cs[i].bounds.Intersects(cs[j].bounds))overlap.Add(cs[i].name+" / "+cs[j].name);
return new {overlaps=overlap,renderers=root.GetComponentsInChildren<MeshRenderer>().Length,lods=lods.Select(l=>new {name=l.name,levels=l.lodCount}).ToArray()};



