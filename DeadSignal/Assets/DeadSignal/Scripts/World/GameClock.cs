using System;

namespace DeadSignal
{
    /// <summary>
    /// Игровые сутки. Живёт между сценами. Сон в домике прибавляет день.
    /// Другие системы (чат, аномалии, события) могут подписаться на DayChanged.
    /// </summary>
    public static class GameClock
    {
        public static int Day { get; private set; } = 1;
        /// <summary>Время суток в часах (0..24). Лес — всегда ночь, по умолчанию почти полночь.</summary>
        public static float Hours { get; private set; } = 23.78f;

        public static event Action<int> DayChanged;

        public static string TimeText
        {
            get
            {
                // Компенсируем округление float на границе целой минуты (например, 06:10).
                int minutes = UnityEngine.Mathf.FloorToInt(Hours * 60f + 0.0001f) % (24 * 60);
                return $"{minutes / 60:00}:{minutes % 60:00}";
            }
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Day = 1;
            Hours = 23.78f;
            DayChanged = null;
        }

        public static void AdvanceDays(int days = 1)
        {
            if (days <= 0) return;
            Day += days;
            DayChanged?.Invoke(Day);
        }

        public static void SetHours(float hours) => Hours = UnityEngine.Mathf.Repeat(hours, 24f);
    }
}
