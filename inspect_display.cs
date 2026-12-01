using UnityEngine;
using UnityEditor;
using System.Linq;
var c=GameObject.Find("Furniture/Streaming Desk/Computer").transform;
var root=c.Find("Monitor Right/Fnatic Monitor");
var disp=c.parent.Find("Powered Displays and PC Accent/Monitor Right Display");
return new {art=root.GetComponentsInChildren<MeshFilter>(true).Select(f=>new {name=f.name,vertices=f.sharedMesh.vertexCount,bounds=f.sharedMesh.bounds.ToString(),pos=f.transform.position.ToString(),rot=f.transform.rotation.eulerAngles.ToString(),scale=f.transform.lossyScale.ToString()}).ToArray(),display=disp.GetComponentsInChildren<MeshFilter>(true).Select(f=>new {name=f.name,enabled=f.GetComponent<Renderer>().enabled,bounds=f.sharedMesh.bounds.ToString(),pos=f.transform.position.ToString(),rot=f.transform.rotation.eulerAngles.ToString(),scale=f.transform.lossyScale.ToString()}).ToArray()};
