using UnityEngine;
using UnityEngine.Events;

namespace DeadSignal
{
    /// <summary>Предмет, который можно подобрать на E и положить в инвентарь.</summary>
    [DisallowMultipleComponent]
    public sealed class PickupInteractable : Interactable
    {
        [Tooltip("Ассет предмета. Если пусто — объект просто исчезает (старое поведение).")]
        [SerializeField] private InventoryItem item;
        [SerializeField, Min(1)] private int count = 1;
        [Tooltip("Имя в подсказке, если ассет не назначен.")]
        [SerializeField] private string itemName = "предмет";
        [SerializeField, TextArea] private string pickupThought;
        [SerializeField] private UnityEvent onPickedUp;

        public InventoryItem Item
        {
            get => item;
            set => item = value;
        }

        public int Count
        {
            get => count;
            set => count = Mathf.Max(1, value);
        }

        public string ItemName => item != null ? item.DisplayName : itemName;

        public override string Prompt => count > 1 ? $"Подобрать: {ItemName} ×{count}" : "Подобрать: " + ItemName;

        public override void Interact()
        {
            var player = InteractionUtility.FindPlayer();
            if (item == null)
            {
                Announce(player);
                gameObject.SetActive(false);
                return;
            }

            var inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory == null)
            {
                Debug.LogWarning("PickupInteractable: у игрока нет PlayerInventory.", this);
                return;
            }

            int taken = inventory.Add(item, count, gameObject);
            if (taken == 0)
            {
                player.ShowThought("Больше не унесу. Надо освободить место.");
                return;
            }
            Announce(player, taken);
        }

        private void Announce(FirstPersonController player, int taken = 1)
        {
            if (player == null) return;
            string text = !string.IsNullOrWhiteSpace(pickupThought)
                ? pickupThought
                : taken > 1 ? $"{ItemName} ×{taken}" : ItemName;
            player.ShowThought(text);
            onPickedUp?.Invoke();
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
