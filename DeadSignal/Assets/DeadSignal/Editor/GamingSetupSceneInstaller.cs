using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    public static class GamingSetupSceneInstaller
    {
        private const string ScenePath = "Assets/DeadSignal/Scenes/StreamerRoom.unity";
        private const string ModelPath = "Assets/DeadSignal/Art/GamingSetup/Gaming Setup.deadmesh";
        private const string ModelMarker = "Gaming Setup Model";

        [MenuItem("DeadSignal/Install Gaming Setup Model")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Gaming Setup", "Open StreamerRoom and run this command again.", "OK");
                return;
            }

            Transform furniture = scene.GetRootGameObjects().Single(root => root.name == "Furniture").transform;
            Transform desk = Child(furniture, "Streaming Desk");
            if (desk.Find(ModelMarker) != null)
            {
                Selection.activeGameObject = desk.Find(ModelMarker).gameObject;
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new InvalidOperationException("Gaming Setup model was not imported.");
            Transform computer = Child(desk, "Computer");
            Transform poweredDisplays = Child(desk, "Powered Displays and PC Accent");
            Transform chair = Child(furniture, "Gaming Chair");
            var deskBlockout = desk.Cast<Transform>().Where(child => child.name == "Desktop" || child.name == "Desk Leg").ToArray();
            if (deskBlockout.Length < 2) throw new InvalidOperationException("The original desk geometry is missing.");

            if (scene.isDirty)
            {
                if (!EditorUtility.DisplayDialog("Save StreamerRoom", "Save the current scene edits before adding Gaming Setup?", "Save and Continue", "Cancel"))
                    return;
                if (!EditorSceneManager.SaveScene(scene)) return;
            }

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install Gaming Setup Model");
            try
            {
                Transform source = model.transform;
                Fit(desk, ModelMarker, deskBlockout, Child(source, "Desk Top"), Child(source, "Desk Frame"), Child(source, "Desk Mat"));
                Fit(furniture, "Gaming Chair Model", new[] { chair }, 45f, Child(source, "Gaming Chair"));
                Replace(computer, Child(computer, "Keyboard"), Child(source, "Keyboard"));
                Replace(computer, Child(computer, "Mouse"), Child(source, "Mouse"));
                Fit(computer, "PC Tower Model", new[] { Child(computer, "PC Tower"), Child(computer, "PC Front Panel") }, Child(source, "PC Tower"));
                Hide(Child(poweredDisplays, "PC Vertical Light"));

                ReplaceMonitor(computer, poweredDisplays, source, "Left", "Left");
                ReplaceMonitor(computer, poweredDisplays, source, "Center", "Left");
                ReplaceMonitor(computer, poweredDisplays, source, "Right", "Right");

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save StreamerRoom.");
                Undo.CollapseUndoOperations(undo);
                Selection.activeGameObject = desk.Find(ModelMarker).gameObject;
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static void ReplaceMonitor(Transform computer, Transform powered, Transform source, string destination, string variant)
        {
            Transform monitor = Child(computer, "Monitor " + destination);
            Transform display = Child(powered, "Monitor " + destination + " Display");
            Transform caseBlock = Child(monitor, "Monitor Case");
            Transform darkBlock = Child(monitor, "Unpowered Panel");
            Material darkMaterial = darkBlock.GetComponent<Renderer>().sharedMaterial;
            Transform stand = Child(monitor, "Monitor Stand");
            Transform foot = Child(monitor, "Monitor Foot");
            Transform[] displayBlocks = display.Cast<Transform>().ToArray();

            // In the source model, the screens face the opposite side of the desk.
            var monitorArt = Fit(monitor, "Monitor Model", new[] { caseBlock, darkBlock }, 180f, Child(source, variant + " Monitor"));
            Fit(monitor, "Monitor Stand Model", new[] { stand, foot }, 180f, Child(source, variant + " Monitor Stand"));
            Transform screen = Child(Child(monitorArt, variant + " Monitor"), "Screen");
            Vector3 screenPosition = monitor.InverseTransformPoint(screen.position) - new Vector3(0, 0, 0.002f);
            screen.position = monitor.TransformPoint(screenPosition);
            var dark = Object.Instantiate(screen.gameObject, screen.parent, false);
            dark.name = "Screen Off";
            dark.GetComponent<Renderer>().sharedMaterial = darkMaterial;
            Undo.RegisterCreatedObjectUndo(dark, "Add unpowered screen");
            if (destination == "Right")
            {
                Bounds screenBounds = CombinedBounds(monitorArt, new[] { monitorArt });
                var screenCollider = Undo.AddComponent<BoxCollider>(monitorArt.gameObject);
                screenCollider.center = screenBounds.center;
                screenCollider.size = screenBounds.size + Vector3.one * 0.008f;
            }
            Undo.SetTransformParent(screen, display, "Connect screen to existing power control");
            screen.localPosition -= new Vector3(0, 0, 0.002f);
            foreach (Transform block in displayBlocks) Hide(block);
        }

        private static void Replace(Transform parent, Transform reference, Transform source) =>
            Fit(parent, reference.name + " Model", new[] { reference }, source);

        private static Transform Fit(Transform parent, string name, Transform[] blockout, params Transform[] art) =>
            Fit(parent, name, blockout, 0f, art);

        private static Transform Fit(Transform parent, string name, Transform[] blockout, float yaw, params Transform[] art)
        {
            Bounds target = CombinedBounds(parent, blockout);
            Bounds source = CombinedBounds(art[0].parent, art);
            var scale = new Vector3(target.size.x / source.size.x, target.size.y / source.size.y, target.size.z / source.size.z);
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localScale = scale;
            group.localRotation = Quaternion.Euler(0, yaw, 0);
            group.localPosition = target.center - group.localRotation * Vector3.Scale(source.center, scale);
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Add " + name);
            foreach (Transform part in art)
            {
                var instance = Object.Instantiate(part.gameObject, group, false);
                instance.name = part.name;
                Undo.RegisterCreatedObjectUndo(instance, "Add " + part.name);
            }
            foreach (Transform reference in blockout) Hide(reference);
            return group;
        }

        private static Bounds CombinedBounds(Transform relativeTo, IEnumerable<Transform> roots)
        {
            Bounds bounds = default;
            bool found = false;
            foreach (Transform root in roots)
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                Bounds local = filter.sharedMesh.bounds;
                Matrix4x4 toLocal = relativeTo.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3((corner & 1) == 0 ? local.min.x : local.max.x,
                        (corner & 2) == 0 ? local.min.y : local.max.y,
                        (corner & 4) == 0 ? local.min.z : local.max.z);
                    point = toLocal.MultiplyPoint3x4(point);
                    if (found) bounds.Encapsulate(point);
                    else { bounds = new Bounds(point, Vector3.zero); found = true; }
                }
            }
            if (!found || Mathf.Min(bounds.size.x, bounds.size.y, bounds.size.z) < 0.0001f)
                throw new InvalidOperationException("Cannot fit absent or degenerate gaming setup geometry.");
            return bounds;
        }

        private static Transform Child(Transform parent, string name) => parent.Find(name)
            ?? throw new InvalidOperationException($"Missing {name} under {parent.name}.");

        private static void Hide(Transform blockout)
        {
            foreach (Renderer renderer in blockout.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(renderer, "Hide placeholder geometry");
                renderer.enabled = false;
            }
        }
    }
}
