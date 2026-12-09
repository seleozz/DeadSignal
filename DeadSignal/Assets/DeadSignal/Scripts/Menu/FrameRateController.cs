using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSignal
{
    [DefaultExecutionOrder(-1000)]
    internal sealed class FrameRateController : MonoBehaviour
    {
        private const int BackgroundFrameRate = 15;
        private const int MaxVSyncCount = 4;

        private bool focused;
        private bool paused;
        private float nextDisplayCheck;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            focused = Application.isFocused;
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            ApplySettings();
        }

        private void OnApplicationPause(bool value)
        {
            paused = value;
            ApplySettings();
        }

        private void Update()
        {
            if (focused && !paused && GameSettings.VSync && GameSettings.FrameRateLimit > 0 &&
                Time.unscaledTime >= nextDisplayCheck)
                ApplySettings();
        }

        internal void ApplySettings()
        {
            if (!focused || paused)
            {
                Apply(BackgroundFrameRate, 0, 1);
                return;
            }

            int limit = GameSettings.FrameRateLimit;
            if (!GameSettings.VSync)
            {
                Apply(limit, 0, 1);
                return;
            }

            nextDisplayCheck = Time.unscaledTime + 1f;
            double refreshRate = Screen.mainWindowDisplayInfo.refreshRate.value;
            GetSyncIntervals(refreshRate, limit, out int syncCount, out int renderInterval);
            Apply(limit, syncCount, renderInterval);
        }

        internal static void GetSyncIntervals(double refreshRate, int limit, out int syncCount, out int renderInterval)
        {
            // Синхронизация с целым числом обновлений экрана сохраняет равномерную выдачу кадров.
            int refreshes = limit > 0 && refreshRate > 0 && !double.IsInfinity(refreshRate)
                ? Math.Max(1, (int)Math.Ceiling((refreshRate - 0.01) / limit))
                : 1;

            syncCount = Math.Min(refreshes, MaxVSyncCount);
            while (refreshes % syncCount != 0) syncCount--;
            renderInterval = refreshes / syncCount;
        }

        private static void Apply(int targetFrameRate, int syncCount, int renderInterval)
        {
            if (QualitySettings.vSyncCount != syncCount) QualitySettings.vSyncCount = syncCount;
            if (Application.targetFrameRate != targetFrameRate) Application.targetFrameRate = targetFrameRate;
            if (OnDemandRendering.renderFrameInterval != renderInterval)
                OnDemandRendering.renderFrameInterval = renderInterval;
        }
    }
}
