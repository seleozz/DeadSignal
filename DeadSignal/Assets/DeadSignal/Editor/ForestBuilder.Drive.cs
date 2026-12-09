using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    // Сцена «Drive»: ночная лесовозная дорога ~2.6 км, ели стеной вдоль обочин, машина героя с салоном,
    // брошенная машина с аварийкой, фигура у дороги, шлагбаум и начало тропы в лес.
    public sealed partial class ForestBuilder
    {
        private const string DriveScenePath = Root + "/Scenes/Drive.unity";
        private const float DriveRouteLength = 2650f, DriveStep = 4f, DriveRoadHalf = 3.4f;
        private const float AbandonedCarAt = 900f, FigureAt = 1750f;
        // Повороты чередуются. Подходы к брошенной машине, фигуре и шлагбауму оставлены прямыми.
        private static readonly (float Start, float End, float Degrees)[] DriveBends =
        {
            (72f, 224f, 46f), (252f, 432f, -74f), (462f, 612f, 66f), (650f, 818f, -62f),
            (978f, 1144f, 68f), (1172f, 1364f, -80f), (1392f, 1532f, 53f), (1560f, 1708f, -57f),
            (1830f, 1986f, 63f), (2020f, 2188f, -66f), (2220f, 2392f, 69f), (2416f, 2504f, -26f)
        };

        private DriveRoute driveRoute;
        private Material carPaint, carPaintRust, carBlack, carChrome, carGlass, carTire, carLamp, carTail, carSeat, carDash, carGauge,
            carScreen, carCarpet, signBlue, signRed, signWhite, figureBlack, figureEyes, reflector, hazardOrange;

        [MenuItem("DeadSignal/Build Drive Location")]
        public static void BuildDriveMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (Load<GameObject>(PrefabPath + "/Spruce1.prefab") == null)
            {
                EditorUtility.DisplayDialog("DeadSignal", "Сначала собери лес (DeadSignal → Build Forest Location): для дороги нужны ели и кусты из него.", "OK");
                return;
            }

            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DriveScenePath) != null
                ? EditorSceneManager.OpenScene(DriveScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string folder in new[] { GeneratedPath + "/Materials", GeneratedPath + "/Meshes", GeneratedPath + "/Textures" })
                EnsureFolder(folder);

            try
            {
                new ForestBuilder(null).RunDrive(scene);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, DriveScenePath))
                throw new System.InvalidOperationException("Unable to save " + DriveScenePath);
            AssetDatabase.SaveAssets();
            EnsureBuildScenes();
            Debug.Log("[ForestBuilder] Дорога собрана: " + DriveScenePath);
        }

        private void RunDrive(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);
            occupied.Clear();
            var world = new GameObject("Drive (Generated)").transform;

            EditorUtility.DisplayProgressBar("DeadSignal", "Дорога...", 0.1f);
            CreateMaterials();
            CreateDriveMaterials();
            BuildRoute(world);
            BuildDriveGround(world);

            float stop = DriveRouteLength - 70f;
            Transform trail = BuildRoadEnd(world, stop);
            BuildRoadPosts(world, stop);
            BuildStartSign(world);
            GameObject abandoned = BuildAbandonedCar(world);
            GameObject figure = BuildFigure(world);

            EditorUtility.DisplayProgressBar("DeadSignal", "Ели вдоль дороги...", 0.35f);
            ScatterAlongRoad(world);

            EditorUtility.DisplayProgressBar("DeadSignal", "Машина...", 0.85f);
            CarController car = BuildPlayerCar(world);
            SetupDriveLighting(world);

            var director = new GameObject("Drive Director").AddComponent<DriveDirector>();
            director.transform.SetParent(world, false);
            var data = new SerializedObject(director);
            data.FindProperty("car").objectReferenceValue = car;
            data.FindProperty("roadsideFigure").objectReferenceValue = figure;
            data.FindProperty("figureDistance").floatValue = FigureAt;
            data.FindProperty("abandonedCarDistance").floatValue = AbandonedCarAt;
            data.FindProperty("trailStart").objectReferenceValue = trail;
            data.FindProperty("donationStyle").objectReferenceValue =
                Load<Streaming.NorthwellSkin>(Root + "/Prefabs/Streaming/Northwell/NorthwellStyle.asset");
            data.ApplyModifiedPropertiesWithoutUndo();
            _ = abandoned;
        }

        // ───────────────────────────── Маршрут и земля ─────────────────────────────

        private void BuildRoute(Transform world)
        {
            var go = new GameObject("Route");
            go.transform.SetParent(world, false);
            driveRoute = go.AddComponent<DriveRoute>();
            driveRoute.SetPoints(CreateDriveRoutePoints(), DriveRoadHalf, DriveRouteLength - 70f);
        }

        internal static List<Vector3> CreateDriveRoutePoints()
        {
            var points = new List<Vector3>();
            Vector2 p = Vector2.zero;
            float endHeight = 0f;
            for (float s = 0f; s <= DriveRouteLength + 0.01f; s += DriveStep)
            {
                float h = (Mathf.PerlinNoise(s * 0.0025f, 3.1f) - 0.5f) * 16f + (Mathf.PerlinNoise(s * 0.011f, 7.7f) - 0.5f) * 2.5f;
                float ending = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DriveRouteLength - 260f, DriveRouteLength - 120f, s));
                if (ending <= 0f) endHeight = h;
                h = Mathf.Lerp(h, endHeight, ending);
                points.Add(new Vector3(p.x, h, p.y));

                float heading = 0f;
                foreach (var bend in DriveBends)
                    heading += Mathf.SmoothStep(0f, bend.Degrees, Mathf.InverseLerp(bend.Start, bend.End, s + DriveStep * 0.5f));
                heading *= Mathf.Deg2Rad;
                p += new Vector2(Mathf.Sin(heading), Mathf.Cos(heading)) * DriveStep;
            }
            return points;
        }

        private Vector3 RoadPoint(float s, float d) => driveRoute.Point(s) + driveRoute.Right(s) * d;

        /// <summary>Высота земли поперёк дороги: обочина → кювет → подъём к лесу с холмиками.</summary>
        private float GroundHeight(float s, float d)
        {
            float baseY = driveRoute.Point(s).y;
            float ad = Mathf.Abs(d);
            float shoulder = DriveRoadHalf + 0.9f, ditch = DriveRoadHalf + 2.4f;
            if (ad <= DriveRoadHalf) return baseY - 0.12f;
            if (ad <= shoulder) return baseY - 0.05f;
            Vector3 w = RoadPoint(s, d);
            float hills = (Mathf.PerlinNoise(w.x * 0.03f + 50f, w.z * 0.03f + 50f) - 0.5f) * 4f * Mathf.Clamp01((ad - ditch) / 25f);
            if (ad <= ditch) return baseY - 0.05f - 0.45f * Mathf.Sin(Mathf.PI * (ad - shoulder) / (ditch - shoulder));
            return baseY - 0.05f + (ad - ditch) * 0.06f + hills;
        }

        private void BuildDriveGround(Transform world)
        {
            float[] columns = { -75f, -50f, -32f, -20f, -13f, -9f, -7f, -5.8f, -5.0f, -4.3f, -3.6f, 0f, 3.6f, 4.3f, 5.0f, 5.8f, 7f, 9f, 13f, 20f, 32f, 50f, 75f };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var roadVertices = new List<Vector3>();
            var roadUvs = new List<Vector2>();
            var roadTriangles = new List<int>();
            int rows = 0;
            for (float s = 0f; s <= DriveRouteLength + 0.01f; s += DriveStep, rows++)
            {
                foreach (float d in columns)
                {
                    Vector3 v = RoadPoint(s, d);
                    v.y = GroundHeight(s, d);
                    vertices.Add(v);
                    uvs.Add(new Vector2(v.x, v.z) / 3f);
                }
                float y = driveRoute.Point(s).y;
                foreach (float d in new[] { -DriveRoadHalf, 0f, DriveRoadHalf })
                {
                    Vector3 v = RoadPoint(s, d);
                    v.y = y + (d == 0f ? 0.05f : 0.0f);
                    roadVertices.Add(v);
                    roadUvs.Add(new Vector2(d / (DriveRoadHalf * 2f) + 0.5f, s / 8f));
                }
            }
            int c = columns.Length;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int i = 0; i < c - 1; i++)
                {
                    int a = r * c + i, b = a + c;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
                for (int i = 0; i < 2; i++)
                {
                    int a = r * 3 + i, b = a + 3;
                    roadTriangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            var (floorTex, floorN) = ForestFloorTexture("DriveGround", Hex("#3A2F22"), Hex("#5A4A34"), Hex("#1E1912"), 7, true);
            Material ground = MaterialAsset("DriveGround", Color.white, floorTex, floorN, 0.05f);
            Texture2D roadTex = AsphaltTexture("DriveAsphalt");
            // Мелкий рельеф остаётся в цветовой текстуре: нормал-карта даёт пятна при скользящем свете фар.
            Material asphalt = MaterialAsset("DriveAsphalt", Color.white, roadTex, smoothness: 0.18f);

            MeshObject(world, "Ground", vertices, uvs, triangles, ground);
            MeshObject(world, "Road", roadVertices, roadUvs, roadTriangles, asphalt);
        }

        private static void MeshObject(Transform parent, string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Material material)
        {
            var mesh = new Mesh { name = "Drive" + name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
        }

        /// <summary>Старый асфальт: шум, заплатки, трещины, стёртая разметка; края крошатся в грунт.</summary>
        private static Texture2D AsphaltTexture(string name)
        {
            const int size = 512;
            var albedo = new Color[size * size];
            Color baseColor = Hex("#2C2C2A"), patch = Hex("#1F1F1E"), line = Hex("#8A8676"), dirt = Hex("#3A3024");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float fine = TileNoise(x * 64f / size, y * 64f / size, 64, 61);
                float mid = TileNoise(x * 8f / size, y * 8f / size, 8, 62);
                Color c = baseColor * (0.8f + fine * 0.4f);
                float patchMask = Mathf.SmoothStep(0.62f, 0.68f, TileNoise(x * 4f / size, y * 4f / size, 4, 63));
                c = Color.Lerp(c, patch * (0.9f + fine * 0.2f), patchMask);
                float crack = Mathf.Abs(TileNoise(x * 16f / size, y * 16f / size, 16, 64) - 0.5f);
                bool isCrack = crack < 0.012f && mid > 0.45f;
                float wear = TileNoise(x * 32f / size, y * 32f / size, 32, 65);
                if (Mathf.Abs(u - 0.5f) < 0.012f && v < 0.375f && wear < 0.62f) c = Color.Lerp(c, line, 0.75f);
                if (Mathf.Abs(u - 0.07f) < 0.008f || Mathf.Abs(u - 0.93f) < 0.008f) if (wear < 0.45f) c = Color.Lerp(c, line, 0.55f);
                float edge = Mathf.Min(u, 1f - u);
                float crumble = edge < 0.05f + mid * 0.04f ? 1f : 0f;
                c = Color.Lerp(c, dirt * (0.8f + fine * 0.4f), crumble);
                if (isCrack) c *= 0.35f;
                albedo[y * size + x] = c;
            }
            return SaveTexture(name, albedo, size);
        }

        // ───────────────────────────── Растительность ─────────────────────────────

        private void ScatterAlongRoad(Transform world)
        {
            var trees = new List<GameObject>();
            for (int i = 1; i <= 5; i++) AddIfExists(trees, "Spruce" + i, 2);
            AddIfExists(trees, "DeadSpruce1", 1);
            AddIfExists(trees, "DeadSpruce2", 1);
            AddIfExists(trees, "Tree1", 1);
            var bushes = new List<GameObject>();
            for (int i = 1; i <= 4; i++) AddIfExists(bushes, "LeafBush" + i, 1);
            var grass = new List<GameObject>();
            AddIfExists(grass, "GrassClump", 3);
            AddIfExists(grass, "GrassClumpDry", 2);
            AddIfExists(grass, "FernClump", 1);

            Transform treeGroup = Group("Trees", world), bushGroup = Group("Bushes", world), grassGroup = Group("Roadside Grass", world);
            Place(treeGroup, trees, 6200, 3.1f, 7.8f, 62f, 1.4f, 0.8f, 1.3f, 3f);
            Place(treeGroup, trees, 1600, 3.0f, 7.5f, 12f, 1f, 0.8f, 1.2f, 2f); // плотная «стена» у дороги
            Place(treeGroup, trees, 500, 2.6f, 9f, 40f, 1f, 0.25f, 0.5f, 3f);  // подрост
            Place(bushGroup, bushes, 2800, 1.5f, 5.6f, 40f, 1.3f, 0.6f, 1.4f, 0f);

            // Трава у обочин: каждая кочка в обёртке с LOD — дальше ~35 м не рисуется.
            for (int i = 0; i < 2600; i++)
            {
                float s = Range(0f, DriveRouteLength);
                float d = (rng.NextDouble() < 0.5 ? -1f : 1f) * Range(DriveRoadHalf + 0.95f, DriveRoadHalf + 4.5f);
                Vector3 p = RoadPoint(s, d);
                p.y = GroundHeight(s, d);
                var wrapper = new GameObject("Tuft");
                wrapper.transform.SetParent(grassGroup, false);
                wrapper.transform.position = p;
                var tuft = (GameObject)PrefabUtility.InstantiatePrefab(grass[rng.Next(grass.Count)], wrapper.transform);
                tuft.transform.localPosition = Vector3.zero;
                tuft.transform.localRotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
                tuft.transform.localScale = Vector3.one * Range(0.9f, 1.5f);
                var lod = wrapper.AddComponent<LODGroup>();
                Renderer[] renderers = wrapper.GetComponentsInChildren<Renderer>();
                lod.SetLODs(new[] { new LOD(0.5f, renderers) });
                lod.RecalculateBounds();
                lod.SetLODs(new[] { new LOD(ScreenHeightAt(lod.size, 35f), renderers) });
            }
        }

        private static void AddIfExists(List<GameObject> list, string prefab, int weight)
        {
            var asset = Load<GameObject>(PrefabPath + "/" + prefab + ".prefab");
            if (asset == null) return;
            for (int i = 0; i < weight; i++) list.Add(asset);
        }

        private void Place(Transform parent, List<GameObject> prefabs, int target, float spacing, float minD, float maxD, float bias,
            float minScale, float maxScale, float maxTilt)
        {
            if (prefabs.Count == 0) return;
            int placed = 0;
            for (int attempt = 0; attempt < target * 6 && placed < target; attempt++)
            {
                float s = Range(-20f, DriveRouteLength + 20f);
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float d = side * Mathf.Lerp(minD, maxD, Mathf.Pow((float)rng.NextDouble(), bias));
                Vector3 p = RoadPoint(Mathf.Clamp(s, 0f, DriveRouteLength), d) + driveRoute.FlatForward(Mathf.Clamp(s, 0f, DriveRouteLength)) * Mathf.Min(0f, s);
                if (!IsFree(p, spacing)) continue;
                p.y = GroundHeight(Mathf.Clamp(s, 0f, DriveRouteLength), d);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[rng.Next(prefabs.Count)], parent);
                instance.transform.SetPositionAndRotation(p + Vector3.down * 0.1f,
                    Quaternion.Euler(Range(-maxTilt, maxTilt), Range(0f, 360f), Range(-maxTilt, maxTilt)));
                instance.transform.localScale = Vector3.one * Range(minScale, maxScale);
                Reserve(p, spacing * 0.5f);
                placed++;
            }
            Debug.Log($"[ForestBuilder] Drive {parent.name}: +{placed}");
        }

        // ───────────────────────────── Объекты у дороги ─────────────────────────────

        private Transform BuildRoadEnd(Transform world, float stop)
        {
            var end = Group("Road End", world);
            float s = stop + 10f;
            Vector3 center = RoadPoint(s, 0f);
            Quaternion facing = Quaternion.LookRotation(driveRoute.FlatForward(s));
            end.SetPositionAndRotation(center, facing);

            // Шлагбаум: столбы + полосатая стрела.
            foreach (float x in new[] { -DriveRoadHalf - 0.6f, DriveRoadHalf + 0.6f })
                Primitive(PrimitiveType.Cube, end, "Barrier Post", new Vector3(x, 0.55f, 0f), new Vector3(0.18f, 1.1f, 0.18f), metal, true);
            for (int i = 0; i < 10; i++)
            {
                var segment = Primitive(PrimitiveType.Cylinder, end, "Barrier Pole", new Vector3(-DriveRoadHalf - 0.3f + (i + 0.5f) * ((DriveRoadHalf + 0.3f) * 2f / 10f), 1.0f, 0f),
                    new Vector3(0.09f, (DriveRoadHalf + 0.3f) / 10f, 0.09f), i % 2 == 0 ? signRed : signWhite, false);
                segment.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            var block = new GameObject("Barrier Collider");
            block.transform.SetParent(end, false);
            block.AddComponent<BoxCollider>().size = new Vector3(DriveRoadHalf * 2f + 1.5f, 2f, 0.4f);

            // Знак «въезд запрещён» и табличка.
            var sign = Group("No Entry Sign", end);
            sign.localPosition = new Vector3(DriveRoadHalf + 1.4f, 0f, -0.5f);
            Primitive(PrimitiveType.Cylinder, sign, "Pole", new Vector3(0f, 1.1f, 0f), new Vector3(0.06f, 1.1f, 0.06f), metal, false);
            var disc = Primitive(PrimitiveType.Cylinder, sign, "Disc", new Vector3(0f, 2.2f, -0.04f), new Vector3(0.62f, 0.012f, 0.62f), signRed, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Primitive(PrimitiveType.Cube, sign, "Bar", new Vector3(0f, 2.2f, -0.06f), new Vector3(0.44f, 0.1f, 0.01f), signWhite, false);
            Sign3D(sign, new Vector3(0f, 1.55f, -0.06f), new Vector2(0.9f, 0.35f), signWhite, "ЗАПОВЕДНАЯ ЗОНА", Color.black);

            // Начало тропы слева от шлагбаума.
            var trail = new GameObject("Trail Start").transform;
            trail.SetParent(world, false);
            trail.position = RoadPoint(stop + 6f, -(DriveRoadHalf + 9f));
            trail.position = new Vector3(trail.position.x, GroundHeight(stop + 6f, -(DriveRoadHalf + 9f)), trail.position.z);
            for (float t = 0f; t <= 30f; t += 2f)
                Reserve(Vector3.Lerp(RoadPoint(stop, -DriveRoadHalf), trail.position + (trail.position - RoadPoint(stop, -DriveRoadHalf)).normalized * 20f, t / 30f), 2.6f);
            for (float t = -30f; t <= 40f; t += 3f) Reserve(RoadPoint(stop + t, 0f), DriveRoadHalf + 2.5f);
            // Старый указатель у тропы.
            var marker = Group("Trail Marker", world);
            marker.position = trail.position + driveRoute.FlatForward(stop) * 1.2f;
            marker.rotation = Quaternion.LookRotation(-driveRoute.Right(stop));
            Primitive(PrimitiveType.Cube, marker, "Post", new Vector3(0f, 0.75f, 0f), new Vector3(0.1f, 1.5f, 0.1f), signWood, false);
            var board = Primitive(PrimitiveType.Cube, marker, "Board", new Vector3(0.25f, 1.3f, 0f), new Vector3(0.7f, 0.2f, 0.04f), signWood, false);
            board.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            Primitive(PrimitiveType.Cube, marker, "Ribbon", new Vector3(0f, 1.0f, 0f), new Vector3(0.14f, 0.05f, 0.14f), ribbon, false);
            return trail;
        }

        private void BuildRoadPosts(Transform world, float stop)
        {
            var posts = Group("Road Posts", world);
            for (float s = 25f; s < stop; s += 45f)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    float d = side * (DriveRoadHalf + 1.25f);
                    var post = new GameObject("Post").transform;
                    post.SetParent(posts, false);
                    Vector3 p = RoadPoint(s, d);
                    post.SetPositionAndRotation(new Vector3(p.x, GroundHeight(s, d), p.z), Quaternion.LookRotation(driveRoute.FlatForward(s)) * Quaternion.Euler(Range(-4f, 4f), 0f, Range(-4f, 4f)));
                    Primitive(PrimitiveType.Cube, post, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(0.1f, 1f, 0.1f), signWhite, false);
                    Primitive(PrimitiveType.Cube, post, "Band", new Vector3(0f, 0.82f, 0f), new Vector3(0.105f, 0.16f, 0.105f), carBlack, false);
                    Primitive(PrimitiveType.Cube, post, "Reflector", new Vector3(0f, 0.82f, -0.055f), new Vector3(0.05f, 0.1f, 0.01f), reflector, false);
                    AddCullLod(post.gameObject, 0.01f);
                }
            }
        }

        private void BuildStartSign(Transform world)
        {
            var sign = Group("Start Sign", world);
            Vector3 p = RoadPoint(40f, DriveRoadHalf + 1.8f);
            sign.SetPositionAndRotation(new Vector3(p.x, GroundHeight(40f, DriveRoadHalf + 1.8f), p.z), Quaternion.LookRotation(-driveRoute.FlatForward(40f)));
            foreach (float x in new[] { -0.7f, 0.7f })
                Primitive(PrimitiveType.Cylinder, sign, "Pole", new Vector3(x, 1.2f, 0f), new Vector3(0.07f, 1.2f, 0.07f), metal, false);
            Primitive(PrimitiveType.Cube, sign, "Board", new Vector3(0f, 2.15f, 0f), new Vector3(2f, 0.9f, 0.04f), signBlue, false);
            Sign3D(sign, new Vector3(0f, 2.15f, -0.025f), new Vector2(1.85f, 0.8f), null, "ЛЕСОВОЗНАЯ ДОРОГА\n<size=70%>Заповедник  3 км</size>", Color.white);
            // Ржавчина и дыры от дроби.
            for (int i = 0; i < 9; i++)
                Primitive(PrimitiveType.Sphere, sign, "Hole", new Vector3(Range(-0.8f, 0.8f), Range(1.8f, 2.5f), -0.025f), Vector3.one * 0.03f, carBlack, false);
        }

        /// <summary>Надпись на табличке (TextMeshPro 3D, если есть шрифт WakeFont как TMP-ассет).</summary>
        private static void Sign3D(Transform parent, Vector3 localPosition, Vector2 size, Material board, string text, Color color)
        {
            if (board != null)
                Primitive(PrimitiveType.Cube, parent, "Plate", localPosition + new Vector3(0f, 0f, 0.015f), new Vector3(size.x, size.y, 0.02f), board, false);
            var font = Resources.Load<TMP_FontAsset>("WakeFont");
            if (font == null) return;
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition + new Vector3(0f, 0f, -0.005f);
            var label = go.AddComponent<TextMeshPro>();
            label.font = font;
            label.text = text;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.5f;
            label.fontSizeMax = 4f;
            label.rectTransform.sizeDelta = size * 0.92f;
        }

        private GameObject BuildAbandonedCar(Transform world)
        {
            float d = DriveRoadHalf + 1.9f;
            var root = Group("Abandoned Car", world);
            Vector3 p = RoadPoint(AbandonedCarAt, d);
            root.SetPositionAndRotation(new Vector3(p.x, GroundHeight(AbandonedCarAt, d) - 0.05f, p.z),
                Quaternion.LookRotation(driveRoute.FlatForward(AbandonedCarAt)) * Quaternion.Euler(-2f, 14f, 3f));
            CarParts parts = BuildCarBody(root, "Body", carPaintRust, interior: false);
            // Открытая водительская дверь.
            if (parts.Door != null) parts.Door.localRotation = Quaternion.Euler(0f, 55f, 0f);
            var blinker = root.gameObject.AddComponent<Blinker>();
            var data = new SerializedObject(blinker);
            SetArray(data.FindProperty("lights"), parts.HazardLights);
            SetArray(data.FindProperty("glows"), parts.Hazards);
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (Light light in parts.Headlights) if (light != null) Object.DestroyImmediate(light.gameObject);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.7f, 0f);
            box.size = new Vector3(1.7f, 1.4f, 4.2f);
            Reserve(root.position, 4f);
            return root.gameObject;
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>Высокая худая фигура у дороги — видна в свете фар, исчезает, когда подъезжаешь.</summary>
        private GameObject BuildFigure(Transform world)
        {
            float d = DriveRoadHalf + 6.5f;
            var root = Group("Roadside Figure", world);
            Vector3 p = RoadPoint(FigureAt, d);
            root.SetPositionAndRotation(new Vector3(p.x, GroundHeight(FigureAt, d), p.z), Quaternion.LookRotation(-driveRoute.Right(FigureAt) - driveRoute.FlatForward(FigureAt) * 0.6f));
            Primitive(PrimitiveType.Capsule, root, "Body", new Vector3(0f, 1.15f, 0f), new Vector3(0.36f, 0.62f, 0.26f), figureBlack, false);
            Primitive(PrimitiveType.Sphere, root, "Head", new Vector3(0f, 2.02f, 0.02f), new Vector3(0.24f, 0.3f, 0.24f), figureBlack, false);
            foreach (float x in new[] { -0.24f, 0.24f })
            {
                var arm = Primitive(PrimitiveType.Capsule, root, "Arm", new Vector3(x, 1.05f, 0f), new Vector3(0.08f, 0.62f, 0.08f), figureBlack, false);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, x > 0 ? 4f : -4f);
                Primitive(PrimitiveType.Capsule, root, "Leg", new Vector3(x * 0.45f, 0.32f, 0f), new Vector3(0.11f, 0.4f, 0.11f), figureBlack, false);
            }
            foreach (float x in new[] { -0.05f, 0.05f })
                Primitive(PrimitiveType.Sphere, root, "Eye", new Vector3(x, 2.05f, 0.12f), Vector3.one * 0.022f, figureEyes, false);
            Reserve(root.position, 1.6f);
            return root.gameObject;
        }

        // ───────────────────────────── Машина ─────────────────────────────

        private struct CarParts
        {
            public Transform Steering, Door;
            public Transform[] Wheels;
            public Light[] Headlights, HazardLights;
            public Renderer[] Hazards;
        }

        private CarController BuildPlayerCar(Transform world)
        {
            var root = new GameObject("Player Car").transform;
            root.SetParent(world, false);
            root.SetPositionAndRotation(driveRoute.Point(8f), Quaternion.LookRotation(driveRoute.FlatForward(8f)));
            CarParts parts = BuildCarBody(root, "Body", carPaint, interior: true);

            var eye = new GameObject("Driver Eye").transform;
            eye.SetParent(root, false);
            eye.localPosition = new Vector3(-0.36f, 1.26f, -0.25f);
            var camera = eye.gameObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            eye.gameObject.tag = "MainCamera";
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 150f;
            camera.fieldOfView = 68f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            eye.gameObject.AddComponent<AudioListener>();

            var controller = root.gameObject.AddComponent<CarController>();
            var data = new SerializedObject(controller);
            data.FindProperty("route").objectReferenceValue = driveRoute;
            data.FindProperty("eye").objectReferenceValue = eye;
            data.FindProperty("steeringWheel").objectReferenceValue = parts.Steering;
            data.FindProperty("driverDoor").objectReferenceValue = parts.Door;
            SetArray(data.FindProperty("wheels"), parts.Wheels);
            SetArray(data.FindProperty("headlights"), parts.Headlights);
            data.ApplyModifiedPropertiesWithoutUndo();
            ApplyPlayerSedan(controller);
            return controller;
        }

        internal static bool ApplyPlayerSedan(CarController controller)
        {
            const string sedanPath = Root + "/Art/DriveSedan/DriveSedan.prefab";
            var prefab = Load<GameObject>(sedanPath);
            if (prefab == null) return false;

            Transform body = controller.transform.Find("Body");
            Transform existing = body.Find(prefab.name);
            var sedan = existing != null ? existing.gameObject : (GameObject)PrefabUtility.InstantiatePrefab(prefab, body);
            var data = new SerializedObject(controller);
            var wheels = new[] { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
            SetArray(data.FindProperty("wheels"), System.Array.ConvertAll(wheels, sedan.transform.Find));
            data.FindProperty("wheelRadius").floatValue = 0.346f;
            data.FindProperty("steeringWheel").objectReferenceValue = sedan.transform.Find("Steering Column/Steering");
            data.FindProperty("driverDoor").objectReferenceValue = sedan.transform.Find("Door");
            data.ApplyModifiedPropertiesWithoutUndo();
            controller.Eye.localPosition = new Vector3(-0.475f, 1.245f, -0.13f);

            Transform phone = body.Find("Phone");
            phone.localPosition = new Vector3(0.13f, 1.02f, 0.61f);
            foreach (Light light in body.GetComponentsInChildren<Light>())
            {
                if (light.name == "Headlight")
                    light.transform.localPosition = new Vector3(Mathf.Sign(light.transform.localPosition.x) * 0.71f, 0.73f, 2.48f);
                else if (light.name == "Tail Glow")
                {
                    light.transform.localPosition = new Vector3(0f, 0.24f, -2.94f);
                    light.intensity = 0.35f;
                    light.range = 2.5f;
                }
            }
            for (int i = body.childCount - 1; i >= 0; i--)
            {
                Transform child = body.GetChild(i);
                if (child == sedan.transform || child == phone || child.name == "Headlight" || child.name == "Tail Glow")
                    continue;
                Object.DestroyImmediate(child.gameObject);
            }
            return true;
        }

        private static Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material, Vector3? euler = null)
        {
            var go = Primitive(PrimitiveType.Cube, parent, name, position, size, material, false);
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            return go.transform;
        }

        /// <summary>Тонкая балка/панель между двумя точками (стойки, стёкла).</summary>
        private static Transform Beam(Transform parent, string name, Vector3 a, Vector3 b, float width, float thickness, Material material)
        {
            var go = Primitive(PrimitiveType.Cube, parent, name, (a + b) * 0.5f, Vector3.one, material, false);
            Vector3 dir = b - a;
            go.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.Cross(dir, Vector3.right).normalized);
            go.transform.localScale = new Vector3(width, thickness, dir.magnitude);
            return go.transform;
        }

        private CarParts BuildCarBody(Transform root, string name, Material paint, bool interior)
        {
            var body = new GameObject(name).transform;
            body.SetParent(root, false);
            var parts = new CarParts();
            var hazards = new List<Renderer>();
            var hazardLights = new List<Light>();

            // Кузов.
            Box(body, "Lower", new Vector3(0f, 0.62f, 0.02f), new Vector3(1.64f, 0.5f, 4.1f), paint);
            Box(body, "Sill", new Vector3(0f, 0.36f, 0f), new Vector3(1.58f, 0.12f, 2.5f), carBlack);
            Box(body, "Hood", new Vector3(0f, 0.9f, 1.42f), new Vector3(1.58f, 0.08f, 1.25f), paint, new Vector3(3f, 0f, 0f));
            Box(body, "Trunk", new Vector3(0f, 0.9f, -1.62f), new Vector3(1.58f, 0.08f, 0.86f), paint);
            Box(body, "Front Bumper", new Vector3(0f, 0.45f, 2.1f), new Vector3(1.7f, 0.16f, 0.14f), carChrome);
            Box(body, "Rear Bumper", new Vector3(0f, 0.45f, -2.1f), new Vector3(1.7f, 0.16f, 0.14f), carChrome);
            Box(body, "Grille", new Vector3(0f, 0.68f, 2.075f), new Vector3(0.9f, 0.2f, 0.04f), carBlack);
            Box(body, "Plate", new Vector3(0f, 0.47f, 2.18f), new Vector3(0.52f, 0.11f, 0.01f), signWhite);
            foreach (int side in new[] { -1, 1 })
            {
                var lamp = Primitive(PrimitiveType.Cylinder, body, "Headlamp", new Vector3(side * 0.58f, 0.68f, 2.075f), new Vector3(0.22f, 0.02f, 0.22f), carLamp, false);
                lamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var tail = Box(body, "Taillight", new Vector3(side * 0.6f, 0.72f, -2.075f), new Vector3(0.3f, 0.14f, 0.03f), carTail);
                var indicator = Box(body, "Indicator", new Vector3(side * 0.78f, 0.6f, 2.07f), new Vector3(0.1f, 0.06f, 0.03f), hazardOrange);
                hazards.Add(indicator.GetComponent<Renderer>());
                hazards.Add(Box(body, "Indicator Rear", new Vector3(side * 0.78f, 0.6f, -2.075f), new Vector3(0.1f, 0.06f, 0.03f), hazardOrange).GetComponent<Renderer>());
                var blink = new GameObject("Hazard Light").AddComponent<Light>();
                blink.transform.SetParent(body, false);
                blink.transform.localPosition = new Vector3(side * 0.8f, 0.6f, side > 0 ? 2.3f : -2.3f);
                blink.type = LightType.Point;
                blink.color = new Color(1f, 0.55f, 0.1f);
                blink.intensity = 3f;
                blink.range = 4f;
                hazardLights.Add(blink);
                Box(body, "Mirror", new Vector3(side * 0.9f, 1.0f, 0.62f), new Vector3(0.12f, 0.09f, 0.05f), carBlack);
                foreach (float z in new[] { 0.66f, -0.32f, -1.05f })
                    Box(body, "Seam", new Vector3(side * 0.821f, 0.66f, z), new Vector3(0.005f, 0.46f, 0.012f), carBlack);
            }
            foreach (Light l in hazardLights) l.enabled = !interior;

            // Крыша, стойки, стёкла.
            Box(body, "Roof", new Vector3(0f, 1.39f, -0.3f), new Vector3(1.36f, 0.06f, 1.55f), paint);
            foreach (int side in new[] { -1, 1 })
            {
                Beam(body, "A Pillar", new Vector3(side * 0.7f, 0.9f, 0.74f), new Vector3(side * 0.66f, 1.38f, 0.47f), 0.06f, 0.07f, paint);
                Beam(body, "B Pillar", new Vector3(side * 0.71f, 0.9f, -0.32f), new Vector3(side * 0.68f, 1.38f, -0.32f), 0.08f, 0.07f, paint);
                Beam(body, "C Pillar", new Vector3(side * 0.7f, 0.9f, -1.1f), new Vector3(side * 0.66f, 1.38f, -0.84f), 0.14f, 0.07f, paint);
                if (side > 0 || !interior)
                    Box(body, "Front Side Glass", new Vector3(side * 0.69f, 1.14f, 0.18f), new Vector3(0.015f, 0.44f, 0.9f), carGlass);
                Box(body, "Rear Side Glass", new Vector3(side * 0.69f, 1.14f, -0.7f), new Vector3(0.015f, 0.44f, 0.7f), carGlass);
            }
            Beam(body, "Windshield", new Vector3(0f, 0.9f, 0.74f), new Vector3(0f, 1.38f, 0.47f), 1.34f, 0.012f, carGlass);
            Beam(body, "Rear Glass", new Vector3(0f, 0.9f, -1.1f), new Vector3(0f, 1.38f, -0.84f), 1.3f, 0.012f, carGlass);

            // Водительская дверь (петли спереди) — открывается в катсцене.
            var door = new GameObject("Driver Door").transform;
            door.SetParent(body, false);
            door.localPosition = new Vector3(-0.83f, 0f, 0.66f);
            Box(door, "Panel", new Vector3(0f, 0.62f, -0.49f), new Vector3(0.04f, 0.5f, 0.98f), paint);
            Box(door, "Glass", new Vector3(0.12f, 1.14f, -0.48f), new Vector3(0.012f, 0.44f, 0.9f), carGlass);
            Box(door, "Frame Top", new Vector3(0.14f, 1.37f, -0.48f), new Vector3(0.03f, 0.03f, 0.96f), carBlack);
            Box(door, "Handle", new Vector3(-0.03f, 0.78f, -0.85f), new Vector3(0.02f, 0.03f, 0.14f), carChrome);
            if (interior) Box(door, "Inner Panel", new Vector3(0.05f, 0.7f, -0.49f), new Vector3(0.03f, 0.42f, 0.94f), carSeat);
            parts.Door = door;

            // Колёса.
            var wheels = new List<Transform>();
            foreach (float z in new[] { 1.3f, -1.3f })
            foreach (int side in new[] { -1, 1 })
            {
                var wheel = new GameObject("Wheel").transform;
                wheel.SetParent(body, false);
                wheel.localPosition = new Vector3(side * 0.73f, 0.31f, z);
                wheel.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Primitive(PrimitiveType.Cylinder, wheel, "Tire", Vector3.zero, new Vector3(0.62f, 0.1f, 0.62f), carTire, false);
                Primitive(PrimitiveType.Cylinder, wheel, "Hub", Vector3.zero, new Vector3(0.34f, 0.105f, 0.34f), carChrome, false);
                for (int b = 0; b < 4; b++)
                    Primitive(PrimitiveType.Cube, wheel, "Bolt", new Vector3(Mathf.Cos(b * Mathf.PI / 2f) * 0.08f, 0.11f * side, Mathf.Sin(b * Mathf.PI / 2f) * 0.08f), Vector3.one * 0.025f, carBlack, false);
                wheels.Add(wheel);
            }
            parts.Wheels = wheels.ToArray();

            // Фары.
            var headlights = new List<Light>();
            foreach (int side in new[] { -1, 1 })
            {
                var light = new GameObject("Headlight").AddComponent<Light>();
                light.transform.SetParent(body, false);
                light.transform.localPosition = new Vector3(side * 0.58f, 0.7f, 2.2f);
                light.transform.localRotation = Quaternion.Euler(5f, side * 3f, 0f);
                light.type = LightType.Spot;
                light.color = new Color(1f, 0.93f, 0.8f);
                light.intensity = 260f;
                light.range = 75f;
                light.spotAngle = 68f;
                light.innerSpotAngle = 28f;
                light.shadows = side < 0 ? LightShadows.Soft : LightShadows.None;
                headlights.Add(light);
            }
            var rearGlow = new GameObject("Tail Glow").AddComponent<Light>();
            rearGlow.transform.SetParent(body, false);
            rearGlow.transform.localPosition = new Vector3(0f, 0.75f, -2.4f);
            rearGlow.type = LightType.Point;
            rearGlow.color = new Color(1f, 0.1f, 0.08f);
            rearGlow.intensity = 1.5f;
            rearGlow.range = 4f;
            parts.Headlights = headlights.ToArray();
            parts.Hazards = hazards.ToArray();
            parts.HazardLights = hazardLights.ToArray();

            if (interior) BuildCarInterior(body, ref parts);
            else
            {
                Box(body, "Seats", new Vector3(0f, 0.7f, -0.4f), new Vector3(1.3f, 0.5f, 1.4f), carSeat);
                Box(body, "Dash", new Vector3(0f, 0.98f, 0.62f), new Vector3(1.5f, 0.22f, 0.4f), carDash);
            }
            return parts;
        }

        private void BuildCarInterior(Transform body, ref CarParts parts)
        {
            Box(body, "Floor", new Vector3(0f, 0.42f, -0.2f), new Vector3(1.5f, 0.04f, 2.6f), carCarpet);
            Box(body, "Dashboard", new Vector3(0f, 0.87f, 0.64f), new Vector3(1.52f, 0.22f, 0.42f), carDash);
            Box(body, "Dash Top", new Vector3(0f, 0.985f, 0.6f), new Vector3(1.5f, 0.03f, 0.36f), carDash, new Vector3(-8f, 0f, 0f));
            Box(body, "Cluster Hood", new Vector3(-0.36f, 1.02f, 0.46f), new Vector3(0.46f, 0.03f, 0.14f), carDash);
            Box(body, "Cluster", new Vector3(-0.36f, 0.95f, 0.435f), new Vector3(0.42f, 0.15f, 0.02f), carBlack);
            foreach (float x in new[] { -0.47f, -0.25f })
            {
                var gauge = Primitive(PrimitiveType.Cylinder, body, "Gauge", new Vector3(x, 0.95f, 0.424f), new Vector3(0.12f, 0.004f, 0.12f), carGauge, false);
                gauge.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Box(body, "Needle", new Vector3(x + 0.015f, 0.96f, 0.42f), new Vector3(0.05f, 0.005f, 0.003f), signRed, new Vector3(0f, 0f, 35f));
            }
            Box(body, "Radio", new Vector3(0f, 0.88f, 0.43f), new Vector3(0.26f, 0.08f, 0.02f), carBlack);
            Box(body, "Radio Display", new Vector3(0f, 0.89f, 0.418f), new Vector3(0.12f, 0.025f, 0.002f), carGauge);

            // Руль: наклонная колонка + обод из сегментов.
            Beam(body, "Column", new Vector3(-0.36f, 0.84f, 0.6f), new Vector3(-0.36f, 0.91f, 0.36f), 0.06f, 0.06f, carBlack);
            var pivot = new GameObject("Steering Pivot").transform;
            pivot.SetParent(body, false);
            pivot.localPosition = new Vector3(-0.36f, 0.93f, 0.3f);
            pivot.localRotation = Quaternion.Euler(25f, 0f, 0f);
            var spin = new GameObject("Steering Wheel").transform;
            spin.SetParent(pivot, false);
            const int segments = 18;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var seg = Box(spin, "Rim", new Vector3(Mathf.Cos(a) * 0.17f, Mathf.Sin(a) * 0.17f, 0f), new Vector3(0.062f, 0.022f, 0.026f), carBlack);
                seg.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
            }
            foreach (float angle in new[] { 0f, 180f, 270f })
            {
                float a = angle * Mathf.Deg2Rad;
                var spoke = Box(spin, "Spoke", new Vector3(Mathf.Cos(a) * 0.09f, Mathf.Sin(a) * 0.09f, 0.01f), new Vector3(0.18f, 0.03f, 0.015f), carBlack);
                spoke.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            var hub = Primitive(PrimitiveType.Cylinder, spin, "Hub", new Vector3(0f, 0f, 0.015f), new Vector3(0.09f, 0.02f, 0.09f), carDash, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            parts.Steering = spin;

            // Сиденья.
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                Box(body, "Seat", new Vector3(x, 0.6f, -0.38f), new Vector3(0.5f, 0.14f, 0.52f), carSeat);
                Box(body, "Seat Back", new Vector3(x, 0.95f, -0.68f), new Vector3(0.5f, 0.68f, 0.12f), carSeat, new Vector3(-12f, 0f, 0f));
                Box(body, "Headrest", new Vector3(x, 1.36f, -0.76f), new Vector3(0.26f, 0.16f, 0.08f), carSeat, new Vector3(-12f, 0f, 0f));
            }
            Box(body, "Rear Seat", new Vector3(0f, 0.62f, -1.2f), new Vector3(1.36f, 0.16f, 0.48f), carSeat);
            Box(body, "Rear Back", new Vector3(0f, 0.95f, -1.45f), new Vector3(1.36f, 0.6f, 0.12f), carSeat, new Vector3(-14f, 0f, 0f));
            Box(body, "Console", new Vector3(0f, 0.56f, 0.2f), new Vector3(0.2f, 0.2f, 0.62f), carDash);
            Beam(body, "Gear Stick", new Vector3(0f, 0.66f, 0.25f), new Vector3(0f, 0.86f, 0.2f), 0.02f, 0.02f, carBlack);
            Primitive(PrimitiveType.Sphere, body, "Gear Knob", new Vector3(0f, 0.87f, 0.2f), Vector3.one * 0.05f, carBlack, false);
            Box(body, "Headliner", new Vector3(0f, 1.355f, -0.3f), new Vector3(1.3f, 0.02f, 1.5f), carSeat);
            Box(body, "Rear Mirror", new Vector3(0f, 1.3f, 0.48f), new Vector3(0.24f, 0.07f, 0.02f), carBlack);
            Box(body, "Right Trim", new Vector3(0.79f, 0.72f, -0.2f), new Vector3(0.04f, 0.42f, 2.0f), carSeat);
            Box(body, "Left Rear Trim", new Vector3(-0.79f, 0.72f, -0.72f), new Vector3(0.04f, 0.42f, 0.8f), carSeat);
            // Ёлочка-ароматизатор на зеркале.
            Box(body, "Air Freshener", new Vector3(0.02f, 1.2f, 0.47f), new Vector3(0.05f, 0.08f, 0.004f), signRed);

            // Телефон в держателе — им и ведётся стрим.
            var phone = new GameObject("Phone").transform;
            phone.SetParent(body, false);
            phone.localPosition = new Vector3(0.1f, 1.0f, 0.5f);
            phone.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Box(phone, "Holder", new Vector3(0f, -0.06f, 0.01f), new Vector3(0.03f, 0.08f, 0.02f), carBlack);
            Box(phone, "Case", Vector3.zero, new Vector3(0.08f, 0.155f, 0.012f), carBlack);
            Box(phone, "Screen", new Vector3(0f, 0f, -0.007f), new Vector3(0.07f, 0.14f, 0.002f), carScreen);
            Box(phone, "Rec", new Vector3(-0.022f, 0.055f, -0.009f), new Vector3(0.01f, 0.01f, 0.002f), carTail);

        }

        // ───────────────────────────── Материалы и свет ─────────────────────────────

        private void CreateDriveMaterials()
        {
            carPaint = MaterialAsset("CarPaint", Hex("#2C3A34"), smoothness: 0.55f, metallic: 0.25f);
            carPaintRust = MaterialAsset("CarPaintRust", Hex("#5A4A3A"), smoothness: 0.2f, metallic: 0.1f);
            carBlack = MaterialAsset("CarBlack", Hex("#141516"), smoothness: 0.3f);
            carChrome = MaterialAsset("CarChrome", Hex("#9A9C9E"), smoothness: 0.8f, metallic: 0.9f);
            carGlass = Transparent(MaterialAsset("CarGlass", new Color(0.05f, 0.07f, 0.08f, 0.12f), smoothness: 0.95f));
            carTire = MaterialAsset("CarTire", Hex("#121212"), smoothness: 0.1f);
            carLamp = Emissive(MaterialAsset("CarHeadlamp", Hex("#E8E4D8"), smoothness: 0.9f), Hex("#FFF2D8") * 2.5f);
            carTail = Emissive(MaterialAsset("CarTaillight", Hex("#5A0E0C"), smoothness: 0.7f), Hex("#FF2A1A") * 1.2f);
            carSeat = MaterialAsset("CarSeat", Hex("#2A2622"), smoothness: 0.05f);
            carDash = MaterialAsset("CarDash", Hex("#1D1C1B"), smoothness: 0.25f);
            carCarpet = MaterialAsset("CarCarpet", Hex("#161514"), smoothness: 0.02f);
            carGauge = Emissive(MaterialAsset("CarGauge", Hex("#0E1A10"), smoothness: 0.5f), Hex("#7CFF9A") * 0.25f);
            carScreen = Emissive(MaterialAsset("CarPhoneScreen", Hex("#101418"), smoothness: 0.9f), Hex("#9FB8D8") * 0.35f);
            signBlue = MaterialAsset("SignBlue", Hex("#1E3A6E"), smoothness: 0.35f, metallic: 0.2f);
            signRed = MaterialAsset("SignRed", Hex("#A31B16"), smoothness: 0.35f);
            signWhite = MaterialAsset("SignWhite", Hex("#C8C6BE"), smoothness: 0.3f);
            figureBlack = MaterialAsset("FigureBlack", Hex("#040404"), smoothness: 0f);
            figureEyes = Emissive(MaterialAsset("FigureEyes", Hex("#C8C2B0"), smoothness: 0.2f), Hex("#D8D2C0") * 0.5f);
            reflector = Emissive(MaterialAsset("RoadReflector", Hex("#B86A14"), smoothness: 0.9f), Hex("#FF8A1A") * 0.35f);
            hazardOrange = Emissive(MaterialAsset("CarHazard", Hex("#8A4A0A"), smoothness: 0.7f), Hex("#FF8A10") * 3f);
        }

        private static Material Emissive(Material material, Color emission)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Transparent(Material material)
        {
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

        private void SetupDriveLighting(Transform world)
        {
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(world, false);
            moon.type = LightType.Directional;
            moon.transform.rotation = Quaternion.Euler(38f, -140f, 0f);
            moon.color = Hex("#7E93B8");
            moon.intensity = 0.13f;
            moon.shadows = LightShadows.None;

            RenderSettings.sun = moon;
            RenderSettings.skybox = NightSkyMaterial(-moon.transform.forward);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#10151C");
            RenderSettings.ambientEquatorColor = Hex("#090C10");
            RenderSettings.ambientGroundColor = Hex("#040505");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.15f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.024f;
            RenderSettings.fogColor = FogColor;

            AddDriveVolume(world, "Night Post Processing", "ForestNightVolume", 1f);
            AddDriveVolume(world, "Drive Bloom", "DriveBloomVolume", 2f);
        }

        private static void AddDriveVolume(Transform world, string name, string profileName, float priority)
        {
            var profile = Load<VolumeProfile>(GeneratedPath + "/" + profileName + ".asset");
            if (profile == null) return;

            var volume = new GameObject(name).AddComponent<Volume>();
            volume.transform.SetParent(world, false);
            volume.isGlobal = true;
            volume.priority = priority;
            volume.sharedProfile = profile;
        }
    }
}
