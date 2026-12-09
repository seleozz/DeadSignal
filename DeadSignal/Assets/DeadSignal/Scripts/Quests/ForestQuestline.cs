using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Задачи в лесу (первый день): фонарик → вода и еда → укрытие → ночёвка → найти выход.
    /// </summary>
    public sealed class ForestQuestline : Questline
    {
        [SerializeField, Min(1f)] private float cabinRadius = 4.5f;

        private Flashlight flashlight;
        private PlayerInventory inventory;
        private Transform cabin;
        private bool morning;

        protected override void Define()
        {
            flashlight = GetComponent<Flashlight>();
            inventory = GetComponent<PlayerInventory>();
            GameObject cabinObject = GameObject.Find("Forester Cabin");
            cabin = cabinObject != null ? cabinObject.transform : null;

            Add("light", "Включить фонарик [F]", () => flashlight == null || flashlight.IsOn);

            var water = Add("water", "Найти воду", () => Has("Water"), "light");
            water.OnReveal = () => Think("Так. Вода, еда — и сразу станет веселее. Чат, ищем вместе.");
            water.OnComplete = () => Think("Вода есть. Живём.");

            var food = Add("food", "Найти что-нибудь поесть", () => Has("CannedFood"), "light");
            food.OnComplete = () => Think("Тушёнка. Мира бы одобрила. Наверное.");

            var shelter = Add("shelter", "Найти, где переждать ночь", NearCabin, "water", "food");
            shelter.OnReveal = () => Think("Темнеет всё сильнее. Ночевать под ёлкой я не подписывался.");
            shelter.OnComplete = () => Think("Домик лесничего... Свет горит. Кто-то же его зажёг?");

            Add("sleep", "Переночевать в домике лесничего", () => GameClock.Day > 1, "shelter");
        }

        protected override void Update()
        {
            if (!morning && GameClock.Day > 1 && !Player.IsInputBlocked)
            {
                morning = true;
                ClearSteps();
                var loop = GetComponent<ForestLoop>();
                Add("exit", "Попытаться выйти к машине по тропе", () => loop != null && loop.RecognizedReturn);
            }
            base.Update();
        }

        // Запоминаем всё, что когда-либо подбирали: если воду выпили до появления задачи — она всё равно засчитана.
        private readonly System.Collections.Generic.HashSet<string> seenItems = new();

        private void OnEnable()
        {
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (inventory != null) inventory.Changed += RememberItems;
        }

        private void OnDisable()
        {
            if (inventory != null) inventory.Changed -= RememberItems;
        }

        private void RememberItems()
        {
            foreach (var slot in inventory.Slots)
                if (slot.Item != null) seenItems.Add(slot.Item.name);
        }

        private bool Has(string itemId)
        {
            if (inventory == null) return false;
            RememberItems();
            return seenItems.Contains(itemId);
        }

        private bool NearCabin()
        {
            if (cabin == null) return true;
            Vector3 offset = transform.position - cabin.position;
            offset.y = 0f;
            return offset.magnitude < cabinRadius;
        }
    }
}
