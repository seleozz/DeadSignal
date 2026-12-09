using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    internal sealed class NorthwellPortraitDisplay
    {
        private const float Width = 540;
        private const float Height = 960;
        private readonly NorthwellSkin skin;
        private readonly RectTransform startup, clockFace, progress;
        private readonly Image startupBackground;
        private readonly CanvasGroup startupDetails;
        private readonly TMP_Text time, date;

        internal NorthwellPortraitDisplay(Transform owner, Camera camera, NorthwellSkin skin)
        {
            this.skin = skin;
            var root = Rect(owner, "Northwell Portrait Canvas");
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;

            var layout = new NorthwellLayout(skin);
            clockFace = Fill(root, "Lock Screen");
            Paint(clockFace, skin.deep);
            var art = Fill(clockFace, "Wallpaper").gameObject.AddComponent<RawImage>();
            art.texture = skin.lockWallpaper;
            art.raycastTarget = false;
            if (art.texture != null)
            {
                float crop = Mathf.Min(1, Width * art.texture.height / (Height * art.texture.width));
                art.uvRect = new Rect((1 - crop) * .76f, 0, crop, 1);
            }
            Paint(Fill(clockFace, "Shade"), new Color(0, 0, 0, .30f));
            var brand = layout.Label(Box(clockFace, "Brand", 40, 45, 460, 45), "NORTHWELL OS", 26);
            brand.characterSpacing = 7;
            time = layout.Label(Box(clockFace, "Time", 38, 133, 466, 126), "", 96);
            time.overflowMode = TextOverflowModes.Overflow;
            date = layout.Label(Box(clockFace, "Date", 43, 251, 455, 44), "", 29);
            Paint(Box(clockFace, "Accent", 43, 313, 75, 3), skin.accent);

            startup = Fill(root, "Boot Screen");
            startupBackground = Paint(startup, Color.black);
            var details = Fill(startup, "Details");
            startupDetails = details.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < 2; i++)
            {
                var slash = Box(details, "Brand Slash", 234 + i * 36, 335, 15, 54);
                slash.localRotation = Quaternion.Euler(0, 0, -34);
                Paint(slash, skin.accent);
            }
            var wordmark = layout.Label(Box(details, "Brand", 20, 401, 500, 60), "NORTHWELL OS", 35, TextAlignmentOptions.Center);
            wordmark.characterSpacing = 7;
            var rail = Box(details, "Progress", 95, 512, 350, 7);
            Paint(rail, skin.surface);
            progress = Box(rail, "Fill", 0, 0, 350, 7);
            Paint(progress, skin.accent);
            layout.Label(Box(details, "Loading", 30, 543, 480, 44), "Загрузка системы…", 24, TextAlignmentOptions.Center, skin.muted);
        }

        internal bool Refresh(NorthwellDesktop desktop)
        {
            bool booting = desktop.IsBooting;
            bool screenChanged = startup.gameObject.activeSelf != booting;
            startup.gameObject.SetActive(booting);
            clockFace.gameObject.SetActive(!booting);
            if (booting)
            {
                float t = desktop.BootFraction;
                startupBackground.color = Color.Lerp(Color.black, skin.deep, Mathf.SmoothStep(0, 1, t / .22f));
                startupDetails.alpha = Mathf.SmoothStep(0, 1, t / .26f);
                progress.localScale = new Vector3(Mathf.SmoothStep(0, 1, (t - .16f) / .84f), 1, 1);
                return true;
            }

            string displayTime = desktop.DisplayTime;
            string displayDate = desktop.DisplayDate;
            bool timeChanged = time.text != displayTime;
            bool dateChanged = date.text != displayDate;
            if (timeChanged) time.text = displayTime;
            if (dateChanged) date.text = displayDate;
            return screenChanged || timeChanged || dateChanged;
        }
    }
}
