using UnityEngine;

namespace TheShift.World
{
    public enum BlockType : byte
    {
        Air = 0,
        Grass,
        Dirt,
        Stone,
        StrataOchre,
        StrataRust,
        StrataCream,
        DeepRock,
        MossStone,
        Sand,
        Log,
        Leaves,
        Planks,
        Skyglass,
        PaleBrick,
        GildedBrick,
        Lantern,
        Water,
        TallGrass,
        FlowerRed,
        FlowerYellow,
        FlowerWhite,
        Fern,
        Vine,
        // Level 2, the rime spindle: cold stone, snow, ice and old copper.
        Basalt,
        Snow,
        PackedIce,
        Verdigris,
        FrostLantern,
        Icicle,
        Count
    }

    public enum BlockShape : byte
    {
        None,
        Cube,
        Cross,
        Lantern,
        Liquid
    }

    public enum SoundMaterial : byte
    {
        Soft,
        Stone,
        Wood,
        Glass,
        Plant,
        Sand
    }

    /// <summary>Texture array layers, drawn in code by BlockTextureFactory.</summary>
    public enum TexLayer
    {
        GrassTop,
        GrassSide,
        Dirt,
        Stone,
        StrataOchre,
        StrataRust,
        StrataCream,
        DeepRock,
        MossStone,
        Sand,
        LogSide,
        LogTop,
        Leaves,
        Planks,
        Skyglass,
        PaleBrick,
        GildedBrick,
        LanternSide,
        LanternTop,
        TallGrass,
        FlowerRed,
        FlowerYellow,
        FlowerWhite,
        Fern,
        Vine,
        BasaltSide,
        BasaltTop,
        Snow,
        PackedIce,
        Verdigris,
        FrostLanternSide,
        FrostLanternTop,
        Icicle,
        Count
    }

    public struct BlockDef
    {
        public string DisplayName;
        public BlockShape Shape;
        public bool Solid;
        public bool Opaque;
        public bool Mineable;
        public bool RotateTexture;
        public TexLayer Top;
        public TexLayer Side;
        public TexLayer Bottom;
        public float Hardness;
        public SoundMaterial Sound;
        public BlockType Drop;
        public Color Emission;
        public Color ParticleColor;
    }

    public static class Blocks
    {
        public static readonly BlockDef[] Defs = BuildDefsArray();

        public static ref readonly BlockDef Get(BlockType type)
        {
            return ref Defs[(int)type];
        }

        public static bool IsOpaque(BlockType type)
        {
            return Defs[(int)type].Opaque;
        }

        public static bool IsSolid(BlockType type)
        {
            return Defs[(int)type].Solid;
        }

        public static bool IsEmitter(BlockType type)
        {
            return Defs[(int)type].Emission.maxColorComponent > 0.001f;
        }

        private static BlockDef[] BuildDefsArray()
        {
            var defs = new BlockDef[(int)BlockType.Count];
            defs[(int)BlockType.Air] = new BlockDef { DisplayName = "Air", Shape = BlockShape.None };

            defs[(int)BlockType.Grass] = Cube("Grass", TexLayer.GrassTop, TexLayer.GrassSide, TexLayer.Dirt, 0.42f, SoundMaterial.Soft, BlockType.Dirt, new Color(0.36f, 0.5f, 0.2f));
            defs[(int)BlockType.Grass].RotateTexture = true;
            defs[(int)BlockType.Dirt] = Cube("Soil", TexLayer.Dirt, 0.4f, SoundMaterial.Soft, new Color(0.45f, 0.3f, 0.2f), true);
            defs[(int)BlockType.Stone] = Cube("Stone", TexLayer.Stone, 1.0f, SoundMaterial.Stone, new Color(0.5f, 0.5f, 0.52f), true);
            defs[(int)BlockType.StrataOchre] = Cube("Ochre rock", TexLayer.StrataOchre, 0.8f, SoundMaterial.Stone, new Color(0.78f, 0.52f, 0.28f), false);
            defs[(int)BlockType.StrataRust] = Cube("Rust rock", TexLayer.StrataRust, 0.8f, SoundMaterial.Stone, new Color(0.6f, 0.3f, 0.2f), false);
            defs[(int)BlockType.StrataCream] = Cube("Pale rock", TexLayer.StrataCream, 0.8f, SoundMaterial.Stone, new Color(0.85f, 0.75f, 0.58f), false);
            defs[(int)BlockType.DeepRock] = Cube("Deep rock", TexLayer.DeepRock, 1.3f, SoundMaterial.Stone, new Color(0.25f, 0.24f, 0.27f), true);
            defs[(int)BlockType.MossStone] = Cube("Mossy stone", TexLayer.MossStone, 1.0f, SoundMaterial.Stone, new Color(0.4f, 0.48f, 0.34f), true);
            defs[(int)BlockType.Sand] = Cube("Sand", TexLayer.Sand, 0.36f, SoundMaterial.Sand, new Color(0.88f, 0.78f, 0.56f), true);
            defs[(int)BlockType.Log] = Cube("Log", TexLayer.LogTop, TexLayer.LogSide, TexLayer.LogTop, 0.85f, SoundMaterial.Wood, BlockType.Log, new Color(0.42f, 0.3f, 0.2f));
            defs[(int)BlockType.Leaves] = Cube("Leaves", TexLayer.Leaves, 0.2f, SoundMaterial.Plant, new Color(0.3f, 0.48f, 0.2f), true);
            defs[(int)BlockType.Planks] = Cube("Planks", TexLayer.Planks, 0.65f, SoundMaterial.Wood, new Color(0.62f, 0.45f, 0.28f), false);
            defs[(int)BlockType.Skyglass] = Cube("Skyglass", TexLayer.Skyglass, 1.1f, SoundMaterial.Glass, new Color(0.45f, 0.95f, 0.9f), false);
            defs[(int)BlockType.Skyglass].Emission = new Color(0.25f, 0.85f, 0.8f);
            defs[(int)BlockType.PaleBrick] = Cube("Pale brick", TexLayer.PaleBrick, 1.4f, SoundMaterial.Stone, new Color(0.86f, 0.82f, 0.74f), false);
            defs[(int)BlockType.GildedBrick] = Cube("Gilded brick", TexLayer.GildedBrick, 1.6f, SoundMaterial.Stone, new Color(0.9f, 0.75f, 0.4f), false);

            defs[(int)BlockType.Lantern] = new BlockDef
            {
                DisplayName = "Lantern",
                Shape = BlockShape.Lantern,
                Solid = false,
                Opaque = false,
                Mineable = true,
                Top = TexLayer.LanternTop,
                Side = TexLayer.LanternSide,
                Bottom = TexLayer.LanternTop,
                Hardness = 0.3f,
                Sound = SoundMaterial.Glass,
                Drop = BlockType.Lantern,
                Emission = new Color(1.0f, 0.62f, 0.28f),
                ParticleColor = new Color(1f, 0.7f, 0.35f)
            };

            defs[(int)BlockType.Water] = new BlockDef
            {
                DisplayName = "Water",
                Shape = BlockShape.Liquid,
                Solid = false,
                Opaque = false,
                Mineable = false,
                Hardness = 999f,
                Sound = SoundMaterial.Soft,
                Drop = BlockType.Air,
                ParticleColor = new Color(0.5f, 0.7f, 0.9f)
            };

            defs[(int)BlockType.TallGrass] = Plant("Tall grass", TexLayer.TallGrass, new Color(0.4f, 0.6f, 0.25f));
            defs[(int)BlockType.FlowerRed] = Plant("Ember poppy", TexLayer.FlowerRed, new Color(0.85f, 0.3f, 0.25f));
            defs[(int)BlockType.FlowerYellow] = Plant("Sun bell", TexLayer.FlowerYellow, new Color(0.95f, 0.8f, 0.3f));
            defs[(int)BlockType.FlowerWhite] = Plant("Cloud daisy", TexLayer.FlowerWhite, new Color(0.95f, 0.95f, 0.9f));
            defs[(int)BlockType.Fern] = Plant("Fern", TexLayer.Fern, new Color(0.3f, 0.5f, 0.22f));
            defs[(int)BlockType.Vine] = Plant("Vine", TexLayer.Vine, new Color(0.3f, 0.45f, 0.2f));

            // Basalt is slow to mine, so level 2's way up is jumping between the pipes rather than building.
            defs[(int)BlockType.Basalt] = Cube("Basalt", TexLayer.BasaltTop, TexLayer.BasaltSide, TexLayer.BasaltTop, 2.2f, SoundMaterial.Stone, BlockType.Air, new Color(0.2f, 0.22f, 0.27f));
            defs[(int)BlockType.Snow] = Cube("Snow", TexLayer.Snow, 0.3f, SoundMaterial.Sand, new Color(0.92f, 0.95f, 1f), true);
            defs[(int)BlockType.PackedIce] = Cube("Packed ice", TexLayer.PackedIce, 0.7f, SoundMaterial.Glass, new Color(0.7f, 0.86f, 0.96f), true);
            defs[(int)BlockType.Verdigris] = Cube("Old copper", TexLayer.Verdigris, 1.6f, SoundMaterial.Stone, new Color(0.35f, 0.66f, 0.58f), false);
            defs[(int)BlockType.FrostLantern] = new BlockDef
            {
                DisplayName = "Frost lantern",
                Shape = BlockShape.Lantern,
                Solid = false,
                Opaque = false,
                Mineable = true,
                Top = TexLayer.FrostLanternTop,
                Side = TexLayer.FrostLanternSide,
                Bottom = TexLayer.FrostLanternTop,
                Hardness = 0.3f,
                Sound = SoundMaterial.Glass,
                Drop = BlockType.FrostLantern,
                Emission = new Color(0.38f, 0.72f, 1.0f),
                ParticleColor = new Color(0.6f, 0.85f, 1f)
            };
            defs[(int)BlockType.Icicle] = Plant("Icicle", TexLayer.Icicle, new Color(0.8f, 0.92f, 1f));
            defs[(int)BlockType.Icicle].Sound = SoundMaterial.Glass;

            // Cubes drop themselves unless they say otherwise (grass drops soil).
            for (int i = 1; i < defs.Length; i++)
            {
                if (defs[i].Shape == BlockShape.Cube && defs[i].Drop == BlockType.Air)
                {
                    defs[i].Drop = (BlockType)i;
                }
            }
            return defs;
        }

        private static BlockDef Cube(string name, TexLayer all, float hardness, SoundMaterial sound, Color particle, bool rotate)
        {
            var def = Cube(name, all, all, all, hardness, sound, BlockType.Air, particle);
            def.RotateTexture = rotate;
            return def;
        }

        private static BlockDef Cube(string name, TexLayer top, TexLayer side, TexLayer bottom, float hardness, SoundMaterial sound, BlockType drop, Color particle)
        {
            return new BlockDef
            {
                DisplayName = name,
                Shape = BlockShape.Cube,
                Solid = true,
                Opaque = true,
                Mineable = true,
                Top = top,
                Side = side,
                Bottom = bottom,
                Hardness = hardness,
                Sound = sound,
                Drop = drop,
                ParticleColor = particle
            };
        }

        private static BlockDef Plant(string name, TexLayer layer, Color particle)
        {
            return new BlockDef
            {
                DisplayName = name,
                Shape = BlockShape.Cross,
                Solid = false,
                Opaque = false,
                Mineable = true,
                Top = layer,
                Side = layer,
                Bottom = layer,
                Hardness = 0.05f,
                Sound = SoundMaterial.Plant,
                Drop = BlockType.Air,
                ParticleColor = particle
            };
        }
    }
}
