using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0.1f)] private float range = 2.3f;
        [SerializeField] private LayerMask sightMask = Physics.DefaultRaycastLayers;
        [SerializeField] private Text prompt;
        [SerializeField] private Graphic crosshair;

        private FirstPersonController player;

        private AudioSource interactionAudio;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            interactionAudio = gameObject.AddComponent<AudioSource>();
            interactionAudio.playOnAwake = false;
        }

        private void LateUpdate()
        {
            Interactable target = null;
            if (player.HasGameplayFocus && viewCamera != null)
            {
                var view = viewCamera.transform;
                if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, range, sightMask, QueryTriggerInteraction.Ignore))
                {
                    var candidate = hit.collider.GetComponentInParent<Interactable>();
                    if (candidate != null && candidate.CanTarget(hit.collider))
                        target = candidate;
                }
            }

            string message = TargetPrompt(target);
            if (message.Length > 0 && player.InteractPressed)
            {
                if (target is not DoorInteractable)
                {
                    var clip = GameplayAudio.Interaction();
                    if (clip != null) interactionAudio.PlayOneShot(clip, 0.22f);
                }
                target.Interact();
                message = player.HasGameplayFocus ? TargetPrompt(target) : string.Empty;
            }

            if (prompt != null)
            {
                string text = message.Length > 0 ? target.PromptPrefix + message : string.Empty;
                if (prompt.text != text)
                    prompt.text = text;
            }

            if (crosshair != null)
            {
                crosshair.enabled = player.HasGameplayFocus;
                crosshair.color = message.Length > 0 ? new Color(0.54f, 0.91f, 1f) : new Color(1f, 1f, 1f, 0.8f);
            }
        }

        private static string TargetPrompt(Interactable target) =>
            target != null && target.isActiveAndEnabled ? target.Prompt ?? string.Empty : string.Empty;
    }
}
