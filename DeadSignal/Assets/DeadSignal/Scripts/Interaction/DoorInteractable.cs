using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Дверь на петлях: E — открыть/закрыть. Компонент вешается на объект-петлю (pivot),
    /// дверное полотно — его дочерний объект с коллайдером.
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
        private AudioClip opening, fullClose, quickClose;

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
            opening = GameplayAudio.LoadClip("DoorOpen");
            fullClose = GameplayAudio.LoadClip("DoorClose/Full");
            quickClose = GameplayAudio.LoadClip("DoorClose/Quick");
        }

        public override void Interact()
        {
            isOpen = !isOpen;
            source.Stop();
            // При развороте почти закрытой двери нужен короткий звук щелчка.
            bool playFullClose = !isOpen && progress >= 0.65f;
            source.clip = isOpen ? opening : playFullClose ? fullClose : quickClose;
            source.pitch = playFullClose ? 1.35f / (openSeconds * progress) : 1f;
            source.volume = isOpen ? 0.65f : 0.35f;
            if (source.clip != null) source.Play();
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
    }
}
