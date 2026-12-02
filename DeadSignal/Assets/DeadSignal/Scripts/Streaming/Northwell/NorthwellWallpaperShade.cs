using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NorthwellWallpaperShade : MaskableGraphic
    {
        [SerializeField, Range(0, 1)] private float leftOpacity = .64f;
        [SerializeField, Range(.1f, 1)] private float fadeWidth = .39f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float middle = rect.xMin + rect.width * fadeWidth * .50f;
            float right = rect.xMin + rect.width * fadeWidth;
            Column(mesh, rect, rect.xMin, leftOpacity);
            Column(mesh, rect, middle, leftOpacity * .82f);
            Column(mesh, rect, right, 0);
            for (int i = 0; i < 4; i += 2)
            {
                mesh.AddTriangle(i, i + 1, i + 3);
                mesh.AddTriangle(i + 3, i + 2, i);
            }
        }

        private static void Column(VertexHelper mesh, Rect rect, float x, float opacity)
        {
            Color shade = new(0, 0, 0, opacity);
            mesh.AddVert(new Vector2(x, rect.yMin), shade, Vector2.zero);
            mesh.AddVert(new Vector2(x, rect.yMax), shade, Vector2.zero);
        }
    }
}
