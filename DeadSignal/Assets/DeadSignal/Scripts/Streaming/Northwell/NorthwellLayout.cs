using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    internal sealed class NorthwellLayout
    {
        internal readonly NorthwellSkin Skin;
        internal Action Clicked;

        internal NorthwellLayout(NorthwellSkin skin) => Skin = skin;

        internal static RectTransform Rect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        internal static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        internal static RectTransform Fill(Transform parent, string name, float left = 0, float top = 0,
            float right = 0, float bottom = 0)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        internal static Image Paint(RectTransform rect, Color color, bool hit = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = hit;
            return image;
        }

        internal TextMeshProUGUI Label(RectTransform rect, string value, float size = 22,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, Color? color = null, bool wrap = false)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = Skin.font;
            text.fontSize = size;
            text.text = value;
            text.color = color ?? Skin.text;
            text.alignment = alignment;
            text.richText = false;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            return text;
        }

        internal Button Button(RectTransform rect, string text, Action action, bool primary = false,
            bool transparent = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var graphic = Paint(rect, Color.white, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = transparent ? Color.clear : primary ? Skin.accent : Skin.surface;
            colors.highlightedColor = transparent ? new Color(1, .95f, .86f, .15f) : Color.Lerp(colors.normalColor, Color.white, .12f);
            colors.pressedColor = transparent ? new Color(1, .65f, .32f, .29f) : Color.Lerp(colors.normalColor, Color.black, .18f);
            colors.selectedColor = transparent ? new Color(1, .72f, .44f, .24f) : Color.Lerp(colors.normalColor, Skin.accent, .2f);
            colors.disabledColor = new Color(.3f, .29f, .27f, .42f);
            colors.fadeDuration = .12f;
            button.colors = colors;
            if (text.Length != 0)
                Label(Fill(rect, "Label", 8, 0, 8), text, 20, alignment, primary ? Skin.deep : Skin.text);
            if (action != null) Bind(button, action);
            return button;
        }

        internal void Bind(Button button, Action action) =>
            button.onClick.AddListener(() => { Clicked?.Invoke(); action(); });

        internal TMP_InputField Input(RectTransform rect, string placeholder, string value = "")
        {
            Paint(rect, Skin.deep, true);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = rect.GetComponent<Image>();
            var area = Fill(rect, "TextArea", 12, 3, 12, 3);
            area.gameObject.AddComponent<RectMask2D>();
            input.textViewport = area;
            input.textComponent = Label(Fill(area, "Text"), string.Empty, 21);
            input.textComponent.overflowMode = TextOverflowModes.Overflow;
            input.placeholder = Label(Fill(area, "Placeholder"), placeholder, 20, color: Skin.muted);
            input.customCaretColor = true;
            input.caretColor = Skin.accent;
            input.selectionColor = new Color(.78f, .35f, .11f, .47f);
            input.characterLimit = 200;
            input.SetTextWithoutNotify(value);
            return input;
        }

        internal ScrollRect Scroll(RectTransform rect)
        {
            Paint(rect, Skin.deep, true);
            var scroll = rect.gameObject.AddComponent<ScrollRect>();
            var viewport = Fill(rect, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Fill(viewport, "Content");
            content.anchorMin = Vector2.up;
            content.pivot = Vector2.up;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 44;
            return scroll;
        }

        internal TextMeshProUGUI ScrollText(ScrollRect scroll, float size = 20)
        {
            var text = Label(Fill(scroll.content, "Body", 14, 12, 14, 12), "", size,
                TextAlignmentOptions.TopLeft, wrap: true);
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        internal static void SetScrollText(ScrollRect scroll, TMP_Text text, string value, bool follow = false)
        {
            if (text.text != value) text.text = value;
            float width = Mathf.Max(100, scroll.viewport.rect.width - 28);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, text.GetPreferredValues(value, width, 0).y + 28));
            if (follow) scroll.verticalNormalizedPosition = 0;
        }

        internal static void Cover(RawImage image, Texture texture)
        {
            image.texture = texture;
            if (texture == null) return;
            float target = image.rectTransform.rect.width / Mathf.Max(1f, image.rectTransform.rect.height);
            float source = (float)texture.width / texture.height;
            if (target <= 0) target = 16f / 9;
            float width = Mathf.Min(1, target / source);
            float height = Mathf.Min(1, source / target);
            image.uvRect = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
        }

        internal static void Hit(CanvasGroup group, bool active)
        {
            group.interactable = active;
            group.blocksRaycasts = active;
        }
    }
}
