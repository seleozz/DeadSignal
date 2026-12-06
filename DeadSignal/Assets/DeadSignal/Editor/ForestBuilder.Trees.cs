using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    // Процедурные ели (3 уровня детализации), сухие деревья, кусты из «карточек» листвы и кора.
    // Заменяют тяжёлую модель сосны (15 МБ FBX на ~1000 копий — главный тормоз).
    public sealed partial class ForestBuilder
    {
        private Material spruceNeedles, spruceDead, spruceBillboard, deadBillboard, bushLeavesDark, bushLeavesOlive;

        /// <summary>Расстояния смены LOD (метры) при lodBias = 1 (ForestPerformance выставляет его в лесу).</summary>
        private const float TreeLod1Distance = 18f, TreeLod2Distance = 42f, TreeCullDistance = 100f;

        // ───────────────────────────── Материалы ─────────────────────────────

        private void CreateTreeMaterials()
        {
            Texture2D needles = BranchTexture("SpruceBranch", dead: false, seed: 21);
            Texture2D dead = BranchTexture("SpruceBranchDead", dead: true, seed: 22);
            spruceNeedles = CutoutMaterial("SpruceNeedles", needles, Color.white);
            spruceDead = CutoutMaterial("SpruceDeadBranches", dead, Color.white);
            spruceBillboard = CutoutMaterial("SpruceBillboard", SilhouetteTexture("SpruceSilhouette", dead: false, seed: 23), Color.white);
            deadBillboard = CutoutMaterial("DeadTreeBillboard", SilhouetteTexture("DeadTreeSilhouette", dead: true, seed: 24), Color.white);
            Texture2D leaves = LeafClusterTexture("BushLeaves", seed: 25);
            bushLeavesDark = CutoutMaterial("BushLeavesDark", leaves, new Color(0.78f, 0.92f, 0.8f));
            bushLeavesOlive = CutoutMaterial("BushLeavesOlive", leaves, new Color(1f, 0.95f, 0.72f));
        }

        private static Material CutoutMaterial(string name, Texture2D texture, Color tint, float cutoff = 0.42f)
        {
            Material material = MaterialAsset(name, tint, texture, null, smoothness: 0.08f, doubleSided: true);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", cutoff);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Кора: волнистые вертикальные борозды, пластинки и пятна лишайника. Albedo + normal.</summary>
        private static (Texture2D, Texture2D) BarkTexture(string name, int seed)
        {
            const int size = 512;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color deep = Hex("#17120E"), ridge = Hex("#54473B"), lichen = Hex("#5C5F4E");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size;
                float warp = TileNoise(x * 8f / size, y * 8f / size, 8, seed) * 0.7f + TileNoise(x * 16f / size, y * 16f / size, 16, seed + 1) * 0.3f;
                float furrow = 1f - Mathf.Abs(Mathf.Sin(Mathf.PI * (u * 10f + warp * 1.6f)));
                furrow = Mathf.Pow(furrow, 0.6f);
                float plates = TileNoise(x * 32f / size, y * 32f / size, 32, seed + 2);
                float h = Mathf.Clamp01(furrow * 0.75f + plates * 0.25f);
                Color c = Color.Lerp(deep, ridge, h) * (0.85f + plates * 0.3f);
                float moss = TileNoise(x * 6f / size, y * 6f / size, 6, seed + 3);
                if (moss > 0.66f) c = Color.Lerp(c, lichen, (moss - 0.66f) * 2.2f * h);
                albedo[y * size + x] = c;
                height[y * size + x] = h;
            }
            return (SaveTexture(name, albedo, size), SaveNormal(name + "_N", height, size, 5f));
        }

        /// <summary>Еловая лапа на прозрачном фоне: стебель, боковые веточки, хвоинки, светлые молодые кончики.</summary>
        private static Texture2D BranchTexture(string name, bool dead, int seed)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            Color dark = dead ? Hex("#3A332C") : Hex("#132016");
            Color mid = dead ? Hex("#5A5047") : Hex("#2C4527");
            Color tip = dead ? Hex("#6B6258") : Hex("#4F6B38");
            Color stem = dead ? Hex("#4A4038") : Hex("#3A2C20");
            var p = new Paint(256, 512, dark);

            p.Line(new Vector2(128f, 0f), new Vector2(128f, 500f), 3.5f, 1.2f, stem, stem);
            for (float y = 10f; y < 478f; y += 13f + R() * 9f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (dead && R() < 0.3f) continue;
                    float spread = 112f * Mathf.Pow(1f - y / 512f, 0.55f) * (0.72f + 0.28f * R()) + 6f;
                    var a = new Vector2(128f, y);
                    var b = new Vector2(128f + side * spread, y + spread * (0.45f + R() * 0.2f) + 8f);
                    if (dead) b = Vector2.Lerp(a, b, 0.55f + R() * 0.45f); // обломанные веточки
                    p.Line(a, b, 1.8f, 0.8f, stem, stem);
                    Vector2 dir = (b - a).normalized;
                    float length = (b - a).magnitude;
                    if (dead)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            Vector2 at = Vector2.Lerp(a, b, 0.3f + R() * 0.6f);
                            p.Line(at, at + Rotate(dir, (R() < 0.5f ? -1 : 1) * 45f) * (8f + R() * 10f), 1f, 0.6f, stem, mid);
                        }
                        continue;
                    }
                    for (float s = 0.04f; s < 1f; s += 3f / length)
                    {
                        Vector2 at = Vector2.Lerp(a, b, s);
                        for (int k = -1; k <= 1; k += 2)
                        {
                            Vector2 needleDir = Rotate(dir, k * (45f + R() * 20f));
                            float needle = 8f + R() * 6f;
                            Color c = Color.Lerp(dark, mid, 0.35f + R() * 0.65f);
                            if (s > 0.72f) c = Color.Lerp(c, tip, (s - 0.72f) * 2.6f * R());
                            p.Line(at, at + needleDir * needle, 1.5f, 0.7f, c, c * 1.1f);
                        }
                    }
                }
            }
            if (!dead)
            {
                // Хвоя вдоль основного стебля и светлый кончик лапы.
                for (float y = 4f; y < 505f; y += 2.5f)
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector2 at = new Vector2(128f, y);
                        Color c = Color.Lerp(dark, y > 430f ? tip : mid, 0.4f + R() * 0.6f);
                        p.Line(at, at + Rotate(Vector2.up, k * (40f + R() * 25f)) * (9f + R() * 5f), 1.5f, 0.7f, c, c);
                    }
            }
            return SaveCutoutTexture(name, p);
        }

        /// <summary>Силуэт ели (или сухого дерева) целиком — для дальнего LOD.</summary>
        private static Texture2D SilhouetteTexture(string name, bool dead, int seed)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            Color dark = dead ? Hex("#2E2925") : Hex("#101A12");
            Color mid = dead ? Hex("#4A423A") : Hex("#243A22");
            Color barkColor = Hex("#2A221C");
            var p = new Paint(256, 512, dark);
            p.Line(new Vector2(128f, 0f), new Vector2(128f, dead ? 470f : 505f), 8f, 2f, barkColor, barkColor);
            int strokes = dead ? 160 : 1500;
            for (int i = 0; i < strokes; i++)
            {
                float y01 = Mathf.Lerp(dead ? 0.25f : 0.1f, dead ? 0.9f : 0.99f, Mathf.Pow(R(), 0.85f));
                float maxHalf = (dead ? 70f : 118f) * Mathf.Pow(1f - y01, 0.95f) + 4f;
                float length = maxHalf * (0.5f + 0.55f * R());
                int side = R() < 0.5f ? -1 : 1;
                var a = new Vector2(128f, y01 * 512f);
                var b = a + new Vector2(side * length, -length * (dead ? 0.4f : 0.15f + 0.25f * R()));
                Color c = Color.Lerp(dark, mid, R());
                p.Line(a, b, dead ? 2f : 3.6f, dead ? 0.8f : 1.4f, c, c);
            }
            return SaveCutoutTexture(name, p);
        }

        /// <summary>Пучок мелких листьев для кустов (черника/подлесок).</summary>
        private static Texture2D LeafClusterTexture(string name, int seed)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            Color dark = Hex("#182416"), mid = Hex("#30482A"), light = Hex("#4E6236"), stem = Hex("#33281C");
            var p = new Paint(256, 256, dark);
            for (int s = 0; s < 9; s++)
            {
                var a = new Vector2(128f + (R() - 0.5f) * 30f, 0f);
                var b = new Vector2(128f + (R() - 0.5f) * 220f, 120f + R() * 120f);
                p.Line(a, b, 2f, 1f, stem, stem);
                Vector2 dir = (b - a).normalized;
                float length = (b - a).magnitude;
                for (float t = 0.25f; t < 1f; t += 9f / length)
                {
                    Vector2 at = Vector2.Lerp(a, b, t);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector2 leafDir = Rotate(dir, k * (35f + R() * 40f));
                        Color c = Color.Lerp(dark, R() < 0.25f ? light : mid, 0.4f + R() * 0.6f);
                        Vector2 start = at + leafDir * 2f;
                        p.Line(start, start + leafDir * (10f + R() * 8f), 4.2f + R() * 1.5f, 1.2f, c, c * 1.08f);
                    }
                }
            }
            return SaveCutoutTexture(name, p);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Простая «кисть» для процедурных текстур с альфой.</summary>
        private sealed class Paint
        {
            public readonly int W, H;
            public readonly Color[] Pixels;

            public Paint(int width, int height, Color clear)
            {
                W = width; H = height;
                Pixels = new Color[width * height];
                for (int i = 0; i < Pixels.Length; i++) Pixels[i] = new Color(clear.r, clear.g, clear.b, 0f);
            }

            public void Dot(float x, float y, float radius, Color color)
            {
                radius = Mathf.Max(0.55f, radius);
                int x0 = Mathf.FloorToInt(x - radius), x1 = Mathf.CeilToInt(x + radius);
                int y0 = Mathf.FloorToInt(y - radius), y1 = Mathf.CeilToInt(y + radius);
                for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                {
                    if (px < 0 || py < 0 || px >= W || py >= H) continue;
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    if (a <= 0f) continue;
                    int i = py * W + px;
                    Color old = Pixels[i];
                    Color mixed = Color.Lerp(old, color, a);
                    Pixels[i] = new Color(mixed.r, mixed.g, mixed.b, Mathf.Max(old.a, a));
                }
            }

            public void Line(Vector2 a, Vector2 b, float widthA, float widthB, Color colorA, Color colorB)
            {
                int steps = Mathf.CeilToInt((b - a).magnitude * 1.5f) + 1;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector2 p = Vector2.Lerp(a, b, t);
                    Dot(p.x, p.y, Mathf.Lerp(widthA, widthB, t) * 0.5f, Color.Lerp(colorA, colorB, t));
                }
            }
        }

        private static Texture2D SaveCutoutTexture(string name, Paint paint)
        {
            var texture = new Texture2D(paint.W, paint.H, TextureFormat.RGBA32, false);
            texture.SetPixels(paint.Pixels);
            texture.Apply();
            string assetPath = GeneratedPath + "/Textures/" + name + ".png";
            File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer &&
                (!importer.alphaIsTransparency || !importer.mipMapsPreserveCoverage || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true; // листва не «тает» вдали
                importer.alphaTestReferenceValue = 0.42f;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // ───────────────────────────── Меши ─────────────────────────────

        private sealed class MeshData
        {
            public readonly List<Vector3> Vertices = new();
            public readonly List<Vector3> Normals = new();
            public readonly List<Vector2> Uvs = new();
            public readonly List<int>[] Triangles;

            public MeshData(int submeshes)
            {
                Triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) Triangles[i] = new List<int>();
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(Vertices);
                mesh.SetNormals(Normals);
                mesh.SetUVs(0, Uvs);
                mesh.subMeshCount = Triangles.Length;
                for (int i = 0; i < Triangles.Length; i++) mesh.SetTriangles(Triangles[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }

            /// <summary>Изогнутая полоса-«карточка» вдоль направления: ширина поперёк, v вдоль длины.</summary>
            public void Card(int submesh, Vector3 origin, Vector3 dir, Vector3 side, float length, float width, float rise, float droop, int segments,
                Vector3 treeCenter)
            {
                int start = Vertices.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float f = s / (float)segments;
                    Vector3 p = origin + dir * (length * f) + Vector3.up * (length * (rise * f - droop * f * f));
                    // «Сферические» нормали: крона освещается мягко и объёмно, без плоских граней.
                    Vector3 outward = p - treeCenter;
                    outward.y *= 0.35f;
                    Vector3 normal = (outward.normalized * 0.7f + Vector3.up * 0.6f).normalized;
                    float half = width * 0.5f * (s == segments ? 0.75f : 1f);
                    Vertices.Add(p - side * half); Normals.Add(normal); Uvs.Add(new Vector2(0f, f));
                    Vertices.Add(p + side * half); Normals.Add(normal); Uvs.Add(new Vector2(1f, f));
                }
                for (int s = 0; s < segments; s++)
                {
                    int i = start + s * 2;
                    Triangles[submesh].AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
            }

            /// <summary>Сужающийся ствол с комлем.</summary>
            public void Trunk(int submesh, float height, float baseRadius, int sides, int rings, float lean, float leanYaw)
            {
                int start = Vertices.Count;
                var leanDir = new Vector3(Mathf.Cos(leanYaw), 0f, Mathf.Sin(leanYaw));
                for (int r = 0; r <= rings; r++)
                {
                    float t = r / (float)rings;
                    float radius = baseRadius * (1f - t * 0.93f) + (t < 0.06f ? baseRadius * 0.4f * (1f - t / 0.06f) : 0f);
                    Vector3 center = Vector3.up * (t * height) + leanDir * (lean * t * t);
                    for (int i = 0; i <= sides; i++)
                    {
                        float angle = i / (float)sides * Mathf.PI * 2f;
                        var n = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        Vertices.Add(center + n * radius);
                        Normals.Add(n);
                        Uvs.Add(new Vector2(i / (float)sides * 2f, t * height / 1.4f));
                    }
                }
                int row = sides + 1;
                for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + r * row + i, b = a + row;
                    Triangles[submesh].AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }

            /// <summary>Несколько вертикальных скрещённых плоскостей с силуэтом дерева.</summary>
            public void Billboard(int submesh, float height, float width, int planes)
            {
                for (int p = 0; p < planes; p++)
                {
                    float angle = p / (float)planes * Mathf.PI;
                    var side = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 normal = (Vector3.Cross(side, Vector3.up).normalized * 0.35f + Vector3.up * 0.8f).normalized;
                    int i = Vertices.Count;
                    Vertices.Add(-side * width * 0.5f); Uvs.Add(new Vector2(0f, 0f));
                    Vertices.Add(side * width * 0.5f); Uvs.Add(new Vector2(1f, 0f));
                    Vertices.Add(-side * width * 0.5f + Vector3.up * height); Uvs.Add(new Vector2(0f, 1f));
                    Vertices.Add(side * width * 0.5f + Vector3.up * height); Uvs.Add(new Vector2(1f, 1f));
                    for (int k = 0; k < 4; k++) Normals.Add(normal);
                    Triangles[submesh].AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
                }
            }
        }

        private struct Limb
        {
            public int Whorl;
            public float Height, Yaw, Length, Rise, Droop, Roll;
        }

        // ───────────────────────────── Ели ─────────────────────────────

        private List<GameObject> BuildSprucePrefabs()
        {
            var result = new List<GameObject>();
            float[] heights = { 10.5f, 12.5f, 14f, 11.5f, 16f };
            for (int v = 0; v < heights.Length; v++)
                result.Add(SpruceTree("Spruce" + (v + 1), 100 + v * 17, heights[v], dead: false));
            result.Add(SpruceTree("DeadSpruce1", 300, 11f, dead: true));
            result.Add(SpruceTree("DeadSpruce2", 317, 13.5f, dead: true));
            return result;
        }

        private GameObject SpruceTree(string name, int seed, float height, bool dead)
        {
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();
            float maxRadius = height * (dead ? 0.15f : 0.24f);
            float baseRadius = height * 0.022f + 0.06f;
            float lean = (R() - 0.5f) * 0.4f, leanYaw = R() * Mathf.PI * 2f;
            float crownStart = dead ? height * 0.3f : 1.2f + R() * 0.9f;
            float crownTop = dead ? height * 0.88f : height - 0.6f;

            // Общая раскладка ветвей для всех LOD (чтобы силуэт не прыгал при смене уровня).
            var limbs = new List<Limb>();
            int whorl = 0;
            for (float h = crownStart; h < crownTop; h += (dead ? 0.5f : 0.3f) + R() * 0.12f, whorl++)
            {
                float t = (h - crownStart) / Mathf.Max(0.01f, height - crownStart);
                int count = dead ? 2 + random.Next(3) : 5 + random.Next(3);
                float offset = R() * Mathf.PI * 2f;
                for (int b = 0; b < count; b++)
                {
                    limbs.Add(new Limb
                    {
                        Whorl = whorl,
                        Height = h,
                        Yaw = offset + b / (float)count * Mathf.PI * 2f + (R() - 0.5f) * 0.6f,
                        Length = (maxRadius * Mathf.Pow(1f - t, 0.9f) + 0.25f) * (0.8f + 0.35f * R()),
                        Rise = Mathf.Lerp(dead ? -0.25f : -0.12f, 0.5f, t) + (R() - 0.5f) * 0.12f,
                        Droop = Mathf.Lerp(dead ? 0.15f : 0.4f, 0.08f, t) * (0.8f + 0.4f * R()),
                        Roll = (R() - 0.5f) * 50f,
                    });
                }
            }

            Vector3 TrunkPoint(float h)
            {
                var leanDir = new Vector3(Mathf.Cos(leanYaw), 0f, Mathf.Sin(leanYaw));
                float t = h / height;
                return Vector3.up * h + leanDir * (lean * t * t);
            }

            Mesh BuildLod(int level)
            {
                var data = new MeshData(level == 0 && !dead ? 3 : 2);
                data.Trunk(0, height, baseRadius, level == 0 ? 9 : 6, level == 0 ? 7 : 4, lean, leanYaw);
                var center = new Vector3(0f, height * 0.45f, 0f);
                foreach (Limb limb in limbs)
                {
                    if (level == 1 && limb.Whorl % 2 == 1) continue;
                    var dir = new Vector3(Mathf.Cos(limb.Yaw), 0f, Mathf.Sin(limb.Yaw));
                    Vector3 side = Quaternion.AngleAxis(limb.Roll, dir) * Vector3.Cross(Vector3.up, dir).normalized;
                    float t = limb.Height / height;
                    Vector3 origin = TrunkPoint(limb.Height) + dir * baseRadius * (1f - t) * 0.6f;
                    float width = limb.Length * (level == 0 ? 0.85f : 1.15f);
                    data.Card(1, origin, dir, side, limb.Length, width, limb.Rise, limb.Droop, level == 0 ? 3 : 2, center);
                    if (level == 0 && !dead)
                    {
                        // Вторая, повёрнутая карточка — объём лапы.
                        Vector3 side2 = Quaternion.AngleAxis(limb.Roll + 75f, dir) * Vector3.Cross(Vector3.up, dir).normalized;
                        data.Card(1, origin, dir, side2, limb.Length * 0.85f, width * 0.6f, limb.Rise, limb.Droop, 2, center);
                    }
                }
                if (!dead)
                {
                    // Верхушка.
                    Vector3 top = TrunkPoint(height - 1.1f);
                    var up = new Vector3(0.03f, 1f, 0.02f).normalized;
                    data.Card(1, top, up, Vector3.right, 1.3f, 0.75f, 0f, 0f, 1, center);
                    data.Card(1, top, up, Vector3.forward, 1.3f, 0.75f, 0f, 0f, 1, center);
                }
                if (level == 0 && !dead)
                {
                    // Сухие нижние сучки — как в густом ельнике.
                    for (float h = 0.7f; h < crownStart; h += 0.35f + R() * 0.2f)
                    {
                        float yaw = R() * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                        data.Card(2, TrunkPoint(h), dir, side, 0.5f + R() * 0.6f, 0.45f, -0.1f, 0.2f, 1, center);
                    }
                }
                Mesh mesh = data.Build(name + "_LOD" + level);
                return SaveMesh(mesh);
            }

            var root = new GameObject(name);
            Renderer Part(string partName, Mesh mesh, Material[] materials, bool shadows)
            {
                var go = new GameObject(partName);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return renderer;
            }

            Material branches = dead ? spruceDead : spruceNeedles;
            Renderer lod0 = Part("LOD0", BuildLod(0), dead ? new[] { bark, branches } : new[] { bark, branches, spruceDead }, true);
            Renderer lod1 = Part("LOD1", BuildLod(1), new[] { bark, branches }, true);
            var billboard = new MeshData(1);
            billboard.Billboard(0, height, maxRadius * 2.15f, 3);
            Renderer lod2 = Part("LOD2", SaveMesh(billboard.Build(name + "_LOD2")), new[] { dead ? deadBillboard : spruceBillboard }, false);

            var group = root.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(new[] { new LOD(0.5f, new[] { lod0 }), new LOD(0.2f, new[] { lod1 }), new LOD(0.01f, new[] { lod2 }) });
            group.RecalculateBounds();
            group.SetLODs(new[]
            {
                new LOD(ScreenHeightAt(group.size, TreeLod1Distance), new[] { lod0 }),
                new LOD(ScreenHeightAt(group.size, TreeLod2Distance), new[] { lod1 }),
                new LOD(ScreenHeightAt(group.size, TreeCullDistance), new[] { lod2 }),
            });

            AddTreeCollider(root, baseRadius * 1.1f, height);
            return Save(root, name);
        }

        /// <summary>Доля высоты экрана, которую занимает объект размера size на расстоянии distance (FOV ≈ 60°).</summary>
        private static float ScreenHeightAt(float size, float distance) => Mathf.Clamp(size / (2f * distance * 0.577f), 0.0005f, 0.99f);

        // ───────────────────────────── Кусты ─────────────────────────────

        private List<GameObject> BuildLeafBushPrefabs()
        {
            var result = new List<GameObject>();
            for (int v = 0; v < 4; v++)
            {
                var random = new System.Random(500 + v * 13);
                float R() => (float)random.NextDouble();
                var data = new MeshData(1);
                float size = 0.8f + v * 0.25f;
                int cards = 7 + v * 2;
                var center = new Vector3(0f, size * 0.25f, 0f);
                for (int c = 0; c < cards; c++)
                {
                    float yaw = c / (float)cards * Mathf.PI * 2f + R() * 0.5f;
                    var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    // Карточка растёт из центра наружу-вверх: v=0 у земли.
                    Vector3 grow = (dir * (0.35f + R() * 0.5f) + Vector3.up).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                    data.Card(0, dir * 0.05f, grow, side, size * (0.75f + R() * 0.4f), size * (0.9f + R() * 0.3f), 0f, 0.15f, 2, center);
                }
                var bush = new GameObject("LeafBush" + (v + 1));
                bush.AddComponent<MeshFilter>().sharedMesh = SaveMesh(data.Build("LeafBush" + (v + 1)));
                var renderer = bush.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = v % 2 == 0 ? bushLeavesDark : bushLeavesOlive;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                AddCullLod(bush, 0.02f);
                result.Add(Save(bush, "LeafBush" + (v + 1)));
            }
            return result;
        }
    }
}
