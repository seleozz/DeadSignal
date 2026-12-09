using UnityEngine;

namespace DeadSignal
{
    /// <summary>Объект, который можно осмотреть на E: герой проговаривает мысли.</summary>
    [DisallowMultipleComponent]
    public sealed class InspectInteractable : Interactable
    {
        [SerializeField] private string prompt = "Осмотреть";
        [SerializeField, TextArea] private string[] thoughts = { "..." };
        [Tooltip("После первого осмотра показывать другие мысли (пусто = те же).")]
        [SerializeField, TextArea] private string[] repeatThoughts;

        private bool inspected;

        public override string Prompt => prompt;

        /// <summary>Сменить мысли на лету: лес меняется (на камне проступает надпись и т.п.).</summary>
        public void SetThoughts(string[] newThoughts, string[] newRepeatThoughts = null)
        {
            thoughts = newThoughts;
            repeatThoughts = newRepeatThoughts;
            inspected = false;
        }

        public override void Interact()
        {
            var lines = inspected && repeatThoughts != null && repeatThoughts.Length > 0 ? repeatThoughts : thoughts;
            inspected = true;
            if (lines == null || lines.Length == 0) return;
            var player = InteractionUtility.FindPlayer();
            if (player == null) return;
            if (lines.Length == 1)
                player.ShowThought(lines[0]);
            else
                player.ShowThoughtSequence(lines);
        }
    }
}
