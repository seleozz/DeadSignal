using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    internal sealed class ComputerDesktopView : IDisposable
    {
        private static readonly Vector2 TopLeft = new(0, 1);
        private static readonly Vector2 BottomRight = new(1, 0);
        private static readonly Vector2 Center = new(.5f, .5f);
        private static readonly Color Ink = new Color32(237, 241, 255, 255);
        private const string ClockTime = "8:54";
        private const int ShortcutIconCount = 8;

        private readonly GameObject canvasObject;
        private readonly RectTransform lockScreen;
        private readonly RectTransform desktop;
        private readonly RectTransform lockContent;
        private readonly CanvasGroup lockGroup;
        private readonly CanvasGroup lockContentGroup;
        private readonly CanvasGroup desktopGroup;
        private readonly TMP_FontAsset font;
        private readonly Material wallpaper;
        private readonly Material lockWallpaper;
        private readonly Texture2D shortcutIcons;

        internal ComputerDesktopView(Transform owner, Action unlock, Action openDashboard)
        {
            canvasObject = new GameObject("Computer Desktop Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(owner, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            font = TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("WakeFont"));
            wallpaper = new Material(Resources.Load<Shader>("Computer/DesktopWallpaper"));
            lockWallpaper = new Material(Resources.Load<Shader>("Computer/LockScreenWallpaper"));
            shortcutIcons = Resources.Load<Texture2D>("Computer/DesktopIcons");

            var root = (RectTransform)canvasObject.transform;
            lockScreen = Fill(root, "Lock Screen");
            lockGroup = lockScreen.gameObject.AddComponent<CanvasGroup>();
            lockContent = Fill(lockScreen, "Lock Content");
            lockContentGroup = lockContent.gameObject.AddComponent<CanvasGroup>();
            BuildLockScreen(unlock);
            desktop = Fill(root, "Desktop");
            desktopGroup = desktop.gameObject.AddComponent<CanvasGroup>();
            BuildDesktop(openDashboard);
            lockScreen.SetAsLastSibling();
            Hide();
        }

        internal void ShowLockScreen() => Show(true);
        internal void ShowDesktop() => Show(false);

        private void Show(bool locked)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            SetUnlockProgress(0f);
            SetInput(lockGroup, locked);
            SetInput(desktopGroup, !locked);
            lockScreen.gameObject.SetActive(locked);
            desktop.gameObject.SetActive(!locked);
            canvasObject.SetActive(true);
        }

        internal void Hide() => canvasObject.SetActive(false);

        internal void BeginUnlock()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            SetInput(lockGroup, false);
            desktop.gameObject.SetActive(true);
        }

        internal void SetUnlockProgress(float progress)
        {
            float motion = 1f - (1f - progress) * (1f - progress);
            lockContent.anchoredPosition = Vector2.up * (72f * motion);
            lockContentGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, progress / .72f);
            lockGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
        }

        private static void SetInput(CanvasGroup group, bool enabled)
        {
            group.interactable = enabled;
            group.blocksRaycasts = enabled;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(wallpaper);
            UnityEngine.Object.Destroy(lockWallpaper);
            UnityEngine.Object.Destroy(font);
        }

        private void BuildLockScreen(Action unlock)
        {
            var background = Paint(lockScreen, Color.clear);
            var hit = lockScreen.gameObject.AddComponent<Button>();
            background.raycastTarget = true;
            hit.targetGraphic = background;
            hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() => unlock());

            var art = Fill(lockScreen, "Lock Screen Art").gameObject.AddComponent<RawImage>();
            var texture = Resources.Load<Texture2D>("Computer/LockScreenLandscape");
            art.texture = texture;
            art.material = lockWallpaper;
            art.raycastTarget = false;
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = (float)texture.width / texture.height;
            lockContent.SetAsLastSibling();

            Label(lockContent, "Clock", ClockTime, Center, new Vector2(0, 42), new Vector2(440, 158), 127);
            Label(lockContent, "Date", "Четверг, 26 августа", Center, new Vector2(0, -53), new Vector2(460, 45), 28);

            var promptGroup = Place(lockContent, "Unlock Prompt", Center, new Vector2(0, -153), new Vector2(640, 44));
            var prompt = Label(promptGroup, "Instruction", "Нажмите любую клавишу для продолжения", Center,
                new Vector2(19, 0), new Vector2(610, 44), 21);
            float promptWidth = prompt.GetPreferredValues(prompt.text).x;
            var icon = Place(promptGroup, "Padlock", Center, new Vector2(-promptWidth * .5f - 3, 0), Vector2.one * 27);
            Icon(icon, Ink, new[] {5, 10, 19, 10, 19, 22, 5, 22, 5, 10},
                new[] {8, 10, 8, 5, 10, 2, 14, 2, 16, 5, 16, 10}, new[] {12, 14, 12, 18});
        }

        private void BuildDesktop(Action openDashboard)
        {
            var art = Fill(desktop, "Neon Wallpaper").gameObject.AddComponent<RawImage>();
            art.material = wallpaper;
            art.raycastTarget = false;

            Shortcut("Мой\nкомпьютер", TopLeft, new Vector2(76, -69), 0);
            Shortcut("StreamCast", TopLeft, new Vector2(76, -169), 1, openDashboard);
            Shortcut("NetSurf", TopLeft, new Vector2(76, -259), 2);
            Shortcut("GameHub", TopLeft, new Vector2(76, -349), 3);
            Shortcut("Strike 2", TopLeft, new Vector2(76, -439), 4);
            Shortcut("Defense 2", TopLeft, new Vector2(76, -529), 5);
            Shortcut("Auction", TopLeft, new Vector2(76, -619), 6, openDashboard);
            Shortcut("Корзина", BottomRight, new Vector2(-72, 131), 7);

            var taskbar = MakeRect(desktop, "Taskbar");
            taskbar.anchorMin = Vector2.zero;
            taskbar.anchorMax = Vector2.right;
            taskbar.pivot = new Vector2(.5f, 0);
            taskbar.sizeDelta = new Vector2(0, 61);
            Paint(taskbar, new Color32(9, 14, 35, 241));
            var line = MakeRect(taskbar, "Top Edge");
            line.anchorMin = TopLeft;
            line.anchorMax = Vector2.one;
            line.pivot = new Vector2(.5f, 1);
            line.sizeDelta = new Vector2(0, 1);
            Paint(line, new Color32(127, 122, 183, 210));

            var launcher = Place(taskbar, "Launcher", Vector2.zero, new Vector2(47, 31), Vector2.one * 33);
            for (int row = -1; row <= 1; row++)
                for (int col = -1; col <= 1; col++)
                    Paint(Place(launcher, "Dot", Vector2.one * .5f, new Vector2(col * 8, row * 8), Vector2.one * 4), Ink);

            var search = Place(taskbar, "Search", Vector2.zero, new Vector2(94, 31), Vector2.one * 25);
            Icon(search, Ink, new[] {9, 2, 14, 3, 17, 7, 17, 12, 14, 16, 9, 17, 4, 15, 2, 11, 3, 6, 6, 3, 9, 2},
                new[] {15, 15, 22, 22});

            var separator = Place(taskbar, "Status Divider", BottomRight, new Vector2(-210, 31), new Vector2(1, 32));
            Paint(separator, new Color32(127, 122, 183, 170));
            var network = Place(taskbar, "Network", BottomRight, new Vector2(-163, 31), Vector2.one * 29);
            Icon(network, Ink, new[] {2, 8, 7, 4, 12, 3, 17, 4, 22, 8}, new[] {5, 12, 9, 9, 15, 9, 19, 12}, new[] {9, 16, 12, 14, 15, 16}, new[] {12, 19, 12, 20});
            var audio = Place(taskbar, "Volume", BottomRight, new Vector2(-120, 31), Vector2.one * 29);
            Icon(audio, Ink, new[] {2, 9, 6, 9, 11, 5, 11, 19, 6, 15, 2, 15, 2, 9}, new[] {15, 8, 17, 12, 15, 16}, new[] {19, 5, 22, 9, 22, 15, 19, 19});
            Label(taskbar, "Clock", ClockTime, BottomRight, new Vector2(-54, 31), new Vector2(84, 36), 21);
        }

        private void Shortcut(string title, Vector2 anchor, Vector2 position, int iconIndex, Action open = null)
        {
            var shortcut = Place(desktop, title.Replace('\n', ' '), anchor, position, new Vector2(108, 86));
            if (open != null)
            {
                var highlight = Paint(shortcut, Color.white);
                highlight.raycastTarget = true;
                var button = shortcut.gameObject.AddComponent<Button>();
                button.targetGraphic = highlight;
                var colors = button.colors;
                colors.normalColor = Color.clear;
                colors.disabledColor = Color.clear;
                colors.highlightedColor = new Color(0.52f, 0.67f, 1, .16f);
                colors.selectedColor = colors.highlightedColor;
                colors.pressedColor = new Color(0.52f, 0.67f, 1, .29f);
                button.colors = colors;
                button.onClick.AddListener(() => open());
            }
            var icon = Place(shortcut, "Icon", Center, new Vector2(0, 16), Vector2.one * 59).gameObject.AddComponent<RawImage>();
            icon.texture = shortcutIcons;
            icon.uvRect = new Rect((float)iconIndex / ShortcutIconCount, 0, 1f / ShortcutIconCount, 1);
            icon.raycastTarget = false;
            Label(shortcut, "Label", title, Center, new Vector2(0, -24), new Vector2(108, 38), 15);
        }

        private static void Icon(RectTransform icon, Color color, params int[][] paths)
        {
            foreach (var path in paths)
            {
                for (int i = 2; i < path.Length; i += 2)
                {
                    var a = new Vector2(path[i - 2] / 24f, 1f - path[i - 1] / 24f);
                    var b = new Vector2(path[i] / 24f, 1f - path[i + 1] / 24f);
                    var delta = (b - a) * icon.sizeDelta.x;
                    var stroke = Place(icon, "Stroke", (a + b) * .5f, Vector2.zero, new Vector2(delta.magnitude + 1, 2));
                    stroke.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                    Paint(stroke, color);
                }
            }
        }

        private TextMeshProUGUI Label(RectTransform parent, string name, string text, Vector2 anchor, Vector2 position,
            Vector2 size, float fontSize)
        {
            var label = Place(parent, name, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = Ink;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static Image Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform MakeRect(RectTransform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Fill(RectTransform parent, string name)
        {
            var rect = MakeRect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Place(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = MakeRect(parent, name);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
