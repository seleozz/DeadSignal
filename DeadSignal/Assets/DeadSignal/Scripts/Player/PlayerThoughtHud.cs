using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    internal sealed class PlayerThoughtHud
    {
        private readonly struct ThoughtEntry
        {
            internal readonly string Text;
            internal readonly float Hold;

            internal ThoughtEntry(string text, float hold)
            {
                Text = text;
                Hold = hold;
            }
        }

        private readonly CanvasGroup group;
        private readonly TMP_Text label;
        private readonly TMP_FontAsset ownedFont;
        private readonly float fadeIn;
        private readonly float defaultHold;
        private readonly float fadeOut;
        private readonly Queue<ThoughtEntry> queue = new();

        private bool active;
        private float currentHold;
        private float timer;

        internal PlayerThoughtHud(string name, int sortingOrder, TMP_FontAsset sharedFont,
            float fadeInDuration = 0.35f, float defaultHoldDuration = 3.2f, float fadeOutDuration = 0.5f)
        {
            fadeIn = Mathf.Max(0.05f, fadeInDuration);
            defaultHold = Mathf.Max(0.3f, defaultHoldDuration);
            fadeOut = Mathf.Max(0.05f, fadeOutDuration);

            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var box = new GameObject("ThoughtBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(root.transform, false);
            var boxRect = (RectTransform)box.transform;
            boxRect.anchorMin = new Vector2(0.5f, 0f);
            boxRect.anchorMax = new Vector2(0.5f, 0f);
            boxRect.pivot = new Vector2(0.5f, 0f);
            boxRect.anchoredPosition = new Vector2(0f, 54f);
            boxRect.sizeDelta = new Vector2(1040f, 68f);

            var bg = box.GetComponent<Image>();
            bg.color = new Color32(10, 14, 18, 195);
            bg.raycastTarget = false;

            var labelGo = new GameObject("ThoughtLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(box.transform, false);
            var textRect = (RectTransform)labelGo.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(24f, 6f);
            textRect.offsetMax = new Vector2(-24f, -6f);

            label = labelGo.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset resolvedFont = sharedFont;
            if (resolvedFont == null)
            {
                var tmpAsset = Resources.Load<TMP_FontAsset>("WakeFont");
                if (tmpAsset != null)
                {
                    resolvedFont = tmpAsset;
                }
                else
                {
                    var font = Resources.Load<Font>("WakeFont");
                    if (font != null)
                    {
                        ownedFont = TMP_FontAsset.CreateFontAsset(font);
                        resolvedFont = ownedFont;
                    }
                }
            }

            if (resolvedFont != null)
                label.font = resolvedFont;

            label.fontSize = 27f;
            label.fontStyle = FontStyles.Italic;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(235, 233, 222, 255);
            label.raycastTarget = false;
        }

        internal void Show(string text, float? durationOverride = null)
        {
            if (group == null || string.IsNullOrWhiteSpace(text)) return;

            float hold = durationOverride ?? defaultHold;
            if (!active)
            {
                StartLine(text.Trim(), hold);
                return;
            }

            queue.Enqueue(new ThoughtEntry(text.Trim(), hold));
            if (timer < fadeIn + currentHold)
                timer = fadeIn + currentHold;
        }

        internal void ShowSequence(string[] lines, float? durationPerLine = null)
        {
            if (group == null || lines == null || lines.Length == 0) return;

            float hold = durationPerLine ?? defaultHold;
            queue.Clear();

            bool startedFirst = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string cleaned = lines[i].Trim();
                if (!startedFirst)
                {
                    startedFirst = true;
                    if (!active)
                    {
                        StartLine(cleaned, hold);
                    }
                    else
                    {
                        queue.Enqueue(new ThoughtEntry(cleaned, hold));
                        if (timer < fadeIn + currentHold)
                            timer = fadeIn + currentHold;
                    }
                }
                else
                {
                    queue.Enqueue(new ThoughtEntry(cleaned, hold));
                }
            }
        }

        internal void Update(float deltaTime)
        {
            if (group == null || !active) return;

            timer += deltaTime;
            float total = fadeIn + currentHold + fadeOut;

            if (timer < fadeIn)
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, timer / fadeIn);
            }
            else if (timer < fadeIn + currentHold)
            {
                group.alpha = 1f;
            }
            else if (timer < total)
            {
                float t = (timer - fadeIn - currentHold) / fadeOut;
                group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            }
            else
            {
                group.alpha = 0f;
                active = false;
                if (queue.Count > 0)
                {
                    ThoughtEntry next = queue.Dequeue();
                    StartLine(next.Text, next.Hold);
                }
            }
        }

        internal void Dispose()
        {
            queue.Clear();
            if (group != null)
                Object.Destroy(group.gameObject);
            if (ownedFont != null)
                Object.Destroy(ownedFont);
        }

        private void StartLine(string text, float hold)
        {
            active = true;
            currentHold = hold;
            timer = 0f;
            label.text = text;
            group.alpha = 0f;
        }
    }
}
