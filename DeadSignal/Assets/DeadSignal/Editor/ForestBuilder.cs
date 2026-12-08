using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    /// <summary>
    /// Собирает локацию «Лес» в сцене Forest.unity: рельеф, тропа, деревья, кусты, камни,
    /// туман/свет, игрок (камера + движение + взаимодействие на E как в комнате стримера)
    /// и несколько точек интереса. Можно запускать повторно — сгенерированное пересоздаётся.
    /// </summary>
    public sealed partial class ForestBuilder
    {
        private const string Root = "Assets/DeadSignal";
        private const string ScenePath = Root + "/Scenes/Forest.unity";
        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const string ArtPath = Root + "/Art/Forest";
        private const string GeneratedPath = ArtPath + "/Generated";
        private const string PrefabPath = Root + "/Prefabs/Forest";
        private const string TreesFbx = ArtPath + "/Trees/source/Tree 1 and 2.fbx";
        private const string PineFbx = ArtPath + "/Trees/source/Pine tree2.fbx";
        private const string TreeAtlas = ArtPath + "/Trees/textures/Tree.png";
        private const string RockObj = ArtPath + "/Rocks/source/untitled.obj";
        private const string BoulderObj = ArtPath + "/Rocks/source/Rock 17 sketchfab/rock_17.obj";
        private const string RockColor = ArtPath + "/Rocks/textures/rock_color.png";
        private const string RockNormal = ArtPath + "/Rocks/textures/rock_normal.png";
        private const string BoulderColor = ArtPath + "/Rocks/textures/Rock 17_basecolor (4096).jpeg";
        private const string BoulderNormal = ArtPath + "/Rocks/textures/Rock 17_normal (4096).png";
        private const string GeneratedRootName = "Forest (Generated)";

        // Размер игровой зоны (половина стороны квадрата, метры) и плотности.
        private const float MaxHalfSize = 110f;
        private const float TreeSpacing = 3.4f;
        private const float BushSpacing = 1.7f;
        private const float PathClearance = 3.2f;
        private const float ClearingRadius = 10f;

        private static readonly Color FogColor = Hex("#0B0F16");
        private const string RoomScenePath = Root + "/Scenes/StreamerRoom.unity";
        private const string MenuScenePath = Root + "/Scenes/MainMenu.unity";

        private readonly InputActionAsset input;
        private readonly System.Random rng = new System.Random(1337);
        private readonly Dictionary<Vector2Int, List<Vector3>> occupied = new();
        private Terrain terrain;
        private Vector3 center;
        private float half;
        private readonly List<Vector2> path = new();
        private Vector2 clearing;

        private Material bark, needles, treeAtlas, rock, boulder, bushDark, bushOlive, deadWood, ribbon, plastic, metal, signWood;

        private ForestBuilder(InputActionAsset input) => this.input = input;

        [MenuItem("DeadSignal/Build Forest Location")]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (input == null)
                throw new InvalidOperationException("Missing input actions at " + InputPath);

            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            foreach (string folder in new[] { GeneratedPath + "/Materials", GeneratedPath + "/Meshes", GeneratedPath + "/Textures", PrefabPath })
                EnsureFolder(folder);

            try
            {
                EditorUtility.DisplayProgressBar("DeadSignal", "Строим лес...", 0.1f);
                new ForestBuilder(input).Run(scene);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Unable to save " + ScenePath);
            AssetDatabase.SaveAssets();
            EnsureBuildScenes();
            Debug.Log("[ForestBuilder] Лес собран: " + ScenePath);
        }

        /// <summary>Главное меню — первая сцена, дальше комната стримера, дорога и лес (нужно для переходов между сценами).</summary>
        [MenuItem("DeadSignal/Add Scenes To Build (Menu → Room → Drive → Forest)")]
        public static void EnsureBuildScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int next = 0;
            void Place(string scenePath)
            {
                scenes.RemoveAll(item => item.path == scenePath);
                if (Load<SceneAsset>(scenePath) != null)
                    scenes.Insert(Mathf.Min(next++, scenes.Count), new EditorBuildSettingsScene(scenePath, true));
            }
            Place(MenuScenePath);
            Place(RoomScenePath);
            Place(DriveScenePath);
            Place(ScenePath);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private void Run(Scene scene)
        {
            CleanScene(scene);
            terrain = FindOrCreateTerrain(scene);
            Vector3 size = terrain.terrainData.size;
            center = terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
            half = Mathf.Min(MaxHalfSize, Mathf.Min(size.x, size.z) * 0.5f - 6f);

            BuildPath();
            ChooseCabinSite();
            ShapeTerrain();
            FlattenSite(cabinPosition, 7f, 12f);
            PaintTerrain();
            CreateMaterials();
            CreateItems();

            EditorUtility.DisplayProgressBar("DeadSignal", "Префабы деревьев и камней...", 0.35f);
            List<GameObject> trees = BuildTreePrefabs();
            GameObject rockPrefab = BuildRockPrefab("Rock", RockObj, rock, 1.4f);
            GameObject boulderPrefab = BuildRockPrefab("Boulder", BoulderObj, boulder, 3.2f);
            List<GameObject> bushes = BuildLeafBushPrefabs();
            GameObject log = BuildLogPrefab();

            var generated = new GameObject(GeneratedRootName).transform;
            Vector3 spawn = World(path[0]);

            EditorUtility.DisplayProgressBar("DeadSignal", "Точки интереса...", 0.5f);
            BuildPointsOfInterest(Group("Points Of Interest", generated), trees, boulderPrefab);

            EditorUtility.DisplayProgressBar("DeadSignal", "Домик лесничего...", 0.55f);
            BuildCabin(Group("Forester Cabin", generated));

            // Резервируем место у спавна, чтобы игрок не появился внутри дерева.
            Reserve(spawn, 6f);

            EditorUtility.DisplayProgressBar("DeadSignal", "Сажаем деревья...", 0.6f);
            Scatter(Group("Trees", generated), trees, TreeSpacing, half + 18f, PathClearance, 0.8f, 1.25f, 4f, -0.2f, 1600);
            EditorUtility.DisplayProgressBar("DeadSignal", "Кусты...", 0.75f);
            // Подлесок: молодые ёлки между взрослыми — лес выглядит живым и многоярусным.
            Scatter(Group("Young Trees", generated), trees, 2.6f, half, 2.5f, 0.22f, 0.5f, 3f, -0.1f, 550);
            Scatter(Group("Bushes", generated), bushes, BushSpacing, half, 1.8f, 0.6f, 1.4f, 0f, -0.1f, 2200);
            Scatter(Group("Fallen Branches", generated), BuildBranchPrefabs(), 1.6f, half, 1.6f, 0.7f, 1.3f, 0f, 0f, 320, randomTilt: false);
            EditorUtility.DisplayProgressBar("DeadSignal", "Камни и брёвна...", 0.85f);
            Scatter(Group("Rocks", generated), new List<GameObject> { rockPrefab }, 2.5f, half, 2.5f, 0.35f, 1.3f, 0f, -0.15f, 140);
            Scatter(Group("Boulders", generated), new List<GameObject> { boulderPrefab }, 6f, half, 4f, 0.7f, 1.3f, 0f, -0.4f, 16);
            Scatter(Group("Fallen Logs", generated), new List<GameObject> { log }, 4f, half, 3f, 0.8f, 1.4f, 0f, 0f, 30, randomTilt: false);

            EditorUtility.DisplayProgressBar("DeadSignal", "Трава и папоротники...", 0.88f);
            PaintDetails();
            BuildBoundary(Group("Boundary", generated));
            EditorUtility.DisplayProgressBar("DeadSignal", "Ночное небо...", 0.92f);
            SetupLighting(generated);
            BuildPostProcessing(generated);
            BuildPlayer(spawn, World(path[3]) - spawn);
        }

        // ───────────────────────────── Scene ─────────────────────────────

        private static void CleanScene(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                bool strayCamera = go.GetComponent<Camera>() != null && go.GetComponentInChildren<FirstPersonController>() == null;
                if (go.name == GeneratedRootName || go.name == "Player" || go.name == "Interaction HUD" || strayCamera)
                    Object.DestroyImmediate(go);
            }
        }

        private static Terrain FindOrCreateTerrain(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.TryGetComponent(out Terrain existing) && existing.terrainData != null)
                    return existing;

            var data = new TerrainData { heightmapResolution = 257, alphamapResolution = 256, size = new Vector3(256f, 60f, 256f) };
            AssetDatabase.CreateAsset(data, GeneratedPath + "/ForestTerrain.asset");
            var terrainObject = Terrain.CreateTerrainGameObject(data);
            terrainObject.name = "Terrain";
            return terrainObject.GetComponent<Terrain>();
        }

        // ───────────────────────────── Terrain ─────────────────────────────

        private void BuildPath()
        {
            path.Clear();
            float start = center.z - half + 10f, end = center.z + half - 10f;
            for (float z = start; z <= end; z += 3f)
            {
                float t = (z - start) / (end - start);
                float x = center.x + Mathf.Sin(t * 6.1f) * 14f + Mathf.Sin(t * 15.7f + 1.3f) * 4f;
                path.Add(new Vector2(x, z));
            }
            clearing = path[path.Count / 2] + new Vector2(ClearingRadius * 0.6f, 0f);
        }

        private float DistanceToPath(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path[i], ab = path[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            // Тропинка-ответвление к домику лесничего.
            for (int i = 0; i < spur.Count - 1; i++)
            {
                Vector2 a = spur[i], ab = spur[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t) + 0.6f);
            }
            return best;
        }

        private void ShapeTerrain()
        {
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, res, res);
            float max = 0f;
            foreach (float h in heights) max = Mathf.Max(max, h);
            if (max > 0.0005f)
            {
                Debug.Log("[ForestBuilder] На террейне уже есть рельеф — оставляю как есть.");
                return;
            }

            Vector3 size = data.size, origin = terrain.transform.position;
            for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float wx = origin.x + x / (res - 1f) * size.x;
                float wz = origin.z + y / (res - 1f) * size.z;
                float hills = Mathf.PerlinNoise(wx * 0.013f + 31f, wz * 0.013f + 17f) * 4.5f
                              + Mathf.PerlinNoise(wx * 0.06f + 3f, wz * 0.06f + 9f) * 0.7f;
                float calm = Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(DistanceToPath(new Vector2(wx, wz)) / 6f));
                hills = Mathf.Lerp(hills * 0.85f, hills, calm);
                // За пределами зоны поднимаем холмы — естественная «стена».
                float outside = Mathf.Max(Mathf.Abs(wx - center.x), Mathf.Abs(wz - center.z)) - half;
                if (outside > 0f) hills += Mathf.Min(outside * 0.35f, 14f);
                heights[y, x] = Mathf.Clamp01(hills / size.y);
            }
            data.SetHeights(0, 0, heights);
        }

        private void PaintTerrain()
        {
            (Texture2D groundAlbedo, Texture2D groundNormal) = ForestFloorTexture("ForestGround", Hex("#262C20"), Hex("#4A4430"), Hex("#171C14"), 7, litter: true);
            (Texture2D dirtAlbedo, Texture2D dirtNormal) = ForestFloorTexture("ForestPath", Hex("#40352A"), Hex("#655440"), Hex("#2A2219"), 11, litter: false);
            TerrainLayer ground = Layer("ForestGround", groundAlbedo, 4f, groundNormal);
            TerrainLayer dirt = Layer("ForestPath", dirtAlbedo, 3f, dirtNormal);
            TerrainData data = terrain.terrainData;
            data.terrainLayers = new[] { ground, dirt };

            int res = data.alphamapResolution;
            Vector3 size = data.size, origin = terrain.transform.position;
            var maps = new float[res, res, 2];
            for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                var p = new Vector2(origin.x + x / (res - 1f) * size.x, origin.z + y / (res - 1f) * size.z);
                float wobble = Mathf.PerlinNoise(p.x * 0.3f, p.y * 0.3f) * 0.9f;
                float onPath = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 2.4f + wobble, DistanceToPath(p)));
                float onClearing = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ClearingRadius * 0.4f, ClearingRadius, Vector2.Distance(p, clearing)));
                float patches = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.82f, Mathf.PerlinNoise(p.x * 0.05f + 50f, p.y * 0.05f)));
                float onCabin = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 8.5f, Vector2.Distance(p, cabinPosition)));
                float d = Mathf.Clamp01(Mathf.Max(onPath, onClearing * 0.55f, patches * 0.5f, onCabin * 0.7f));
                maps[y, x, 0] = 1f - d;
                maps[y, x, 1] = d;
            }
            data.SetAlphamaps(0, 0, maps);
        }

        private static TerrainLayer Layer(string name, Texture2D texture, float tile, Texture2D normal = null)
        {
            string assetPath = GeneratedPath + "/" + name + ".terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(assetPath);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, assetPath);
            }
            layer.diffuseTexture = texture;
            layer.tileSize = new Vector2(tile, tile);
            layer.normalMapTexture = normal;
            layer.normalScale = 0.8f;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        /// <summary>Тайлящаяся шумовая текстура (value noise на торе) — земля / тропа.</summary>
        private static Texture2D NoiseTexture(string name, Color baseColor, Color light, Color dark, int seed)
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0f, amp = 0.5f;
                for (int o = 0, period = 8; o < 5; o++, period *= 2, amp *= 0.5f)
                    n += TileNoise(x * period / (float)size, y * period / (float)size, period, seed + o) * amp;
                float speck = TileNoise(x * 128f / size, y * 128f / size, 128, seed + 99);
                Color c = n < 0.5f ? Color.Lerp(dark, baseColor, n * 2f) : Color.Lerp(baseColor, light, (n - 0.5f) * 2f);
                if (speck > 0.82f) c = Color.Lerp(c, light, 0.35f);
                pixels[y * size + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply();

            string assetPath = GeneratedPath + "/Textures/" + name + ".png";
            File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float Hash(int ix, int iy)
            {
                ix = ((ix % period) + period) % period;
                iy = ((iy % period) + period) % period;
                uint h = (uint)(ix * 374761393 + iy * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
            float a = Mathf.Lerp(Hash(x0, y0), Hash(x0 + 1, y0), fx);
            float b = Mathf.Lerp(Hash(x0, y0 + 1), Hash(x0 + 1, y0 + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        // ───────────────────────────── Materials ─────────────────────────────

        private void CreateMaterials()
        {
            var (barkAlbedo, barkNormal) = BarkTexture("ForestBarkTex", 31);
            bark = MaterialAsset("ForestBark", new Color(0.92f, 0.9f, 0.88f), barkAlbedo, barkNormal, smoothness: 0.06f);
            CreateTreeMaterials();
            needles = MaterialAsset("ForestNeedles", Hex("#1F3324"), smoothness: 0.12f, doubleSided: true);
            treeAtlas = MaterialAsset("ForestTreeAtlas", Color.white, Load<Texture2D>(TreeAtlas), smoothness: 0.1f, doubleSided: true);
            rock = MaterialAsset("ForestRock", Color.white, Load<Texture2D>(RockColor), NormalMap(RockNormal), 0.15f);
            boulder = MaterialAsset("ForestBoulder", Hex("#B8B8B0"), Load<Texture2D>(BoulderColor), NormalMap(BoulderNormal), 0.12f);
            bushDark = MaterialAsset("ForestBushDark", Hex("#1C2B1C"), smoothness: 0.1f);
            bushOlive = MaterialAsset("ForestBushOlive", Hex("#323A22"), smoothness: 0.1f);
            deadWood = MaterialAsset("ForestDeadWood", Hex("#4A4440"), smoothness: 0.05f);
            ribbon = MaterialAsset("ForestRedRibbon", Hex("#8E1414"), smoothness: 0.3f);
            plastic = MaterialAsset("ForestBottlePlastic", Hex("#6FA2B5"), smoothness: 0.75f);
            metal = MaterialAsset("ForestTinCan", Hex("#8A8D90"), smoothness: 0.6f, metallic: 0.8f);
            signWood = MaterialAsset("ForestSignWood", Hex("#5A4330"), smoothness: 0.1f);
        }

        private static Material MaterialAsset(string name, Color color, Texture2D baseMap = null, Texture2D normal = null,
            float smoothness = 0.2f, float metallic = 0f, bool doubleSided = false)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("Нужен URP Lit шейдер.");
            string assetPath = GeneratedPath + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            material.shader = lit;
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_BumpMap", normal);
            if (normal != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Cull", doubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            material.doubleSidedGI = doubleSided;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D NormalMap(string assetPath)
        {
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            return Load<Texture2D>(assetPath);
        }

        // ───────────────────────────── Prefabs ─────────────────────────────

        private List<GameObject> BuildTreePrefabs()
        {
            // Основа леса — процедурные ели с LOD (модель «Pine tree2.fbx» весит 15 МБ и на сотнях копий давала ~20 FPS).
            var result = new List<GameObject>(BuildSprucePrefabs());
            result.AddRange(result.GetRange(0, 5)); // живые ели вдвое чаще сухих

            var pair = Load<GameObject>(TreesFbx);
            if (pair != null)
            {
                var variants = new List<Transform>();
                foreach (Transform child in pair.transform)
                    if (child.GetComponentInChildren<Renderer>() != null)
                        variants.Add(child);
                if (variants.Count == 0) variants.Add(pair.transform);

                for (int i = 0; i < variants.Count; i++)
                {
                    string name = "Tree" + (i + 1);
                    GameObject prefab = ModelPrefab(name, variants[i].gameObject, 8f + i * 1.5f, _ => treeAtlas);
                    AddTreeCollider(prefab, 0.28f, 8f);
                    result.Add(Save(prefab, name));
                }
            }

            if (result.Count == 0)
                throw new InvalidOperationException("Не найдены модели деревьев в " + ArtPath + "/Trees/source");
            return result;
        }

        private static bool IsFoliage(Renderer renderer)
        {
            string n = renderer.name.ToLowerInvariant();
            return n.Contains("lea") || n.Contains("leaf") || n.Contains("needle") || n.Contains("yaprak");
        }

        private GameObject BuildRockPrefab(string name, string modelPath, Material material, float size)
        {
            var model = Load<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogWarning("[ForestBuilder] Нет модели " + modelPath + ", используем примитив.");
                model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            }
            GameObject prefab = ModelPrefab(name, model, size, _ => material, normalizeLargestAxis: true, uprightTrees: false);
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>())
                if (!filter.TryGetComponent(out Collider _))
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            if (model.scene.IsValid()) Object.DestroyImmediate(model);
            return Save(prefab, name);
        }

        private List<GameObject> BuildBushPrefabs()
        {
            var result = new List<GameObject>();
            var sphereObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphere = sphereObject.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sphereObject);

            for (int v = 0; v < 3; v++)
            {
                var parts = new List<CombineInstance>();
                int count = 4 + v * 2;
                for (int i = 0; i < count; i++)
                {
                    float angle = i / (float)count * Mathf.PI * 2f + Range(0f, 0.6f);
                    float radius = i == 0 ? 0f : Range(0.25f, 0.55f);
                    float s = Range(0.6f, 1.05f) * (i == 0 ? 1.2f : 1f);
                    var position = new Vector3(Mathf.Cos(angle) * radius, s * 0.38f, Mathf.Sin(angle) * radius);
                    parts.Add(new CombineInstance
                    {
                        mesh = sphere,
                        transform = Matrix4x4.TRS(position, Quaternion.Euler(0, Range(0, 360), 0), new Vector3(s, s * 0.8f, s))
                    });
                }

                var mesh = new Mesh { name = "Bush" + (v + 1) };
                mesh.CombineMeshes(parts.ToArray(), true, true);
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 p = vertices[i];
                    float n = Mathf.PerlinNoise(p.x * 3.1f + p.y * 1.7f + v * 10f, p.z * 3.1f - p.y * 1.3f) - 0.5f;
                    vertices[i] = p + new Vector3(p.x, 0.2f, p.z).normalized * n * 0.22f;
                }
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh = SaveMesh(mesh);

                var bush = new GameObject("Bush" + (v + 1));
                bush.AddComponent<MeshFilter>().sharedMesh = mesh;
                bush.AddComponent<MeshRenderer>().sharedMaterial = v % 2 == 0 ? bushDark : bushOlive;
                AddCullLod(bush, 0.025f);
                result.Add(Save(bush, "Bush" + (v + 1)));
            }
            return result;
        }

        private GameObject BuildLogPrefab()
        {
            var log = new GameObject("FallenLog");
            GameObject body = Primitive(PrimitiveType.Cylinder, log.transform, "Body", new Vector3(0f, 0.28f, 0f),
                new Vector3(0.55f, 2.2f, 0.55f), bark, keepCollider: true);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Primitive(PrimitiveType.Cylinder, log.transform, "Branch", new Vector3(0.8f, 0.55f, 0.15f),
                new Vector3(0.12f, 0.45f, 0.12f), bark, keepCollider: false).transform.localRotation = Quaternion.Euler(25f, 0f, -30f);
            AddCullLod(log, 0.02f);
            return Save(log, "FallenLog");
        }

        /// <summary>Валежник: пара сухих веток крест-накрест (без коллайдера — просто под ногами).</summary>
        private List<GameObject> BuildBranchPrefabs()
        {
            var result = new List<GameObject>();
            for (int v = 0; v < 3; v++)
            {
                var root = new GameObject("FallenBranches" + (v + 1));
                int count = 2 + v;
                for (int i = 0; i < count; i++)
                {
                    float length = Range(0.6f, 1.5f), thick = Range(0.025f, 0.05f);
                    var branch = Primitive(PrimitiveType.Cylinder, root.transform, "Branch",
                        new Vector3(Range(-0.3f, 0.3f), thick, Range(-0.3f, 0.3f)), new Vector3(thick * 2f, length * 0.5f, thick * 2f),
                        i % 2 == 0 ? deadWood : bark, keepCollider: false);
                    branch.transform.localRotation = Quaternion.Euler(Range(-6f, 6f), Range(0f, 180f), 90f);
                    var twig = Primitive(PrimitiveType.Cylinder, branch.transform, "Twig", new Vector3(0f, Range(-0.2f, 0.3f), 0.6f),
                        new Vector3(0.5f, 0.25f, 0.5f), deadWood, keepCollider: false);
                    twig.transform.localRotation = Quaternion.Euler(Range(30f, 60f), 0f, 0f);
                }
                foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
                AddCullLod(root, 0.03f);
                result.Add(Save(root, "FallenBranches" + (v + 1)));
            }
            return result;
        }

        /// <summary>Создаёт объект-обёртку над моделью: подставляет материалы, нормализует размер, ставит основание в 0.</summary>
        private static GameObject ModelPrefab(string name, GameObject source, float targetSize, Func<Renderer, Material> material,
            bool normalizeLargestAxis = false, bool uprightTrees = true)
        {
            var root = new GameObject(name);
            var model = Object.Instantiate(source);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            foreach (var animator in model.GetComponentsInChildren<Animator>(true))
                Object.DestroyImmediate(animator);

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (int i = 0; i < materials.Length; i++) materials[i] = material(renderer);
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
            }

            Bounds bounds = WorldBounds(root);
            if (uprightTrees && bounds.size.y < Mathf.Max(bounds.size.x, bounds.size.z))
            {
                // Модель лежит на боку (ось Z-up из Blender) — ставим вертикально.
                model.transform.localRotation = (bounds.size.z >= bounds.size.x ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f))
                                                * model.transform.localRotation;
                bounds = WorldBounds(root);
                Debug.Log($"[ForestBuilder] {name}: модель была повёрнута вертикально. Проверь префаб — если вверх ногами, поверни Model на 180° по X.");
            }

            float current = normalizeLargestAxis ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) : bounds.size.y;
            if (current > 0.0001f)
                model.transform.localScale *= targetSize / current;
            bounds = WorldBounds(root);
            model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            int triangles = 0;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                        triangles += (int)filter.sharedMesh.GetIndexCount(s) / 3;
            if (triangles > 30000)
                Debug.LogWarning($"[ForestBuilder] {name}: {triangles:N0} треугольников на объект — тяжело для сотен копий. Стоит сделать упрощённую версию (Decimate в Blender).");

            AddCullLod(root, normalizeLargestAxis ? 0.02f : 0.012f);
            return root;
        }

        private static void AddTreeCollider(GameObject tree, float radius, float height)
        {
            var capsule = tree.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }

        /// <summary>LODGroup с одним уровнем — объект отключается, когда становится крошечным на экране (за туманом).</summary>
        private static void AddCullLod(GameObject root, float cullHeight)
        {
            if (root.GetComponent<LODGroup>() != null) return;
            var lod = root.AddComponent<LODGroup>();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            lod.SetLODs(new[] { new LOD(cullHeight, renderers) });
            lod.RecalculateBounds();
            // Скрываем по расстоянию (за туманом всё равно не видно): крупное — 100 м, среднее — 55 м, мелочь — 30 м.
            float distance = lod.size > 4f ? 100f : lod.size > 1.2f ? 55f : 30f;
            lod.SetLODs(new[] { new LOD(Mathf.Max(cullHeight, ScreenHeightAt(lod.size, distance)), renderers) });
        }

        private static Bounds WorldBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static GameObject Save(GameObject instance, string name)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath + "/" + name + ".prefab");
            Object.DestroyImmediate(instance);
            return prefab;
        }

        private static Mesh SaveMesh(Mesh mesh)
        {
            string assetPath = GeneratedPath + "/Meshes/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, assetPath);
                return mesh;
            }
            existing.Clear();
            existing.indexFormat = mesh.indexFormat;
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.uv = mesh.uv;
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // ───────────────────────────── Scatter ─────────────────────────────

        private void Scatter(Transform parent, List<GameObject> prefabs, float spacing, float extent, float pathClearance,
            float minScale, float maxScale, float maxTilt, float sink, int target, bool randomTilt = true)
        {
            Vector3 size = terrain.terrainData.size;
            extent = Mathf.Min(extent, Mathf.Min(size.x, size.z) * 0.5f - 1f);
            int placed = 0;
            for (int attempt = 0; attempt < target * 8 && placed < target; attempt++)
            {
                var p = new Vector2(center.x + Range(-extent, extent), center.z + Range(-extent, extent));
                if (DistanceToPath(p) < pathClearance + Range(0f, 1.5f)) continue;
                if (Vector2.Distance(p, clearing) < ClearingRadius - 1f) continue;
                Vector3 world = World(p);
                if (!IsFree(world, spacing)) continue;

                GameObject prefab = prefabs[rng.Next(prefabs.Count)];
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                instance.transform.SetPositionAndRotation(world + Vector3.up * sink,
                    Quaternion.Euler(randomTilt ? Range(-maxTilt, maxTilt) : 0f, Range(0f, 360f), randomTilt ? Range(-maxTilt, maxTilt) : 0f));
                instance.transform.localScale = Vector3.one * Range(minScale, maxScale);
                Reserve(world, spacing * 0.5f);
                placed++;
            }
            Debug.Log($"[ForestBuilder] {parent.name}: {placed}");
        }

        private bool IsFree(Vector3 p, float spacing)
        {
            Vector2Int cell = Cell(p);
            for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
                if (occupied.TryGetValue(cell + new Vector2Int(x, y), out var list))
                    foreach (Vector3 other in list)
                        if (new Vector2(p.x - other.x, p.z - other.z).magnitude < spacing * 0.5f + other.y)
                            return false;
            return true;
        }

        /// <summary>Запоминает занятую точку; в .y храним радиус.</summary>
        private void Reserve(Vector3 p, float radius)
        {
            Vector2Int cell = Cell(p);
            if (!occupied.TryGetValue(cell, out var list)) occupied[cell] = list = new List<Vector3>();
            list.Add(new Vector3(p.x, radius, p.z));
        }

        private static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / 4f), Mathf.FloorToInt(p.z / 4f));

        // ───────────────────────────── Points of interest ─────────────────────────────

        private void BuildPointsOfInterest(Transform parent, List<GameObject> trees, GameObject boulderPrefab)
        {
            // 1. Табличка у входа.
            Vector2 signPos = path[1] + new Vector2(2.6f, 0f);
            var sign = new GameObject("Warning Sign").transform;
            sign.SetParent(parent, false);
            sign.position = World(signPos);
            sign.rotation = Quaternion.LookRotation(Flat(World(path[0]) - sign.position)) * Quaternion.Euler(0f, 0f, 4f);
            Primitive(PrimitiveType.Cube, sign, "Post", new Vector3(0f, 0.7f, 0f), new Vector3(0.1f, 1.4f, 0.1f), signWood, false);
            Primitive(PrimitiveType.Cube, sign, "Board", new Vector3(0f, 1.3f, 0.06f), new Vector3(1.1f, 0.5f, 0.05f), signWood, false);
            AddBoxCollider(sign.gameObject, new Vector3(0f, 1f, 0f), new Vector3(1.2f, 2f, 0.4f));
            Inspect(sign.gameObject, "Прочитать табличку",
                new[] { "«ЗАПОВЕДНАЯ ЗОНА. ВХОД ЗАПРЕЩЁН.»", "Ниже кто-то дописал маркером: «НЕ ВКЛЮЧАЙ».", "Чат, вы это видели? Контент сам себя делает." },
                new[] { "«...НЕ ВКЛЮЧАЙ». Не включай что?" });
            Reserve(sign.position, 1.5f);

            // 2. Бутылка воды на пеньке недалеко от старта.
            Vector3 stump1 = Stump(parent, path[4] + new Vector2(-2.4f, 0.5f));
            Pickup(parent, stump1, waterItem, 1, "Вода. Пригодится, магазинов тут явно нет.");

            // 3. Консервы дальше по тропе.
            Vector3 stump2 = Stump(parent, path[path.Count / 4] + new Vector2(2.3f, -0.4f));
            Pickup(parent, stump2, foodItem, 1, "Тушёнка. Срок годности... три года назад. Кто-то здесь уже был?");

            // Батарейки для телефона — вдоль тропы, на пеньках (в траве их было бы не найти).
            var batterySpots = new (float along, float side, string thought)[]
            {
                (0.12f, -2.2f, "Батарейки! Телефон проживёт подольше."),
                (0.33f, 2.6f, "Ещё батарейки. Кто их тут оставляет?"),
                (0.5f, -2.8f, ""),
                (0.68f, 2.4f, "Батарейки. Аккуратно сложены. Будто для меня."),
                (0.86f, -2.5f, ""),
            };
            foreach (var spot in batterySpots)
            {
                int index = Mathf.Clamp(Mathf.RoundToInt(spot.along * (path.Count - 1)), 1, path.Count - 2);
                Vector2 direction = (path[index + 1] - path[index - 1]).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                Vector3 top = Stump(parent, path[index] + normal * spot.side);
                Pickup(parent, top, batteriesItem, 1, spot.thought);
            }

            // 4. Поляна с мёртвым деревом и красной лентой — тот самый ориентир, к которому герой будет возвращаться.
            BuildMarkedTree(parent, clearing);
            if (boulderPrefab != null)
            {
                var stone = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab, parent);
                stone.name = "Clearing Stone";
                stone.transform.position = World(clearing + new Vector2(-4.5f, 3f)) + Vector3.down * 0.4f;
                stone.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                Inspect(stone, "Осмотреть камень",
                    new[] { "На камне что-то нацарапано...", "Буквы почти стёрлись. Не разобрать." },
                    new[] { "Нет, всё ещё не разобрать. Хотя... там вроде четыре буквы?" });
            }
        }

        private void BuildMarkedTree(Transform parent, Vector2 position)
        {
            var tree = new GameObject("Marked Dead Tree").transform;
            tree.SetParent(parent, false);
            tree.position = World(position) + Vector3.down * 0.1f;
            tree.rotation = Quaternion.Euler(0f, 35f, 0f);

            var trunk = Primitive(PrimitiveType.Cylinder, tree, "Trunk", new Vector3(0f, 3.2f, 0f), new Vector3(0.62f, 3.2f, 0.62f), deadWood, true);
            Primitive(PrimitiveType.Cylinder, tree, "Branch A", new Vector3(0.75f, 4.6f, 0f), new Vector3(0.16f, 1.1f, 0.16f), deadWood, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -55f);
            Primitive(PrimitiveType.Cylinder, tree, "Branch B", new Vector3(-0.6f, 5.4f, 0.2f), new Vector3(0.12f, 0.8f, 0.12f), deadWood, false)
                .transform.localRotation = Quaternion.Euler(15f, 0f, 50f);
            Primitive(PrimitiveType.Cylinder, tree, "Root Flare", new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.25f, 0.9f), deadWood, false);

            Primitive(PrimitiveType.Cylinder, tree, "Red Ribbon", new Vector3(0f, 1.65f, 0f), new Vector3(0.66f, 0.05f, 0.66f), ribbon, false);
            Primitive(PrimitiveType.Cube, tree, "Ribbon Tail A", new Vector3(0.05f, 1.35f, 0.34f), new Vector3(0.05f, 0.55f, 0.012f), ribbon, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            Primitive(PrimitiveType.Cube, tree, "Ribbon Tail B", new Vector3(-0.06f, 1.4f, 0.34f), new Vector3(0.05f, 0.45f, 0.012f), ribbon, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -12f);

            Inspect(trunk.transform.parent.gameObject, "Осмотреть дерево",
                new[] { "Мёртвое дерево с красной лентой.", "Кто-то пометил дорогу? Или это для меня?.." },
                new[] { "Опять эта лента.", "Я же всё время шёл прямо..." });
            Reserve(tree.position, 2f);
        }

        private Vector3 Stump(Transform parent, Vector2 position)
        {
            Vector3 world = World(position);
            Primitive(PrimitiveType.Cylinder, parent, "Stump", world + new Vector3(0f, 0.2f, 0f), new Vector3(0.55f, 0.22f, 0.55f), bark, true);
            Reserve(world, 1.2f);
            return world + Vector3.up * 0.42f;
        }


        private static void Inspect(GameObject target, string prompt, string[] thoughts, string[] repeat)
        {
            var inspect = new SerializedObject(target.AddComponent<InspectInteractable>());
            inspect.FindProperty("prompt").stringValue = prompt;
            SetStrings(inspect.FindProperty("thoughts"), thoughts);
            SetStrings(inspect.FindProperty("repeatThoughts"), repeat);
            inspect.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetStrings(SerializedProperty array, string[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private static void AddBoxCollider(GameObject go, Vector3 center, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // ───────────────────────────── Boundary / Light / Player ─────────────────────────────

        private void BuildBoundary(Transform parent)
        {
            float edge = half + 3f, height = 60f;
            var walls = new[]
            {
                (new Vector3(0f, 0f, edge), new Vector3(edge * 2f + 2f, height, 1f)),
                (new Vector3(0f, 0f, -edge), new Vector3(edge * 2f + 2f, height, 1f)),
                (new Vector3(edge, 0f, 0f), new Vector3(1f, height, edge * 2f + 2f)),
                (new Vector3(-edge, 0f, 0f), new Vector3(1f, height, edge * 2f + 2f)),
            };
            for (int i = 0; i < walls.Length; i++)
            {
                var wall = new GameObject("Invisible Wall " + (i + 1));
                wall.transform.SetParent(parent, false);
                wall.transform.position = center + walls[i].Item1 + Vector3.up * terrain.terrainData.size.y * 0.02f;
                wall.AddComponent<BoxCollider>().size = walls[i].Item2;
            }
        }

        // Ночь: тусклая луна, тёмное небо со звёздами, туман то редеет, то накатывает (ForestAtmosphere).
        private static void SetupLighting(Transform generated)
        {
            Light moon = null;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (light.type == LightType.Directional) { moon = light; break; }
            if (moon == null)
            {
                moon = new GameObject("Directional Light").AddComponent<Light>();
                moon.type = LightType.Directional;
            }
            moon.name = "Moonlight";
            moon.transform.rotation = Quaternion.Euler(38f, -140f, 0f);
            moon.color = Hex("#7E93B8");
            moon.intensity = 0.13f;
            // Тени от луны при яркости 0.13 почти не видны, а стоят дороже всего (тысячи деревьев в теневой карте).
            moon.shadows = LightShadows.None;
            moon.shadowStrength = 0.6f;

            RenderSettings.sun = moon;
            RenderSettings.skybox = NightSkyMaterial(-moon.transform.forward);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#10151C");
            RenderSettings.ambientEquatorColor = Hex("#090C10");
            RenderSettings.ambientGroundColor = Hex("#040505");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.15f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;
            RenderSettings.fogColor = FogColor;

            var atmosphere = new SerializedObject(generated.gameObject.AddComponent<ForestAtmosphere>());
            atmosphere.FindProperty("fogColor").colorValue = FogColor;
            atmosphere.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Генерирует панораму ночного неба (градиент + звёзды + облака + луна) и материал скайбокса.</summary>
        private static Material NightSkyMaterial(Vector3 moonDirection)
        {
            const int width = 2048, height = 1024;
            Color zenith = Hex("#020308"), upper = Hex("#060A12"), horizon = FogColor;
            Color moonColor = Hex("#D6DEEA");
            moonDirection.Normalize();
            const float moonRadius = 1.3f * Mathf.Deg2Rad;
            var random = new System.Random(4242);
            var pixels = new Color[width * height];

            for (int py = 0; py < height; py++)
            {
                // Совпадает с маппингом Skybox/Panoramic (latitude-longitude).
                float v = (py + 0.5f) / height;
                float latitude = (1f - v) * Mathf.PI;
                float dy = Mathf.Cos(latitude), ring = Mathf.Sin(latitude);
                for (int px = 0; px < width; px++)
                {
                    float u = (px + 0.5f) / width;
                    float longitude = (0.5f - u) * 2f * Mathf.PI;
                    var dir = new Vector3(ring * Mathf.Cos(longitude), dy, ring * Mathf.Sin(longitude));

                    float up = Mathf.Clamp01(dir.y);
                    Color c = up < 0.25f ? Color.Lerp(horizon, upper, up / 0.25f) : Color.Lerp(upper, zenith, (up - 0.25f) / 0.75f);

                    // Облака: мягкие тёмно-серые полосы, приглушают звёзды.
                    float clouds = 0f;
                    if (dir.y > -0.05f)
                    {
                        Vector2 p = new Vector2(dir.x, dir.z) / (dir.y + 0.35f);
                        clouds = Mathf.PerlinNoise(p.x * 1.6f + 20f, p.y * 1.6f + 7f) * 0.65f + Mathf.PerlinNoise(p.x * 4.5f, p.y * 4.5f) * 0.35f;
                        clouds = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.8f, clouds));
                    }

                    float stars = Stars(dir) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, dir.y)) * (1f - clouds * 0.9f);
                    c += new Color(0.78f, 0.83f, 0.95f) * stars;

                    float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(dir, moonDirection), -1f, 1f));
                    float glow = Mathf.Exp(-angle * angle / (0.02f * 0.02f)) * 0.22f + Mathf.Exp(-angle / 0.25f) * 0.05f;
                    c += new Color(0.45f, 0.52f, 0.66f) * glow;
                    c = Color.Lerp(c, Hex("#141A24") + new Color(0.06f, 0.07f, 0.09f) * glow * 4f, clouds * 0.55f * Mathf.Clamp01(dir.y * 4f));
                    if (angle < moonRadius)
                    {
                        float edge = Mathf.SmoothStep(0f, 1f, (moonRadius - angle) / (moonRadius * 0.12f));
                        float craters = 0.82f + 0.18f * Mathf.PerlinNoise(dir.x * 900f, dir.z * 900f + dir.y * 300f);
                        c = Color.Lerp(c, moonColor * craters, edge * (1f - clouds * 0.5f));
                    }

                    // Лёгкий дизеринг против полос в тёмном градиенте.
                    float dither = ((float)random.NextDouble() - 0.5f) / 255f;
                    pixels[py * width + px] = new Color(c.r + dither, c.g + dither, c.b + dither, 1f);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string texturePath = GeneratedPath + "/Textures/ForestNightSky.png";
            File.WriteAllBytes(Path.GetFullPath(texturePath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
            {
                importer.mipmapEnabled = false;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;
                importer.SaveAndReimport();
            }

            Shader shader = Shader.Find("Skybox/Panoramic");
            string materialPath = GeneratedPath + "/Materials/ForestNightSky.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.SetTexture("_MainTex", Load<Texture2D>(texturePath));
            material.SetFloat("_Exposure", 1f);
            material.SetFloat("_Mapping", 1f);
            material.SetFloat("_ImageType", 0f);
            material.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Звёзды по 3D-сетке направлений — круглые в любой проекции.</summary>
        private static float Stars(Vector3 dir)
        {
            const float scale = 260f;
            Vector3 p = dir * scale;
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y), cz = Mathf.FloorToInt(p.z);
            uint h = (uint)(cx * 73856093 ^ cy * 19349663 ^ cz * 83492791);
            h = (h ^ (h >> 13)) * 1274126177u;
            float chance = (h & 0xFFFF) / 65535f;
            if (chance > 0.03f) return 0f;
            float ox = ((h >> 16) & 0xFF) / 255f, oz = ((h >> 24) & 0xFF) / 255f;
            var star = new Vector3(cx + 0.2f + ox * 0.6f, cy + 0.5f, cz + 0.2f + oz * 0.6f);
            float d = (p - star).magnitude;
            float brightness = 0.35f + 0.65f * (1f - chance / 0.03f);
            return Mathf.Exp(-d * d * 18f) * brightness * brightness;
        }

        private void BuildPlayer(Vector3 spawn, Vector3 forward)
        {
            Transform player = new GameObject("Player").transform;
            player.position = spawn + Vector3.up * 0.05f;
            player.rotation = Quaternion.LookRotation(Flat(forward));
            player.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

            var controller = player.gameObject.AddComponent<CharacterController>();
            controller.center = new Vector3(0, 0.90f, 0);
            controller.height = 1.8f;
            controller.radius = 0.27f;
            controller.skinWidth = 0.035f;
            controller.stepOffset = 0.35f;
            controller.slopeLimit = 50f;
            controller.minMoveDistance = 0;

            Transform view = new GameObject("Main Camera").transform;
            view.SetParent(player, false);
            view.localPosition = new Vector3(0, 1.65f, 0);
            view.gameObject.tag = "MainCamera";
            var camera = view.gameObject.AddComponent<Camera>();
            camera.fieldOfView = 65f;
            camera.nearClipPlane = 0.035f;
            camera.farClipPlane = 140f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.backgroundColor = FogColor;
            view.gameObject.AddComponent<AudioListener>();

            var additional = camera.GetUniversalAdditionalCameraData();
            additional.renderPostProcessing = true;
            additional.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            additional.antialiasingQuality = AntialiasingQuality.High;

            var playerScript = new SerializedObject(player.gameObject.AddComponent<FirstPersonController>());
            playerScript.FindProperty("inputActions").objectReferenceValue = input;
            playerScript.FindProperty("viewCamera").objectReferenceValue = camera;
            playerScript.FindProperty("showWakeScreen").boolValue = false;
            playerScript.FindProperty("wakeThoughtText").stringValue = "Ну вот он, тот самый лес. Темно, хоть глаз выколи... Фонарик — [F].";
            playerScript.ApplyModifiedPropertiesWithoutUndo();

            (Text prompt, Image crosshair) = BuildHud();
            var interactor = new SerializedObject(player.gameObject.AddComponent<PlayerInteractor>());
            interactor.FindProperty("viewCamera").objectReferenceValue = camera;
            interactor.FindProperty("prompt").objectReferenceValue = prompt;
            interactor.FindProperty("crosshair").objectReferenceValue = crosshair;
            interactor.ApplyModifiedPropertiesWithoutUndo();

            var flashlight = new SerializedObject(player.gameObject.AddComponent<Flashlight>());
            flashlight.FindProperty("viewCamera").objectReferenceValue = camera;
            flashlight.ApplyModifiedPropertiesWithoutUndo();

            var health = new SerializedObject(player.gameObject.AddComponent<PlayerHealth>());
            health.FindProperty("viewCamera").objectReferenceValue = camera;
            health.ApplyModifiedPropertiesWithoutUndo();
            player.gameObject.AddComponent<PlayerInventory>();
            player.gameObject.AddComponent<InventoryScreen>();
            BuildGroundMist(player);
        }

        // Такой же HUD, как в StreamerRoomBuilder (прицел + подсказка «[E] ...»).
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

        // ───────────────────────────── Helpers ─────────────────────────────

        private Vector3 World(Vector2 p)
        {
            var world = new Vector3(p.x, 0f, p.y);
            world.y = terrain.SampleHeight(world) + terrain.transform.position.y;
            return world;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static T Load<T>(string assetPath) where T : Object => AssetDatabase.LoadAssetAtPath<T>(assetPath);

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
