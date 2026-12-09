using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>Общие страницы главного меню и паузы: «Настройки» и «Управление».</summary>
    internal static class MenuScreens
    {
        public static readonly Vector2 PageSize = new Vector2(900f, 760f);

        private static readonly string[] OffOn = { "ВЫКЛ", "ВКЛ" };
        private static readonly string[] ScreenModes = { "В ОКНЕ", "ПОЛНЫЙ ЭКРАН" };

        /// <summary>Заголовок страницы: крупное слово, моно-подпись и линия.</summary>
        public static void Header(RectTransform page, string title, string subtitle = null)
        {
            TextMeshProUGUI heading = MenuKit.Text(page, "Header", title, 52f, MenuKit.Ivory, TextAlignmentOptions.Left, spacing: 14f);
            MenuKit.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, 0f), new Vector2(860f, 64f));
            if (subtitle != null)
            {
                TextMeshProUGUI sub = MenuKit.Text(page, "Subtitle", subtitle, 18f, MenuKit.Muted, TextAlignmentOptions.Left, mono: true, spacing: 4f);
                MenuKit.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(31f, -66f), new Vector2(860f, 26f));
            }
            float ruleY = subtitle == null ? -78f : -104f;
            Image rule = UiKit.Image(page, "Rule", MenuKit.Line);
            MenuKit.Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, ruleY), new Vector2(840f, 1f));
            Image mark = UiKit.Image(page, "Mark", MenuKit.Red);
            MenuKit.Place(mark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, ruleY + 0.5f), new Vector2(56f, 2f));
        }

        // ───────────────────────────── Настройки ─────────────────────────────

        public static MenuPage Settings(MenuStack stack, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            MenuPage page = stack.Add(new MenuPage(parent, "Settings", anchor, pivot, position, PageSize));
            Header(page.Root, "НАСТРОЙКИ");
            RectTransform rows = MenuKit.Node(page.Root, "Rows", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -98f), new Vector2(0f, 600f));

            List<Vector2Int> resolutions = GameSettings.Resolutions();
            string[] resolutionLabels = ResolutionLabels(resolutions);
            page.Shown += () =>
            {
                resolutions = GameSettings.Resolutions();
                resolutionLabels = ResolutionLabels(resolutions);
            };
            page.Hidden += GameSettings.Save;

            MenuList list = page.List;
            list.Add(new MenuSlider(rows, "ГРОМКОСТЬ", 0f, 1f, 0.05f,
                () => GameSettings.MasterVolume, GameSettings.SetMasterVolume,
                v => Mathf.RoundToInt(v * 100f) + "%")).Description = "Общая громкость игры.";
            list.Add(new MenuSlider(rows, "ЧУВСТВИТЕЛЬНОСТЬ МЫШИ", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.1f,
                () => GameSettings.MouseSensitivity, GameSettings.SetMouseSensitivity,
                v => "×" + v.ToString("0.0", CultureInfo.InvariantCulture))).Description = "Как быстро поворачивается камера.";
            list.Add(new MenuSelector(rows, "ИНВЕРСИЯ ПО ВЕРТИКАЛИ", () => OffOn,
                () => GameSettings.InvertY ? 1 : 0, i => GameSettings.SetInvertY(i == 1))).Description = "Мышь вверх — взгляд вниз.";
            list.Add(new MenuSlider(rows, "ЯРКОСТЬ", -1f, 1f, 0.1f,
                () => GameSettings.Brightness, GameSettings.SetBrightness,
                v => Mathf.RoundToInt((v + 1f) * 50f) + "%")).Description = "Ночью в лесу темно — так задумано. 50% — как видят авторы.";
            list.Add(new MenuSelector(rows, "РЕЖИМ ЭКРАНА", () => ScreenModes,
                () => GameSettings.Fullscreen ? 1 : 0, i => GameSettings.SetFullscreen(i == 1))).Description = "Полный экран или окно.";
            list.Add(new MenuSelector(rows, "РАЗРЕШЕНИЕ", () => resolutionLabels,
                () => resolutions.IndexOf(GameSettings.Resolution),
                i => GameSettings.SetResolution(resolutions[Mathf.Clamp(i, 0, resolutions.Count - 1)]))).Description = "Разрешение экрана.";
            list.Add(new MenuSelector(rows, "КАЧЕСТВО ГРАФИКИ", () => GameSettings.QualityLabels,
                () => GameSettings.Quality, GameSettings.SetQuality)).Description = "Тени, сглаживание и дальность прорисовки.";
            list.Add(new MenuSelector(rows, "ЛИМИТ FPS", () => GameSettings.FrameRateLabels,
                () => GameSettings.FrameRateOption, GameSettings.SelectFrameRateOption)).Description =
                "При VSync частота кадров подстраивается под экран и может быть ниже лимита.";
            list.Add(new MenuSelector(rows, "ВЕРТИКАЛЬНАЯ СИНХРОНИЗАЦИЯ", () => OffOn,
                () => GameSettings.VSync ? 1 : 0, i => GameSettings.SetVSync(i == 1))).Description = "Убирает разрывы кадра. Выключи, если игра кажется «ватной».";
            list.Add(new MenuButton(rows, "СБРОСИТЬ ПО УМОЛЧАНИЮ",
                () => stack.Confirm("СБРОСИТЬ НАСТРОЙКИ?", "Звук, мышь, яркость и экран вернутся к исходным значениям.",
                    "СБРОСИТЬ", "ОТМЕНА", GameSettings.ResetToDefaults), 54f, 26f)).Description = "Вернуть всё как было.";
            list.Add(new MenuButton(rows, "НАЗАД", stack.Back, 54f, 26f)).Description = "Изменения сохраняются сразу.";
            list.Layout(54f);
            return page;
        }

        private static string[] ResolutionLabels(List<Vector2Int> resolutions)
        {
            var labels = new string[resolutions.Count];
            for (int i = 0; i < labels.Length; i++) labels[i] = resolutions[i].x + " × " + resolutions[i].y;
            return labels;
        }

        // ───────────────────────────── Управление ─────────────────────────────

        public static MenuPage Controls(MenuStack stack, RectTransform parent, Vector2 anchor, Vector2 pivot, Vector2 position)
        {
            MenuPage page = stack.Add(new MenuPage(parent, "Controls", anchor, pivot, position, PageSize));
            Header(page.Root, "УПРАВЛЕНИЕ", "КЛАВИАТУРА И МЫШЬ");

            float y = -150f;
            Section(page.Root, "НА НОГАХ", 30f, ref y);
            Row(page.Root, new[] { "W", "A", "S", "D" }, "Идти", 30f, ref y);
            Row(page.Root, new[] { "SHIFT" }, "Бежать", 30f, ref y);
            Row(page.Root, new[] { "МЫШЬ" }, "Осмотреться", 30f, ref y);
            Row(page.Root, new[] { "E" }, "Взаимодействие", 30f, ref y);
            Row(page.Root, new[] { "F" }, "Фонарик", 30f, ref y);
            Row(page.Root, new[] { "TAB", "I" }, "Рюкзак", 30f, ref y);
            Row(page.Root, new[] { "Q" }, "Телефон и чат", 30f, ref y);
            Row(page.Root, new[] { "M" }, "Карта", 30f, ref y);
            Row(page.Root, new[] { "ESC" }, "Пауза", 30f, ref y);

            float right = -150f;
            Section(page.Root, "ЗА РУЛЁМ", 480f, ref right);
            Row(page.Root, new[] { "W", "S" }, "Газ / тормоз", 480f, ref right);
            Row(page.Root, new[] { "A", "D" }, "Руль", 480f, ref right);
            Row(page.Root, new[] { "1", "2", "3" }, "Ответить чату", 480f, ref right);
            right -= 18f;
            Section(page.Root, "ЗА КОМПЬЮТЕРОМ", 480f, ref right);
            Row(page.Root, new[] { "МЫШЬ" }, "Окна и кнопки", 480f, ref right);
            Row(page.Root, new[] { "ESC" }, "Встать из-за стола", 480f, ref right);

            RectTransform footer = MenuKit.Node(page.Root, "Footer", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y - 26f), new Vector2(0f, 60f));
            page.List.Add(new MenuButton(footer, "НАЗАД", stack.Back, 54f, 26f)).Description = "Удачи. Она тебе понадобится.";
            page.List.Layout(56f);
            return page;
        }

        private static void Section(RectTransform parent, string title, float x, ref float y)
        {
            TextMeshProUGUI label = MenuKit.Text(parent, "Section " + title, title, 18f, MenuKit.Accent, TextAlignmentOptions.Left, mono: true, spacing: 6f);
            MenuKit.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(400f, 30f));
            y -= 44f;
        }

        private static void Row(RectTransform parent, string[] keys, string action, float x, ref float y)
        {
            float cursor = x;
            foreach (string key in keys)
                cursor += MenuKit.Keycap(parent, key, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(cursor, y), 32f) + 6f;
            TextMeshProUGUI label = MenuKit.Text(parent, "Action " + action, action, 22f, MenuKit.Ivory, TextAlignmentOptions.Left);
            MenuKit.Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(Mathf.Max(cursor + 10f, x + 170f), y), new Vector2(260f, 32f));
            y -= 42f;
        }
    }
}
