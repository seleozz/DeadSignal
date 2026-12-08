using UnityEditor;
using UnityEngine;

namespace DeadSignal.Editor
{
    /// <summary>Быстрые проверки леса в Play Mode — не ждать сутки игрового времени.</summary>
    public static class ForestDebugMenu
    {
        [MenuItem("DeadSignal/Debug/Следующий день (Play Mode)")]
        private static void NextDay()
        {
            GameClock.AdvanceDays(1);
            Debug.Log($"[Debug] Наступил день {GameClock.Day}.");
        }

        [MenuItem("DeadSignal/Debug/Петля леса прямо сейчас (Play Mode)")]
        private static void ForceLoop()
        {
            var loop = Object.FindAnyObjectByType<ForestLoop>();
            if (loop == null)
            {
                Debug.LogWarning("[Debug] ForestLoop не найден — запусти сцену Forest.");
                return;
            }
            loop.ForceLoop();
        }

        [MenuItem("DeadSignal/Debug/Следующий день (Play Mode)", true)]
        [MenuItem("DeadSignal/Debug/Петля леса прямо сейчас (Play Mode)", true)]
        private static bool PlayModeOnly() => Application.isPlaying;
    }
}
