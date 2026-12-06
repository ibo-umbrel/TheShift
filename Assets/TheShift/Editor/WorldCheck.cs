using System.Collections.Generic;
using System.Text;
using TheShift.Environment;
using TheShift.World;
using UnityEditor;
using UnityEngine;

namespace TheShift.EditorTools
{
    /// <summary>
    /// Sanity checks on the generated world of every level. Batch: -executeMethod TheShift.EditorTools.WorldCheck.Run
    /// Reports how close the sky whale's paths come to any island block.
    /// </summary>
    public static class WorldCheck
    {
        [MenuItem("The Shift/Check world")]
        public static void Run()
        {
            var report = new StringBuilder();
            for (int level = Levels.First; level <= Levels.Last; level++)
            {
                Check(level, report);
            }
            Debug.Log("[TheShift] World check\n" + report);
        }

        private static void Check(int level, StringBuilder report)
        {
            var volume = new VoxelVolume(GameConfig.WorldSizeX, GameConfig.WorldSizeY, GameConfig.WorldSizeZ);
            var layout = new WorldGenerator(volume, GameConfig.WorldSeed, level).Generate();
            int reachable = layout.Islands.FindAll(i => i.Reachable).Count;
            report.AppendLine($"level {level}: {reachable} islands on the climb, {layout.Route.Count} route waypoints, beacon {layout.Beacon}, spawn {layout.Spawn}, {volume.Emitters.Count} glowing blocks");
            foreach (bool title in new[] { false, true })
            {
                var samples = WhaleController.SamplePath(title ? layout.WhaleTitlePath : layout.WhaleLoop, 24);
                var worst = new List<(float d, Vector3 p)>();
                foreach (var p in samples)
                {
                    worst.Add((Clearance(volume, p, 40), p));
                }
                worst.Sort((a, b) => a.d.CompareTo(b.d));
                report.AppendLine($"{(title ? "title" : "loop")} path: closest block {worst[0].d:F1} m");
                for (int i = 0; i < 6; i++)
                {
                    report.AppendLine($"   {worst[i].d:F1} m at {worst[i].p}");
                }
            }
        }

        private static float Clearance(VoxelVolume v, Vector3 p, int radius)
        {
            int cx = Mathf.FloorToInt(p.x);
            int cy = Mathf.FloorToInt(p.y);
            int cz = Mathf.FloorToInt(p.z);
            float best = radius;
            for (int y = cy - radius; y <= cy + radius; y += 1)
            {
                for (int z = cz - radius; z <= cz + radius; z += 1)
                {
                    for (int x = cx - radius; x <= cx + radius; x += 1)
                    {
                        if (!v.IsSolid(x, y, z))
                        {
                            continue;
                        }
                        float d = Vector3.Distance(p, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                        if (d < best)
                        {
                            best = d;
                        }
                    }
                }
            }
            return best;
        }
    }
}
