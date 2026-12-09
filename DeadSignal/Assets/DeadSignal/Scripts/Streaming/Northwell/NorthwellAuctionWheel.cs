using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NorthwellAuctionWheel : MaskableGraphic
    {
        private static readonly Color32[] Sectors =
        {
            new(80, 155, 172, 255), new(175, 114, 157, 255), new(127, 153, 94, 255), new(218, 147, 76, 255),
            new(100, 121, 179, 255), new(199, 110, 108, 255)
        };

        private readonly float[] angles = new float[StreamSession.Destinations.Count];
        private int winner = -1;

        internal static Color SegmentColor(int index) => Sectors[index % Sectors.Length];

        internal void SetSegments(IReadOnlyList<int> amounts, int total, int selected)
        {
            for (int i = 0; i < angles.Length; i++)
                angles[i] = total > 0 ? 360f * amounts[i] / total : 0;
            winner = selected;
            SetVerticesDirty();
        }

        internal float SegmentCenter(int index)
        {
            float angle = angles[index] * .5f;
            for (int i = 0; i < index; i++) angle += angles[i];
            return angle;
        }

        internal int SegmentAtRotation(float rotation)
        {
            float angle = Mathf.Repeat(rotation, 360f);
            for (int i = 0; i < angles.Length; i++)
            {
                angle -= angles[i];
                if (angle < 0f) return i;
            }
            return -1;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            Vector2 origin = rectTransform.rect.center;
            float edge = 90f;
            for (int i = 0; i < angles.Length; i++)
            {
                float width = angles[i];
                if (width <= 0f) continue;
                float angle = edge - width;
                edge = angle;
                float inset = Mathf.Min(.65f, width * .15f);
                Color fill = SegmentColor(i);
                if (winner == i) fill = Color.Lerp(fill, Color.white, .18f);
                Ring(mesh, origin, 0, radius, angle, width, new Color32(21, 20, 19, 255));
                Ring(mesh, origin, 0, radius - 5, angle + inset, width - 2f * inset, fill);
                Ring(mesh, origin, radius - 12, radius - 5, angle + inset, width - 2f * inset, Color.Lerp(fill, Color.black, .16f));
            }
            Ring(mesh, origin, 0, 15, 0, 360, new Color32(30, 28, 26, 255));
            Ring(mesh, origin, 0, 6, 0, 360, new Color32(179, 173, 163, 255));
        }

        private static void Ring(VertexHelper mesh, Vector2 center, float inner, float outer, float angle, float sweep, Color tint)
        {
            int steps = Mathf.CeilToInt(sweep / 5);
            for (int i = 0; i < steps; i++)
            {
                float a = (angle + i * sweep / steps) * Mathf.Deg2Rad;
                float b = (angle + (i + 1) * sweep / steps) * Mathf.Deg2Rad;
                var first = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                int p = mesh.currentVertCount;
                mesh.AddVert(center + first * inner, tint, Vector2.zero);
                mesh.AddVert(center + first * outer, tint, Vector2.zero);
                mesh.AddVert(center + second * outer, tint, Vector2.zero);
                mesh.AddVert(center + second * inner, tint, Vector2.zero);
                mesh.AddTriangle(p, p + 1, p + 2);
                mesh.AddTriangle(p + 2, p + 3, p);
            }
        }
    }
}
