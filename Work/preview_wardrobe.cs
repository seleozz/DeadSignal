using UnityEngine;
using UnityEditor;
using System.Linq;
var cabinet=GameObject.Find("Furniture/Blender Wardrobe");
var go=new GameObject("Temporary wardrobe preview camera");var cam=go.AddComponent<Camera>();cam.transform.position=new Vector3(.3f,1.7f,.5f);cam.transform.LookAt(new Vector3(3.23f,1.12f,3.13f));cam.fieldOfView=47;cam.nearClipPlane=.03f;cam.farClipPlane=25;
var rt=new RenderTexture(900,900,24);cam.targetTexture=rt;cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(900,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,900,900),0,0);tex.Apply();System.IO.File.WriteAllBytes("D:/DeadSignal/Work/wardrobe-preview.png",tex.EncodeToPNG());RenderTexture.active=prev;cam.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);
Physics.SyncTransforms();var col=cabinet.GetComponent<BoxCollider>();var overlap=GameObject.Find("Furniture").GetComponentsInChildren<Collider>().Where(c=>!c.transform.IsChildOf(cabinet.transform) && col.bounds.Intersects(c.bounds)).Select(c=>c.name).ToArray();
return new {overlaps=overlap,collider=col.bounds.ToString(),oldActive=cabinet.transform.parent.Find("Wardrobe").gameObject.activeSelf};
