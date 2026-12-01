using UnityEngine;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class ComputerStation : Interactable
    {
        [SerializeField] private FirstPersonController player;
        [SerializeField] private StreamingComputer computer;

        public override string Prompt => computer != null ? "Use Computer" : string.Empty;
        public override string PromptPrefix => "E - ";

        public override void Interact()
        {
            if (computer != null && player != null)
                computer.Open(player);
        }
    }
}
