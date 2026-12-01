using TheShift.UI;
using TheShift.World;
using UnityEngine;

namespace TheShift.Environment
{
    /// <summary>
    /// "The Shift" built from blocks in the game's own lettering: carved pale stone with gilded bands, grass and
    /// flowers on the top edges and vines hanging below, floating in the sunset for the title screen.
    /// </summary>
    public sealed class TitleLettering : MonoBehaviour
    {
        private Vector3 _basePosition;

        public void Build(GameWorld world, string text, Vector3 position, float yaw)
        {
            const int depth = 3;
            const int pad = 2;
            int width = PixelFont.Measure(text, 2, true) + pad * 2;
            int height = PixelFont.Rows + pad * 2 + 8;
            var volume = new VoxelVolume(width, height, depth + pad * 2);

            int x = pad;
            int baseRow = height - pad - 1; // top row of glyphs in volume y
            foreach (char c in text)
            {
                var g = PixelFont.Get(c);
                for (int row = 0; row < PixelFont.Rows; row++)
                {
                    for (int col = 0; col < g.Width + 1; col++)
                    {
                        bool on = PixelFont.BoldOn(g, row, col);
                        if (!on)
                        {
                            continue;
                        }
                        int vy = baseRow - row;
                        for (int z = pad; z < pad + depth; z++)
                        {
                            BlockType block = (row == 3 && z == pad) ? BlockType.GildedBrick : BlockType.PaleBrick;
                            if (z > pad && Noise.Hash01(x + col, vy, z, 31) < 0.1f)
                            {
                                block = BlockType.MossStone;
                            }
                            volume.SetRaw(x + col, vy, z, block);
                        }
                    }
                }
                x += g.Width + 3;
            }

            // Grass caps and flowers on exposed tops; vines below.
            for (int vx = 0; vx < width; vx++)
            {
                for (int z = 0; z < volume.SizeZ; z++)
                {
                    for (int vy = height - 2; vy >= 1; vy--)
                    {
                        BlockType b = volume.Get(vx, vy, z);
                        if (!Blocks.IsOpaque(b))
                        {
                            continue;
                        }
                        if (volume.Get(vx, vy + 1, z) == BlockType.Air && z > pad && Noise.Hash01(vx, vy, z, 41) < 0.6f)
                        {
                            volume.SetRaw(vx, vy, z, BlockType.Grass);
                            float r = Noise.Hash01(vx, vy, z, 42);
                            if (r < 0.25f)
                            {
                                volume.SetRaw(vx, vy + 1, z, r < 0.08f ? BlockType.FlowerYellow : (r < 0.14f ? BlockType.FlowerWhite : BlockType.TallGrass));
                            }
                        }
                        if (volume.Get(vx, vy - 1, z) == BlockType.Air && Noise.Hash01(vx, vy, z, 43) < 0.2f)
                        {
                            int len = 1 + (int)(Noise.Hash01(vx, vy, z, 44) * 5f);
                            for (int k = 1; k <= len && vy - k >= 0 && volume.Get(vx, vy - k, z) == BlockType.Air; k++)
                            {
                                volume.SetRaw(vx, vy - k, z, BlockType.Vine);
                            }
                        }
                    }
                }
            }

            volume.RebuildEmittersAndHeight();
            var mesher = new ChunkMesher();
            mesher.Build(volume, Vector3Int.zero, new Vector3Int(volume.SizeX, volume.SizeY, volume.SizeZ));

            var pivot = new GameObject("Letters");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = new Vector3(-width * 0.5f, -height * 0.5f, -volume.SizeZ * 0.5f);
            AddLayer(pivot.transform, mesher.Opaque, world.OpaqueMaterial, true);
            AddLayer(pivot.transform, mesher.Cutout, world.CutoutMaterial, false);

            transform.position = position;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            _basePosition = position;
        }

        private static void AddLayer(Transform parent, MeshLayer layer, Material material, bool shadows)
        {
            if (layer.VertexCount == 0)
            {
                return;
            }
            var mesh = new Mesh { name = "Title " + material.name };
            layer.ApplyTo(mesh);
            var go = new GameObject(material.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            transform.position = _basePosition + Vector3.up * Mathf.Sin(Time.time * 0.4f) * 0.4f;
        }
    }
}
