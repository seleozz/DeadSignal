using UnityEngine;
using UnityEngine.Events;

namespace DeadSignal
{
    /// <summary>Предмет, который можно подобрать на E (вода, еда, батарейки...).</summary>
    [DisallowMultipleComponent]
    public sealed class PickupInteractable : Interactable
    {
        [SerializeField] private string itemName = "предмет";
        [SerializeField, TextArea] private string pickupThought;
        [Tooltip("Сюда позже можно подключить инвентарь / шкалы голода и воды.")]
        [SerializeField] private UnityEvent onPickedUp;

        public string ItemName => itemName;
        public override string Prompt => "Подобрать: " + itemName;

        public override void Interact()
        {
            if (!string.IsNullOrWhiteSpace(pickupThought))
                InteractionUtility.FindPlayer()?.ShowThought(pickupThought);
            onPickedUp?.Invoke();
            gameObject.SetActive(false);
        }
    }

    internal static class InteractionUtility
    {
        public static FirstPersonController FindPlayer()
        {
            var camera = Camera.main;
            return camera != null ? camera.GetComponentInParent<FirstPersonController>() : null;
        }
    }
}
