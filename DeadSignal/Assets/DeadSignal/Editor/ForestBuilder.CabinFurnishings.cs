using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DeadSignal.Editor
{
    public sealed partial class ForestBuilder
    {
        private const string FurnishingsPath = CabinArt + "CabinFurnishings.fbx";

        private static Dictionary<string, MeshFilter> LoadCabinFurnishings()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FurnishingsPath);
            if (!importer.isReadable || importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.isReadable = true; // Furniture is combined by material when the prefab is built.
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            return Load<GameObject>(FurnishingsPath)
                .GetComponentsInChildren<MeshFilter>().ToDictionary(model => model.name);
        }

        private void BuildInterior(Transform bedroom, Transform living, Dictionary<string, MeshFilter> models, Material atlas)
        {
            float floor = FloorLift;

            MeshRenderer Model(Transform parent, string name, Vector3 position = default, Material material = null)
            {
                var part = ImportedPart(parent, models[name], material != null ? material : atlas, Vector3.zero);
                part.transform.localPosition += position;
                return part;
            }

            Transform Furniture(Transform parent, string name, Vector3 position, float yaw = 0f)
            {
                var group = Group(name, parent);
                group.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                return group;
            }

            void Supply(Transform parent, string name, InventoryItem item, Vector3 position, float yaw,
                Vector3 center, Vector3 size, int count = 1, string thought = "")
            {
                var pickup = Furniture(parent, item.name, position, yaw);
                Model(pickup, name);
                AddBoxCollider(pickup.gameObject, center, size);
                ConfigurePickup(pickup.gameObject, item, count, thought);
            }

            Model(living, "WovenRunner", new Vector3(-1.3f, floor, -2.05f));

            var bed = Furniture(bedroom, "Bed", new Vector3(-3.48f, floor, 2.92f), 180f);
            Model(bed, "ForesterBed");
            var mattress = Group("Mattress", bed);
            mattress.localPosition = Vector3.up * 0.44f;
            AddBoxCollider(mattress.gameObject, Vector3.up * 0.12f, new Vector3(0.96f, 0.5f, 1.94f));
            mattress.gameObject.AddComponent<SleepInteractable>();

            var stand = Furniture(bedroom, "Nightstand", new Vector3(-2.51f, floor, 3.78f));
            Model(stand, "Nightstand");
            AddBoxCollider(stand.gameObject, new Vector3(0f, 0.28f, 0f), new Vector3(0.45f, 0.56f, 0.40f));
            Vector3 lampPosition = new Vector3(-0.09f, 0.56f, 0f);
            Model(stand, "OilLamp", lampPosition);
            MeshRenderer flame = Model(stand, "OilLampGlow", lampPosition, candleWax);
            WarmLight(stand, "Lamp Light", lampPosition + new Vector3(0f, 0.22f, -0.07f), Hex("#F7BD83"),
                2.45f, 5.4f, LightShadows.None, 4f, 0.09f, flame);
            Supply(stand, "DentedBatteries", batteriesItem, new Vector3(0.11f, 0.56f, 0.012f), 20f,
                new Vector3(0f, 0.034f, -0.032f), new Vector3(0.19f, 0.11f, 0.20f));

            var chest = Furniture(bedroom, "Linen Chest", new Vector3(-3.64f, floor, 0.82f), 4f);
            Model(chest, "BlanketChest");
            AddBoxCollider(chest.gameObject, new Vector3(0f, 0.24f, 0f), new Vector3(0.77f, 0.48f, 0.56f));

            var stove = Furniture(living, "Stove", new Vector3(2.12f, floor, -2.72f));
            Model(stove, "CastIronStove");
            AddBoxCollider(stove.gameObject, new Vector3(0f, 0.45f, 0f), new Vector3(0.66f, 0.72f, 0.64f));
            AddBoxCollider(stove.gameObject, new Vector3(0f, 0.04f, 0f), new Vector3(0.91f, 0.08f, 0.86f));
            MeshRenderer coals = Model(stove, "StoveCoals", material: fireGlow);
            WarmLight(stove, "Fire Light", new Vector3(-0.47f, 0.45f, 0f), Hex("#F08B57"),
                2.15f, 4.65f, LightShadows.Soft, 7f, 0.24f, coals);
            Supply(stove, "WaterBottles", waterItem, new Vector3(-0.35f, 0f, 0.75f), 0f,
                new Vector3(0.07f, 0.15f, 0f), new Vector3(0.30f, 0.34f, 0.18f), 2);

            var table = Furniture(living, "Table", new Vector3(0.1f, floor, -2.45f));
            Model(table, "PlankTable");
            AddBoxCollider(table.gameObject, new Vector3(0f, 0.74f, 0f), new Vector3(1.22f, 0.06f, 0.78f));
            var chairNear = Furniture(table, "Chair near stove", new Vector3(-0.15f, 0f, -0.63f), -7f);
            var chairFar = Furniture(table, "Chair near passage", new Vector3(0.25f, 0f, 0.66f), 193f);
            foreach (Transform chair in new[] { chairNear, chairFar })
            {
                Model(chair, "LadderChair");
                AddBoxCollider(chair.gameObject, Vector3.up * 0.45f, new Vector3(0.43f, 0.055f, 0.43f));
            }
            Supply(table, "FirstAidTin", medkitItem, new Vector3(-0.25f, 0.768f, 0.05f), 10f,
                new Vector3(0f, 0.08f, 0f), new Vector3(0.30f, 0.16f, 0.24f), thought: "Аптечка! Вот это удача.");
            Supply(table, "ForesterLetter", noteItem, new Vector3(0.32f, 0.767f, -0.10f), -15f,
                new Vector3(0f, 0.032f, 0f), new Vector3(0.24f, 0.058f, 0.28f),
                thought: "Записка... Почерк неровный, будто писали в темноте.");
            Model(table, "EnamelCup", new Vector3(0.45f, 0.765f, 0.198f));

            var shelves = Furniture(living, "Shelves", new Vector3(-3.80f, floor, -3.24f));
            Model(shelves, "PantryShelves");
            foreach (float height in new[] { 0.89f, 1.34f, 1.79f })
                AddBoxCollider(shelves.gameObject, new Vector3(0f, height, 0f), new Vector3(0.36f, 0.05f, 1.2f));
            Supply(shelves, "RolledBandage", bandageItem, new Vector3(0f, 1.817f, 0.20f), 90f,
                new Vector3(0.028f, 0.058f, 0f), new Vector3(0.21f, 0.13f, 0.20f));
            Supply(shelves, "PantryTins", foodItem, new Vector3(0f, 1.817f, -0.25f), 0f,
                new Vector3(0.065f, 0.072f, 0f), new Vector3(0.29f, 0.16f, 0.19f), 2);

            var cupboard = Furniture(living, "Cupboard", new Vector3(2.19f, floor, -1.15f));
            Model(cupboard, "PlankCupboard");
            AddBoxCollider(cupboard.gameObject, new Vector3(0f, 0.95f, 0f), new Vector3(0.68f, 1.9f, 1.01f));
            Inspect(cupboard.gameObject, "Открыть шкаф",
                new[] { "Старая куртка, ружейный чехол без ружья...", "И детский рисунок: домик, лес и человечек с телефоном." },
                new[] { "Не хочу больше смотреть на этот рисунок." });

            var mirror = Furniture(living, "Covered Mirror", new Vector3(-2.99f, floor + 1.55f, -3.916f));
            Model(mirror, "ShroudedMirror");
            AddBoxCollider(mirror.gameObject, new Vector3(0f, 0f, 0.042f), new Vector3(0.58f, 0.74f, 0.10f));
            Inspect(mirror.gameObject, "Осмотреть зеркало",
                new[] { "Зеркало завешено простынёй.", "Пусть так и остаётся." },
                new[] { "Нет. Не буду снимать." });

            var pendant = Furniture(living, "Enamel Pendant", new Vector3(-0.88f, 3.96f, -2.05f));
            Model(pendant, "EnamelPendant");
            Primitive(PrimitiveType.Sphere, pendant, "Bulb", new Vector3(0f, -0.031f, 0f),
                new Vector3(0.07f, 0.07f, 0.07f), candleWax, false);
            WarmLight(pendant, "Room Light", new Vector3(0f, -0.24f, 0f), Hex("#F5CFAB"),
                3.6f, 7.5f, LightShadows.None, 0f, 0f, null);
            WarmLight(living, "Hall Bounce", new Vector3(-2.60f, 3.10f, -0.95f), Hex("#C5AC9A"),
                0.72f, 5f, LightShadows.None, 0f, 0f, null);
        }
    }
}
