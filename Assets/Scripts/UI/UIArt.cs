using Dawnreach.Core;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.UI
{
    /// <summary>
    /// Pixel-art interface pieces painted in code: parchment, brass, glass and carved stone,
    /// matching the concept art's materials. One texel is drawn as 3x3 canvas units.
    /// </summary>
    public static class UIArt
    {
        public const float TexelSize = 3f;

        public static readonly Color32 Ink = new Color32(58, 40, 26, 255);
        public static readonly Color32 InkSoft = new Color32(104, 78, 52, 255);
        public static readonly Color32 Paper = new Color32(240, 224, 186, 255);
        public static readonly Color32 BrassLight = new Color32(246, 206, 128, 255);
        public static readonly Color32 Brass = new Color32(204, 152, 70, 255);
        public static readonly Color32 BrassDark = new Color32(120, 80, 38, 255);
        public static readonly Color32 Cream = new Color32(255, 240, 214, 255);

        private static Texture2D NewTexture(int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };
            t.SetPixels32(new Color32[w * h]);
            return t;
        }

        private static Sprite ToSprite(Texture2D t, int border)
        {
            t.Apply(false, false);
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Color32 Shade(Color32 c, float amount)
        {
            float f = 1f + amount;
            return new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), c.a);
        }

        /// <summary>Aged parchment with a ragged, darker edge.</summary>
        public static Sprite Parchment(int seed = 1)
        {
            const int size = 48;
            const int border = 10;
            Texture2D t = NewTexture(size, size, "Parchment");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                float rag = Noise.Hash01(x, y, 0, seed) ;
                if (edge == 0 && rag > 0.45f) continue;
                if (edge == 1 && rag > 0.9f) continue;
                float n = (Noise.Value2D(x * 0.25f, y * 0.25f, seed) - 0.5f) * 0.12f + (Noise.Hash01(x, y, 1, seed) - 0.5f) * 0.05f;
                Color32 c = Shade(Paper, n);
                // Foxing and darker edges where the paper has been handled.
                if (edge < 4) c = Shade(c, -0.07f * (4 - edge));
                if (edge <= 1) c = Shade(new Color32(150, 112, 70, 255), n);
                t.SetPixel(x, y, c);
            }
            return ToSprite(t, border);
        }

        /// <summary>A brass frame with rivets, open in the middle.</summary>
        public static Sprite BrassFrame(bool bright)
        {
            const int size = 28;
            const int border = 6;
            Texture2D t = NewTexture(size, size, "Brass frame");
            Color32 light = bright ? new Color32(255, 230, 160, 255) : BrassLight;
            Color32 mid = bright ? new Color32(232, 180, 90, 255) : Brass;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                if (edge > 3) continue;
                Color32 c = edge == 0 ? BrassDark : (edge == 3 ? BrassDark : mid);
                // Light from the top-left.
                if (edge == 1 && (x < size / 2 || y > size / 2)) c = light;
                if (edge == 2 && y > size - 4) c = light;
                c = Shade(c, (Noise.Hash01(x, y, 3, 9) - 0.5f) * 0.08f);
                t.SetPixel(x, y, c);
            }
            // Rivets in the corners.
            foreach (var p in new[] { new Vector2Int(2, 2), new Vector2Int(size - 3, 2), new Vector2Int(2, size - 3), new Vector2Int(size - 3, size - 3) })
            {
                t.SetPixel(p.x, p.y, light);
                t.SetPixel(p.x + 1, p.y - 1, BrassDark);
            }
            return ToSprite(t, border);
        }

        /// <summary>Dark glass behind a slot: a deep tint with two pixel glints.</summary>
        public static Sprite Glass()
        {
            const int size = 16;
            Texture2D t = NewTexture(size, size, "Glass");
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 c = new Color32(26, 32, 40, 178);
                if (x + (size - 1 - y) < 4 && x != 0) c = new Color32(140, 170, 180, 110);
                t.SetPixel(x, y, c);
            }
            return ToSprite(t, 4);
        }

        /// <summary>A carved stone plaque for buttons. Hover warms it; press sinks it.</summary>
        public static Sprite StonePlaque(int state)
        {
            const int w = 40, h = 20, border = 6;
            Texture2D t = NewTexture(w, h, "Stone plaque " + state);
            Color32 baseColor = state == 1 ? new Color32(150, 134, 112, 255) : new Color32(118, 112, 104, 255);
            if (state == 2) baseColor = new Color32(92, 86, 78, 255);
            Color32 lit = Shade(baseColor, 0.25f);
            Color32 dark = Shade(baseColor, -0.4f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                if (corner) continue;
                Color32 c = Shade(baseColor, (Noise.Value2D(x * 0.4f, y * 0.4f, 21) - 0.5f) * 0.18f + (Noise.Hash01(x, y, 2, 21) - 0.5f) * 0.06f);
                bool topEdge = y >= h - 2, bottomEdge = y <= 1, leftEdge = x <= 1, rightEdge = x >= w - 2;
                if (state == 2)
                {
                    if (topEdge || leftEdge) c = dark;
                    else if (bottomEdge || rightEdge) c = lit;
                }
                else
                {
                    if (topEdge || leftEdge) c = lit;
                    else if (bottomEdge || rightEdge) c = dark;
                }
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) c = new Color32(40, 34, 30, 255);
                t.SetPixel(x, y, c);
            }
            return ToSprite(t, border);
        }

        public static Sprite Solid(Color32 colour)
        {
            Texture2D t = NewTexture(4, 4, "Solid");
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) t.SetPixel(x, y, colour);
            return ToSprite(t, 1);
        }

        public static Sprite Crosshair()
        {
            const int size = 9;
            Texture2D t = NewTexture(size, size, "Crosshair");
            var dark = new Color32(20, 16, 12, 160);
            var light = new Color32(255, 246, 228, 235);
            for (int i = 0; i < size; i++)
            {
                if (i == 4) continue;
                if (Mathf.Abs(i - 4) > 3) continue;
                for (int o = -1; o <= 1; o++)
                {
                    t.SetPixel(i, 4 + o, o == 0 ? light : dark);
                    t.SetPixel(4 + o, i, o == 0 ? light : dark);
                }
            }
            t.SetPixel(4, 4, new Color32(0, 0, 0, 0));
            return ToSprite(t, 0);
        }

        /// <summary>A small brass lantern icon for the compass and the altitude gauge.</summary>
        public static Sprite LanternIcon()
        {
            string[] rows =
            {
                "...##...",
                "..#..#..",
                ".######.",
                ".#oyyo#.",
                ".#yhhy#.",
                ".#yhhy#.",
                ".#oyyo#.",
                ".######.",
                "..####..",
            };
            Texture2D t = NewTexture(8, rows.Length, "Lantern icon");
            for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < 8; x++)
            {
                int y = rows.Length - 1 - r;
                switch (rows[r][x])
                {
                    case '#': t.SetPixel(x, y, BrassDark); break;
                    case 'o': t.SetPixel(x, y, new Color32(236, 150, 60, 255)); break;
                    case 'y': t.SetPixel(x, y, new Color32(255, 206, 110, 255)); break;
                    case 'h': t.SetPixel(x, y, new Color32(255, 246, 210, 255)); break;
                }
            }
            return ToSprite(t, 0);
        }

        public static Sprite Arrow(bool pointRight)
        {
            string[] rows = { "#...", "##..", "###.", "####", "###.", "##..", "#..." };
            Texture2D t = NewTexture(4, rows.Length, "Arrow");
            for (int r = 0; r < rows.Length; r++)
            for (int x = 0; x < 4; x++)
            {
                if (rows[r][pointRight ? x : 3 - x] == '#') t.SetPixel(x, rows.Length - 1 - r, Cream);
            }
            return ToSprite(t, 0);
        }

        /// <summary>Isometric icon of a block, painted from its real textures.</summary>
        public static Sprite BlockIcon(BlockType type)
        {
            const int w = 32, h = 34;
            Texture2D t = NewTexture(w, h, "Icon " + type);
            BlockInfo info = Blocks.Get(type);
            Color32[] top = BlockTextureFactory.Paint(info.TopLayer);
            Color32[] side = BlockTextureFactory.Paint(info.SideLayer);
            for (int py = 0; py < h; py++)
            for (int px = 0; px < w; px++)
            {
                float fx = px + 0.5f, fy = py + 0.5f;
                float a = (fx - 16f) / 14f;
                float b = (fy - 18f) / 7.5f;
                float tx = (a + b) * 0.5f, tz = (b - a) * 0.5f;
                Color32 c = default;
                if (tx >= 0f && tx <= 1f && tz >= 0f && tz <= 1f)
                {
                    c = top[Mathf.Clamp((int)(tz * 16), 0, 15) * 16 + Mathf.Clamp((int)(tx * 16), 0, 15)];
                    c = Shade(c, 0.08f);
                }
                else
                {
                    float z = (16f - fx) / 14f;
                    float yl = (fy - 3f - 7.5f * z) / 15f;
                    float x = (fx - 16f) / 14f;
                    float yr = (fy - 3f - 7.5f * x) / 15f;
                    if (z >= 0f && z <= 1f && yl >= 0f && yl <= 1f)
                    {
                        c = Shade(side[Mathf.Clamp((int)(yl * 16), 0, 15) * 16 + Mathf.Clamp((int)((1f - z) * 16), 0, 15)], -0.3f);
                    }
                    else if (x >= 0f && x <= 1f && yr >= 0f && yr <= 1f)
                    {
                        c = Shade(side[Mathf.Clamp((int)(yr * 16), 0, 15) * 16 + Mathf.Clamp((int)(x * 16), 0, 15)], -0.14f);
                    }
                }
                if (c.a > 0) c.a = 255;
                t.SetPixel(px, py, c);
            }
            // Dark outline for legibility on any background.
            var outlined = t.GetPixels32();
            var result = (Color32[])outlined.Clone();
            for (int py = 0; py < h; py++)
            for (int px = 0; px < w; px++)
            {
                if (outlined[py * w + px].a > 0) continue;
                bool near = false;
                for (int d = 0; d < 4 && !near; d++)
                {
                    int nx = px + (d == 0 ? 1 : d == 1 ? -1 : 0);
                    int ny = py + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && outlined[ny * w + nx].a > 0) near = true;
                }
                if (near) result[py * w + px] = new Color32(24, 18, 14, 220);
            }
            t.SetPixels32(result);
            return ToSprite(t, 0);
        }

        /// <summary>
        /// Display lettering for the title: each font pixel becomes a small sun-lit stone block
        /// with moss settling on the upper edges.
        /// </summary>
        // Bold display letters (two-block strokes) for the title. Rows run top to bottom.
        private static readonly System.Collections.Generic.Dictionary<char, string[]> DisplayGlyphs = new System.Collections.Generic.Dictionary<char, string[]>
        {
            ['D'] = new[] { "#####..", "##..##.", "##...##", "##...##", "##...##", "##...##", "##...##", "##..##.", "#####.." },
            ['a'] = new[] { ".......", ".......", ".......", ".#####.", ".....##", ".######", "##...##", "##...##", ".######" },
            ['w'] = new[] { "........", "........", "........", "##....##", "##....##", "##.##.##", "##.##.##", "########", ".##..##." },
            ['n'] = new[] { ".......", ".......", ".......", "######.", "##...##", "##...##", "##...##", "##...##", "##...##" },
            ['r'] = new[] { "......", "......", "......", "##.###", "####..", "##....", "##....", "##....", "##...." },
            ['e'] = new[] { ".......", ".......", ".......", ".#####.", "##...##", "#######", "##.....", "##...##", ".#####." },
            ['c'] = new[] { ".......", ".......", ".......", ".#####.", "##...##", "##.....", "##.....", "##...##", ".#####." },
            ['h'] = new[] { "##.....", "##.....", "##.....", "######.", "##...##", "##...##", "##...##", "##...##", "##...##" },
        };

        public static Sprite StoneLettering(string text, int blockSize)
        {
            bool allDisplay = true;
            foreach (char c in text) allDisplay &= DisplayGlyphs.ContainsKey(c);
            if (allDisplay) return BuildLettering(BuildDisplayMask(text), blockSize);
            return BuildLettering(BuildFontMask(text), blockSize);
        }

        private static bool[,] BuildDisplayMask(string text)
        {
            int width = -2;
            foreach (char c in text) width += DisplayGlyphs[c][0].Length + 2;
            const int height = 9;
            var mask = new bool[width, height];
            int cursor = 0;
            foreach (char c in text)
            {
                string[] rows = DisplayGlyphs[c];
                for (int r = 0; r < rows.Length; r++)
                for (int x = 0; x < rows[r].Length; x++)
                {
                    if (rows[r][x] == '#') mask[cursor + x, height - 1 - r] = true;
                }
                cursor += rows[0].Length + 2;
            }
            return mask;
        }

        private static bool[,] BuildFontMask(string text)
        {
            // Letters are drawn bold (each stroke two blocks wide) with wider spacing to match.
            int fontW = 0;
            foreach (char c in text)
            {
                PixelFont.TryGetGlyph(c, out _, out int glyphWidth);
                fontW += glyphWidth + 3;
            }
            int fontH = PixelFont.CellHeight;
            var mask = new bool[fontW, fontH];
            Texture2D atlas = PixelFont.Atlas;
            int cursor = 0;
            foreach (char c in text)
            {
                if (PixelFont.TryGetGlyph(c, out Rect uv, out int gw))
                {
                    int ox = Mathf.RoundToInt(uv.xMin * atlas.width);
                    int oy = Mathf.RoundToInt(uv.yMin * atlas.height);
                    for (int y = 0; y < fontH; y++)
                    for (int x = 0; x < gw; x++)
                    {
                        if (atlas.GetPixel(ox + x, oy + y).a > 0.5f)
                        {
                            mask[cursor + x, y] = true;
                            mask[cursor + x + 1, y] = true;
                        }
                    }
                }
                cursor += gw + 3;
            }
            return mask;
        }

        private static Sprite BuildLettering(bool[,] mask, int blockSize)
        {
            int fontW = mask.GetLength(0);
            int fontH = mask.GetLength(1);

            int pad = 2;
            int w = (fontW + pad * 2) * blockSize;
            int h = (fontH + pad * 2) * blockSize;
            Texture2D t = NewTexture(w, h, "Title lettering");
            var stone = new Color32(214, 200, 176, 255);
            var stoneDark = new Color32(150, 136, 118, 255);
            var moss = new Color32(112, 146, 72, 255);
            var shadow = new Color32(30, 22, 30, 150);

            // Cast shadow first, offset down-right.
            for (int fy = 0; fy < fontH; fy++)
            for (int fx = 0; fx < fontW; fx++)
            {
                if (!mask[fx, fy]) continue;
                int bx = (fx + pad) * blockSize + blockSize / 2;
                int by = (fy + pad) * blockSize - blockSize / 2;
                for (int y = 0; y < blockSize; y++)
                for (int x = 0; x < blockSize; x++)
                {
                    if (bx + x < w && by + y >= 0) t.SetPixel(bx + x, by + y, shadow);
                }
            }

            for (int fy = 0; fy < fontH; fy++)
            for (int fx = 0; fx < fontW; fx++)
            {
                if (!mask[fx, fy]) continue;
                bool openAbove = fy + 1 >= fontH || !mask[fx, fy + 1];
                bool openLeft = fx == 0 || !mask[fx - 1, fy];
                bool openBelow = fy == 0 || !mask[fx, fy - 1];
                bool openRight = fx + 1 >= fontW || !mask[fx + 1, fy];
                float warm = fx / (float)fontW;
                for (int y = 0; y < blockSize; y++)
                for (int x = 0; x < blockSize; x++)
                {
                    float n = (Noise.Hash01(fx * blockSize + x, fy * blockSize + y, 4, 88) - 0.5f) * 0.12f;
                    Color32 c = Color32.Lerp(stone, new Color32(232, 196, 150, 255), warm * 0.6f);
                    c = Shade(c, n);
                    if (openAbove && y == blockSize - 1) c = Shade(c, 0.18f);
                    if (openLeft && x == 0) c = Shade(c, 0.1f);
                    if (openBelow && y == 0) c = stoneDark;
                    if (openRight && x == blockSize - 1) c = Shade(stoneDark, 0.05f);
                    // Mortar lines between blocks keep the "built from blocks" read.
                    if (!openBelow && y == 0) c = Shade(c, -0.12f);
                    if (openAbove && y >= blockSize - 2 && Noise.Hash01(fx, fy, x, 5) > 0.45f) c = Shade(moss, n);
                    t.SetPixel((fx + pad) * blockSize + x, (fy + pad) * blockSize + y, c);
                }
            }
            return ToSprite(t, 0);
        }

        /// <summary>Opaque on the left, stepping down to clear on the right, in pixel-sized bands.</summary>
        public static Sprite HorizontalFade(Color32 colour)
        {
            const int w = 32;
            Texture2D t = NewTexture(w, 2, "Fade");
            for (int x = 0; x < w; x++)
            {
                float a = 1f - Mathf.Floor(x / 4f) / (w / 4f);
                var c = colour;
                c.a = (byte)(colour.a * a * a);
                t.SetPixel(x, 0, c);
                t.SetPixel(x, 1, c);
            }
            t.Apply(false, false);
            t.filterMode = FilterMode.Bilinear;
            return Sprite.Create(t, new Rect(0, 0, w, 2), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A keycap drawn as a small stone block, for the controls card.</summary>
        public static Sprite Keycap(int widthTexels)
        {
            int w = widthTexels, h = 12;
            Texture2D t = NewTexture(w, h, "Keycap");
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                if (corner) continue;
                Color32 c = new Color32(92, 84, 76, 255);
                if (y >= 2) c = new Color32(150, 140, 126, 255);
                if (y >= h - 2) c = new Color32(176, 166, 150, 255);
                if (x == 0 || x == w - 1 || y == 0 || y == h - 1) c = new Color32(46, 38, 32, 255);
                t.SetPixel(x, y, c);
            }
            return ToSprite(t, 3);
        }
    }
}
