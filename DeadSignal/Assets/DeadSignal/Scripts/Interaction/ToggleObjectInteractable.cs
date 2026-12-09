using UnityEngine;

namespace DeadSignal
{
    [DisallowMultipleComponent]
    public sealed class ToggleObjectInteractable : Interactable
    {
        [SerializeField] private GameObject target;
        [SerializeField] private Collider interactionCollider;
        [SerializeField] private GameObject[] additionalTargets;
        [SerializeField] private Renderer powerIndicator;
        [SerializeField] private Material poweredMaterial, unpoweredMaterial;
        [SerializeField] private string turnOnPrompt;
        [SerializeField] private string turnOffPrompt;

        public bool IsPowered => target != null && target.activeSelf;
        internal event System.Action<bool> PowerChanged;

        public override string Prompt => target == null ? string.Empty
            : IsPowered ? turnOffPrompt : turnOnPrompt;

        internal override bool CanTarget(Collider hit) => interactionCollider == null || hit == interactionCollider;

        public override void Interact()
        {
            if (target != null)
            {
                bool powered = !IsPowered;
                target.SetActive(powered);
                ApplyLinkedPower(powered);
                PowerChanged?.Invoke(powered);
            }
        }

        private void OnEnable()
        {
            if (target != null)
                ApplyLinkedPower(IsPowered);
        }

        private void ApplyLinkedPower(bool active)
        {
            if (additionalTargets != null)
                foreach (GameObject linkedTarget in additionalTargets)
                    if (linkedTarget != null && linkedTarget != target)
                        linkedTarget.SetActive(active);

            if (powerIndicator != null && poweredMaterial != null && unpoweredMaterial != null)
                powerIndicator.sharedMaterial = active ? poweredMaterial : unpoweredMaterial;
        }
    }
}
