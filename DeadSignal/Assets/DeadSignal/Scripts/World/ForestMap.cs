using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Бумажная карта леса на M. Рисуется из террейна при первом открытии: рельеф (горизонтали),
    /// густота леса по реальным деревьям, тропа, домик лесничего, место старта и «вы здесь».
    /// Со второго дня метка игрока иногда врёт — GPS сходит с ума.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class ForestMap : MonoBehaviour
    {
        private const int Size = 512;
        private const float MapPixels = 820f;

        [SerializeField] private Key toggleKey = Key.M;

        private FirstPersonController player;
        private Terrain terrain;
        private Vector3 spawn;
        private Canvas canvas;
        private CanvasGroup group;
        private RawImage mapImage;
        private RectTransform playerMarker, cabinMarker, startMarker;
        private TextMeshProUGUI gpsLabel;
        private Texture2D mapTexture, arrowTexture;
        private Transform cabin;
        private bool open;
        private float openedAt;
        private Vector2 glitchOffset;
        private float nextGlitch;

        public bool IsOpen => open;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            spawn = transform.position;
        }

        private void OnDestroy()
        {
            if (open) player.SetGameplayInputBlocked(false);
            if (canvas != null) Destroy(canvas.gameObject);
            if (mapTexture != null) Destroy(mapTexture);
            if (arrowTexture != null) Destroy(arrowTexture);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!open)
            {
                if (keyboard[toggleKey].wasPressedThisFrame && player.HasGameplayFocus) Open();
                return;
            }
            if (keyboard[toggleKey].wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) Close();
            else UpdateMarkers();
        }

        private void Open()
        {
            terrain = Terrain.activeTerrain;
            if (terrain == null || terrain.terrainData == null)
            {
                player.ShowThought("Карты этого места у меня нет.", 2f);
                return;
            }
            if (canvas == null) Build();
            open = true;
            openedAt = Time.unscaledTime;
            canvas.enabled = true;
            player.SetGameplayInputBlocked(true);
            StreamState.React(StreamState.Event.MapOpened);
            UpdateMarkers();
        }

        private void Close()
        {
            open = false;
            canvas.enabled = false;
            player.SetGameplayInputBlocked(false);
        }

        private void UpdateMarkers()
        {
            group.alpha = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.2f);

            // День 2+: GPS иногда показывает не туда.
            if (GameClock.Day >= 2 && Time.unscaledTime > nextGlitch)
            {
                nextGlitch = Time.unscaledTime + Random.Range(1.5f, 4f);
                glitchOffset = Random.value < 0.45f ? Random.insideUnitCircle * 0.35f : Vector2.zero;
            }
            bool lost = glitchOffset != Vector2.zero;
            playerMarker.anchoredPosition = WorldToMap(transform.position) + glitchOffset * MapPixels;
            playerMarker.localRotation = Quaternion.Euler(0f, 0f, -transform.eulerAngles.y);
            gpsLabel.text = lost
                ? "<color=#E0383A>GPS: местоположение не определено</color>"
                : $"GPS: сигнал слабый  ·  ДЕНЬ {GameClock.Day}  ·  {GameClock.TimeText}";
            if (cabin != null) cabinMarker.anchoredPosition = WorldToMap(cabin.position);
            startMarker.anchoredPosition = WorldToMap(spawn);
        }

        private Vector2 WorldToMap(Vector3 world)
        {
            TerrainData data = terrain.terrainData;
            Vector3 local = world - terrain.transform.position;
            float u = Mathf.Clamp01(local.x / data.size.x), v = Mathf.Clamp01(local.z / data.size.z);
            return new Vector2((u - 0.5f) * MapPixels, (v - 0.5f) * MapPixels);
        }

        // ───────────────────────────── Рисование ─────────────────────────────

        private void Build()
        {
            GameObject cabinObject = GameObject.Find("Forester Cabin");
            cabin = cabinObject != null ? cabinObject.transform : null;
            mapTexture = PaintMap();
            arrowTexture = ArrowTexture();

            canvas = UiKit.Canvas("Forest Map", 125);
            group = canvas.GetComponent<CanvasGroup>();
            UiKit.Image(canvas.transform, "Dim", new Color(0.01f, 0.012f, 0.015f, 0.88f), stretch: true);

            var title = UiKit.Text(canvas.transform, "Title", "КАРТА", 40f, UiKit.Ivory, TextAlignmentOptions.Center);
            title.characterSpacing = 10f;
            title.rectTransform.anchoredPosition = new Vector2(0f, 490f);
            title.rectTransform.sizeDelta = new Vector2(800f, 56f);
            var subtitle = UiKit.Text(canvas.transform, "Subtitle", "распечатал перед выездом. на всякий случай", 19f, UiKit.Muted,
                TextAlignmentOptions.Center);
            subtitle.fontStyle = FontStyles.Italic;
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, 452f);
            subtitle.rectTransform.sizeDelta = new Vector2(800f, 30f);

            RectTransform paper = UiKit.Rect(canvas.transform, "Paper", new Vector2(0f, -10f), new Vector2(MapPixels + 24f, MapPixels + 24f));
            UiKit.Image(paper, "Shadow", new Color(0f, 0f, 0f, 0.6f), stretch: true).rectTransform.anchoredPosition = new Vector2(8f, -8f);
            UiKit.Image(paper, "Border", new Color32(176, 158, 120, 255), stretch: true);
            mapImage = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            mapImage.transform.SetParent(paper, false);
            mapImage.rectTransform.sizeDelta = new Vector2(MapPixels, MapPixels);
            mapImage.texture = mapTexture;
            mapImage.raycastTarget = false;
            RectTransform markers = mapImage.rectTransform;

            startMarker = MarkerLabel(markers, "Start", "X", 30f, new Color32(120, 40, 30, 255));
            var startCaption = UiKit.Text(startMarker, "Caption", "машина", 15f, new Color32(90, 60, 40, 255), TextAlignmentOptions.Top);
            startCaption.rectTransform.anchoredPosition = new Vector2(0f, -26f);
            startCaption.rectTransform.sizeDelta = new Vector2(140f, 22f);

            cabinMarker = UiKit.Rect(markers, "Cabin", Vector2.zero, new Vector2(22f, 22f));
            UiKit.Image(cabinMarker, "Roof", new Color32(70, 44, 28, 255), stretch: true).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var cabinCaption = UiKit.Text(cabinMarker, "Caption", "домик лесничего?", 15f, new Color32(70, 44, 28, 255), TextAlignmentOptions.Top);
            cabinCaption.rectTransform.anchoredPosition = new Vector2(0f, -28f);
            cabinCaption.rectTransform.sizeDelta = new Vector2(200f, 22f);
            cabinMarker.gameObject.SetActive(cabin != null);

            playerMarker = UiKit.Rect(markers, "You", Vector2.zero, new Vector2(30f, 30f));
            var pulse = UiKit.RoundedImage(playerMarker, "Halo", new Color(0.85f, 0.15f, 0.12f, 0.25f));
            UiKit.Stretch(pulse.rectTransform, -8f);
            var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            arrow.transform.SetParent(playerMarker, false);
            arrow.texture = arrowTexture;
            arrow.rectTransform.sizeDelta = new Vector2(30f, 30f);
            arrow.raycastTarget = false;

            // Легенда и подсказки.
            var legend = UiKit.Text(canvas.transform, "Legend",
                "<color=#D9302A>●</color>  вы здесь\n<color=#B07A4A>—</color>  тропа\n<color=#7E8A64>●</color>  густой лес\n" +
                "<color=#B04030>X</color>  где оставил машину\n<color=#8C6A44>●</color>  домик", 19f, UiKit.Ivory);
            legend.lineSpacing = 10f;
            legend.rectTransform.anchoredPosition = new Vector2(650f, 120f);
            legend.rectTransform.sizeDelta = new Vector2(320f, 200f);

            gpsLabel = UiKit.Text(canvas.transform, "Gps", "", 18f, UiKit.Muted, TextAlignmentOptions.Center);
            gpsLabel.rectTransform.anchoredPosition = new Vector2(0f, -455f);
            gpsLabel.rectTransform.sizeDelta = new Vector2(900f, 28f);
            var hint = UiKit.Text(canvas.transform, "Hint", "<color=#62C4ED>M</color> / <color=#62C4ED>Esc</color>  закрыть", 18f, UiKit.Muted,
                TextAlignmentOptions.Center);
            hint.rectTransform.anchoredPosition = new Vector2(0f, -490f);
            hint.rectTransform.sizeDelta = new Vector2(600f, 28f);

            canvas.enabled = false;
        }

        private static RectTransform MarkerLabel(RectTransform parent, string name, string text, float size, Color color)
        {
            RectTransform rect = UiKit.Rect(parent, name, Vector2.zero, new Vector2(40f, 40f));
            var label = UiKit.Text(rect, "Glyph", text, size, color, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            UiKit.Stretch(label.rectTransform);
            return rect;
        }

        private Texture2D PaintMap()
        {
            TerrainData data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;

            // Густота леса по реальным деревьям.
            const int grid = 128;
            var density = new float[grid * grid];
            GameObject trees = GameObject.Find("Trees");
            if (trees != null)
                foreach (Transform tree in trees.transform)
                {
                    Vector3 p = tree.position - origin;
                    int gx = Mathf.FloorToInt(p.x / data.size.x * grid), gz = Mathf.FloorToInt(p.z / data.size.z * grid);
                    if (gx >= 0 && gz >= 0 && gx < grid && gz < grid) density[gz * grid + gx] += 1f;
                }
            for (int pass = 0; pass < 3; pass++) density = Blur(density, grid);
            float maxDensity = 0.001f;
            foreach (float d in density) maxDensity = Mathf.Max(maxDensity, d);

            // Тропа — по слою террейна с «path/dirt» в названии.
            int pathLayer = -1;
            TerrainLayer[] layers = data.terrainLayers;
            for (int i = 0; i < layers.Length; i++)
            {
                string n = layers[i] != null ? layers[i].name.ToLowerInvariant() : "";
                if (n.Contains("path") || n.Contains("dirt")) pathLayer = i;
            }
            float[,,] alpha = pathLayer >= 0 ? data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight) : null;

            Color paper = new Color32(206, 188, 150, 255), forest = new Color32(126, 138, 100, 255),
                path = new Color32(150, 98, 58, 255), contour = new Color32(150, 128, 92, 255), ink = new Color32(92, 74, 52, 255);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x / (Size - 1f), v = y / (Size - 1f);
                float height = data.GetInterpolatedHeight(u, v);
                float d = Sample(density, grid, u, v) / maxDensity;
                float grain = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.06f + Mathf.PerlinNoise(x * 0.5f, y * 0.5f) * 0.03f;
                Color c = paper * (0.95f + grain);
                c = Color.Lerp(c, forest, Mathf.SmoothStep(0.15f, 0.8f, d) * 0.75f);

                // Горизонтали каждые 2 м, каждая пятая — темнее.
                float level = height / 2f;
                float frac = Mathf.Abs(level - Mathf.Round(level));
                float slope = data.GetSteepness(u, v);
                if (frac < 0.05f + slope * 0.002f)
                    c = Color.Lerp(c, Mathf.RoundToInt(level) % 5 == 0 ? ink : contour, 0.55f);

                if (alpha != null)
                {
                    int ax = Mathf.Clamp(Mathf.RoundToInt(u * (data.alphamapWidth - 1)), 0, data.alphamapWidth - 1);
                    int ay = Mathf.Clamp(Mathf.RoundToInt(v * (data.alphamapHeight - 1)), 0, data.alphamapHeight - 1);
                    float w = alpha[ay, ax, pathLayer];
                    c = Color.Lerp(c, path, Mathf.SmoothStep(0.35f, 0.75f, w));
                }

                // Сгибы бумаги и потемневшие края.
                float fold = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f));
                if (fold < 0.002f) c *= 0.9f;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                c *= Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0f, 0.08f, edge));
                c.a = 1f;
                pixels[y * Size + x] = c;
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, name = "Forest Map" };
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float Sample(float[] grid, int size, float u, float v)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(u * (size - 1)), 0, size - 1), y = Mathf.Clamp(Mathf.RoundToInt(v * (size - 1)), 0, size - 1);
            return grid[y * size + x];
        }

        private static float[] Blur(float[] source, int size)
        {
            var result = new float[source.Length];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                int count = 0;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sy < 0 || sx >= size || sy >= size) continue;
                    sum += source[sy * size + sx];
                    count++;
                }
                result[y * size + x] = sum / count;
            }
            return result;
        }

        private static Texture2D ArrowTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            Color32 red = new Color32(217, 48, 42, 255), dark = new Color32(60, 14, 12, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Стрелка вверх: треугольник с выемкой снизу.
                float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size;
                float halfWidth = (1f - v) * 0.42f;
                bool inside = v > 0.06f && v < 0.96f && Mathf.Abs(u) < halfWidth && v > 0.06f + Mathf.Abs(u) * 0.55f;
                bool outline = !inside && v > 0.02f && v < 0.99f && Mathf.Abs(u) < halfWidth + 0.05f && v > Mathf.Abs(u) * 0.55f;
                pixels[y * size + x] = inside ? red : outline ? dark : new Color32(0, 0, 0, 0);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
