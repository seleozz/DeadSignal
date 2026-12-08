using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Звуки меню генерируются кодом (как радиопомехи в поездке): щелчки, «рация», помехи,
    /// петли ветра и низкого гула для главного меню. Играют и на паузе (ignoreListenerPause).
    /// </summary>
    [KeepOnNewGame]
    internal static class MenuAudio
    {
        private const int Rate = 44100;

        private static AudioClip tick, submit, back, glitch, pause, wind, drone;
        private static AudioSource source;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => source = null;

        public static AudioClip Tick { get { if (tick == null) tick = MakeTick(); return tick; } }
        public static AudioClip Submit { get { if (submit == null) submit = MakeSubmit(); return submit; } }
        public static AudioClip Back { get { if (back == null) back = MakeBack(); return back; } }
        public static AudioClip Glitch { get { if (glitch == null) glitch = MakeGlitch(); return glitch; } }
        public static AudioClip Pause { get { if (pause == null) pause = MakePause(); return pause; } }
        public static AudioClip Wind { get { if (wind == null) wind = MakeWind(); return wind; } }
        public static AudioClip Drone { get { if (drone == null) drone = MakeDrone(); return drone; } }

        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (source == null)
            {
                var go = new GameObject("Menu Audio");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.priority = 16;
            }
            source.PlayOneShot(clip, volume);
        }

        // ───────────────────────────── Синтез ─────────────────────────────

        private static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        private static AudioClip MakeTick()
        {
            var random = new System.Random(11);
            var data = new float[(int)(Rate * 0.05f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 110f);
                data[i] = (Noise(random) * 0.45f + Mathf.Sin(2f * Mathf.PI * 2350f * t) * 0.55f) * env * 0.45f;
            }
            return Clip("Menu Tick", data);
        }

        /// <summary>Короткий «щелчок рации»: полосовой шум + спадающий тон.</summary>
        private static AudioClip MakeSubmit()
        {
            var random = new System.Random(12);
            var data = new float[(int)(Rate * 0.34f)];
            float low = 0f, band = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float n = Noise(random);
                low += (n - low) * 0.35f;
                band += (low - band) * 0.08f;
                float squelch = (low - band) * Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 11f);
                float tone = Mathf.Sin(2f * Mathf.PI * (640f - 380f * t) * t) * Mathf.Exp(-t * 16f);
                data[i] = squelch * 1.4f + tone * 0.3f;
            }
            return Clip("Menu Submit", data);
        }

        private static AudioClip MakeBack()
        {
            var data = new float[(int)(Rate * 0.14f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Sin(2f * Mathf.PI * (360f - 500f * t) * t) * Mathf.Exp(-t * 26f) * 0.4f;
            }
            return Clip("Menu Back", data);
        }

        /// <summary>Помехи «нет сигнала»: рваный, «битый» шум.</summary>
        private static AudioClip MakeGlitch()
        {
            var random = new System.Random(13);
            var data = new float[(int)(Rate * 0.7f)];
            float held = 0f, gate = 1f;
            int hold = 1;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                if (i % 1200 == 0) gate = random.NextDouble() < 0.7 ? (float)random.NextDouble() : 0.05f;
                if (i % 400 == 0) hold = 1 + random.Next(10);
                if (i % hold == 0) held = Noise(random);
                float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 60f * t)) * 0.15f;
                float env = Mathf.Min(1f, t * 200f) * (1f - Mathf.SmoothStep(0.45f, 0.7f, t));
                data[i] = (held * 0.55f + buzz) * gate * env;
            }
            return Clip("Menu Glitch", data);
        }

        /// <summary>Глухой удар с «остановкой плёнки» — открытие паузы.</summary>
        private static AudioClip MakePause()
        {
            var random = new System.Random(14);
            var data = new float[(int)(Rate * 0.55f)];
            float phase = 0f, low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2f * Mathf.PI * Mathf.Lerp(120f, 38f, Mathf.Sqrt(t / 0.55f)) / Rate;
                low += (Noise(random) - low) * 0.05f;
                data[i] = (Mathf.Sin(phase) * 0.7f + low * 0.6f) * Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 5.5f);
            }
            return Clip("Menu Pause", data);
        }

        /// <summary>Ветер в ельнике: «коричневый» шум с медленными порывами. Бесшовная петля 12 с.</summary>
        private static AudioClip MakeWind()
        {
            const float seconds = 12f, fade = 1.5f;
            int length = (int)(Rate * seconds), tail = (int)(Rate * fade);
            var random = new System.Random(15);
            var raw = new float[length + tail];
            float brown = 0f, low = 0f, high = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                brown = Mathf.Clamp(brown * 0.995f + Noise(random) * 0.06f, -1f, 1f);
                low += (brown - low) * 0.04f;
                high += (Noise(random) - high) * 0.12f;
                float gust = 0.55f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / seconds) + 0.15f * Mathf.Sin(2f * Mathf.PI * 3f * t / seconds + 1.3f);
                raw[i] = (low * 1.6f + high * 0.05f * gust) * gust;
            }
            return Clip("Menu Wind", Loop(raw, length, tail, 0.9f));
        }

        /// <summary>Низкий гул «мёртвого эфира»: биения 55 Гц + тихое шипение. Бесшовная петля 8 с.</summary>
        private static AudioClip MakeDrone()
        {
            const float seconds = 8f, fade = 1f;
            int length = (int)(Rate * seconds), tail = (int)(Rate * fade);
            var random = new System.Random(16);
            var raw = new float[length + tail];
            float hiss = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                // Частоты кратны 1/8 Гц — синусы сами по себе зациклены без щелчка.
                float tone = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.5f
                             + Mathf.Sin(2f * Mathf.PI * 55.25f * t) * 0.45f
                             + Mathf.Sin(2f * Mathf.PI * 82.5f * t) * 0.12f
                             + Mathf.Sin(2f * Mathf.PI * 110.125f * t) * 0.08f;
                hiss += (Noise(random) - hiss) * 0.5f;
                raw[i] = tone * 0.5f + hiss * 0.025f;
            }
            return Clip("Menu Drone", Loop(raw, length, tail, 0.8f));
        }

        /// <summary>Сшивает конец буфера с началом (кроссфейд) и нормализует громкость.</summary>
        private static float[] Loop(float[] raw, int length, int tail, float peak)
        {
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                if (i < tail)
                {
                    float w = i / (float)tail;
                    data[i] = raw[i] * w + raw[length + i] * (1f - w);
                }
                else data[i] = raw[i];
            }
            float max = 0.0001f;
            foreach (float sample in data) max = Mathf.Max(max, Mathf.Abs(sample));
            for (int i = 0; i < length; i++) data[i] *= peak / max;
            return data;
        }
    }
}
