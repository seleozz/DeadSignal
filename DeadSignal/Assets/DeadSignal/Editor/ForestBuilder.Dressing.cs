using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DeadSignal.Editor
{
    // Качество картинки: подстилка с нормалями, трава/папоротник, пост-обработка, стелющийся туман.
    public sealed partial class ForestBuilder
    {
        // ───────────────────────────── Ground ─────────────────────────────

        /// <summary>Лесная подстилка: шум + хвоя, листья и веточки (или камушки для тропы). Albedo + normal.</summary>
        private static (Texture2D, Texture2D) ForestFloorTexture(string name, Color baseColor, Color light, Color dark, int seed, bool litter)
        {
            const int size = 1024;
            var albedo = new Color[size * size];
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = 0f, amp = 0.5f;
                for (int o = 0, period = 8; o < 5; o++, period *= 2, amp *= 0.5f)
                    n += TileNoise(x * period / (float)size, y * period / (float)size, period, seed + o) * amp;
                Color c = n < 0.5f ? Color.Lerp(dark, baseColor, n * 2f) : Color.Lerp(baseColor, light, (n - 0.5f) * 2f);
                albedo[y * size + x] = c;
                height[y * size + x] = n * 0.4f;
            }

            var random = new System.Random(seed * 97);
            float R() => (float)random.NextDouble();
            void Stroke(float cx, float cy, float angle, float length, float width, Color color, float lift)
            {
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int steps = Mathf.CeilToInt(length * 2f);
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector2 p = new Vector2(cx, cy) + dir * (t - 0.5f) * length;
                    int r = Mathf.CeilToInt(width);
                    for (int oy = -r; oy <= r; oy++)
                    for (int ox = -r; ox <= r; ox++)
                    {
                        if (ox * ox + oy * oy > width * width) continue;
                        int px = ((int)p.x + ox + size) % size, py = ((int)p.y + oy + size) % size;
                        int i = py * size + px;
                        albedo[i] = Color.Lerp(albedo[i], color, 0.85f);
                        height[i] = Mathf.Max(height[i], 0.4f + lift);
                    }
                }
            }

            if (litter)
            {
                Color needle = Hex("#5A4428"), needleDry = Hex("#7A6038"), leaf = Hex("#4A3020"), twig = Hex("#2E2418");
                for (int i = 0; i < 9000; i++)
                    Stroke(R() * size, R() * size, R() * Mathf.PI, 8f + R() * 10f, 0.6f, Color.Lerp(needle, needleDry, R()) * (0.7f + R() * 0.4f), 0.15f);
                for (int i = 0; i < 260; i++)
                {
                    float cx = R() * size, cy = R() * size, angle = R() * Mathf.PI, len = 10f + R() * 8f;
                    for (int w = 0; w < 4; w++)
                        Stroke(cx, cy, angle, len - w * 2.5f, 3.5f - w * 0.7f, Color.Lerp(leaf, needleDry, R() * 0.5f) * (0.8f + R() * 0.3f), 0.25f);
                }
                for (int i = 0; i < 90; i++)
                    Stroke(R() * size, R() * size, R() * Mathf.PI, 30f + R() * 40f, 1.4f, twig, 0.4f);
            }
            else
            {
                Color pebble = Hex("#6E665A"), pebbleDark = Hex("#3E382F");
                for (int i = 0; i < 1400; i++)
                {
                    float cx = R() * size, cy = R() * size, r = 1.5f + R() * 3.5f;
                    Stroke(cx, cy, R() * Mathf.PI, r, r, Color.Lerp(pebbleDark, pebble, R()), 0.3f);
                }
                for (int i = 0; i < 2500; i++)
                    Stroke(R() * size, R() * size, R() * Mathf.PI, 6f + R() * 6f, 0.5f, Hex("#5A4428"), 0.1f);
            }

            return (SaveTexture(name, albedo, size), SaveNormal(name + "_N", height, size, 6f));
        }

        // ───────────────────────────── Grass / ferns ─────────────────────────────

        private void PaintDetails()
        {
            TerrainData data = terrain.terrainData;
            Texture2D grass = DetailTexture("DetailGrass", Hex("#3E4A2A"), Hex("#6F7444"), blades: 34, fern: false, seed: 1);
            Texture2D dryGrass = DetailTexture("DetailDryGrass", Hex("#4E4430"), Hex("#8A7650"), blades: 26, fern: false, seed: 2);
            Texture2D fern = DetailTexture("DetailFern", Hex("#1F3020"), Hex("#4A6338"), blades: 7, fern: true, seed: 3);

            data.detailPrototypes = new[]
            {
                Detail(grass, 0.5f, 0.9f, 0.35f, 0.75f, Hex("#5E6B44"), Hex("#6E6040")),
                Detail(dryGrass, 0.5f, 0.8f, 0.3f, 0.6f, Hex("#7A6A4A"), Hex("#5E5236")),
                Detail(fern, 0.7f, 1.2f, 0.45f, 0.8f, Hex("#3E5636"), Hex("#4F5A34")),
            };

            Vector3 size = data.size, origin = terrain.transform.position;
            int resolution = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(size.x)), 256, 2048);
            data.SetDetailResolution(resolution, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            var layers = new int[3][,];
            for (int l = 0; l < 3; l++) layers[l] = new int[resolution, resolution];

            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                var p = new Vector2(origin.x + (x + 0.5f) / resolution * size.x, origin.z + (y + 0.5f) / resolution * size.z);
                if (Mathf.Abs(p.x - center.x) > half || Mathf.Abs(p.y - center.z) > half) continue;
                float path = DistanceToPath(p);
                if (path < 1.4f) continue;
                if (Vector2.Distance(p, cabinPosition) < 5.5f) continue;
                float edge = Mathf.InverseLerp(1.4f, 3.5f, path);
                float meadow = Mathf.PerlinNoise(p.x * 0.04f + 11f, p.y * 0.04f + 3f);
                float clump = Mathf.PerlinNoise(p.x * 0.25f, p.y * 0.25f);
                float dry = Mathf.PerlinNoise(p.x * 0.08f + 40f, p.y * 0.08f);
                float clearingBoost = Vector2.Distance(p, clearing) < ClearingRadius ? 1.5f : 1f;

                float grassDensity = edge * Mathf.SmoothStep(0.25f, 0.75f, meadow) * (0.4f + clump) * 3f * clearingBoost;
                layers[dry > 0.55f ? 1 : 0][y, x] = Mathf.RoundToInt(grassDensity + Hash01(x * 7919 + y * 104729) * 0.6f);
                float fernDensity = edge * Mathf.SmoothStep(0.55f, 0.8f, Mathf.PerlinNoise(p.x * 0.07f + 90f, p.y * 0.07f + 20f));
                layers[2][y, x] = Hash01(x * 31 + y * 7717) < fernDensity * 0.35f ? 1 : 0;
            }
            for (int l = 0; l < 3; l++) data.SetDetailLayer(0, 0, l, layers[l]);

            data.wavingGrassStrength = 0.25f;
            data.wavingGrassAmount = 0.3f;
            data.wavingGrassSpeed = 0.35f;
            data.wavingGrassTint = Hex("#8A8A80");
            terrain.detailObjectDistance = 70f;
            terrain.detailObjectDensity = 1f;
            EditorUtility.SetDirty(data);
        }

        private static DetailPrototype Detail(Texture2D texture, float minWidth, float maxWidth, float minHeight, float maxHeight, Color healthy, Color dry)
        {
            return new DetailPrototype
            {
                prototypeTexture = texture,
                usePrototypeMesh = false,
                renderMode = DetailRenderMode.Grass,
                minWidth = minWidth,
                maxWidth = maxWidth,
                minHeight = minHeight,
                maxHeight = maxHeight,
                noiseSpread = 0.4f,
                healthyColor = healthy,
                dryColor = dry,
            };
        }

        /// <summary>Пучок травинок или лист папоротника на прозрачном фоне.</summary>
        private static Texture2D DetailTexture(string name, Color dark, Color light, int blades, bool fern, int seed)
        {
            const int size = 256;
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(dark.r, dark.g, dark.b, 0f);
            var random = new System.Random(seed);
            float R() => (float)random.NextDouble();

            void Blade(float baseX, float lean, float length, float width, float curve)
            {
                int steps = Mathf.CeilToInt(length * size);
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float x = baseX + lean * t + curve * t * t;
                    float y = t * length;
                    float w = width * (1f - t * 0.92f) * size;
                    Color c = Color.Lerp(dark, light, t * 0.8f + R() * 0.1f);
                    int px = Mathf.RoundToInt(x * size), py = Mathf.RoundToInt(y * size);
                    for (int ox = -Mathf.CeilToInt(w); ox <= Mathf.CeilToInt(w); ox++)
                    {
                        int xx = px + ox;
                        if (xx < 0 || xx >= size || py >= size) continue;
                        float a = Mathf.Clamp01(w - Mathf.Abs(ox) + 0.5f);
                        int i = py * size + xx;
                        pixels[i] = new Color(c.r, c.g, c.b, Mathf.Max(pixels[i].a, a));
                    }
                }
            }

            if (!fern)
            {
                for (int b = 0; b < blades; b++)
                    Blade(0.25f + R() * 0.5f, (R() - 0.5f) * 0.25f, 0.55f + R() * 0.42f, 0.008f + R() * 0.006f, (R() - 0.5f) * 0.3f);
            }
            else
            {
                for (int f = 0; f < blades; f++)
                {
                    float baseX = 0.5f + (R() - 0.5f) * 0.1f, lean = (f / (float)(blades - 1) - 0.5f) * 0.8f;
                    float length = 0.7f + R() * 0.25f;
                    Blade(baseX, lean, length, 0.006f, -lean * 0.3f);
                    // Листочки вдоль стебля.
                    for (int l = 2; l < 14; l++)
                    {
                        float t = l / 14f;
                        float sx = baseX + lean * t - lean * 0.3f * t * t, sy = t * length;
                        float leafLength = 0.12f * (1f - t * 0.8f);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int s = 0; s < 18; s++)
                            {
                                float k = s / 18f;
                                float x = sx + side * k * leafLength, y = sy + k * leafLength * 0.35f;
                                float w = 0.012f * (1f - k) * size;
                                int px = Mathf.RoundToInt(x * size), py = Mathf.RoundToInt(y * size);
                                Color c = Color.Lerp(dark, light, t * 0.6f + 0.3f);
                                for (int oy = -Mathf.CeilToInt(w); oy <= Mathf.CeilToInt(w); oy++)
                                {
                                    int yy = py + oy;
                                    if (px < 0 || px >= size || yy < 0 || yy >= size) continue;
                                    int i = yy * size + px;
                                    pixels[i] = new Color(c.r, c.g, c.b, 1f);
                                }
                            }
                        }
                    }
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string assetPath = GeneratedPath + "/Textures/" + name + ".png";
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(assetPath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // ───────────────────────────── Post-processing ─────────────────────────────

        private static void BuildPostProcessing(Transform parent)
        {
            string profilePath = GeneratedPath + "/ForestNightVolume.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.8f);
            bloom.scatter.Override(0.7f);
            bloom.tint.Override(Hex("#FFD2A0"));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.4f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(Color.black);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.45f);
            color.contrast.Override(16f);
            color.saturation.Override(-22f);
            color.colorFilter.Override(new Color(0.88f, 0.93f, 1f));

            var balance = profile.Add<WhiteBalance>(true);
            balance.temperature.Override(-10f);

            var lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(0.96f, 0.99f, 1.04f, -0.02f));
            lgg.gain.Override(new Vector4(1.03f, 1f, 0.96f, 0f));

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.3f);
            grain.response.Override(0.75f);

            var aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.Override(0.07f);

            foreach (VolumeComponent component in profile.components)
            {
                component.name = component.GetType().Name;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volumeObject = new GameObject("Night Post Processing");
            volumeObject.transform.SetParent(parent, false);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        }

        // ───────────────────────────── Ground mist ─────────────────────────────

        /// <summary>Стелющийся у земли туман вокруг игрока (частицы движутся в мире, эмиттер следует за игроком).</summary>
        private static void BuildGroundMist(Transform player)
        {
            var go = new GameObject("Ground Mist");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, 6f);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 10f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.6f, 0.68f, 0.07f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = particles.emission;
            emission.rateOverTime = 8f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 0.6f, 44f);

            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.01f, 0.02f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = MistMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 2f;
        }

        private static Material MistMaterial()
        {
            const int size = 128;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x / (size - 1f) * 2f - 1f, dy = y / (size - 1f) * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = TileNoise(x / 16f, y / 16f, 8, 21) * 0.5f + TileNoise(x / 8f, y / 8f, 16, 22) * 0.5f;
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * (0.55f + n * 0.6f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            string texturePath = GeneratedPath + "/Textures/MistPuff.png";
            System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(texturePath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string materialPath = GeneratedPath + "/Materials/GroundMist.mat";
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
            material.SetFloat("_SoftParticlesEnabled", 1f);
            material.SetFloat("_SoftParticlesNearFadeDistance", 0f);
            material.SetFloat("_SoftParticlesFarFadeDistance", 2f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_SOFTPARTICLES_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
