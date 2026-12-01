using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DeadSignal.Editor
{
    [ScriptedImporter(2, "deadmesh")]
    public sealed class GamingSetupModelImporter : ScriptedImporter
    {
        [Serializable] private sealed class ModelData { public Part[] parts; }
        [Serializable] private sealed class Part { public string name; public Surface[] surfaces; }
        [Serializable] private sealed class Surface
        {
            public string name, texture;
            public float[] color, positions, normals, uv;
            public int[] indices;
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            var data = JsonUtility.FromJson<ModelData>(File.ReadAllText(context.assetPath));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (data?.parts == null || lit == null || unlit == null)
                throw new InvalidDataException("Gaming Setup requires its model data and the URP Lit and Unlit shaders.");

            var root = new GameObject("Gaming Setup");
            // The archive uses Blender units. One source desktop width becomes 2.4 metres.
            root.transform.localScale = Vector3.one * (2.4f / 7f);
            foreach (Part part in data.parts)
            {
                var partObject = new GameObject(part.name);
                partObject.transform.SetParent(root.transform, false);
                foreach (Surface surface in part.surfaces)
                {
                    bool screen = surface.name == "screen";
                    var surfaceObject = new GameObject(screen ? "Screen" : surface.name, typeof(MeshFilter), typeof(MeshRenderer));
                    surfaceObject.transform.SetParent(partObject.transform, false);
                    var mesh = BuildMesh(surface, screen);
                    var material = new Material(screen ? unlit : lit) { name = part.name + " " + surfaceObject.name };
                    material.SetColor("_BaseColor", new Color(surface.color[0], surface.color[1], surface.color[2]));
                    if (!screen) material.SetFloat("_Smoothness", 0.30f);
                    if (!string.IsNullOrEmpty(surface.texture))
                    {
                        string directory = Path.GetDirectoryName(context.assetPath)?.Replace('\\', '/');
                        string texturePath = $"{directory}/Textures/{surface.texture}";
                        context.DependsOnArtifact(texturePath);
                        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                        if (texture != null) material.SetTexture("_BaseMap", texture);
                    }
                    string key = part.name + "/" + surface.name;
                    context.AddObjectToAsset(key + "/Mesh", mesh);
                    context.AddObjectToAsset(key + "/Material", material);
                    surfaceObject.GetComponent<MeshFilter>().sharedMesh = mesh;
                    surfaceObject.GetComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
            context.AddObjectToAsset("Model", root);
            context.SetMainObject(root);
        }

        private static Mesh BuildMesh(Surface surface, bool reverseFacing)
        {
            int count = surface.positions.Length / 3;
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                int j = i * 3, k = i * 2;
                vertices[i] = new Vector3(surface.positions[j], surface.positions[j + 1], surface.positions[j + 2]);
                normals[i] = new Vector3(surface.normals[j], surface.normals[j + 1], surface.normals[j + 2]);
                if (reverseFacing) normals[i] = -normals[i];
                uv[i] = new Vector2(surface.uv[k], surface.uv[k + 1]);
            }
            // The archive's screen plane faces into the monitor housing.
            if (reverseFacing)
                for (int i = 0; i < surface.indices.Length; i += 3)
                    (surface.indices[i + 1], surface.indices[i + 2]) = (surface.indices[i + 2], surface.indices[i + 1]);
            var mesh = new Mesh { name = surface.name, vertices = vertices, normals = normals, uv = uv, triangles = surface.indices };
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
