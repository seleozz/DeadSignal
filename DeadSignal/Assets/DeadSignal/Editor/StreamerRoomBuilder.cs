using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DeadSignal.Editor
{
    public sealed class StreamerRoomBuilder
    {
        private const string Root = "Assets/DeadSignal";
        private const string MaterialFolder = Root + "/Art/Materials/Blockout";
        private const string ScenePath = Root + "/Scenes/StreamerRoom.unity";
        private const string InputPath = "Assets/InputSystem_Actions.inputactions";

        private Material plaster, navy, ceiling, floor, walnut, black, fabric, linen, screenOff;
        private Material screenBlue, screenViolet, screenTeal, cyan, lampGlow, sky;

        [MenuItem("DeadSignal/Build or Open StreamerRoom")]
        public static void BuildOrOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (input == null)
                throw new InvalidOperationException("Missing input actions at " + InputPath);

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialFolder);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new StreamerRoomBuilder().Build(input);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unable to save " + ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }

        private void Build(InputActionAsset input)
        {
            CreateMaterials();
            Transform room = Group("Room");
            BuildShell(room);
            Transform furniture = Group("Furniture");
            BuildDesk(furniture);
            BuildChair(furniture);
            BuildBedAndStorage(furniture);
            BuildLighting(Group("Lighting"));
            BuildPlayer(input);
        }

        private void CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null)
                throw new InvalidOperationException("The URP Lit and Unlit shaders are required.");

            plaster = MaterialAsset("WarmPlaster", lit, "#83818A", 0.18f);
            navy = MaterialAsset("NightBlueWall", lit, "#30394B", 0.22f);
            ceiling = MaterialAsset("Ceiling", lit, "#97939E", 0.15f);
            floor = MaterialAsset("SmokedOak", lit, "#413138", 0.30f);
            walnut = MaterialAsset("Walnut", lit, "#593C37", 0.34f);
            black = MaterialAsset("Graphite", lit, "#191C27", 0.35f);
            fabric = MaterialAsset("IndigoFabric", lit, "#383E64", 0.12f);
            linen = MaterialAsset("Linen", lit, "#A7A0A1", 0.15f);
            screenOff = MaterialAsset("DisplayOff", lit, "#111724", 0.45f);
            screenBlue = MaterialAsset("DisplayBlue", unlit, "#26476E");
            screenViolet = MaterialAsset("DisplayViolet", unlit, "#3C3565");
            screenTeal = MaterialAsset("DisplayTeal", unlit, "#214A54");
            cyan = MaterialAsset("AccentCyan", unlit, "#62C4ED");
            lampGlow = MaterialAsset("LampDiffuser", unlit, "#FFD3A2");
            sky = MaterialAsset("EveningSky", unlit, "#283855");
        }

        private void BuildShell(Transform room)
        {
            Transform shell = Group("Shell", room);
            Box(shell, "Floor", (0, -0.10f, 0), (8.36f, 0.2f, 7.36f), floor);
            Box(shell, "Ceiling", (0, 2.90f, 0), (8.36f, 0.2f, 7.36f), ceiling);
            Box(shell, "North Wall", (0f, 1.4f, 3.59f), (8.36f, 2.8f, 0.18f), navy);
            Box(shell, "West Wall", (-4.09f, 1.4f, 0f), (0.18f, 2.8f, 7f), plaster);

            Transform window = Group("East Wall and Window", room);
            Box(window, "Wall South of Window", (4.09f, 1.4f, -2.225f), (0.18f, 2.8f, 2.55f), plaster);
            Box(window, "Wall North of Window", (4.09f, 1.4f, 2.225f), (0.18f, 2.8f, 2.55f), plaster);
            Box(window, "Wall Below Window", (4.09f, 0.5f, 0f), (0.18f, 1, 1.9f), plaster);
            Box(window, "Wall Above Window", (4.09f, 2.52f, 0f), (0.18f, 0.56f, 1.9f), plaster);
            var pane = Box(window, "Glass Pane", (4.09f, 1.62f, 0f), (0.035f, 1.24f, 1.9f), sky);
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(window, "Window Sill", (3.99f, 1.025f, 0f), (0.26f, 0.05f, 1.98f), walnut);
            Box(window, "Window Head", (4.035f, 2.21f, 0f), (0.14f, 0.06f, 1.9f), black, false);
            foreach (float z in new[] { -0.92f, 0f, 0.92f })
                Box(window, "Window Mullion", (4.035f, 1.62f, z), (0.14f, 1.2f, 0.055f), black, false);
            Box(window, "Window Crossbar", (4.035f, 1.88f, 0f), (0.14f, 0.045f, 1.9f), black, false);

            Transform doorway = Group("South Wall and Doorway", room);
            Box(doorway, "Wall West of Doorway", (-1.445f, 1.4f, -3.59f), (5.11f, 2.8f, 0.18f), plaster);
            Box(doorway, "Wall East of Doorway", (3.095f, 1.4f, -3.59f), (1.81f, 2.8f, 0.18f), plaster);
            Box(doorway, "Door Header", (1.65f, 2.48f, -3.59f), (1.08f, 0.64f, 0.18f), plaster);
            var doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/BlenderDoor/RoomDoor.prefab");
            if (doorPrefab == null)
                throw new InvalidOperationException("Missing the StreamerRoom door prefab.");
            var door = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, doorway);
            door.transform.localPosition = new Vector3(1.65f, 0f, -3.59f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);

            Transform landing = Group("Exit Landing", room, (0, 0, -1));
            Box(landing, "Landing Floor", (1.65f, -0.10f, -3.30f), (1.26f, 0.20f, 1.30f), floor);
            Box(landing, "Landing Ceiling", (1.65f, 2.21f, -3.30f), (1.26f, 0.10f, 1.30f), ceiling);
            Box(landing, "Landing Left", (1.065f, 1.08f, -3.30f), (0.09f, 2.16f, 1.30f), navy);
            Box(landing, "Landing Right", (2.235f, 1.08f, -3.30f), (0.09f, 2.16f, 1.30f), navy);
            Box(landing, "Landing End", (1.65f, 1.08f, -4.00f), (1.26f, 2.16f, 0.10f), navy);
        }

        private void BuildDesk(Transform furniture)
        {
            Transform desk = Group("Streaming Desk", furniture, (-0.78f, 0f, 3.06f));
            Box(desk, "Desktop", (0, 0.76f, 0), (2.40f, 0.08f, 0.78f), walnut);
            foreach (float x in new[] { -1.07f, 1.07f })
                foreach (float z in new[] { -0.28f, 0.28f })
                    Box(desk, "Desk Leg", (x, 0.36f, z), (0.09f, 0.72f, 0.09f), black);

            Transform computer = Group("Computer", desk);
            Transform powered = Group("Powered Displays and PC Accent", desk);
            BuildMonitor(computer, powered, "Monitor Left", -0.67f, -19, screenViolet);
            BuildMonitor(computer, powered, "Monitor Center", 0, 0, screenBlue);
            BuildMonitor(computer, powered, "Monitor Right", 0.67f, 19, screenTeal);
            var tower = Box(computer, "PC Tower", (0.77f, 0.28f, 0.04f), (0.33f, 0.54f, 0.50f), black);
            Box(computer, "PC Front Panel", (0.77f, 0.28f, -0.219f), (0.26f, 0.46f, 0.016f), screenOff, false);
            Box(powered, "PC Vertical Light", (0.865f, 0.28f, -0.23f), (0.017f, 0.38f, 0.009f), cyan, false);
            Box(computer, "Keyboard", (-0.13f, 0.819f, -0.215f), (0.43f, 0.038f, 0.145f), black);
            Box(computer, "Mouse", (0.23f, 0.828f, -0.21f), (0.07f, 0.054f, 0.105f), black);
            LightAt(powered, "Monitor RGB Spill", (0, 1.03f, -0.42f), "#698CFF", 2.0f, 2.1f, LightShadows.None);
            AddToggle(computer, powered, "Включить компьютер", "Выключить компьютер", tower.GetComponent<Collider>());

            Transform lamp = Group("Desk Lamp", desk, (-0.99f, 0.80f, 0.07f));
            Box(lamp, "Lamp Foot", (0, 0.024f, 0), (0.18f, 0.048f, 0.18f), black);
            Box(lamp, "Lamp Stem", (0, 0.24f, 0), (0.035f, 0.44f, 0.035f), black);
            Box(lamp, "Lamp Shade", (0, 0.47f, 0), (0.22f, 0.10f, 0.19f), black);
            Transform lampOn = Group("Lamp Output", lamp);
            Box(lampOn, "Warm Diffuser", (0, 0.416f, 0), (0.18f, 0.016f, 0.15f), lampGlow, false);
            LightAt(lampOn, "Desk Lamp Warm Spill", (0, 0.38f, -0.045f), "#FFBF88", 1.85f, 2.3f, LightShadows.None);
            AddToggle(lamp, lampOn, "Включить лампу", "Выключить лампу");
        }

        private void BuildMonitor(Transform computer, Transform powered, string name, float x, float yaw, Material display)
        {
            Transform monitor = Group(name, computer, (x, 0.8f, 0.105f));
            monitor.localRotation = Quaternion.Euler(0, yaw, 0);
            Box(monitor, "Monitor Case", (0, 0.38f, 0), (0.64f, 0.355f, 0.075f), black);
            Box(monitor, "Monitor Stand", (0, 0.12f, 0.02f), (0.065f, 0.22f, 0.065f), black, false);
            Box(monitor, "Monitor Foot", (0, 0.025f, 0), (0.26f, 0.05f, 0.18f), black, false);
            Box(monitor, "Unpowered Panel", (0, 0.38f, -0.041f), (0.596f, 0.314f, 0.008f), screenOff, false);

            Transform displayRoot = Group(name + " Display", powered, (x, 0.8f, 0.105f));
            displayRoot.localRotation = monitor.localRotation;
            Box(displayRoot, "Lit Panel", (0, 0.38f, -0.048f), (0.596f, 0.314f, 0.005f), display, false);
            Box(displayRoot, "Header Strip", (0, 0.50f, -0.052f), (0.54f, 0.026f, 0.005f), black, false);
            Box(displayRoot, "Status Line", (-0.16f, 0.448f, -0.052f), (0.21f, 0.010f, 0.005f), cyan, false);
        }

        private void BuildChair(Transform furniture)
        {
            Transform chair = Group("Gaming Chair", furniture, (-0.9f, 0f, 2.1f));
            chair.localRotation = Quaternion.Euler(0, -16, 0);
            Box(chair, "Seat", (0, 0.48f, 0), (0.55f, 0.14f, 0.55f), fabric);
            Box(chair, "Backrest", (0, 0.855f, -0.24f), (0.53f, 0.78f, 0.13f), black);
            Box(chair, "Backrest Cushion", (0, 0.87f, -0.163f), (0.41f, 0.66f, 0.055f), fabric, false);
            Box(chair, "Pedestal", (0, 0.25f, 0), (0.15f, 0.36f, 0.15f), black);
            Box(chair, "Base Left-Right", (0, 0.065f, 0), (0.64f, 0.13f, 0.09f), black);
            Box(chair, "Base Front-Back", (0, 0.065f, 0), (0.09f, 0.13f, 0.58f), black);
            foreach (float x in new[] { -0.28f, 0.28f })
                Box(chair, "Armrest", (x, 0.645f, 0.015f), (0.065f, 0.15f, 0.30f), black);
        }

        private void BuildBedAndStorage(Transform furniture)
        {
            Transform bed = Group("Bed", furniture, (-3.19f, 0f, -1.39f));
            Box(bed, "Bed Base", (0, 0.195f, 0), (1.43f, 0.39f, 2.13f), walnut);
            Box(bed, "Mattress", (0, 0.49f, 0), (1.38f, 0.22f, 2.08f), linen);
            Box(bed, "Duvet", (0, 0.616f, -0.25f), (1.40f, 0.063f, 1.60f), fabric, false);
            Box(bed, "Pillow", (0, 0.669f, 0.75f), (0.78f, 0.13f, 0.35f), linen, false);
            Box(bed, "Headboard", (0, 0.46f, 1.09f), (1.45f, 0.92f, 0.11f), walnut);

            Transform wardrobe = Group("Wardrobe", furniture, (3.23f, 0f, 3.13f));
            Box(wardrobe, "Wardrobe Body", (0, 1.04f, 0), (1.34f, 2.08f, 0.65f), walnut);
            foreach (float x in new[] { -0.329f, 0.329f })
                Box(wardrobe, "Wardrobe Front", (x, 1.055f, -0.335f), (0.64f, 1.95f, 0.045f), navy);
            foreach (float x in new[] { -0.06f, 0.06f })
                Box(wardrobe, "Wardrobe Handle", (x, 1.03f, -0.374f), (0.025f, 0.23f, 0.03f), black, false);

            Transform shelf = Group("Shelving Unit", furniture, (3.7f, 0f, -2.04f));
            shelf.localRotation = Quaternion.Euler(0, 90, 0);
            foreach (float x in new[] { -0.404f, 0.404f })
                Box(shelf, "Shelving Side", (x, 0.87f, 0), (0.065f, 1.74f, 0.42f), black);
            foreach (float y in new[] { 0.07f, 0.46f, 0.87f, 1.27f, 1.71f })
                Box(shelf, "Shelf Board", (0, y, 0), (0.75f, 0.055f, 0.42f), walnut);
            Box(shelf, "Storage Box", (-0.17f, 1.002f, 0), (0.27f, 0.21f, 0.30f), fabric);
            Box(shelf, "Storage Case", (0.17f, 0.61f, 0), (0.30f, 0.25f, 0.31f), navy);
        }

        private void BuildLighting(Transform lighting)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ColorValue("#383745");
            RenderSettings.reflectionIntensity = 0.25f;

            Box(lighting, "Ceiling Fixture", (-0.15f, 2.76f, -0.42f), (0.84f, 0.075f, 0.20f), black, false);
            Box(lighting, "Ceiling Diffuser", (-0.15f, 2.718f, -0.42f), (0.77f, 0.015f, 0.15f), lampGlow, false);
            LightAt(lighting, "Warm Ceiling Fill", (-0.15f, 2.61f, -0.42f), "#FFD3AF", 3.8f, 6.2f, LightShadows.Soft);
            LightAt(lighting, "Cool Window Fill", (3.78f, 1.84f, 0.05f), "#7FADFF", 2.9f, 4.1f, LightShadows.Soft);
            LightAt(lighting, "Magenta Desk Accent", (-1.68f, 0.39f, 3.29f), "#C66AFF", 1.5f, 2.4f, LightShadows.None);
            LightAt(lighting, "Landing Light", (1.65f, 1.95f, -4.50f), "#C4A088", 0.85f, 2.1f, LightShadows.None);
        }

        private static void BuildPlayer(InputActionAsset input)
        {
            Transform player = Group("Player", null, (0.35f, 0.04f, -1.45f));
            player.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            player.rotation = Quaternion.Euler(0, -18f, 0);

            var controller = player.gameObject.AddComponent<CharacterController>();
            controller.center = new Vector3(0, 0.90f, 0);
            controller.height = 1.8f;
            controller.radius = 0.27f;
            controller.skinWidth = 0.035f;
            controller.stepOffset = 0.22f;
            controller.minMoveDistance = 0;

            Transform view = Group("Main Camera", player, (0, 1.65f, 0));
            view.localRotation = Quaternion.Euler(5.5f, 0, 0);
            view.gameObject.tag = "MainCamera";
            var camera = view.gameObject.AddComponent<Camera>();
            camera.fieldOfView = 65f;
            camera.nearClipPlane = 0.035f;
            camera.farClipPlane = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ColorValue("#141A2A");
            view.gameObject.AddComponent<AudioListener>();

            var playerScript = new SerializedObject(player.gameObject.AddComponent<FirstPersonController>());
            playerScript.FindProperty("inputActions").objectReferenceValue = input;
            playerScript.FindProperty("viewCamera").objectReferenceValue = camera;
            playerScript.FindProperty("thoughtSubtitleBottomOffset").floatValue = 54f;
            playerScript.ApplyModifiedPropertiesWithoutUndo();

            (Text prompt, Image crosshair) = BuildHud();
            var interactor = new SerializedObject(player.gameObject.AddComponent<PlayerInteractor>());
            interactor.FindProperty("viewCamera").objectReferenceValue = camera;
            interactor.FindProperty("prompt").objectReferenceValue = prompt;
            interactor.FindProperty("crosshair").objectReferenceValue = crosshair;
            interactor.ApplyModifiedPropertiesWithoutUndo();
        }

        private static (Text, Image) BuildHud()
        {
            var root = new GameObject("Interaction HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var crosshair = new GameObject("Crosshair", typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<Image>();
            PlaceHudElement(crosshair.rectTransform, root.transform, Vector2.zero, new Vector2(6, 6));
            crosshair.color = Color.white;
            crosshair.raycastTarget = false;
            crosshair.GetComponent<Outline>().effectDistance = new Vector2(1, -1);

            var prompt = new GameObject("Interaction Prompt", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            PlaceHudElement(prompt.rectTransform, root.transform, new Vector2(0, -62), new Vector2(800, 44));
            prompt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            prompt.fontSize = 25;
            prompt.alignment = TextAnchor.MiddleCenter;
            prompt.color = Color.white;
            prompt.raycastTarget = false;
            prompt.GetComponent<Outline>().effectDistance = new Vector2(1.5f, -1.5f);
            return (prompt, crosshair);
        }

        private static void PlaceHudElement(RectTransform element, Transform parent, Vector2 position, Vector2 size)
        {
            element.SetParent(parent, false);
            element.anchorMin = element.anchorMax = element.pivot = Vector2.one * 0.5f;
            element.anchoredPosition = position;
            element.sizeDelta = size;
        }

        private static void AddToggle(Transform source, Transform target, string turnOn, string turnOff,
            Collider interactionCollider = null)
        {
            var toggle = new SerializedObject(source.gameObject.AddComponent<ToggleObjectInteractable>());
            toggle.FindProperty("target").objectReferenceValue = target.gameObject;
            toggle.FindProperty("interactionCollider").objectReferenceValue = interactionCollider;
            toggle.FindProperty("turnOnPrompt").stringValue = turnOn;
            toggle.FindProperty("turnOffPrompt").stringValue = turnOff;
            toggle.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void LightAt(Transform parent, string name, (float, float, float) position,
            string color, float intensity, float range, LightShadows shadows)
        {
            var light = Group(name, parent, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = ColorValue(color);
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            light.shadowStrength = 0.75f;
            if (shadows != LightShadows.None)
                SetRoomShadowResolution(light);
        }

        internal static void SetRoomShadowResolution(Light light)
        {
            var data = new SerializedObject(light.GetUniversalAdditionalLightData());
            data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue =
                UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Group(string name, Transform parent = null, (float, float, float) position = default)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            result.localPosition = new Vector3(position.Item1, position.Item2, position.Item3);
            return result;
        }

        private static GameObject Box(Transform parent, string name, (float, float, float) position,
            (float, float, float) size, Material material, bool solid = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = new Vector3(position.Item1, position.Item2, position.Item3);
            box.transform.localScale = new Vector3(size.Item1, size.Item2, size.Item3);
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!solid)
                UnityEngine.Object.DestroyImmediate(box.GetComponent<BoxCollider>());
            return box;
        }

        private static Material MaterialAsset(string name, Shader shader, string color, float smoothness = 0f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var material = new Material(shader);
            material.SetColor("_BaseColor", ColorValue(color));
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Color ColorValue(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color color))
                throw new ArgumentException("Invalid color " + hex, nameof(hex));
            return color;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
