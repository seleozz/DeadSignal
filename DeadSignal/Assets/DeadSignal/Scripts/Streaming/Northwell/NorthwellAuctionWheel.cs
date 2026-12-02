using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NorthwellAuctionWheel : MaskableGraphic
    {
        private static readonly Color32[] Sectors =
        {
            new(196, 146, 104, 255), new(130, 100, 79, 255), new(211, 121, 55, 255), new(109, 80, 63, 255), new(219, 171, 126, 255)
        };

        private int count = 4;
        private int winner = -1;

        internal void SetSegments(int value, int selected)
        {
            count = Mathf.Max(1, value);
            winner = selected;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            Vector2 origin = rectTransform.rect.center;
            for (int i = 0; i < count; i++)
            {
                float width = 360f / count;
                float angle = 90 - i * width - width * .5f;
                Color fill = winner == i ? new Color32(246, 145, 71, 255) : Sectors[i % Sectors.Length];
                Ring(mesh, origin, 0, radius, angle, width, new Color32(21, 20, 19, 255));
                Ring(mesh, origin, 0, radius - 5, angle + .65f, width - 1.3f, fill);
                Ring(mesh, origin, radius - 12, radius - 5, angle + .65f, width - 1.3f, Color.Lerp(fill, Color.black, .16f));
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
