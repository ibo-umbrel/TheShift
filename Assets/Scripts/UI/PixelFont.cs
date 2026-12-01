using System.Collections.Generic;
using UnityEngine;

namespace Dawnreach.UI
{
    /// <summary>
    /// The game's own text face: hand-drawn 5x7 glyphs (with descenders), rendered into a texture atlas.
    /// No font files are used anywhere in the game.
    /// </summary>
    public static class PixelFont
    {
        public const int GlyphWidth = 5;
        public const int CellHeight = 10;   // 2 rows of ascender room above caps is folded in; baseline at row 2.
        public const int Baseline = 2;
        private const int AtlasColumns = 16;
        private const int CellPadding = 1;

        private static readonly Dictionary<char, string[]> glyphs = new Dictionary<char, string[]>();
        private static readonly Dictionary<char, Rect> uvRects = new Dictionary<char, Rect>();
        private static readonly Dictionary<char, int> widths = new Dictionary<char, int>();
        private static Texture2D atlas;

        public static Texture2D Atlas
        {
            get
            {
                if (atlas == null) Build();
                return atlas;
            }
        }

        public static bool TryGetGlyph(char c, out Rect uv, out int width)
        {
            if (atlas == null) Build();
            if (uvRects.TryGetValue(c, out uv))
            {
                width = widths[c];
                return true;
            }
            width = 3;
            return false;
        }

        /// <summary>Width in font pixels, including 1px letter spacing.</summary>
        public static int MeasureWidth(string text)
        {
            if (atlas == null) Build();
            int width = 0;
            foreach (char c in text)
            {
                width += (widths.TryGetValue(c, out int w) ? w : 3) + 1;
            }
            return Mathf.Max(0, width - 1);
        }

        private static void Define(char c, params string[] rows)
        {
            glyphs[c] = rows;
        }

        private static void DefineGlyphs()
        {
            // Rows top to bottom. Caps and tall letters use 7 rows; descenders add 2 rows below.
            Define('A', ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#");
            Define('B', "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####.");
            Define('C', ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###.");
            Define('D', "###..", "#..#.", "#...#", "#...#", "#...#", "#..#.", "###..");
            Define('E', "#####", "#....", "#....", "####.", "#....", "#....", "#####");
            Define('F', "#####", "#....", "#....", "####.", "#....", "#....", "#....");
            Define('G', ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####");
            Define('H', "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#");
            Define('I', "###", ".#.", ".#.", ".#.", ".#.", ".#.", "###");
            Define('J', "..###", "...#.", "...#.", "...#.", "#..#.", "#..#.", ".##..");
            Define('K', "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#");
            Define('L', "#....", "#....", "#....", "#....", "#....", "#....", "#####");
            Define('M', "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#");
            Define('N', "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#");
            Define('O', ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.");
            Define('P', "####.", "#...#", "#...#", "####.", "#....", "#....", "#....");
            Define('Q', ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#");
            Define('R', "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#");
            Define('S', ".####", "#....", "#....", ".###.", "....#", "....#", "####.");
            Define('T', "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#..");
            Define('U', "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###.");
            Define('V', "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#..");
            Define('W', "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#");
            Define('X', "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#");
            Define('Y', "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#..");
            Define('Z', "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####");

            Define('a', ".....", ".....", ".###.", "....#", ".####", "#...#", ".####");
            Define('b', "#....", "#....", "####.", "#...#", "#...#", "#...#", "####.");
            Define('c', ".....", ".....", ".###.", "#....", "#....", "#....", ".###.");
            Define('d', "....#", "....#", ".####", "#...#", "#...#", "#...#", ".####");
            Define('e', ".....", ".....", ".###.", "#...#", "#####", "#....", ".###.");
            Define('f', "..##", ".#..", "####", ".#..", ".#..", ".#..", ".#..");
            Define('g', ".....", ".....", ".####", "#...#", "#...#", "#...#", ".####", "....#", ".###.");
            Define('h', "#....", "#....", "####.", "#...#", "#...#", "#...#", "#...#");
            Define('i', ".#", "..", "##", ".#", ".#", ".#", ".#");
            Define('j', "..#", "...", ".##", "..#", "..#", "..#", "..#", "#.#", ".#.");
            Define('k', "#...", "#...", "#..#", "#.#.", "##..", "#.#.", "#..#");
            Define('l', "##", ".#", ".#", ".#", ".#", ".#", ".#");
            Define('m', ".....", ".....", "##.#.", "#.#.#", "#.#.#", "#.#.#", "#...#");
            Define('n', ".....", ".....", "####.", "#...#", "#...#", "#...#", "#...#");
            Define('o', ".....", ".....", ".###.", "#...#", "#...#", "#...#", ".###.");
            Define('p', ".....", ".....", "####.", "#...#", "#...#", "#...#", "####.", "#....", "#....");
            Define('q', ".....", ".....", ".####", "#...#", "#...#", "#...#", ".####", "....#", "....#");
            Define('r', "....", "....", "#.##", "##..", "#...", "#...", "#...");
            Define('s', ".....", ".....", ".####", "#....", ".###.", "....#", "####.");
            Define('t', ".#..", ".#..", "####", ".#..", ".#..", ".#..", "..##");
            Define('u', ".....", ".....", "#...#", "#...#", "#...#", "#...#", ".####");
            Define('v', ".....", ".....", "#...#", "#...#", "#...#", ".#.#.", "..#..");
            Define('w', ".....", ".....", "#...#", "#...#", "#.#.#", "#.#.#", ".#.#.");
            Define('x', ".....", ".....", "#...#", ".#.#.", "..#..", ".#.#.", "#...#");
            Define('y', ".....", ".....", "#...#", "#...#", "#...#", "#...#", ".####", "....#", ".###.");
            Define('z', ".....", ".....", "#####", "...#.", "..#..", ".#...", "#####");

            Define('0', ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###.");
            Define('1', "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###.");
            Define('2', ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####");
            Define('3', "####.", "....#", "....#", ".###.", "....#", "....#", "####.");
            Define('4', "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#.");
            Define('5', "#####", "#....", "####.", "....#", "....#", "#...#", ".###.");
            Define('6', "..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###.");
            Define('7', "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#...");
            Define('8', ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###.");
            Define('9', ".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##..");

            Define('.', ".", ".", ".", ".", ".", ".", "#");
            Define(',', "..", "..", "..", "..", "..", "..", ".#", "#.");
            Define(':', ".", ".", "#", ".", ".", "#", ".");
            Define(';', "..", "..", ".#", "..", "..", ".#", "#.");
            Define('!', "#", "#", "#", "#", "#", ".", "#");
            Define('?', ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#..");
            Define('\'', "#", "#", ".", ".", ".", ".", ".");
            Define('-', "....", "....", "....", "####", "....", "....", "....");
            Define('+', ".....", "..#..", "..#..", "#####", "..#..", "..#..", ".....");
            Define('/', "....#", "...#.", "...#.", "..#..", ".#...", ".#...", "#....");
            Define('(', ".#", "#.", "#.", "#.", "#.", "#.", ".#");
            Define(')', "#.", ".#", ".#", ".#", ".#", ".#", "#.");
            Define('·', ".", ".", ".", "#", ".", ".", ".");
            Define('×', ".....", ".....", "#...#", ".#.#.", "..#..", ".#.#.", "#...#");
            Define(' ', "...", "...", "...", "...", "...", "...", "...");
            Define('▲', ".....", "..#..", ".###.", "#####", ".....", ".....", ".....");
        }

        private static void Build()
        {
            DefineGlyphs();
            int cellW = GlyphWidth + CellPadding * 2;
            int cellH = CellHeight + CellPadding * 2;
            int rows = Mathf.CeilToInt(glyphs.Count / (float)AtlasColumns);
            int width = Mathf.NextPowerOfTwo(AtlasColumns * cellW);
            int height = Mathf.NextPowerOfTwo(rows * cellH);
            atlas = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "PixelFont"
            };
            var clear = new Color32[width * height];
            atlas.SetPixels32(clear);

            int index = 0;
            foreach (KeyValuePair<char, string[]> pair in glyphs)
            {
                int col = index % AtlasColumns;
                int row = index / AtlasColumns;
                int ox = col * cellW + CellPadding;
                int oy = row * cellH + CellPadding;
                string[] rowsData = pair.Value;
                int glyphWidth = rowsData[0].Length;
                for (int r = 0; r < rowsData.Length; r++)
                {
                    // Row 0 is the top of a cap; the baseline sits Baseline pixels above the cell bottom.
                    int y = oy + Baseline + 6 - r;
                    for (int x = 0; x < rowsData[r].Length; x++)
                    {
                        if (rowsData[r][x] == '#') atlas.SetPixel(ox + x, y, Color.white);
                    }
                }
                uvRects[pair.Key] = new Rect(ox / (float)width, oy / (float)height, glyphWidth / (float)width, CellHeight / (float)height);
                widths[pair.Key] = glyphWidth;
                index++;
            }
            atlas.Apply(false, false);
        }
    }
}
