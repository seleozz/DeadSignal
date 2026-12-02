using UnityEngine;
using UnityEngine.Events;

namespace DeadSignal.Streaming
{
    public sealed class NorthwellStoryEvent : MonoBehaviour
    {
        [SerializeField] private UnityEvent effects = new();
        public void Trigger() => effects.Invoke();
    }
}
