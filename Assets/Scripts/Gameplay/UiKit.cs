using System.Collections.Generic;
using UnityEngine;

namespace CircuitBuilder.Gameplay
{
    /// <summary>Procedurally drawn UI sprites: rounded panels and a schematic-style icon for each tool.</summary>
    public static class UiKit
    {
        static Sprite rounded;
        static readonly Dictionary<Tool, Sprite> icons = new();

        public static Sprite Rounded => rounded ??= Make(64, (x, y) =>
        {
            const float r = 24f;
            float dx = Mathf.Max(r - x, x - (64 - r), 0), dy = Mathf.Max(r - y, y - (64 - r), 0);
            return Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
        }, new Vector4(28, 28, 28, 28));

        public static Sprite Icon(Tool t)
        {
            if (icons.TryGetValue(t, out var s) && s) return s;
            System.Func<Vector2, float> shape = t switch
            {
                Tool.Wire => Curve,
                Tool.Battery => p => Mathf.Max(Outline(p, 18, 34, 70, 62, 4), Mathf.Max(Box(p, 70, 42, 78, 54), Plus(p, 32, 48))),
                Tool.Bulb => p => Mathf.Max(Ring(p, 48, 58, 22, 4), Mathf.Max(Box(p, 38, 18, 58, 34), Mathf.Max(Seg(p, 40, 52, 48, 64, 3), Seg(p, 48, 64, 56, 52, 3)))),
                Tool.Led => p => Mathf.Max(Tri(p), Mathf.Max(Seg(p, 62, 28, 62, 68, 4), Mathf.Max(Seg(p, 8, 48, 34, 48, 4), Mathf.Max(Seg(p, 62, 48, 88, 48, 4), Seg(p, 70, 74, 82, 86, 3))))),
                Tool.Resistor => p => Mathf.Max(Zigzag(p), Mathf.Max(Seg(p, 6, 48, 22, 48, 4), Seg(p, 74, 48, 90, 48, 4))),
                Tool.Switch => p => Mathf.Max(Mathf.Max(Ring(p, 22, 48, 6, 3), Ring(p, 74, 48, 6, 3)), Mathf.Max(Seg(p, 27, 51, 66, 72, 4), Mathf.Max(Seg(p, 4, 48, 16, 48, 4), Seg(p, 80, 48, 92, 48, 4)))),
                _ => p => Mathf.Max(Seg(p, 26, 26, 70, 70, 6), Seg(p, 26, 70, 70, 26, 6)),
            };
            return icons[t] = Make(96, (x, y) => shape(new Vector2(x + 0.5f, y + 0.5f)), Vector4.zero);
        }

        static float Seg(Vector2 p, float ax, float ay, float bx, float by, float w)
        {
            Vector2 a = new(ax, ay), b = new(bx, by), ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return Mathf.Clamp01(w - Vector2.Distance(p, a + ab * t) + 0.5f);
        }
        static float Ring(Vector2 p, float cx, float cy, float r, float w) => Mathf.Clamp01(w - Mathf.Abs(Vector2.Distance(p, new Vector2(cx, cy)) - r) + 0.5f);
        static float Box(Vector2 p, float x0, float y0, float x1, float y1) => p.x > x0 && p.x < x1 && p.y > y0 && p.y < y1 ? 1 : 0;
        static float Outline(Vector2 p, float x0, float y0, float x1, float y1, float w) =>
            Mathf.Max(Mathf.Max(Seg(p, x0, y0, x1, y0, w), Seg(p, x0, y1, x1, y1, w)), Mathf.Max(Seg(p, x0, y0, x0, y1, w), Seg(p, x1, y0, x1, y1, w)));
        static float Plus(Vector2 p, float cx, float cy) => Mathf.Max(Seg(p, cx - 7, cy, cx + 7, cy, 2.5f), Seg(p, cx, cy - 7, cx, cy + 7, 2.5f));
        static float Curve(Vector2 p)
        {
            float best = 0;
            for (float x = 8; x < 88; x += 2) best = Mathf.Max(best, Seg(p, x, 48 + Mathf.Sin(x * 0.08f) * 22, x + 2, 48 + Mathf.Sin((x + 2) * 0.08f) * 22, 5));
            return best;
        }
        static float Zigzag(Vector2 p)
        {
            float best = 0;
            for (int i = 0; i < 6; i++) best = Mathf.Max(best, Seg(p, 22 + i * 8.7f, i % 2 == 0 ? 48 : (i % 4 == 1 ? 66 : 30), 22 + (i + 1) * 8.7f, (i + 1) % 2 == 0 ? 48 : ((i + 1) % 4 == 1 ? 66 : 30), 4));
            return best;
        }
        static float Tri(Vector2 p)
        {
            bool inside = p.x > 34 && p.x < 62 && Mathf.Abs(p.y - 48) < (62 - p.x) * 0.72f;
            return inside ? 1 : Mathf.Max(Seg(p, 34, 28, 34, 68, 3), Mathf.Max(Seg(p, 34, 28, 62, 48, 3), Seg(p, 34, 68, 62, 48, 3)));
        }

        static Sprite Make(int size, System.Func<int, int, float> alpha, Vector4 border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255));
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, border);
        }
    }
}
