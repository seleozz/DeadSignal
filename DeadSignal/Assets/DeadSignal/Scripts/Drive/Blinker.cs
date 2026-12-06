using UnityEngine;

namespace DeadSignal
{
    /// <summary>Мигание аварийки / лампочек: включает и выключает свет и светящиеся детали.</summary>
    public sealed class Blinker : MonoBehaviour
    {
        [SerializeField] private float period = 0.8f;
        [SerializeField] private Light[] lights = new Light[0];
        [SerializeField] private Renderer[] glows = new Renderer[0];

        private void Update()
        {
            bool on = Mathf.Repeat(Time.time, period) < period * 0.5f;
            foreach (Light light in lights) if (light != null) light.enabled = on;
            foreach (Renderer glow in glows) if (glow != null) glow.enabled = on;
        }
    }
}
