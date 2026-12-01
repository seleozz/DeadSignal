using UnityEngine;

namespace DeadSignal
{
    [DisallowMultipleComponent]
    public sealed class ToggleObjectInteractable : Interactable
    {
        [SerializeField] private GameObject target;
        [SerializeField] private string turnOnPrompt;
        [SerializeField] private string turnOffPrompt;

        public override string Prompt => target == null ? string.Empty
            : target.activeSelf ? turnOffPrompt : turnOnPrompt;

        public override void Interact()
        {
            if (target != null)
                target.SetActive(!target.activeSelf);
        }
    }
}
