using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>Всё, что может получать урон (игрок, позже — монстры/объекты).</summary>
    public interface IDamageable
    {
        void TakeDamage(float amount, GameObject source = null);
    }

    /// <summary>
    /// Здоровье игрока. Урон: TakeDamage(); лечение: Heal().
    /// Реакция: красная виньетка и тряска при ударе, пульсация и сердцебиение при низком ХП,
    /// урон от падения, экран смерти с перезапуском сцены.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PlayerHealth : MonoBehaviour, IDamageable
    {
        public enum HealthStatus { Fine, Caution, Danger }

        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Tooltip("Неуязвимость после удара, сек (чтобы монстр не снимал всё за кадр).")]
        [SerializeField, Min(0f)] private float hitInvulnerability = 0.45f;

        [Header("Падение")]
        [SerializeField] private bool fallDamage = true;
        [SerializeField, Min(1f)] private float safeFallSpeed = 9.5f;
        [SerializeField, Min(0f)] private float damagePerExtraSpeed = 9f;

        [Header("Тряска камеры")]
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0f)] private float shakeStrength = 0.06f;

        private FirstPersonController player;
        private CharacterController controller;
        private float current;
        private float invulnerableUntil;
        private float lastFallSpeed;
        private bool wasGrounded = true;

        private Canvas overlay;
        private Image hitVignette, lowVignette;
        private CanvasGroup deathGroup;
        private TextMeshProUGUI deathHint;
        private float hitFlash, shake, pulse;
        private Vector3 cameraBase;
        private AudioSource heartbeat;
        private AudioClip heartbeatClip;
        private bool canRestart;

        public float Current => current;
        public float Max => maxHealth;
        public float Normalized => current / maxHealth;
        public bool IsDead => current <= 0f;
        public HealthStatus Status => Normalized > 0.6f ? HealthStatus.Fine : Normalized > 0.25f ? HealthStatus.Caution : HealthStatus.Danger;

        public event Action<float> Damaged;
        public event Action<float> Healed;
        public event Action Died;

        public static string StatusText(HealthStatus status) => status switch
        {
            HealthStatus.Fine => "В НОРМЕ",
            HealthStatus.Caution => "ОСТОРОЖНО",
            _ => "ОПАСНОСТЬ",
        };

        public static Color StatusColor(HealthStatus status) => status switch
        {
            HealthStatus.Fine => UiKit.Fine,
            HealthStatus.Caution => UiKit.Caution,
            _ => UiKit.Danger,
        };

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            controller = GetComponent<CharacterController>();
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (viewCamera != null) cameraBase = viewCamera.transform.localPosition;
            current = maxHealth;
            BuildOverlay();
            BuildHeartbeat();
        }

        public void TakeDamage(float amount, GameObject source = null)
        {
            if (IsDead || amount <= 0f || Time.time < invulnerableUntil) return;
            invulnerableUntil = Time.time + hitInvulnerability;
            current = Mathf.Max(0f, current - amount);
            hitFlash = Mathf.Clamp01(0.45f + amount / maxHealth * 2f);
            shake = Mathf.Clamp01(0.4f + amount / maxHealth * 3f);
            Damaged?.Invoke(amount);
            if (IsDead) Die();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            float before = current;
            current = Mathf.Min(maxHealth, current + amount);
            if (current > before) Healed?.Invoke(current - before);
        }

        public void Kill() => TakeDamage(current + 1f);

        /// <summary>Смерть с особой причиной (например, сел телефон и оборвался стрим).</summary>
        public void Kill(string title, string subtitle)
        {
            if (IsDead) return;
            if (deathTitle != null && !string.IsNullOrEmpty(title)) deathTitle.text = title;
            if (deathSubtitle != null && subtitle != null) deathSubtitle.text = subtitle;
            invulnerableUntil = 0f;
            TakeDamage(current + 1f);
        }

        private TextMeshProUGUI deathTitle, deathSubtitle;

        private void Update()
        {
            TrackFall();
            float dt = Time.unscaledDeltaTime;

            hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 1.6f);
            hitVignette.color = new Color(0.55f, 0.02f, 0.02f, hitFlash * 0.85f);

            float danger = IsDead ? 0f : Mathf.InverseLerp(0.35f, 0.05f, Normalized);
            pulse += dt * Mathf.Lerp(1.2f, 2.4f, danger) * Mathf.PI * 2f;
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(pulse * 0.5f)), 6f);
            lowVignette.color = new Color(0.35f, 0f, 0f, danger * (0.35f + 0.3f * beat));

            if (heartbeat != null)
            {
                heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, danger * 0.7f, dt);
                heartbeat.pitch = Mathf.Lerp(0.9f, 1.35f, danger);
                if (heartbeat.volume > 0.001f && !heartbeat.isPlaying) heartbeat.Play();
                else if (heartbeat.volume <= 0.001f && heartbeat.isPlaying) heartbeat.Stop();
            }

            if (viewCamera != null)
            {
                shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
                Vector3 offset = shake > 0f
                    ? new Vector3(Mathf.PerlinNoise(Time.unscaledTime * 30f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.unscaledTime * 30f) - 0.5f, 0f) * shake * shakeStrength * 2f
                    : Vector3.zero;
                viewCamera.transform.localPosition = cameraBase + offset;
            }

            if (canRestart && (Keyboard.current?.eKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
            {
                canRestart = false;
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                    ? SceneManager.GetActiveScene().name
                    : SceneManager.GetActiveScene().path);
            }
        }

        private void TrackFall()
        {
            if (controller == null || !fallDamage || IsDead) return;
            bool grounded = controller.isGrounded;
            if (!grounded) lastFallSpeed = Mathf.Max(lastFallSpeed, -controller.velocity.y);
            else if (!wasGrounded)
            {
                if (lastFallSpeed > safeFallSpeed)
                    TakeDamage((lastFallSpeed - safeFallSpeed) * damagePerExtraSpeed);
                lastFallSpeed = 0f;
            }
            if (grounded) lastFallSpeed = 0f;
            wasGrounded = grounded;
        }

        private void Die()
        {
            Died?.Invoke();
            player.SetGameplayInputBlocked(true);
            Cursor.visible = false;
            StartCoroutine(DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float start = viewCamera != null ? viewCamera.transform.localPosition.y : 0f;
            for (float t = 0f; t < 2.2f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                deathGroup.alpha = k;
                if (viewCamera != null)
                {
                    cameraBase = new Vector3(cameraBase.x, Mathf.Lerp(start, 0.35f, k), cameraBase.z);
                    viewCamera.transform.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -12f, k), 0f, Mathf.Lerp(0f, 70f, k));
                }
                yield return null;
            }
            deathGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.2f);
            deathHint.text = "<color=#C9A46A>[E]</color>  Попробовать снова";
            canRestart = true;
        }

        private void BuildOverlay()
        {
            overlay = UiKit.Canvas("Health Overlay", short.MaxValue - 40);
            overlay.transform.SetParent(transform, false);
            hitVignette = UiKit.Image(overlay.transform, "Hit", Color.clear, stretch: true);
            hitVignette.sprite = UiKit.RadialVignette;
            lowVignette = UiKit.Image(overlay.transform, "Low", Color.clear, stretch: true);
            lowVignette.sprite = UiKit.RadialVignette;

            var death = new GameObject("Death", typeof(RectTransform), typeof(CanvasGroup));
            death.transform.SetParent(overlay.transform, false);
            UiKit.Stretch((RectTransform)death.transform);
            deathGroup = death.GetComponent<CanvasGroup>();
            deathGroup.alpha = 0f;
            UiKit.Image(death.transform, "Black", new Color(0.03f, 0f, 0f, 0.92f), stretch: true);
            var title = UiKit.Text(death.transform, "Title", "ВЫ ПОГИБЛИ", 84f, UiKit.Danger, TextAlignmentOptions.Center);
            title.characterSpacing = 22f;
            deathTitle = title;
            title.rectTransform.sizeDelta = new Vector2(1600f, 120f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            var subtitle = UiKit.Text(death.transform, "Subtitle", "Трансляция продолжается без вас.", 28f, UiKit.Muted, TextAlignmentOptions.Center);
            subtitle.fontStyle = FontStyles.Italic;
            deathSubtitle = subtitle;
            subtitle.rectTransform.sizeDelta = new Vector2(1600f, 50f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            deathHint = UiKit.Text(death.transform, "Hint", "", 24f, UiKit.Ivory, TextAlignmentOptions.Center);
            deathHint.rectTransform.sizeDelta = new Vector2(1600f, 50f);
            deathHint.rectTransform.anchoredPosition = new Vector2(0f, -140f);
        }

        private void BuildHeartbeat()
        {
            const int rate = 44100;
            int samples = rate; // 1 с — один «тук-тук»
            var data = new float[samples];
            void Thump(float at, float gain)
            {
                int start = (int)(at * rate);
                for (int i = 0; i < rate / 6 && start + i < samples; i++)
                {
                    float t = i / (float)rate;
                    data[start + i] += Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 28f) * gain;
                }
            }
            Thump(0.02f, 0.9f);
            Thump(0.3f, 0.6f);
            heartbeatClip = AudioClip.Create("Heartbeat", samples, 1, rate, false);
            heartbeatClip.SetData(data, 0);
            heartbeat = gameObject.AddComponent<AudioSource>();
            heartbeat.clip = heartbeatClip;
            heartbeat.loop = true;
            heartbeat.volume = 0f;
            heartbeat.spatialBlend = 0f;
            heartbeat.playOnAwake = false;
        }

        private void OnDestroy()
        {
            if (heartbeatClip != null) Destroy(heartbeatClip);
        }
    }
}
