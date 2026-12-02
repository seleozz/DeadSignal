using UnityEngine;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class ComputerStation : Interactable
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private StreamingComputer computer;
        [SerializeField] private NorthwellComputer northwell;

        private ToggleObjectInteractable powerSwitch;

        private bool CanUse
        {
            get
            {
                if (powerSwitch == null)
                    powerSwitch = GetComponentInParent<ToggleObjectInteractable>();

                return (northwell != null || computer != null) && player != null &&
                    powerSwitch != null && powerSwitch.IsPowered;
            }
        }

        public override string Prompt => CanUse ? "Воспользоваться компьютером" : string.Empty;
        public override string PromptPrefix => "[E] ";

        public override void Interact()
        {
            if (!CanUse) return;
            if (northwell != null) northwell.Enter(player);
            else computer.Open(player);
        }
    }
}
