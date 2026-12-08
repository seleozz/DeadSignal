using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DeadSignal
{
    /// <summary>
    /// Яркость из настроек = сдвиг экспозиции пост-обработки поверх того, что задумано в сцене.
    /// Свой глобальный Volume с низким приоритетом — для сцен без ColorAdjustments;
    /// в профилях сцены (их рантайм-копиях, ассеты не портятся) к postExposure добавляется сдвиг.
    /// Если экспозицию меняет кто-то ещё (например, ForestAtmosphere), это значение берётся новой базой.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class BrightnessDriver : MonoBehaviour
    {
        /// <summary>Сколько EV даёт ползунок в крайнем положении.</summary>
        private const float ExposureRange = 1.1f;

        private static BrightnessDriver instance;

        private struct Tracked
        {
            public float Base, Written;
        }

        private VolumeProfile runtimeProfile;
        private Volume baseVolume;
        private ColorAdjustments baseAdjustments;
        private readonly List<Volume> volumes = new();
        private readonly Dictionary<ColorAdjustments, Tracked> tracked = new();
        private float rescanAt;

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("DeadSignal Settings");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BrightnessDriver>();
        }

        private void Awake()
        {
            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            runtimeProfile.name = "Brightness (Runtime)";
            baseAdjustments = runtimeProfile.Add<ColorAdjustments>();
            baseAdjustments.postExposure.Override(0f);

            baseVolume = gameObject.AddComponent<Volume>();
            baseVolume.isGlobal = true;
            baseVolume.priority = -1000f;
            baseVolume.sharedProfile = runtimeProfile;

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (instance == this) instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            tracked.Clear();
            volumes.Clear();
            rescanAt = 0f;
        }

        private void LateUpdate()
        {
            float offset = GameSettings.Brightness * ExposureRange;
            baseAdjustments.postExposure.value = offset;

            if (Time.unscaledTime >= rescanAt)
            {
                rescanAt = Time.unscaledTime + 1f;
                volumes.Clear();
                foreach (Volume volume in FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
                    if (volume != baseVolume && volume.sharedProfile != null) volumes.Add(volume);
            }

            foreach (Volume volume in volumes)
            {
                if (volume == null) continue;
                // Копию профиля создаём только если в нём реально задана экспозиция.
                if (!volume.HasInstantiatedProfile())
                {
                    if (!volume.sharedProfile.TryGet(out ColorAdjustments shared) || !shared.postExposure.overrideState) continue;
                    if (Mathf.Approximately(offset, 0f)) continue;
                }

                if (!volume.profile.TryGet(out ColorAdjustments adjustments) || !adjustments.postExposure.overrideState) continue;

                float current = adjustments.postExposure.value;
                if (!tracked.TryGetValue(adjustments, out Tracked entry) || Mathf.Abs(current - entry.Written) > 0.0001f)
                    entry = new Tracked { Base = current, Written = current };

                float target = entry.Base + offset;
                if (Mathf.Abs(current - target) > 0.0001f) adjustments.postExposure.value = target;
                entry.Written = target;
                tracked[adjustments] = entry;
            }
        }
    }
}
