using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSignal.Editor
{
    // Внешний вид домика: бревенчатый сруб с выступающими торцами на углах, бревенчатые фронтоны,
    // черепица рядами, каменная труба, крыльцо из досок с перилами, бочка, топор в колоде.
    public sealed partial class ForestBuilder
    {
        private const float LogRadius = 0.13f, LogPitch = 0.235f, LogOverhang = 0.34f;

        private Material logWood, logEnd, mossMat;
        private readonly Dictionary<int, Mesh> logMeshes = new();

        private void CreateLogMaterials()
        {
            logMeshes.Clear();
            (Texture2D side, Texture2D sideN) = LogSideTexture("CabinLogSide");
            logWood = MaterialAsset("CabinLog", Color.white, side, sideN, 0.06f);
            logEnd = MaterialAsset("CabinLogEnd", Color.white, LogEndTexture("CabinLogEnd"), null, 0.1f);
            mossMat = MaterialAsset("CabinMoss", Hex("#26331C"), smoothness: 0.02f);
        }

        // ───────────────────────────── Сруб ─────────────────────────────

        /// <summary>Проёмы в координатах домика: (центр вдоль стены, ширина, низ, верх) от уровня пола.</summary>
        private void BuildLogWalls()
        {
            var front = new List<Vector4> { new(-1.0f, 1.0f, 0f, 2.05f), new(1.35f, 0.95f, 0.95f, 1.85f) };
            var back = new List<Vector4> { new(0.2f, 1.0f, 1.0f, 1.8f) };
            var left = new List<Vector4> { new(-0.9f, 0.8f, 1.05f, 1.75f) };
            var none = new List<Vector4>();

            float hw = CabinWidth * 0.5f, hd = CabinDepth * 0.5f;
            float baseY = FloorLift + LogRadius - 0.04f;
            int rows = Mathf.CeilToInt((WallHeight - LogRadius) / LogPitch);
            var walls = new Transform[4];
            for (int w = 0; w < 4; w++)
            {
                walls[w] = new GameObject("Log Wall " + w).transform;
                walls[w].SetParent(cabin, false);
            }

            for (int r = 0; r <= rows; r++)
            {
                float yFrontBack = baseY + r * LogPitch;
                float ySides = yFrontBack + LogPitch * 0.5f;
                if (yFrontBack - FloorLift < WallHeight + 0.02f)
                {
                    LogRow(walls[0], false, hd + 0.09f, yFrontBack, hw + LogOverhang, front, r);
                    LogRow(walls[1], false, -hd - 0.09f, yFrontBack, hw + LogOverhang, back, r + 50);
                }
                if (ySides - FloorLift < WallHeight + 0.02f)
                {
                    LogRow(walls[2], true, -hw - 0.09f, ySides, hd + LogOverhang, left, r + 100);
                    LogRow(walls[3], true, hw + 0.09f, ySides, hd + LogOverhang, none, r + 150);
                }
            }

            // Фронтоны из брёвен, укорачивающихся к коньку.
            float top = FloorLift + WallHeight;
            for (int side = -1; side <= 1; side += 2)
            {
                var gable = new GameObject(side < 0 ? "Log Gable L" : "Log Gable R").transform;
                gable.SetParent(cabin, false);
                for (int k = 0; ; k++)
                {
                    float h = LogRadius + k * LogPitch;
                    float half = (hd + OuterThickness + 0.2f) * (1f - (h + LogRadius) / (RoofRise + 0.1f));
                    if (half < 0.18f) break;
                    LogRow(gable, true, side * (hw + 0.09f), top + h, half, none, 300 + k * 7 + side);
                }
            }
        }

        /// <summary>Ряд брёвен вдоль X (alongZ=false) или вдоль Z, разрезанный проёмами.</summary>
        private void LogRow(Transform parent, bool alongZ, float fixedCoord, float y, float halfLength, List<Vector4> openings, int seed)
        {
            float bottom = y - LogRadius - FloorLift, topEdge = y + LogRadius - FloorLift;
            var cuts = new List<Vector2>();
            foreach (Vector4 o in openings)
                if (topEdge > o.z + 0.03f && bottom < o.w - 0.03f)
                    cuts.Add(new Vector2(o.x - o.y * 0.5f, o.x + o.y * 0.5f));
            cuts.Sort((a, b) => a.x.CompareTo(b.x));

            // Лёгкий разброс длины выступа — как у настоящих брёвен.
            float jitterA = (Hash01(seed * 31 + 7) - 0.5f) * 0.12f, jitterB = (Hash01(seed * 17 + 3) - 0.5f) * 0.12f;
            float cursor = -halfLength + jitterA;
            float end = halfLength + jitterB;
            foreach (Vector2 cut in cuts)
            {
                LogPiece(parent, alongZ, fixedCoord, y, cursor, cut.x, seed);
                cursor = cut.y;
            }
            LogPiece(parent, alongZ, fixedCoord, y, cursor, end, seed + 1);
        }

        private void LogPiece(Transform parent, bool alongZ, float fixedCoord, float y, float from, float to, int seed)
        {
            float length = to - from;
            if (length < 0.08f) return;
            float mid = (from + to) * 0.5f;
            var go = new GameObject("Log");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = alongZ ? new Vector3(fixedCoord, y, mid) : new Vector3(mid, y, fixedCoord);
            float roll = Hash01(seed * 13 + Mathf.RoundToInt(mid * 100f)) * 360f;
            go.transform.localRotation = (alongZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity) * Quaternion.Euler(roll, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = LogMesh(length, seed);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { logWood, logEnd };
        }

        /// <summary>Неровное бревно вдоль X: боковая поверхность (submesh 0) + торцы с годичными кольцами (submesh 1).</summary>
        private Mesh LogMesh(float length, int seed)
        {
            int variant = Mathf.Abs(seed) % 3;
            int key = Mathf.RoundToInt(length * 100f) * 4 + variant;
            if (logMeshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            const int sides = 12;
            int rings = Mathf.Max(2, Mathf.CeilToInt(length / 0.45f));
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var body = new List<int>();
            var caps = new List<int>();
            float RadiusAt(int ring, int j) =>
                LogRadius * (1f + (Hash01(ring * 97 + j * 13 + variant * 1009) - 0.5f) * 0.07f + (Hash01(ring * 7 + variant) - 0.5f) * 0.06f);

            for (int i = 0; i <= rings; i++)
            {
                float x = -length * 0.5f + length * i / rings;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    var n = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                    float radius = RadiusAt(i, j % sides);
                    vertices.Add(new Vector3(x, 0f, 0f) + n * radius);
                    normals.Add(n);
                    uvs.Add(new Vector2((x + variant * 0.7f) / 1.6f, j / (float)sides));
                }
            }
            for (int i = 0; i < rings; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = a + sides + 1;
                body.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }

            for (int end = 0; end <= 1; end++)
            {
                float x = end == 0 ? -length * 0.5f : length * 0.5f;
                int ring = end == 0 ? 0 : rings;
                var normal = new Vector3(end == 0 ? -1f : 1f, 0f, 0f);
                int center = vertices.Count;
                vertices.Add(new Vector3(x, 0f, 0f)); normals.Add(normal); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    float radius = RadiusAt(ring, j % sides);
                    vertices.Add(new Vector3(x, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
                    normals.Add(normal);
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int j = 0; j < sides; j++)
                {
                    if (end == 0) caps.AddRange(new[] { center, center + 1 + j, center + 2 + j });
                    else caps.AddRange(new[] { center, center + 2 + j, center + 1 + j });
                }
            }

            var mesh = new Mesh { name = "Log " + length.ToString("0.00") };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(body, 0);
            mesh.SetTriangles(caps, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            logMeshes[key] = mesh;
            return mesh;
        }

        // ───────────────────────────── Крыша ─────────────────────────────

        /// <summary>Ряды черепицы-дранки внахлёст, торцевые доски, мох.</summary>
        private void BuildRoofDetail(Transform pivot, int side, float slope, float length)
        {
            const float rowStep = 0.27f;
            int rows = Mathf.CeilToInt(slope / rowStep);
            for (int i = 0; i < rows; i++)
            {
                float z = side * (slope - (i + 0.5f) * rowStep);
                var row = Block("Shingle Row", new Vector3(0f, 0.15f + i * 0.002f, z), new Vector3(length + 0.04f, 0.035f, rowStep + 0.1f),
                    roofShingles, parent: pivot, collider: false);
                row.transform.localRotation = Quaternion.Euler(side * -4f, 0f, 0f); // нижний край чуть приподнят
            }
            // Торцевые доски по скатам и на свесе.
            foreach (int x in new[] { -1, 1 })
                Block("Barge Board", new Vector3(x * (length * 0.5f + 0.03f), 0.1f, side * slope * 0.5f), new Vector3(0.05f, 0.24f, slope + 0.04f),
                    woodDark, parent: pivot, collider: false);
            Block("Fascia", new Vector3(0f, 0.06f, side * (slope + 0.02f)), new Vector3(length + 0.1f, 0.2f, 0.05f), woodDark, parent: pivot, collider: false);

            // Пятна мха.
            for (int m = 0; m < 6; m++)
            {
                float u = (Hash01(side * 100 + m * 7) - 0.5f) * (length - 0.6f);
                float v = side * slope * (0.3f + Hash01(side * 50 + m * 3) * 0.65f);
                var moss = Primitive(PrimitiveType.Sphere, pivot, "Moss", new Vector3(u, 0.17f, v),
                    new Vector3(0.5f + Hash01(m) * 0.6f, 0.05f, 0.35f + Hash01(m + 9) * 0.4f), mossMat, false);
                moss.transform.localRotation = Quaternion.Euler(0f, Hash01(m * 5) * 90f, 0f);
            }
        }

        /// <summary>Труба из неровных камней вокруг тёмного ядра.</summary>
        private void BuildStoneChimney(Vector3 center, float bottom, float topY)
        {
            var chimney = new GameObject("Stone Chimney").transform;
            chimney.SetParent(cabin, false);
            chimney.localPosition = new Vector3(center.x, 0f, center.z);
            Block("Core", new Vector3(0f, (bottom + topY) * 0.5f, 0f), new Vector3(0.56f, topY - bottom, 0.56f), stone, parent: chimney, collider: false);
            int layer = 0;
            for (float y = bottom + 0.09f; y < topY - 0.05f; y += 0.17f, layer++)
            {
                for (int face = 0; face < 4; face++)
                for (int k = 0; k < 2; k++)
                {
                    int seed = layer * 40 + face * 5 + k;
                    float along = (k == 0 ? -0.15f : 0.15f) + (layer % 2) * 0.07f + (Hash01(seed) - 0.5f) * 0.06f;
                    float w = 0.24f + Hash01(seed + 1) * 0.1f;
                    Vector3 pos = face switch
                    {
                        0 => new Vector3(along, y, 0.29f),
                        1 => new Vector3(along, y, -0.29f),
                        2 => new Vector3(0.29f, y, along),
                        _ => new Vector3(-0.29f, y, along),
                    };
                    Vector3 size = face < 2 ? new Vector3(w, 0.15f, 0.1f) : new Vector3(0.1f, 0.15f, w);
                    var s = Block("Stone", pos, size, stone, parent: chimney, collider: false);
                    s.transform.localRotation = Quaternion.Euler((Hash01(seed + 2) - 0.5f) * 8f, (Hash01(seed + 3) - 0.5f) * 10f, (Hash01(seed + 4) - 0.5f) * 8f);
                }
            }
            Block("Cap", new Vector3(0f, topY + 0.04f, 0f), new Vector3(0.74f, 0.08f, 0.74f), stone, parent: chimney, collider: false);
            Block("Flue", new Vector3(0f, topY + 0.085f, 0f), new Vector3(0.26f, 0.012f, 0.26f), ironBlack, parent: chimney, collider: false);
        }

        // ───────────────────────────── Крыльцо и мелочи ─────────────────────────────

        private void BuildPorchDetail(float hd, float depth, float width, float centerX)
        {
            var porch = new GameObject("Porch Detail").transform;
            porch.SetParent(cabin, false);
            // Настил из отдельных досок с щелями.
            int planks = Mathf.FloorToInt(depth / 0.15f);
            for (int i = 0; i < planks; i++)
            {
                float z = hd + 0.08f + i * 0.15f;
                var plank = Block("Plank", new Vector3(centerX + (Hash01(i * 3) - 0.5f) * 0.05f, FloorLift + 0.005f + Hash01(i) * 0.008f, z),
                    new Vector3(width + 0.06f, 0.035f, 0.135f), woodOuter, parent: porch, collider: false);
                plank.transform.localRotation = Quaternion.Euler(0f, (Hash01(i * 7) - 0.5f) * 1.2f, 0f);
            }
            // Балясины на боковых перилах.
            foreach (float x in new[] { centerX - width * 0.5f + 0.1f, centerX + width * 0.5f - 0.1f })
            {
                for (int b = 0; b < 6; b++)
                {
                    float z = hd + 0.2f + b * (depth - 0.35f) / 5f;
                    Block("Baluster", new Vector3(x, FloorLift + 0.43f, z), new Vector3(0.05f, 0.84f, 0.05f), woodDark, parent: porch, collider: false);
                }
            }
            Block("Rail Collider L", new Vector3(centerX - width * 0.5f + 0.1f, FloorLift + 0.5f, hd + depth * 0.5f), new Vector3(0.12f, 1f, depth - 0.2f),
                woodDark, parent: porch, collider: true, render: false);
            Block("Rail Collider R", new Vector3(centerX + width * 0.5f - 0.1f, FloorLift + 0.5f, hd + depth * 0.5f), new Vector3(0.12f, 1f, depth - 0.2f),
                woodDark, parent: porch, collider: true, render: false);

            // Бочка для дождевой воды у угла.
            var barrel = new GameObject("Rain Barrel").transform;
            barrel.SetParent(cabin, false);
            barrel.localPosition = new Vector3(CabinWidth * 0.5f + 0.7f, 0f, CabinDepth * 0.5f + 0.65f);
            Primitive(PrimitiveType.Cylinder, barrel, "Body", new Vector3(0f, 0.42f, 0f), new Vector3(0.62f, 0.42f, 0.62f), woodOuter, true);
            foreach (float y in new[] { 0.15f, 0.69f })
                Primitive(PrimitiveType.Cylinder, barrel, "Hoop", new Vector3(0f, y, 0f), new Vector3(0.635f, 0.025f, 0.635f), ironBlack, false);
            Primitive(PrimitiveType.Cylinder, barrel, "Water", new Vector3(0f, 0.78f, 0f), new Vector3(0.56f, 0.005f, 0.56f), ironBlack, false);

            // Ведро на крыльце.
            Primitive(PrimitiveType.Cylinder, porch, "Bucket", new Vector3(centerX + width * 0.5f - 0.45f, FloorLift + 0.14f, hd + 0.4f),
                new Vector3(0.26f, 0.13f, 0.26f), ironBlack, false);

            // Мох и трава у фундамента.
            for (int m = 0; m < 14; m++)
            {
                float angle = m / 14f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(angle) * (CabinWidth * 0.5f + 0.25f), 0.02f, Mathf.Sin(angle) * (CabinDepth * 0.5f + 0.25f));
                if (p.z > CabinDepth * 0.5f && Mathf.Abs(p.x - centerX) < width * 0.5f + 0.3f) continue; // не под крыльцом
                Primitive(PrimitiveType.Sphere, cabin, "Base Moss", p, new Vector3(0.6f + Hash01(m) * 0.5f, 0.12f, 0.4f + Hash01(m + 3) * 0.3f), mossMat, false);
            }
        }

        /// <summary>Топор, воткнутый в колоду.</summary>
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

        // ───────────────────────────── Текстуры ─────────────────────────────

        /// <summary>Боковая поверхность бревна: продольные волокна, трещины, серое выветривание.</summary>
        private static (Texture2D, Texture2D) LogSideTexture(string name)
        {
            const int size = 512;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color dark = Hex("#2A231D"), light = Hex("#6E6255"), grey = Hex("#585750");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = y / (float)size;
                float n = TileNoise(x * 4f / size, y * 4f / size, 4, 41);
                float n2 = TileNoise(x * 16f / size, y * 16f / size, 16, 42);
                float grain = Mathf.Sin((v * 30f + n * 2.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float crack = Mathf.Abs(Mathf.Sin((v * 6f + n * 1.4f) * Mathf.PI * 2f));
                bool isCrack = crack > 0.985f && TileNoise(x * 8f / size, y * 8f / size, 8, 43) > 0.45f;
                float tone = 0.35f + grain * 0.25f + (n2 - 0.5f) * 0.4f;
                Color c = Color.Lerp(dark, light, Mathf.Clamp01(tone));
                c = Color.Lerp(c, grey, Mathf.SmoothStep(0.45f, 0.75f, TileNoise(x * 6f / size, y * 6f / size, 6, 44)) * 0.5f);
                if (isCrack) c *= 0.3f;
                albedo[y * size + x] = c;
                height[y * size + x] = grain * 0.25f + n2 * 0.2f - (isCrack ? 0.5f : 0f);
            }
            return (SaveTexture(name, albedo, size), SaveNormal(name + "_N", height, size, 3f));
        }

        /// <summary>Торец бревна: годичные кольца, тёмная кора по краю, радиальные трещины.</summary>
        private static Texture2D LogEndTexture(string name)
        {
            const int size = 256;
            var pixels = new Color[size * size];
            Color core = Hex("#8A7356"), ringDark = Hex("#5A4733"), barkRim = Hex("#2A2119");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x / (float)size - 0.5f, dy = y / (float)size - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float angle = Mathf.Atan2(dy, dx);
                float wobble = TileNoise(x * 8f / size, y * 8f / size, 8, 51) * 0.08f;
                float rings = Mathf.Sin((r + wobble) * 38f) * 0.5f + 0.5f;
                Color c = Color.Lerp(core, ringDark, rings * 0.6f + r * 0.3f);
                float crack = Mathf.Abs(Mathf.Sin(angle * 3f + 1.3f));
                if (crack < 0.03f && r > 0.15f && r < 0.85f) c *= 0.35f;
                if (r > 0.88f) c = barkRim;
                c *= 0.75f; // торцы потемневшие от времени
                pixels[y * size + x] = c;
            }
            return SaveTexture(name, pixels, size);
        }
    }
}
