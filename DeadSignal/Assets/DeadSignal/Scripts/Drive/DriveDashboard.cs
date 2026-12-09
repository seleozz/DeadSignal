using UnityEngine;

namespace DeadSignal
{
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class DriveDashboard : MonoBehaviour
    {
        private const int PointCount = 9;
        private const float LookAhead = 104f;
        private const float MapScale = 0.007f;
        private static readonly int Readings = Shader.PropertyToID("_Readings");
        private static readonly int SpeedScale = Shader.PropertyToID("_SpeedScale");
        private static readonly int Road = Shader.PropertyToID("_Road");
        private static readonly int GpsSignalLost = Shader.PropertyToID("_GpsSignalLost");

        private readonly Vector4[] points = new Vector4[PointCount];
        private CarController car;
        private MeshRenderer screen;
        private MaterialPropertyBlock properties;
        private float lastDistance = float.NegativeInfinity;
        private float lastLateral;
        private int lastSpeed = -1;
        private float remaining;
        private float turn;

        private void Awake()
        {
            car = GetComponentInParent<CarController>();
            screen = GetComponent<MeshRenderer>();
            properties = new MaterialPropertyBlock();
            if (car != null) properties.SetFloat(SpeedScale, car.MaxKilometresPerHour);
        }

        internal void SetGpsSignalLost(bool lost)
        {
            properties.SetFloat(GpsSignalLost, lost ? 1f : 0f);
            screen.SetPropertyBlock(properties);
        }

        private void LateUpdate()
        {
            if (car == null || car.Route == null) return;
            int speed = Mathf.RoundToInt(car.KilometresPerHour);
            bool moved = Mathf.Abs(car.Distance - lastDistance) >= 0.5f;
            bool movedSideways = Mathf.Abs(car.Lateral - lastLateral) >= 0.1f;
            if (!moved && !movedSideways && speed == lastSpeed) return;

            if (moved)
            {
                lastDistance = car.Distance;
                DriveRoute route = car.Route;
                float end = route.StopDistance;
                remaining = Mathf.Max(0f, end - lastDistance);
                float span = Mathf.Min(remaining, LookAhead);
                Vector3 origin = route.Point(lastDistance);
                Vector3 forward = route.FlatForward(lastDistance);
                Vector3 right = route.Right(lastDistance);
                for (int i = 0; i < PointCount; i++)
                {
                    Vector3 offset = route.Point(lastDistance + span * i / (PointCount - 1)) - origin;
                    points[i] = new Vector4(Vector3.Dot(offset, right) * MapScale - 0.47f,
                        Vector3.Dot(offset, forward) * MapScale - 0.36f, 0f, 0f);
                }
                float angle = Vector3.SignedAngle(forward, route.FlatForward(lastDistance + Mathf.Min(span, 70f)), Vector3.up);
                turn = remaining < 8f ? 2f : angle > 12f ? 1f : angle < -12f ? -1f : 0f;
                properties.SetVectorArray(Road, points);
            }

            lastLateral = car.Lateral;
            lastSpeed = speed;
            properties.SetVector(Readings, new Vector4(speed, Mathf.CeilToInt(remaining), turn, lastLateral * MapScale));
            screen.SetPropertyBlock(properties);
        }
    }
}
