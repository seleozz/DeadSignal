using System.Collections;
using TMPro;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Кровать: «Лечь спать» на E. Затемнение, герой проваливается в сон,
    /// проходят сутки (GameClock.Day + 1), восстанавливается выносливость и немного здоровья.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SleepInteractable : Interactable
    {
        [SerializeField] private string prompt = "Лечь спать";
        [SerializeField, Min(1)] private int daysToSkip = 1;
        [SerializeField, Min(0f)] private float healOnWake = 30f;
        [Tooltip("Минимум реальных секунд между снами — чтобы нельзя было «прокликать» дни.")]
        [SerializeField, Min(0f)] private float cooldown = 20f;
        [SerializeField] private string[] wakeThoughts =
        {
            "Шесть десять. За окном всё ещё темно.",
            "До машины по той же тропе. Главное — не свернуть.",
        };

        private bool sleeping;
        private float readyAt;

        public override string Prompt => sleeping ? string.Empty
            : Time.time < readyAt ? "Сон не идёт..."
            : prompt;

        public override void Interact()
        {
            if (sleeping || Time.time < readyAt) return;
            var player = InteractionUtility.FindPlayer();
            if (player == null) return;
            var health = player.GetComponent<PlayerHealth>();
            if (health != null && health.IsDead) return;
            StartCoroutine(Sleep(player, health));
        }

        private IEnumerator Sleep(FirstPersonController player, PlayerHealth health)
        {
            sleeping = true;
            player.SetGameplayInputBlocked(true);
            Cursor.visible = false;

            Canvas canvas = UiKit.Canvas("Sleep Overlay", short.MaxValue - 5);
            var group = canvas.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            UiKit.Image(canvas.transform, "Black", Color.black, stretch: true);
            TextMeshProUGUI clock = UiKit.Text(canvas.transform, "Clock", GameClock.TimeText, 30f, UiKit.Muted, TextAlignmentOptions.Center);
            clock.characterSpacing = 10f;
            clock.rectTransform.sizeDelta = new Vector2(800f, 60f);
            clock.rectTransform.anchoredPosition = new Vector2(0f, -60f);
            TextMeshProUGUI title = UiKit.Text(canvas.transform, "Day", "", 72f, UiKit.Ivory, TextAlignmentOptions.Center);
            title.characterSpacing = 20f;
            title.rectTransform.sizeDelta = new Vector2(1200f, 110f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            title.alpha = 0f;

            // Засыпаем: веки тяжелеют (два «моргания»), потом темнота.
            yield return Fade(group, 0f, 0.7f, 0.9f);
            yield return Fade(group, 0.7f, 0.35f, 0.5f);
            yield return Fade(group, 0.35f, 1f, 1.1f);

            // За ночь часы проходят через полночь и доходят до утра следующего дня.
            float startHours = GameClock.Hours;
            const float wakeHour = 6f + 10f / 60f;
            float sleptHours = 24f * daysToSkip + wakeHour - startHours;
            const float spinSeconds = 2.4f;
            for (float t = 0f; t < spinSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / spinSeconds);
                GameClock.SetHours(startHours + sleptHours * k);
                clock.text = GameClock.TimeText;
                yield return null;
            }
            GameClock.SetHours(wakeHour);
            GameClock.AdvanceDays(daysToSkip);
            clock.text = GameClock.TimeText;

            title.text = $"ДЕНЬ {GameClock.Day}";
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
            {
                title.alpha = t;
                yield return null;
            }
            title.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.8f);

            health?.Heal(healOnWake);
            player.RestoreStamina(1f);

            yield return Fade(group, 1f, 0f, 2f);
            Destroy(canvas.gameObject);
            player.SetGameplayInputBlocked(false);
            if (wakeThoughts != null && wakeThoughts.Length > 0)
                player.ShowThoughtSequence(wakeThoughts, 3f);

            readyAt = Time.time + cooldown;
            sleeping = false;
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            group.alpha = to;
        }
    }
}
