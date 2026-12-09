using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        public static NorthwellDesktop CreateTemplate(NorthwellSkin skin, Transform parent = null)
        {
            var obj = new GameObject("NorthwellOS", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            obj.transform.SetParent(parent, false);
            var view = obj.AddComponent<NorthwellDesktop>();
            view.ui = new NorthwellLayout(skin);
            view.canvas = obj.GetComponent<Canvas>();
            view.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            view.canvas.sortingOrder = 20;
            view.raycaster = obj.GetComponent<GraphicRaycaster>();
            var scaler = obj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Paint(Fill(obj.transform, "Letterbox"), Color.black);
            view.root = Fill(obj.transform, "Display");
            var ratio = view.root.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectRatio = 16f / 9;
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            view.BuildShell();
            return view;
        }

        private void BuildShell()
        {
            desktop = Fill(root, "Desktop");
            wallpaper = Art(Fill(desktop, "Wallpaper"), Skin.desktopWallpaper);
            AddDesktopScrim(desktop);
            windowLayer = Fill(desktop, "Windows", bottom: Bar);

            shortcuts = new Button[AppNames.Length];
            int[] columns = { 0, 1, 2, 1, 1, 2, 0 };
            int[] rows = { 0, 0, 0, 1, 3, 3, 3 };
            for (int i = 0; i < AppNames.Length; i++)
                shortcuts[i] = Shortcut(AppNames[i], AppGlyph((App)i), 52 + columns[i] * 126, 54 + rows[i] * 124);
            extraShortcuts = new[]
            {
                Shortcut("Streams", NorthwellIcon.Glyph.Explorer, 52, 178, "Стримы"),
                Shortcut("Projects", NorthwellIcon.Glyph.Explorer, 52, 302, "Проекты"),
                Shortcut("Strikepoint 2", NorthwellIcon.Glyph.Strikepoint, 304, 178),
                Shortcut("Ancient Rift", NorthwellIcon.Glyph.Rift, 178, 302),
                Shortcut("Recycle Bin", NorthwellIcon.Glyph.Trash, 1767, 889, "Корзина")
            };
            ArrangeDesktopShortcuts();
            windowLayer.SetAsLastSibling();

            outside = Fill(desktop, "DismissLauncher");
            outsideButton = ui.Button(outside, "", null, transparent: true);
            outsideButton.transition = Selectable.Transition.None;
            outsideButton.targetGraphic.color = Color.clear;
            outsideButton.navigation = new Navigation { mode = Navigation.Mode.None };
            outside.gameObject.SetActive(false);

            taskbar = Bottom(desktop, "Taskbar", 0, 0, 1920, Bar);
            Paint(taskbar, new Color32(28, 27, 25, 253), true);
            Paint(Box(taskbar, "TopEdge", 0, 0, 1920, 1), Skin.edge);
            startMenu = IconButton(taskbar, "Launcher", NorthwellIcon.Glyph.Launcher, 12, 5, 58, 52, Skin.accent);
            Paint(Box(taskbar, "Separator", 72, 12, 1, 38), Skin.edge);
            tasks = new Button[AppNames.Length];
            taskLights = new Image[AppNames.Length];
            for (int i = 0; i < AppNames.Length; i++)
            {
                tasks[i] = IconButton(taskbar, AppNames[i], AppGlyph((App)i), 82 + i * 65, 5, 59, 52, Skin.text);
                taskLights[i] = Paint(Box(tasks[i].transform, "Running", 13, 49, 33, 2), Color.clear);
            }
            networkButton = Tray("Network", NorthwellIcon.Glyph.Network, 1575, 121, out trayNetwork);
            volumeButton = Tray("Volume", NorthwellIcon.Glyph.Volume, 1703, 95, out trayVolume);
            clockButton = ui.Button(Box(taskbar, "Clock", 1805, 5, 101, 52), "", null, transparent: true);
            trayTime = ui.Label(Fill(clockButton.transform, "Time"), "00:00", 23, TextAlignmentOptions.Center);

            launcher = Bottom(desktop, "ApplicationLauncher", 12, 72, 350, 593);
            Paint(launcher, Skin.edge, true);
            Paint(Fill(launcher, "Surface", 1, 1, 1, 1), Skin.graphite, true);
            launcherGroup = launcher.gameObject.AddComponent<CanvasGroup>();
            search = ui.Input(Box(launcher, "Search", 13, 14, 324, 45), "Поиск приложений");
            launchers = new Button[AppNames.Length];
            var appList = Box(launcher, "Applications", 12, 72, 326, 350);
            var listLayout = appList.gameObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 2;
            listLayout.childControlHeight = false;
            listLayout.childControlWidth = true;
            listLayout.childForceExpandHeight = false;
            for (int i = 0; i < AppNames.Length; i++)
            {
                var row = Box(appList, AppNames[i], 0, 0, 326, 42);
                launchers[i] = ui.Button(row, "", null, transparent: true);
                AddIcon(Box(row, "Icon", 11, 8, 26, 26), AppGlyph((App)i), Skin.text);
                ui.Label(Fill(row, "Label", 51, 0, 10), AppNames[i], 21);
            }
            Paint(Box(launcher, "Divider", 12, 431, 326, 1), Skin.edge);
            lockButton = MenuPower("Lock computer", "Заблокировать", 440);
            restartButton = MenuPower("Restart", "Перезагрузить", 485);
            shutdownButton = MenuPower("Shut down", "Выключить", 530);
            launcher.gameObject.SetActive(false);

            notices = Bottom(desktop, "Notifications", 1468, 76, 434, 0);
            modal = Fill(desktop, "Modal");
            Paint(modal, new Color(0, 0, 0, .66f), true);
            var dialog = Box(modal, "Dialog", 646, 375, 628, 280);
            Paint(dialog, Skin.edge);
            Paint(Fill(dialog, "Surface", 1, 1, 1, 1), Skin.graphite);
            modalTitle = ui.Label(Box(dialog, "Title", 29, 22, 565, 49), "", 32);
            modalBody = ui.Label(Box(dialog, "Message", 29, 81, 565, 99), "", 23, color: Skin.muted, wrap: true);
            modalCancel = ui.Button(Box(dialog, "Cancel", 270, 202, 145, 49), "Отмена", null);
            modalAccept = ui.Button(Box(dialog, "Confirm", 427, 202, 171, 49), "Подтвердить", null, primary: true);
            modal.gameObject.SetActive(false);

            lockScreen = Fill(root, "LockScreen");
            lockGroup = lockScreen.gameObject.AddComponent<CanvasGroup>();
            lockWallpaper = Art(Fill(lockScreen, "Wallpaper"), Skin.lockWallpaper);
            var shade = Paint(Fill(lockScreen, "Shade"), new Color(0, 0, 0, .18f));
            shade.raycastTarget = false;
            lockDetails = Fill(lockScreen, "LockDetails").gameObject.AddComponent<CanvasGroup>();
            Brand(Box(lockDetails.transform, "Brand", 110, 108, 38, 29));
            var brandName = ui.Label(Box(lockDetails.transform, "Wordmark", 162, 97, 366, 47), "N O R T H W E L L   O S", 23);
            brandName.fontStyle = FontStyles.Bold;
            lockTime = ui.Label(Box(lockDetails.transform, "Time", 104, 234, 706, 147), "14:27", 135);
            lockTime.fontWeight = FontWeight.Light;
            lockTime.overflowMode = TextOverflowModes.Overflow;
            lockDate = ui.Label(Box(lockDetails.transform, "Date", 111, 382, 620, 47), "среда, 18 марта", 36);
            Paint(Box(lockDetails.transform, "Accent", 111, 457, 92, 3), Skin.accent);
            var unlockRect = Box(lockDetails.transform, "Unlock", 725, 924, 470, 103);
            unlock = ui.Button(unlockRect, "", null, transparent: true);
            AddIcon(Box(unlockRect, "Lock", 218, 9, 34, 34), NorthwellIcon.Glyph.Lock, Skin.text);
            ui.Label(Box(unlockRect, "Prompt", 0, 48, 470, 40), "Нажмите любую клавишу", 24, TextAlignmentOptions.Center);

            boot = Fill(root, "BootScreen");
            Paint(boot, Skin.deep, true);
            bootGroup = boot.gameObject.AddComponent<CanvasGroup>();
            bootMark = Box(boot, "Mark", 912, 371, 96, 68);
            bootMark.gameObject.AddComponent<CanvasGroup>();
            (bootSlashA, bootSlashB) = Brand(bootMark);
            bootText = Fill(boot, "Status").gameObject.AddComponent<CanvasGroup>();
            ui.Label(Box(bootText.transform, "Wordmark", 500, 458, 920, 67), "N O R T H W E L L   O S", 44, TextAlignmentOptions.Center);
            var rail = Box(bootText.transform, "Progress", 690, 626, 540, 8);
            Paint(rail, Skin.surface);
            bootProgress = Box(rail, "Fill", 0, 0, 540, 8);
            Paint(bootProgress, Skin.accent);
            ui.Label(Box(bootText.transform, "Loading", 640, 652, 640, 42), "Загрузка системы…", 24, TextAlignmentOptions.Center, Skin.muted);

            var effect = Fill(root, "NarrativeEffects");
            distortion = effect.gameObject.AddComponent<CanvasGroup>();
            distortion.alpha = 0;
            distortion.blocksRaycasts = false;
            for (int i = 0; i < 13; i++)
                Paint(Box(effect, "Interference", 0, 51 + i * 78, 1920, i % 3 == 0 ? 9 : 2),
                    i % 2 == 0 ? Skin.accent : Skin.text);
        }

        private (RectTransform, RectTransform) Brand(RectTransform parent)
        {
            float scale = parent.sizeDelta.x / 96f;
            var a = Box(parent, "SlashA", 5 * scale, 3 * scale, 19 * scale, 68 * scale);
            var b = Box(parent, "SlashB", 47 * scale, 3 * scale, 19 * scale, 68 * scale);
            a.localRotation = b.localRotation = Quaternion.Euler(0, 0, -34);
            Paint(a, Skin.accent);
            Paint(b, Skin.accent);
            return (a, b);
        }

        private void ArrangeDesktopShortcuts()
        {
            shortcuts[(int)App.Explorer].gameObject.SetActive(false);
            shortcuts[(int)App.Terminal].gameObject.SetActive(false);
            extraShortcuts[0].gameObject.SetActive(false);
            extraShortcuts[1].gameObject.SetActive(false);

            var column = new[]
            {
                shortcuts[(int)App.Broadcast], shortcuts[(int)App.Orbit], shortcuts[(int)App.Vault],
                extraShortcuts[2], extraShortcuts[3],
                shortcuts[(int)App.Direct], shortcuts[(int)App.Settings]
            };
            for (int i = 0; i < column.Length; i++)
                ((RectTransform)column[i].transform).anchoredPosition = new Vector2(52, -54 - i * 116);
        }

        private static NorthwellIcon.Glyph AppGlyph(App app) => app switch
        {
            App.Explorer => NorthwellIcon.Glyph.Explorer,
            App.Broadcast => NorthwellIcon.Glyph.Broadcast,
            App.Orbit => NorthwellIcon.Glyph.Orbit,
            App.Vault => NorthwellIcon.Glyph.Vault,
            App.Direct => NorthwellIcon.Glyph.Direct,
            App.Settings => NorthwellIcon.Glyph.Settings,
            _ => NorthwellIcon.Glyph.Terminal
        };

        private Button Shortcut(string name, NorthwellIcon.Glyph glyph, float x, float y, string label = null)
        {
            var rect = Box(desktop, name, x, y, 116, 105);
            var button = ui.Button(rect, "", null, transparent: true);
            Paint(Box(rect, "IconTile", 26, 5, 64, 59), new Color(0, 0, 0, .43f));
            AddIcon(Box(rect, "Icon", 37, 13, 42, 42), glyph,
                glyph == NorthwellIcon.Glyph.Broadcast ? Skin.accent : Skin.text);
            label ??= glyph == NorthwellIcon.Glyph.Broadcast ? "Broadcast\nStudio" : name;
            var caption = ui.Label(Box(rect, "Label", 0, 64, 116, 48), label, 19, TextAlignmentOptions.Center, wrap: true);
            var shadow = caption.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .85f);
            shadow.effectDistance = new Vector2(1, -2);
            return button;
        }

        private Button IconButton(Transform parent, string name, NorthwellIcon.Glyph glyph, float x, float y,
            float width, float height, Color color, System.Action action = null)
        {
            var rect = Box(parent, name, x, y, width, height);
            var button = ui.Button(rect, "", action, transparent: true);
            AddIcon(Box(rect, "Icon", (width - 30) / 2, (height - 30) / 2, 30, 30), glyph, color);
            return button;
        }

        private Button Tray(string name, NorthwellIcon.Glyph glyph, float x, float width, out TMP_Text value)
        {
            var rect = Box(taskbar, name, x, 5, width, 52);
            var button = ui.Button(rect, "", null, transparent: true);
            AddIcon(Box(rect, "Icon", 10, 14, 25, 25), glyph, Skin.text);
            value = ui.Label(Fill(rect, "Status", 43), "", 19);
            return button;
        }

        private Button MenuPower(string name, string label, float y) =>
            ui.Button(Box(launcher, name, 13, y, 324, 42), label, null,
                transparent: true, alignment: TextAlignmentOptions.MidlineLeft);

        private static RawImage Art(RectTransform rect, Texture texture)
        {
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            Cover(image, texture);
            return image;
        }

        private static RectTransform Bottom(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void AddIcon(RectTransform rect, NorthwellIcon.Glyph glyph, Color color)
        {
            var icon = rect.gameObject.AddComponent<NorthwellIcon>();
            icon.Shape = glyph;
            icon.color = color;
            icon.raycastTarget = false;
        }

        private static void AddDesktopScrim(RectTransform desktop)
        {
            if (desktop.Find("ShortcutScrim") != null) return;
            var shade = Fill(desktop, "ShortcutScrim").gameObject.AddComponent<NorthwellWallpaperShade>();
            shade.raycastTarget = false;
            shade.transform.SetSiblingIndex(1);
        }
    }
}
