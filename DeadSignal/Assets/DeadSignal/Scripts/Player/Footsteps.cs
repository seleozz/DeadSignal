using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Шаги игрока с разным звуком по поверхности: лесная подстилка/трава, грунт тропы,
    /// дерево (пол, крыльцо), камень, ткань (ковёр, кровать). Для поверхностей без записей звук синтезируется,
    /// поверхность определяется лучом вниз: у террейна — по преобладающему слою,
    /// у остальных объектов — по имени объекта/материала.
    /// Вешается на игрока автоматически из <see cref="FirstPersonController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class Footsteps : MonoBehaviour
    {
        public enum Surface { Leaves, Dirt, Wood, Stone, Fabric }

        [SerializeField, Range(0f, 1f)] private float volume = 0.22f;
        [Tooltip("Длина шага шагом / бегом, м.")]
        [SerializeField] private Vector2 strideLength = new Vector2(1.5f, 2.3f);
        [SerializeField] private Surface defaultSurface = Surface.Wood;
        [SerializeField] private LayerMask groundMask = ~0;

        private const int Variants = 5;
        private static Dictionary<Surface, AudioClip[]> clips;

        private CharacterController controller;
        private FirstPersonController player;
        private AudioSource source;
        private readonly Dictionary<Collider, Surface> surfaceCache = new();
        private float distance;
        private bool wasGrounded = true;
        private float fallSpeed;
        private int lastVariant = -1;
        private bool leftFoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => clips = null;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            player = GetComponent<FirstPersonController>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 64;
            if (clips == null) BuildClips();
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            bool grounded = controller.isGrounded;
            Vector3 velocity = controller.velocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;

            if (!grounded) fallSpeed = Mathf.Min(fallSpeed, velocity.y);
            if (grounded && !wasGrounded && fallSpeed < -3.5f)
            {
                // Приземление — двойной шаг погромче.
                Play(DetectSurface(), Mathf.Clamp01(-fallSpeed / 9f) * 0.5f + 0.6f, 0.9f);
                distance = 0f;
            }
            if (grounded) fallSpeed = 0f;
            wasGrounded = grounded;

            if (!grounded || speed < 0.4f)
            {
                // Остановился — следующий шаг прозвучит почти сразу после начала движения.
                distance = Mathf.Min(distance, strideLength.x * 0.5f);
                return;
            }

            distance += speed * Time.deltaTime;
            float run = player != null && player.IsSprinting ? 1f : 0f;
            float stride = Mathf.Lerp(strideLength.x, strideLength.y, run) * 0.5f; // шаг = половина «двойного шага»
            if (distance < stride) return;
            distance -= stride;
            Play(DetectSurface(), Mathf.Lerp(0.75f, 1f, run), Random.Range(0.92f, 1.08f) + run * 0.04f);
        }

        private void Play(Surface surface, float loudness, float pitch)
        {
            AudioClip[] set = clips[surface];
            int index = Random.Range(0, set.Length);
            if (index == lastVariant) index = (index + 1) % set.Length;
            lastVariant = index;
            leftFoot = !leftFoot;
            source.pitch = pitch;
            source.panStereo = leftFoot ? -0.08f : 0.08f;
            source.PlayOneShot(set[index], volume * loudness * SurfaceGain(surface));
        }

        private static float SurfaceGain(Surface surface) => surface switch
        {
            Surface.Leaves => 0.85f,
            Surface.Dirt => 0.9f,
            Surface.Wood => 1f,
            Surface.Stone => 0.8f,
            _ => 0.55f,
        };

        // ───────────────────────────── Поверхность ─────────────────────────────

        private Surface DetectSurface()
        {
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            float reach = controller.height * 0.5f + 0.6f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, reach + 0.3f, groundMask, QueryTriggerInteraction.Ignore))
                return defaultSurface;

            if (hit.collider is TerrainCollider terrainCollider)
                return TerrainSurface(terrainCollider.GetComponent<Terrain>(), hit.point);

            if (surfaceCache.TryGetValue(hit.collider, out Surface cached)) return cached;
            Surface surface = ClassifyObject(hit.collider);
            surfaceCache[hit.collider] = surface;
            return surface;
        }

        private static Surface TerrainSurface(Terrain terrain, Vector3 point)
        {
            if (terrain == null || terrain.terrainData == null) return Surface.Leaves;
            TerrainData data = terrain.terrainData;
            TerrainLayer[] layers = data.terrainLayers;
            if (layers == null || layers.Length == 0) return Surface.Leaves;

            Vector3 local = point - terrain.transform.position;
            int x = Mathf.Clamp(Mathf.RoundToInt(local.x / data.size.x * (data.alphamapWidth - 1)), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt(local.z / data.size.z * (data.alphamapHeight - 1)), 0, data.alphamapHeight - 1);
            float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
            int best = 0;
            for (int i = 1; i < layers.Length; i++)
                if (weights[0, 0, i] > weights[0, 0, best]) best = i;

            string name = layers[best] != null ? layers[best].name.ToLowerInvariant() : "";
            if (Matches(name, "path", "dirt", "mud", "soil", "sand", "road")) return Surface.Dirt;
            if (Matches(name, "rock", "stone", "gravel", "cliff")) return Surface.Stone;
            return Surface.Leaves;
        }

        private Surface ClassifyObject(Collider collider)
        {
            var names = new System.Text.StringBuilder(" ");
            for (Transform t = collider.transform; t != null && names.Length < 300; t = t.parent)
            {
                names.Append(t.name).Append(' ');
                var renderer = t.GetComponent<Renderer>();
                if (renderer != null && renderer.sharedMaterial != null) names.Append(renderer.sharedMaterial.name).Append(' ');
            }
            string all = names.ToString().ToLowerInvariant();

            // Ищем bed как отдельное слово: название комнаты Bedroom есть и в пути до пола.
            if (Matches(all, "rug", "carpet", "ковер", "ковёр", " bed ", "quilt", "mattress", "cloth", "pillow", "sofa")) return Surface.Fabric;
            if (Matches(all, "stone", "rock", "boulder", "concrete", "tile", "pier", "asphalt", "brick", "marble", "metal", "iron"))
                return Surface.Stone;
            if (Matches(all, "wood", "plank", "floor", "porch", "deck", "step", "stair", "parquet", "laminate", "log", "stump", "cabin", "table"))
                return Surface.Wood;
            if (Matches(all, "grass", "ground", "moss", "leaf", "leaves", "terrain")) return Surface.Leaves;
            if (Matches(all, "dirt", "mud", "path", "soil")) return Surface.Dirt;
            return defaultSurface;
        }

        private static bool Matches(string text, params string[] keys)
        {
            foreach (string key in keys)
                if (text.Contains(key)) return true;
            return false;
        }

        // ───────────────────────────── Синтез ─────────────────────────────

        private const int Rate = 44100;

        private static void BuildClips()
        {
            clips = new Dictionary<Surface, AudioClip[]>();
            foreach (Surface surface in System.Enum.GetValues(typeof(Surface)))
            {
                var recordings = GameplayAudio.Load(surface.ToString());
                if (recordings.Length > 0)
                {
                    clips[surface] = recordings;
                    continue;
                }

                var set = new AudioClip[Variants];
                for (int v = 0; v < Variants; v++)
                {
                    var random = new System.Random((int)surface * 1000 + v * 37 + 11);
                    float[] data = surface switch
                    {
                        Surface.Leaves => Leaves(random),
                        Surface.Dirt => Dirt(random),
                        Surface.Wood => Wood(random, creak: v == Variants - 1),
                        Surface.Stone => Stone(random),
                        _ => Fabric(random),
                    };
                    Normalize(data, 0.9f);
                    var clip = AudioClip.Create($"Step_{surface}_{v}", data.Length, 1, Rate, false);
                    clip.SetData(data, 0);
                    set[v] = clip;
                }
                clips[surface] = set;
            }
        }

        private static float Noise(System.Random random) => (float)(random.NextDouble() * 2.0 - 1.0);

        /// <summary>Пятка + носок: две «посадки» с небольшим сдвигом.</summary>
        private static float Contact(float t, float offset, float attack, float decay)
        {
            float local = t - offset;
            if (local < 0f) return 0f;
            return Mathf.Min(1f, local / attack) * Mathf.Exp(-local * decay);
        }

        private static float[] Leaves(System.Random random)
        {
            float length = 0.32f + (float)random.NextDouble() * 0.08f;
            var data = new float[(int)(Rate * length)];
            float toe = 0.05f + (float)random.NextDouble() * 0.03f;
            float low = 0f, crackle = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(random);
                low += 0.25f * (n - low);
                float hiss = n - low; // шуршание — высокие частоты
                float env = Contact(t, 0f, 0.012f, 16f) * 0.8f + Contact(t, toe, 0.02f, 11f);
                // Хруст сухих листьев и веточек — редкие короткие щелчки.
                if (random.NextDouble() < 0.004 * env) crackle = 1f;
                crackle *= 0.86f;
                data[i] = (hiss * 0.55f + low * 0.35f) * env + Noise(random) * crackle * 0.7f;
            }
            return data;
        }

        private static float[] Dirt(System.Random random)
        {
            float length = 0.24f;
            var data = new float[(int)(Rate * length)];
            float toe = 0.045f + (float)random.NextDouble() * 0.025f;
            float low = 0f, mid = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(random);
                low += 0.06f * (n - low);
                mid += 0.3f * (n - mid);
                float thump = Contact(t, 0f, 0.004f, 30f);
                float grit = Contact(t, 0f, 0.01f, 22f) * 0.5f + Contact(t, toe, 0.012f, 20f);
                data[i] = low * 4f * thump + (mid - low) * 0.6f * grit + Mathf.Sin(2f * Mathf.PI * 70f * t) * thump * 0.35f;
            }
            return data;
        }

        private static float[] Wood(System.Random random, bool creak)
        {
            float length = creak ? 0.5f : 0.26f;
            var data = new float[(int)(Rate * length)];
            float toe = 0.06f + (float)random.NextDouble() * 0.03f;
            float body = 105f + (float)random.NextDouble() * 35f;
            float board = 240f + (float)random.NextDouble() * 90f;
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(random);
                low += 0.12f * (n - low);
                float heel = Contact(t, 0f, 0.002f, 38f);
                float ball = Contact(t, toe, 0.003f, 45f) * 0.6f;
                float knock = (heel + ball);
                float tone = Mathf.Sin(2f * Mathf.PI * body * t) * 0.8f + Mathf.Sin(2f * Mathf.PI * board * t) * 0.35f * Mathf.Exp(-t * 25f);
                float click = (n - low) * Contact(t, 0f, 0.001f, 160f) * 0.5f;
                float sample = tone * knock + low * 1.6f * knock + click;
                if (creak)
                {
                    // Скрип старой доски.
                    float c = t - 0.08f;
                    if (c > 0f)
                    {
                        float pitch = 380f + 60f * Mathf.Sin(c * 9f);
                        float saw = Mathf.Repeat(c * pitch, 1f) * 2f - 1f;
                        float shape = Mathf.Sin(Mathf.Clamp01(c / 0.36f) * Mathf.PI);
                        sample += saw * shape * 0.12f * (0.6f + 0.4f * Mathf.Sin(c * 130f));
                    }
                }
                data[i] = sample;
            }
            return data;
        }

        private static float[] Stone(System.Random random)
        {
            float length = 0.18f;
            var data = new float[(int)(Rate * length)];
            float toe = 0.04f + (float)random.NextDouble() * 0.02f;
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(random);
                low += 0.35f * (n - low);
                float tap = Contact(t, 0f, 0.0008f, 90f) + Contact(t, toe, 0.0008f, 110f) * 0.7f;
                data[i] = (n - low) * tap * 0.9f + Mathf.Sin(2f * Mathf.PI * 85f * t) * Contact(t, 0f, 0.002f, 40f) * 0.4f;
            }
            return data;
        }

        private static float[] Fabric(System.Random random)
        {
            float length = 0.2f;
            var data = new float[(int)(Rate * length)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                low += 0.05f * (Noise(random) - low);
                data[i] = low * 3f * (Contact(t, 0f, 0.01f, 28f) + Contact(t, 0.06f, 0.015f, 24f) * 0.6f);
            }
            return data;
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float s in data) max = Mathf.Max(max, Mathf.Abs(s));
            float gain = peak / max;
            int fade = Mathf.Min(data.Length / 4, Rate / 100);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= gain;
                int fromEnd = data.Length - 1 - i;
                if (fromEnd < fade) data[i] *= fromEnd / (float)fade;
            }
        }
    }
}
