using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// «Лес не отпускает». Со второго дня (после ночёвки в домике) лес закольцовывается:
    /// стоит пойти назад, к входу, или упереться в край леса — сигнал на миг пропадает,
    /// и герой снова выходит к мёртвому дереву с красной лентой, всё тем же курсом, будто шёл прямо.
    ///
    /// С каждым кругом хуже: чат замечает петлю, на камне у поляны проступает имя героя,
    /// выкинутая из рюкзака вещь лежит впереди на тропе, в чат пишут те, кого на стриме нет.
    /// Вешается сам на игрока в лесу (по ForestAtmosphere), сцену пересобирать не нужно.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class ForestLoop : MonoBehaviour
    {
        [Header("Когда")]
        [Tooltip("С какого игрового дня лес начинает закольцовываться.")]
        [SerializeField, Min(1)] private int startDay = 2;

        [Header("Где лес «заворачивает»")]
        [Tooltip("Какую долю пути от дерева обратно к входу можно пройти, прежде чем лес вернёт назад.")]
        [SerializeField, Range(0.2f, 0.95f)] private float exitFraction = 0.55f;
        [Tooltip("За сколько метров до края леса срабатывает петля (вместо невидимой стены).")]
        [SerializeField, Min(2f)] private float edgeMargin = 14f;

        [Header("Куда возвращает")]
        [Tooltip("За сколько метров до дерева герой «выходит» из петли (дерево — прямо по курсу).")]
        [SerializeField, Min(8f)] private float landingDistance = 26f;
        [Tooltip("Боковой сдвиг, чтобы не врезаться прямо в ствол.")]
        [SerializeField, Min(0f)] private float landingSideOffset = 3.5f;
        [Tooltip("На каком расстоянии от дерева герой его «узнаёт».")]
        [SerializeField, Min(2f)] private float recognizeDistance = 10f;

        /// <summary>Сколько раз лес вернул героя назад.</summary>
        public int Loops { get; private set; }
        public static event System.Action<int> Looped;

        private FirstPersonController player;
        private CharacterController controller;
        private PlayerHealth health;
        private PlayerInventory inventory;
        private Terrain terrain;
        private Transform tree;
        private Vector3 entrance;
        private InspectInteractable stone;
        private Rect area;
        private bool hasArea;
        private int blockMask;

        private bool looping, recognizePending;
        private int recognized;
        private float cooldownUntil;
        private Vector3 lastHeading = Vector3.forward;

        // Выкинутые вещи — «та же бутылка, которую ты выбросил час назад».
        private Transform vault;
        private readonly Dictionary<InventoryItem, GameObject> copies = new();
        private readonly Dictionary<InventoryItem, int> lastCounts = new();
        private readonly HashSet<InventoryItem> usedThisFrame = new();
        private readonly List<(InventoryItem item, int count)> dropped = new();
        private GameObject returnedItem;

        // Помехи «сигнал потерян».
        private Canvas glitchCanvas;
        private CanvasGroup glitchGroup;
        private RawImage glitchNoise;
        private TextMeshProUGUI glitchLabel;
        private readonly Image[] strips = new Image[6];
        private Texture2D noiseTexture;
        private AudioSource staticSource;
        private AudioClip staticClip;

        // ───────────────────────────── Реплики ─────────────────────────────

        private static readonly string[][] RecognizeThoughts =
        {
            new[] { "Это... то же дерево?", "Я же от него ушёл. Минут двадцать назад." },
            new[] { "Нет. Нет-нет-нет.", "Я шёл прямо. Всё время прямо." },
            new[] { "Опять лента.", "Камень рядом... на нём что-то проступило." },
            new[] { "Ладно, лес. Я понял.", "Ты меня не выпускаешь." },
        };

        private static readonly string[] LaterThoughts =
        {
            "Опять.", "Сколько раз уже?..", "Дерево. Лента. Снова.", "Компас бы сюда. Хотя он, наверное, тоже врёт.",
            "Тропа та же. Только я — уже не тот же раз.", "Если идти долго, всё равно приходишь сюда.",
        };

        private static readonly (string nick, string text)[][] LoopChat =
        {
            new[] { ("Max228", "ты уже проходил мимо этого дерева"), ("Lera", "это то же самое дерево??") },
            new[] { ("ghosthunter", "ты ходишь по кругу"), ("Nika_R", "разворачивайся, там же был выход"), ("dimon_rf", "GPS глянь") },
            new[] { ("Kira_Night", "ЗУМ НА КАМЕНЬ"), ("Lera", "там твоё имя??"), ("MAMA", "возвращайся домой") },
            new[] { ("stalker_77", "может не уходить пока?"), ("???", "здесь лучше"), ("Max228", "мне не нравится этот стрим") },
        };

        private static readonly string[] LaterChat =
        {
            "опять это дерево", "чел, это уже {0}-й раз", "лес тебя водит", "иди НЕ по тропе", "не иди на свет",
            "я засёк — ровно по кругу", "а если стоять на месте?", "сзади кто-то был", "ты не выйдешь так",
        };

        private static readonly (string nick, string text)[] LaterCreepy =
        {
            ("MAMA", "иди домой"), ("???", "мы не про тебя"), ("MODERATOR", "[сообщение удалено]"),
            ("Зритель", "ещё круг"), ("user_0", "правило №1. не покидайте территорию трансляции"),
        };

        // ───────────────────────────── Жизненный цикл ─────────────────────────────

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            controller = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            inventory = GetComponent<PlayerInventory>();
            blockMask = ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
            entrance = transform.position;

            vault = new GameObject("Forest Loop Vault").transform;
            vault.SetParent(transform, false);
            vault.gameObject.SetActive(false);
        }

        private void Start()
        {
            terrain = Terrain.activeTerrain;
            GameObject treeObject = GameObject.Find("Marked Dead Tree");
            tree = treeObject != null ? treeObject.transform : null;
            GameObject sign = GameObject.Find("Warning Sign");
            if (sign != null) entrance = sign.transform.position;
            GameObject stoneObject = GameObject.Find("Clearing Stone");
            if (stoneObject != null) stone = stoneObject.GetComponentInChildren<InspectInteractable>();
            FindArea();

            if (tree == null)
            {
                Debug.LogWarning("[ForestLoop] В сцене нет «Marked Dead Tree» — петля леса выключена.");
                enabled = false;
                return;
            }

            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
                inventory.Used += OnItemUsed;
                OnInventoryChanged();
            }
            BuildGlitch();
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
                inventory.Used -= OnItemUsed;
            }
            if (glitchCanvas != null) Destroy(glitchCanvas.gameObject);
            if (noiseTexture != null) Destroy(noiseTexture);
            if (staticClip != null) Destroy(staticClip);
        }

        /// <summary>Внутренняя граница леса — по невидимым стенам, которые ставит ForestBuilder.</summary>
        private void FindArea()
        {
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            int walls = 0;
            foreach (BoxCollider box in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
            {
                if (!box.name.StartsWith("Invisible Wall")) continue;
                Bounds b = box.bounds;
                // Стена тонкая вдоль одной оси — по ней и определяем, какую сторону она закрывает.
                if (b.size.x < b.size.z)
                {
                    if (b.center.x < (terrain != null ? terrain.GetPosition().x + terrain.terrainData.size.x * 0.5f : 0f)) minX = Mathf.Min(minX, b.max.x);
                    else maxX = Mathf.Max(maxX, b.min.x);
                }
                else
                {
                    if (b.center.z < (terrain != null ? terrain.GetPosition().z + terrain.terrainData.size.z * 0.5f : 0f)) minZ = Mathf.Min(minZ, b.max.z);
                    else maxZ = Mathf.Max(maxZ, b.min.z);
                }
                walls++;
            }

            if (walls >= 4 && minX < maxX && minZ < maxZ)
            {
                area = Rect.MinMaxRect(minX, minZ, maxX, maxZ);
                hasArea = true;
            }
            else if (terrain != null)
            {
                Vector3 origin = terrain.GetPosition(), size = terrain.terrainData.size;
                area = new Rect(origin.x + 8f, origin.z + 8f, size.x - 16f, size.z - 16f);
                hasArea = true;
            }
        }

        private void Update()
        {
            UpdateGlitchIdle();
            if (looping || tree == null) return;
            if (GameClock.Day < startDay) return;

            Vector3 velocity = controller != null ? Flat(controller.velocity) : Vector3.zero;
            if (velocity.sqrMagnitude > 0.25f) lastHeading = velocity.normalized;

            if (player.IsInputBlocked || (health != null && health.IsDead)) return;

            UpdateRecognize();
            UpdateReturnedItem();

            if (Time.time >= cooldownUntil && IsLeaving(transform.position, velocity))
                StartCoroutine(Loop(lastHeading));
        }

        private void LateUpdate()
        {
            // Падение количества без «использования» в этом кадре — значит, выкинули.
            usedThisFrame.Clear();
        }

        /// <summary>Запустить петлю вручную (отладка: DeadSignal → Debug).</summary>
        public void ForceLoop()
        {
            if (!looping && tree != null) StartCoroutine(Loop(Flat(transform.forward).normalized));
        }

        /// <summary>Герой идёт наружу: назад к входу за «линию» или к краю леса — и именно туда, а не обратно.</summary>
        private bool IsLeaving(Vector3 position, Vector3 velocity)
        {
            if (velocity.sqrMagnitude < 0.25f) return false;
            Vector3 direction = velocity.normalized;
            Vector3 back = Flat(entrance - tree.position);
            float length = back.magnitude;
            if (length > 1f)
            {
                Vector3 backDirection = back / length;
                if (Vector3.Dot(Flat(position - tree.position), backDirection) > length * exitFraction &&
                    Vector3.Dot(direction, backDirection) > 0.2f) return true;
            }
            if (!hasArea) return false;
            return (position.x < area.xMin + edgeMargin && direction.x < -0.2f) || (position.x > area.xMax - edgeMargin && direction.x > 0.2f) ||
                   (position.z < area.yMin + edgeMargin && direction.z < -0.2f) || (position.z > area.yMax - edgeMargin && direction.z > 0.2f);
        }

        /// <summary>Точка внутри «петли»: не за линией выхода и не у края.</summary>
        private bool IsInside(Vector3 position)
        {
            Vector3 back = Flat(entrance - tree.position);
            float length = back.magnitude;
            if (length > 1f && Vector3.Dot(Flat(position - tree.position), back / length) > length * exitFraction - 6f) return false;
            if (!hasArea) return true;
            float margin = edgeMargin + 6f;
            return position.x > area.xMin + margin && position.x < area.xMax - margin &&
                   position.z > area.yMin + margin && position.z < area.yMax - margin;
        }

        // ───────────────────────────── Петля ─────────────────────────────

        private IEnumerator Loop(Vector3 heading)
        {
            if (heading.sqrMagnitude < 0.01f) heading = Flat(transform.forward);
            heading.Normalize();
            if (!FindLanding(heading, out Vector3 landing))
            {
                cooldownUntil = Time.time + 1f;
                yield break;
            }

            looping = true;
            Loops++;
            bool heavy = Loops >= 3;

            // Сигнал «моргает»: на этот кадр-другой и происходит перенос.
            yield return Glitch(0f, 1f, 0.06f, heavy);
            Teleport(landing);
            yield return WaitRealtime(heavy ? 0.35f : 0.12f);
            yield return Glitch(1f, 0f, heavy ? 0.5f : 0.25f, heavy);

            cooldownUntil = Time.time + 3f;
            recognizePending = true;
            ReturnDroppedItem(landing, heading);
            QuestLog.SetProgress("exit", Loops == 1 ? "лес вернул назад" : $"лес вернул назад ×{Loops}");
            StreamState.Hype(0.06f + 0.02f * Mathf.Min(Loops, 6));
            Looped?.Invoke(Loops);
            looping = false;
        }

        /// <summary>Точка в landingDistance до дерева по курсу героя — свободная от стволов и внутри леса.</summary>
        private bool FindLanding(Vector3 heading, out Vector3 landing)
        {
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            float side = Random.value < 0.5f ? -1f : 1f;
            float[] distances = { landingDistance, landingDistance - 4f, landingDistance + 4f, landingDistance - 8f, landingDistance + 8f };
            float[] offsets = { landingSideOffset * side, -landingSideOffset * side, landingSideOffset * 2f * side, -landingSideOffset * 2f * side, 0f };

            foreach (float distance in distances)
            foreach (float offset in offsets)
            {
                Vector3 p = tree.position - heading * Mathf.Max(6f, distance) + right * offset;
                if (!IsInside(p)) continue;
                p.y = GroundHeight(p);
                if (Physics.CheckCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 1.6f, 0.4f, blockMask, QueryTriggerInteraction.Ignore))
                    continue;
                landing = p + Vector3.up * 0.05f;
                return true;
            }
            landing = default;
            return false;
        }

        private float GroundHeight(Vector3 p)
        {
            if (terrain != null) return terrain.SampleHeight(p) + terrain.GetPosition().y;
            return Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, blockMask, QueryTriggerInteraction.Ignore)
                ? hit.point.y : p.y;
        }

        private void Teleport(Vector3 position)
        {
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            transform.position = position;
            if (controller != null) controller.enabled = wasEnabled;
            Physics.SyncTransforms();
        }

        // ───────────────────────────── Реакции ─────────────────────────────

        private void UpdateRecognize()
        {
            if (!recognizePending) return;
            if (Flat(tree.position - transform.position).magnitude > recognizeDistance) return;
            recognizePending = false;

            // Стадии идут по порядку узнаваний: даже если герой несколько раз развернулся, не дойдя до дерева.
            int stage = recognized++;
            if (stage < RecognizeThoughts.Length) player.ShowThoughtSequence(RecognizeThoughts[stage], 2.8f);
            else player.ShowThought(LaterThoughts[Random.Range(0, LaterThoughts.Length)], 3f);

            if (stage == 2) RevealName();
            StartCoroutine(ChatReaction(stage));
        }

        private IEnumerator ChatReaction(int stage)
        {
            if (stage < LoopChat.Length)
            {
                foreach ((string nick, string text) in LoopChat[stage])
                {
                    yield return WaitRealtime(Random.Range(0.8f, 1.8f));
                    bool creepy = nick == "MAMA" || nick == "???" || nick == "MODERATOR" || nick == "Зритель" || nick == "user_0";
                    StreamState.Post(nick, text, creepy ? StreamState.Kind.Creepy : StreamState.Kind.Normal);
                }
                yield break;
            }

            yield return WaitRealtime(Random.Range(0.8f, 1.6f));
            StreamState.PostRandom(string.Format(LaterChat[Random.Range(0, LaterChat.Length)], Loops));
            if (Random.value < 0.45f)
            {
                yield return WaitRealtime(Random.Range(1.2f, 2.4f));
                (string nick, string text) = LaterCreepy[Random.Range(0, LaterCreepy.Length)];
                StreamState.Post(nick, text, StreamState.Kind.Creepy);
            }
        }

        /// <summary>Третий круг: на камне у поляны проступает имя героя.</summary>
        private void RevealName()
        {
            if (stone == null) return;
            stone.SetThoughts(
                new[] { "Царапины стали глубже.", "Четыре буквы.", "Это моё имя." },
                new[] { "Моё имя. Свежие царапины. Кто-то знал, что я приду." });
        }

        // ───────────────────────────── Выкинутые вещи ─────────────────────────────

        private void OnItemUsed(InventoryItem item) => usedThisFrame.Add(item);

        private void OnInventoryChanged()
        {
            if (inventory == null) return;
            var counts = new Dictionary<InventoryItem, int>();
            foreach (PlayerInventory.Slot slot in inventory.Slots)
            {
                if (slot.Item == null) continue;
                counts.TryGetValue(slot.Item, out int count);
                counts[slot.Item] = count + slot.Count;
                // Своя копия «как лежало в мире» — образец в рюкзаке удаляется при выбрасывании.
                if (!copies.ContainsKey(slot.Item) && slot.Template != null)
                {
                    GameObject copy = Instantiate(slot.Template, vault, false);
                    copy.name = slot.Template.name;
                    copy.SetActive(false);
                    copies[slot.Item] = copy;
                }
            }

            foreach (KeyValuePair<InventoryItem, int> previous in lastCounts)
            {
                counts.TryGetValue(previous.Key, out int now);
                if (now < previous.Value && !usedThisFrame.Contains(previous.Key))
                    dropped.Add((previous.Key, previous.Value - now));
            }

            lastCounts.Clear();
            foreach (KeyValuePair<InventoryItem, int> pair in counts) lastCounts[pair.Key] = pair.Value;
        }

        /// <summary>После петли выкинутая вещь лежит впереди — между героем и деревом.</summary>
        private void ReturnDroppedItem(Vector3 landing, Vector3 heading)
        {
            if (returnedItem != null || dropped.Count == 0) return;
            (InventoryItem item, int count) = dropped[dropped.Count - 1];
            dropped.RemoveAt(dropped.Count - 1);
            if (!copies.TryGetValue(item, out GameObject copy) || copy == null) return;

            Vector3 p = landing + heading * 9f;
            p.y = GroundHeight(p) + 0.05f;
            GameObject placed = Instantiate(copy, null);
            SceneManager.MoveGameObjectToScene(placed, gameObject.scene);
            placed.name = copy.name + " (Returned)";
            placed.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (placed.TryGetComponent(out PickupInteractable pickup))
            {
                pickup.Item = item;
                pickup.Count = count;
            }
            placed.SetActive(true);
            returnedItem = placed;
        }

        private void UpdateReturnedItem()
        {
            if (ReferenceEquals(returnedItem, null)) return;
            if (returnedItem != null && returnedItem.activeInHierarchy) return;
            // Подобрали (объект уничтожен или спрятан) — герой узнаёт свою вещь.
            if (returnedItem != null) Destroy(returnedItem);
            returnedItem = null;
            player.ShowThoughtSequence(new[] { "Стоп.", "Это же моя. Я её выкинул. Совсем в другом месте." }, 2.8f);
            StartCoroutine(ReturnedChat());
        }

        private IEnumerator ReturnedChat()
        {
            yield return WaitRealtime(1.2f);
            StreamState.Post("Nika_R", "ЭТО ЖЕ ТА САМАЯ");
            yield return WaitRealtime(1.4f);
            StreamState.Post("ghosthunter", "ты её выкинул час назад, мы видели");
        }

        // ───────────────────────────── Помехи ─────────────────────────────

        private void BuildGlitch()
        {
            glitchCanvas = UiKit.Canvas("Forest Loop Glitch", short.MaxValue - 20);
            glitchGroup = glitchCanvas.GetComponent<CanvasGroup>();
            glitchGroup.alpha = 0f;

            noiseTexture = new Texture2D(128, 128, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "Loop Noise"
            };
            var random = new System.Random(5);
            var pixels = new Color32[128 * 128];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)random.Next(256);
                pixels[i] = new Color32(v, v, v, 255);
            }
            noiseTexture.SetPixels32(pixels);
            noiseTexture.Apply(false, true);

            UiKit.Image(glitchCanvas.transform, "Dim", new Color(0f, 0f, 0f, 0.55f), stretch: true);
            var noiseObject = new GameObject("Noise", typeof(RectTransform), typeof(RawImage));
            noiseObject.transform.SetParent(glitchCanvas.transform, false);
            glitchNoise = noiseObject.GetComponent<RawImage>();
            glitchNoise.texture = noiseTexture;
            glitchNoise.color = new Color(1f, 1f, 1f, 0.35f);
            glitchNoise.raycastTarget = false;
            UiKit.Stretch(glitchNoise.rectTransform);

            for (int i = 0; i < strips.Length; i++)
            {
                strips[i] = UiKit.Image(glitchCanvas.transform, "Strip" + i, Color.clear);
                strips[i].rectTransform.anchorMin = new Vector2(0f, 0.5f);
                strips[i].rectTransform.anchorMax = new Vector2(1f, 0.5f);
            }

            glitchLabel = UiKit.Text(glitchCanvas.transform, "Label", "СИГНАЛ ПОТЕРЯН", 38f, UiKit.Ivory, TextAlignmentOptions.Center);
            glitchLabel.characterSpacing = 16f;
            glitchLabel.rectTransform.sizeDelta = new Vector2(1200f, 60f);
            glitchLabel.alpha = 0f;

            staticSource = gameObject.AddComponent<AudioSource>();
            staticSource.playOnAwake = false;
            staticSource.spatialBlend = 0f;
            staticSource.volume = 0.5f;
            staticClip = StaticClip();
        }

        private IEnumerator Glitch(float from, float to, float seconds, bool heavy)
        {
            if (glitchGroup == null) yield break;
            if (to > from && staticClip != null) staticSource.PlayOneShot(staticClip, heavy ? 0.8f : 0.45f);
            glitchLabel.alpha = heavy ? 1f : 0f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                glitchGroup.alpha = Mathf.Lerp(from, to, t / seconds);
                Shuffle();
                yield return null;
            }
            glitchGroup.alpha = to;
        }

        private void UpdateGlitchIdle()
        {
            if (glitchGroup != null && glitchGroup.alpha > 0f) Shuffle();
        }

        private void Shuffle()
        {
            glitchNoise.uvRect = new Rect(Random.value, Random.value, 9f, 5f);
            foreach (Image strip in strips)
            {
                bool on = Random.value < 0.7f;
                strip.enabled = on;
                if (!on) continue;
                float roll = Random.value;
                Color tint = roll < 0.55f ? UiKit.Ivory : roll < 0.8f ? (Color)new Color32(224, 56, 58, 255) : (Color)new Color32(98, 196, 237, 255);
                strip.color = new Color(tint.r, tint.g, tint.b, Random.Range(0.08f, 0.3f));
                strip.rectTransform.sizeDelta = new Vector2(0f, Random.Range(3f, 60f));
                strip.rectTransform.anchoredPosition = new Vector2(Random.Range(-90f, 90f), Random.Range(-540f, 540f));
            }
            if (glitchLabel.alpha > 0f)
                glitchLabel.rectTransform.anchoredPosition = new Vector2(Random.Range(-6f, 6f), Random.Range(-3f, 3f));
        }

        private static AudioClip StaticClip()
        {
            const int rate = 44100;
            var data = new float[(int)(rate * 0.6f)];
            var random = new System.Random(9);
            float held = 0f, gate = 1f;
            int hold = 1;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                if (i % 1100 == 0) gate = random.NextDouble() < 0.75 ? (float)random.NextDouble() : 0.05f;
                if (i % 400 == 0) hold = 1 + random.Next(8);
                if (i % hold == 0) held = (float)random.NextDouble() * 2f - 1f;
                float env = Mathf.Min(1f, t * 300f) * (1f - Mathf.SmoothStep(0.35f, 0.6f, t));
                data[i] = held * 0.6f * gate * env;
            }
            var clip = AudioClip.Create("Loop Static", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ───────────────────────────── Помощники ─────────────────────────────

        private static IEnumerator WaitRealtime(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }

    /// <summary>Вешает <see cref="ForestLoop"/> на игрока в лесу — как QuestBootstrap вешает сценарий задач.</summary>
    internal static class ForestLoopBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Object.FindAnyObjectByType<ForestAtmosphere>() == null) return;
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null || player.GetComponent<ForestLoop>() != null) return;
            player.gameObject.AddComponent<ForestLoop>();
        }
    }
}
