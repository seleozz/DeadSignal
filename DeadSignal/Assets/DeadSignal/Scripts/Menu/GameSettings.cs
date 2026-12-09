using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Настройки игрока: звук, мышь, яркость, экран, графика. Хранятся в PlayerPrefs,
    /// применяются при запуске и сразу при изменении в меню.
    /// Чувствительность и инверсию мыши читает <see cref="FirstPersonController"/>,
    /// яркость двигает <see cref="BrightnessDriver"/> (сдвиг экспозиции пост-обработки).
    /// </summary>
    [KeepOnNewGame]
    public static class GameSettings
    {
        private const string Prefix = "DeadSignal.Settings.";
        private const int DefaultFrameRateLimit = 60;
        private static readonly int[] FrameRateOptions = { 30, 60, 90, 120, 144, -1 };
        internal static readonly string[] FrameRateLabels = Array.ConvertAll(FrameRateOptions,
            fps => fps < 0 ? "БЕЗ ЛИМИТА" : $"{fps} FPS");
#if UNITY_STANDALONE && !UNITY_EDITOR
        private static FrameRateController frameRateController;
#endif

        public const float DefaultVolume = 0.8f;
        public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;

        public static float MasterVolume { get; private set; } = DefaultVolume;
        public static float MouseSensitivity { get; private set; } = 1f;
        public static bool InvertY { get; private set; }
        /// <summary>-1..1, 0 — как задумано авторами.</summary>
        public static float Brightness { get; private set; }
        public static bool Fullscreen { get; private set; } = true;
        public static Vector2Int Resolution { get; private set; }
        public static int Quality { get; private set; }
        public static bool VSync { get; private set; } = true;
        public static int FrameRateLimit { get; private set; } = DefaultFrameRateLimit;
        internal static int FrameRateOption => Array.IndexOf(FrameRateOptions, FrameRateLimit);

        public static event Action Changed;

        private static string[] qualityLabels;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
            qualityLabels = null;
#if UNITY_STANDALONE && !UNITY_EDITOR
            frameRateController = null;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            Load();
            AudioListener.volume = MasterVolume;
#if UNITY_STANDALONE && !UNITY_EDITOR
            frameRateController = new GameObject("Frame Rate Controller").AddComponent<FrameRateController>();
#endif
            ApplyQuality();
            // Разрешение в редакторе не трогаем; в билде — только если игрок его уже менял.
            if (!Application.isEditor && PlayerPrefs.HasKey(Prefix + "Width")) ApplyDisplay();
            BrightnessDriver.Ensure();
        }

        private static void Load()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Volume", DefaultVolume));
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Sensitivity", 1f), MinSensitivity, MaxSensitivity);
            InvertY = PlayerPrefs.GetInt(Prefix + "InvertY", 0) != 0;
            Brightness = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Brightness", 0f), -1f, 1f);
            Fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : 1) != 0;
            Resolution = new Vector2Int(PlayerPrefs.GetInt(Prefix + "Width", Screen.width), PlayerPrefs.GetInt(Prefix + "Height", Screen.height));
            int levels = Mathf.Max(1, QualitySettings.names.Length);
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Quality", QualitySettings.GetQualityLevel()), 0, levels - 1);
            VSync = PlayerPrefs.GetInt(Prefix + "VSync", QualitySettings.vSyncCount > 0 ? 1 : 0) != 0;
            int savedLimit = PlayerPrefs.GetInt(Prefix + "FrameRateLimit", DefaultFrameRateLimit);
            FrameRateLimit = Array.IndexOf(FrameRateOptions, savedLimit) >= 0 ? savedLimit : DefaultFrameRateLimit;
        }

        public static void Save() => PlayerPrefs.Save();

        // ───────────────────────────── Сеттеры ─────────────────────────────

        public static void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(Prefix + "Volume", MasterVolume);
            Changed?.Invoke();
        }

        public static void SetMouseSensitivity(float value)
        {
            MouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(Prefix + "Sensitivity", MouseSensitivity);
            Changed?.Invoke();
        }

        public static void SetInvertY(bool value)
        {
            InvertY = value;
            PlayerPrefs.SetInt(Prefix + "InvertY", value ? 1 : 0);
            Changed?.Invoke();
        }

        public static void SetBrightness(float value)
        {
            Brightness = Mathf.Clamp(value, -1f, 1f);
            PlayerPrefs.SetFloat(Prefix + "Brightness", Brightness);
            Changed?.Invoke();
        }

        public static void SetFullscreen(bool value)
        {
            Fullscreen = value;
            PlayerPrefs.SetInt(Prefix + "Fullscreen", value ? 1 : 0);
            ApplyDisplay();
            Changed?.Invoke();
        }

        public static void SetResolution(Vector2Int value)
        {
            if (value.x <= 0 || value.y <= 0) return;
            Resolution = value;
            PlayerPrefs.SetInt(Prefix + "Width", value.x);
            PlayerPrefs.SetInt(Prefix + "Height", value.y);
            ApplyDisplay();
            Changed?.Invoke();
        }

        public static void SetQuality(int level)
        {
            Quality = Mathf.Clamp(level, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            PlayerPrefs.SetInt(Prefix + "Quality", Quality);
            ApplyQuality();
            Changed?.Invoke();
        }

        public static void SetVSync(bool value)
        {
            VSync = value;
            PlayerPrefs.SetInt(Prefix + "VSync", value ? 1 : 0);
            ApplyFramePacing();
            Changed?.Invoke();
        }

        internal static void SelectFrameRateOption(int index) => SetFrameRateLimit(FrameRateOptions[index]);

        public static void SetFrameRateLimit(int fps)
        {
            if (Array.IndexOf(FrameRateOptions, fps) < 0) return;
            FrameRateLimit = fps;
            PlayerPrefs.SetInt(Prefix + "FrameRateLimit", fps);
            ApplyFramePacing();
            Changed?.Invoke();
        }

        public static void ResetToDefaults()
        {
            foreach (string key in new[] { "Volume", "Sensitivity", "InvertY", "Brightness", "Fullscreen", "Width", "Height", "Quality", "VSync", "FrameRateLimit" })
                PlayerPrefs.DeleteKey(Prefix + key);

            SetMasterVolume(DefaultVolume);
            SetMouseSensitivity(1f);
            SetInvertY(false);
            SetBrightness(0f);
            SetQuality(QualitySettings.names.Length - 1);
            SetVSync(true);
            SetFrameRateLimit(DefaultFrameRateLimit);
            UnityEngine.Resolution currentDisplay = Screen.currentResolution;
            Fullscreen = true;
            PlayerPrefs.SetInt(Prefix + "Fullscreen", 1);
            SetResolution(new Vector2Int(currentDisplay.width, currentDisplay.height));
            Save();
        }

        // ───────────────────────────── Применение ─────────────────────────────

        private static void ApplyQuality()
        {
            if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != Quality)
                QualitySettings.SetQualityLevel(Quality, true);
            ApplyFramePacing();
        }

        private static void ApplyFramePacing()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (frameRateController != null)
            {
                frameRateController.ApplySettings();
                return;
            }
#endif
            QualitySettings.vSyncCount = VSync ? 1 : 0;
        }

        private static void ApplyDisplay()
        {
            if (Application.isEditor) return;
            Screen.SetResolution(Resolution.x, Resolution.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        // ───────────────────────────── Списки для меню ─────────────────────────────

        /// <summary>Доступные разрешения без дублей по частоте; текущее всегда в списке.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (UnityEngine.Resolution mode in Screen.resolutions)
            {
                var size = new Vector2Int(mode.width, mode.height);
                if (size.x >= 800 && size.y >= 600 && !list.Contains(size)) list.Add(size);
            }
            if (Resolution.x > 0 && !list.Contains(Resolution)) list.Add(Resolution);
            if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static string[] QualityLabels
        {
            get
            {
                if (qualityLabels != null && qualityLabels.Length == QualitySettings.names.Length) return qualityLabels;
                string[] names = QualitySettings.names;
                qualityLabels = new string[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    qualityLabels[i] = names[i] switch
                    {
                        "Mobile" => "НИЗКОЕ",
                        "PC" => "ВЫСОКОЕ",
                        "Very Low" => "ОЧЕНЬ НИЗКОЕ",
                        "Low" => "НИЗКОЕ",
                        "Medium" => "СРЕДНЕЕ",
                        "High" => "ВЫСОКОЕ",
                        "Very High" => "ОЧЕНЬ ВЫСОКОЕ",
                        "Ultra" => "УЛЬТРА",
                        _ => names[i].ToUpperInvariant(),
                    };
                }
                return qualityLabels;
            }
        }
    }
}
