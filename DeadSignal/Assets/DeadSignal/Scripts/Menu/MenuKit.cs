using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Стиль меню поверх <see cref="UiKit"/>: моно-шрифт «записи с камеры», текстуры шума/сканлайнов,
    /// клавиши-«кейкапы» как на экране пробуждения, общие помощники вёрстки.
    /// </summary>
    [KeepOnNewGame]
    internal static class MenuKit
    {
        public static readonly Color Ivory = UiKit.Ivory;
        public static readonly Color Muted = UiKit.Muted;
        public static readonly Color Line = UiKit.Line;
        public static readonly Color Accent = UiKit.Accent;
        public static readonly Color Red = new Color32(224, 56, 58, 255);
        public static readonly Color Cyan = new Color32(98, 196, 237, 255);
        /// <summary>Холодный зелёно-серый акцент рамок клавиш (как на экране «ПРОСНУТЬСЯ»).</summary>
        public static readonly Color Ghost = new Color32(135, 157, 151, 255);
        public static readonly Color Ink = new Color32(10, 12, 14, 240);

        private static TMP_FontAsset mono;
        private static bool monoResolved;
        private static Texture2D noise, scanlines;
        private static Sprite fadeRight, circle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            mono = null;
            monoResolved = false;
            noise = scanlines = null;
            fadeRight = circle = null;
        }

        public static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>IBM Plex Mono (Resources/Menu/MenuMono) с запасным WakeFont для символов вроде ●.</summary>
        public static TMP_FontAsset Mono
        {
            get
            {
                if (monoResolved && mono != null) return mono;
                monoResolved = true;
                var trueType = Resources.Load<Font>("Menu/MenuMono");
                if (trueType != null) mono = TMP_FontAsset.CreateFontAsset(trueType);
                if (mono != null && UiKit.Font != null)
                    mono.fallbackFontAssetTable = new List<TMP_FontAsset> { UiKit.Font };
                if (mono == null) mono = UiKit.Font;
                return mono;
            }
        }

        // ───────────────────────────── Вёрстка ─────────────────────────────

        public static RectTransform Node(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Fill(Transform parent, string name) =>
            Node(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions alignment, bool mono = false, float spacing = 0f)
        {
            TextMeshProUGUI label = UiKit.Text(parent, name, text, size, color, alignment);
            if (mono && Mono != null) label.font = Mono;
            label.characterSpacing = spacing;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            return label;
        }

        public static RawImage Raw(Transform parent, string name, Texture texture, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<RawImage>();
            image.texture = texture;
            image.color = color;
            image.raycastTarget = false;
            UiKit.Stretch(image.rectTransform);
            return image;
        }

        /// <summary>Клавиша в рамке, как «E» на экране пробуждения. Возвращает ширину.</summary>
        public static float Keycap(Transform parent, string key, Vector2 anchor, Vector2 pivot, Vector2 position, float height = 34f)
        {
            float width = Mathf.Max(height, 20f + key.Length * height * 0.36f);
            RectTransform box = Node(parent, "Key " + key, anchor, anchor, pivot, position, new Vector2(width, height));
            UiKit.Image(box, "Fill", new Color32(12, 16, 15, 235), stretch: true);
            foreach (Image side in UiKit.Frame(box, Ghost)) side.color = new Color(Ghost.r, Ghost.g, Ghost.b, 0.55f);
            TextMeshProUGUI label = Text(box, "Label", key, height * 0.46f, Ivory, TextAlignmentOptions.Center, mono: true);
            UiKit.Stretch(label.rectTransform);
            return width;
        }

        /// <summary>Строка подсказок «[↑][↓] ВЫБОР   [ENTER] ОК ...» слева направо от точки привязки.</summary>
        public static void HintRow(Transform parent, Vector2 anchor, Vector2 position, params (string[] keys, string label)[] hints)
        {
            float x = position.x;
            foreach ((string[] keys, string label) in hints)
            {
                foreach (string key in keys)
                    x += Keycap(parent, key, anchor, new Vector2(0f, 0.5f), new Vector2(x, position.y), 30f) + 6f;
                TextMeshProUGUI caption = Text(parent, "Hint " + label, label, 17f, Muted, TextAlignmentOptions.Left, mono: true, spacing: 3f);
                Place(caption.rectTransform, anchor, new Vector2(0f, 0.5f), new Vector2(x + 6f, position.y), new Vector2(200f, 30f));
                caption.ForceMeshUpdate();
                x += 6f + caption.preferredWidth + 34f;
            }
        }

        // ───────────────────────────── Текстуры ─────────────────────────────

        public static Texture2D Noise
        {
            get
            {
                if (noise != null) return noise;
                const int size = 256;
                noise = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Menu Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point
                };
                var random = new System.Random(77);
                var pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte v = (byte)random.Next(256);
                    pixels[i] = new Color32(v, v, v, (byte)(80 + random.Next(176)));
                }
                noise.SetPixels32(pixels);
                noise.Apply(false, true);
                return noise;
            }
        }

        public static Texture2D Scanlines
        {
            get
            {
                if (scanlines != null) return scanlines;
                scanlines = new Texture2D(1, 4, TextureFormat.RGBA32, false)
                {
                    name = "Menu Scanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point
                };
                scanlines.SetPixels32(new[]
                {
                    new Color32(0, 0, 0, 150), new Color32(0, 0, 0, 40), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0),
                });
                scanlines.Apply(false, true);
                return scanlines;
            }
        }

        /// <summary>Горизонтальный градиент: непрозрачный слева → прозрачный справа.</summary>
        public static Sprite FadeRight
        {
            get
            {
                if (fadeRight != null) return fadeRight;
                const int width = 128;
                var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[width];
                for (int x = 0; x < width; x++)
                {
                    float a = 1f - Mathf.SmoothStep(0f, 1f, x / (width - 1f));
                    pixels[x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                fadeRight = Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f));
                return fadeRight;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - size * 0.5f, dy = y + 0.5f - size * 0.5f;
                    float a = Mathf.Clamp01(size * 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                return circle;
            }
        }
    }
}
