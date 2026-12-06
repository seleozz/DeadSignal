using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Маршрут поездки: осевая линия дороги (точки с шагом ~4 м, уже с высотой).
    /// Даёт позицию, направление, «право» и кривизну по пройденному расстоянию s.
    /// Заполняется сборщиком сцены (DeadSignal → Build Drive Location).
    /// </summary>
    public sealed class DriveRoute : MonoBehaviour
    {
        [SerializeField] private List<Vector3> points = new();
        [SerializeField] private float roadHalfWidth = 3.6f;
        [SerializeField] private float stopDistance = 2500f;

        private float[] distances;

        private float length;
        public float Length { get { Prepare(); return length; } }
        public float RoadHalfWidth => roadHalfWidth;
        /// <summary>Где машина останавливается (перед шлагбаумом).</summary>
        public float StopDistance => Mathf.Min(stopDistance, Length - 5f);

        public void SetPoints(List<Vector3> route, float halfWidth, float stopAt)
        {
            points = new List<Vector3>(route);
            roadHalfWidth = halfWidth;
            stopDistance = stopAt;
            distances = null;
        }

        private void Awake() => Prepare();

        private void Prepare()
        {
            if (distances != null && distances.Length == points.Count) return;
            distances = new float[points.Count];
            float total = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                total += Vector3.Distance(Flat(points[i - 1]), Flat(points[i]));
                distances[i] = total;
            }
            length = total;
        }

        private int Segment(float s, out float t)
        {
            Prepare();
            s = Mathf.Clamp(s, 0f, length);
            int lo = 0, hi = points.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (distances[mid] <= s) lo = mid; else hi = mid;
            }
            float span = Mathf.Max(0.0001f, distances[hi] - distances[lo]);
            t = (s - distances[lo]) / span;
            return lo;
        }

        /// <summary>Точка на оси дороги (с высотой).</summary>
        public Vector3 Point(float s)
        {
            if (points.Count < 2) return transform.position;
            int i = Segment(s, out float t);
            return Vector3.Lerp(points[i], points[i + 1], t);
        }

        /// <summary>Направление дороги в 3D (с уклоном).</summary>
        public Vector3 Forward(float s)
        {
            Vector3 d = Point(s + 2f) - Point(s - 2f);
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
        }

        public Vector3 FlatForward(float s)
        {
            Vector3 f = Flat(Forward(s));
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        public Vector3 Right(float s) => Vector3.Cross(Vector3.up, FlatForward(s)).normalized;

        /// <summary>Кривизна (рад/м), «+» — поворот направо.</summary>
        public float Curvature(float s)
        {
            Vector3 a = FlatForward(s - 6f), b = FlatForward(s + 6f);
            return Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad / 12f;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            for (int i = 1; i < points.Count; i++) Gizmos.DrawLine(points[i - 1], points[i]);
        }
    }
}
