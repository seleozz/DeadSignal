using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Инвентарь игрока: ячейки с предметами, стаки, использование и выбрасывание.
    /// Подобранный объект не уничтожается — он прячется и служит образцом для 3D-превью и для выбрасывания.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PlayerInventory : MonoBehaviour
    {
        public sealed class Slot
        {
            public InventoryItem Item;
            public int Count;
            /// <summary>Спрятанный образец объекта из мира (для превью и выбрасывания).</summary>
            public GameObject Template;
        }

        [SerializeField, Range(4, 30)] private int capacity = 20;

        private readonly List<Slot> slots = new();
        private FirstPersonController player;
        private PlayerHealth health;
        private Transform storage;

        public int Capacity => capacity;
        public IReadOnlyList<Slot> Slots => slots;
        public event Action Changed;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
            storage = new GameObject("Inventory Storage").transform;
            storage.SetParent(transform, false);
            storage.gameObject.SetActive(false);
        }

        public int CountOf(InventoryItem item)
        {
            int total = 0;
            foreach (Slot slot in slots)
                if (slot.Item == item) total += slot.Count;
            return total;
        }

        public bool Has(InventoryItem item) => CountOf(item) > 0;

        /// <summary>Сколько штук поместится.</summary>
        public int SpaceFor(InventoryItem item)
        {
            int space = (capacity - slots.Count) * item.MaxStack;
            foreach (Slot slot in slots)
                if (slot.Item == item) space += item.MaxStack - slot.Count;
            return space;
        }

        /// <summary>Положить предмет. worldObject — объект в мире (будет спрятан как образец). Возвращает, сколько взято.</summary>
        public int Add(InventoryItem item, int count, GameObject worldObject = null)
        {
            if (item == null || count <= 0) return 0;
            int left = count;
            GameObject template = null;

            foreach (Slot slot in slots)
            {
                if (left == 0) break;
                if (slot.Item != item || slot.Count >= item.MaxStack) continue;
                int put = Mathf.Min(left, item.MaxStack - slot.Count);
                slot.Count += put;
                left -= put;
                template ??= slot.Template;
            }

            while (left > 0 && slots.Count < capacity)
            {
                template ??= StoreTemplate(worldObject);
                int put = Mathf.Min(left, item.MaxStack);
                slots.Add(new Slot { Item = item, Count = put, Template = template });
                left -= put;
            }

            int taken = count - left;
            if (taken > 0)
            {
                if (worldObject != null && worldObject.transform.parent != storage)
                {
                    if (left == 0) Destroy(worldObject);
                    else if (worldObject.TryGetComponent(out PickupInteractable pickup)) pickup.Count = left;
                }
                Changed?.Invoke();
            }
            return taken;
        }

        public bool Remove(InventoryItem item, int count = 1)
        {
            if (CountOf(item) < count) return false;
            for (int i = slots.Count - 1; i >= 0 && count > 0; i--)
            {
                if (slots[i].Item != item) continue;
                int take = Mathf.Min(count, slots[i].Count);
                slots[i].Count -= take;
                count -= take;
                if (slots[i].Count == 0) slots.RemoveAt(i);
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Использовать предмет из ячейки. Возвращает текст-реакцию героя (может быть пустым).</summary>
        public string Use(int index)
        {
            if (index < 0 || index >= slots.Count) return null;
            Slot slot = slots[index];
            InventoryItem item = slot.Item;
            if (!item.IsUsable)
                return item.Category == ItemCategory.KeyItem ? "Это лучше не выбрасывать." : "Пока не пригодится.";

            bool needsHealth = item.HealAmount > 0f && health != null && health.Current < health.Max;
            bool needsStamina = item.StaminaRestore > 0f && player.Stamina < 0.999f;
            if (!needsHealth && !needsStamina)
                return "Сейчас в этом нет нужды.";

            if (needsHealth) health.Heal(item.HealAmount);
            if (item.StaminaRestore > 0f) player.RestoreStamina(item.StaminaRestore);

            if (item.ConsumeOnUse)
            {
                slot.Count--;
                if (slot.Count <= 0) slots.RemoveAt(index);
            }
            Changed?.Invoke();
            return string.IsNullOrWhiteSpace(item.UseThought) ? null : item.UseThought;
        }

        /// <summary>Выбросить всю ячейку перед собой.</summary>
        public bool Drop(int index)
        {
            if (index < 0 || index >= slots.Count) return false;
            Slot slot = slots[index];
            if (slot.Item.Category == ItemCategory.KeyItem) return false;
            slots.RemoveAt(index);

            if (slot.Template != null)
            {
                Transform view = Camera.main != null ? Camera.main.transform : transform;
                Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
                Vector3 position = transform.position + forward * 0.9f + Vector3.up * 1.2f;
                if (Physics.Raycast(position, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    position = hit.point;
                GameObject dropped = Instantiate(slot.Template, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                dropped.name = slot.Template.name;
                if (dropped.TryGetComponent(out PickupInteractable pickup))
                {
                    pickup.Item = slot.Item;
                    pickup.Count = slot.Count;
                }
                dropped.SetActive(true);
            }
            Changed?.Invoke();
            return true;
        }

        private GameObject StoreTemplate(GameObject worldObject)
        {
            if (worldObject == null) return null;
            GameObject template = Instantiate(worldObject, storage, false);
            template.name = worldObject.name;
            template.transform.localPosition = Vector3.zero;
            template.transform.localRotation = Quaternion.identity;
            template.SetActive(false);
            return template;
        }
    }
}
