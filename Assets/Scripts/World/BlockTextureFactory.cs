using Dawnreach.Core;
using UnityEngine;

namespace Dawnreach.World
{
    /// <summary>Paints every block texture as 16x16 pixel art in code and packs them into a texture array.</summary>
    public static class BlockTextureFactory
    {
        public const int Size = 16;

        private static Color32[] pixels;
        private static int seed;

        public static Texture2DArray Build()
        {
            var array = new Texture2DArray(Size, Size, TextureLayer.Count, TextureFormat.RGBA32, true, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 4,
                name = "BlockTextures"
            };
            for (int layer = 0; layer < TextureLayer.Count; layer++)
            {
                array.SetPixels32(Paint(layer), layer, 0);
            }
            array.Apply(true, true);
            return array;
        }

        /// <summary>Returns the pixels of one layer. Also used for hotbar icons.</summary>
        public static Color32[] Paint(int layer)
        {
            pixels = new Color32[Size * Size];
            seed = 1000 + layer * 7919;
            switch (layer)
            {
                case TextureLayer.GrassTop: PaintGrassTop(); break;
                case TextureLayer.GrassSide: PaintGrassSide(); break;
                case TextureLayer.Dirt: PaintDirt(); break;
                case TextureLayer.Stone: PaintStone(new Color32(128, 126, 122, 255), 0.16f); break;
                case TextureLayer.Sandstone: PaintStrata(new Color32(206, 156, 96, 255), new Color32(176, 122, 70, 255)); break;
                case TextureLayer.SandstoneTop: PaintSpeckled(new Color32(204, 158, 100, 255), 0.12f); break;
                case TextureLayer.Slate: PaintSlate(); break;
                case TextureLayer.Clay: PaintStrata(new Color32(170, 96, 70, 255), new Color32(146, 78, 58, 255)); break;
                case TextureLayer.LogSide: PaintLogSide(); break;
                case TextureLayer.LogTop: PaintLogTop(); break;
                case TextureLayer.Leaves: PaintLeaves(); break;
                case TextureLayer.Planks: PaintPlanks(); break;
                case TextureLayer.Water: PaintWater(); break;
                case TextureLayer.CrystalTeal: PaintCrystal(new Color32(40, 190, 180, 255), new Color32(130, 245, 225, 255)); break;
                case TextureLayer.CrystalAmber: PaintCrystal(new Color32(226, 128, 34, 255), new Color32(255, 200, 110, 255)); break;
                case TextureLayer.Brick: PaintBrick(); break;
                case TextureLayer.BrickTop: PaintBrickTop(); break;
                case TextureLayer.Gold: PaintBrass(); break;
                case TextureLayer.Lantern: PaintLantern(); break;
                case TextureLayer.MossStone: PaintMossStone(); break;
                case TextureLayer.FlowerRed: PaintFlower(new Color32(214, 58, 46, 255), new Color32(250, 210, 90, 255)); break;
                case TextureLayer.FlowerYellow: PaintFlower(new Color32(246, 206, 70, 255), new Color32(200, 110, 40, 255)); break;
                case TextureLayer.TallGrass: PaintTallGrass(); break;
                case TextureLayer.Vines: PaintVines(); break;
                case TextureLayer.Beacon: PaintBeacon(); break;
                case TextureLayer.White: PaintSpeckled(new Color32(236, 236, 236, 255), 0.05f); break;
                default:
                    if (layer >= TextureLayer.CrackFirst && layer < TextureLayer.CrackFirst + TextureLayer.CrackCount)
                    {
                        PaintCrack(layer - TextureLayer.CrackFirst);
                    }
                    break;
            }
            return pixels;
        }

        // ---------- helpers ----------

        private static float Rand(int x, int y, int salt = 0) => Noise.Hash01(x, y, salt, seed);

        private static float Clump(int x, int y, float scale, int salt = 0)
        {
            // Tileable value noise: wrap the lattice so textures repeat without seams.
            float fx = x / scale;
            float fy = y / scale;
            int period = Mathf.Max(1, Mathf.RoundToInt(Size / scale));
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0;
            float ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Noise.Hash01(Wrap(x0, period), Wrap(y0, period), salt + 77, seed);
            float b = Noise.Hash01(Wrap(x0 + 1, period), Wrap(y0, period), salt + 77, seed);
            float c = Noise.Hash01(Wrap(x0, period), Wrap(y0 + 1, period), salt + 77, seed);
            float d = Noise.Hash01(Wrap(x0 + 1, period), Wrap(y0 + 1, period), salt + 77, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static int Wrap(int v, int period) => ((v % period) + period) % period;

        private static Color32 Shade(Color32 c, float amount)
        {
            float f = 1f + amount;
            return new Color32(
                (byte)Mathf.Clamp(c.r * f, 0, 255),
                (byte)Mathf.Clamp(c.g * f, 0, 255),
                (byte)Mathf.Clamp(c.b * f, 0, 255),
                c.a);
        }

        private static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);

        // Row 0 is the bottom of the texture in Unity, so callers think in "top = Size-1".
        private static void Set(int x, int y, Color32 c) => pixels[y * Size + x] = c;
        private static Color32 Get(int x, int y) => pixels[y * Size + x];

        // ---------- painters ----------

        private static void PaintSpeckled(Color32 baseColor, float variation)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float n = (Clump(x, y, 4f) - 0.5f) * variation * 1.4f + (Rand(x, y) - 0.5f) * variation;
                    Set(x, y, Shade(baseColor, n));
                }
            }
        }

        private static void PaintGrassTop()
        {
            var dark = new Color32(74, 112, 46, 255);
            var mid = new Color32(98, 140, 58, 255);
            var light = new Color32(130, 168, 70, 255);
            var warm = new Color32(150, 170, 72, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float clump = Clump(x, y, 5f);
                    float r = Rand(x, y);
                    Color32 c = clump < 0.38f ? dark : (clump < 0.66f ? mid : light);
                    if (r > 0.9f) c = Shade(c, 0.12f);
                    else if (r < 0.1f) c = Shade(c, -0.12f);
                    if (r > 0.985f) c = warm;
                    Set(x, y, c);
                }
            }
        }

        private static void PaintDirt()
        {
            var a = new Color32(116, 82, 56, 255);
            var b = new Color32(98, 68, 46, 255);
            var c = new Color32(136, 100, 68, 255);
            var pebble = new Color32(150, 138, 120, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float clump = Clump(x, y, 4f);
                    float r = Rand(x, y);
                    Color32 col = clump < 0.4f ? b : (clump < 0.72f ? a : c);
                    if (r > 0.93f) col = Shade(col, -0.15f);
                    if (r < 0.025f) col = pebble;
                    Set(x, y, col);
                }
            }
        }

        private static void PaintGrassSide()
        {
            PaintDirt();
            var dark = new Color32(74, 112, 46, 255);
            var mid = new Color32(100, 142, 58, 255);
            for (int x = 0; x < Size; x++)
            {
                int depth = 3 + (int)(Rand(x, 0, 5) * 3f);
                if (x % 4 == 1 && Rand(x, 1, 6) > 0.5f) depth += 2;
                for (int k = 0; k < depth; k++)
                {
                    int y = Size - 1 - k;
                    Color32 c = k == depth - 1 ? Shade(dark, -0.1f) : (Rand(x, y, 9) > 0.5f ? mid : dark);
                    if (k == 0) c = Shade(mid, 0.12f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintStone(Color32 baseColor, float variation)
        {
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float clump = Clump(x, y, 4f);
                    float r = Rand(x, y);
                    float n = (clump - 0.5f) * variation * 1.6f + (r - 0.5f) * variation * 0.6f;
                    Set(x, y, Shade(baseColor, n));
                }
            }
            // A few hairline cracks give it a chiselled look.
            for (int crack = 0; crack < 3; crack++)
            {
                int x = (int)(Rand(crack, 3, 11) * Size);
                int y = (int)(Rand(crack, 4, 11) * Size);
                int length = 3 + (int)(Rand(crack, 5, 11) * 4);
                for (int i = 0; i < length; i++)
                {
                    Set(Wrap(x, Size), Wrap(y, Size), Shade(baseColor, -0.28f));
                    if (Rand(crack, i, 13) > 0.5f) x++; else y--;
                }
            }
        }

        private static void PaintStrata(Color32 light, Color32 dark)
        {
            for (int y = 0; y < Size; y++)
            {
                float band = Mathf.Sin(y * 0.9f + Clump(0, y, 8f) * 2f);
                for (int x = 0; x < Size; x++)
                {
                    float wobble = Clump(x, y, 4f, 3) - 0.5f;
                    Color32 c = band + wobble > 0.15f ? light : dark;
                    c = Shade(c, (Rand(x, y) - 0.5f) * 0.12f);
                    if (y % 5 == 0 && Rand(x, y, 2) > 0.3f) c = Shade(c, -0.14f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintSlate()
        {
            var baseColor = new Color32(74, 78, 90, 255);
            for (int y = 0; y < Size; y++)
            {
                float rowShade = (Rand(0, y, 4) - 0.5f) * 0.2f;
                for (int x = 0; x < Size; x++)
                {
                    float r = Rand(x, y);
                    Color32 c = Shade(baseColor, rowShade + (r - 0.5f) * 0.1f);
                    if (y % 4 == 3 && Rand(x, y, 7) > 0.2f) c = Shade(baseColor, -0.3f);
                    if (y % 4 == 0) c = Shade(c, 0.1f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintLogSide()
        {
            var bark = new Color32(92, 66, 44, 255);
            for (int x = 0; x < Size; x++)
            {
                float column = Rand(x, 0, 3);
                for (int y = 0; y < Size; y++)
                {
                    Color32 c = Shade(bark, (column - 0.5f) * 0.3f + (Rand(x, y) - 0.5f) * 0.1f);
                    if (x % 4 == 0 && Rand(x, y / 3, 5) > 0.3f) c = Shade(bark, -0.32f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintLogTop()
        {
            var wood = new Color32(176, 138, 90, 255);
            var ring = new Color32(140, 104, 64, 255);
            var bark = new Color32(88, 62, 42, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - 7.5f;
                    float dy = y - 7.5f;
                    float d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    Color32 c = ((int)d % 3 == 0) ? ring : wood;
                    if (d > 6.6f) c = bark;
                    Set(x, y, Shade(c, (Rand(x, y) - 0.5f) * 0.1f));
                }
            }
        }

        private static void PaintLeaves()
        {
            var dark = new Color32(52, 90, 40, 255);
            var mid = new Color32(72, 116, 48, 255);
            var light = new Color32(102, 144, 58, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float clump = Clump(x, y, 3f);
                    float r = Rand(x, y);
                    Color32 c = clump < 0.4f ? dark : (clump < 0.7f ? mid : light);
                    if (r > 0.9f) c = Shade(c, 0.15f);
                    // Holes let light and sky through the canopy.
                    if (clump < 0.2f && r > 0.55f) c.a = 0;
                    Set(x, y, c);
                }
            }
        }

        private static void PaintPlanks()
        {
            var wood = new Color32(170, 126, 80, 255);
            for (int y = 0; y < Size; y++)
            {
                int board = y / 4;
                float boardShade = (Rand(board, 0, 3) - 0.5f) * 0.18f;
                for (int x = 0; x < Size; x++)
                {
                    float grain = Mathf.Sin((x + board * 5) * 0.8f + Clump(x, y, 4f) * 3f) * 0.06f;
                    Color32 c = Shade(wood, boardShade + grain + (Rand(x, y) - 0.5f) * 0.06f);
                    if (y % 4 == 0) c = Shade(wood, -0.38f);
                    int seam = (board % 2 == 0) ? 5 : 11;
                    if (x == seam) c = Shade(wood, -0.3f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintWater()
        {
            var deep = new Color32(60, 128, 156, 200);
            var mid = new Color32(86, 160, 184, 200);
            var foam = new Color32(200, 236, 240, 220);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float wave = Clump(x, y, 4f) + Mathf.Sin((x + y * 0.5f) * 0.8f) * 0.15f;
                    Color32 c = wave < 0.45f ? deep : mid;
                    if (wave > 0.78f) c = foam;
                    Set(x, y, c);
                }
            }
        }

        private static void PaintCrystal(Color32 core, Color32 highlight)
        {
            var rock = new Color32(46, 44, 52, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Set(x, y, Shade(rock, (Rand(x, y) - 0.5f) * 0.2f));
                }
            }
            // Diagonal shards grow out of the rock.
            for (int shard = 0; shard < 5; shard++)
            {
                int x0 = 1 + (int)(Rand(shard, 1, 21) * 13);
                int y0 = (int)(Rand(shard, 2, 21) * 6);
                int length = 6 + (int)(Rand(shard, 3, 21) * 8);
                int lean = Rand(shard, 4, 21) > 0.5f ? 1 : -1;
                for (int i = 0; i < length; i++)
                {
                    int x = Wrap(x0 + (i / 3) * lean, Size);
                    int y = Wrap(y0 + i, Size);
                    float t = i / (float)length;
                    Set(x, y, Mix(core, highlight, t * 0.7f));
                    Set(Wrap(x + 1, Size), y, Shade(core, -0.25f));
                    if (i % 4 == 0) Set(Wrap(x - 1, Size), y, Shade(core, -0.1f));
                }
            }
        }

        private static void PaintBrick()
        {
            var stone = new Color32(208, 198, 180, 255);
            var mortar = new Color32(150, 140, 126, 255);
            for (int y = 0; y < Size; y++)
            {
                int row = y / 4;
                int offset = (row % 2) * 4;
                for (int x = 0; x < Size; x++)
                {
                    int brick = (x + offset) / 8;
                    float brickShade = (Rand(brick, row, 3) - 0.5f) * 0.14f;
                    Color32 c = Shade(stone, brickShade + (Rand(x, y) - 0.5f) * 0.08f);
                    if (y % 4 == 0 || (x + offset) % 8 == 0) c = mortar;
                    if (y % 4 == 3 && (x + offset) % 8 != 0) c = Shade(c, 0.07f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintBrickTop()
        {
            var stone = new Color32(200, 190, 172, 255);
            var mortar = new Color32(150, 140, 126, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Color32 c = Shade(stone, (Clump(x, y, 4f) - 0.5f) * 0.12f + (Rand(x, y) - 0.5f) * 0.06f);
                    if (x == 0 || y == 0 || x == 8) c = mortar;
                    Set(x, y, c);
                }
            }
        }

        private static void PaintBrass()
        {
            var brass = new Color32(204, 156, 72, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    Color32 c = Shade(brass, (Clump(x, y, 5f) - 0.5f) * 0.25f);
                    bool border = x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
                    if (border) c = Shade(brass, -0.35f);
                    if ((x == 2 || x == 13) && (y == 2 || y == 13)) c = new Color32(250, 214, 140, 255);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintLantern()
        {
            var frame = new Color32(70, 50, 36, 255);
            var glow = new Color32(255, 196, 110, 255);
            var hot = new Color32(255, 236, 190, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = Mathf.Abs(x - 7.5f);
                    float dy = Mathf.Abs(y - 7.5f);
                    Color32 c = Mix(glow, hot, Mathf.Clamp01(1f - (dx + dy) / 8f));
                    if (x <= 1 || x >= 14 || y <= 1 || y >= 14) c = frame;
                    if (x == 7 || x == 8) c = Mix(c, frame, 0.6f);
                    Set(x, y, c);
                }
            }
        }

        private static void PaintMossStone()
        {
            PaintStone(new Color32(118, 120, 112, 255), 0.16f);
            var moss = new Color32(88, 116, 56, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float m = Clump(x, y, 4f, 9) + (y / (float)Size) * 0.35f;
                    if (m > 0.72f) Set(x, y, Shade(moss, (Rand(x, y, 3) - 0.5f) * 0.25f));
                }
            }
        }

        private static void Clear()
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
        }

        private static void PaintFlower(Color32 petal, Color32 centre)
        {
            Clear();
            var stem = new Color32(70, 120, 48, 255);
            for (int y = 0; y < 9; y++) Set(7, y, stem);
            Set(6, 3, stem); Set(5, 4, stem); Set(8, 5, stem); Set(9, 6, stem);
            int cy = 11;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) > 3) continue;
                    Set(7 + dx, cy + dy, Shade(petal, (Rand(dx, dy) - 0.5f) * 0.2f));
                }
            }
            Set(7, cy, centre);
        }

        private static void PaintTallGrass()
        {
            Clear();
            var dark = new Color32(72, 112, 44, 255);
            var light = new Color32(118, 160, 64, 255);
            for (int blade = 0; blade < 7; blade++)
            {
                int x = 1 + blade * 2 + (Rand(blade, 0) > 0.5f ? 1 : 0);
                int height = 6 + (int)(Rand(blade, 1) * 9);
                float lean = (Rand(blade, 2) - 0.5f) * 0.5f;
                for (int y = 0; y < height; y++)
                {
                    int px = Mathf.Clamp(x + Mathf.RoundToInt(lean * y), 0, Size - 1);
                    Set(px, y, y > height - 4 ? light : dark);
                }
            }
        }

        private static void PaintVines()
        {
            Clear();
            var stem = new Color32(60, 96, 42, 255);
            var leaf = new Color32(90, 132, 56, 255);
            for (int strand = 0; strand < 4; strand++)
            {
                int x = 2 + strand * 4;
                for (int y = 0; y < Size; y++)
                {
                    int px = Wrap(x + (int)(Mathf.Sin(y * 0.6f + strand) * 1.2f), Size);
                    Set(px, y, stem);
                    if (Rand(strand, y) > 0.6f) Set(Wrap(px + 1, Size), y, leaf);
                }
            }
        }

        private static void PaintBeacon()
        {
            var brass = new Color32(196, 148, 66, 255);
            var glass = new Color32(255, 232, 180, 255);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    bool frame = x <= 2 || x >= 13 || y <= 2 || y >= 13;
                    Color32 c = frame ? Shade(brass, (Rand(x, y) - 0.5f) * 0.2f) : Shade(glass, -((Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f)) * 0.03f));
                    Set(x, y, c);
                }
            }
        }

        private static void PaintCrack(int stage)
        {
            Clear();
            var crack = new Color32(20, 16, 14, 200);
            int lines = 2 + stage * 2;
            for (int line = 0; line < lines; line++)
            {
                int x = 8;
                int y = 8;
                int length = 3 + stage * 2;
                float angle = line * 2.4f;
                for (int i = 0; i < length; i++)
                {
                    x = Mathf.Clamp(x + Mathf.RoundToInt(Mathf.Cos(angle + Rand(line, i) - 0.5f)), 0, Size - 1);
                    y = Mathf.Clamp(y + Mathf.RoundToInt(Mathf.Sin(angle + Rand(line, i, 1) - 0.5f)), 0, Size - 1);
                    Set(x, y, crack);
                }
            }
        }
    }
}
