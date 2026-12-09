using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace DeadSignal.Streaming.Editor
{
    public static class StreamerComputerInstaller
    {
        private const string ScenePath = "Assets/DeadSignal/Scenes/StreamerRoom.unity";
        private const string PrefabFolder = "Assets/DeadSignal/Prefabs/Streaming";
        private const string PrefabPath = PrefabFolder + "/StreamerDashboard.prefab";
        private const string AudioFolder = "Assets/DeadSignal/Audio/Streaming/";
        private const string ComputerPath = "Streaming Desk/Computer";

        [MenuItem("DeadSignal/Install Streamer Computer")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            else if (scene.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            InstallInScene(scene);
        }

        private static void InstallInScene(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            Transform furniture = Array.Find(roots, item => item.name == "Furniture")?.transform;
            Transform computerRoot = furniture?.Find(ComputerPath);
            Transform monitor = computerRoot?.Find("Monitor Center");
            Transform rightMonitor = computerRoot?.Find("Monitor Right");
            var player = Array.Find(roots, item => item.name == "Player")?.GetComponent<FirstPersonController>();
            if (monitor == null || rightMonitor == null || player == null)
                throw new InvalidOperationException("StreamerRoom is missing the stage-one player or the computer monitors.");

            var station = monitor.GetComponent<ComputerStation>();
            var rightStation = rightMonitor.GetComponent<ComputerStation>();
            if (station != null && rightStation != null &&
                new SerializedObject(station).FindProperty("computer").objectReferenceValue != null &&
                new SerializedObject(rightStation).FindProperty("computer").objectReferenceValue != null)
            {
                Selection.activeGameObject = station.gameObject;
                return;
            }

            EventSystem eventSystem = FindEventSystem(roots);
            if (eventSystem != null && !eventSystem.TryGetComponent<InputSystemUIInputModule>(out _))
                throw new InvalidOperationException("The existing EventSystem needs an InputSystemUIInputModule.");

            GameObject prefab = GetOrCreatePrefab();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install Streamer Computer");
            try
            {
                var existingDashboard = Array.Find(roots, item => item.TryGetComponent<StreamingComputer>(out _));
                var dashboard = existingDashboard != null ? existingDashboard : (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                if (existingDashboard == null) Undo.RegisterCreatedObjectUndo(dashboard, "Add dashboard");
                if (eventSystem == null)
                {
                    var events = new GameObject("Streamer Dashboard EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                    SceneManager.MoveGameObjectToScene(events, scene);
                    Undo.RegisterCreatedObjectUndo(events, "Add dashboard EventSystem");
                }

                var computer = dashboard.GetComponent<StreamingComputer>();
                var northwell = monitor.GetComponent<NorthwellComputer>();
                station = ConfigureStation(monitor, player, computer, northwell);
                ConfigureStation(rightMonitor, player, computer, northwell);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Unable to save StreamerRoom.");
                Undo.CollapseUndoOperations(undo);
                Selection.activeGameObject = station.gameObject;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        internal static ComputerStation ConfigureStation(Transform monitor, FirstPersonController player,
            StreamingComputer computer, NorthwellComputer northwell)
        {
            var station = monitor.GetComponent<ComputerStation>();
            if (station == null) station = Undo.AddComponent<ComputerStation>(monitor.gameObject);
            var wiring = new SerializedObject(station);
            StreamerDashboardPrefabBuilder.Set(wiring, "player", player);
            StreamerDashboardPrefabBuilder.Set(wiring, "computer", computer);
            StreamerDashboardPrefabBuilder.Set(wiring, "northwell", northwell);
            wiring.ApplyModifiedProperties();
            return station;
        }

        private static EventSystem FindEventSystem(GameObject[] roots)
        {
            foreach (GameObject root in roots)
            {
                EventSystem match = root.GetComponentInChildren<EventSystem>(true);
                if (match != null) return match;
            }
            return null;
        }

        private static GameObject GetOrCreatePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(StreamerDashboardPrefabBuilder.FontPath);
            var chime = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "DonationChime.wav");
            var alert = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "AnonymousAlert.wav");
            if (font == null || chime == null || alert == null)
                throw new InvalidOperationException("Dashboard assets are missing. Import the package including its TMP and audio files.");

            if (!AssetDatabase.IsValidFolder("Assets/DeadSignal/Prefabs"))
                AssetDatabase.CreateFolder("Assets/DeadSignal", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
                AssetDatabase.CreateFolder("Assets/DeadSignal/Prefabs", "Streaming");

            GameObject temporary = new StreamerDashboardPrefabBuilder(font).Build(chime, alert);
            try
            {
                prefab = PrefabUtility.SaveAsPrefabAsset(temporary, PrefabPath);
                if (prefab == null) throw new InvalidOperationException("Unable to save the dashboard prefab.");
                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporary);
            }
        }
    }
}
