using UnityEngine;

namespace DeadSignal
{
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Prompt { get; }
        public virtual string PromptPrefix => "[E]  ";
        internal virtual bool CanTarget(Collider hit) => true;
        public abstract void Interact();
    }
}
