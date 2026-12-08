using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadSignal
{
    /// <summary>
    /// Переходы «меню ↔ игра»: новая игра, продолжить с последней локации, выход в меню и из игры.
    /// Чекпоинт — последняя загруженная игровая сцена (комната / дорога / лес), хранится в PlayerPrefs.
    /// </summary>
    [KeepOnNewGame]
    public static class GameFlow
    {
        public const string MenuScene = "MainMenu";
        public const string RoomScene = "StreamerRoom";
        public const string DriveScene = "Drive";
        public const string ForestScene = "Forest";
        private const string ScenesFolder = "Assets/DeadSignal/Scenes/";
        private const string CheckpointKey = "DeadSignal.Progress.Scene";

        /// <summary>Чистые кэши (шрифт, звуки шагов) — их сбрасывать при новой игре незачем.</summary>
        private static readonly HashSet<string> CacheOnly = new() { "UiKit", "Footsteps" };

        /// <summary>Идёт переход на другую сцену — меню и пауза не принимают ввод.</summary>
        public static bool IsLeaving { get; private set; }

        public static string Checkpoint => PlayerPrefs.GetString(CheckpointKey, string.Empty);

        /// <summary>Есть куда «продолжить»: игрок уже уехал из комнаты.</summary>
        public static bool HasContinue => (Checkpoint == DriveScene || Checkpoint == ForestScene) && CanLoad(Checkpoint);

        public static string CheckpointTitle => LocationTitle(Checkpoint);

        public static string LocationTitle(string scene) => scene switch
        {
            DriveScene => "Лесовозная дорога",
            ForestScene => "Заброшенный лес",
            RoomScene => "Комната стримера",
            _ => "Неизвестно",
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            IsLeaving = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            IsLeaving = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (scene.name == RoomScene || scene.name == DriveScene || scene.name == ForestScene)
            {
                PlayerPrefs.SetString(CheckpointKey, scene.name);
                PlayerPrefs.Save();
            }
        }

        public static void NewGame()
        {
            if (IsLeaving) return;
            IsLeaving = true;
            PlayerPrefs.DeleteKey(CheckpointKey);
            PlayerPrefs.Save();
            ResetSession();
            SceneFader.Load(RoomScene, ScenesFolder + RoomScene + ".unity", string.Empty, string.Empty, 1.4f);
        }

        public static void Continue()
        {
            if (IsLeaving) return;
            string scene = Checkpoint;
            if (!HasContinue)
            {
                NewGame();
                return;
            }
            IsLeaving = true;
            ResetSession();
            SceneFader.Load(scene, ScenesFolder + scene + ".unity", LocationTitle(scene).ToUpperInvariant(),
                "<color=#E0383A>●</color>  LIVE  ·  ПРОДОЛЖЕНИЕ ЭФИРА", 1.4f);
        }

        public static void ToMainMenu()
        {
            if (IsLeaving) return;
            IsLeaving = true;
            SceneFader.Load(MenuScene, ScenesFolder + MenuScene + ".unity", "ЭФИР ПРЕРВАН", string.Empty, 1.2f);
        }

        public static void Quit()
        {
            GameSettings.Save();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// Сбросить состояние прошлой партии (эфир, чат, сутки, задачи...) как при новом запуске игры:
        /// вызывает все статические сбросы [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] в коде игры.
        /// Так новые системы со статикой подхватываются автоматически.
        /// </summary>
        public static void ResetSession()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            foreach (Type type in typeof(GameFlow).Assembly.GetTypes())
            {
                if (type.Namespace == null || !type.Namespace.StartsWith("DeadSignal", StringComparison.Ordinal)) continue;
                if (type.IsDefined(typeof(KeepOnNewGameAttribute), false) || CacheOnly.Contains(type.Name)) continue;
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                    if (attribute == null || attribute.loadType != RuntimeInitializeLoadType.SubsystemRegistration) continue;
                    if (method.GetParameters().Length != 0 || method.ContainsGenericParameters) continue;
                    try
                    {
                        method.Invoke(null, null);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
        }

        private static bool CanLoad(string scene)
        {
            if (Application.CanStreamedLevelBeLoaded(scene)) return true;
#if UNITY_EDITOR
            return System.IO.File.Exists(ScenesFolder + scene + ".unity");
#else
            return false;
#endif
        }
    }
}
