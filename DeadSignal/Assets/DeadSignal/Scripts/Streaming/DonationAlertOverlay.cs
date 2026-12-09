using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    internal sealed class DonationAlertOverlay
    {
        private const int FramesPerLoop = 12;
        private const int TierCount = 4;
        private const int LargeDonation = 5_000;
        private const int MediumDonation = 1_000;
        private const float Width = 480;
        private const float ArtSize = 176;
        private const float TopMargin = 36;

        private static readonly CultureInfo AmountCulture = CultureInfo.GetCultureInfo("ru-RU");
        private static readonly Color MessageColor = new Color32(214, 214, 218, 255);
        private static readonly (Color Color, float Duration, float ArtScale)[] Styles =
        {
            (new Color32(255, 178, 103, 255), 2.8f, .93f),
            (new Color32(255, 198, 102, 255), 3.2f, 1f),
            (new Color32(255, 217, 115, 255), 3.7f, 1.08f),
            (new Color32(132, 240, 196, 255), 6f, 1.08f)
        };

        private readonly LinkedList<(StreamSession.Donation Donation, bool Story)> pending = new();
        private readonly RectTransform root;
        private readonly CanvasGroup group;
        private readonly UnityEngine.UI.RawImage art;
        private readonly TMP_Text title, message;
        private readonly Func<StreamSession.Donation, string> formatTitle;
        private readonly Action<bool> playSound;
        private int tier, shownFrame;
        private float elapsed;

        internal DonationAlertOverlay(RectTransform parent, TMP_FontAsset font,
            Func<StreamSession.Donation, string> formatTitle, Action<bool> playSound)
        {
            this.formatTitle = formatTitle;
            this.playSound = playSound;
            root = Rect(parent, "Donation Alert");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 1);
            root.anchoredPosition = Vector2.down * TopMargin;
            root.sizeDelta = new Vector2(Width, 282);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            font = Resources.Load<TMP_FontAsset>("Computer/Rubik-SemiBold SDF") ?? font;
            title = MakeLabel(Box(root, "Donor and amount", 0, 160, Width, 64), font, 34, true);
            message = MakeLabel(Box(root, "Message", 18, 206, Width - 36, 76), font, 24, false);
            message.color = MessageColor;

            art = Box(root, "Animated sticker", Width / 2, ArtSize / 2, ArtSize, ArtSize)
                .gameObject.AddComponent<UnityEngine.UI.RawImage>();
            art.rectTransform.pivot = new Vector2(.5f, .5f);
            art.texture = Resources.Load<Texture2D>("Computer/DonationAlertFrames");
            art.raycastTarget = false;
            root.gameObject.SetActive(false);
        }

        internal void Enqueue(StreamSession.Donation donation, bool story)
        {
            if (story) pending.AddFirst((donation, true));
            else pending.AddLast((donation, false));
        }

        internal static string FormatAmount(int amount) => amount.ToString("N0", AmountCulture) + "\u00A0₽";

        internal void Advance(float dt)
        {
            if (root.gameObject.activeSelf)
            {
                elapsed += dt;
                if (elapsed >= Styles[tier].Duration) root.gameObject.SetActive(false);
            }

            if (!root.gameObject.activeSelf)
            {
                if (pending.First == null) return;
                var (donation, story) = pending.First.Value;
                pending.RemoveFirst();
                Show(donation, story);
            }

            var style = Styles[tier];
            float appear = Mathf.SmoothStep(0, 1, elapsed / .2f);
            if (root.GetSiblingIndex() != root.parent.childCount - 1) root.SetAsLastSibling();
            group.alpha = Mathf.Min(appear, Mathf.Clamp01((style.Duration - elapsed) / .32f));
            root.anchoredPosition = Vector2.down * (TopMargin + 14 * (1 - appear));
            art.rectTransform.localScale = Vector3.one * (style.ArtScale * Mathf.Lerp(.85f, 1, appear));
            int frame = Mathf.FloorToInt(elapsed * FramesPerLoop) % FramesPerLoop;
            if (shownFrame == frame) return;
            shownFrame = frame;
            art.uvRect = new UnityEngine.Rect(frame / (float)FramesPerLoop, (TierCount - tier - 1f) / TierCount,
                1f / FramesPerLoop, 1f / TierCount);
        }

        internal void Clear()
        {
            pending.Clear();
            if (root != null) root.gameObject.SetActive(false);
        }

        private void Show(StreamSession.Donation donation, bool story)
        {
            tier = 0;
            if (story) tier = TierCount - 1;
            else if (donation.Amount >= LargeDonation) tier = 2;
            else if (donation.Amount >= MediumDonation) tier = 1;

            elapsed = 0;
            shownFrame = -1;
            title.color = Styles[tier].Color;
            title.text = formatTitle(donation);
            message.text = donation.Message;
            group.alpha = 0;
            root.gameObject.SetActive(true);
            playSound(story);
        }

        private static TMP_Text MakeLabel(RectTransform rect, TMP_FontAsset font, float size, bool heading)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = heading ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
