using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    // Домик лесничего: снаружи — серые доски, заколоченное окно, мигающий фонарь;
    // внутри — тёплое дерево, печка, кровать (сон), стол, полки, припасы.
    public sealed partial class ForestBuilder
    {
        // Размеры домика (метры). Локальные оси: +Z — фасад с дверью, X — ширина.
        private const float CabinWidth = 5.2f, CabinDepth = 4.4f, WallHeight = 2.55f, FloorLift = 0.45f;
        private const float OuterThickness = 0.12f, LiningThickness = 0.05f, RoofRise = 1.35f;

        private Vector2 cabinPosition;
        private float cabinYaw;
        private readonly List<Vector2> spur = new();
        private Transform cabin;

        private Material woodOuter, woodInner, woodFloor, woodDark, roofShingles, stone, quilt, linen, rug, ironBlack,
            glassWarm, fireGlow, candleWax, clothWhite, bookRed, bookGreen, bookBrown, jarGlass;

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
            spur.Add(cabinPosition + toPath * (CabinDepth * 0.5f + 2.4f));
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
            CreateCabinMaterials();
            cabin = parent;
            cabin.position = World(cabinPosition);
            cabin.rotation = Quaternion.Euler(0f, cabinYaw, 0f);

            // Зарезервировать площадку, чтобы деревья/кусты не выросли в доме.
            for (float x = -6f; x <= 6f; x += 2f)
            for (float z = -6f; z <= 7.5f; z += 2f)
                Reserve(cabin.TransformPoint(new Vector3(x, 0f, z)), 2.2f);

            BuildFoundation();
            BuildWalls();
            BuildRoof();
            BuildPorch();
            BuildDoor();
            BuildWindows();
            BuildInterior();
            BuildExteriorDressing();
        }

        // ───────────────────────────── Shell ─────────────────────────────

        private void BuildFoundation()
        {
            float hw = CabinWidth * 0.5f + OuterThickness, hd = CabinDepth * 0.5f + OuterThickness;
            foreach (float x in new[] { -hw + 0.2f, 0f, hw - 0.2f })
            foreach (float z in new[] { -hd + 0.2f, hd - 0.2f })
                Block("Pier", new Vector3(x, FloorLift * 0.5f - 0.15f, z), new Vector3(0.45f, FloorLift + 0.3f, 0.45f), stone, collider: false);
            // Тёмная «юбка» под полом, чтобы не просвечивало.
            Block("Skirt", new Vector3(0f, FloorLift * 0.5f - 0.1f, 0f), new Vector3(hw * 2f - 0.3f, FloorLift + 0.2f, hd * 2f - 0.3f), woodDark);
            Block("Floor", new Vector3(0f, FloorLift - 0.06f, 0f), new Vector3(CabinWidth + OuterThickness * 2f, 0.12f, CabinDepth + OuterThickness * 2f), woodFloor);
        }

        private void BuildWalls()
        {
            var front = new List<Vector4> { new Vector4(-1.0f, 1.0f, 0f, 2.05f), new Vector4(1.35f, 0.95f, 0.95f, 1.85f) };
            var back = new List<Vector4> { new Vector4(0.2f, 1.0f, 1.0f, 1.8f) };
            var left = new List<Vector4> { new Vector4(-0.9f, 0.8f, 1.05f, 1.75f) };
            var right = new List<Vector4>();

            float hw = CabinWidth * 0.5f, hd = CabinDepth * 0.5f;
            // Наружная обшивка (длиннее — перекрывает углы).
            Wall("Front Outer", new Vector3(0f, 0f, hd + OuterThickness * 0.5f), 0f, CabinWidth + OuterThickness * 2f, OuterThickness, front, woodOuter);
            Wall("Back Outer", new Vector3(0f, 0f, -hd - OuterThickness * 0.5f), 180f, CabinWidth + OuterThickness * 2f, OuterThickness, Mirror(back), woodOuter);
            Wall("Left Outer", new Vector3(-hw - OuterThickness * 0.5f, 0f, 0f), -90f, CabinDepth, OuterThickness, left, woodOuter);
            Wall("Right Outer", new Vector3(hw + OuterThickness * 0.5f, 0f, 0f), 90f, CabinDepth, OuterThickness, Mirror(right), woodOuter);
            // Внутренняя тёплая обшивка.
            Wall("Front Lining", new Vector3(0f, 0f, hd - LiningThickness * 0.5f), 0f, CabinWidth, LiningThickness, front, woodInner);
            Wall("Back Lining", new Vector3(0f, 0f, -hd + LiningThickness * 0.5f), 180f, CabinWidth, LiningThickness, Mirror(back), woodInner);
            Wall("Left Lining", new Vector3(-hw + LiningThickness * 0.5f, 0f, 0f), -90f, CabinDepth - LiningThickness * 2f, LiningThickness, left, woodInner);
            Wall("Right Lining", new Vector3(hw - LiningThickness * 0.5f, 0f, 0f), 90f, CabinDepth - LiningThickness * 2f, LiningThickness, Mirror(right), woodInner);

            // Угловые брусья и нижний венец.
            foreach (float x in new[] { -hw - 0.06f, hw + 0.06f })
            foreach (float z in new[] { -hd - 0.06f, hd + 0.06f })
                Block("Corner Post", new Vector3(x, FloorLift + WallHeight * 0.5f, z), new Vector3(0.2f, WallHeight + 0.05f, 0.2f), woodDark, collider: false);
            Block("Sill Front", new Vector3(0f, FloorLift + 0.08f, hd + 0.14f), new Vector3(CabinWidth + 0.5f, 0.16f, 0.1f), woodDark, collider: false);
            Block("Sill Back", new Vector3(0f, FloorLift + 0.08f, -hd - 0.14f), new Vector3(CabinWidth + 0.5f, 0.16f, 0.1f), woodDark, collider: false);
        }

        private static List<Vector4> Mirror(List<Vector4> openings)
        {
            var result = new List<Vector4>();
            foreach (Vector4 o in openings) result.Add(new Vector4(-o.x, o.y, o.z, o.w));
            return result;
        }

        /// <summary>Стена с проёмами. openings: (центр по длине, ширина, низ, верх) от уровня пола.</summary>
        private void Wall(string name, Vector3 center, float yaw, float length, float thickness, List<Vector4> openings, Material material)
        {
            var wall = new GameObject(name).transform;
            wall.SetParent(cabin, false);
            wall.localPosition = center + Vector3.up * FloorLift;
            wall.localRotation = Quaternion.Euler(0f, yaw, 0f);

            openings.Sort((a, b) => a.x.CompareTo(b.x));
            float cursor = -length * 0.5f;
            void Piece(float u0, float u1, float v0, float v1)
            {
                if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) return;
                Block("Piece", new Vector3((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0f), new Vector3(u1 - u0, v1 - v0, thickness), material, parent: wall);
            }
            foreach (Vector4 o in openings)
            {
                float start = o.x - o.y * 0.5f, end = o.x + o.y * 0.5f;
                Piece(cursor, start, 0f, WallHeight);
                Piece(start, end, 0f, o.z);
                Piece(start, end, o.w, WallHeight);
                cursor = end;
            }
            Piece(cursor, length * 0.5f, 0f, WallHeight);
        }

        private void BuildRoof()
        {
            float top = FloorLift + WallHeight;
            float run = CabinDepth * 0.5f + OuterThickness; // от конька до наружной стены
            float angleRad = Mathf.Atan2(RoofRise, run);
            float angle = angleRad * Mathf.Rad2Deg;
            float slope = (run + 0.5f) / Mathf.Cos(angleRad); // + свес 0.5 м
            float length = CabinWidth + OuterThickness * 2f + 0.9f;

            foreach (int side in new[] { 1, -1 })
            {
                var pivot = new GameObject(side > 0 ? "Roof Front" : "Roof Back").transform;
                pivot.SetParent(cabin, false);
                pivot.localPosition = new Vector3(0f, top + RoofRise, 0f);
                pivot.localRotation = Quaternion.Euler(side * angle, 0f, 0f);
                Block("Shingles", new Vector3(0f, 0.08f, side * slope * 0.5f), new Vector3(length, 0.1f, slope), roofShingles, parent: pivot);
                Block("Ceiling Boards", new Vector3(0f, -0.02f, side * slope * 0.5f), new Vector3(length - 0.6f, 0.06f, slope - 0.4f), woodInner, parent: pivot, collider: false);
            }
            Block("Ridge Beam", new Vector3(0f, top + RoofRise - 0.15f, 0f), new Vector3(CabinWidth + 0.6f, 0.2f, 0.2f), woodDark, collider: false);
            Block("Tie Beam A", new Vector3(-1.2f, top - 0.05f, 0f), new Vector3(0.14f, 0.16f, CabinDepth), woodDark, collider: false);
            Block("Tie Beam B", new Vector3(1.2f, top - 0.05f, 0f), new Vector3(0.14f, 0.16f, CabinDepth), woodDark, collider: false);

            // Фронтоны (треугольники) — снаружи и внутри.
            foreach (float x in new[] { -1f, 1f })
            {
                float outer = x * (CabinWidth * 0.5f + OuterThickness * 0.5f);
                Gable("Gable Outer", new Vector3(outer, top, 0f), CabinDepth * 0.5f + OuterThickness, RoofRise, OuterThickness, woodOuter);
                Gable("Gable Lining", new Vector3(x * (CabinWidth * 0.5f - LiningThickness * 0.5f), top, 0f), CabinDepth * 0.5f, RoofRise - 0.12f, LiningThickness, woodInner);
            }

            // Труба.
            Block("Chimney", new Vector3(CabinWidth * 0.5f - 0.7f, top + RoofRise * 0.6f, -0.9f), new Vector3(0.55f, 1.9f, 0.55f), stone, collider: false);
            Block("Chimney Cap", new Vector3(CabinWidth * 0.5f - 0.7f, top + RoofRise * 0.6f + 0.98f, -0.9f), new Vector3(0.68f, 0.08f, 0.68f), stone, collider: false);
        }

        private void Gable(string name, Vector3 baseCenter, float halfWidth, float rise, float thickness, Material material)
        {
            float t = thickness * 0.5f;
            var a = new Vector3(-t, 0f, -halfWidth);
            var b = new Vector3(-t, 0f, halfWidth);
            var c = new Vector3(-t, rise, 0f);
            var d = new Vector3(t, 0f, -halfWidth);
            var e = new Vector3(t, 0f, halfWidth);
            var f = new Vector3(t, rise, 0f);
            Mesh mesh = ConvexMesh(name, new[]
            {
                new[] { a, b, c }, new[] { d, e, f },
                new[] { a, b, e, d }, new[] { b, c, f, e }, new[] { c, a, d, f },
            }, 1.2f);
            var go = new GameObject(name);
            go.transform.SetParent(cabin, false);
            go.transform.localPosition = baseCenter;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void BuildPorch()
        {
            float hd = CabinDepth * 0.5f + OuterThickness;
            const float depth = 1.7f, width = 3.4f;
            float z = hd + depth * 0.5f;
            Block("Porch Deck", new Vector3(-0.6f, FloorLift - 0.06f, z), new Vector3(width, 0.12f, depth), woodOuter);
            for (int i = 0; i < 3; i++)
            {
                float h = FloorLift - 0.15f * (i + 1);
                Block("Step", new Vector3(-0.6f, h * 0.5f, hd + depth + 0.15f + i * 0.3f), new Vector3(1.4f, Mathf.Max(0.05f, h), 0.3f), woodOuter);
            }
            foreach (float x in new[] { -0.6f - width * 0.5f + 0.1f, -0.6f + width * 0.5f - 0.1f })
            {
                Block("Porch Post", new Vector3(x, FloorLift + 1.12f, hd + depth - 0.1f), new Vector3(0.14f, 2.25f, 0.14f), woodDark);
                Block("Rail", new Vector3(x, FloorLift + 0.85f, hd + depth * 0.5f), new Vector3(0.08f, 0.08f, depth - 0.2f), woodDark, collider: false);
            }
            var porchRoof = new GameObject("Porch Roof").transform;
            porchRoof.SetParent(cabin, false);
            porchRoof.localPosition = new Vector3(-0.6f, FloorLift + 2.32f, hd + depth * 0.5f);
            porchRoof.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Block("Planks", Vector3.zero, new Vector3(width + 0.4f, 0.08f, depth + 0.35f), roofShingles, parent: porchRoof, collider: false);
        }

        private void BuildDoor()
        {
            float hd = CabinDepth * 0.5f + OuterThickness;
            const float doorX = -1.0f, doorWidth = 0.96f, doorHeight = 2.03f;
            var hinge = new GameObject("Door").transform;
            hinge.SetParent(cabin, false);
            hinge.localPosition = new Vector3(doorX - doorWidth * 0.5f + 0.02f, FloorLift, hd - OuterThickness * 0.5f);
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(hinge, false);
            leaf.localPosition = new Vector3(doorWidth * 0.5f - 0.02f, doorHeight * 0.5f, 0f);
            Block("Planks", Vector3.zero, new Vector3(doorWidth - 0.04f, doorHeight - 0.02f, 0.06f), woodOuter, parent: leaf);
            Block("Brace Top", new Vector3(0f, 0.6f, 0.04f), new Vector3(doorWidth - 0.1f, 0.12f, 0.03f), woodDark, parent: leaf, collider: false);
            Block("Brace Bottom", new Vector3(0f, -0.6f, 0.04f), new Vector3(doorWidth - 0.1f, 0.12f, 0.03f), woodDark, parent: leaf, collider: false);
            var diagonal = Block("Brace Diagonal", new Vector3(0f, 0f, 0.04f), new Vector3(0.1f, 1.35f, 0.03f), woodDark, parent: leaf, collider: false);
            diagonal.transform.localRotation = Quaternion.Euler(0f, 0f, 36f);
            Block("Handle Out", new Vector3(doorWidth * 0.38f, -0.02f, 0.07f), new Vector3(0.03f, 0.16f, 0.03f), ironBlack, parent: leaf, collider: false);
            Block("Handle In", new Vector3(doorWidth * 0.38f, -0.02f, -0.07f), new Vector3(0.03f, 0.16f, 0.03f), ironBlack, parent: leaf, collider: false);
            // Царапины снаружи — как будто кто-то скрёбся.
            for (int i = 0; i < 4; i++)
            {
                var scratch = Block("Scratch", new Vector3(-0.15f + i * 0.06f, -0.25f + i * 0.02f, 0.058f), new Vector3(0.012f, 0.55f, 0.004f), woodDark, parent: leaf, collider: false);
                scratch.transform.localRotation = Quaternion.Euler(0f, 0f, 8f + i * 2f);
            }
            // Записка на двери.
            var note = Block("Door Note", new Vector3(0.1f, 0.25f, 0.062f), new Vector3(0.16f, 0.2f, 0.004f), paper, parent: leaf);
            note.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            note.GetComponent<BoxCollider>().size = new Vector3(0.22f, 0.26f, 0.03f);
            Inspect(note, "Прочитать записку",
                new[] { "Записка прибита к двери гвоздём:", "«Если постучат трижды — не открывай. Это не я.»" },
                new[] { "«...Это не я.» Кто — «я»?" });

            var door = new SerializedObject(hinge.gameObject.AddComponent<DoorInteractable>());
            door.FindProperty("openAngle").floatValue = 100f;
            door.ApplyModifiedPropertiesWithoutUndo();

            // Наличник.
            float z = hd + 0.02f;
            Block("Frame Top", new Vector3(doorX, FloorLift + doorHeight + 0.07f, z), new Vector3(doorWidth + 0.24f, 0.14f, 0.1f), woodDark, collider: false);
            Block("Frame L", new Vector3(doorX - doorWidth * 0.5f - 0.06f, FloorLift + doorHeight * 0.5f, z), new Vector3(0.12f, doorHeight, 0.1f), woodDark, collider: false);
            Block("Frame R", new Vector3(doorX + doorWidth * 0.5f + 0.06f, FloorLift + doorHeight * 0.5f, z), new Vector3(0.12f, doorHeight, 0.1f), woodDark, collider: false);
        }

        private void BuildWindows()
        {
            float hd = CabinDepth * 0.5f, hw = CabinWidth * 0.5f;
            // Заднее окно — тёплый свет изнутри виден из леса.
            WindowFrame("Back Window", new Vector3(0.2f, FloorLift + 1.4f, -hd - OuterThickness * 0.5f), 180f, 1.0f, 0.8f, glass: true);
            // Боковое окно над кроватью.
            WindowFrame("Side Window", new Vector3(-hw - OuterThickness * 0.5f, FloorLift + 1.4f, -0.9f), -90f, 0.8f, 0.7f, glass: true);
            // Фасадное окно — разбито и заколочено снаружи.
            Vector3 boarded = new Vector3(1.35f, FloorLift + 1.4f, hd + OuterThickness * 0.5f);
            WindowFrame("Boarded Window", boarded, 0f, 0.95f, 0.9f, glass: false);
            float[] angles = { 12f, -9f, 4f };
            for (int i = 0; i < angles.Length; i++)
            {
                var board = Block("Board", boarded + new Vector3(0f, -0.3f + i * 0.3f, 0.12f), new Vector3(1.25f, 0.16f, 0.035f), woodOuter, collider: false);
                board.transform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
            }
            Block("Darkness", boarded + new Vector3(0f, 0f, -0.02f), new Vector3(0.95f, 0.9f, 0.02f), ironBlack, collider: false);
        }

        private void WindowFrame(string name, Vector3 center, float yaw, float width, float height, bool glass)
        {
            var window = new GameObject(name).transform;
            window.SetParent(cabin, false);
            window.localPosition = center;
            window.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float depth = OuterThickness + 0.1f;
            Block("Top", new Vector3(0f, height * 0.5f + 0.04f, 0.02f), new Vector3(width + 0.16f, 0.08f, depth), woodDark, parent: window, collider: false);
            Block("Sill", new Vector3(0f, -height * 0.5f - 0.04f, 0.05f), new Vector3(width + 0.22f, 0.08f, depth + 0.06f), woodDark, parent: window, collider: false);
            Block("Left", new Vector3(-width * 0.5f - 0.04f, 0f, 0.02f), new Vector3(0.08f, height, depth), woodDark, parent: window, collider: false);
            Block("Right", new Vector3(width * 0.5f + 0.04f, 0f, 0.02f), new Vector3(0.08f, height, depth), woodDark, parent: window, collider: false);
            if (!glass) return;
            Block("Mullion V", Vector3.zero, new Vector3(0.04f, height, 0.05f), woodDark, parent: window, collider: false);
            Block("Mullion H", Vector3.zero, new Vector3(width, 0.04f, 0.05f), woodDark, parent: window, collider: false);
            Block("Glass", Vector3.zero, new Vector3(width, height, 0.015f), glassWarm, parent: window);
        }

        // ───────────────────────────── Interior ─────────────────────────────

        private void BuildInterior()
        {
            float floor = FloorLift;
            float hw = CabinWidth * 0.5f, hd = CabinDepth * 0.5f;

            // Ковёр.
            // Узор растянут на весь ковёр целиком (а не тайлится по метрам), чуть приподнят над полом.
            var rugObject = Block("Rug", new Vector3(0.3f, floor + 0.009f, 0.2f), new Vector3(2.3f, 0.014f, 1.6f), rug, collider: false);
            rugObject.GetComponent<MeshFilter>().sharedMesh = StretchedBox(new Vector3(2.3f, 0.014f, 1.6f));

            // Кровать в дальнем левом углу.
            var bed = Group("Bed", cabin);
            bed.localPosition = new Vector3(-hw + 0.62f, floor, -hd + 1.08f);
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                Block("Head Post", new Vector3(x, 0.55f, -1.0f), new Vector3(0.09f, 1.1f, 0.09f), woodDark, parent: bed, collider: false);
                Block("Foot Post", new Vector3(x, 0.35f, 1.0f), new Vector3(0.09f, 0.7f, 0.09f), woodDark, parent: bed, collider: false);
                Block("Side Rail", new Vector3(x, 0.28f, 0f), new Vector3(0.06f, 0.18f, 1.95f), woodInner, parent: bed, collider: false);
            }
            Block("Headboard", new Vector3(0f, 0.72f, -1.0f), new Vector3(0.95f, 0.5f, 0.05f), woodInner, parent: bed, collider: false);
            Block("Footboard", new Vector3(0f, 0.5f, 1.0f), new Vector3(0.95f, 0.26f, 0.05f), woodInner, parent: bed, collider: false);
            GameObject mattress = Block("Mattress", new Vector3(0f, 0.44f, 0f), new Vector3(0.94f, 0.18f, 1.92f), linen, parent: bed);
            Block("Quilt", new Vector3(0f, 0.54f, 0.3f), new Vector3(1.02f, 0.05f, 1.3f), quilt, parent: bed, collider: false);
            Block("Quilt Fold", new Vector3(0f, 0.57f, -0.33f), new Vector3(1.02f, 0.07f, 0.16f), quilt, parent: bed, collider: false);
            var pillow = Block("Pillow", new Vector3(0f, 0.59f, -0.72f), new Vector3(0.66f, 0.12f, 0.36f), clothWhite, parent: bed, collider: false);
            pillow.transform.localRotation = Quaternion.Euler(6f, 3f, 0f);
            var sleep = new SerializedObject(mattress.AddComponent<SleepInteractable>());
            sleep.ApplyModifiedPropertiesWithoutUndo();
            // Сделать коллайдер кровати по габариту, чтобы было легко навестись.
            var bedCollider = mattress.GetComponent<BoxCollider>();
            bedCollider.size = new Vector3(0.96f, 0.5f, 1.94f);
            bedCollider.center = new Vector3(0f, 0.12f, 0f);

            // Тумбочка с лампой.
            var stand = Group("Nightstand", cabin);
            stand.localPosition = new Vector3(-hw + 1.45f, floor, -hd + 0.35f);
            Block("Body", new Vector3(0f, 0.28f, 0f), new Vector3(0.45f, 0.56f, 0.4f), woodInner, parent: stand);
            Block("Drawer", new Vector3(0f, 0.38f, 0.205f), new Vector3(0.38f, 0.14f, 0.01f), woodDark, parent: stand, collider: false);
            Block("Lamp Base", new Vector3(-0.08f, 0.6f, 0f), new Vector3(0.14f, 0.06f, 0.14f), ironBlack, parent: stand, collider: false);
            GameObject lampGlass = Block("Lamp Glass", new Vector3(-0.08f, 0.73f, 0f), new Vector3(0.11f, 0.2f, 0.11f), candleWax, parent: stand, collider: false);
            WarmLight(stand, "Lamp Light", new Vector3(-0.08f, 0.85f, 0.05f), Hex("#FFB46B"), 1.6f, 6f, LightShadows.Soft, 4f, 0.12f, lampGlass.GetComponent<Renderer>());
            Pickup(stand, stand.TransformPoint(new Vector3(0.1f, 0.56f, 0.02f)), batteriesItem, 1, "", cabinYaw + 20f).transform.SetParent(stand, true);

            // Печка у правой стены.
            var stove = Group("Stove", cabin);
            stove.localPosition = new Vector3(hw - 0.55f, floor, -0.9f);
            Block("Stone Base", new Vector3(0f, 0.03f, 0f), new Vector3(1.0f, 0.06f, 1.0f), stone, parent: stove);
            Block("Body", new Vector3(0f, 0.48f, 0f), new Vector3(0.62f, 0.72f, 0.6f), ironBlack, parent: stove);
            GameObject fireWindow = Block("Fire Window", new Vector3(-0.312f, 0.42f, 0f), new Vector3(0.01f, 0.22f, 0.32f), fireGlow, parent: stove, collider: false);
            Block("Top Plate", new Vector3(0f, 0.86f, 0f), new Vector3(0.7f, 0.04f, 0.66f), ironBlack, parent: stove, collider: false);
            var pipe = Primitive(PrimitiveType.Cylinder, stove, "Pipe", new Vector3(0.05f, 2.0f, 0f), new Vector3(0.16f, 1.15f, 0.16f), ironBlack, false);
            pipe.transform.localPosition = new Vector3(0.05f, 2.0f, 0f);
            WarmLight(stove, "Fire Light", new Vector3(-0.55f, 0.45f, 0f), Hex("#FF7A2E"), 2.4f, 5.5f, LightShadows.Soft, 7f, 0.3f, fireWindow.GetComponent<Renderer>());
            for (int i = 0; i < 6; i++)
            {
                var log = Primitive(PrimitiveType.Cylinder, stove, "Firewood", new Vector3(-0.1f + (i % 3) * 0.13f, 0.07f + (i / 3) * 0.12f, 0.85f),
                    new Vector3(0.11f, 0.22f, 0.11f), bark, false);
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Pickup(stove, stove.TransformPoint(new Vector3(-0.35f, 0f, 0.75f)), waterItem, 2, "", cabinYaw).transform.SetParent(stove, true);

            // Стол со стульями.
            var table = Group("Table", cabin);
            table.localPosition = new Vector3(1.0f, floor, 0.75f);
            Block("Top", new Vector3(0f, 0.74f, 0f), new Vector3(1.2f, 0.05f, 0.78f), woodInner, parent: table);
            foreach (float x in new[] { -0.52f, 0.52f })
            foreach (float z in new[] { -0.32f, 0.32f })
                Block("Leg", new Vector3(x, 0.36f, z), new Vector3(0.06f, 0.72f, 0.06f), woodDark, parent: table, collider: false);
            Chair(table, new Vector3(-0.15f, 0f, -0.62f), 0f);
            Chair(table, new Vector3(0.25f, 0f, 0.65f), 190f);
            Pickup(table, table.TransformPoint(new Vector3(-0.25f, 0.765f, 0.05f)), medkitItem, 1, "Аптечка! Вот это удача.", cabinYaw + 10f).transform.SetParent(table, true);
            Pickup(table, table.TransformPoint(new Vector3(0.32f, 0.765f, -0.1f)), noteItem, 1, "Записка... Почерк неровный, будто писали в темноте.", cabinYaw - 15f).transform.SetParent(table, true);
            Block("Mug", new Vector3(0.45f, 0.82f, 0.2f), new Vector3(0.08f, 0.1f, 0.08f), ironBlack, parent: table, collider: false);
            GameObject candle = Block("Candle", new Vector3(0.05f, 0.82f, 0.25f), new Vector3(0.04f, 0.12f, 0.04f), candleWax, parent: table, collider: false);
            WarmLight(table, "Candle Light", new Vector3(0.05f, 0.95f, 0.25f), Hex("#FFC27A"), 0.7f, 3f, LightShadows.None, 9f, 0.35f, candle.GetComponent<Renderer>());

            // Полки на левой стене.
            var shelves = Group("Shelves", cabin);
            shelves.localPosition = new Vector3(-hw + 0.2f, floor, 1.15f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.9f + i * 0.45f;
                Block("Shelf", new Vector3(0f, y, 0f), new Vector3(0.32f, 0.04f, 1.2f), woodInner, parent: shelves);
                Block("Bracket", new Vector3(-0.1f, y - 0.08f, -0.5f), new Vector3(0.12f, 0.12f, 0.03f), woodDark, parent: shelves, collider: false);
                Block("Bracket", new Vector3(-0.1f, y - 0.08f, 0.5f), new Vector3(0.12f, 0.12f, 0.03f), woodDark, parent: shelves, collider: false);
            }
            Material[] books = { bookRed, bookGreen, bookBrown };
            for (int i = 0; i < 7; i++)
            {
                float h = 0.18f + (i * 37 % 7) * 0.012f;
                var book = Block("Book", new Vector3(0f, 1.35f + 0.02f + h * 0.5f, -0.52f + i * 0.055f), new Vector3(0.2f, h, 0.045f), books[i % 3], parent: shelves, collider: false);
                if (i == 6) book.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            }
            for (int i = 0; i < 4; i++)
                Primitive(PrimitiveType.Cylinder, shelves, "Jar", new Vector3(0f, 0.92f + 0.08f, -0.45f + i * 0.17f), new Vector3(0.11f, 0.08f, 0.11f), jarGlass, false);
            Pickup(shelves, shelves.TransformPoint(new Vector3(0f, 1.82f, 0.2f)), bandageItem, 1, "", cabinYaw + 90f).transform.SetParent(shelves, true);
            Pickup(shelves, shelves.TransformPoint(new Vector3(0f, 1.82f, -0.25f)), foodItem, 2, "", cabinYaw).transform.SetParent(shelves, true);

            // Шкаф в правом переднем углу.
            var cupboard = Group("Cupboard", cabin);
            cupboard.localPosition = new Vector3(hw - 0.35f, floor, hd - 0.75f);
            Block("Body", new Vector3(0f, 0.95f, 0f), new Vector3(0.6f, 1.9f, 1.0f), woodInner, parent: cupboard);
            Block("Seam", new Vector3(-0.305f, 0.95f, 0f), new Vector3(0.01f, 1.7f, 0.015f), woodDark, parent: cupboard, collider: false);
            Block("Knob L", new Vector3(-0.31f, 1.0f, -0.06f), new Vector3(0.03f, 0.05f, 0.03f), ironBlack, parent: cupboard, collider: false);
            Block("Knob R", new Vector3(-0.31f, 1.0f, 0.06f), new Vector3(0.03f, 0.05f, 0.03f), ironBlack, parent: cupboard, collider: false);
            Inspect(cupboard.gameObject, "Открыть шкаф",
                new[] { "Старая куртка, ружейный чехол без ружья...", "И детский рисунок: домик, лес и человечек с телефоном." },
                new[] { "Не хочу больше смотреть на этот рисунок." });

            // Завешенное зеркало и тёплая подсветка общего объёма.
            var mirror = Block("Covered Mirror", new Vector3(0.9f, floor + 1.55f, -hd + 0.05f), new Vector3(0.55f, 0.75f, 0.04f), clothWhite, collider: false);
            Inspect(mirror, "Осмотреть зеркало",
                new[] { "Зеркало завешено простынёй.", "Пусть так и остаётся." },
                new[] { "Нет. Не буду снимать." });
            mirror.AddComponent<BoxCollider>();
            WarmLight(cabin, "Room Fill", new Vector3(0f, floor + 2.3f, 0f), Hex("#FFB070"), 0.45f, 6f, LightShadows.None, 0f, 0f, null);
        }

        private void Chair(Transform parent, Vector3 position, float yaw)
        {
            var chair = Group("Chair", parent);
            chair.localPosition = position;
            chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Block("Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.04f, 0.42f), woodInner, parent: chair);
            foreach (float x in new[] { -0.18f, 0.18f })
            foreach (float z in new[] { -0.18f, 0.18f })
                Block("Leg", new Vector3(x, 0.22f, z), new Vector3(0.04f, 0.45f, 0.04f), woodDark, parent: chair, collider: false);
            Block("Back", new Vector3(0f, 0.75f, -0.19f), new Vector3(0.42f, 0.5f, 0.04f), woodInner, parent: chair, collider: false);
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

        private void BuildExteriorDressing()
        {
            float hd = CabinDepth * 0.5f + OuterThickness;
            // Фонарь у двери — тусклый, болезненно мигает.
            var lantern = Group("Porch Lantern", cabin);
            lantern.localPosition = new Vector3(-1.85f, FloorLift + 1.95f, hd + 0.18f);
            Block("Hook", new Vector3(0f, 0.12f, -0.09f), new Vector3(0.03f, 0.03f, 0.2f), ironBlack, parent: lantern, collider: false);
            Block("Cage", Vector3.zero, new Vector3(0.14f, 0.22f, 0.14f), ironBlack, parent: lantern, collider: false);
            GameObject flame = Block("Flame", Vector3.zero, new Vector3(0.1f, 0.15f, 0.1f), candleWax, parent: lantern, collider: false);
            WarmLight(lantern, "Lantern Light", new Vector3(0f, 0f, 0.15f), Hex("#D8C27A"), 0.9f, 6f, LightShadows.Soft, 11f, 0.45f, flame.GetComponent<Renderer>(), dropout: 0.35f);

            // Красная лента на столбе крыльца — та же, что на мёртвом дереве.
            Block("Ribbon", new Vector3(1.04f, FloorLift + 1.6f, hd + 1.6f), new Vector3(0.18f, 0.05f, 0.18f), ribbon, collider: false);
            Block("Ribbon Tail", new Vector3(1.1f, FloorLift + 1.42f, hd + 1.68f), new Vector3(0.04f, 0.32f, 0.01f), ribbon, collider: false);

            // Поленница с колодой у стены.
            var woodpile = Group("Woodpile", cabin);
            woodpile.localPosition = new Vector3(CabinWidth * 0.5f + 0.55f, 0f, 0.9f);
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 5 - row; i++)
            {
                var log = Primitive(PrimitiveType.Cylinder, woodpile, "Log", new Vector3(0f, 0.12f + row * 0.21f, -0.45f + i * 0.22f + row * 0.11f),
                    new Vector3(0.22f, 0.35f, 0.22f), bark, false);
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            AddBoxCollider(woodpile.gameObject, new Vector3(0f, 0.35f, 0f), new Vector3(0.75f, 0.7f, 1.2f));
            Primitive(PrimitiveType.Cylinder, woodpile, "Chopping Block", new Vector3(0.2f, 0.25f, 1.3f), new Vector3(0.5f, 0.25f, 0.5f), bark, true);

            // Фигура из веток у угла дома.
            var totem = Group("Stick Figure", cabin);
            totem.localPosition = new Vector3(-CabinWidth * 0.5f - 1.6f, 0f, -CabinDepth * 0.5f + 0.4f);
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

        // ───────────────────────────── Geometry helpers ─────────────────────────────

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

        /// <summary>Брусок, у которого текстура натянута один раз на верхнюю грань (UV 0..1) — для ковра.</summary>
        private static Mesh StretchedBox(Vector3 size)
        {
            Mesh source = BoxMesh(size);
            var mesh = Object.Instantiate(source);
            mesh.name = "Stretched Box";
            Vector3[] vertices = mesh.vertices;
            var uvs = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                uvs[i] = new Vector2(vertices[i].x / size.x + 0.5f, vertices[i].z / size.z + 0.5f);
            mesh.uv = uvs;
            mesh.RecalculateTangents();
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

        // ───────────────────────────── Materials ─────────────────────────────

        private void CreateCabinMaterials()
        {
            BoxCache.Clear();
            (Texture2D outer, Texture2D outerN) = PlankTexture("CabinPlanksOuter", Hex("#4B4741"), Hex("#2E2B27"), 6, weathered: true);
            (Texture2D inner, Texture2D innerN) = PlankTexture("CabinPlanksInner", Hex("#9A6A3E"), Hex("#6E4626"), 6, weathered: false);
            (Texture2D floorTex, Texture2D floorN) = PlankTexture("CabinFloor", Hex("#8C6040"), Hex("#5C3C25"), 5, weathered: false);
            (Texture2D roof, Texture2D roofN) = ShingleTexture("CabinRoof");
            woodOuter = MaterialAsset("CabinWoodOuter", Color.white, outer, outerN, 0.08f);
            woodInner = MaterialAsset("CabinWoodInner", Color.white, inner, innerN, 0.22f);
            woodFloor = MaterialAsset("CabinWoodFloor", Color.white, floorTex, floorN, 0.3f);
            woodDark = MaterialAsset("CabinWoodDark", Hex("#2E241C"), smoothness: 0.15f);
            roofShingles = MaterialAsset("CabinRoof", Color.white, roof, roofN, 0.1f);
            stone = MaterialAsset("CabinStone", Hex("#8C8C86"), Load<Texture2D>(RockColor), NormalMap(RockNormal), 0.12f);
            quilt = MaterialAsset("CabinQuilt", Color.white, PatternTexture("CabinQuilt", quiltPattern: true), smoothness: 0.05f);
            rug = MaterialAsset("CabinRug", Color.white, RugTexture("CabinRug"), smoothness: 0.02f);
            linen = MaterialAsset("CabinLinen", Hex("#B8AE9A"), smoothness: 0.08f);
            clothWhite = MaterialAsset("CabinCloth", Hex("#CFC8B8"), smoothness: 0.05f);
            ironBlack = MaterialAsset("CabinIron", Hex("#1B1B1C"), smoothness: 0.45f, metallic: 0.7f);
            bookRed = MaterialAsset("CabinBookRed", Hex("#5E1E1A"), smoothness: 0.25f);
            bookGreen = MaterialAsset("CabinBookGreen", Hex("#24382A"), smoothness: 0.25f);
            bookBrown = MaterialAsset("CabinBookBrown", Hex("#5A3E24"), smoothness: 0.25f);
            jarGlass = MaterialAsset("CabinJar", Hex("#6E7A4A"), smoothness: 0.85f);

            fireGlow = Emissive(MaterialAsset("CabinFireGlow", Hex("#2A0E04"), smoothness: 0.1f), Hex("#FF6A1E") * 3f);
            candleWax = Emissive(MaterialAsset("CabinCandle", Hex("#E8D9B0"), smoothness: 0.2f), Hex("#FFB25C") * 1.6f);
            glassWarm = Emissive(Transparent(MaterialAsset("CabinWindowGlass", new Color(0.16f, 0.12f, 0.08f, 0.55f), smoothness: 0.9f)), Hex("#FF9A4A") * 0.55f);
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

        /// <summary>Доски: горизонтальные ряды с волокнами, щелями и сучками. Возвращает albedo + normal.</summary>
        private static (Texture2D, Texture2D) PlankTexture(string name, Color light, Color dark, int planks, bool weathered)
        {
            const int size = 512;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            var random = new System.Random(name.GetHashCode());
            float[] tones = new float[planks];
            float[] offsets = new float[planks];
            for (int i = 0; i < planks; i++)
            {
                tones[i] = (float)random.NextDouble();
                offsets[i] = (float)random.NextDouble() * 100f;
            }
            float plankHeight = size / (float)planks;
            for (int y = 0; y < size; y++)
            {
                int plank = Mathf.Min(planks - 1, (int)(y / plankHeight));
                float inPlank = (y - plank * plankHeight) / plankHeight;
                float gap = Mathf.SmoothStep(0f, 1f, Mathf.Min(inPlank, 1f - inPlank) * 14f);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float grain = TileNoise(u * 4f + offsets[plank], y * 0.35f / plankHeight * 6f, 4, plank * 13 + 5) * 0.5f
                                  + TileNoise(u * 32f, y * 2.2f / plankHeight * 6f, 32, plank * 7 + 1) * 0.35f;
                    float stripes = Mathf.Sin((y / plankHeight * 40f + grain * 6f + offsets[plank]) ) * 0.5f + 0.5f;
                    float knot = 0f;
                    float kx = Mathf.Repeat(u * 3f + offsets[plank] * 0.37f, 1f) - 0.5f, ky = inPlank - 0.5f;
                    if ((plank + 1) % 3 == 0) knot = Mathf.Exp(-(kx * kx * 90f + ky * ky * 25f));
                    float tone = Mathf.Lerp(0.25f, 0.85f, tones[plank]) + (grain - 0.4f) * 0.5f + stripes * 0.08f - knot * 0.5f;
                    Color c = Color.Lerp(dark, light, Mathf.Clamp01(tone));
                    if (weathered)
                    {
                        float stain = TileNoise(u * 6f, y / (float)size * 6f, 6, 77);
                        c = Color.Lerp(c, new Color(0.17f, 0.2f, 0.15f), Mathf.SmoothStep(0.55f, 0.85f, stain) * 0.55f);
                        c = Color.Lerp(c, c * 0.55f, Mathf.Clamp01(1f - y / (float)size * 3f) * 0.2f);
                    }
                    c *= Mathf.Lerp(0.25f, 1f, gap);
                    albedo[y * size + x] = c;
                    height[y * size + x] = gap * 0.8f + grain * 0.15f - knot * 0.1f;
                }
            }
            return (SaveTexture(name, albedo, size), SaveNormal(name + "_N", height, size, 3f));
        }

        private static (Texture2D, Texture2D) ShingleTexture(string name)
        {
            const int size = 512, rows = 8, perRow = 6;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color baseColor = Hex("#2F2C27"), moss = Hex("#2C3A24");
            for (int y = 0; y < size; y++)
            {
                int row = y * rows / size;
                float inRow = (y - row * size / (float)rows) / (size / (float)rows);
                for (int x = 0; x < size; x++)
                {
                    float shifted = x / (float)size * perRow + (row % 2) * 0.5f;
                    int index = Mathf.FloorToInt(shifted);
                    float inTile = shifted - index;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(inTile, 1f - inTile) * 18f);
                    float n = TileNoise(x / (float)size * 16f, y / (float)size * 16f, 16, 31);
                    float tone = 0.6f + Hash01(index * 7 + row * 131) * 0.4f + (n - 0.5f) * 0.3f;
                    float mossAmount = Mathf.SmoothStep(0.5f, 0.8f, TileNoise(x / (float)size * 5f, y / (float)size * 5f, 5, 9)) * 0.8f;
                    Color c = Color.Lerp(baseColor * tone, moss, mossAmount) * Mathf.Lerp(0.35f, 1f, edge) * Mathf.Lerp(0.55f, 1f, inRow);
                    albedo[y * size + x] = c;
                    height[y * size + x] = edge * inRow + n * 0.1f;
                }
            }
            return (SaveTexture(name, albedo, size), SaveNormal(name + "_N", height, size, 4f));
        }

        private static Texture2D PatternTexture(string name, bool quiltPattern)
        {
            const int size = 256;
            var pixels = new Color[size * size];
            Color[] palette = quiltPattern
                ? new[] { Hex("#7A2E24"), Hex("#A0723A"), Hex("#3C4A36"), Hex("#6B5845"), Hex("#8E3A2C"), Hex("#C2A57A") }
                : new[] { Hex("#5C1F1A"), Hex("#8C5A2B"), Hex("#2A2622"), Hex("#B08A52") };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color c;
                float n = TileNoise(x / 16f, y / 16f, size / 16, 3) * 0.15f;
                if (quiltPattern)
                {
                    int cx = x / 32, cy = y / 32;
                    c = palette[(int)(Hash01(cx * 31 + cy * 17) * palette.Length) % palette.Length];
                    bool stitch = (x % 32 == 0 || y % 32 == 0) && ((x + y) / 3) % 2 == 0;
                    if (stitch) c = Hex("#D8CDB4");
                }
                else
                {
                    float dx = Mathf.Abs(x / (float)size - 0.5f), dy = Mathf.Abs(y / (float)size - 0.5f);
                    float ring = Mathf.Max(dx, dy);
                    int band = (int)(ring * 18f);
                    c = palette[band % palette.Length];
                    if (Mathf.Abs(dx - dy) < 0.012f && ring < 0.3f) c = palette[3];
                }
                pixels[y * size + x] = c * (0.92f + n);
            }
            return SaveTexture(name, pixels, size);
        }

        /// <summary>
        /// Старый тканый половик: тёмная кайма, светлая нить, приглушённое красное поле с ромбом-медальоном,
        /// фактура плетения и потёртости. Натягивается на ковёр целиком (см. StretchedBox).
        /// </summary>
        private static Texture2D RugTexture(string name)
        {
            const int size = 512;
            var pixels = new Color[size * size];
            Color border = Hex("#2E2019"), thread = Hex("#A88E66"), field = Hex("#5E2A22"), fieldDark = Hex("#4A211C"),
                ochre = Hex("#86602F"), rust = Hex("#7A3A25");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (size - 1f), v = y / (size - 1f);
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float cu = Mathf.Abs(u - 0.5f) * 2f, cv = Mathf.Abs(v - 0.5f) * 2f;
                Color c;
                if (edge < 0.055f) c = border;
                else if (edge < 0.068f) c = thread;
                else if (edge < 0.11f)
                {
                    // Полоса с мелкими зубцами.
                    float along = (Mathf.Min(u, 1f - u) < Mathf.Min(v, 1f - v) ? v : u) * 28f;
                    float tooth = Mathf.Abs(Mathf.Repeat(along, 1f) - 0.5f) * 2f;
                    c = (edge - 0.068f) / 0.042f < tooth ? rust : fieldDark;
                }
                else if (edge < 0.12f) c = thread;
                else
                {
                    c = Color.Lerp(field, fieldDark, Mathf.Repeat(v * 9f, 1f) < 0.5f ? 0.15f : 0f);
                    float diamond = cu * 0.9f + cv * 1.25f;
                    if (diamond < 0.42f) c = Mathf.Repeat(diamond * 10f, 1f) < 0.5f ? ochre : rust;
                    else if (diamond < 0.46f) c = thread;
                    // Маленькие ромбы ближе к углам.
                    float mu = Mathf.Abs(cu - 0.62f), mv = Mathf.Abs(cv - 0.55f);
                    if (mu * 1.1f + mv * 1.6f < 0.1f) c = ochre;
                }

                // Плетение: мелкая сетка нитей + неровность тона.
                float weave = (Mathf.Sin(x * 1.9f) * Mathf.Sin(y * 1.9f)) * 0.05f;
                float tone = TileNoise(u * 12f, v * 12f, 12, 5) * 0.16f - 0.08f;
                float wear = Mathf.SmoothStep(0.62f, 0.85f, TileNoise(u * 3f, v * 3f, 3, 41)) * 0.22f;
                c = Color.Lerp(c * (1f + weave + tone), Hex("#8C7A66"), wear);
                pixels[y * size + x] = c;
            }
            return SaveTexture(name, pixels, size);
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
