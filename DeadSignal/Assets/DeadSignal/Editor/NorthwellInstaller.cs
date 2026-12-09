using System.IO;
using System.Linq;
using DeadSignal.Streaming;
using DeadSignal.Streaming.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace DeadSignal.Editor
{
    internal static class NorthwellInstaller
    {
        private const string Project = "Assets/DeadSignal/";
        private const string Folder = Project + "Prefabs/Streaming/Northwell/";
        private const string ScenePath = Project + "Scenes/StreamerRoom.unity";

        [MenuItem("DeadSignal/Install Northwell OS in StreamerRoom")]
        public static void Install()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new System.InvalidOperationException("Open StreamerRoom in Edit Mode before installing Northwell OS.");
            var station = Object.FindObjectsByType<ComputerStation>(FindObjectsInactive.Include)
                .Single(item => item.gameObject.scene == scene && item.name == "Monitor Center");
            var rightMonitor = station.transform.parent.Find("Monitor Right");
            if (rightMonitor == null)
                throw new System.InvalidOperationException("StreamerRoom is missing the right monitor.");
            var stationData = new SerializedObject(station);
            var player = (FirstPersonController)stationData.FindProperty("player").objectReferenceValue;
            var oldComputer = (StreamingComputer)stationData.FindProperty("computer").objectReferenceValue;
            var power = station.GetComponentInParent<ToggleObjectInteractable>();
            var powerData = new SerializedObject(power);
            var panelRoot = (GameObject)powerData.FindProperty("target").objectReferenceValue;
            var screen = panelRoot.GetComponentsInChildren<MeshRenderer>(true).Single(renderer => renderer.name == "Fnatic Powered Screen");
            var portrait = station.transform.root.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(renderer => renderer.name == "Fnatic Powered Screen" && renderer.transform.parent.name == "Monitor Right Display");
            var viewCamera = (Camera)new SerializedObject(player).FindProperty("viewCamera").objectReferenceValue;

            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            NorthwellSkin skin = GetOrCreate<NorthwellSkin>("NorthwellStyle");
            NorthwellContent content = GetOrCreate<NorthwellContent>("NorthwellContent");
            skin.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (skin.terminalFont == null) skin.terminalFont = InstallTerminalFont();
            skin.lockWallpaper = LoadWallpaper("NorthwellLock");
            skin.desktopWallpaper = LoadWallpaper("NorthwellDesktop");
            InstallSounds(skin);
            if (content.replies.Length == 0)
                content.replies = new[]
                {
                    new NorthwellContent.Reply { contact = "Mira", keyword = "camera",
                        text = "Картинка с камеры выглядит хорошо.", delay = 1.8f },
                    new NorthwellContent.Reply { contact = "Mira", keyword = "камер",
                        text = "Картинка с камеры выглядит хорошо.", delay = 1.8f },
                    new NorthwellContent.Reply { contact = "Mira", text = "Поняла. Буду на связи в начале эфира.", delay = 2.4f },
                    new NorthwellContent.Reply { contact = "Management", text = "Принято. Проверю после эфира.", delay = 3.2f },
                    new NorthwellContent.Reply { contact = "Studio crew", text = "Принято.", delay = 2f }
                };
            EditorUtility.SetDirty(content);

            string windowPath = Folder + "NorthwellWindow.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(windowPath) == null)
                SavePrefab(NorthwellWindow.CreateTemplate(skin), windowPath);
            skin.windowPrefab = AssetDatabase.LoadAssetAtPath<NorthwellWindow>(windowPath);
            EditorUtility.SetDirty(skin);
            string desktopPath = Folder + "NorthwellOS.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(desktopPath) == null)
                SavePrefab(NorthwellDesktop.CreateTemplate(skin), desktopPath);
            var prefab = AssetDatabase.LoadAssetAtPath<NorthwellDesktop>(desktopPath);

            var host = station.GetComponent<NorthwellComputer>();
            if (host == null) host = Undo.AddComponent<NorthwellComputer>(station.gameObject);
            var view = station.transform.Find("Northwell Monitor View");
            if (view == null)
            {
                view = new GameObject("Northwell Monitor View").transform;
                Undo.RegisterCreatedObjectUndo(view.gameObject, "Create Northwell camera anchor");
                view.SetParent(station.transform, false);
                PositionView(view, screen, viewCamera);
            }
            var data = new SerializedObject(host);
            Assign(data, "skin", skin);
            Assign(data, "content", content);
            Assign(data, "desktopPrefab", prefab);
            Assign(data, "power", power);
            Assign(data, "existingComputer", oldComputer);
            Assign(data, "playerCamera", viewCamera);
            Assign(data, "monitor", screen);
            Assign(data, "portraitMonitor", portrait);
            Assign(data, "monitorView", view);
            data.ApplyModifiedProperties();
            Assign(stationData, "northwell", host);
            stationData.ApplyModifiedProperties();
            StreamerComputerInstaller.ConfigureStation(rightMonitor, player, oldComputer, host);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.IO.IOException("Could not save StreamerRoom.");
            AssetDatabase.SaveAssets();
        }

        private static void PositionView(Transform view, MeshRenderer screen, Camera playerCamera)
        {
            var mesh = screen.GetComponent<MeshFilter>().sharedMesh;
            Vector3 center = screen.transform.TransformPoint(mesh.bounds.center);
            Vector3 normal = screen.transform.TransformDirection(mesh.normals[0]).normalized;
            if (Vector3.Dot(normal, playerCamera.transform.position - center) < 0) normal = -normal;
            view.SetPositionAndRotation(center + normal * .67f, Quaternion.LookRotation(-normal, Vector3.up));
        }

        private static void Assign(SerializedObject data, string field, Object value) =>
            data.FindProperty(field).objectReferenceValue = value;

        private static T GetOrCreate<T>(string name) where T : ScriptableObject
        {
            string path = Folder + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SavePrefab(Component template, string path)
        {
            try { PrefabUtility.SaveAsPrefabAsset(template.gameObject, path); }
            finally { Object.DestroyImmediate(template.gameObject); }
        }

        private static TMP_FontAsset InstallTerminalFont()
        {
            string path = Folder + "Fonts/IBM Plex Mono SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            var source = AssetDatabase.LoadAssetAtPath<Font>(Folder + "Fonts/IBMPlexMono-Regular.ttf");
            if (source == null) return null;
            asset = TMP_FontAsset.CreateFontAsset(source, 64, 7, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, false);
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTexture.name = "IBM Plex Mono Atlas";
            asset.material.name = "IBM Plex Mono Material";
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Texture2D LoadWallpaper(string name)
        {
            string path = Project + "Resources/Computer/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.npotScale != TextureImporterNPOTScale.None || importer.mipmapEnabled ||
                importer.wrapMode != TextureWrapMode.Clamp || importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void InstallSounds(NorthwellSkin skin)
        {
            string folder = Folder + "Sounds/";
            Directory.CreateDirectory(folder);
            var names = new[] { "startup", "unlock", "click", "open", "close", "message", "notification",
                "donation", "tick", "result", "error", "shutdown" };
            float[] pitches = { 395, 480, 445, 330, 290, 556, 493, 620, 550, 525, 212, 313 };
            float[] durations = { .36f, .18f, .038f, .11f, .088f, .22f, .18f, .26f, .031f, .34f, .16f, .31f };
            var serialized = new SerializedObject(skin);
            for (int i = 0; i < names.Length; i++)
            {
                string path = folder + names[i] + ".wav";
                if (!File.Exists(path)) WriteSound(path, pitches[i], durations[i], i is 0 or 5 or 7 or 9 or 11, i == 8);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (serialized.FindProperty(names[i]).objectReferenceValue == null)
                    Assign(serialized, names[i], AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteSound(string path, float pitch, float duration, bool interval, bool mechanical)
        {
            const int rate = 22050;
            int samples = (int)(rate * duration);
            using var writer = new BinaryWriter(File.Create(path));
            void FourCC(string text) => writer.Write(System.Text.Encoding.ASCII.GetBytes(text));
            FourCC("RIFF"); writer.Write(36 + samples * 2); FourCC("WAVE");
            FourCC("fmt "); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
            FourCC("data"); writer.Write(samples * 2);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Min(1, t / .006f) * Mathf.Pow(1 - t / duration, 2.8f);
                float tone = Mathf.Sin(2 * Mathf.PI * pitch * t);
                float overtone = Mathf.Sin(2 * Mathf.PI * pitch * (interval ? 1.5f : 2.1f) * t) * .31f;
                float transient = mechanical ? Mathf.Sin(i * i * .078f) * Mathf.Exp(-t * 116) : 0;
                writer.Write((short)((tone + overtone + transient) * envelope * 7100));
            }
        }
    }
}
