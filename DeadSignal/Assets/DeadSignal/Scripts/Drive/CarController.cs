using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal
{
    /// <summary>
    /// Аркадная машина с ручным рулением и движением в пределах маршрута.
    /// На обочине трясёт, у кювета машина теряет скорость. Вид — из-за руля, с обзором мышью.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CarController : MonoBehaviour
    {
        [SerializeField] private DriveRoute route;
        [SerializeField] private Transform eye;
        [SerializeField] private Transform steeringWheel;
        [SerializeField] private Transform[] wheels = new Transform[0];
        [SerializeField] private float wheelRadius = 0.31f;
        [SerializeField] private Transform driverDoor;
        [SerializeField] private Light[] headlights = new Light[0];

        [Header("Езда")]
        [SerializeField] private float maxSpeed = 25f;
        [SerializeField] private float acceleration = 4.5f;
        [SerializeField] private float braking = 8f;
        [SerializeField] private float steerRate = 0.85f;
        [SerializeField] private float startDistance = 8f;

        [Header("Обзор")]
        [SerializeField] private float lookSensitivity = 0.12f;

        private float s, lateral, yawOffset, speed, steer, wheelSpin;
        private float lookYaw, lookPitch, shake;
        private Quaternion[] wheelRestRotations;
        private Quaternion steeringRestRotation;
        private Vector3 eyeBase;
        private AudioSource engine, road, oneShots;
        private AudioClip engineClip, roadClip, thumpClip, hornClip;
        private float lastThump = -10f;

        public DriveRoute Route => route;
        public Transform Eye => eye;
        public Transform DriverDoor => driverDoor;
        public float Distance => s;
        public float Speed => speed;
        public float Lateral => lateral;
        public float KilometresPerHour => speed * 3.6f;
        public float MaxKilometresPerHour => maxSpeed * 3.6f;
        /// <summary>Управление отключено (катсцена) — машина катится сама.</summary>
        public bool InputLocked { get; set; }
        /// <summary>Скорость, к которой стремится машина без игрока (автопилот при остановке).</summary>
        public float AutopilotSpeed { get; set; }
        public float AutopilotLateral { get; set; } = 0.6f;
        /// <summary>Свободный обзор мышью (в катсцене камерой управляет режиссёр).</summary>
        public bool LookEnabled { get; set; } = true;
        public event System.Action EdgeHit;

        private void Awake()
        {
            s = startDistance;
            lateral = 0.6f; // правая полоса
            if (eye != null) eyeBase = eye.localPosition;
            if (steeringWheel != null) steeringRestRotation = steeringWheel.localRotation;
            wheelRestRotations = new Quaternion[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null) wheelRestRotations[i] = wheels[i].localRotation;
            engineClip = EngineLoop();
            roadClip = RoadLoop();
            thumpClip = Thump();
            hornClip = Horn();
            engine = Loop(engineClip, 0.22f);
            road = Loop(roadClip, 0f);
            oneShots = gameObject.AddComponent<AudioSource>();
            oneShots.playOnAwake = false;
            oneShots.spatialBlend = 0f;
            Place(0f);
        }

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private AudioSource Loop(AudioClip clip, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.playOnAwake = false;
            source.Play();
            return source;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || route == null) return;
            var keyboard = Keyboard.current;

            float throttle = 0f, brake = 0f, steerInput = 0f;
            if (!InputLocked && keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) throttle = 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed || keyboard.spaceKey.isPressed) brake = 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) steerInput -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) steerInput += 1f;
            }
            if (Gamepad.current != null && !InputLocked)
            {
                throttle = Mathf.Max(throttle, Gamepad.current.rightTrigger.ReadValue());
                brake = Mathf.Max(brake, Gamepad.current.leftTrigger.ReadValue());
                if (Mathf.Abs(Gamepad.current.leftStick.x.ReadValue()) > 0.15f) steerInput = Gamepad.current.leftStick.x.ReadValue();
            }

            if (InputLocked)
            {
                // Автопилот: плавно к нужной скорости и к нужному месту поперёк дороги.
                speed = Mathf.MoveTowards(speed, AutopilotSpeed, (AutopilotSpeed < speed ? braking * 0.45f : acceleration) * dt);
                float wantYaw = Mathf.Clamp((AutopilotLateral - lateral) * 0.25f, -0.25f, 0.25f);
                steerInput = Mathf.Clamp((wantYaw - yawOffset) * 4f + route.Curvature(s) * 25f, -1f, 1f);
            }
            else
            {
                float limit = Mathf.Abs(lateral) > route.RoadHalfWidth - 0.7f ? maxSpeed * 0.6f : maxSpeed;
                if (throttle > 0f && speed < limit)
                    speed = Mathf.Min(limit, speed + acceleration * throttle * (1f - speed / (limit + 4f)) * dt);
                if (brake > 0f) speed -= braking * brake * dt;
                if (throttle <= 0f && brake <= 0f) speed -= 0.7f * dt; // накат
                if (speed > limit) speed = Mathf.MoveTowards(speed, limit, braking * 0.5f * dt);
                speed = Mathf.Max(0f, speed);
            }

            steer = Mathf.MoveTowards(steer, steerInput, dt * 3f);
            float grip = Mathf.Clamp01(speed / 4f);
            yawOffset += (InputLocked ? steer : steerInput) * steerRate * grip * dt;

            float ds = Mathf.Cos(yawOffset) * speed * dt;
            if (InputLocked)
                yawOffset = Mathf.Clamp(yawOffset - route.Curvature(s) * ds * 0.75f, -0.6f, 0.6f);
            lateral += Mathf.Sin(yawOffset) * speed * dt;
            float nextDistance = Mathf.Clamp(s + ds, 0f, Mathf.Max(0f, route.Length - 1f));
            if (!InputLocked && nextDistance != s)
            {
                // Компенсируем поворот оси дороги, чтобы курс машины не менялся без ввода.
                Vector3 previousForward = route.FlatForward(s);
                Vector3 nextForward = route.FlatForward(nextDistance);
                float roadTurn = Mathf.Atan2(Vector3.Cross(previousForward, nextForward).y,
                    Vector3.Dot(previousForward, nextForward)) * Mathf.Rad2Deg;
                yawOffset = Mathf.DeltaAngle(roadTurn, yawOffset * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            }
            s = nextDistance;

            // Края дороги.
            float edge = route.RoadHalfWidth + 0.5f;
            if (Mathf.Abs(lateral) > edge)
            {
                lateral = Mathf.Sign(lateral) * edge;
                if (InputLocked) yawOffset *= -0.25f;
                if (Time.time - lastThump > 0.8f)
                {
                    lastThump = Time.time;
                    speed *= 0.55f;
                    shake = 1f;
                    oneShots.PlayOneShot(thumpClip, 0.7f);
                    EdgeHit?.Invoke();
                }
            }
            bool shoulder = Mathf.Abs(lateral) > route.RoadHalfWidth - 0.6f;
            if (shoulder) shake = Mathf.Max(shake, 0.25f * Mathf.Clamp01(speed / 8f));

            Place(dt);
            Animate(dt, shoulder);
            Look();
        }

        private void Place(float dt)
        {
            if (route == null) return;
            Vector3 right = route.Right(s);
            Vector3 position = route.Point(s) + right * lateral;
            Vector3 forward = Quaternion.AngleAxis(yawOffset * Mathf.Rad2Deg, Vector3.up) * route.Forward(s);
            float roll = -steer * Mathf.Clamp01(speed / maxSpeed) * 1.5f;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll));
        }

        private void Animate(float dt, bool shoulder)
        {
            wheelSpin = Mathf.Repeat(wheelSpin + speed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
            for (int i = 0; i < wheels.Length; i++)
            {
                if (wheels[i] == null) continue;
                float yaw = i < 2 ? steer * 22f : 0f; // первые два — передние
                wheels[i].localRotation = Quaternion.Euler(wheelSpin, yaw, 0f) * wheelRestRotations[i];
            }
            if (steeringWheel != null)
                steeringWheel.localRotation = steeringRestRotation * Quaternion.AngleAxis(-steer * 140f, Vector3.forward);

            float speed01 = Mathf.Clamp01(speed / maxSpeed);
            engine.pitch = Mathf.Lerp(0.7f, 1.6f, speed01) + (InputLocked ? 0f : 0.05f);
            road.volume = Mathf.Lerp(0f, shoulder ? 0.32f : 0.2f, speed01);
            road.pitch = shoulder ? 0.8f : 1f;

            shake = Mathf.MoveTowards(shake, 0f, dt * 2f);
            if (eye != null && LookEnabled)
            {
                float vibration = 0.0025f + speed01 * 0.002f;
                Vector3 jitter = new Vector3(Mathf.PerlinNoise(Time.time * 18f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 22f) - 0.5f, 0f)
                                 * (vibration + shake * 0.05f);
                eye.localPosition = eyeBase + jitter;
            }
        }

        private void Look()
        {
            if (!LookEnabled || eye == null) return;
            var mouse = Mouse.current;
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() * lookSensitivity : Vector2.zero;
            if (Gamepad.current != null) delta += Gamepad.current.rightStick.ReadValue() * 120f * Time.deltaTime;
            lookYaw = Mathf.Clamp(lookYaw + delta.x, -115f, 115f);
            lookPitch = Mathf.Clamp(lookPitch - delta.y, -55f, 40f);
            eye.localRotation = Quaternion.Euler(lookPitch, lookYaw, 0f);
        }

        public void Honk() => oneShots.PlayOneShot(hornClip, 0.5f);

        /// <summary>Заглушить двигатель (плавно).</summary>
        public void EngineOff()
        {
            StartCoroutine(FadeOut(engine, 1.2f));
            StartCoroutine(FadeOut(road, 0.6f));
        }

        private static System.Collections.IEnumerator FadeOut(AudioSource source, float seconds)
        {
            float from = source.volume;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                source.volume = Mathf.Lerp(from, 0f, t / seconds);
                source.pitch = Mathf.Lerp(source.pitch, 0.5f, Time.deltaTime * 2f);
                yield return null;
            }
            source.Stop();
        }

        public void SetHeadlights(bool on)
        {
            foreach (Light light in headlights) if (light != null) light.enabled = on;
        }

        // ───────────────────────────── Процедурные звуки ─────────────────────────────

        private const int Rate = 44100;

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Мотор на холостых: низкий тон с гармониками и «тарахтением» цилиндров. Бесшовная петля 2 с.</summary>
        private static AudioClip EngineLoop()
        {
            int n = Rate * 2;
            var data = new float[n];
            var random = new System.Random(3);
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float firing = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 27f * t)), 6f);
                low += (((float)random.NextDouble() * 2f - 1f) - low) * 0.05f;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 54f * t) * 0.4f + Mathf.Sin(2f * Mathf.PI * 108f * t) * 0.2f + firing * 0.35f + low * 0.6f) * 0.5f;
            }
            return Make("Engine", data);
        }

        /// <summary>Шорох шин по асфальту: фильтрованный шум.</summary>
        private static AudioClip RoadLoop()
        {
            int n = Rate * 3;
            var data = new float[n];
            var random = new System.Random(4);
            float a = 0f, b = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                a += (white - a) * 0.08f;
                b += (a - b) * 0.2f;
                data[i] = b * 2.2f;
            }
            int blend = Rate / 8;
            for (int i = 0; i < blend; i++) data[n - blend + i] = Mathf.Lerp(data[n - blend + i], data[i], i / (float)blend);
            return Make("Road", data);
        }

        private static AudioClip Thump()
        {
            var data = new float[Rate / 2];
            var random = new System.Random(5);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.8f + ((float)random.NextDouble() * 2f - 1f) * 0.4f * Mathf.Exp(-t * 30f)) * Mathf.Exp(-t * 9f);
            }
            return Make("Thump", data);
        }

        private static AudioClip Horn()
        {
            var data = new float[(int)(Rate * 0.45f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.45f - t) / 0.05f);
                float square = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 410f * t)) * 0.3f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 495f * t)) * 0.3f;
                data[i] = square * env * 0.4f;
            }
            return Make("Horn", data);
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in new[] { engineClip, roadClip, thumpClip, hornClip })
                if (clip != null) Destroy(clip);
        }
    }
}
