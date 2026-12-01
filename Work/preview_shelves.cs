using UnityEngine;
using UnityEditor;
using System.Linq;
var shelves=GameObject.Find("Furniture/Blender Wall Shelves");var lod=shelves.GetComponent<LODGroup>();lod.ForceLOD(0);
var go=new GameObject("Temporary shelves preview camera");var cam=go.AddComponent<Camera>();cam.transform.position=new Vector3(-.25f,1.8f,.3f);cam.transform.LookAt(new Vector3(-2.65f,1.5f,3.1f));cam.fieldOfView=65;cam.nearClipPlane=.03f;cam.farClipPlane=25;
var rt=new RenderTexture(1100,800,24);cam.targetTexture=rt;cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1100,800,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1100,800),0,0);tex.Apply();System.IO.File.WriteAllBytes("D:/DeadSignal/Work/shelves-preview.png",tex.EncodeToPNG());RenderTexture.active=prev;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);lod.ForceLOD(-1);
Physics.SyncTransforms();var others=GameObject.Find("Furniture/Streaming Desk").GetComponentsInChildren<Collider>();var overlap=shelves.GetComponents<BoxCollider>().SelectMany(c=>others.Where(o=>c.bounds.Intersects(o.bounds))).Select(c=>c.name).ToArray();
return new {deskOverlaps=overlap,boards=shelves.GetComponents<BoxCollider>().Select(c=>c.bounds.ToString()).ToArray(),renderBounds=lod.GetLODs()[0].renderers[0].bounds.ToString()};
