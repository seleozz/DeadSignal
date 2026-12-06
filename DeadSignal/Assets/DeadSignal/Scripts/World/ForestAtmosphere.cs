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

        private void Update()
        {
            float noise = Mathf.PerlinNoise(seed, Time.time / cycleSeconds * 2f);
            float target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - fogShare - 0.1f, 1f - fogShare + 0.15f, noise));
            if (Time.time < forcedUntil) target = 1f;
            FogAmount = Mathf.MoveTowards(FogAmount, target, Time.deltaTime / 6f);

            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = Mathf.Lerp(clearDensity, foggyDensity, FogAmount);
        }
    }
}
