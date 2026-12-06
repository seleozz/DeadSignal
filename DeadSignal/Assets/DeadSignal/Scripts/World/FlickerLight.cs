using UnityEngine;

namespace DeadSignal
{
    /// <summary>Живой свет: огонь в печи, свеча, старая лампа. Мягкое колыхание + редкие провалы.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class FlickerLight : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 6f;
        [SerializeField, Range(0f, 1f)] private float amount = 0.25f;
        [Tooltip("Шанс «провала» света в секунду (0 — без провалов). Для жуткой лампы снаружи.")]
        [SerializeField, Min(0f)] private float dropoutChance;
        [SerializeField] private Renderer emissiveRenderer;
        [SerializeField] private Color emissionColor = new Color(1f, 0.6f, 0.25f);

        private Light target;
        private float baseIntensity;
        private float seed;
        private float dropoutUntil;
        private MaterialPropertyBlock block;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            target = GetComponent<Light>();
            baseIntensity = target.intensity;
            seed = Random.Range(0f, 100f);
            block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float t = Time.time * speed;
            float n = Mathf.PerlinNoise(seed, t) * 0.7f + Mathf.PerlinNoise(seed + 7f, t * 2.7f) * 0.3f;
            float k = 1f - amount + amount * 2f * n;

            if (dropoutChance > 0f && Time.time >= dropoutUntil && Random.value < dropoutChance * Time.deltaTime)
                dropoutUntil = Time.time + Random.Range(0.06f, 0.4f);
            if (Time.time < dropoutUntil) k *= 0.08f;

            target.intensity = baseIntensity * k;
            if (emissiveRenderer != null)
            {
                emissiveRenderer.GetPropertyBlock(block);
                block.SetColor(EmissionId, emissionColor * (k * 2.5f));
                emissiveRenderer.SetPropertyBlock(block);
            }
        }
    }
}
