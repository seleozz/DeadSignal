using UnityEngine;

namespace DeadSignal
{
    public enum ItemCategory
    {
        Supplies,
        Medicine,
        Tools,
        KeyItem,
    }

    /// <summary>
    /// Описание предмета (ассет). Создать: ПКМ в Project → Create → DeadSignal → Inventory Item.
    /// </summary>
    [CreateAssetMenu(menuName = "DeadSignal/Inventory Item", fileName = "NewItem")]
    public sealed class InventoryItem : ScriptableObject
    {
        [SerializeField] private string displayName = "Предмет";
        [SerializeField, TextArea(3, 8)] private string description;
        [SerializeField] private ItemCategory category = ItemCategory.Supplies;
        [SerializeField, Min(1)] private int maxStack = 1;

        [Header("Использование")]
        [Tooltip("Сколько ХП восстанавливает (0 — не лечит).")]
        [SerializeField, Min(0f)] private float healAmount;
        [Tooltip("Сколько выносливости восстанавливает, 0..1.")]
        [SerializeField, Range(0f, 1f)] private float staminaRestore;
        [Tooltip("Сколько заряда телефона даёт, 0..1 (батарейки).")]
        [SerializeField, Range(0f, 1f)] private float phoneCharge;
        [SerializeField] private bool consumeOnUse = true;
        [SerializeField] private string useThought;

        [Header("Превью")]
        [Tooltip("Поворот модели в окне осмотра.")]
        [SerializeField] private Vector3 previewRotation = new Vector3(-18f, 30f, 0f);

        public string DisplayName => displayName;
        public string Description => description;
        public ItemCategory Category => category;
        public int MaxStack => maxStack;
        public float HealAmount => healAmount;
        public float StaminaRestore => staminaRestore;
        public bool ConsumeOnUse => consumeOnUse;
        public string UseThought => useThought;
        public Vector3 PreviewRotation => previewRotation;
        /// <summary>Заряд телефона. У старого ассета «Batteries» поле пустое — тогда 35%.</summary>
        public float PhoneCharge => phoneCharge > 0f ? phoneCharge : name == "Batteries" ? 0.35f : 0f;
        public bool IsUsable => healAmount > 0f || staminaRestore > 0f || PhoneCharge > 0f;

        public string CategoryName => category switch
        {
            ItemCategory.Supplies => "Припасы",
            ItemCategory.Medicine => "Медицина",
            ItemCategory.Tools => "Снаряжение",
            ItemCategory.KeyItem => "Важный предмет",
            _ => "",
        };
    }
}
