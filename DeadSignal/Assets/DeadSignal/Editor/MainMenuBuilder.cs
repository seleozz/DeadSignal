using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    /// <summary>
    /// Сцена «MainMenu»: ночная просека в тумане глазами телефона, брошенного у тропы, — ели из леса,
    /// снег, вспышка телефона, фигура между деревьями (её показывает <see cref="MainMenu"/> при сбоях сигнала).
    /// Собирается сама при открытии проекта, если её ещё нет; пересобрать — DeadSignal → Build Main Menu.
    /// Сцена добавляется в Build Settings первой.
    /// </summary>
    [InitializeOnLoad]
    public static class MainMenuBuilder
    {
        public const string ScenePath = "Assets/DeadSignal/Scenes/MainMenu.unity";
        private const string PrefabPath = "Assets/DeadSignal/Prefabs/Forest/";
        private const string MaterialsPath = "Assets/DeadSignal/Art/Forest/Generated/Materials/";
        private const string GeneratedPath = "Assets/DeadSignal/Art/Forest/Generated/";
        private const string MenuArtPath = "Assets/DeadSignal/Art/Menu";
        private const string AutoBuildKey = "DeadSignal.MainMenu.AutoBuildTried";

        private static readonly Color FogColor = Hex("#243042");

        static MainMenuBuilder()
        {
            EditorApplication.delayCall += AutoBuild;
        }

        // ───────────────────────────── Запуск ─────────────────────────────

        private static void AutoBuild()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EnsureFirstInBuild();
                return;
            }
            if (SessionState.GetBool(AutoBuildKey, false)) return;
            SessionState.SetBool(AutoBuildKey, true);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath + "Spruce1.prefab") == null)
            {
                Debug.LogWarning("[MainMenu] Нет префабов леса — сначала DeadSignal → Build Forest Location, потом DeadSignal → Build Main Menu.");
                return;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (string.IsNullOrEmpty(open.path) || open.isDirty)
                {
                    Debug.Log("[MainMenu] Сцена главного меню ещё не собрана. Сохрани текущую сцену и нажми DeadSignal → Build Main Menu.");
                    return;
                }
            }

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Populate(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[MainMenu] Сцена главного меню собрана: " + ScenePath);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            ForestBuilder.EnsureBuildScenes();
        }

        [MenuItem("DeadSignal/Build Main Menu")]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath + "Spruce1.prefab") == null &&
                !EditorUtility.DisplayDialog("DeadSignal", "Префабов леса нет (DeadSignal → Build Forest Location). Собрать меню без деревьев?", "Собрать", "Отмена"))
                return;

            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Populate(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.InvalidOperationException("Unable to save " + ScenePath);
            AssetDatabase.SaveAssets();
            ForestBuilder.EnsureBuildScenes();
            Debug.Log("[MainMenu] Главное меню собрано: " + ScenePath);
        }

        private static void EnsureFirstInBuild()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Length > 0 && scenes[0].path == ScenePath && scenes[0].enabled) return;
            ForestBuilder.EnsureBuildScenes();
        }

        // ───────────────────────────── Сборка ─────────────────────────────

        private static float TrailX(float z) => Mathf.Sin(z * 0.05f + 0.4f) * 3.2f - 0.8f;

        private static void Populate(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);
            EnsureFolder(MenuArtPath);
            var rng = new System.Random(1913);

            var world = new GameObject("Main Menu (Generated)").transform;
            SceneManager.MoveGameObjectToScene(world.gameObject, scene);

            Transform eye = BuildCamera(world, out Light phoneLight);
            BuildLighting(world);
            BuildGround(world);
            var occupied = new List<Vector3>();
            BuildFraming(world, occupied);
            GameObject figure = BuildFigure(world, occupied);
            ScatterTrees(world, eye.GetComponent<Camera>(), occupied, rng);
            ScatterUndergrowth(world, rng);
            BuildSnow(world, eye);
            BuildMist(world);

            var menu = new GameObject("Main Menu").AddComponent<MainMenu>();
            menu.transform.SetParent(world, false);
            var data = new SerializedObject(menu);
            data.FindProperty("viewCamera").objectReferenceValue = eye.GetComponent<Camera>();
            data.FindProperty("phoneLight").objectReferenceValue = phoneLight;
            data.FindProperty("figure").objectReferenceValue = figure;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Камера «телефона», который лежит у тропы: низко над землёй, чуть завален набок.</summary>
        private static Transform BuildCamera(Transform world, out Light phoneLight)
        {
            var eye = new GameObject("Phone Camera").transform;
            eye.SetParent(world, false);
            eye.localPosition = new Vector3(0f, 0.42f, 0f);
            eye.localRotation = Quaternion.Euler(-6f, 2f, 3.2f);
            eye.gameObject.tag = "MainCamera";

            var camera = eye.gameObject.AddComponent<Camera>();
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 140f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = FogColor;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            eye.gameObject.AddComponent<AudioListener>();

            // Вспышка телефона — тёплый узкий свет вдоль тропы, мигает при сбоях.
            var flash = new GameObject("Phone Flashlight").transform;
            flash.SetParent(eye, false);
            flash.localPosition = new Vector3(0.06f, 0.03f, 0.04f);
            flash.localRotation = Quaternion.Euler(3f, -3f, 0f);
            phoneLight = flash.gameObject.AddComponent<Light>();
            phoneLight.type = LightType.Spot;
            phoneLight.color = Hex("#E9E2D0");
            phoneLight.intensity = 7f;
            phoneLight.range = 32f;
            phoneLight.spotAngle = 74f;
            phoneLight.innerSpotAngle = 28f;
            phoneLight.shadows = LightShadows.Soft;
            phoneLight.shadowStrength = 0.85f;
            return eye;
        }

        private static void BuildLighting(Transform world)
        {
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(world, false);
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.Euler(38f, -140f, 0f);
            moon.color = Hex("#7E93B8");
            moon.intensity = 0.4f;
            moon.shadows = LightShadows.None;

            RenderSettings.sun = moon;
            var sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "ForestNightSky.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#2A3444");
            RenderSettings.ambientEquatorColor = Hex("#161C26");
            RenderSettings.ambientGroundColor = Hex("#08090B");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.15f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.03f;
            RenderSettings.fogColor = FogColor;

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GeneratedPath + "ForestNightVolume.asset");
            if (profile == null) return;
            var volume = new GameObject("Night Post Processing").AddComponent<Volume>();
            volume.transform.SetParent(world, false);
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
        }

        private static void BuildGround(Transform world)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(world, false);
            ground.transform.localPosition = new Vector3(0f, 0f, 50f);
            ground.transform.localScale = new Vector3(16f, 1f, 16f);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.GetComponent<MeshRenderer>().sharedMaterial = GroundMaterial();
        }

        private static Material GroundMaterial()
        {
            string path = MenuArtPath + "/MenuGround.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedPath + "Textures/ForestGround.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(GeneratedPath + "Textures/ForestGround_N.png");
            material.SetColor("_BaseColor", albedo != null ? new Color(0.78f, 0.8f, 0.84f) : Hex("#22261E"));
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_BumpMap", normal);
            if (normal != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
            material.SetFloat("_Smoothness", 0.08f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ───────────────────────────── Лес ─────────────────────────────

        private static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath + name + ".prefab");

        private static GameObject Spawn(Transform parent, GameObject prefab, Vector3 position, float yaw, float scale)
        {
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = position;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        /// <summary>Несколько крупных стволов у самой камеры — «рамка» кадра.</summary>
        private static void BuildFraming(Transform world, List<Vector3> occupied)
        {
            Transform group = Group("Framing Trees", world);
            void PlaceTree(string prefab, float x, float z, float yaw, float scale)
            {
                if (Spawn(group, Prefab(prefab), new Vector3(x, 0f, z), yaw, scale) != null) occupied.Add(new Vector3(x, 0f, z));
            }
            PlaceTree("Spruce3", -6f, 8f, 40f, 1.2f);
            PlaceTree("DeadSpruce1", 5.2f, 9.5f, 160f, 1.1f);
            PlaceTree("Spruce1", -6.5f, 11f, 200f, 1.15f);
            PlaceTree("Spruce5", 6.8f, 13.5f, 90f, 1.2f);
            PlaceTree("Spruce1", -2.2f, 23f, 10f, 1.1f);

            Transform props = Group("Props", world);
            Spawn(props, Prefab("FallenLog"), new Vector3(-2.6f, 0f, 9.5f), 72f, 1f);
            PlaceBoulder(props, new Vector3(3.6f, 0f, 7.5f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 0.5f);
            Spawn(props, Prefab("FallenBranches2"), new Vector3(0.4f, 0f, 4.2f), 15f, 0.9f);
        }

        private static Transform PlaceBoulder(Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MenuArtPath + "/MenuBoulder.obj");
            var template = Prefab("Boulder");
            if (mesh == null || template == null) return null;

            var source = template.GetComponentInChildren<MeshRenderer>();
            Matrix4x4 model = template.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            Transform root = Group("Boulder", parent);
            root.SetLocalPositionAndRotation(position, rotation);
            root.localScale = scale;
            Transform shape = Group("Boulder Mesh", root);
            shape.SetLocalPositionAndRotation(model.GetColumn(3), model.rotation);
            shape.localScale = model.lossyScale;
            shape.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            shape.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            return root;
        }

        /// <summary>Фигура у тропы, наполовину за елью. По умолчанию выключена — включает MainMenu при сбое.</summary>
        private static GameObject BuildFigure(Transform world, List<Vector3> occupied)
        {
            Material black = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "FigureBlack.mat");
            Material eyes = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "FigureEyes.mat");
            if (black == null) black = SimpleMaterial("MenuFigureBlack", Hex("#040404"), Color.black);
            if (eyes == null) eyes = SimpleMaterial("MenuFigureEyes", Hex("#C8C2B0"), Hex("#D8D2C0") * 0.5f);

            const float z = 18f;
            float x = TrailX(z) + 2.3f;
            var root = new GameObject("Figure").transform;
            root.SetParent(world, false);
            root.localPosition = new Vector3(x, 0f, z);
            Vector3 toCamera = new Vector3(-x, 0f, -z);
            root.localRotation = Quaternion.LookRotation(toCamera.normalized);

            Part(PrimitiveType.Capsule, root, "Body", new Vector3(0f, 1.15f, 0f), new Vector3(0.36f, 0.62f, 0.26f), black);
            Part(PrimitiveType.Sphere, root, "Head", new Vector3(0f, 2.02f, 0.02f), new Vector3(0.24f, 0.3f, 0.24f), black);
            foreach (float side in new[] { -0.24f, 0.24f })
            {
                Transform arm = Part(PrimitiveType.Capsule, root, "Arm", new Vector3(side, 1.0f, 0f), new Vector3(0.08f, 0.66f, 0.08f), black);
                arm.localRotation = Quaternion.Euler(0f, 0f, side > 0f ? 3f : -3f);
                Part(PrimitiveType.Capsule, root, "Leg", new Vector3(side * 0.45f, 0.32f, 0f), new Vector3(0.11f, 0.4f, 0.11f), black);
            }
            foreach (float side in new[] { -0.05f, 0.05f })
                Part(PrimitiveType.Sphere, root, "Eye", new Vector3(side, 2.05f, 0.12f), Vector3.one * 0.022f, eyes);

            // Ель чуть ближе к камере — фигура выглядывает из-за ствола.
            Spawn(Group("Figure Cover", world), Prefab("Spruce2"), new Vector3(x + 1.0f, 0f, z - 1.1f), 75f, 1.15f);
            occupied.Add(new Vector3(x, 0f, z));
            occupied.Add(new Vector3(x + 1.0f, 0f, z - 1.1f));
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        private static Transform Part(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return part.transform;
        }

        private static void ScatterTrees(Transform world, Camera camera, List<Vector3> occupied, System.Random rng)
        {
            var pool = new List<GameObject>();
            void Add(string name, int weight)
            {
                GameObject prefab = Prefab(name);
                if (prefab == null) return;
                for (int i = 0; i < weight; i++) pool.Add(prefab);
            }
            for (int i = 1; i <= 5; i++) Add("Spruce" + i, 3);
            Add("DeadSpruce1", 1);
            Add("DeadSpruce2", 1);
            Add("Spruce1", 1);
            if (pool.Count == 0) return;

            Transform group = Group("Trees", world);
            int placed = 0;
            for (int attempt = 0; attempt < 6000 && placed < 380; attempt++)
            {
                float z = Range(rng, 3f, 62f);
                float x = Range(rng, -75f, 75f);
                if (Mathf.Abs(x) > 4f + z * 1.3f) continue;                         // вне кадра
                if (Mathf.Abs(x - TrailX(z)) < (z < 12f ? 4.5f : 2.3f) + z * 0.025f) continue;          // тропа
                float spacing = z < 16f ? 3.4f : 3.2f;
                if (TooClose(occupied, x, z, spacing)) continue;
                occupied.Add(new Vector3(x, 0f, z));
                Spawn(group, pool[rng.Next(pool.Count)], new Vector3(x, 0f, z), Range(rng, 0f, 360f), Range(rng, 0.85f, 1.3f));
                placed++;
            }
            PruneScatteredTrees(group, camera);
        }

        private static void PruneScatteredTrees(Transform group, Camera camera)
        {
            // Запас на широкий экран и покачивание камеры телефона.
            Matrix4x4 projection = Matrix4x4.Perspective(camera.fieldOfView + 8f, 21f / 9f,
                camera.nearClipPlane, camera.farClipPlane);
            Plane[] view = GeometryUtility.CalculateFrustumPlanes(projection * camera.worldToCameraMatrix);
            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Transform tree = group.GetChild(i);
                if (tree.localPosition.z > 50f && i % 2 == 0)
                {
                    Object.DestroyImmediate(tree.gameObject);
                    continue;
                }

                var lod = tree.GetComponent<LODGroup>();
                if (lod == null || lod.lodCount == 0) continue;
                bool visible = System.Array.Exists(lod.GetLODs()[0].renderers,
                    renderer => renderer != null && GeometryUtility.TestPlanesAABB(view, renderer.bounds));
                if (!visible) Object.DestroyImmediate(tree.gameObject);
            }
        }

        private static void ScatterUndergrowth(Transform world, System.Random rng)
        {
            var pool = new List<GameObject>();
            foreach (string name in new[] { "LeafBush1", "LeafBush2", "LeafBush3", "LeafBush4", "FernClump", "GrassClumpDry", "GrassClumpDry", "FallenBranches1", "FallenBranches3" })
            {
                GameObject prefab = Prefab(name);
                if (prefab != null) pool.Add(prefab);
            }
            if (pool.Count == 0) return;

            Transform group = Group("Undergrowth", world);
            for (int i = 0; i < 170; i++)
            {
                float z = Range(rng, 2.5f, 40f);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float x = TrailX(z) + side * Range(rng, 1.6f, 9f + z * 0.4f);
                if (z < 4f && Mathf.Abs(x) < 1.2f) continue; // не закрывать объектив
                Spawn(group, pool[rng.Next(pool.Count)], new Vector3(x, 0f, z), Range(rng, 0f, 360f), Range(rng, 0.7f, 1.3f));
            }
        }

        // ───────────────────────────── Снег и туман ─────────────────────────────

        private static void BuildSnow(Transform world, Transform eye)
        {
            Material flake = SnowMaterial();
            Snowfall(world, "Snowfall", new Vector3(0f, 7f, 14f), new Vector3(36f, 0.5f, 30f), 230f, new Vector2(0.025f, 0.06f), 3000, flake);
            // Редкие крупные хлопья у самого объектива — дают глубину.
            Snowfall(world, "Snowfall Near", eye.localPosition + new Vector3(0f, 2.4f, 2.2f), new Vector3(5f, 0.3f, 3.5f), 16f, new Vector2(0.008f, 0.016f), 200, flake);
        }

        private static void Snowfall(Transform world, string name, Vector3 position, Vector3 box, float rate, Vector2 size, int max, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            go.transform.localPosition = position;
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new Color(0.86f, 0.9f, 0.96f, 0.85f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.5f, -0.1f);
            velocity.y = new ParticleSystem.MinMaxCurve(-1.05f, -0.7f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.1f);

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.05f;
        }

        private static void BuildMist(Transform world)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "GroundMist.mat");
            if (material == null) return;
            var go = new GameObject("Ground Mist");
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, 18f);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 10f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.6f, 0.68f, 0.08f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 7f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 0.6f, 34f);

            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 2f;
        }

        private static Material SnowMaterial()
        {
            string texturePath = MenuArtPath + "/MenuSnowflake.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath) == null)
            {
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
                texture.SetPixels(pixels);
                texture.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(texturePath), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
                {
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string materialPath = MenuArtPath + "/MenuSnow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SimpleMaterial(string name, Color color, Color emission)
        {
            string path = MenuArtPath + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.05f);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        // ───────────────────────────── Помощники ─────────────────────────────

        private static bool TooClose(List<Vector3> points, float x, float z, float spacing)
        {
            float limit = spacing * spacing;
            foreach (Vector3 p in points)
            {
                float dx = p.x - x, dz = p.z - z;
                if (dx * dx + dz * dz < limit) return true;
            }
            return false;
        }

        private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
