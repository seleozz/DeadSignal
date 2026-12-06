using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>Общие цвета и помощники для UI, который собирается из кода (инвентарь, ХП, сон).</summary>
    internal static class UiKit
    {
        public static readonly Color Ivory = new Color32(232, 228, 216, 255);
        public static readonly Color Muted = new Color32(138, 144, 148, 255);
        public static readonly Color Line = new Color32(58, 67, 71, 255);
        public static readonly Color Panel = new Color32(16, 19, 22, 235);
        public static readonly Color Accent = new Color32(201, 164, 106, 255);
        public static readonly Color Fine = new Color32(111, 191, 115, 255);
        public static readonly Color Caution = new Color32(217, 162, 58, 255);
        public static readonly Color Danger = new Color32(194, 59, 50, 255);

        private static TMP_FontAsset font;
        private static bool fontResolved;
        private static Sprite radial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            font = null;
            fontResolved = false;
            radial = null;
            rounded = null;
        }

        public static TMP_FontAsset Font
        {
            get
            {
                if (fontResolved) return font;
                fontResolved = true;
                font = Resources.Load<TMP_FontAsset>("WakeFont");
                if (font == null)
                {
                    var trueType = Resources.Load<Font>("WakeFont");
                    if (trueType != null) font = TMP_FontAsset.CreateFontAsset(trueType);
                }
                return font;
            }
        }

        public static Canvas Canvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var group = go.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            return canvas;
        }

        /// <summary>Прямоугольник с якорем в центре родителя (координаты в пикселях референсного 1920×1080).</summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size, Vector2? anchor = null, Vector2? pivot = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor ?? new Vector2(0.5f, 0.5f);
            rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Image(Transform parent, string name, Color color, bool stretch = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (stretch) Stretch(image.rectTransform);
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var label = go.GetComponent<TextMeshProUGUI>();
            if (Font != null) label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        public static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Рамка толщиной 1-2 px из четырёх полосок.</summary>
        public static Image[] Frame(Transform parent, Color color, float thickness = 1f)
        {
            var sides = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                sides[i] = Image(parent, "Frame" + i, color);
                RectTransform r = sides[i].rectTransform;
                bool horizontal = i < 2;
                r.anchorMin = horizontal ? new Vector2(0f, i == 0 ? 1f : 0f) : new Vector2(i == 2 ? 0f : 1f, 0f);
                r.anchorMax = horizontal ? new Vector2(1f, i == 0 ? 1f : 0f) : new Vector2(i == 2 ? 0f : 1f, 1f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = horizontal ? new Vector2(0f, thickness) : new Vector2(thickness, 0f);
                r.anchoredPosition = Vector2.zero;
            }
            return sides;
        }

        /// <summary>Мягкий радиальный градиент: прозрачный центр → непрозрачный край (виньетка).</summary>
        public static Sprite RadialVignette
        {
            get
            {
                if (radial != null) return radial;
                const int size = 256;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x / (size - 1f) * 2f - 1f, dy = y / (size - 1f) * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                radial = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                return radial;
            }
        }

        private static Sprite rounded;

        /// <summary>Скруглённый прямоугольник (9-slice) — для карточек и кнопок.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                const int size = 64, radius = 14;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                return rounded;
            }
        }

        public static Image RoundedImage(Transform parent, string name, Color color, bool stretch = false)
        {
            Image image = Image(parent, name, color, stretch);
            image.sprite = Rounded;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            return image;
        }

        public static bool Contains(RectTransform rect, Vector2 screenPoint) =>
            rect != null && rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null);
    }
}
