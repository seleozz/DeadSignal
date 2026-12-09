using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSignal
{
    /// <summary>
    /// Оптимизация леса во время игры (работает и без пересборки локации):
    /// дальность отрисовки под туман, отключение лунных теней, скрытие объектов по расстоянию,
    /// настройка детализации террейна, тени ламп в домике — только когда игрок рядом.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ForestPerformance : MonoBehaviour
    {
        [SerializeField] private float farClip = 105f;
        [SerializeField] private float grassDistance = 40f;
        [SerializeField] private float lampShadowDistance = 14f;

        private readonly List<(Light light, LightShadows shadows)> lamps = new();
        private float nextCheck;

        private void Start()
        {
            QualitySettings.lodBias = 1f;

            Camera camera = Camera.main;
            if (camera != null) camera.farClipPlane = Mathf.Min(camera.farClipPlane, farClip);

            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                // Используем режим из сцены, чтобы в сборке были нужные варианты шейдера Terrain.
                terrain.heightmapPixelError = Mathf.Max(terrain.heightmapPixelError, 6f);
                terrain.basemapDistance = Mathf.Min(terrain.basemapDistance, 80f);
                terrain.detailObjectDistance = Mathf.Min(terrain.detailObjectDistance, grassDistance);
                terrain.shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) light.shadows = LightShadows.None;
                else if (light.shadows != LightShadows.None && !light.transform.IsChildOf(transform))
                    lamps.Add((light, light.shadows)); // фонарик игрока не трогаем
            }

            // Объекты с одним уровнем LOD (старая сборка) раньше не скрывались почти никогда — прячем по расстоянию.
            foreach (LODGroup group in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                LOD[] lods = group.GetLODs();
                if (lods.Length != 1) continue;
                Vector3 scale = group.transform.lossyScale;
                float size = group.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                float distance = size > 4f ? 100f : size > 1.2f ? 55f : 30f;
                float height = Mathf.Clamp(size / (2f * distance * 0.577f), 0.0005f, 0.99f);
                if (lods[0].screenRelativeTransitionHeight >= height) continue;
                lods[0].screenRelativeTransitionHeight = height;
                group.SetLODs(lods);
                if (size < 1.2f)
                    foreach (Renderer renderer in lods[0].renderers)
                        if (renderer != null) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            Vector3 position = transform.position;
            foreach (var (light, shadows) in lamps)
            {
                if (light == null) continue;
                bool near = (light.transform.position - position).sqrMagnitude < lampShadowDistance * lampShadowDistance;
                light.shadows = near ? shadows : LightShadows.None;
            }
        }
    }
}
