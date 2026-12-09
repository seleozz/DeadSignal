using UnityEngine;

namespace DeadSignal
{
    /// <summary>Два одинаковых отрезка основной тропы по разные стороны от домика.</summary>
    public sealed class ForestTrailPassage
    {
        private const float HalfWidth = 4f;
        private const float SceneryRadius = 14f;
        private readonly Vector3 south, north;
        private bool onReturnSide;

        // Ту же осевую линию использует ForestBuilder при покраске грунта и расстановке деревьев.
        public static float TrailX(float centerX, float t) =>
            centerX + Mathf.Sin(t * 6.1f) * 14f + Mathf.Sin(t * 15.7f + 1.3f) * 4f;

        public ForestTrailPassage(Terrain terrain, float startZ, Transform forest)
        {
            Vector3 center = terrain.GetPosition() + terrain.terrainData.size * 0.5f;
            float length = (center.z - startZ) * 2f;
            south = new Vector3(TrailX(center.x, 0.18f), 0f, startZ + length * 0.18f);
            Vector3 offset = new Vector3(TrailX(center.x, 0.78f) - south.x, 0f, length * 0.60f);
            // Сохраняем фазу повторяющейся трёхметровой текстуры грунта под ногами.
            north = south + new Vector3(Mathf.Round(offset.x / 3f) * 3f, 0f, Mathf.Round(offset.z / 3f) * 3f);

            foreach (string name in new[] { "Trees", "Young Trees", "Bushes", "Fallen Branches", "Rocks", "Boulders", "Fallen Logs" })
            {
                Transform group = forest.Find(name);
                if (group == null) continue;
                int count = group.childCount;
                for (int i = 0; i < count; i++)
                {
                    Transform prop = group.GetChild(i);
                    Vector3 p = prop.position;
                    if (DistanceXZ(p, north) < SceneryRadius)
                        prop.gameObject.SetActive(false);
                    else if (DistanceXZ(p, south) < SceneryRadius)
                    {
                        Vector3 target = p + north - south;
                        target.y += terrain.SampleHeight(target) - terrain.SampleHeight(p);
                        Object.Instantiate(prop.gameObject, target, prop.rotation, group);
                    }
                }
            }
        }

        private static float DistanceXZ(Vector3 a, Vector3 b) =>
            new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public float FogAt(Vector3 position)
        {
            float distance = DistanceXZ(position, onReturnSide ? north : south);
            return 0.31f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(HalfWidth, 23f, distance));
        }

        public bool TryCross(Vector3 previous, Vector3 current, out Vector3 destination)
        {
            Vector3 seam = onReturnSide ? north : south;
            float sign = onReturnSide ? -1f : 1f;
            destination = default;
            if ((previous.z - seam.z) * sign < 0f || (current.z - seam.z) * sign >= 0f) return false;
            float t = (seam.z - previous.z) / (current.z - previous.z);
            if (Mathf.Abs(Mathf.Lerp(previous.x, current.x, t) - seam.x) > HalfWidth) return false;
            destination = current + (north - south) * sign;
            return true;
        }

        // Разворот прямо на стыке возвращает к тем же следам и не засчитывает новый круг.
        public void Crossed() => onReturnSide = !onReturnSide;

        public bool FinishedPassage(Vector3 position)
        {
            if (!onReturnSide || DistanceXZ(position, north) < 23f) return false;
            onReturnSide = false;
            return true;
        }
    }
}
