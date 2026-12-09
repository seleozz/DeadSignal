using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        private RectTransform settingsPage, gamePage;
        private TMP_Text settingsClock, downloadState;
        private int gameIndex;
        private float downloadStarted = -1;
        private int downloadProgress = -1;
        private string deviceName;
        private readonly string[] settingsSections =
            { "Система", "Экран", "Звук", "Сеть", "Уведомления", "Персонализация", "Дата и время", "Приложения" };
        private readonly string[] gameNames = { "Strikepoint 2", "Ancient Rift" };
        private void BuildVault(RectTransform parent)
        {
            var side = Sidebar(parent, "Library", 232);
            ui.Label(Box(side, "Title", 19, 9, 200, 45), "Библиотека", 29);
            for (int i = 0; i < gameNames.Length; i++)
            {
                int index = i;
                SideButton(side, gameNames[i], 63 + i * 48, 232, () => RenderGame(index));
            }
            ui.Label(Box(side, "Friends", 20, 216, 206, 44), "Друзья", 24);
            ui.Label(Box(side, "Online", 20, 264, 201, 40), "Мира  ·  В сети", 20, color: Skin.success);
            ui.Label(Box(side, "Offline", 20, 309, 203, 40), "Frostwire  ·  Не в сети", 20, color: Skin.muted);
            gamePage = Fill(parent, "GameDetails", 245, 0, 0, 0);
            RenderGame(gameIndex);
        }

        private void OpenGame(int index)
        {
            OpenApp(App.Vault);
            RenderGame(index);
        }

        private void RenderGame(int index)
        {
            gameIndex = index;
            ClearRows(gamePage);
            var art = Box(gamePage, "LibraryArtwork", 12, 14, 722, 250);
            Paint(art, index == 0 ? new Color32(45, 50, 40, 255) : new Color32(57, 48, 62, 255));
            for (int i = 0; i < 9; i++)
            {
                var inlay = Box(art, "Inlay", 420 + i * 29, 22 + i * 12, 112, 4);
                inlay.localRotation = Quaternion.Euler(0, 0, index == 0 ? -42 : 42);
                Paint(inlay, new Color(1, 1, 1, .10f));
            }
            AddIcon(Box(art, "GameMark", 44, 58, 117, 117), index == 0 ? NorthwellIcon.Glyph.Strikepoint : NorthwellIcon.Glyph.Rift,
                index == 0 ? new Color32(206, 198, 139, 255) : new Color32(213, 186, 218, 255));
            ui.Label(Box(art, "GameTitle", 184, 71, 521, 73), gameNames[index], 57);
            ui.Label(Box(art, "Genre", 189, 146, 492, 36), index == 0 ? "ТАКТИЧЕСКИЙ ШУТЕР" : "СОРЕВНОВАТЕЛЬНАЯ MOBA",
                20, color: Skin.muted);
            ui.Label(Box(gamePage, "Description", 17, 288, 715, 95), index == 0
                ? "Координируйся с отрядом в тактических матчах по раундам."
                : "Выбери героя и защищай переправы в фэнтези-матчах пять на пять.", 26, wrap: true);
            ActionButton(gamePage, "Играть", 17, 411, 166, () => LaunchGame(index), true, 55);
            ui.Label(Box(gamePage, "Installed", 204, 415, 330, 45), "Установлено · Готово к запуску", 22, color: Skin.success);
            ActionButton(gamePage, "Проверить файлы", 17, 512, 214, () =>
            {
                downloadStarted = Time.unscaledTime;
                downloadProgress = -1;
            });
            downloadState = ui.Label(Box(gamePage, "DownloadQueue", 250, 513, 461, 40), "Загрузки · Обновлений нет", 21, color: Skin.muted);
        }

        private void LaunchGame(int index)
        {
            string name = gameNames[index];
            ShowModal(name, "Игра установлена. Можно посмотреть её экран запуска.", () =>
                Notify("GameVault", $"Пробный запуск {name} завершён.", App.Vault), "Запустить");
        }

        private void OpenSettings(int index)
        {
            OpenApp(App.Settings);
            RenderSettings(index);
        }

        private void BuildSettings(RectTransform parent)
        {
            deviceName = PlayerPrefs.GetString(Prefs + "DeviceName", "Streamer-PC");
            var nav = Sidebar(parent, "SettingsSections", 232);
            for (int i = 0; i < settingsSections.Length; i++)
            {
                int index = i;
                SideButton(nav, settingsSections[i], 13 + i * 51, 232, () => RenderSettings(index));
            }
            settingsPage = Fill(parent, "Page", 244, 0, 0, 0);
            RenderSettings(0);
        }

        private void RenderSettings(int index)
        {
            settingsClock = null;
            ClearRows(settingsPage);
            Heading(settingsPage, settingsSections[index], 18, 19, 664);
            switch (index)
            {
                case 0:
                    SettingsLine("Имя устройства", 98);
                    var nameInput = ui.Input(Box(settingsPage, "DeviceName", 270, 99, 300, 44), "Имя устройства", deviceName);
                    nameInput.characterLimit = 28;
                    ActionButton(settingsPage, "Сохранить", 582, 99, 144, () =>
                    {
                        if (string.IsNullOrWhiteSpace(nameInput.text)) return;
                        deviceName = nameInput.text.Trim();
                        PlayerPrefs.SetString(Prefs + "DeviceName", deviceName);
                        SavePreferences();
                    });
                    SettingsLine("Версия системы", 168, "Northwell OS 3.7.4");
                    SettingsLine("Язык интерфейса", 226, "Русский");
                    break;
                case 1:
                    SettingsLine("Экран", 98, "Основной монитор");
                    SettingsLine("Разрешение", 157, "1920 × 1080");
                    SettingsLine("Соотношение сторон", 216, "16:9");
                    ActionButton(settingsPage, "Сменить обои", 18, 303, 227, () => RenderSettings(5));
                    break;
                case 2:
                    var volumeReadout = SettingsLine("Громкость системы", 98, $"{Mathf.RoundToInt(volume * 100)}%");
                    var slider = MakeSlider(Box(settingsPage, "Volume", 18, 174, 580, 40));
                    slider.SetValueWithoutNotify(volume);
                    slider.onValueChanged.AddListener(value =>
                    {
                        volume = value; RefreshStatus();
                        volumeReadout.text = $"{Mathf.RoundToInt(value * 100)}%";
                        PlayerPrefs.SetFloat(Prefs + "Volume", value);
                        SavePreferences();
                    });
                    ActionButton(settingsPage, "Проверить звук", 18, 250, 204, () => computer.Sound(Skin.notification));
                    break;
                case 3:
                    SettingsLine("Состояние сети", 98, online && !networkFault ? "Подключено" : "Отключено");
                    ActionButton(settingsPage, online ? "Отключиться" : "Подключиться", 18, 176, 208, () =>
                    {
                        online = !online;
                        PlayerPrefs.SetInt(Prefs + "Network", online ? 1 : 0);
                        SavePreferences();
                        RefreshStatus();
                        OnStreamChanged();
                        if (orbitAddress != null) RenderOrbit();
                        RenderSettings(3);
                    });
                    break;
                case 4:
                    SettingsLine("Показ уведомлений", 98);
                    ActionButton(settingsPage, notifications ? "Включены" : "Выключены", 270, 99, 181, () =>
                    {
                        notifications = !notifications;
                        PlayerPrefs.SetInt(Prefs + "Notifications", notifications ? 1 : 0);
                        SavePreferences();
                        if (!notifications) ClearToasts();
                        RenderSettings(4);
                    });
                    break;
                case 5:
                    WallpaperChoice(Skin.desktopWallpaper, "Бетонный атриум", 18, false);
                    WallpaperChoice(Skin.lockWallpaper, "Оранжевый проём", 350, true);
                    break;
                case 6:
                    SettingsLine("Источник времени", 98, customClock ? "Игровое время" : "Местное время");
                    settingsClock = SettingsLine("Сейчас", 158);
                    UpdateSettingsClock();
                    ActionButton(settingsPage, "Использовать местное время", 18, 237, 325, () =>
                    {
                        customClock = frozen = false;
                        displayedMinute = -1;
                        UpdateClock();
                        RenderSettings(6);
                    });
                    break;
                case 7:
                    for (int i = 0; i < AppNames.Length; i++)
                    {
                        App app = (App)i;
                        ActionButton(settingsPage, AppNames[i], 18 + i % 2 * 303, 99 + i / 2 * 63, 284, () => OpenApp(app));
                    }
                    break;
            }
        }

        private TMP_Text SettingsLine(string title, float y, string value = "")
        {
            ui.Label(Box(settingsPage, title, 18, y, 246, 42), title, 23);
            return ui.Label(Box(settingsPage, title + "Value", 272, y, 443, 42), value, 23, color: Skin.muted);
        }

        private void WallpaperChoice(Texture texture, string caption, int x, bool alternate)
        {
            Art(Box(settingsPage, caption + "Preview", x, 107, 310, 173), texture);
            ActionButton(settingsPage, caption, x, 295, 310, () =>
            {
                useLockWallpaper = alternate;
                storyWallpaper = null;
                PlayerPrefs.SetInt(Prefs + "Wallpaper", alternate ? 1 : 0);
                SavePreferences();
                RepaintWallpaper();
                RenderSettings(5);
            }, alternate == useLockWallpaper);
        }

        private Slider MakeSlider(RectTransform rect)
        {
            var slider = rect.gameObject.AddComponent<Slider>();
            Paint(Fill(rect, "Rail", 0, 16, 0, 16), Skin.deep, true);
            var track = Fill(rect, "Track", 9, 16, 9, 16);
            var progress = Fill(track, "Progress");
            Paint(progress, Skin.accent);
            slider.fillRect = progress;
            var handleArea = Fill(rect, "HandleArea", 9, 0, 9);
            var handle = Fill(handleArea, "Handle", 0, 7, 0, 7);
            handle.sizeDelta = new Vector2(17, -14);
            slider.targetGraphic = Paint(handle, Skin.text, true);
            slider.handleRect = handle;
            return slider;
        }

        private void UpdateSettingsClock()
        {
            if (settingsClock != null) settingsClock.text = Clock.ToString(DateFormat + "  ·  HH:mm", Russian);
        }

        private void SavePreferences() => PlayerPrefs.Save();

        private void AdvanceApps(float dt)
        {
            AdvanceSpin(dt);
            if (meterBars != null && broadcastState.isActiveAndEnabled && Time.unscaledTime >= nextMeter)
            {
                nextMeter = Time.unscaledTime + .075f;
                float sample = micEnabled && microphoneSource
                    ? (.40f + .38f * Mathf.PerlinNoise(Time.unscaledTime * 2.9f, .8f)) * meterBars.Length : 0;
                for (int i = 0; i < meterBars.Length; i++)
                    meterBars[i].color = i < sample ? i < 13 ? Skin.success : Skin.accent : Skin.surface;
            }
            if (downloadStarted >= 0)
            {
                int progress = Mathf.Clamp(Mathf.FloorToInt((Time.unscaledTime - downloadStarted) * 29), 0, 100);
                if (downloadProgress != progress)
                {
                    downloadProgress = progress;
                    downloadState.text = progress == 100 ? "Загрузки · Файлы проверены" : $"Загрузки · Проверка {progress}%";
                    if (progress == 100) downloadStarted = -1;
                }
            }

            AdvanceDirect();
        }
    }
}
