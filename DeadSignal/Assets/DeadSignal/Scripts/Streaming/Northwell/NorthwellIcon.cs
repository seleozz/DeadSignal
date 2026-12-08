using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NorthwellIcon : MaskableGraphic
    {
        public enum Glyph { Explorer, Broadcast, Orbit, Vault, Auction, Direct, Settings, Terminal,
            Strikepoint, Rift, Trash, Launcher, Network, Volume, Lock, Streamic,
            Profile, Search, Chevron, ChatOutline, Check, DoubleCheck, Disc }
        [SerializeField] private Glyph shape;
        public Glyph Shape { get => shape; set { shape = value; SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (shape)
            {
                case Glyph.Explorer:
                    Quad(mesh, 2, 5, 22, 18); Quad(mesh, 2, 17, 11, 21); break;
                case Glyph.Broadcast:
                    Arc(mesh, 12, 12, 9, 135, 225); Arc(mesh, 12, 12, 9, -45, 45);
                    Arc(mesh, 12, 12, 6, 135, 225); Arc(mesh, 12, 12, 6, -45, 45); Quad(mesh, 10, 10, 14, 14); break;
                case Glyph.Orbit:
                    Arc(mesh, 12, 12, 9, 0, 360); Arc(mesh, 9, 13, 6, -125, 90); Arc(mesh, 15, 11, 6, 55, 270); break;
                case Glyph.Vault:
                    Path(mesh, 2,7, 4,17, 8,19, 16,19, 20,17, 22,7, 19,5, 15,9, 9,9, 5,5, 2,7);
                    Path(mesh, 5,14, 11,14); Path(mesh, 8,11, 8,17); Quad(mesh, 15, 13, 17, 15); Quad(mesh, 18, 11, 20, 13); break;
                case Glyph.Auction:
                    Arc(mesh, 12, 12, 10, 0, 360);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        Line(mesh, new Vector2(12, 12), new Vector2(12 + Mathf.Cos(a) * 9, 12 + Mathf.Sin(a) * 9));
                    }
                    break;
                case Glyph.Direct:
                    Quad(mesh, 2, 7, 22, 20); Path(mesh, 6,8, 6,3, 11,8);
                    break;
                case Glyph.Settings:
                    Arc(mesh, 12, 12, 7, 0, 360); Arc(mesh, 12, 12, 3, 0, 360);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4;
                        var direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(mesh, new Vector2(12, 12) + direction * 7, new Vector2(12, 12) + direction * 10);
                    }
                    break;
                case Glyph.Terminal:
                    Path(mesh, 2,4, 22,4, 22,20, 2,20, 2,4); Path(mesh, 5,15, 9,12, 5,9); Path(mesh, 12,9, 18,9); break;
                case Glyph.Strikepoint:
                    Path(mesh, 2,4, 12,21, 22,4, 12,10, 2,4); Path(mesh, 12,10, 12,16); break;
                case Glyph.Rift:
                    Path(mesh, 4,17, 12,21, 20,17, 12,3, 4,17); Path(mesh, 12,3, 12,21); break;
                case Glyph.Trash:
                    Path(mesh, 3,19, 21,19); Path(mesh, 8,21, 16,21);
                    Path(mesh, 5,16, 7,3, 17,3, 19,16); Path(mesh, 10,15, 10,6); Path(mesh, 14,15, 14,6); break;
                case Glyph.Launcher:
                    for (int y = 4; y <= 18; y += 7)
                        for (int x = 4; x <= 18; x += 7) Quad(mesh, x, y, x + 3, y + 3);
                    break;
                case Glyph.Network:
                    Arc(mesh, 12, 4, 15, 44, 136); Arc(mesh, 12, 4, 10, 44, 136);
                    Arc(mesh, 12, 4, 5, 44, 136); Quad(mesh, 11, 3, 13, 5); break;
                case Glyph.Volume:
                    Path(mesh, 2,9, 6,9, 11,5, 11,19, 6,15, 2,15, 2,9);
                    Arc(mesh, 12, 12, 6, -48, 48); Arc(mesh, 12, 12, 10, -48, 48); break;
                case Glyph.Lock:
                    Path(mesh, 5,3, 19,3, 19,14, 5,14, 5,3);
                    Arc(mesh, 12, 15, 4, 0, 180); Path(mesh, 12,7, 12,10); break;
                case Glyph.Streamic:
                    Path(mesh, 4,9, 4,4, 9,4); Path(mesh, 16,20, 21,20, 21,15);
                    Path(mesh, 8,6, 8,18, 18,12, 8,6);
                    break;
                case Glyph.Profile:
                    Arc(mesh, 12, 16, 3.8f, 0, 360, .65f);
                    Arc(mesh, 12, 2, 8.1f, 0, 180, .65f);
                    break;
                case Glyph.Search:
                    Arc(mesh, 10, 14, 6, 0, 360);
                    Path(mesh, 14,10, 21,3);
                    break;
                case Glyph.Chevron:
                    Path(mesh, 9,18, 15,12, 9,6);
                    break;
                case Glyph.ChatOutline:
                    Path(mesh, 3,6, 3,20, 21,20, 21,6, 10,6, 5,2, 5,6, 3,6);
                    break;
                case Glyph.Check:
                    Path(mesh, 5,11, 9,7, 19,17);
                    break;
                case Glyph.DoubleCheck:
                    Path(mesh, 2,11, 6,7, 16,17); Path(mesh, 12,7, 22,17);
                    break;
                case Glyph.Disc:
                    for (int i = 0; i < 32; i++)
                    {
                        int start = mesh.currentVertCount;
                        Vertex(mesh, new Vector2(12, 12));
                        Vertex(mesh, Point(12, 12, 12, (i + 1) * 11.25f));
                        Vertex(mesh, Point(12, 12, 12, i * 11.25f));
                        mesh.AddTriangle(start, start + 1, start + 2);
                    }
                    break;
            }
        }

        private void Path(VertexHelper mesh, params int[] coordinates)
        {
            for (int i = 2; i < coordinates.Length; i += 2)
                Line(mesh, new Vector2(coordinates[i - 2], coordinates[i - 1]),
                    new Vector2(coordinates[i], coordinates[i + 1]));
        }

        private void Arc(VertexHelper mesh, float x, float y, float radius, float from, float to, float weight = .85f)
        {
            Vector2 previous = Point(x, y, radius, from);
            int steps = Mathf.CeilToInt((to - from) / 16);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 next = Point(x, y, radius, Mathf.Lerp(from, to, (float)i / steps));
                Line(mesh, previous, next, weight);
                previous = next;
            }
        }

        private static Vector2 Point(float x, float y, float radius, float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(x + Mathf.Cos(angle) * radius, y + Mathf.Sin(angle) * radius);
        }

        private void Line(VertexHelper mesh, Vector2 a, Vector2 b, float weight = .85f)
        {
            Vector2 n = Vector2.Perpendicular((b - a).normalized) * weight;
            Add(mesh, a - n, a + n, b + n, b - n);
        }

        private void Quad(VertexHelper mesh, float x, float y, float right, float top) =>
            Add(mesh, new Vector2(x, y), new Vector2(x, top), new Vector2(right, top), new Vector2(right, y));

        private void Add(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            int start = mesh.currentVertCount;
            Vertex(mesh, a); Vertex(mesh, b); Vertex(mesh, c); Vertex(mesh, d);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }

        private void Vertex(VertexHelper mesh, Vector2 p)
        {
            var bounds = GetPixelAdjustedRect();
            mesh.AddVert(bounds.min + Vector2.Scale(bounds.size, p / 24), color, Vector2.zero);
        }
    }
}
