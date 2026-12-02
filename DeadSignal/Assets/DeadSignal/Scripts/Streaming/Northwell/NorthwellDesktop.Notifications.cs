using System;
using TMPro;
using UnityEngine;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        private sealed class Toast
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public float Elapsed, Duration;
            public int Priority;
        }

        internal void Notify(string title, string body, App? app = null, float duration = 5, int priority = 0,
            Action clicked = null, bool sound = true)
        {
            if (!notifications) return;
            if (toasts.Count == 3)
            {
                int lowest = 0;
                for (int i = 1; i < toasts.Count; i++)
                    if (toasts[i].Priority < toasts[lowest].Priority) lowest = i;
                if (toasts[lowest].Priority > priority) return;
                Dismiss(lowest);
            }
            var panel = Bottom(notices, title, 0, 0, 434, 109);
            var toast = new Toast { Root = panel, Group = panel.gameObject.AddComponent<CanvasGroup>(),
                Duration = Mathf.Max(1, duration), Priority = priority };
            toast.Group.alpha = 0;
            toasts.Add(toast);
            ui.Button(panel, "", () =>
            {
                int index = toasts.IndexOf(toast);
                if (index >= 0) Dismiss(index);
                if (clicked != null) clicked();
                else if (app.HasValue) OpenApp(app.Value);
            });
            Paint(Box(panel, "Accent", 0, 0, 3, 109), Skin.accent);
            var glyph = app.HasValue ? (NorthwellIcon.Glyph)app.Value : NorthwellIcon.Glyph.Launcher;
            AddIcon(Box(panel, "Icon", 14, 16, 27, 27), glyph, Skin.accent);
            ui.Label(Box(panel, "Title", 53, 12, 366, 34), title, 21);
            ui.Label(Box(panel, "Message", 53, 48, 359, 54), body, 19, TextAlignmentOptions.TopLeft, Skin.muted, true);
            if (sound && screen == Screen.Desktop) computer.Sound(Skin.notification);
        }

        private void AdvanceToasts(float dt)
        {
            if (screen != Screen.Desktop) return;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                Toast item = toasts[i];
                item.Elapsed += dt;
                if (item.Elapsed >= item.Duration) { Dismiss(i); continue; }
                float alpha = Mathf.Min(Mathf.Clamp01(item.Elapsed / .19f), Mathf.Clamp01((item.Duration - item.Elapsed) / .24f));
                item.Group.alpha = alpha;
                item.Root.anchoredPosition = new Vector2(28 * (1 - alpha), (toasts.Count - 1 - i) * 118);
            }
        }

        private void Dismiss(int index)
        {
            toasts[index].Root.gameObject.SetActive(false);
            Destroy(toasts[index].Root.gameObject);
            toasts.RemoveAt(index);
        }

        private void ClearToasts()
        {
            for (int i = toasts.Count - 1; i >= 0; i--) Dismiss(i);
        }
    }
}
