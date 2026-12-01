using UnityEngine;
using UnityEditor;
using System.Linq;
var window=GameObject.Find("Blender Window");var frame=window.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="WindowFrame");
var go=new GameObject("Temporary window preview camera");var cam=go.AddComponent<Camera>();cam.transform.position=new Vector3(.3f,1.85f,-.2f);cam.transform.LookAt(new Vector3(4.04f,1.6f,1.3f));cam.fieldOfView=60;cam.nearClipPlane=.03f;cam.farClipPlane=25;
var rt=new RenderTexture(1000,750,24);cam.targetTexture=rt;cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1000,750,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1000,750),0,0);tex.Apply();System.IO.File.WriteAllBytes("D:/DeadSignal/Work/window-preview.png",tex.EncodeToPNG());RenderTexture.active=prev;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);
Physics.SyncTransforms();var bed=GameObject.Find("Furniture/Blender Bed").GetComponent<BoxCollider>();var col=window.GetComponent<BoxCollider>();
return new {frameBounds=frame.bounds.ToString(),collider=col.bounds.ToString(),bedOverlap=bed.bounds.Intersects(col.bounds),separationAlongWall=col.bounds.min.z-bed.bounds.max.z,activeWindowColliders=window.transform.parent.GetComponentsInChildren<Collider>().Select(c=>c.name).ToArray()};
