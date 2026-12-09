using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    public sealed partial class ForestBuilder
    {
        private const string CabinArt = ArtPath + "/StiltHouse/";
        private const string CabinPrefab = CabinArt + "ForesterHouse.prefab";
        private const string CabinMeshes = CabinArt + "InteriorMeshes.asset";
        // The imported house is on stilts. +Z points towards the stairs.
        private const float FloorLift = 2.01f, Ceiling = 4.38f;
        private const float CabinTurn = -21f;
        private const float BedroomMinX = -4.19f, BedroomMaxX = -0.56f;
        private const float BackWall = -4.14f, Partition = -0.28f, FrontWall = 4.24f;
        private const float LivingMaxX = 2.83f;
        private const float DoorMinZ = 1.815f, DoorMaxZ = 2.992f;
        private const float PassageMinX = -2.91f, PassageMaxX = -1.67f;

        private Vector2 cabinPosition;
        private float cabinYaw;
        private readonly List<Vector2> spur = new();
        private Transform cabin;
        private Material woodInner, woodFloor, woodDark, ironBlack, fireGlow, candleWax;

        private void ChooseCabinSite()
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(path.Count * 0.68f), 1, path.Count - 2);
            Vector2 anchor = path[i];
            Vector2 direction = (path[i + 1] - path[i - 1]).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x);
            if (side.x > 0f) side = -side; // в сторону от поляны с лентой
            cabinPosition = anchor + side * 14f;
            Vector2 toPath = (anchor - cabinPosition).normalized;
            cabinYaw = Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg;
            spur.Clear();
            spur.Add(anchor);
            spur.Add(cabinPosition + toPath * (5.2f));
        }

        /// <summary>Выравнивает рельеф под домиком (плавно сходит на нет к blendRadius).</summary>
        private void FlattenSite(Vector2 site, float flatRadius, float blendRadius)
        {
            TerrainData data = terrain.terrainData;
            int res = data.heightmapResolution;
            Vector3 size = data.size, origin = terrain.transform.position;
            float target = terrain.SampleHeight(new Vector3(site.x, 0f, site.y)) / size.y;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((site.x - blendRadius - origin.x) / size.x * (res - 1)), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((site.x + blendRadius - origin.x) / size.x * (res - 1)), 0, res - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((site.y - blendRadius - origin.z) / size.z * (res - 1)), 0, res - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((site.y + blendRadius - origin.z) / size.z * (res - 1)), 0, res - 1);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            float[,] heights = data.GetHeights(x0, y0, w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float wx = origin.x + (x0 + x) / (res - 1f) * size.x;
                float wz = origin.z + (y0 + y) / (res - 1f) * size.z;
                float d = Vector2.Distance(new Vector2(wx, wz), site);
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flatRadius, blendRadius, d));
                heights[y, x] = Mathf.Lerp(heights[y, x], target, k);
            }
            data.SetHeights(x0, y0, heights);
        }

        private void BuildCabin(Transform parent)
        {
            parent.position = World(cabinPosition);
            parent.rotation = Quaternion.Euler(0f, cabinYaw, 0f);
            PrefabUtility.InstantiatePrefab(RequireCabinPrefab(), parent);

            for (float x = -6f; x <= 6f; x += 2f)
            for (float z = -6f; z <= 7.5f; z += 2f)
                Reserve(parent.TransformPoint(new Vector3(x, 0f, z)), 2.2f);
        }

        private static GameObject RequireCabinPrefab()
        {
            return Load<GameObject>(CabinPrefab) ??
                throw new InvalidOperationException("Missing forest house prefab. Run DeadSignal/Update Forester House.");
        }

        [MenuItem("DeadSignal/Update Forester House")]
        public static void UpdateForesterHouse()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.isLoaded && scene.isDirty)
                throw new InvalidOperationException("Save your changes to Forest before updating the house.");
            if (!scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            Transform root = Array.Find(scene.GetRootGameObjects(), go => go.name == GeneratedRootName)?.transform.Find("Forester Cabin");
            if (root == null)
                throw new InvalidOperationException("Couldn't find Forester Cabin in Forest.");

            new ForestBuilder(null).SaveForesterHouse();
            GameObject prefab = RequireCabinPrefab();
            // Updating the prefab already refreshes the installed instance.
            if (root.childCount == 1 && PrefabUtility.GetCorrespondingObjectFromSource(root.GetChild(0).gameObject) == prefab)
                return;

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Replace Forester House");
            var old = root.Cast<Transform>().ToArray();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                Undo.RegisterCreatedObjectUndo(instance, "Install Forester House");
                foreach (Transform child in old)
                    Undo.DestroyObjectImmediate(child.gameObject);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Couldn't save Forest.");
                Undo.CollapseUndoOperations(undo);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private void SaveForesterHouse()
        {
            LoadCabinMaterials();
            var model = Load<GameObject>(CabinArt + "StiltHouse.fbx");
            var imported = model.GetComponentsInChildren<MeshFilter>().ToDictionary(mesh => mesh.name);
            Dictionary<string, MeshFilter> furnishings = LoadCabinFurnishings();
            Material props = CabinSurface("CabinFurnishings", "CabinProps", 2048);
            Dictionary<string, Material> exterior = CreateExteriorMaterials(props);
            var house = new GameObject("Stilt House");
            SceneManager.MoveGameObjectToScene(house, SceneManager.GetSceneByPath(ScenePath));
            house.transform.localRotation = Quaternion.Euler(0f, CabinTurn, 0f);
            cabin = house.transform;
            BoxCache.Clear();
            try
            {
                Transform bedroom = Group("Bedroom", cabin);
                Transform living = Group("Living Room", cabin);
                Transform porch = Group("Porch and Yard", cabin);
                BuildCabinRooms(bedroom, living, porch, exterior["Deck"]);
                BuildInterior(bedroom, living, furnishings, props);
                BuildExteriorDressing(porch);
                var (door, distantDoor) = BuildStiltHouseDoor(porch, furnishings, props, imported["DoorLeaf"], exterior);

                MeshRenderer[] bedroomBatches = BakeCabinRoom(bedroom);
                MeshRenderer[] livingBatches = BakeCabinRoom(living);
                BakeCabinRoom(porch);
                PersistUnpackedMeshes(cabin);

                var shell = Group("Exterior", cabin);
                Renderer close = ImportedExteriorPart(shell, imported["Shell_LOD0"], exterior, Vector3.zero);
                Renderer medium = ImportedExteriorPart(shell, imported["Shell_LOD1"], exterior, Vector3.zero);
                Renderer far = ImportedExteriorPart(shell, imported["Shell_LOD2"], exterior, Vector3.zero);
                LODGroup lod = house.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.20f, new[] { close, door }.Concat(bedroomBatches).Concat(livingBatches).ToArray()),
                    new LOD(0.075f, new[] { medium, distantDoor }),
                    new LOD(0.003f, new[] { far, distantDoor }),
                });
                lod.RecalculateBounds();

                PrefabUtility.SaveAsPrefabAsset(house, CabinPrefab, out bool saved);
                if (!saved)
                    throw new InvalidOperationException("Couldn't save the forester house prefab.");
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(CabinMeshes));
                foreach (Material material in exterior.Values)
                    AssetDatabase.SaveAssetIfDirty(material);
                AssetDatabase.SaveAssetIfDirty(props);
                AssetDatabase.SaveAssetIfDirty(woodInner);
                AssetDatabase.SaveAssetIfDirty(woodFloor);
                AssetDatabase.SaveAssetIfDirty(woodDark);
                AssetDatabase.SaveAssetIfDirty(cabinGlass);
            }
            finally
            {
                Object.DestroyImmediate(house);
            }
        }

        private void Lining(Transform room, Vector3 start, Vector3 end, Rect opening)
        {
            Vector3 along = (end - start).normalized;
            float length = Vector3.Distance(start, end);
            float height = Ceiling - FloorLift;
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
            void Planks(float left, float right, float bottom, float top)
            {
                if (right <= left || top <= bottom)
                    return;
                var piece = Block("Wall planks", start + along * ((left + right) * 0.5f) + Vector3.up * ((bottom + top) * 0.5f),
                    new Vector3(right - left, top - bottom, 0.10f), woodInner, parent: room, collider: false);
                piece.transform.localRotation = facing;
            }

            Planks(0f, opening.xMin, 0f, height);
            Planks(opening.xMax, length, 0f, height);
            Planks(opening.xMin, opening.xMax, opening.yMax, height);
        }

        private (Renderer close, Renderer distant) BuildStiltHouseDoor(Transform porch,
            Dictionary<string, MeshFilter> furnishings, Material props, MeshFilter imported,
            Dictionary<string, Material> exterior)
        {
            const float hingeX = -0.441f;
            float width = DoorMaxZ - DoorMinZ;
            float center = (DoorMinZ + DoorMaxZ) * 0.5f;
            var hinge = Group("Door", cabin);
            hinge.localPosition = new Vector3(hingeX, FloorLift, DoorMinZ);
            var door = new SerializedObject(hinge.gameObject.AddComponent<DoorInteractable>());
            door.FindProperty("openAngle").floatValue = -100f;
            door.ApplyModifiedPropertiesWithoutUndo();
            Renderer leaf = ImportedPart(hinge, furnishings["ForesterDoor"], props, Vector3.zero);
            Renderer distanceLeaf = ImportedExteriorPart(hinge, imported, exterior, hinge.localPosition);
            AddBoxCollider(hinge.gameObject, new Vector3(0f, 1.06f, width * 0.5f), new Vector3(0.13f, 2.12f, width - 0.10f));

            Transform note = Group("Door Note", hinge);
            note.SetLocalPositionAndRotation(new Vector3(0.06f, 1.46f, width * 0.65f),
                Quaternion.Euler(0f, 0f, -90f) * Quaternion.Euler(0f, 87f, 0f));
            ImportedPart(note, furnishings["ForesterLetter"], props, Vector3.zero);
            AddBoxCollider(note.gameObject, Vector3.up * 0.02f, new Vector3(0.18f, 0.05f, 0.24f));
            Inspect(note.gameObject, "Прочитать записку",
                new[] { "Записка прибита к двери гвоздём:", "«Если постучат трижды — не открывай. Это не я.»" },
                new[] { "«...Это не я.» Кто — «я»?" });

            foreach (float z in new[] { DoorMinZ, DoorMaxZ })
                Block("Door jamb", new Vector3(hingeX, FloorLift + 1.055f, z),
                    new Vector3(0.29f, 2.11f, 0.09f), woodDark, parent: porch, collider: false);
            Block("Door lintel", new Vector3(hingeX, FloorLift + 2.12f, center),
                new Vector3(0.29f, 0.10f, width + 0.10f), woodDark, parent: porch, collider: false);
            return (leaf, distanceLeaf);
        }

        private static MeshRenderer ImportedPart(Transform parent, MeshFilter source, Material material, Vector3 pivot)
        {
            var part = Group(source.name, parent);
            // Unity's FBX conversion leaves both horizontal axes opposite the in-game layout.
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f);
            part.SetLocalPositionAndRotation(turn * source.transform.position - pivot, turn * source.transform.rotation);
            part.localScale = source.transform.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static MeshRenderer ImportedExteriorPart(Transform parent, MeshFilter source,
            Dictionary<string, Material> finishes, Vector3 pivot)
        {
            Material[] materials = source.GetComponent<MeshRenderer>().sharedMaterials
                .Select(slot => finishes[slot.name]).ToArray();
            var renderer = ImportedPart(parent, source, materials[0], pivot);
            renderer.sharedMaterials = materials;
            return renderer;
        }

        private void LoadCabinMaterials()
        {
            Material M(string name) => Load<Material>(GeneratedPath + "/Materials/" + name + ".mat");
            InventoryItem Item(string name) => Load<InventoryItem>(ItemsPath + "/" + name + ".asset");

            woodInner = CabinBoards("WeatheredInterior", Hex("#D1D1CC"), new Vector2(0.90f, 0.96f));
            woodFloor = CabinBoards("WeatheredFloor", Hex("#AE9F91"), new Vector2(1.05f, 1.24f));
            woodDark = CabinBoards("WeatheredBeams", Hex("#9E9588"), new Vector2(0.91f, 0.73f));
            ironBlack = M("CabinIron");
            fireGlow = M("CabinFireGlow");
            candleWax = M("CabinCandle");
            ribbon = M("ForestRedRibbon");
            bark = M("ForestBark");
            deadWood = M("ForestDeadWood");
            signWood = M("ForestSignWood");
            waterItem = Item("Water");
            foodItem = Item("CannedFood");
            bandageItem = Item("Bandage");
            medkitItem = Item("Medkit");
            batteriesItem = Item("Batteries");
            noteItem = Item("ForesterNote");
        }

        private static Material CabinBoards(string name, Color tint, Vector2 tiling)
        {
            Material material = CabinSurface(name, "CabinBoards", 1024, packedMetallic: false);
            material.SetColor("_BaseColor", tint);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetFloat("_BumpScale", 0.72f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CabinSurface(string materialName, string textureName, int resolution,
            bool packedMetallic = true, string extension = ".png")
        {
            string colorFile = CabinArt + textureName + "_BaseColor" + extension;
            string normalFile = CabinArt + textureName + "_Normal" + extension;
            ConfigureCabinTexture(colorFile, TextureImporterType.Default, true, resolution);
            ConfigureCabinTexture(normalFile, TextureImporterType.NormalMap, false, resolution);
            Material material = CabinLitMaterial(materialName);
            material.SetTexture("_BaseMap", Load<Texture2D>(colorFile));
            material.SetTexture("_BumpMap", Load<Texture2D>(normalFile));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", packedMetallic ? 0.82f : 0.24f);
            if (packedMetallic)
            {
                string maskFile = CabinArt + textureName + "_MetalSmoothness.png";
                ConfigureCabinTexture(maskFile, TextureImporterType.Default, false, resolution);
                material.SetTexture("_MetallicGlossMap", Load<Texture2D>(maskFile));
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CabinLitMaterial(string name)
        {
            string path = CabinArt + name + ".mat";
            Material existing = Load<Material>(path);
            if (existing != null)
                return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Dictionary<string, Material> CreateExteriorMaterials(Material props)
        {
            Material Finish(string materialName, string surface, Color tint, float bump, bool metal = false)
            {
                Material material = CabinSurface(materialName, "Exterior" + surface, 2048, metal, ".jpg");
                material.SetColor("_BaseColor", tint);
                material.SetFloat("_BumpScale", bump);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.doubleSidedGI = true;
                EditorUtility.SetDirty(material);
                return material;
            }

            var siding = Finish("StiltHouse", "Siding", Hex("#D3C9C0"), 0.65f);
            siding.SetTexture("_MetallicGlossMap", null);
            siding.SetTexture("_DetailNormalMap", null);
            siding.SetTexture("_DetailAlbedoMap", null);
            siding.DisableKeyword("_METALLICSPECGLOSSMAP");
            siding.DisableKeyword("_DETAIL_SCALED");
            siding.DisableKeyword("_DETAIL_MULX2");

            var timber = Finish("ExteriorTimber", "Timber", Hex("#FBF0E4"), 0.84f);
            var roof = Finish("ExteriorRoof", "Roof", Hex("#D8C1B5"), 0.62f, metal: true);
            roof.SetFloat("_Smoothness", 0.66f);
            roof.SetTexture("_OcclusionMap", roof.GetTexture("_MetallicGlossMap"));
            roof.SetFloat("_OcclusionStrength", 0.68f);
            roof.EnableKeyword("_OCCLUSIONMAP");

            var deck = Finish("ExteriorDeck", "Siding", Hex("#C8BAAA"), 0.64f);
            deck.SetTextureScale("_BaseMap", new Vector2(0.52f, 0.58f));
            Material linen = CabinLitMaterial("ExteriorLinen");
            linen.CopyPropertiesFromMaterial(props);
            linen.SetColor("_BaseColor", Hex("#B7AE9D"));
            linen.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(linen);

            return new Dictionary<string, Material>
            {
                { "Siding", siding }, { "Timber", timber }, { "Roof", roof }, { "Linen", linen }, { "Deck", deck },
            };
        }

        private static void ConfigureCabinTexture(string path, TextureImporterType type, bool color, int resolution = 2048)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == type && importer.sRGBTexture == color && importer.maxTextureSize == resolution &&
                importer.textureCompression == TextureImporterCompression.CompressedHQ && importer.mipmapEnabled &&
                importer.streamingMipmaps && importer.streamingMipmapsPriority == 1 &&
                importer.filterMode == FilterMode.Trilinear && importer.anisoLevel == 8)
                return;
            importer.textureType = type;
            importer.sRGBTexture = color;
            importer.maxTextureSize = resolution;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.streamingMipmapsPriority = 1;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        private MeshRenderer[] BakeCabinRoom(Transform room)
        {
            var pieces = room.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.sharedMaterial != candleWax && r.sharedMaterial != fireGlow && r.sharedMaterial != cabinGlass &&
                    r.GetComponentInParent<PickupInteractable>() == null).ToArray();
            Transform geometry = Group("Batched geometry", room);
            var renderers = new List<MeshRenderer>();
            foreach (var group in pieces.GroupBy(r => r.sharedMaterial))
            {
                CombineInstance[] sources = group.Select(r => new CombineInstance
                {
                    mesh = r.GetComponent<MeshFilter>().sharedMesh,
                    transform = room.worldToLocalMatrix * r.transform.localToWorldMatrix,
                }).ToArray();
                // Unity renames the main mesh to match its asset file on import.
                string meshName = room.name == "Bedroom" && group.Key == woodFloor
                    ? Path.GetFileNameWithoutExtension(CabinMeshes)
                    : room.name + " " + group.Key.name;
                Mesh existing = FindCabinMesh(meshName);
                Mesh mesh = existing != null ? existing : new Mesh { name = meshName };
                mesh.Clear();
                mesh.indexFormat = sources.Sum(part => part.mesh.vertexCount) > ushort.MaxValue
                    ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.CombineMeshes(sources);
                if (existing == null)
                    mesh = SaveCabinMesh(mesh);
                else
                    EditorUtility.SetDirty(mesh);

                Transform batch = Group(group.Key.name, geometry);
                batch.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = batch.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = group.Key;
                renderers.Add(renderer);
            }

            foreach (MeshRenderer piece in pieces)
            {
                GameObject prop = piece.gameObject;
                Object.DestroyImmediate(prop.GetComponent<MeshFilter>());
                Object.DestroyImmediate(piece);
                if (prop.transform.childCount == 0 && prop.GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(prop);
            }

            return renderers.ToArray();
        }

        private static Mesh FindCabinMesh(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(CabinMeshes).OfType<Mesh>().FirstOrDefault(mesh => mesh.name == name);

        private static void PersistUnpackedMeshes(Transform root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (AssetDatabase.Contains(filter.sharedMesh))
                    continue;
                var mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = AnimationUtility.CalculateTransformPath(filter.transform, root);
                filter.sharedMesh = SaveCabinMesh(mesh);
            }
        }

        private static Mesh SaveCabinMesh(Mesh mesh)
        {
            var existing = FindCabinMesh(mesh.name);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                return existing;
            }
            if (AssetDatabase.LoadMainAssetAtPath(CabinMeshes) == null)
                AssetDatabase.CreateAsset(mesh, CabinMeshes);
            else
                AssetDatabase.AddObjectToAsset(mesh, CabinMeshes);
            return mesh;
        }

        private void WarmLight(Transform parent, string name, Vector3 localPosition, Color color, float intensity, float range,
            LightShadows shadows, float flickerSpeed, float flickerAmount, Renderer emissive, float dropout = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            if (flickerSpeed <= 0f) return;
            var flicker = new SerializedObject(go.AddComponent<FlickerLight>());
            flicker.FindProperty("speed").floatValue = flickerSpeed;
            flicker.FindProperty("amount").floatValue = flickerAmount;
            flicker.FindProperty("dropoutChance").floatValue = dropout;
            flicker.FindProperty("emissiveRenderer").objectReferenceValue = emissive;
            flicker.FindProperty("emissionColor").colorValue = color;
            flicker.ApplyModifiedPropertiesWithoutUndo();
        }

        private void BuildExteriorDressing(Transform porch)
        {
            // Фонарь у двери — тусклый, болезненно мигает.
            var lantern = Group("Porch Lantern", porch);
            lantern.localPosition = new Vector3(-0.15f, FloorLift + 1.92f, 1.46f);
            Block("Hook", new Vector3(-0.16f, 0.12f, 0f), new Vector3(0.25f, 0.04f, 0.04f), ironBlack, parent: lantern, collider: false);
            foreach (float y in new[] { -0.117f, 0.117f })
                Block("Lantern cap", new Vector3(0f, y, 0f), new Vector3(0.17f, 0.045f, 0.17f), ironBlack, parent: lantern, collider: false);
            foreach (float x in new[] { -0.073f, 0.073f })
            foreach (float z in new[] { -0.073f, 0.073f })
                Block("Lantern bar", new Vector3(x, 0f, z), new Vector3(0.018f, 0.22f, 0.018f), ironBlack, parent: lantern, collider: false);
            GameObject flame = Block("Flame", Vector3.zero, new Vector3(0.075f, 0.15f, 0.075f), candleWax, parent: lantern, collider: false);
            WarmLight(lantern, "Lantern Light", new Vector3(0f, 0f, 0.15f), Hex("#D8C27A"), 1.75f, 7f, LightShadows.None, 11f, 0.45f, flame.GetComponent<Renderer>(), dropout: 0.35f);

            // Красная лента на столбе крыльца — та же, что на мёртвом дереве.
            Block("Ribbon", new Vector3(0.995f, FloorLift + 0.86f, 4.195f), new Vector3(0.218f, 0.05f, 0.218f), ribbon, parent: porch, collider: false);
            Block("Ribbon Tail", new Vector3(0.94f, FloorLift + 0.68f, 4.30f), new Vector3(0.04f, 0.32f, 0.01f), ribbon, parent: porch, collider: false);

            // Поленница с колодой у стены.
            var woodpile = Group("Woodpile", porch);
            woodpile.localPosition = new Vector3(-4.83f, 0f, -1.82f);
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 5 - row; i++)
            {
                var log = Primitive(PrimitiveType.Cylinder, woodpile, "Log", new Vector3(0f, 0.12f + row * 0.21f, -0.45f + i * 0.22f + row * 0.11f),
                    new Vector3(0.22f, 0.35f, 0.22f), bark, false);
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            AddBoxCollider(woodpile.gameObject, new Vector3(0f, 0.35f, 0f), new Vector3(0.75f, 0.7f, 1.2f));
            Primitive(PrimitiveType.Cylinder, woodpile, "Chopping Block", new Vector3(0.2f, 0.25f, 1.3f), new Vector3(0.5f, 0.25f, 0.5f), bark, true);
            BuildAxe(woodpile);

            // Фигура из веток у угла дома.
            var totem = Group("Stick Figure", porch);
            totem.localPosition = new Vector3(3.47f, 0f, 4.25f);
            totem.localRotation = Quaternion.Euler(0f, 25f, 0f);
            Primitive(PrimitiveType.Cylinder, totem, "Spine", new Vector3(0f, 0.9f, 0f), new Vector3(0.05f, 0.9f, 0.05f), deadWood, true);
            var arms = Primitive(PrimitiveType.Cylinder, totem, "Arms", new Vector3(0f, 1.35f, 0f), new Vector3(0.035f, 0.45f, 0.035f), deadWood, false);
            arms.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float a in new[] { -18f, 18f })
            {
                var leg = Primitive(PrimitiveType.Cylinder, totem, "Leg", new Vector3(a * 0.008f, 0.35f, 0f), new Vector3(0.035f, 0.38f, 0.035f), deadWood, false);
                leg.transform.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            Primitive(PrimitiveType.Sphere, totem, "Head", new Vector3(0f, 1.9f, 0f), new Vector3(0.22f, 0.26f, 0.22f), deadWood, false);
            Primitive(PrimitiveType.Cylinder, totem, "Binding", new Vector3(0f, 1.35f, 0f), new Vector3(0.09f, 0.04f, 0.09f), ribbon, false);
            Inspect(totem.gameObject, "Осмотреть фигуру",
                new[] { "Кто-то связал из веток человечка.", "Без лица. Зато с красной лентой на шее." },
                new[] { "Он... повернулся? Нет. Показалось." });
        }

        private void BuildAxe(Transform woodpile)
        {
            var axe = new GameObject("Axe").transform;
            axe.SetParent(woodpile, false);
            axe.localPosition = new Vector3(0.2f, 0.52f, 1.3f);
            axe.localRotation = Quaternion.Euler(0f, 30f, -28f);
            Block("Head", new Vector3(0f, 0.02f, 0f), new Vector3(0.18f, 0.1f, 0.03f), ironBlack, parent: axe, collider: false);
            Block("Handle", new Vector3(-0.06f, 0.33f, 0f), new Vector3(0.035f, 0.62f, 0.03f), signWood, parent: axe, collider: false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
        }

        private static readonly Dictionary<Vector3Int, Mesh> BoxCache = new();

        /// <summary>Брусок с UV в метрах (текстура досок не растягивается) и BoxCollider.</summary>
        private GameObject Block(string name, Vector3 localPosition, Vector3 size, Material material, Transform parent = null,
            bool collider = true, bool render = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : cabin, false);
            go.transform.localPosition = localPosition;
            if (render)
            {
                go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
            }
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static Mesh BoxMesh(Vector3 size)
        {
            var key = new Vector3Int(Mathf.RoundToInt(size.x * 1000f), Mathf.RoundToInt(size.y * 1000f), Mathf.RoundToInt(size.z * 1000f));
            if (BoxCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => new Vector3(x * h.x, y * h.y, z * h.z);
            Mesh mesh = ConvexMesh("Box", new[]
            {
                new[] { P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1) },
                new[] { P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1) },
                new[] { P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1) },
                new[] { P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1) },
                new[] { P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1) },
                new[] { P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1) },
            }, 1.2f);
            BoxCache[key] = mesh;
            return mesh;
        }

        /// <summary>Выпуклая сетка из граней-многоугольников. UV — планарная проекция в метрах / tile.</summary>
        private static Mesh ConvexMesh(string name, Vector3[][] faces, float tile)
        {
            Vector3 centroid = Vector3.zero;
            int count = 0;
            foreach (Vector3[] face in faces)
            foreach (Vector3 v in face) { centroid += v; count++; }
            centroid /= count;

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            foreach (Vector3[] face in faces)
            {
                Vector3 faceCenter = Vector3.zero;
                foreach (Vector3 v in face) faceCenter += v;
                faceCenter /= face.Length;
                Vector3 normal = Vector3.Cross(face[1] - face[0], face[2] - face[0]).normalized;
                bool flip = Vector3.Dot(normal, faceCenter - centroid) < 0f;
                if (flip) normal = -normal;

                Vector3 abs = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                int start = vertices.Count;
                foreach (Vector3 v in face)
                {
                    vertices.Add(v);
                    Vector2 uv = abs.x >= abs.y && abs.x >= abs.z ? new Vector2(v.z, v.y)
                        : abs.y >= abs.z ? new Vector2(v.x, v.z)
                        : new Vector2(v.x, v.y);
                    uvs.Add(uv / tile);
                }
                for (int i = 1; i < face.Length - 1; i++)
                {
                    if (flip) { triangles.Add(start); triangles.Add(start + i + 1); triangles.Add(start + i); }
                    else { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Hash01(int n)
        {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        private static Texture2D SaveTexture(string name, Color[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string assetPath = GeneratedPath + "/Textures/" + name + ".png";
            File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        /// <summary>Нормал-карта из карты высот (тайлится).</summary>
        private static Texture2D SaveNormal(string name, float[] height, int size, float strength)
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = height[y * size + (x - 1 + size) % size], r = height[y * size + (x + 1) % size];
                float d = height[((y - 1 + size) % size) * size + x], u = height[((y + 1) % size) * size + x];
                Vector3 n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                pixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            Texture2D texture = SaveTexture(name, pixels, size);
            string assetPath = AssetDatabase.GetAssetPath(texture);
            return NormalMap(assetPath);
        }
    }
}
