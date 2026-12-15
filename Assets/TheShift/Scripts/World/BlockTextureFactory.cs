using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// Paints every block texture in code into a texture array. Opaque blocks use alpha as an emission mask;
    /// plants use alpha as coverage.
    /// </summary>
    public static class BlockTextureFactory
    {
        public const int Size = 16;
        public const int CrackStages = 8;

        private static Color32[][] _layerPixels;

        public static Color32[] GetLayerPixels(TexLayer layer)
        {
            return _layerPixels[(int)layer];
        }

        public static Texture2DArray CreateBlockArray()
        {
            int count = (int)TexLayer.Count;
            _layerPixels = new Color32[count][];
            var array = new Texture2DArray(Size, Size, count, TextureFormat.RGBA32, true, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 0,
                name = "BlockTextures"
            };
            for (int i = 0; i < count; i++)
            {
                var pixels = new Color32[Size * Size];
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        pixels[y * Size + x] = Paint((TexLayer)i, x, y);
                    }
                }
                _layerPixels[i] = pixels;
                array.SetPixels32(pixels, i, 0);
            }
            array.Apply(true, false);
            return array;
        }

        public static Texture2DArray CreateCrackArray()
        {
            var array = new Texture2DArray(Size, Size, CrackStages, TextureFormat.RGBA32, true, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "CrackTextures"
            };
            for (int stage = 0; stage < CrackStages; stage++)
            {
                var pixels = new Color32[Size * Size];
                float progress = (stage + 1f) / CrackStages;
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        pixels[y * Size + x] = new Color32(0, 0, 0, 0);
                    }
                }
                // Crack lines walk outward from a few seeds; more and longer lines at later stages.
                int lines = 2 + stage;
                for (int l = 0; l < lines; l++)
                {
                    float px = 3 + Noise.Hash01(l, 0, 1, 77) * 10f;
                    float py = 3 + Noise.Hash01(l, 0, 2, 77) * 10f;
                    float angle = Noise.Hash01(l, 0, 3, 77) * Mathf.PI * 2f;
                    int length = Mathf.RoundToInt(3 + progress * 12f);
                    for (int s = 0; s < length; s++)
                    {
                        int ix = Mathf.FloorToInt(px) & 15;
                        int iy = Mathf.FloorToInt(py) & 15;
                        pixels[iy * Size + ix] = new Color32(20, 16, 14, (byte)(150 + 80 * progress));
                        angle += (Noise.Hash01(l, s, 4, 77) - 0.5f) * 1.4f;
                        px += Mathf.Cos(angle);
                        py += Mathf.Sin(angle);
                    }
                }
                array.SetPixels32(pixels, stage, 0);
            }
            array.Apply(true, false);
            return array;
        }

        // ---- painting helpers ----

        private static float H(int x, int y, int seed)
        {
            return Noise.Hash01(x & 15, y & 15, 0, seed);
        }

        /// <summary>Tileable smooth value noise over the 16px tile.</summary>
        private static float V(int x, int y, int cell, int seed)
        {
            int period = Size / cell;
            float fx = (float)x / cell;
            float fy = (float)y / cell;
            int x0 = Mathf.FloorToInt(fx);
            int y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0;
            float ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Noise.Hash01(((x0 % period) + period) % period, ((y0 % period) + period) % period, 1, seed);
            float b = Noise.Hash01((((x0 + 1) % period) + period) % period, ((y0 % period) + period) % period, 1, seed);
            float c = Noise.Hash01(((x0 % period) + period) % period, (((y0 + 1) % period) + period) % period, 1, seed);
            float d = Noise.Hash01((((x0 + 1) % period) + period) % period, (((y0 + 1) % period) + period) % period, 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static Color Shade(Color c, float amount)
        {
            return new Color(Mathf.Clamp01(c.r * amount), Mathf.Clamp01(c.g * amount), Mathf.Clamp01(c.b * amount), c.a);
        }

        private static Color32 Opaque(Color c, float emission = 0f)
        {
            c.a = emission;
            return c;
        }

        private static readonly Color Clear = new Color(0, 0, 0, 0);

        private static Color32 Paint(TexLayer layer, int x, int y)
        {
            switch (layer)
            {
                case TexLayer.GrassTop: return Opaque(GrassTop(x, y));
                case TexLayer.GrassSide: return Opaque(GrassSide(x, y));
                case TexLayer.Dirt: return Opaque(Dirt(x, y, 11));
                case TexLayer.Stone: return Opaque(Stone(x, y, 21));
                case TexLayer.StrataOchre: return Opaque(Strata(x, y, new Color(0.78f, 0.52f, 0.29f), 31));
                case TexLayer.StrataRust: return Opaque(Strata(x, y, new Color(0.62f, 0.32f, 0.21f), 32));
                case TexLayer.StrataCream: return Opaque(Strata(x, y, new Color(0.87f, 0.77f, 0.6f), 33));
                case TexLayer.DeepRock: return Opaque(DeepRock(x, y));
                case TexLayer.MossStone: return Opaque(MossStone(x, y));
                case TexLayer.Sand: return Opaque(Sand(x, y));
                case TexLayer.LogSide: return Opaque(LogSide(x, y));
                case TexLayer.LogTop: return Opaque(LogTop(x, y));
                case TexLayer.Leaves: return Opaque(Leaves(x, y));
                case TexLayer.Planks: return Opaque(Planks(x, y));
                case TexLayer.Skyglass: return Skyglass(x, y);
                case TexLayer.PaleBrick: return Opaque(PaleBrick(x, y, 61));
                case TexLayer.GildedBrick: return Opaque(GildedBrick(x, y));
                case TexLayer.LanternSide: return LanternSide(x, y);
                case TexLayer.LanternTop: return LanternTop(x, y);
                case TexLayer.TallGrass: return TallGrass(x, y);
                case TexLayer.FlowerRed: return Flower(x, y, new Color(0.86f, 0.2f, 0.16f), new Color(0.25f, 0.08f, 0.06f), 81);
                case TexLayer.FlowerYellow: return Flower(x, y, new Color(0.98f, 0.78f, 0.22f), new Color(0.75f, 0.4f, 0.1f), 82);
                case TexLayer.FlowerWhite: return Flower(x, y, new Color(0.96f, 0.95f, 0.9f), new Color(0.95f, 0.75f, 0.2f), 83);
                case TexLayer.Fern: return Fern(x, y);
                case TexLayer.Vine: return Vine(x, y);
                case TexLayer.BasaltSide: return Opaque(BasaltSide(x, y));
                case TexLayer.BasaltTop: return Opaque(BasaltTop(x, y));
                case TexLayer.Snow: return Opaque(Snow(x, y));
                case TexLayer.PackedIce: return Opaque(PackedIce(x, y));
                case TexLayer.Verdigris: return Opaque(Verdigris(x, y));
                case TexLayer.FrostLanternSide: return FrostLanternSide(x, y);
                case TexLayer.FrostLanternTop: return FrostLanternTop(x, y);
                case TexLayer.Icicle: return Icicle(x, y);
                case TexLayer.BlossomTurfTop: return Opaque(BlossomTurfTop(x, y));
                case TexLayer.BlossomTurfSide: return Opaque(BlossomTurfSide(x, y));
                case TexLayer.Rosestone: return Opaque(Rosestone(x, y));
                case TexLayer.BlossomLogSide: return Opaque(BlossomLogSide(x, y));
                case TexLayer.BlossomLogTop: return Opaque(BlossomLogTop(x, y));
                case TexLayer.BlossomLeaves: return Opaque(BlossomLeaves(x, y));
                case TexLayer.PinkPlaster: return Opaque(Plaster(x, y, new Color(0.94f, 0.68f, 0.74f), 401));
                case TexLayer.LilacPlaster: return Opaque(Plaster(x, y, new Color(0.78f, 0.7f, 0.9f), 402));
                case TexLayer.WhiteTrim: return Opaque(WhiteTrim(x, y));
                case TexLayer.Slate: return Opaque(RoofTiles(x, y, new Color(0.27f, 0.29f, 0.37f), 421));
                case TexLayer.RoseTile: return Opaque(RoofTiles(x, y, new Color(0.84f, 0.43f, 0.5f), 422));
                case TexLayer.Window: return Window(x, y);
                case TexLayer.FlowerPink: return Flower(x, y, new Color(0.98f, 0.52f, 0.72f), new Color(0.98f, 0.86f, 0.4f), 431);
                case TexLayer.FlowerLilac: return Flower(x, y, new Color(0.74f, 0.6f, 0.95f), new Color(0.96f, 0.95f, 0.88f), 432);
                case TexLayer.LakeIce: return Opaque(LakeIce(x, y));
                case TexLayer.SpruceLogSide: return Opaque(SpruceLogSide(x, y));
                case TexLayer.SpruceLogTop: return Opaque(SpruceLogTop(x, y));
                case TexLayer.SpruceLeaves: return Opaque(SpruceLeaves(x, y));
                case TexLayer.Timber: return Opaque(Timber(x, y));
                case TexLayer.RedCloth: return Opaque(Cloth(x, y, new Color(0.76f, 0.1f, 0.12f), 511));
                case TexLayer.GreenCloth: return Opaque(Cloth(x, y, new Color(0.1f, 0.44f, 0.22f), 512));
                case TexLayer.StringLights: return StringLights(x, y);
                case TexLayer.GiftBox: return Opaque(GiftBox(x, y));
                case TexLayer.CandyCane: return Opaque(CandyCane(x, y));
                case TexLayer.Bauble: return Bauble(x, y);
                case TexLayer.StarGold: return StarGold(x, y);
                case TexLayer.ArchRock: return Opaque(ArchRock(x, y));
                case TexLayer.CarvedStone: return Opaque(CarvedStone(x, y));
                case TexLayer.TealTile: return Opaque(TealTile(x, y));
                case TexLayer.Chain: return Chain(x, y);
                case TexLayer.Rope: return Rope(x, y);
                case TexLayer.OrangeTile: return Opaque(RoofTiles(x, y, new Color(0.88f, 0.46f, 0.2f), 701));
                case TexLayer.CreamStone: return Opaque(CreamStone(x, y));
                case TexLayer.Marble: return Opaque(Marble(x, y));
                case TexLayer.Glass: return Glass(x, y);
                case TexLayer.DarkIron: return Opaque(DarkIron(x, y));
                case TexLayer.JungleLeaves: return Opaque(JungleLeaves(x, y));
                default: return new Color32(255, 0, 255, 0);
            }
        }

        private static Color Dirt(int x, int y, int seed)
        {
            var c = new Color(0.43f, 0.29f, 0.19f);
            c = Shade(c, 0.86f + V(x, y, 4, seed) * 0.24f + (H(x, y, seed) - 0.5f) * 0.12f);
            float h = H(x, y, seed + 1);
            if (h > 0.93f)
            {
                c = new Color(0.56f, 0.47f, 0.38f);
            }
            else if (h < 0.07f)
            {
                c = Shade(c, 0.7f);
            }
            return c;
        }

        private static Color GrassTop(int x, int y)
        {
            var c = new Color(0.35f, 0.5f, 0.19f);
            c = Shade(c, 0.85f + V(x, y, 8, 3) * 0.2f + V(x, y, 4, 4) * 0.1f);
            float h = H(x, y, 5);
            if (h > 0.84f)
            {
                c = Shade(new Color(0.45f, 0.61f, 0.24f), 0.95f + H(x, y, 6) * 0.1f);
            }
            else if (h < 0.09f)
            {
                c = new Color(0.29f, 0.43f, 0.16f);
            }
            return c;
        }

        private static Color GrassSide(int x, int y)
        {
            var dirt = Dirt(x, y, 12);
            int depth = 2 + (H(x, 0, 7) > 0.45f ? 1 : 0) + (H(x, 0, 8) > 0.8f ? 2 : 0);
            int fringeStart = Size - depth;
            if (y >= fringeStart)
            {
                return Shade(GrassTop(x, y), 0.9f);
            }
            if (y == fringeStart - 1)
            {
                return Shade(dirt, 0.72f);
            }
            return dirt;
        }

        private static Color Stone(int x, int y, int seed)
        {
            var c = new Color(0.5f, 0.5f, 0.52f);
            c = Shade(c, 0.84f + V(x, y, 8, seed) * 0.18f + V(x, y, 4, seed + 1) * 0.1f + (H(x, y, seed) - 0.5f) * 0.06f);
            // Hairline cracks follow a noise contour.
            float n = V(x, y, 4, seed + 2);
            if (Mathf.Abs(n - 0.5f) < 0.035f)
            {
                c = Shade(c, 0.72f);
            }
            if (H(x, y, seed + 3) > 0.95f)
            {
                c = Shade(c, 1.18f);
            }
            return c;
        }

        private static Color Strata(int x, int y, Color baseColor, int seed)
        {
            float wobble = (V(x, 0, 8, seed) - 0.5f) * 2f;
            float band = Mathf.Sin((y + wobble) * 1.35f + seed);
            var c = Shade(baseColor, 0.9f + band * 0.07f + V(x, y, 4, seed + 1) * 0.1f + (H(x, y, seed) - 0.5f) * 0.07f);
            int line = Mathf.RoundToInt(y + wobble);
            if (line == 5 || line == 11)
            {
                c = Shade(c, 0.78f);
            }
            if (line == 6 || line == 12)
            {
                c = Shade(c, 1.07f);
            }
            if (H(x, y, seed + 2) > 0.96f)
            {
                c = Shade(c, 0.7f);
            }
            return c;
        }

        private static Color DeepRock(int x, int y)
        {
            var c = new Color(0.23f, 0.22f, 0.26f);
            c = Shade(c, 0.85f + V(x, y, 4, 41) * 0.3f);
            float h = H(x, y, 42);
            if (h > 0.9f)
            {
                c = new Color(0.36f, 0.35f, 0.39f);
            }
            else if (h < 0.08f)
            {
                c = Shade(c, 0.65f);
            }
            return c;
        }

        private static Color MossStone(int x, int y)
        {
            var c = Stone(x, y, 23);
            float moss = V(x, y, 4, 51) + (y / 15f) * 0.35f;
            if (moss > 0.72f)
            {
                c = Shade(new Color(0.33f, 0.46f, 0.21f), 0.85f + H(x, y, 52) * 0.25f);
            }
            else if (moss > 0.66f)
            {
                c = Color.Lerp(c, new Color(0.3f, 0.4f, 0.2f), 0.5f);
            }
            return c;
        }

        private static Color Sand(int x, int y)
        {
            var c = new Color(0.88f, 0.78f, 0.56f);
            c = Shade(c, 0.93f + V(x, y, 8, 55) * 0.08f + (H(x, y, 56) - 0.5f) * 0.08f);
            if (H(x, y, 57) > 0.94f)
            {
                c = Shade(c, 0.8f);
            }
            return c;
        }

        private static Color LogSide(int x, int y)
        {
            var c = new Color(0.37f, 0.26f, 0.17f);
            float stripe = H(x, 0, 61);
            c = Shade(c, 0.82f + stripe * 0.3f + (V(x, y, 4, 62) - 0.5f) * 0.15f);
            if ((x == 3 || x == 9 || x == 13) && H(x, y / 3, 63) > 0.25f)
            {
                c = Shade(c, 0.62f);
            }
            if (H(x, y, 64) > 0.95f)
            {
                c = Shade(c, 1.25f);
            }
            return c;
        }

        private static Color LogTop(int x, int y)
        {
            float dx = x - 7.5f;
            float dy = y - 7.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 6.9f)
            {
                return LogSide(x, y);
            }
            float ring = Mathf.Sin(r * 2.1f + V(x, y, 4, 65) * 2f);
            var c = new Color(0.66f, 0.5f, 0.31f);
            c = Shade(c, 0.9f + ring * 0.08f);
            if (r < 1.2f)
            {
                c = Shade(c, 0.8f);
            }
            return c;
        }

        private static Color Leaves(int x, int y)
        {
            float blob = V(x, y, 4, 71) * 0.6f + V(x, y, 2, 72) * 0.4f;
            Color c;
            if (blob > 0.62f)
            {
                c = new Color(0.39f, 0.56f, 0.22f);
            }
            else if (blob > 0.42f)
            {
                c = new Color(0.3f, 0.46f, 0.18f);
            }
            else
            {
                c = new Color(0.21f, 0.34f, 0.13f);
            }
            float h = H(x, y, 73);
            if (h > 0.9f && blob > 0.5f)
            {
                c = new Color(0.47f, 0.63f, 0.26f);
            }
            if (h < 0.04f)
            {
                c = new Color(0.17f, 0.27f, 0.11f);
            }
            return c;
        }

        private static Color Planks(int x, int y)
        {
            int board = y / 4;
            int shift = Mathf.FloorToInt(H(board, 0, 81) * 16f);
            int bx = (x + shift) & 15;
            var c = new Color(0.6f, 0.43f, 0.27f);
            c = Shade(c, 0.86f + H(board, 1, 82) * 0.2f);
            c = Shade(c, 0.95f + Mathf.Sin(bx * 0.9f + y * 2.3f + board) * 0.04f + (H(x, y, 83) - 0.5f) * 0.06f);
            if (y % 4 == 0)
            {
                c = Shade(c, 0.6f);
            }
            if (bx == 0)
            {
                c = Shade(c, 0.66f);
            }
            if ((bx == 2 || bx == 13) && y % 4 == 2)
            {
                c = new Color(0.25f, 0.22f, 0.2f);
            }
            // Weathered, sun-bleached patches.
            if (V(x, y, 8, 84) > 0.7f)
            {
                c = Color.Lerp(c, new Color(0.62f, 0.58f, 0.52f), 0.35f);
            }
            return c;
        }

        private static Color32 Skyglass(int x, int y)
        {
            // Pale crystal shards growing out of dark rock.
            float best = 0f;
            for (int i = 0; i < 4; i++)
            {
                float cx = 2 + H(i, 0, 91) * 12f;
                float cy = 2 + H(i, 1, 91) * 12f;
                float s = 2.2f + H(i, 2, 91) * 2.5f;
                float d = (Mathf.Abs(x - cx) * 1.6f + Mathf.Abs(y - cy)) / s;
                best = Mathf.Max(best, 1f - d);
            }
            if (best > 0f)
            {
                var crystal = Color.Lerp(new Color(0.24f, 0.62f, 0.66f), new Color(0.78f, 1f, 0.95f), best);
                if (H(x, y, 92) > 0.85f)
                {
                    crystal = new Color(0.92f, 1f, 1f);
                }
                return Opaque(crystal, 0.55f + best * 0.45f);
            }
            return Opaque(DeepRock(x, y));
        }

        private static Color PaleBrick(int x, int y, int seed)
        {
            int row = y / 4;
            int offset = (row % 2) * 4;
            int bx = (x + offset) & 15;
            int brick = (bx / 8) + row * 2;
            if (y % 4 == 3 || bx % 8 == 7)
            {
                return Shade(new Color(0.6f, 0.56f, 0.5f), 0.95f + H(x, y, seed) * 0.08f);
            }
            var c = new Color(0.87f, 0.83f, 0.75f);
            c = Shade(c, 0.9f + H(brick, 0, seed + 1) * 0.12f + (H(x, y, seed + 2) - 0.5f) * 0.06f);
            if (V(x, y, 4, seed + 3) > 0.78f)
            {
                c = Shade(c, 0.88f);
            }
            return c;
        }

        private static Color GildedBrick(int x, int y)
        {
            if (y >= 6 && y <= 9)
            {
                var gold = new Color(0.9f, 0.7f, 0.34f);
                gold = Shade(gold, 0.88f + (y == 9 ? 0.18f : 0f) - (y == 6 ? 0.14f : 0f));
                int m = (x + (y - 6)) % 4;
                if (m == 0 && (y == 7 || y == 8))
                {
                    gold = Shade(gold, 0.68f);
                }
                return gold;
            }
            return PaleBrick(x, y, 62);
        }

        // ---- level 2: the blossom clock tower ----

        /// <summary>Fresh grass carpeted with fallen pink petals.</summary>
        private static Color BlossomTurfTop(int x, int y)
        {
            var c = new Color(0.46f, 0.62f, 0.3f);
            c = Shade(c, 0.88f + V(x, y, 8, 301) * 0.16f);
            float petals = V(x, y, 4, 302) * 0.6f + H(x, y, 303) * 0.4f;
            if (petals > 0.5f)
            {
                c = Shade(new Color(0.97f, 0.72f, 0.8f), 0.92f + H(x, y, 304) * 0.1f);
            }
            if (petals > 0.78f)
            {
                c = new Color(1f, 0.86f, 0.9f);
            }
            if (H(x, y, 305) < 0.05f)
            {
                c = new Color(0.34f, 0.5f, 0.22f);
            }
            return c;
        }

        private static Color BlossomTurfSide(int x, int y)
        {
            // The turf hangs over the top of the soil in a ragged pink-green fringe.
            int fringe = 12 + (int)(H(x, 0, 306) * 3f);
            if (y >= fringe)
            {
                return BlossomTurfTop(x, y);
            }
            return Dirt(x, y, 307);
        }

        private static Color Rosestone(int x, int y)
        {
            var c = new Color(0.66f, 0.55f, 0.57f);
            c = Shade(c, 0.85f + V(x, y, 4, 311) * 0.2f + (H(x, y, 312) - 0.5f) * 0.08f);
            if (V(x, y, 8, 313) > 0.68f)
            {
                c = Color.Lerp(c, new Color(0.78f, 0.62f, 0.62f), 0.4f);
            }
            if (H(x, y, 314) > 0.95f)
            {
                c = Shade(c, 0.7f);
            }
            return c;
        }

        private static Color BlossomLogSide(int x, int y)
        {
            var c = new Color(0.34f, 0.2f, 0.2f);
            c = Shade(c, 0.82f + H(x, 0, 321) * 0.3f + (V(x, y, 4, 322) - 0.5f) * 0.12f);
            // Horizontal lenticels, like cherry bark.
            if (y % 5 == 2 && H(x / 3, y, 323) > 0.35f)
            {
                c = Shade(c, 1.35f);
            }
            return c;
        }

        private static Color BlossomLogTop(int x, int y)
        {
            float dx = x - 7.5f;
            float dy = y - 7.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 6.9f)
            {
                return BlossomLogSide(x, y);
            }
            var c = new Color(0.72f, 0.5f, 0.42f);
            return Shade(c, 0.9f + Mathf.Sin(r * 2.1f + V(x, y, 4, 324) * 2f) * 0.08f);
        }

        private static Color BlossomLeaves(int x, int y)
        {
            float blob = V(x, y, 4, 331) * 0.6f + V(x, y, 2, 332) * 0.4f;
            Color c;
            if (blob > 0.62f)
            {
                c = new Color(1f, 0.8f, 0.87f);
            }
            else if (blob > 0.42f)
            {
                c = new Color(0.95f, 0.62f, 0.75f);
            }
            else
            {
                c = new Color(0.8f, 0.43f, 0.58f);
            }
            float h = H(x, y, 333);
            if (h > 0.92f)
            {
                c = new Color(1f, 0.94f, 0.96f);
            }
            if (h < 0.05f)
            {
                c = new Color(0.55f, 0.3f, 0.36f);
            }
            return c;
        }

        /// <summary>Smooth plaster with a soft trowel texture and the odd hairline crack.</summary>
        private static Color Plaster(int x, int y, Color tint, int seed)
        {
            var c = Shade(tint, 0.93f + V(x, y, 8, seed) * 0.08f + (H(x, y, seed + 1) - 0.5f) * 0.05f);
            if (V(x, y, 4, seed + 2) > 0.8f)
            {
                c = Shade(c, 1.04f);
            }
            if (H(x, y, seed + 3) > 0.985f)
            {
                c = Shade(c, 0.85f);
            }
            return c;
        }

        /// <summary>White dressed stone with a bevelled edge, for corners, bands and window frames.</summary>
        private static Color WhiteTrim(int x, int y)
        {
            var c = new Color(0.95f, 0.93f, 0.89f);
            c = Shade(c, 0.94f + H(x, y, 341) * 0.06f);
            if (x == 0 || y == 0)
            {
                c = Shade(c, 1.04f);
            }
            if (x == 15 || y == 15)
            {
                c = Shade(c, 0.8f);
            }
            return c;
        }

        /// <summary>Overlapping rows of rounded tiles.</summary>
        private static Color RoofTiles(int x, int y, Color tint, int seed)
        {
            int row = y / 4;
            int shift = (row % 2) * 2;
            int tx = (x + shift) & 3;
            var c = Shade(tint, 0.9f + H(x / 4 + row * 5, 0, seed) * 0.18f);
            if (y % 4 == 0)
            {
                c = Shade(c, 0.62f);
            }
            else if (y % 4 == 3)
            {
                c = Shade(c, 1.12f);
            }
            if (tx == 0)
            {
                c = Shade(c, 0.82f);
            }
            return c;
        }

        /// <summary>A four-pane window in a white frame; the panes glow faintly warm after dark.</summary>
        private static Color32 Window(int x, int y)
        {
            bool frame = x <= 1 || x >= 14 || y <= 1 || y >= 14 || x == 7 || x == 8 || y == 7 || y == 8;
            if (frame)
            {
                return Opaque(WhiteTrim(x, y));
            }
            float sheen = (x + y) % 9 == 0 ? 0.25f : 0f;
            var c = Color.Lerp(new Color(0.32f, 0.42f, 0.56f), new Color(0.95f, 0.78f, 0.5f), 0.25f + sheen);
            return Opaque(c, 0.35f);
        }

        // ---- winterlight village ----

        /// <summary>Clear, polished lake ice: deep blue with long pale streaks where skates and sleds have run.</summary>
        private static Color LakeIce(int x, int y)
        {
            var c = new Color(0.5f, 0.72f, 0.9f);
            c = Shade(c, 0.88f + V(x, y, 8, 501) * 0.16f);
            if ((x + y * 2 + Mathf.FloorToInt(V(x, y, 4, 502) * 3f)) % 9 == 0)
            {
                c = Color.Lerp(c, new Color(0.9f, 0.97f, 1f), 0.55f);
            }
            if (H(x, y, 503) > 0.96f)
            {
                c = Color.Lerp(c, Color.white, 0.7f);
            }
            if (V(x, y, 4, 504) < 0.15f)
            {
                c = Shade(c, 0.85f);
            }
            return c;
        }

        private static Color SpruceLogSide(int x, int y)
        {
            var c = new Color(0.28f, 0.19f, 0.13f);
            c = Shade(c, 0.85f + H(x, 0, 505) * 0.25f + (V(x, y, 4, 506) - 0.5f) * 0.12f);
            if ((x == 2 || x == 6 || x == 11 || x == 14) && H(x, y / 2, 507) > 0.3f)
            {
                c = Shade(c, 0.6f);
            }
            return c;
        }

        private static Color SpruceLogTop(int x, int y)
        {
            float dx = x - 7.5f;
            float dy = y - 7.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 6.9f)
            {
                return SpruceLogSide(x, y);
            }
            var c = new Color(0.58f, 0.44f, 0.3f);
            return Shade(c, 0.9f + Mathf.Sin(r * 2.4f + V(x, y, 4, 508) * 2f) * 0.08f);
        }

        /// <summary>Dark blue-green needles with a dusting of snow.</summary>
        private static Color SpruceLeaves(int x, int y)
        {
            float blob = V(x, y, 4, 509) * 0.6f + V(x, y, 2, 510) * 0.4f;
            Color c = blob > 0.6f ? new Color(0.3f, 0.58f, 0.38f) : (blob > 0.4f ? new Color(0.2f, 0.47f, 0.31f) : new Color(0.13f, 0.34f, 0.24f));
            float h = H(x, y, 511);
            if (h > 0.96f && blob > 0.62f)
            {
                c = new Color(0.88f, 0.93f, 0.98f);
            }
            if ((x + y) % 5 == 0 && h > 0.6f)
            {
                c = Shade(c, 1.2f);
            }
            return c;
        }

        /// <summary>Dark half-timbering: vertical boards with a cross beam.</summary>
        private static Color Timber(int x, int y)
        {
            var c = new Color(0.36f, 0.23f, 0.15f);
            c = Shade(c, 0.86f + H(x / 4, 0, 513) * 0.2f + (H(x, y, 514) - 0.5f) * 0.08f);
            if (x % 4 == 0)
            {
                c = Shade(c, 0.65f);
            }
            if (y == 7 || y == 8)
            {
                c = new Color(0.24f, 0.15f, 0.1f);
            }
            return c;
        }

        /// <summary>A soft woven cloth.</summary>
        private static Color Cloth(int x, int y, Color tint, int seed)
        {
            var c = Shade(tint, 0.9f + V(x, y, 8, seed) * 0.12f);
            if ((x + y) % 2 == 0)
            {
                c = Shade(c, 1.06f);
            }
            if (H(x, y, seed + 1) > 0.97f)
            {
                c = Shade(c, 0.8f);
            }
            return c;
        }

        /// <summary>A dark wire looping across with coloured bulbs that glow.</summary>
        private static Color32 StringLights(int x, int y)
        {
            var back = Shade(new Color(0.14f, 0.18f, 0.22f), 0.9f + H(x, y, 515) * 0.2f);
            int wireY = 4 + Mathf.RoundToInt(Mathf.Sin(x * 0.4f) * 2f);
            int wire2 = 11 + Mathf.RoundToInt(Mathf.Sin(x * 0.4f + 2f) * 2f);
            if (y == wireY || y == wire2)
            {
                return Opaque(new Color(0.08f, 0.1f, 0.08f));
            }
            Color[] bulbs = { new Color(1f, 0.3f, 0.25f), new Color(0.4f, 1f, 0.45f), new Color(1f, 0.85f, 0.3f), new Color(0.4f, 0.6f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                int bx = 2 + i * 4;
                int by = (i % 2 == 0 ? 4 + Mathf.RoundToInt(Mathf.Sin(bx * 0.4f) * 2f) : 11 + Mathf.RoundToInt(Mathf.Sin(bx * 0.4f + 2f) * 2f)) + 1;
                if (Mathf.Abs(x - bx) <= 1 && y >= by && y <= by + 1)
                {
                    return Opaque(bulbs[i], 1f);
                }
            }
            return Opaque(back);
        }

        /// <summary>A red parcel tied with a gold ribbon.</summary>
        private static Color GiftBox(int x, int y)
        {
            if (x == 7 || x == 8 || y == 7 || y == 8)
            {
                return Shade(new Color(0.95f, 0.78f, 0.3f), 0.92f + H(x, y, 516) * 0.12f);
            }
            var c = Shade(new Color(0.8f, 0.14f, 0.16f), 0.9f + V(x, y, 8, 517) * 0.12f);
            if ((x * 3 + y * 5) % 13 == 0)
            {
                c = Shade(c, 1.2f);
            }
            return c;
        }

        /// <summary>Diagonal red and white stripes.</summary>
        private static Color CandyCane(int x, int y)
        {
            bool red = ((x + y) / 4) % 2 == 0;
            var c = red ? new Color(0.85f, 0.1f, 0.14f) : new Color(0.97f, 0.95f, 0.93f);
            return Shade(c, 0.94f + H(x, y, 518) * 0.08f);
        }

        /// <summary>A shiny red bauble face: shaded round towards its edges, with a bright highlight that catches the light.</summary>
        private static Color32 Bauble(int x, int y)
        {
            float cx = x - 7.5f;
            float cy = y - 7.5f;
            float round = Mathf.Clamp01(Mathf.Sqrt(cx * cx + cy * cy) / 10.6f);
            var c = Shade(new Color(0.86f, 0.14f, 0.2f), 1.1f - round * 0.45f + (y / 15f) * 0.12f);
            float gx = x - 5f;
            float gy = y - 10f;
            if (gx * gx + gy * gy < 4f)
            {
                return Opaque(Color.Lerp(c, Color.white, 0.8f), 0.6f);
            }
            return Opaque(c, 0.12f);
        }

        /// <summary>Hammered gold that glows: the star on the tree.</summary>
        private static Color32 StarGold(int x, int y)
        {
            var c = Shade(new Color(1f, 0.82f, 0.36f), 0.85f + V(x, y, 4, 519) * 0.25f);
            if (H(x, y, 520) > 0.9f)
            {
                c = new Color(1f, 0.96f, 0.8f);
            }
            return Opaque(c, 0.9f);
        }

        // ---- the giant archway ----

        /// <summary>Terracotta rock in rough horizontal beds, darker cracks and pale grains.</summary>
        private static Color ArchRock(int x, int y)
        {
            float bed = Mathf.Floor((y + V(x, 0, 6, 601) * 3f) / 4f);
            Color c = (bed % 3) switch
            {
                0 => new Color(0.7f, 0.38f, 0.25f),
                1 => new Color(0.62f, 0.33f, 0.22f),
                _ => new Color(0.76f, 0.46f, 0.3f)
            };
            c = Shade(c, 0.88f + V(x, y, 4, 602) * 0.2f);
            if (H(x, y, 603) > 0.93f)
            {
                c = Shade(c, 1.25f);
            }
            if (V(x, y, 8, 604) < 0.12f)
            {
                c = Shade(c, 0.7f);
            }
            return c;
        }

        /// <summary>Dressed sandstone blocks: large courses with thin dark joints.</summary>
        private static Color CarvedStone(int x, int y)
        {
            int course = y / 8;
            bool joint = y % 8 == 0 || (x + course * 5) % 12 == 0;
            var c = Shade(new Color(0.82f, 0.64f, 0.47f), 0.9f + V(x, y, 4, 605) * 0.15f);
            if (joint)
            {
                c = Shade(c, 0.66f);
            }
            else if (y % 8 == 1)
            {
                c = Shade(c, 1.08f);
            }
            return c;
        }

        /// <summary>Overlapping teal clay tiles with a copper sheen on their lower rims.</summary>
        private static Color TealTile(int x, int y)
        {
            int row = y / 4;
            int ox = (x + (row % 2) * 2) % 4;
            var c = Shade(new Color(0.18f, 0.52f, 0.5f), 0.88f + H(x / 4, row, 606) * 0.2f);
            if (y % 4 == 0)
            {
                c = Shade(c, 0.62f);
            }
            else if (y % 4 == 1)
            {
                c = Color.Lerp(c, new Color(0.45f, 0.78f, 0.68f), 0.4f);
            }
            if (ox == 0)
            {
                c = Shade(c, 0.82f);
            }
            return c;
        }

        /// <summary>A hanging chain: dark iron links down the middle, open and side-on in turn.</summary>
        private static Color32 Chain(int x, int y)
        {
            // Links four pixels long: an open ring (two sides and its ends) then one seen edge-on (a bar).
            bool open = (y / 4) % 2 == 0;
            int ly = y % 4;
            bool link;
            if (open)
            {
                bool side = (x == 6 || x == 9) && (ly == 1 || ly == 2);
                bool end = (x == 7 || x == 8) && (ly == 0 || ly == 3);
                link = side || end;
            }
            else
            {
                link = x == 7 || x == 8;
            }
            if (!link)
            {
                return Clear;
            }
            var c = Shade(new Color(0.34f, 0.36f, 0.4f), 0.85f + H(x, y, 607) * 0.3f);
            if (x == 6 || (x == 7 && !open))
            {
                c = Shade(c, 1.3f);
            }
            return c;
        }

        /// <summary>A thick twisted rope down the middle.</summary>
        private static Color32 Rope(int x, int y)
        {
            if (x < 6 || x > 9)
            {
                return Clear;
            }
            bool strand = ((x + y) / 2) % 2 == 0;
            var c = strand ? new Color(0.74f, 0.6f, 0.38f) : new Color(0.58f, 0.45f, 0.27f);
            return Shade(c, x == 6 || x == 9 ? 0.82f : 1f + H(x, y, 608) * 0.08f);
        }

        // ---- glass garden ----

        /// <summary>Smooth cream limestone in long courses, warm and a little weathered.</summary>
        private static Color CreamStone(int x, int y)
        {
            int course = y / 5;
            bool joint = y % 5 == 0 || (x + course * 7) % 16 == 0;
            var c = Shade(new Color(0.9f, 0.84f, 0.68f), 0.92f + V(x, y, 4, 702) * 0.12f);
            return joint ? Shade(c, 0.8f) : c;
        }

        /// <summary>White marble with soft grey veins.</summary>
        private static Color Marble(int x, int y)
        {
            var c = Shade(new Color(0.95f, 0.94f, 0.91f), 0.95f + V(x, y, 6, 703) * 0.06f);
            float vein = Mathf.Abs(Mathf.Sin((x * 0.5f + y * 0.9f) + V(x, y, 5, 704) * 4f));
            if (vein < 0.12f)
            {
                c = Color.Lerp(c, new Color(0.62f, 0.64f, 0.68f), 0.6f);
            }
            return c;
        }

        /// <summary>A greenhouse pane: a thin dark iron frame and clear glass with two pale glints.</summary>
        private static Color32 Glass(int x, int y)
        {
            // One frame line on two edges, so that side by side the panes share a single thin grid line.
            bool frame = x == 0 || y == 15;
            if (frame)
            {
                return Shade(new Color(0.2f, 0.23f, 0.25f), 0.9f + H(x, y, 705) * 0.2f);
            }
            bool glint = x + y == 10 && x >= 3 && x <= 5;
            return glint ? new Color(0.72f, 0.84f, 0.88f) : Clear;
        }

        /// <summary>Painted dark iron with rivets.</summary>
        private static Color DarkIron(int x, int y)
        {
            var c = Shade(new Color(0.18f, 0.2f, 0.22f), 0.88f + V(x, y, 4, 706) * 0.2f);
            if ((x == 2 || x == 13) && (y == 2 || y == 13))
            {
                c = Shade(c, 1.7f);
            }
            return c;
        }

        /// <summary>Big glossy jungle leaves, deep green with bright midribs.</summary>
        private static Color JungleLeaves(int x, int y)
        {
            float n = V(x, y, 4, 707);
            var c = Color.Lerp(new Color(0.07f, 0.3f, 0.13f), new Color(0.2f, 0.56f, 0.24f), n);
            if ((x + y) % 7 == 0 && n > 0.4f)
            {
                c = Color.Lerp(c, new Color(0.5f, 0.78f, 0.35f), 0.6f);
            }
            if (H(x, y, 708) > 0.9f)
            {
                c = Shade(c, 0.6f);
            }
            return c;
        }

        private static Color32 LanternSide(int x, int y)
        {
            bool frame = x <= 1 || x >= 14 || y <= 1 || y >= 14 || x == 7 || x == 8;
            if (frame)
            {
                return Opaque(Shade(new Color(0.16f, 0.13f, 0.11f), 0.9f + H(x, y, 101) * 0.2f));
            }
            float dx = (x - 7.5f) / 7f;
            float dy = (y - 7f) / 7f;
            float glow = 1f - Mathf.Clamp01(dx * dx + dy * dy);
            var c = Color.Lerp(new Color(0.95f, 0.55f, 0.22f), new Color(1f, 0.9f, 0.62f), glow);
            return Opaque(c, 0.7f + glow * 0.3f);
        }

        private static Color32 LanternTop(int x, int y)
        {
            if (x >= 6 && x <= 9 && y >= 6 && y <= 9)
            {
                return Opaque(new Color(1f, 0.8f, 0.5f), 1f);
            }
            return Opaque(Shade(new Color(0.16f, 0.13f, 0.11f), 0.85f + H(x, y, 102) * 0.25f));
        }

        private static Color32 TallGrass(int x, int y)
        {
            for (int b = 0; b < 6; b++)
            {
                float baseX = 1.5f + H(b, 0, 111) * 13f;
                float height = 7 + H(b, 1, 111) * 8f;
                float lean = (H(b, 2, 111) - 0.5f) * 0.5f;
                if (y > height)
                {
                    continue;
                }
                float bx = baseX + lean * y;
                if (Mathf.Abs(x - bx) < 0.6f + (1f - y / height) * 0.4f)
                {
                    var c = Color.Lerp(new Color(0.22f, 0.36f, 0.13f), new Color(0.55f, 0.7f, 0.3f), y / height);
                    return c;
                }
            }
            return Clear;
        }

        private static Color32 Flower(int x, int y, Color petal, Color center, int seed)
        {
            // Two flowers per tile at different heights read as a little clump.
            for (int f = 0; f < 2; f++)
            {
                int fx = f == 0 ? 5 : 11;
                int top = f == 0 ? 11 : 8;
                if (Mathf.Abs(x - fx) + Mathf.Abs(y - top) <= 2)
                {
                    if (x == fx && y == top)
                    {
                        return center;
                    }
                    return Shade(petal, 0.88f + H(x, y, seed) * 0.2f);
                }
                if (x == fx && y < top - 1)
                {
                    return new Color(0.25f, 0.42f, 0.15f);
                }
                if (y == top - 5 + f && (x == fx - 1 || x == fx + 1))
                {
                    return new Color(0.3f, 0.5f, 0.18f);
                }
            }
            if (y < 3 && H(x, 0, seed + 1) > 0.5f && y < 1 + H(x, 1, seed + 1) * 3f)
            {
                return new Color(0.28f, 0.45f, 0.17f);
            }
            return Clear;
        }

        private static Color32 Fern(int x, int y)
        {
            for (int f = 0; f < 3; f++)
            {
                float dir = (f - 1) * 0.55f;
                float px = 7.5f + dir * y;
                float bend = y * y * 0.012f * Mathf.Sign(dir == 0 ? 1 : dir);
                float d = Mathf.Abs(x - (px + bend));
                float width = (y % 3 == 0) ? 2.2f : 0.7f;
                if (y <= 14 - Mathf.Abs(f - 1) * 2 && d < width * (1f - y / 18f))
                {
                    return Color.Lerp(new Color(0.18f, 0.34f, 0.13f), new Color(0.4f, 0.6f, 0.24f), y / 14f);
                }
            }
            return Clear;
        }

        private static Color32 Vine(int x, int y)
        {
            for (int s = 0; s < 3; s++)
            {
                float sx = 3 + s * 5 + Mathf.Sin(y * 0.8f + s * 2f) * 1.2f;
                if (Mathf.Abs(x - sx) < 0.7f && y > H(s, 0, 121) * 6f)
                {
                    return new Color(0.22f, 0.34f, 0.14f);
                }
                if (Mathf.Abs(x - sx) < 1.8f && (y + s * 2) % 4 == 0 && y > H(s, 0, 121) * 6f)
                {
                    return new Color(0.36f, 0.52f, 0.2f);
                }
            }
            return Clear;
        }

        // ---- cold blocks: basalt, snow, ice, old copper ----

        private static Color BasaltSide(int x, int y)
        {
            // Long vertical columns with dark joints between them, faintly blue.
            var c = new Color(0.2f, 0.215f, 0.26f);
            int column = (x + (H(0, y / 6, 131) > 0.7f ? 1 : 0)) / 5;
            c = Shade(c, 0.86f + H(column, 0, 132) * 0.2f + (V(x, y, 4, 133) - 0.5f) * 0.12f + (H(x, y, 134) - 0.5f) * 0.05f);
            int edge = (x + (H(0, y / 6, 131) > 0.7f ? 1 : 0)) % 5;
            if (edge == 0)
            {
                c = Shade(c, 0.62f);
            }
            if (y % 6 == 0 && H(column, y, 135) > 0.55f)
            {
                c = Shade(c, 0.7f);
            }
            if (H(x, y, 136) > 0.97f)
            {
                c = new Color(0.4f, 0.44f, 0.5f);
            }
            return c;
        }

        private static Color BasaltTop(int x, int y)
        {
            // The ends of the columns: a mosaic of six-sided cells.
            float best = 99f;
            float second = 99f;
            int cell = 0;
            for (int i = 0; i < 7; i++)
            {
                float cx = (i % 3) * 5.5f + (i / 3 % 2) * 2.7f + H(i, 0, 141) * 1.5f;
                float cy = (i / 3) * 5.6f + H(i, 1, 141) * 1.5f;
                for (int wx = -1; wx <= 1; wx++)
                {
                    for (int wy = -1; wy <= 1; wy++)
                    {
                        float dx = x - (cx + wx * 16f);
                        float dy = y - (cy + wy * 16f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < best)
                        {
                            second = best;
                            best = d;
                            cell = i;
                        }
                        else if (d < second)
                        {
                            second = d;
                        }
                    }
                }
            }
            var c = Shade(new Color(0.23f, 0.245f, 0.29f), 0.85f + H(cell, 2, 142) * 0.25f);
            if (second - best < 0.9f)
            {
                c = Shade(c, 0.6f);
            }
            return c;
        }

        private static Color Snow(int x, int y)
        {
            var c = new Color(0.9f, 0.93f, 0.98f);
            c = Shade(c, 0.95f + V(x, y, 8, 151) * 0.06f + (H(x, y, 152) - 0.5f) * 0.04f);
            if (H(x, y, 153) > 0.93f)
            {
                c = new Color(1f, 1f, 1f);
            }
            if (V(x, y, 4, 154) < 0.18f)
            {
                c = Color.Lerp(c, new Color(0.72f, 0.8f, 0.92f), 0.35f);
            }
            return c;
        }

        private static Color PackedIce(int x, int y)
        {
            var c = new Color(0.62f, 0.8f, 0.92f);
            c = Shade(c, 0.9f + V(x, y, 8, 161) * 0.14f);
            // Pale cracks and trapped bubbles.
            float crack = V(x, y, 4, 162);
            if (Mathf.Abs(crack - 0.5f) < 0.03f)
            {
                c = new Color(0.9f, 0.97f, 1f);
            }
            if (H(x, y, 163) > 0.95f)
            {
                c = Color.Lerp(c, Color.white, 0.6f);
            }
            if ((x + y * 3) % 11 == 0)
            {
                c = Shade(c, 1.06f);
            }
            return c;
        }

        private static Color Verdigris(int x, int y)
        {
            // Riveted copper plates gone green, with brown copper showing at the worn seams.
            var green = new Color(0.33f, 0.62f, 0.55f);
            var c = Shade(green, 0.86f + V(x, y, 4, 171) * 0.22f + (H(x, y, 172) - 0.5f) * 0.06f);
            bool seam = x % 8 == 0 || y % 8 == 0;
            if (seam)
            {
                c = Color.Lerp(new Color(0.5f, 0.3f, 0.18f), c, 0.35f + H(x, y, 173) * 0.3f);
            }
            if ((x % 8 == 2 || x % 8 == 6) && (y % 8 == 2 || y % 8 == 6))
            {
                c = Shade(c, 1.25f);
            }
            if (V(x, y, 8, 174) > 0.75f && !seam)
            {
                c = Color.Lerp(c, new Color(0.62f, 0.82f, 0.74f), 0.4f);
            }
            return c;
        }

        private static Color32 FrostLanternSide(int x, int y)
        {
            bool frame = x <= 1 || x >= 14 || y <= 1 || y >= 14 || y == 7 || y == 8;
            if (frame)
            {
                return Opaque(Shade(new Color(0.24f, 0.4f, 0.38f), 0.85f + H(x, y, 181) * 0.25f));
            }
            float dx = (x - 7.5f) / 7f;
            float dy = (y - 7.5f) / 7f;
            float glow = 1f - Mathf.Clamp01(dx * dx + dy * dy);
            var c = Color.Lerp(new Color(0.3f, 0.62f, 0.95f), new Color(0.85f, 0.96f, 1f), glow);
            return Opaque(c, 0.7f + glow * 0.3f);
        }

        private static Color32 FrostLanternTop(int x, int y)
        {
            if (x >= 6 && x <= 9 && y >= 6 && y <= 9)
            {
                return Opaque(new Color(0.75f, 0.92f, 1f), 1f);
            }
            return Opaque(Shade(new Color(0.24f, 0.4f, 0.38f), 0.85f + H(x, y, 182) * 0.25f));
        }

        private static Color32 Icicle(int x, int y)
        {
            // Hanging spikes: thick at the top of the tile, pointed at the bottom.
            for (int s = 0; s < 4; s++)
            {
                float sx = 2f + s * 4f + H(s, 0, 191) * 1.5f;
                float length = 7f + H(s, 1, 191) * 8f;
                float fromTop = 15 - y;
                if (fromTop > length)
                {
                    continue;
                }
                float half = 1.3f * (1f - fromTop / length) + 0.2f;
                if (Mathf.Abs(x - sx) < half)
                {
                    var c = Color.Lerp(new Color(0.95f, 0.99f, 1f), new Color(0.58f, 0.78f, 0.92f), fromTop / length);
                    return c;
                }
            }
            return Clear;
        }
    }
}
