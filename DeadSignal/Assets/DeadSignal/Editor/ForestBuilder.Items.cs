using UnityEditor;
using UnityEngine;

namespace DeadSignal.Editor
{
    // Предметы инвентаря: ассеты-описания и их модели в мире.
    public sealed partial class ForestBuilder
    {
        private const string ItemsPath = Root + "/Data/Items";

        private InventoryItem waterItem, foodItem, bandageItem, medkitItem, batteriesItem, noteItem;
        private Material paper, medkitWhite, medkitRed, bandageCloth, batteryBody, batteryCap, labelRust;

        private void CreateItems()
        {
            EnsureFolder(ItemsPath);
            waterItem = ItemAsset("Water", "Бутылка воды",
                "Поллитра. Вода пахнет пластиком, но выбирать не приходится.\n\n<color=#8A9094>+10 ХП, полностью восстанавливает выносливость.</color>",
                ItemCategory.Supplies, 3, heal: 10f, stamina: 1f, thought: "Стало легче дышать.");
            foodItem = ItemAsset("CannedFood", "Тушёнка",
                "Банка без этикетки. На крышке кто-то выцарапал: «ДЕНЬ 4».\n\n<color=#8A9094>+25 ХП.</color>",
                ItemCategory.Supplies, 3, heal: 25f, stamina: 0.3f, thought: "Холодная. Но это еда.");
            bandageItem = ItemAsset("Bandage", "Бинт",
                "Стерильный бинт в бумажной упаковке. Остановит кровь, если не думать, откуда она.\n\n<color=#8A9094>+35 ХП.</color>",
                ItemCategory.Medicine, 3, heal: 35f, thought: "Перевязал. Жить можно.");
            medkitItem = ItemAsset("Medkit", "Аптечка",
                "Армейская аптечка. Кто-то принёс её в этот дом — и так и не воспользовался.\n\n<color=#8A9094>Полностью восстанавливает здоровье.</color>",
                ItemCategory.Medicine, 1, heal: 100f, thought: "Почти как новенький.");
            batteriesItem = ItemAsset("Batteries", "Батарейки",
                "Две пальчиковые батарейки. Через самодельный переходник ими можно подзарядить телефон.\n" +
                "Если телефон сядет — стрим оборвётся.\n\n<color=#8A9094>+35% заряда телефона.</color>",
                ItemCategory.Tools, 6, thought: "Подключил батарейки. Живём.", phoneCharge: 0.35f);
            noteItem = ItemAsset("ForesterNote", "Записка лесничего",
                "«Если услышишь, как тебя зовут по нику, — не отвечай.\n" +
                "Если тропа снова вывела к дереву с красной лентой — не иди той же дорогой.\n" +
                "Спи только в доме. Дверь закрывай.»\n\n<color=#8A9094>Подпись размыта.</color>",
                ItemCategory.KeyItem, 1, preview: new Vector3(-55f, 0f, 0f));

            paper = MaterialAsset("ItemPaper", Hex("#D6CDB6"), smoothness: 0.05f);
            medkitWhite = MaterialAsset("ItemMedkitBody", Hex("#C9C6BC"), smoothness: 0.35f);
            medkitRed = MaterialAsset("ItemMedkitCross", Hex("#A3201B"), smoothness: 0.3f);
            bandageCloth = MaterialAsset("ItemBandage", Hex("#E4E0D4"), smoothness: 0.05f);
            batteryBody = MaterialAsset("ItemBatteryBody", Hex("#2B2B2E"), smoothness: 0.55f, metallic: 0.3f);
            batteryCap = MaterialAsset("ItemBatteryCap", Hex("#B88A2C"), smoothness: 0.6f, metallic: 0.8f);
            labelRust = MaterialAsset("ItemCanLabel", Hex("#6B3A22"), smoothness: 0.2f);
        }

        private static InventoryItem ItemAsset(string id, string displayName, string description, ItemCategory category, int maxStack,
            float heal = 0f, float stamina = 0f, string thought = "", Vector3? preview = null, float phoneCharge = 0f)
        {
            string assetPath = ItemsPath + "/" + id + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<InventoryItem>(assetPath);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<InventoryItem>();
                AssetDatabase.CreateAsset(item, assetPath);
            }
            var data = new SerializedObject(item);
            data.FindProperty("displayName").stringValue = displayName;
            data.FindProperty("description").stringValue = description;
            data.FindProperty("category").enumValueIndex = (int)category;
            data.FindProperty("maxStack").intValue = maxStack;
            data.FindProperty("healAmount").floatValue = heal;
            data.FindProperty("staminaRestore").floatValue = stamina;
            data.FindProperty("phoneCharge").floatValue = phoneCharge;
            data.FindProperty("consumeOnUse").boolValue = true;
            data.FindProperty("useThought").stringValue = thought;
            data.FindProperty("previewRotation").vector3Value = preview ?? new Vector3(-18f, 30f, 0f);
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            return item;
        }

        /// <summary>Предмет в мире: модель + коллайдер + PickupInteractable.</summary>
        private GameObject Pickup(Transform parent, Vector3 position, InventoryItem item, int count = 1, string thought = "", float yaw = float.NaN)
        {
            var root = new GameObject(item.name).transform;
            root.SetParent(parent, false);
            root.position = position;
            root.rotation = Quaternion.Euler(0f, float.IsNaN(yaw) ? Range(0f, 360f) : yaw, 0f);

            if (item == waterItem)
            {
                for (int i = 0; i < count; i++)
                {
                    var bottle = new GameObject("Bottle").transform;
                    bottle.SetParent(root, false);
                    bottle.localPosition = new Vector3(i * 0.13f, 0f, (i % 2) * 0.05f);
                    Primitive(PrimitiveType.Cylinder, bottle, "Body", new Vector3(0f, 0.12f, 0f), new Vector3(0.075f, 0.12f, 0.075f), plastic, false);
                    Primitive(PrimitiveType.Cylinder, bottle, "Label", new Vector3(0f, 0.12f, 0f), new Vector3(0.078f, 0.035f, 0.078f), medkitRed, false);
                    Primitive(PrimitiveType.Sphere, bottle, "Shoulder", new Vector3(0f, 0.245f, 0f), new Vector3(0.075f, 0.05f, 0.075f), plastic, false);
                    Primitive(PrimitiveType.Cylinder, bottle, "Cap", new Vector3(0f, 0.285f, 0f), new Vector3(0.032f, 0.015f, 0.032f), bushDark, false);
                }
                AddBoxCollider(root.gameObject, new Vector3(count * 0.06f, 0.15f, 0f), new Vector3(0.3f + count * 0.12f, 0.34f, 0.3f));
            }
            else if (item == foodItem)
            {
                for (int i = 0; i < count; i++)
                {
                    var can = new GameObject("Can").transform;
                    can.SetParent(root, false);
                    can.localPosition = new Vector3(i * 0.12f, 0f, 0f);
                    Primitive(PrimitiveType.Cylinder, can, "Body", new Vector3(0f, 0.055f, 0f), new Vector3(0.1f, 0.055f, 0.1f), metal, false);
                    Primitive(PrimitiveType.Cylinder, can, "Label", new Vector3(0f, 0.055f, 0f), new Vector3(0.102f, 0.035f, 0.102f), labelRust, false);
                }
                AddBoxCollider(root.gameObject, new Vector3(count * 0.05f, 0.08f, 0f), new Vector3(0.28f + count * 0.1f, 0.24f, 0.28f));
            }
            else if (item == bandageItem)
            {
                var roll = Primitive(PrimitiveType.Cylinder, root, "Roll", new Vector3(0f, 0.045f, 0f), new Vector3(0.09f, 0.045f, 0.09f), bandageCloth, false);
                roll.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Primitive(PrimitiveType.Cube, root, "Tail", new Vector3(0.02f, 0.003f, 0.08f), new Vector3(0.07f, 0.004f, 0.1f), bandageCloth, false);
                AddBoxCollider(root.gameObject, new Vector3(0f, 0.06f, 0f), new Vector3(0.26f, 0.16f, 0.26f));
            }
            else if (item == medkitItem)
            {
                Primitive(PrimitiveType.Cube, root, "Case", new Vector3(0f, 0.07f, 0f), new Vector3(0.36f, 0.14f, 0.24f), medkitWhite, false);
                Primitive(PrimitiveType.Cube, root, "CrossA", new Vector3(0f, 0.141f, 0f), new Vector3(0.12f, 0.004f, 0.035f), medkitRed, false);
                Primitive(PrimitiveType.Cube, root, "CrossB", new Vector3(0f, 0.141f, 0f), new Vector3(0.035f, 0.004f, 0.12f), medkitRed, false);
                Primitive(PrimitiveType.Cube, root, "Handle", new Vector3(0f, 0.07f, 0.125f), new Vector3(0.12f, 0.03f, 0.012f), batteryBody, false);
                Primitive(PrimitiveType.Cube, root, "Latch", new Vector3(0f, 0.12f, 0.121f), new Vector3(0.04f, 0.03f, 0.006f), batteryCap, false);
                AddBoxCollider(root.gameObject, new Vector3(0f, 0.08f, 0f), new Vector3(0.42f, 0.2f, 0.3f));
            }
            else if (item == batteriesItem)
            {
                for (int i = 0; i < 2; i++)
                {
                    var battery = Primitive(PrimitiveType.Cylinder, root, "Battery", new Vector3(0f, 0.008f, i * 0.017f - 0.008f),
                        new Vector3(0.015f, 0.025f, 0.015f), batteryBody, false);
                    battery.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var cap = Primitive(PrimitiveType.Cylinder, root, "Cap", new Vector3(0.027f, 0.008f, i * 0.017f - 0.008f),
                        new Vector3(0.0152f, 0.003f, 0.0152f), batteryCap, false);
                    cap.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
                AddBoxCollider(root.gameObject, new Vector3(0f, 0.04f, 0f), new Vector3(0.2f, 0.12f, 0.2f));
            }
            else
            {
                var sheet = Primitive(PrimitiveType.Cube, root, "Sheet", new Vector3(0f, 0.002f, 0f), new Vector3(0.15f, 0.002f, 0.21f), paper, false);
                sheet.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
                Primitive(PrimitiveType.Cube, root, "Fold", new Vector3(0.01f, 0.004f, -0.02f), new Vector3(0.14f, 0.001f, 0.002f), labelRust, false);
                AddBoxCollider(root.gameObject, new Vector3(0f, 0.03f, 0f), new Vector3(0.26f, 0.08f, 0.3f));
            }

            ConfigurePickup(root.gameObject, item, count, thought);
            return root.gameObject;
        }

        private static void ConfigurePickup(GameObject target, InventoryItem item, int count, string thought)
        {
            var pickup = new SerializedObject(target.AddComponent<PickupInteractable>());
            pickup.FindProperty("item").objectReferenceValue = item;
            pickup.FindProperty("count").intValue = Mathf.Max(1, count);
            pickup.FindProperty("pickupThought").stringValue = thought ?? string.Empty;
            pickup.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
