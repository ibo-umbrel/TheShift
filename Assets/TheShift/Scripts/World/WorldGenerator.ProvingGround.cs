using System.Collections.Generic;
using UnityEngine;

namespace TheShift.World
{
    /// <summary>
    /// A small test level that the automated checks append after the last real level (LevelCatalog.AppendTestLevel),
    /// so a third level can stream in and the level before the previous one can be seen to unload. It is a plain
    /// basalt walkway with three steps up to a plaza and a beacon. Never part of normal play.
    /// </summary>
    public sealed partial class WorldGenerator
    {
        private IEnumerable<object> GenerateProvingGround()
        {
            int walkTop = Mathf.FloorToInt(_def.start.y) - 1;
            int startX = Mathf.FloorToInt(_def.start.x);
            int startZ = Mathf.FloorToInt(_def.start.z);
            int cx = Mathf.FloorToInt(_def.summit.x);
            int cz = Mathf.FloorToInt(_def.summit.z);
            int floor = Mathf.RoundToInt(_def.summit.y);

            // East from the start, three wide, then north to the plaza, a block higher every eight blocks.
            for (int x = startX; x <= cx + 1; x++)
            {
                for (int z = startZ - 1; z <= startZ + 1; z++)
                {
                    PutColumn(x, walkTop, z, 3);
                }
            }
            yield return null;
            for (int z = startZ; z <= cz; z++)
            {
                int top = Mathf.Min(floor, walkTop + (z - startZ) / 8);
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    PutColumn(x, top, z, 3);
                }
            }
            yield return null;

            const int plazaRadius = 6;
            for (int x = cx - plazaRadius; x <= cx + plazaRadius; x++)
            {
                for (int z = cz - plazaRadius; z <= cz + plazaRadius; z++)
                {
                    if ((x - cx) * (x - cx) + (z - cz) * (z - cz) <= plazaRadius * plazaRadius)
                    {
                        PutColumn(x, floor, z, 4);
                    }
                }
            }
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                for (int z = cz - 1; z <= cz + 1; z++)
                {
                    Put(x, floor + 1, z, BlockType.Verdigris);
                }
            }
            _layout.Beacon = new Vector3(cx + 0.5f, floor + 2, cz + 0.5f);
            yield return null;

            _layout.Spawn = _def.start;
            _layout.SpawnYaw = 90f;
            _layout.Finish = _def.finish;
            _layout.FinishYaw = 0f;
            Vector2 startXZ = new Vector2(_def.start.x, _def.start.z);
            Vector2 summitXZ = new Vector2(cx + 0.5f, cz + 0.5f);
            _layout.Islands.Add(new IslandSpec { Name = "Proving ground", Center = startXZ, Top = walkTop, Radius = 2f, Style = IslandStyle.Stone, Reachable = true, Checkpoint = _def.start });
            _layout.Islands.Add(new IslandSpec { Name = "Summit", Center = summitXZ, Top = floor, Radius = plazaRadius, Style = IslandStyle.Summit, Reachable = true, Checkpoint = _def.finish });
            _layout.Banners["Proving ground"] = ("Proving ground", "A test level");
            _layout.Banners["Summit"] = ("Proving summit", "End of the test level");

            Vector3 corner = new Vector3(cx + 0.5f, walkTop + 1.02f, startZ + 0.5f);
            _layout.Route.Add(new RouteWaypoint(_def.start, false, "start"));
            _layout.Route.Add(new RouteWaypoint(corner, false, "corner"));
            _layout.Route.Add(new RouteWaypoint(new Vector3(cx + 0.5f, floor + 1.02f, cz - plazaRadius + 1.5f), false, "plaza"));
            _layout.Route.Add(new RouteWaypoint(_layout.Beacon + Vector3.down * 0.5f, false, "beacon"));

            Vector3 c = new Vector3(summitXZ.x, 0f, summitXZ.y);
            float under = -80f - _def.Origin.y;
            _layout.WhaleLoop = new[]
            {
                c + new Vector3(-80f, under, -80f),
                c + new Vector3(-70f, 20f, 0f),
                c + new Vector3(0f, 40f, 70f),
                c + new Vector3(70f, 30f, 0f),
                c + new Vector3(80f, under, -80f)
            };
            _layout.WhaleTitlePath = _layout.WhaleLoop;
            _layout.WhaleShotPoint = 2;
            _layout.WhaleShotLook = c + new Vector3(0f, 40f, 70f);

            AddView("start", _def.start, corner);
            AddView("summit", _def.finish, _def.start);

            foreach (object step in _v.RebuildEmittersAndHeightSteps())
            {
                yield return step;
            }
        }

        /// <summary>A basalt column with a snow top, some blocks deep, skipping cells earlier levels hold.</summary>
        private void PutColumn(int x, int top, int z, int depth)
        {
            for (int y = top - depth + 1; y <= top; y++)
            {
                Put(x, y, z, y == top ? BlockType.Snow : BlockType.Basalt);
            }
        }
    }
}
