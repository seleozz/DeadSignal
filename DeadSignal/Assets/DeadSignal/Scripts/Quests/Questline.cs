using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeadSignal
{
    /// <summary>
    /// Сценарий задач сцены: список шагов с условиями. Шаг появляется, когда выполнены
    /// все предыдущие (After), и закрывается, как только его условие стало истинным.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public abstract class Questline : MonoBehaviour
    {
        protected sealed class Step
        {
            public string Id, Title;
            public string[] After = Array.Empty<string>();
            public Func<bool> Done;
            public Func<string> Progress;
            public Action OnReveal, OnComplete;
            public bool Revealed;
            public float ReadyAt = -1f;
        }

        [SerializeField, Min(0f)] private float revealDelay = 1.4f;

        private readonly List<Step> steps = new();
        private bool started;
        protected FirstPersonController Player { get; private set; }

        protected abstract void Define();

        protected void ClearSteps()
        {
            steps.Clear();
            QuestLog.Clear();
        }

        protected Step Add(string id, string title, Func<bool> done, params string[] after)
        {
            var step = new Step { Id = id, Title = title, Done = done, After = after ?? Array.Empty<string>() };
            steps.Add(step);
            return step;
        }

        protected virtual void Awake() => Player = GetComponent<FirstPersonController>();

        protected virtual void Start()
        {
            QuestLog.Clear();
            Define();
        }

        protected virtual void Update()
        {
            // Пока герой просыпается (экран пробуждения в комнате) — задачи не выдаём.
            if (!started)
            {
                if (Player != null && Player.IsInputBlocked && !Player.IsUsingComputer) return;
                started = true;
            }
            foreach (Step step in steps)
            {
                if (!step.Revealed)
                {
                    if (!PrerequisitesDone(step)) continue;
                    if (step.ReadyAt < 0f) step.ReadyAt = Time.unscaledTime + (step.After.Length == 0 ? 0.5f : revealDelay);
                    if (Time.unscaledTime < step.ReadyAt) continue;
                    step.Revealed = true;
                    QuestLog.Add(step.Id, step.Title);
                    step.OnReveal?.Invoke();
                }

                if (QuestLog.IsDone(step.Id)) continue;
                if (step.Progress != null) QuestLog.SetProgress(step.Id, step.Progress());
                if (step.Done != null && step.Done())
                {
                    QuestLog.Complete(step.Id);
                    step.OnComplete?.Invoke();
                }
            }
        }

        private static bool PrerequisitesDone(Step step)
        {
            foreach (string id in step.After)
                if (!QuestLog.IsDone(id)) return false;
            return true;
        }

        protected void Think(string text, float duration = 3.2f)
        {
            if (Player != null) Player.ShowThought(text, duration);
        }
    }

    /// <summary>
    /// Сам вешает на игрока нужный сценарий задач и HUD при загрузке сцены —
    /// пересобирать сцены не нужно.
    /// </summary>
    internal static class QuestBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null) return;

            if (UnityEngine.Object.FindAnyObjectByType<Streaming.NorthwellComputer>() != null)
            {
                EnsureRoomQuests(player);
                return;
            }

            if (player.GetComponent<Questline>() != null) return;
            if (UnityEngine.Object.FindAnyObjectByType<ForestAtmosphere>() != null)
            {
                player.gameObject.AddComponent<ForestQuestline>();
                // Эфир с телефона: онлайн/чат сверху, телефон на Q, карта на M.
                if (player.GetComponent<PhoneScreen>() == null) player.gameObject.AddComponent<PhoneScreen>();
                if (player.GetComponent<StreamOverlay>() == null) player.gameObject.AddComponent<StreamOverlay>();
                if (player.GetComponent<ForestMap>() == null) player.gameObject.AddComponent<ForestMap>();
                if (player.GetComponent<ForestWildlife>() == null) player.gameObject.AddComponent<ForestWildlife>();
                if (player.GetComponent<ForestPerformance>() == null) player.gameObject.AddComponent<ForestPerformance>();
            }
            else
                return;

            if (player.GetComponent<QuestHud>() == null) player.gameObject.AddComponent<QuestHud>();
        }

        internal static QuestHud EnsureRoomQuests(FirstPersonController player)
        {
            if (player.GetComponent<Questline>() == null) player.gameObject.AddComponent<RoomQuestline>();
            return player.TryGetComponent(out QuestHud hud) ? hud : player.gameObject.AddComponent<QuestHud>();
        }
    }
}
