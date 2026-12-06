using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>Тонкая полоска стамины внизу экрана. Видна, только пока стамина не полная.</summary>
    internal sealed class PlayerStaminaHud
    {
        private static readonly Color NormalColor = new Color32(222, 226, 214, 230);
        private static readonly Color ExhaustedColor = new Color32(196, 62, 52, 240);

        private readonly GameObject root;
        private readonly CanvasGroup group;
        private readonly RectTransform fill;
        private readonly Image fillImage;
        private float pulse;

        internal PlayerStaminaHud()
        {
            root = new GameObject("PlayerStaminaHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue - 20;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = root.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var back = new GameObject("Background", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(root.transform, false);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0.5f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 26f);
            backRect.sizeDelta = new Vector2(320f, 6f);
            var backImage = back.GetComponent<Image>();
            backImage.color = new Color32(10, 14, 18, 170);
            backImage.raycastTarget = false;

            var bar = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(back.transform, false);
            fill = (RectTransform)bar.transform;
            fill.anchorMin = new Vector2(0.5f, 0f);
            fill.anchorMax = new Vector2(0.5f, 1f);
            fill.pivot = new Vector2(0.5f, 0.5f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fillImage = bar.GetComponent<Image>();
            fillImage.color = NormalColor;
            fillImage.raycastTarget = false;
        }

        internal void Update(float stamina, bool exhausted, float deltaTime)
        {
            if (root == null) return;
            // Полоса сжимается к центру.
            fill.anchorMin = new Vector2(0.5f - stamina * 0.5f, 0f);
            fill.anchorMax = new Vector2(0.5f + stamina * 0.5f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;

            pulse += deltaTime * 6f;
            fillImage.color = exhausted
                ? Color.Lerp(ExhaustedColor, NormalColor, 0.25f + 0.25f * Mathf.Sin(pulse))
                : NormalColor;

            float targetAlpha = stamina < 0.999f ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, deltaTime * (targetAlpha > 0f ? 6f : 1.5f));
        }

        internal void Dispose()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
