using System.Collections.Generic;
using TMPro;
using UnityEngine;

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

        internal const float DefaultBottomOffset = 150f;
        private const float SubtitleHeight = 70f;
        private const float SubtitlePadding = 12f;

        private readonly Canvas canvas;
        private readonly CanvasGroup group;
        private readonly TextMeshProUGUI label;
        private readonly float fadeIn;
        private readonly float defaultHold;
        private readonly float fadeOut;
        private readonly Queue<ThoughtEntry> queue = new();

        private bool active;
        private float currentHold;
        private float timer;

        internal PlayerThoughtHud(string name, int sortingOrder, float bottomOffset,
            float fadeInDuration = 0.35f, float defaultHoldDuration = 3.2f, float fadeOutDuration = 0.5f)
        {
            fadeIn = Mathf.Max(0.05f, fadeInDuration);
            defaultHold = Mathf.Max(0.3f, defaultHoldDuration);
            fadeOut = Mathf.Max(0.05f, fadeOutDuration);

            canvas = UiKit.Canvas(name, sortingOrder);
            group = CreateSubtitle(canvas.transform, out label, bottomOffset);
        }

        internal static CanvasGroup CreateSubtitle(Transform parent, out TextMeshProUGUI label,
            float bottomOffset = DefaultBottomOffset)
        {
            Vector2 bottomCenter = new Vector2(0.5f, 0f);
            var subtitle = UiKit.Rect(parent, "Subtitle", new Vector2(0f, bottomOffset),
                new Vector2(1300f, SubtitleHeight), bottomCenter, bottomCenter);
            var group = subtitle.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            UiKit.RoundedImage(subtitle, "Back", new Color(0f, 0f, 0f, 0.55f), stretch: true);
            label = UiKit.Text(subtitle, "Text", "", 26f, UiKit.Ivory, TextAlignmentOptions.Center);
            UiKit.Stretch(label.rectTransform, SubtitlePadding);
            return group;
        }

        internal static void SetSubtitleText(CanvasGroup group, TextMeshProUGUI label, string text)
        {
            label.text = $"<color=#C9A46A>Ты:</color>  {text}";
            var subtitle = (RectTransform)group.transform;
            float textWidth = subtitle.sizeDelta.x - SubtitlePadding * 2f;
            float textHeight = label.GetPreferredValues(label.text, textWidth, float.PositiveInfinity).y;
            float height = Mathf.Max(SubtitleHeight, Mathf.Ceil(textHeight) + SubtitlePadding * 2f);
            subtitle.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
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
            if (canvas != null)
                Object.Destroy(canvas.gameObject);
        }

        private void StartLine(string text, float hold)
        {
            active = true;
            currentHold = hold;
            timer = 0f;
            SetSubtitleText(group, label, text);
            group.alpha = 0f;
        }
    }
}
