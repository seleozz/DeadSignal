using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal
{
    /// <summary>
    /// Фонарик: F — включить/выключить. Луч немного запаздывает за камерой (ощущение руки),
    /// изредка подмигивает. Если Light не назначен — создаётся сам.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class Flashlight : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Light beam;
        [SerializeField] private bool startOn;
        [SerializeField] private Key toggleKey = Key.F;

        [Header("Луч")]
        [SerializeField] private Color color = new Color(1f, 0.93f, 0.82f);
        [SerializeField, Min(0f)] private float intensity = 9f;
        [SerializeField, Min(1f)] private float range = 32f;
        [SerializeField, Range(10f, 120f)] private float outerAngle = 58f;
        [SerializeField, Range(1f, 120f)] private float innerAngle = 30f;
        [SerializeField] private Vector3 holdOffset = new Vector3(0.22f, -0.2f, 0.15f);
        [SerializeField, Min(1f)] private float followSharpness = 14f;

        [Header("Мерцание")]
        [Tooltip("Среднее количество подмигиваний в минуту (0 — без мерцания).")]
        [SerializeField, Min(0f)] private float flickersPerMinute = 1.2f;

        private FirstPersonController player;
        private AudioSource clickSource;
        private AudioClip clickClip;
        private Transform pivot;
        private float flickerTimer;
        private float flickerNext;

        public bool IsOn => beam != null && beam.enabled;

        public void SetOn(bool on)
        {
            if (beam == null || beam.enabled == on) return;
            beam.enabled = on;
            if (clickSource != null && clickClip != null)
                clickSource.PlayOneShot(clickClip, 0.6f);
        }

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (viewCamera == null)
            {
                Debug.LogError("Flashlight: не найдена камера игрока.", this);
                enabled = false;
                return;
            }

            if (beam == null)
            {
                pivot = new GameObject("Flashlight").transform;
                pivot.SetParent(transform, false);
                beam = pivot.gameObject.AddComponent<Light>();
            }
            else
            {
                pivot = beam.transform;
            }

            beam.type = LightType.Spot;
            beam.color = color;
            beam.intensity = intensity;
            beam.range = range;
            beam.spotAngle = outerAngle;
            beam.innerSpotAngle = Mathf.Min(innerAngle, outerAngle);
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = 0.85f;
            beam.enabled = startOn;
            SnapToCamera();

            clickSource = gameObject.AddComponent<AudioSource>();
            clickSource.playOnAwake = false;
            clickSource.spatialBlend = 0f;
            clickClip = CreateClick();
            ScheduleFlicker();
        }

        private void Update()
        {
            if (player.HasGameplayFocus && Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
                SetOn(!IsOn);

            UpdateFlicker(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (pivot == null) return;
            Transform view = viewCamera.transform;
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            pivot.position = view.TransformPoint(holdOffset);
            pivot.rotation = Quaternion.Slerp(pivot.rotation, view.rotation, t);
        }

        private void SnapToCamera()
        {
            Transform view = viewCamera.transform;
            pivot.SetPositionAndRotation(view.TransformPoint(holdOffset), view.rotation);
        }

        private void ScheduleFlicker()
        {
            flickerTimer = 0f;
            flickerNext = flickersPerMinute <= 0f ? float.PositiveInfinity : Random.Range(0.4f, 1.6f) * 60f / flickersPerMinute;
        }

        private void UpdateFlicker(float deltaTime)
        {
            if (beam == null) return;
            if (!beam.enabled)
            {
                beam.intensity = intensity;
                return;
            }

            flickerTimer += deltaTime;
            if (flickerTimer < flickerNext)
            {
                beam.intensity = intensity;
                return;
            }

            // Короткая серия «подмигиваний» ~0.5 с.
            float elapsed = flickerTimer - flickerNext;
            beam.intensity = intensity * (Mathf.PerlinNoise(elapsed * 22f, 3.7f) > 0.45f ? 1f : 0.08f);
            if (elapsed > 0.55f)
                ScheduleFlicker();
        }

        private static AudioClip CreateClick()
        {
            const int rate = 44100;
            int samples = rate / 25;
            var data = new float[samples];
            var random = new System.Random(7);
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float envelope = Mathf.Exp(-t * 18f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                data[i] = (noise * 0.6f + Mathf.Sin(i * 0.35f) * 0.4f) * envelope * 0.5f;
            }
            var clip = AudioClip.Create("FlashlightClick", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (clickClip != null) Destroy(clickClip);
        }
    }
}
