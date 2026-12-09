using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Живность ночного леса: совы на сухих деревьях (следят за игроком, ухают, улетают при приближении),
    /// стаи птиц над лесом, далёкое уханье, сверчки и редкий хруст ветки за спиной.
    /// Модели собираются из примитивов, все звуки генерируются процедурно. Вешается на игрока автоматически.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ForestWildlife : MonoBehaviour
    {
        [SerializeField, Range(0, 6)] private int owlCount = 3;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        /// <summary>Отдельная громкость птиц и сов — «еле-еле слышно».</summary>
        [SerializeField, Range(0f, 1f)] private float birdVolume = 0.12f;

        private const int Rate = 44100;
        private float OwlVolume => birdVolume * 0.5f;

        private sealed class Owl
        {
            public Transform Root, Snag, Body, Head, WingL, WingR;
            public AudioSource Voice;
            public Vector3 Perch;
            public float NextHoot, NextLook, FlyTime;
            public Quaternion LookTarget;
            public bool Flying, Seen;
            public Vector3 FlyDir;
        }

        private sealed class Flock
        {
            public Transform Root;
            public readonly List<Transform> Birds = new();
            public readonly List<(Transform left, Transform right, float phase)> Wings = new();
            public Vector3 Velocity;
            public AudioSource Voice;
            public float Life, NextCaw;
            public bool Reported;
        }

        private readonly List<Owl> owls = new();
        private readonly List<Flock> flocks = new();
        private readonly System.Random random = new();

        private Terrain terrain;
        private Transform view;
        private Shader lit;
        private Material owlBrown, owlLight, owlEye, owlDark, snagWood, crowBlack;
        private AudioClip[] hoots, caws;
        private AudioClip flap, crickets, snap;
        private AudioSource ambience;

        private float nextFlock, nextDistantHoot, nextSnap;
        private Vector3 lastPosition;
        private float speed;

        private float Rand(float min, float max) => min + (float)random.NextDouble() * (max - min);

        private void Start()
        {
            terrain = Terrain.activeTerrain;
            if (terrain == null) { enabled = false; return; }
            Camera camera = Camera.main != null ? Camera.main : GetComponentInChildren<Camera>();
            view = camera != null ? camera.transform : transform;

            lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            owlBrown = Mat(new Color(0.24f, 0.18f, 0.13f));
            owlLight = Mat(new Color(0.46f, 0.39f, 0.3f));
            owlDark = Mat(new Color(0.08f, 0.07f, 0.06f));
            owlEye = Mat(new Color(0.9f, 0.62f, 0.15f), new Color(0.9f, 0.55f, 0.1f) * 0.9f);
            snagWood = Mat(new Color(0.22f, 0.2f, 0.18f));
            crowBlack = Mat(new Color(0.05f, 0.05f, 0.06f));

            hoots = new[] { Hoot(360f, false, 1), Hoot(330f, true, 2), Hoot(395f, false, 3) };
            caws = new[] { Caw(430f, 4), Caw(520f, 5), Caw(610f, 6) };
            flap = Flap(7);
            snap = Snap(8);
            crickets = Crickets(9);

            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = crickets;
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = 0.07f * volume;
            ambience.playOnAwake = false;
            ambience.Play();

            for (int i = 0; i < owlCount; i++)
            {
                var owl = BuildOwl(i);
                owls.Add(owl);
                Relocate(owl, 16f, 45f);
            }

            lastPosition = transform.position;
            nextFlock = Time.time + Rand(25f, 45f);
            nextDistantHoot = Time.time + Rand(6f, 14f);
            nextSnap = Time.time + Rand(70f, 130f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 position = transform.position;
            speed = Mathf.Lerp(speed, Flat(position - lastPosition).magnitude / dt, dt * 6f);
            lastPosition = position;

            foreach (Owl owl in owls) UpdateOwl(owl, dt);
            UpdateFlocks(dt);

            if (Time.time >= nextFlock)
            {
                nextFlock = Time.time + Rand(45f, 100f);
                SpawnFlock();
            }
            if (Time.time >= nextDistantHoot)
            {
                nextDistantHoot = Time.time + Rand(14f, 32f);
                Vector3 dir = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * Vector3.forward;
                PlayAt(hoots[random.Next(hoots.Length)], position + dir * Rand(40f, 60f) + Vector3.up * 8f, OwlVolume * 0.7f, 8f, 90f, Rand(0.9f, 1.08f));
            }
            if (Time.time >= nextSnap)
            {
                nextSnap = Time.time + Rand(55f, 120f);
                // Хруст ветки за спиной — главный «пугач».
                Vector3 back = -Flat(view.forward).normalized;
                Vector3 dir = Quaternion.Euler(0f, Rand(-40f, 40f), 0f) * back;
                PlayAt(snap, position + dir * Rand(8f, 14f), 0.8f * volume, 3f, 40f, Rand(0.85f, 1.15f));
                if (random.NextDouble() < 0.7) StreamState.React(StreamState.Event.TwigSnap);
            }
        }

        // ───────────────────────────── Совы ─────────────────────────────

        private void UpdateOwl(Owl owl, float dt)
        {
            Vector3 player = view.position;
            if (!owl.Flying)
            {
                Vector3 toPlayer = player - owl.Head.position;
                float distance = toPlayer.magnitude;

                // Голова поворачивается рывками — как у настоящей совы.
                if (distance < 32f && Time.time >= owl.NextLook)
                {
                    owl.NextLook = Time.time + Rand(0.4f, 1.4f);
                    owl.LookTarget = Quaternion.LookRotation(toPlayer.normalized + Vector3.up * 0.05f);
                }
                owl.Head.rotation = Quaternion.Slerp(owl.Head.rotation, owl.LookTarget, dt * 9f);

                if (distance < 45f && Time.time >= owl.NextHoot)
                {
                    owl.NextHoot = Time.time + Rand(7f, 18f);
                    owl.Voice.pitch = Rand(0.94f, 1.06f);
                    owl.Voice.PlayOneShot(hoots[random.Next(hoots.Length)], 1f);
                }

                if (!owl.Seen && distance < 22f && Vector3.Angle(view.forward, owl.Head.position - player) < 16f)
                {
                    owl.Seen = true;
                    StreamState.React(StreamState.Event.OwlSeen);
                }

                if (distance < 5.5f || (distance < 11f && speed > 4.2f))
                {
                    owl.Flying = true;
                    owl.FlyTime = 0f;
                    Vector3 away = Flat(owl.Root.position - player).normalized;
                    owl.FlyDir = (away + Quaternion.Euler(0f, 90f, 0f) * away * Rand(-0.6f, 0.6f)).normalized;
                    owl.Voice.pitch = Rand(0.9f, 1.1f);
                    owl.Voice.PlayOneShot(flap, 1f);
                    if (random.NextDouble() < 0.6) StreamState.React(StreamState.Event.OwlFled);
                }
                else if (Flat(owl.Root.position - player).magnitude > 85f)
                    Relocate(owl, 20f, 50f);
                return;
            }

            owl.FlyTime += dt;
            float climb = Mathf.Max(0.6f, 3.6f - owl.FlyTime * 0.7f);
            Vector3 velocity = owl.FlyDir * Mathf.Min(8f, 3f + owl.FlyTime * 6f) + Vector3.up * climb;
            owl.Root.position += velocity * dt;
            owl.Root.rotation = Quaternion.Slerp(owl.Root.rotation, Quaternion.LookRotation(velocity.normalized), dt * 6f);
            owl.Head.localRotation = Quaternion.Slerp(owl.Head.localRotation, Quaternion.identity, dt * 6f);
            owl.Body.localRotation = Quaternion.Euler(35f, 0f, 0f);
            float beat = Mathf.Sin(owl.FlyTime * (owl.FlyTime < 1.5f ? 19f : 11f)) * 55f;
            owl.WingL.localRotation = Quaternion.Euler(0f, 0f, -75f + beat);
            owl.WingR.localRotation = Quaternion.Euler(0f, 0f, 75f - beat);

            if (owl.FlyTime > 7f) Relocate(owl, 25f, 50f);
        }

        /// <summary>Переносит сухое дерево с совой в новое место вокруг игрока (желательно вне поля зрения).</summary>
        private void Relocate(Owl owl, float minDistance, float maxDistance)
        {
            Vector3 player = transform.position;
            Vector3 forward = Flat(view.forward).normalized;
            Vector3 best = Vector3.zero;
            bool found = false;
            for (int attempt = 0; attempt < 40 && !found; attempt++)
            {
                Vector3 dir = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * Vector3.forward;
                if (attempt < 25 && Vector3.Dot(dir, forward) > 0.35f) continue; // не появляться прямо перед глазами
                Vector3 p = player + dir * Rand(minDistance, maxDistance);
                if (!OnTerrain(p)) continue;
                p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                if (Physics.CheckSphere(p + Vector3.up * 2.2f, 0.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = p;
                found = true;
            }
            if (!found)
            {
                owl.Root.gameObject.SetActive(false);
                owl.Snag.gameObject.SetActive(false);
                return;
            }

            owl.Snag.gameObject.SetActive(true);
            owl.Root.gameObject.SetActive(true);
            owl.Snag.SetPositionAndRotation(best - Vector3.up * 0.15f, Quaternion.Euler(Rand(-3f, 3f), Rand(0f, 360f), Rand(-3f, 3f)));
            owl.Root.SetPositionAndRotation(owl.Snag.TransformPoint(owl.Perch), Quaternion.Euler(0f, owl.Snag.eulerAngles.y + Rand(-120f, 120f), 0f));
            owl.Body.localRotation = Quaternion.identity;
            owl.Head.localRotation = Quaternion.identity;
            owl.LookTarget = owl.Head.rotation;
            owl.WingL.localRotation = Quaternion.identity;
            owl.WingR.localRotation = Quaternion.identity;
            owl.Flying = false;
            owl.Seen = false;
            owl.NextHoot = Time.time + Rand(2f, 9f);
        }

        private Owl BuildOwl(int index)
        {
            var owl = new Owl();

            // Сухое дерево-«насест».
            owl.Snag = new GameObject("Owl Snag " + index).transform;
            float height = Rand(3.2f, 4.6f);
            Part(PrimitiveType.Cylinder, owl.Snag, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.24f, height * 0.5f, 0.24f), snagWood, keepCollider: true);
            Part(PrimitiveType.Cylinder, owl.Snag, new Vector3(0f, height + 0.25f, 0.05f), new Vector3(0.17f, 0.3f, 0.17f), snagWood)
                .localRotation = Quaternion.Euler(18f, 0f, 0f);
            Part(PrimitiveType.Cylinder, owl.Snag, new Vector3(0.6f, height * 0.78f, 0f), new Vector3(0.08f, 0.6f, 0.08f), snagWood)
                .localRotation = Quaternion.Euler(0f, 0f, 84f);
            Part(PrimitiveType.Cylinder, owl.Snag, new Vector3(-0.4f, height * 0.55f, 0.2f), new Vector3(0.06f, 0.4f, 0.06f), snagWood)
                .localRotation = Quaternion.Euler(20f, 0f, -60f);
            owl.Perch = new Vector3(0.7f, height * 0.78f + 0.07f, 0f);

            // Сова (~45 см).
            owl.Root = new GameObject("Owl " + index).transform;
            owl.Body = new GameObject("Body").transform;
            owl.Body.SetParent(owl.Root, false);
            Part(PrimitiveType.Sphere, owl.Body, new Vector3(0f, 0.17f, 0f), new Vector3(0.24f, 0.34f, 0.22f), owlBrown);
            Part(PrimitiveType.Sphere, owl.Body, new Vector3(0f, 0.15f, 0.06f), new Vector3(0.18f, 0.26f, 0.12f), owlLight);
            Part(PrimitiveType.Cube, owl.Body, new Vector3(0f, 0.02f, -0.1f), new Vector3(0.1f, 0.03f, 0.14f), owlBrown)
                .localRotation = Quaternion.Euler(-30f, 0f, 0f);
            for (int s = -1; s <= 1; s += 2)
                Part(PrimitiveType.Cube, owl.Body, new Vector3(s * 0.04f, 0f, 0.05f), new Vector3(0.03f, 0.015f, 0.05f), owlDark);

            owl.Head = new GameObject("Head").transform;
            owl.Head.SetParent(owl.Body, false);
            owl.Head.localPosition = new Vector3(0f, 0.36f, 0f);
            Part(PrimitiveType.Sphere, owl.Head, Vector3.zero, new Vector3(0.23f, 0.2f, 0.21f), owlBrown);
            Part(PrimitiveType.Sphere, owl.Head, new Vector3(0f, -0.005f, 0.075f), new Vector3(0.19f, 0.16f, 0.07f), owlLight);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(PrimitiveType.Sphere, owl.Head, new Vector3(s * 0.045f, 0.01f, 0.105f), Vector3.one * 0.045f, owlEye);
                Part(PrimitiveType.Sphere, owl.Head, new Vector3(s * 0.045f, 0.01f, 0.125f), Vector3.one * 0.018f, owlDark);
                Part(PrimitiveType.Cube, owl.Head, new Vector3(s * 0.07f, 0.105f, -0.01f), new Vector3(0.03f, 0.07f, 0.03f), owlBrown)
                    .localRotation = Quaternion.Euler(0f, 0f, -s * 22f);
            }
            Part(PrimitiveType.Cube, owl.Head, new Vector3(0f, -0.03f, 0.115f), new Vector3(0.02f, 0.035f, 0.025f), owlDark)
                .localRotation = Quaternion.Euler(20f, 0f, 0f);

            owl.WingL = Wing(owl.Body, -1);
            owl.WingR = Wing(owl.Body, 1);

            owl.Voice = owl.Head.gameObject.AddComponent<AudioSource>();
            Setup3D(owl.Voice, OwlVolume, 3f, 45f);
            return owl;
        }

        private Transform Wing(Transform body, int side)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(body, false);
            pivot.localPosition = new Vector3(side * 0.11f, 0.27f, -0.01f);
            Part(PrimitiveType.Sphere, pivot, new Vector3(side * 0.015f, -0.12f, -0.01f), new Vector3(0.06f, 0.27f, 0.18f), owlBrown);
            return pivot;
        }

        // ───────────────────────────── Птицы ─────────────────────────────

        private void SpawnFlock()
        {
            var flock = new Flock();
            Vector3 dir = Quaternion.Euler(0f, Rand(0f, 360f), 0f) * Vector3.forward;
            Vector3 start = transform.position - dir * 75f + Quaternion.Euler(0f, 90f, 0f) * dir * Rand(-25f, 25f) + Vector3.up * Rand(20f, 32f);
            flock.Root = new GameObject("Bird Flock").transform;
            flock.Root.position = start;
            flock.Velocity = Quaternion.Euler(0f, Rand(-12f, 12f), 0f) * dir * Rand(9f, 13f);
            flock.Root.rotation = Quaternion.LookRotation(flock.Velocity);

            int count = random.Next(5, 10);
            for (int i = 0; i < count; i++)
            {
                var bird = new GameObject("Bird").transform;
                bird.SetParent(flock.Root, false);
                bird.localPosition = new Vector3(Rand(-6f, 6f), Rand(-2.5f, 2.5f), -Mathf.Abs(Rand(-1f, 1f)) * i * 1.3f);
                bird.localScale = Vector3.one * Rand(0.85f, 1.15f);
                Part(PrimitiveType.Sphere, bird, Vector3.zero, new Vector3(0.12f, 0.1f, 0.32f), crowBlack);
                Part(PrimitiveType.Sphere, bird, new Vector3(0f, 0.03f, 0.17f), Vector3.one * 0.09f, crowBlack);
                Part(PrimitiveType.Cube, bird, new Vector3(0f, 0f, -0.2f), new Vector3(0.1f, 0.01f, 0.12f), crowBlack);
                Transform left = BirdWing(bird, -1), right = BirdWing(bird, 1);
                flock.Birds.Add(bird);
                flock.Wings.Add((left, right, Rand(0f, 6.28f)));
            }

            flock.Voice = flock.Root.gameObject.AddComponent<AudioSource>();
            Setup3D(flock.Voice, birdVolume * 0.6f, 6f, 90f);
            flock.NextCaw = Time.time + Rand(0.5f, 1.5f);
            flocks.Add(flock);
        }

        private Transform BirdWing(Transform bird, int side)
        {
            var pivot = new GameObject("Wing").transform;
            pivot.SetParent(bird, false);
            pivot.localPosition = new Vector3(side * 0.05f, 0.02f, 0.02f);
            Part(PrimitiveType.Cube, pivot, new Vector3(side * 0.22f, 0f, 0f), new Vector3(0.42f, 0.012f, 0.15f), crowBlack);
            return pivot;
        }

        private void UpdateFlocks(float dt)
        {
            for (int f = flocks.Count - 1; f >= 0; f--)
            {
                Flock flock = flocks[f];
                flock.Life += dt;
                flock.Root.position += flock.Velocity * dt;
                for (int i = 0; i < flock.Wings.Count; i++)
                {
                    var (left, right, phase) = flock.Wings[i];
                    // Взмахи + короткое планирование.
                    float glide = Mathf.Sin(flock.Life * 0.9f + phase) > 0.6f ? 0.15f : 1f;
                    float beat = Mathf.Sin(flock.Life * 15f + phase) * 40f * glide;
                    left.localRotation = Quaternion.Euler(0f, 0f, -beat);
                    right.localRotation = Quaternion.Euler(0f, 0f, beat);
                    flock.Birds[i].localPosition += Vector3.up * (Mathf.Sin(flock.Life * 2f + phase) * 0.15f * dt);
                }

                if (Time.time >= flock.NextCaw && flock.Life < 13f)
                {
                    flock.NextCaw = Time.time + Rand(0.4f, 1.6f);
                    flock.Voice.pitch = Rand(0.9f, 1.12f);
                    flock.Voice.PlayOneShot(caws[random.Next(caws.Length)], 1f);
                }

                if (!flock.Reported && Flat(flock.Root.position - transform.position).magnitude < 25f)
                {
                    flock.Reported = true;
                    StreamState.React(StreamState.Event.BirdsPassed);
                }

                if (flock.Life > 17f)
                {
                    Destroy(flock.Root.gameObject);
                    flocks.RemoveAt(f);
                }
            }
        }

        // ───────────────────────────── Утилиты ─────────────────────────────

        private Material Mat(Color color, Color? emission = null)
        {
            var material = new Material(lit) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            material.enableInstancing = true;
            return material;
        }

        private static Transform Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            if (!keepCollider) Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private static void Setup3D(AudioSource source, float sourceVolume, float minDistance, float maxDistance)
        {
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.volume = sourceVolume;
        }

        private void PlayAt(AudioClip clip, Vector3 position, float clipVolume, float minDistance, float maxDistance, float pitch)
        {
            var go = new GameObject("Wildlife Sound");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            Setup3D(source, clipVolume, minDistance, maxDistance);
            source.pitch = pitch;
            source.clip = clip;
            source.Play();
            Destroy(go, clip.length / Mathf.Max(0.5f, pitch) + 0.2f);
        }

        private bool OnTerrain(Vector3 p)
        {
            Vector3 origin = terrain.transform.position, size = terrain.terrainData.size;
            return p.x > origin.x + 4f && p.z > origin.z + 4f && p.x < origin.x + size.x - 4f && p.z < origin.z + size.z - 4f;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // ───────────────────────────── Процедурные звуки ─────────────────────────────

        private static AudioClip MakeClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Уханье: короткое «ху» — пауза — длинное дрожащее «ху-у-у».</summary>
        private static AudioClip Hoot(float pitch, bool triple, int seed)
        {
            var noise = new System.Random(seed);
            float length = triple ? 1.6f : 1.25f;
            var data = new float[(int)(Rate * length)];
            var notes = new List<(float start, float duration, float f0, float f1)>
            {
                (0.02f, 0.16f, pitch * 1.06f, pitch),
                (0.34f, 0.7f, pitch * 1.02f, pitch * 0.9f),
            };
            if (triple) notes.Add((1.12f, 0.32f, pitch * 0.98f, pitch * 0.86f));

            foreach (var (start, duration, f0, f1) in notes)
            {
                double phase = 0;
                int from = (int)(start * Rate), count = (int)(duration * Rate);
                for (int i = 0; i < count && from + i < data.Length; i++)
                {
                    float t = i / (float)count;
                    float f = Mathf.Lerp(f0, f1, t) * (1f + Mathf.Sin(i / (float)Rate * Mathf.PI * 2f * 6f) * 0.012f * t);
                    phase += 2 * System.Math.PI * f / Rate;
                    float env = Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01((1f - t) / 0.35f);
                    float breath = ((float)noise.NextDouble() * 2f - 1f) * 0.06f;
                    data[from + i] += ((float)System.Math.Sin(phase) + 0.25f * (float)System.Math.Sin(phase * 2) + breath) * env * 0.55f;
                }
            }
            return MakeClip("OwlHoot", data);
        }

        /// <summary>Хлопанье крыльев: серия глухих шумовых ударов, затухающая.</summary>
        private static AudioClip Flap(int seed)
        {
            var noise = new System.Random(seed);
            var data = new float[(int)(Rate * 1.5f)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = 0f;
                for (int k = 0; k < 12; k++)
                {
                    float beat = 0.03f + k * (0.085f + k * 0.006f);
                    float d = (t - beat) / 0.028f;
                    env += Mathf.Exp(-d * d) * (1f - k / 13f);
                }
                low += (((float)noise.NextDouble() * 2f - 1f) - low) * 0.12f;
                data[i] = low * env * 1.6f;
            }
            return MakeClip("OwlFlap", data);
        }

        /// <summary>Карканье: хриплый пилообразный тон с падающей высотой.</summary>
        private static AudioClip Caw(float pitch, int seed)
        {
            var noise = new System.Random(seed);
            const float length = 0.34f;
            var data = new float[(int)(Rate * length)];
            double phase = 0;
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                float f = pitch * (1.05f - 0.28f * t);
                phase += f / Rate;
                float saw = (float)(phase - System.Math.Floor(phase)) * 2f - 1f;
                float rough = 0.65f + 0.35f * Mathf.Sin(i / (float)Rate * Mathf.PI * 2f * 38f);
                float raw = (saw * 0.6f + ((float)noise.NextDouble() * 2f - 1f) * 0.35f) * rough;
                low += (raw - low) * 0.35f;
                float env = Mathf.Clamp01(t / 0.06f) * Mathf.Clamp01((1f - t) / 0.4f);
                data[i] = low * env * 0.6f;
            }
            return MakeClip("BirdCaw", data);
        }

        /// <summary>Хруст ветки: два сухих щелчка и глухой удар.</summary>
        private static AudioClip Snap(int seed)
        {
            var noise = new System.Random(seed);
            var data = new float[(int)(Rate * 0.4f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = (float)noise.NextDouble() * 2f - 1f;
                float crack = Mathf.Exp(-t / 0.006f) + 0.6f * (t > 0.035f ? Mathf.Exp(-(t - 0.035f) / 0.008f) : 0f)
                              + 0.25f * (t > 0.09f ? Mathf.Exp(-(t - 0.09f) / 0.01f) : 0f);
                float thump = Mathf.Sin(t * Mathf.PI * 2f * 85f) * Mathf.Exp(-t / 0.05f) * 0.5f;
                data[i] = (n * crack + thump) * 0.8f;
            }
            return MakeClip("TwigSnap", data);
        }

        /// <summary>Петля сверчков: несколько особей с разной частотой и ритмом.</summary>
        private static AudioClip Crickets(int seed)
        {
            var noise = new System.Random(seed);
            const float length = 8f;
            var data = new float[(int)(Rate * length)];
            float[] frequencies = { 4300f, 4750f, 3950f, 5100f };
            foreach (float frequency in frequencies)
            {
                float period = 0.45f + (float)noise.NextDouble() * 0.5f;
                float gain = 0.12f + (float)noise.NextDouble() * 0.1f;
                for (float chirp = (float)noise.NextDouble() * period; chirp < length - 0.3f; chirp += period * (0.85f + (float)noise.NextDouble() * 0.3f))
                {
                    if (noise.NextDouble() < 0.18) continue; // паузы — чтобы не звучало как метроном
                    for (int pulse = 0; pulse < 3; pulse++)
                    {
                        int from = (int)((chirp + pulse * 0.042f) * Rate), count = (int)(0.024f * Rate);
                        for (int i = 0; i < count && from + i < data.Length; i++)
                        {
                            float t = i / (float)count;
                            float env = Mathf.Sin(t * Mathf.PI);
                            data[from + i] += Mathf.Sin((from + i) / (float)Rate * Mathf.PI * 2f * frequency) * env * gain;
                        }
                    }
                }
            }
            return MakeClip("Crickets", data);
        }
    }
}
