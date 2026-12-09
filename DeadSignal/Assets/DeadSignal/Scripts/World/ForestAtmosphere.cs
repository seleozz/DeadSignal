using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Ночная атмосфера леса: туман то редеет, то накатывает плотной пеленой.
    /// Работает с RenderSettings, поэтому влияет на всю сцену.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ForestAtmosphere : MonoBehaviour
    {
        [SerializeField] private Color fogColor = new Color32(11, 15, 22, 255);
        [Tooltip("Плотность тумана в «ясные» моменты.")]
        [SerializeField, Min(0f)] private float clearDensity = 0.018f;
        [Tooltip("Плотность, когда накатывает туман.")]
        [SerializeField, Min(0f)] private float foggyDensity = 0.065f;
        [Tooltip("Примерная длина цикла «ясно → туман → ясно», сек.")]
        [SerializeField, Min(5f)] private float cycleSeconds = 90f;
        [Tooltip("Какую часть времени держится туман (0..1).")]
        [SerializeField, Range(0f, 1f)] private float fogShare = 0.4f;

        private float seed;

        /// <summary>0 — ясно, 1 — густой туман. Можно использовать для событий/звуков.</summary>
        public float FogAmount { get; private set; }

        public float PassageFogDensity { private get; set; }

        /// <summary>Принудительно нагнать туман (для скриптовых событий), секунд.</summary>
        public void ForceFog(float seconds) => forcedUntil = Time.time + seconds;

        private float forcedUntil = -1f;

        private void Awake()
        {
            seed = Random.Range(0f, 1000f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
        }

        [Header("Темнота ночи")]
        [Tooltip("Экспозиция пост-обработки: меньше — темнее.")]
        [SerializeField, Range(-2f, 1f)] private float nightExposure = -0.15f;
        [SerializeField, Min(0f)] private float moonIntensity = 0.13f;
        [SerializeField] private Color ambientSky = new Color32(16, 21, 28, 255);
        [SerializeField] private Color ambientEquator = new Color32(9, 12, 16, 255);
        [SerializeField] private Color ambientGround = new Color32(4, 5, 5, 255);

        private void Start()
        {
            NeutralizeGrading();
            ApplyDarkness();
        }

        /// <summary>Темнее ночь: слабее луна и рассеянный свет, ниже экспозиция. Значения абсолютные — повторно не «затемняет».</summary>
        private void ApplyDarkness()
        {
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (light.type == LightType.Directional) light.intensity = moonIntensity;
            foreach (var volume in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Exclude))
                if (volume.sharedProfile != null && volume.profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments color))
                    color.postExposure.Override(nightExposure);
        }

        /// <summary>
        /// Убирает цветовые сдвиги из пост-обработки уже собранной сцены (розово-фиолетовый оттенок в темноте,
        /// «пьяная» хроматическая аберрация). Работает без пересборки леса; профиль меняется только в рантайме.
        /// </summary>
        private static void NeutralizeGrading()
        {
            foreach (var volume in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Exclude))
            {
                if (volume.sharedProfile == null) continue;
                var profile = volume.profile; // копия на время игры, ассет не портится
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Tonemapping tonemapping))
                    tonemapping.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
                if (profile.TryGet(out UnityEngine.Rendering.Universal.WhiteBalance balance)) balance.active = false;
                if (profile.TryGet(out UnityEngine.Rendering.Universal.LiftGammaGain lgg)) lgg.active = false;
                if (profile.TryGet(out UnityEngine.Rendering.Universal.SplitToning split)) split.active = false;
                if (profile.TryGet(out UnityEngine.Rendering.Universal.ChromaticAberration aberration)) aberration.active = false;
                if (profile.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments color))
                {
                    color.colorFilter.Override(new Color(0.95f, 0.97f, 0.98f));
                    color.saturation.Override(-30f);
                }
                if (profile.TryGet(out UnityEngine.Rendering.Universal.Bloom bloom)) bloom.tint.Override(new Color(1f, 0.95f, 0.88f));
                if (profile.TryGet(out UnityEngine.Rendering.Universal.FilmGrain grain))
                    grain.intensity.Override(Mathf.Min(grain.intensity.value, 0.18f));
            }
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(seed, Time.time / cycleSeconds * 2f);
            float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - fogShare - 0.1f, 1f - fogShare + 0.15f, noise));
            if (Time.time < forcedUntil) target = 1f;
            FogAmount = Mathf.MoveTowards(FogAmount, target, Time.deltaTime / 6f);

            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = Mathf.Max(PassageFogDensity, Mathf.Lerp(clearDensity, foggyDensity, FogAmount));
        }
    }
}
