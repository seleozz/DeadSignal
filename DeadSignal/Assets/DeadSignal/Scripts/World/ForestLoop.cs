using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadSignal
{
    /// <summary>
    /// После ночёвки тропа от входа продолжается за домом лесничего.
    /// На краях карты путника также возвращает в лес туман.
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
        private ForestTrailPassage passage;
        private ForestAtmosphere atmosphere;
        private ParticleSystem groundMist;
        private ParticleSystem.Particle[] mistParticles;
        private float trailStartZ;
        private Vector3 previousPosition;
        private float lingeringFog;
        private InspectInteractable stone;
        private Rect area;
        private bool hasArea;
        private int blockMask;

        private bool recognizePending;
        public bool RecognizedReturn => recognized > 0;
        private int recognized;
        private float cooldownUntil;

        // Выкинутые вещи — «та же бутылка, которую ты выбросил час назад».
        private Transform vault;
        private readonly Dictionary<InventoryItem, GameObject> copies = new();
        private readonly Dictionary<InventoryItem, int> lastCounts = new();
        private readonly HashSet<InventoryItem> usedThisFrame = new();
        private readonly List<(InventoryItem item, int count)> dropped = new();
        private GameObject returnedItem;

        // ───────────────────────────── Реплики ─────────────────────────────

        private static readonly string[][] RecognizeThoughts =
        {
            new[] { "Это... то же дерево?", "Лента с тем же узлом. Я же шёл к машине." },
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
            trailStartZ = transform.position.z;
            previousPosition = transform.position;

            vault = new GameObject("Forest Loop Vault").transform;
            vault.SetParent(transform, false);
            vault.gameObject.SetActive(false);
        }

        private void Start()
        {
            terrain = Terrain.activeTerrain;
            GameObject treeObject = GameObject.Find("Marked Dead Tree");
            tree = treeObject != null ? treeObject.transform : null;
            atmosphere = FindAnyObjectByType<ForestAtmosphere>();
            groundMist = transform.Find("Ground Mist")?.GetComponent<ParticleSystem>();
            if (groundMist != null) mistParticles = new ParticleSystem.Particle[groundMist.main.maxParticles];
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
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
                inventory.Used -= OnItemUsed;
            }
            if (atmosphere != null) atmosphere.PassageFogDensity = 0f;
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

        private void LateUpdate()
        {
            usedThisFrame.Clear();
            Vector3 position = transform.position;
            Vector3 previous = previousPosition;
            previousPosition = position;
            if (GameClock.Day < startDay || tree == null) return;

            // Подготавливаем второй отрезок, пока игрок спит в домике.
            if (passage == null && terrain != null && tree.parent != null && tree.parent.parent != null)
                passage = new ForestTrailPassage(terrain, trailStartZ, tree.parent.parent);

            float edge = DistanceToEdge(position);
            float edgeFog = 0.9f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(edgeMargin, edgeMargin + 24f, edge));
            lingeringFog = Mathf.MoveTowards(lingeringFog, 0f, Time.deltaTime * 0.22f);
            if (atmosphere != null)
                atmosphere.PassageFogDensity = Mathf.Max(Mathf.Max(edgeFog, lingeringFog), passage?.FogAt(position) ?? 0f);

            if (player.IsInputBlocked || (health != null && health.IsDead)) return;
            UpdateRecognize();
            UpdateReturnedItem();

            if (passage != null && passage.TryCross(previous, position, out Vector3 destination))
            {
                destination.y = position.y + GroundHeight(destination) - GroundHeight(position);
                if (HasHeadroom(destination))
                {
                    Teleport(destination);
                    passage.Crossed();
                    return;
                }
            }

            Vector3 movement = Flat(position - previous);
            if (passage != null && passage.FinishedPassage(position))
                RecordLoop(position, movement.normalized);
            if (edge <= edgeMargin && edge < DistanceToEdge(previous) && Time.time >= cooldownUntil)
                LoopAtEdge(movement.normalized);
        }

        private float DistanceToEdge(Vector3 p)
        {
            if (!hasArea) return float.PositiveInfinity;
            return Mathf.Min(Mathf.Min(p.x - area.xMin, area.xMax - p.x),
                Mathf.Min(p.z - area.yMin, area.yMax - p.z));
        }

        /// <summary>Запустить петлю вручную (DeadSignal → Debug).</summary>
        public void ForceLoop()
        {
            if (tree != null) LoopAtEdge(Flat(transform.forward).normalized);
        }

        private void LoopAtEdge(Vector3 heading)
        {
            if (!FindLanding(heading, out Vector3 landing)) return;
            lingeringFog = 0.9f;
            if (atmosphere != null) atmosphere.PassageFogDensity = lingeringFog;
            Teleport(landing);
            cooldownUntil = Time.time + 3f;
            RecordLoop(landing, heading);
        }

        private void RecordLoop(Vector3 position, Vector3 heading)
        {
            Loops++;
            recognizePending = true;
            ReturnDroppedItem(position, heading);
            Looped?.Invoke(Loops);
        }

        private bool HasHeadroom(Vector3 feet)
        {
            Vector3 center = feet + controller.center;
            Vector3 axis = Vector3.up * (controller.height * 0.5f - controller.radius);
            return !Physics.CheckCapsule(center - axis + Vector3.up * controller.skinWidth,
                center + axis, controller.radius, blockMask, QueryTriggerInteraction.Ignore);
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
                if (DistanceToEdge(p) < edgeMargin + 6f) continue;
                p.y = GroundHeight(p);
                if (!HasHeadroom(p + Vector3.up * 0.05f))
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
            Vector3 displacement = position - transform.position;
            previousPosition = position;
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            transform.position = position;
            if (controller != null) controller.enabled = wasEnabled;
            Physics.SyncTransforms();

            // Частицы у ног симулируются в мировых координатах. Их рисунок тоже проходит через стык.
            if (groundMist != null && groundMist.main.simulationSpace == ParticleSystemSimulationSpace.World)
            {
                int count = groundMist.GetParticles(mistParticles);
                for (int i = 0; i < count; i++) mistParticles[i].position += displacement;
                groundMist.SetParticles(mistParticles, count);
            }
        }

        // ───────────────────────────── Реакции ─────────────────────────────

        private void UpdateRecognize()
        {
            if (!recognizePending) return;
            if (Flat(tree.position - transform.position).magnitude > recognizeDistance) return;
            recognizePending = false;

            // Стадии идут по порядку узнаваний: даже если герой несколько раз развернулся, не дойдя до дерева.
            int stage = recognized++;
            StreamState.Hype(0.06f + 0.02f * Mathf.Min(Loops, 6));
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
