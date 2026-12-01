using UnityEngine;

namespace DeadSignal
{
    [DisallowMultipleComponent]
    public sealed class ToggleObjectInteractable : Interactable
    {
        [SerializeField] private GameObject target;
        [SerializeField] private GameObject[] additionalTargets;
        [SerializeField] private string turnOnPrompt;
        [SerializeField] private string turnOffPrompt;

        public override string Prompt => target == null ? string.Empty
            : target.activeSelf ? turnOffPrompt : turnOnPrompt;

        public override void Interact()
        {
            if (target != null)
            {
                bool powered = !target.activeSelf;
                target.SetActive(powered);
                SetAdditionalTargets(powered);
            }
        }

        private void OnEnable()
        {
            if (target != null)
                SetAdditionalTargets(target.activeSelf);
        }

        private void SetAdditionalTargets(bool active)
        {
            if (additionalTargets == null) return;
            foreach (GameObject linkedTarget in additionalTargets)
                if (linkedTarget != null && linkedTarget != target)
                    linkedTarget.SetActive(active);
        }
    }
}
