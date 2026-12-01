using UnityEngine;

namespace Dawnreach.World
{
    /// <summary>Every block in the world. Stored as a byte per cell.</summary>
    public enum BlockType : byte
    {
        Air = 0,
        Grass,
        Dirt,
        Stone,
        Sandstone,
        Slate,
        Clay,
        Log,
        Leaves,
        Planks,
        Water,
        CrystalTeal,
        CrystalAmber,
        Brick,
        Gold,
        Lantern,
        MossStone,
        FlowerRed,
        FlowerYellow,
        TallGrass,
        Vines,
        Beacon,
        Count
    }

    public enum BlockShape : byte
    {
        Empty,
        Cube,
        Cross,
        Liquid
    }

    public enum StepSound : byte
    {
        None,
        Grass,
        Stone,
        Wood,
        Crystal,
        Leaves
    }

    public readonly struct BlockInfo
    {
        public readonly string DisplayName;
        public readonly BlockShape Shape;
        public readonly int TopLayer;
        public readonly int SideLayer;
        public readonly int BottomLayer;
        /// <summary>Seconds of mining to break it. Negative means it can't be mined.</summary>
        public readonly float Hardness;
        public readonly byte LightEmission;
        public readonly bool Collectable;
        public readonly bool AlphaClip;
        public readonly float Emission;
        public readonly StepSound Sound;
        public readonly Color32 ParticleColor;

        public BlockInfo(string displayName, BlockShape shape, int top, int side, int bottom, float hardness,
            byte lightEmission, bool collectable, bool alphaClip, float emission, StepSound sound, Color32 particleColor)
        {
            DisplayName = displayName;
            Shape = shape;
            TopLayer = top;
            SideLayer = side;
            BottomLayer = bottom;
            Hardness = hardness;
            LightEmission = lightEmission;
            Collectable = collectable;
            AlphaClip = alphaClip;
            Emission = emission;
            Sound = sound;
            ParticleColor = particleColor;
        }

        public bool IsSolid => Shape == BlockShape.Cube;
        public bool IsMineable => Hardness >= 0f;
    }

    /// <summary>Texture array layer indices. Kept in step with BlockTextureFactory.</summary>
    public static class TextureLayer
    {
        public const int GrassTop = 0;
        public const int GrassSide = 1;
        public const int Dirt = 2;
        public const int Stone = 3;
        public const int Sandstone = 4;
        public const int Slate = 5;
        public const int Clay = 6;
        public const int LogSide = 7;
        public const int LogTop = 8;
        public const int Leaves = 9;
        public const int Planks = 10;
        public const int Water = 11;
        public const int CrystalTeal = 12;
        public const int CrystalAmber = 13;
        public const int Brick = 14;
        public const int Gold = 15;
        public const int Lantern = 16;
        public const int MossStone = 17;
        public const int FlowerRed = 18;
        public const int FlowerYellow = 19;
        public const int TallGrass = 20;
        public const int Vines = 21;
        public const int Beacon = 22;
        public const int CrackFirst = 23;
        public const int CrackCount = 5;
        public const int White = 28;
        public const int SandstoneTop = 29;
        public const int BrickTop = 30;
        public const int Count = 31;
    }

    public static class Blocks
    {
        private static readonly BlockInfo[] infos = BuildTable();

        public static BlockInfo Get(BlockType type) => infos[(int)type];
        public static BlockInfo Get(byte type) => infos[type];

        public static bool IsSolid(byte type) => infos[type].Shape == BlockShape.Cube;

        /// <summary>Opaque cubes hide neighbouring faces and block light. Leaves are cubes but let light through.</summary>
        public static bool IsOpaque(byte type) => infos[type].Shape == BlockShape.Cube && !infos[type].AlphaClip;

        private static BlockInfo[] BuildTable()
        {
            var table = new BlockInfo[(int)BlockType.Count];
            table[(int)BlockType.Air] = new BlockInfo("Air", BlockShape.Empty, 0, 0, 0, -1f, 0, false, false, 0f, StepSound.None, new Color32(0, 0, 0, 0));
            table[(int)BlockType.Grass] = new BlockInfo("Grass", BlockShape.Cube, TextureLayer.GrassTop, TextureLayer.GrassSide, TextureLayer.Dirt, 0.35f, 0, true, false, 0f, StepSound.Grass, new Color32(104, 140, 62, 255));
            table[(int)BlockType.Dirt] = new BlockInfo("Soil", BlockShape.Cube, TextureLayer.Dirt, TextureLayer.Dirt, TextureLayer.Dirt, 0.3f, 0, true, false, 0f, StepSound.Grass, new Color32(122, 86, 58, 255));
            table[(int)BlockType.Stone] = new BlockInfo("Stone", BlockShape.Cube, TextureLayer.Stone, TextureLayer.Stone, TextureLayer.Stone, 0.6f, 0, true, false, 0f, StepSound.Stone, new Color32(128, 124, 118, 255));
            table[(int)BlockType.Sandstone] = new BlockInfo("Ochre rock", BlockShape.Cube, TextureLayer.SandstoneTop, TextureLayer.Sandstone, TextureLayer.SandstoneTop, 0.45f, 0, true, false, 0f, StepSound.Stone, new Color32(198, 150, 92, 255));
            table[(int)BlockType.Slate] = new BlockInfo("Slate", BlockShape.Cube, TextureLayer.Slate, TextureLayer.Slate, TextureLayer.Slate, 0.75f, 0, true, false, 0f, StepSound.Stone, new Color32(72, 74, 82, 255));
            table[(int)BlockType.Clay] = new BlockInfo("Red clay", BlockShape.Cube, TextureLayer.Clay, TextureLayer.Clay, TextureLayer.Clay, 0.45f, 0, true, false, 0f, StepSound.Stone, new Color32(164, 92, 66, 255));
            table[(int)BlockType.Log] = new BlockInfo("Log", BlockShape.Cube, TextureLayer.LogTop, TextureLayer.LogSide, TextureLayer.LogTop, 0.6f, 0, true, false, 0f, StepSound.Wood, new Color32(96, 70, 46, 255));
            table[(int)BlockType.Leaves] = new BlockInfo("Leaves", BlockShape.Cube, TextureLayer.Leaves, TextureLayer.Leaves, TextureLayer.Leaves, 0.15f, 0, true, true, 0f, StepSound.Leaves, new Color32(70, 110, 48, 255));
            table[(int)BlockType.Planks] = new BlockInfo("Planks", BlockShape.Cube, TextureLayer.Planks, TextureLayer.Planks, TextureLayer.Planks, 0.5f, 0, true, false, 0f, StepSound.Wood, new Color32(168, 124, 78, 255));
            table[(int)BlockType.Water] = new BlockInfo("Water", BlockShape.Liquid, TextureLayer.Water, TextureLayer.Water, TextureLayer.Water, -1f, 0, false, false, 0f, StepSound.None, new Color32(90, 160, 190, 255));
            table[(int)BlockType.CrystalTeal] = new BlockInfo("Sea glass", BlockShape.Cube, TextureLayer.CrystalTeal, TextureLayer.CrystalTeal, TextureLayer.CrystalTeal, 0.8f, 12, true, false, 0.9f, StepSound.Crystal, new Color32(90, 220, 200, 255));
            table[(int)BlockType.CrystalAmber] = new BlockInfo("Amber", BlockShape.Cube, TextureLayer.CrystalAmber, TextureLayer.CrystalAmber, TextureLayer.CrystalAmber, 0.8f, 11, true, false, 0.9f, StepSound.Crystal, new Color32(240, 170, 70, 255));
            table[(int)BlockType.Brick] = new BlockInfo("Old brick", BlockShape.Cube, TextureLayer.BrickTop, TextureLayer.Brick, TextureLayer.BrickTop, 0.9f, 0, true, false, 0f, StepSound.Stone, new Color32(214, 204, 186, 255));
            table[(int)BlockType.Gold] = new BlockInfo("Brass", BlockShape.Cube, TextureLayer.Gold, TextureLayer.Gold, TextureLayer.Gold, -1f, 0, false, false, 0f, StepSound.Stone, new Color32(220, 170, 80, 255));
            table[(int)BlockType.Lantern] = new BlockInfo("Lantern", BlockShape.Cube, TextureLayer.Lantern, TextureLayer.Lantern, TextureLayer.Lantern, 0.3f, 14, true, false, 1.0f, StepSound.Wood, new Color32(255, 190, 110, 255));
            table[(int)BlockType.MossStone] = new BlockInfo("Mossy stone", BlockShape.Cube, TextureLayer.MossStone, TextureLayer.MossStone, TextureLayer.MossStone, 0.6f, 0, true, false, 0f, StepSound.Stone, new Color32(104, 116, 84, 255));
            table[(int)BlockType.FlowerRed] = new BlockInfo("Poppy", BlockShape.Cross, TextureLayer.FlowerRed, TextureLayer.FlowerRed, TextureLayer.FlowerRed, 0.02f, 0, false, true, 0f, StepSound.None, new Color32(200, 60, 50, 255));
            table[(int)BlockType.FlowerYellow] = new BlockInfo("Buttercup", BlockShape.Cross, TextureLayer.FlowerYellow, TextureLayer.FlowerYellow, TextureLayer.FlowerYellow, 0.02f, 0, false, true, 0f, StepSound.None, new Color32(240, 200, 60, 255));
            table[(int)BlockType.TallGrass] = new BlockInfo("Tall grass", BlockShape.Cross, TextureLayer.TallGrass, TextureLayer.TallGrass, TextureLayer.TallGrass, 0.02f, 0, false, true, 0f, StepSound.None, new Color32(110, 150, 66, 255));
            table[(int)BlockType.Vines] = new BlockInfo("Vines", BlockShape.Cross, TextureLayer.Vines, TextureLayer.Vines, TextureLayer.Vines, 0.05f, 0, false, true, 0f, StepSound.None, new Color32(70, 110, 52, 255));
            table[(int)BlockType.Beacon] = new BlockInfo("Dawn Lantern", BlockShape.Cube, TextureLayer.Beacon, TextureLayer.Beacon, TextureLayer.Beacon, -1f, 15, false, false, 0.25f, StepSound.Stone, new Color32(255, 220, 150, 255));
            return table;
        }
    }
}
