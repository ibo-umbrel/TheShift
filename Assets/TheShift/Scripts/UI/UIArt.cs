using System.Collections.Generic;
using TheShift.World;
using UnityEngine;

namespace TheShift.UI
{
    /// <summary>
    /// Interface art painted in code at small pixel sizes and shown at three times scale: parchment, carved stone,
    /// brass-and-glass slots, wooden plaques, and isometric block icons from the real block textures.
    /// </summary>
    public enum PanelKind
    {
        Parchment,
        Stone,
        Plank,
        PlankHover,
        PlankPressed,
        KeyCap,
        Ribbon,
        Tube
    }

    public static class UIArt
    {
        public const float Scale = 3f;

        public static readonly Color Ink = new Color(0.24f, 0.16f, 0.1f);
        public static readonly Color InkSoft = new Color(0.42f, 0.31f, 0.21f);
        public static readonly Color Cream = new Color(0.98f, 0.93f, 0.82f);
        public static readonly Color Brass = new Color(0.85f, 0.66f, 0.34f);
        public static readonly Color Ember = new Color(1f, 0.72f, 0.42f);

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<BlockType, Sprite> Icons = new Dictionary<BlockType, Sprite>();

        private static float H(int x, int y, int seed)
        {
            return Noise.Hash01(x, y, 0, seed);
        }

        private static float V(float x, float y, int seed)
        {
            return Noise.Perlin2(x, y, seed) * 0.5f + 0.5f;
        }

        private static Sprite Make(string key, int w, int h, Vector4 border, System.Func<int, int, Color> paint)
        {
            if (Cache.TryGetValue(key, out var s))
            {
                return s;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = key
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Painters work top-down; textures are stored bottom-up.
                    pixels[(h - 1 - y) * w + x] = paint(x, y);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect, border);
            s.name = key;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Cache[key] = s;
            return s;
        }

        /// <summary>A panel painted at exactly the size it is shown (in canvas units), so nothing tiles or stretches.</summary>
        public static Sprite Panel(PanelKind kind, Vector2 size)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(size.x / Scale));
            int h = Mathf.Max(6, Mathf.RoundToInt(size.y / Scale));
            return Make($"{kind}_{w}x{h}", w, h, Vector4.zero, (x, y) => PaintPanel(kind, x, y, w, h));
        }

        private static Color PaintPanel(PanelKind kind, int x, int y, int w, int h)
        {
            int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
            switch (kind)
            {
                case PanelKind.Parchment:
                {
                    // Aged parchment with a burnt edge, an inked rule and soft stains.
                    var c = new Color(0.94f, 0.86f, 0.69f);
                    c *= 0.94f + V(x * 0.12f, y * 0.12f, 3) * 0.08f + (H(x, y, 4) - 0.5f) * 0.04f;
                    if (V(x * 0.05f, y * 0.05f, 5) > 0.72f)
                    {
                        c *= 0.95f;
                    }
                    if (edge == 0)
                    {
                        return new Color(0.36f, 0.24f, 0.14f, 1f);
                    }
                    if (edge == 1)
                    {
                        c = Color.Lerp(c, new Color(0.62f, 0.45f, 0.28f), 0.7f);
                    }
                    else if (edge == 2)
                    {
                        c *= 0.92f;
                    }
                    else if (edge == 4)
                    {
                        c = Color.Lerp(c, InkSoft, 0.35f);
                    }
                    c.a = 1f;
                    return c;
                }
                case PanelKind.Stone:
                {
                    var c = new Color(0.47f, 0.44f, 0.42f);
                    c *= 0.9f + V(x * 0.15f, y * 0.15f, 11) * 0.16f + (H(x, y, 12) - 0.5f) * 0.07f;
                    if (edge == 0)
                    {
                        return new Color(0.13f, 0.11f, 0.1f, 1f);
                    }
                    if (edge == 1)
                    {
                        c *= (y == 1 || x == 1) ? 1.22f : 0.68f;
                    }
                    if (x > w - 9 && y > h - 7 && edge > 1 && V(x * 0.5f, y * 0.5f, 13) > 0.45f)
                    {
                        c = new Color(0.33f, 0.45f, 0.22f) * (0.9f + H(x, y, 14) * 0.2f);
                    }
                    c.a = 1f;
                    return c;
                }
                case PanelKind.Plank:
                case PanelKind.PlankHover:
                case PanelKind.PlankPressed:
                {
                    float tone = kind == PanelKind.PlankPressed ? 0.82f : (kind == PanelKind.PlankHover ? 1.15f : 1f);
                    if (edge == 0)
                    {
                        return new Color(0.16f, 0.1f, 0.06f, 1f);
                    }
                    bool nail = (x == 3 || x == w - 4) && (y == 3 || y == h - 4);
                    if (nail)
                    {
                        return kind == PanelKind.PlankHover ? new Color(1f, 0.86f, 0.52f) : Brass;
                    }
                    var c = new Color(0.52f, 0.36f, 0.22f);
                    float grain = Mathf.Sin(x * 0.35f + V(x * 0.06f, y * 0.5f, 21) * 6f) * 0.05f;
                    c *= (0.92f + grain + (H(x, y, 22) - 0.5f) * 0.05f) * tone;
                    if (y == h / 2)
                    {
                        c *= 0.8f;
                    }
                    if (edge == 1)
                    {
                        c *= y == 1 ? 1.2f : 0.74f;
                    }
                    c.a = 1f;
                    return c;
                }
                case PanelKind.KeyCap:
                {
                    if (edge == 0)
                    {
                        return new Color(0.15f, 0.11f, 0.08f, 1f);
                    }
                    var c = new Color(0.86f, 0.8f, 0.68f);
                    if (y >= h - 3)
                    {
                        c *= 0.72f;
                    }
                    else if (edge == 1)
                    {
                        c *= 1.05f;
                    }
                    c.a = 1f;
                    return c;
                }
                case PanelKind.Ribbon:
                {
                    // Parchment banner with notched, folded tails at both ends.
                    int mid = h / 2;
                    int notch = Mathf.Abs(y - mid);
                    int tail = Mathf.Max(6, h / 2);
                    if (x < notch / 2 || x > w - 1 - notch / 2)
                    {
                        return Color.clear;
                    }
                    int edgeY = Mathf.Min(y, h - 1 - y);
                    if (edgeY == 0)
                    {
                        return new Color(0.36f, 0.24f, 0.14f, 1f);
                    }
                    var c = new Color(0.94f, 0.86f, 0.69f) * (0.94f + V(x * 0.15f, y * 0.3f, 31) * 0.08f);
                    bool fold = x < tail || x > w - 1 - tail;
                    if (fold)
                    {
                        c *= 0.8f;
                    }
                    if (x == tail || x == w - 1 - tail)
                    {
                        c *= 0.62f;
                    }
                    if (edgeY == 1)
                    {
                        c *= 0.88f;
                    }
                    c.a = 1f;
                    return c;
                }
                case PanelKind.Tube:
                {
                    int edgeX = Mathf.Min(x, w - 1 - x);
                    int edgeY = Mathf.Min(y, h - 1 - y);
                    if (edgeX == 0 || edgeY == 0)
                    {
                        return new Color(0.12f, 0.08f, 0.05f, 1f);
                    }
                    if (edgeY <= 4)
                    {
                        var b = Brass * (edgeY == 1 ? 1.15f : (edgeY == 4 ? 0.7f : 0.9f));
                        b.a = 1f;
                        return b;
                    }
                    if (edgeX == 1)
                    {
                        var b = Brass * (x == 1 ? 1.1f : 0.7f);
                        b.a = 1f;
                        return b;
                    }
                    var glass = new Color(0.14f, 0.2f, 0.24f, 0.6f);
                    if (x == 3)
                    {
                        glass = new Color(0.7f, 0.82f, 0.85f, 0.45f);
                    }
                    return glass;
                }
            }
            return Color.magenta;
        }

        /// <summary>Brass-framed glass case for a hotbar slot.</summary>
        public static Sprite Slot(bool selected)
        {
            return Make(selected ? "slot_selected" : "slot", 24, 24, Vector4.zero, (x, y) =>
            {
                int edge = Mathf.Min(Mathf.Min(x, 23 - x), Mathf.Min(y, 23 - y));
                if (edge == 0)
                {
                    return new Color(0.12f, 0.08f, 0.05f, 1f);
                }
                if (edge <= 2)
                {
                    var brass = selected ? new Color(1f, 0.82f, 0.48f) : Brass;
                    bool lit = y <= 2 || x <= 2;
                    brass *= lit ? 1.12f : 0.72f;
                    if ((x == 3 || x == 20) && (y == 3 || y == 20))
                    {
                        brass *= 1.3f;
                    }
                    brass.a = 1f;
                    return brass;
                }
                if (edge == 3)
                {
                    return new Color(0.2f, 0.14f, 0.08f, 0.95f);
                }
                // Glass: dark, cool and slightly transparent, with a diagonal highlight streak.
                var glass = new Color(0.16f, 0.22f, 0.24f, selected ? 0.72f : 0.6f);
                if (x - y > -2 && x - y < 2 && y < 12)
                {
                    glass = Color.Lerp(glass, new Color(0.8f, 0.9f, 0.9f, 0.7f), 0.35f);
                }
                return glass;
            });
        }

        public static Sprite Solid => Make("solid", 4, 4, Vector4.zero, (x, y) => Color.white);

        /// <summary>A small four-point star used to mark the summit on the compass.</summary>
        public static Sprite Star => Make("star", 9, 9, Vector4.zero, (x, y) =>
        {
            int dx = Mathf.Abs(x - 4);
            int dy = Mathf.Abs(y - 4);
            if ((dx == 0 && dy <= 4) || (dy == 0 && dx <= 4) || (dx <= 1 && dy <= 1))
            {
                return dx + dy <= 1 ? new Color(1f, 0.95f, 0.8f) : Ember;
            }
            return Color.clear;
        });

        /// <summary>Isometric icon of a block, painted from its actual face textures.</summary>
        public static Sprite Icon(BlockType type)
        {
            if (Icons.TryGetValue(type, out var s))
            {
                return s;
            }
            ref readonly BlockDef def = ref Blocks.Get(type);
            const int size = 26;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "icon_" + type };
            var pixels = new Color32[size * size];
            bool flat = def.Shape == BlockShape.Cross;
            var top = BlockTextureFactory.GetLayerPixels(def.Top);
            var side = BlockTextureFactory.GetLayerPixels(def.Side);
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    Color32 c = new Color32(0, 0, 0, 0);
                    float fx = px + 0.5f;
                    float fy = py + 0.5f;
                    if (flat)
                    {
                        int tx = Mathf.Clamp((int)((fx - 3f) / 20f * 16f), 0, 15);
                        int ty = Mathf.Clamp(15 - (int)((fy - 3f) / 20f * 16f), 0, 15);
                        if (fx >= 3f && fx < 23f && fy >= 3f && fy < 23f)
                        {
                            c = top[ty * 16 + tx];
                            c.a = c.a > 127 ? (byte)255 : (byte)0;
                        }
                    }
                    else
                    {
                        // Top face: diamond from L(1,7) with axes (12,-6) and (12,6).
                        if (Solve(fx - 1f, fy - 7f, 12f, -6f, 12f, 6f, out float u, out float v))
                        {
                            c = Sample(top, u, 1f - v, 1f);
                        }
                        else if (Solve(fx - 1f, fy - 7f, 12f, 6f, 0f, 12f, out u, out v))
                        {
                            c = Sample(side, u, 1f - v, 0.78f);
                        }
                        else if (Solve(fx - 13f, fy - 13f, 12f, -6f, 0f, 12f, out u, out v))
                        {
                            c = Sample(side, u, 1f - v, 0.6f);
                        }
                    }
                    pixels[(size - 1 - py) * size + px] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Icons[type] = s;
            return s;
        }

        private static bool Solve(float px, float py, float ax, float ay, float bx, float by, out float u, out float v)
        {
            float det = ax * by - ay * bx;
            u = (px * by - py * bx) / det;
            v = (ax * py - ay * px) / det;
            return u >= 0f && u < 1f && v >= 0f && v < 1f;
        }

        private static Color32 Sample(Color32[] tex, float u, float v, float shade)
        {
            int x = Mathf.Clamp((int)(u * 16f), 0, 15);
            int y = Mathf.Clamp((int)(v * 16f), 0, 15);
            Color c = tex[y * 16 + x];
            bool glow = c.a > 0.3f;
            c = new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
            if (glow)
            {
                c = Color.Lerp(c, Color.white, 0.15f);
            }
            return c;
        }
    }
}
