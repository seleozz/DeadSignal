using UnityEngine;

namespace DeadSignal
{
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual string PromptPrefix => "[E]  ";
        public abstract void Interact();
    }
}
