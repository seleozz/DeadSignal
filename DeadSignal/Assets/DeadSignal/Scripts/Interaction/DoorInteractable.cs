using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Дверь на петлях: E — открыть/закрыть. Компонент вешается на объект-петлю (pivot),
    /// дверное полотно — его дочерний объект с коллайдером. Скрипит.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DoorInteractable : Interactable
    {
        [SerializeField] private float openAngle = -105f;
        [SerializeField, Min(0.1f)] private float openSeconds = 1.1f;
        [SerializeField] private bool startOpen;
        [SerializeField] private string openPrompt = "Открыть дверь";
        [SerializeField] private string closePrompt = "Закрыть дверь";

        private bool isOpen;
        private float progress;
        private Quaternion closedRotation;
        private AudioSource source;
        private AudioClip creak;

        public bool IsOpen => isOpen;
        public override string Prompt => isOpen ? closePrompt : openPrompt;

        private void Awake()
        {
            closedRotation = transform.localRotation;
            isOpen = startOpen;
            progress = isOpen ? 1f : 0f;
            Apply();
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 18f;
            source.playOnAwake = false;
            creak = CreateCreak();
        }

        public override void Interact()
        {
            isOpen = !isOpen;
            source.pitch = isOpen ? 1f : 0.85f;
            source.PlayOneShot(creak, 0.55f);
        }

        private void Update()
        {
            float target = isOpen ? 1f : 0f;
            if (Mathf.Approximately(progress, target)) return;
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / openSeconds);
            Apply();
        }

        private void Apply()
        {
            float eased = progress * progress * (3f - 2f * progress);
            transform.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * eased, 0f);
        }

        /// <summary>Скрип: пила с плавающей частотой + шум.</summary>
        private static AudioClip CreateCreak()
        {
            const int rate = 44100;
            int samples = (int)(rate * 0.9f);
            var data = new float[samples];
            var random = new System.Random(3);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float frequency = 180f + 140f * Mathf.Sin(t * 9f) + 60f * Mathf.PerlinNoise(t * 40f, 0f);
                phase += frequency / rate;
                float saw = (phase - Mathf.Floor(phase)) * 2f - 1f;
                float grain = Mathf.PerlinNoise(t * 300f, 1f) > 0.55f ? 1f : 0.3f;
                float envelope = Mathf.Sin(t * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(t * 23f));
                data[i] = (saw * 0.5f * grain + ((float)random.NextDouble() - 0.5f) * 0.1f) * envelope * 0.35f;
            }
            var clip = AudioClip.Create("DoorCreak", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (creak != null) Destroy(creak);
        }
    }
}
