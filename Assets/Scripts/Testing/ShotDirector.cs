using Dawnreach.Core;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Testing
{
    /// <summary>Named camera framings used by the screenshot checks (only while on the title screen).</summary>
    public static class ShotDirector
    {
        public static void Frame(GameRoot game, string name)
        {
            WorldLayout layout = game.Layout;
            Camera cam = game.MainCamera;
            if (name == "release")
            {
                game.CinematicCamera = false;
                game.HideTitleForShots(false);
                return;
            }
            game.CinematicCamera = true;
            game.HideTitleForShots(true);
            cam.transform.SetParent(null);
            cam.fieldOfView = 70f;
            Vector3 beacon = layout.BeaconPosition;
            Vector3 position;
            Vector3 look;
            float day = 0.12f;

            switch (name)
            {
                case "start":
                {
                    position = layout.SpawnPosition + Vector3.up * 1.62f;
                    look = position + Quaternion.Euler(0f, layout.SpawnYaw, 0f) * new Vector3(0f, -0.08f, 1f);
                    break;
                }
                case "vista":
                {
                    Island start = layout.Route[0];
                    Vector3 c = new Vector3(start.Centre.x, start.EntryHeight, start.Centre.y);
                    Vector3 away = (c - new Vector3(beacon.x, c.y, beacon.z)).normalized;
                    position = c + away * 26f + Vector3.up * 22f + Vector3.Cross(away, Vector3.up) * 12f;
                    look = Vector3.Lerp(c, beacon, 0.5f);
                    break;
                }
                case "waterfall":
                {
                    Island island = layout.Route[2];
                    Vector3 c = new Vector3(island.Centre.x, island.ExitHeight, island.Centre.y);
                    Vector3 fall = c;
                    float best = float.MaxValue;
                    foreach (Vector3 w in layout.WaterfallTops)
                    {
                        float d = Vector2.Distance(new Vector2(w.x, w.z), island.Centre);
                        if (d < best) { best = d; fall = w; }
                    }
                    Vector3 outward = new Vector3(fall.x - c.x, 0f, fall.z - c.z).normalized;
                    Vector3 side = Vector3.Cross(outward, Vector3.up);
                    position = fall + outward * 22f + side * 14f + Vector3.down * 4f;
                    look = fall + Vector3.down * 10f - side * 2f;
                    break;
                }
                case "cave":
                {
                    Island island = layout.Route[3];
                    int count = island.RouteWaypoints.Count;
                    int i = Mathf.Clamp(Mathf.RoundToInt(count * 0.36f), 0, count - 1);
                    int j = Mathf.Clamp(i + 10, 0, count - 1);
                    position = island.RouteWaypoints[i] + Vector3.up * 1.5f;
                    look = island.RouteWaypoints[j] + Vector3.up * 1.2f;
                    break;
                }
                case "whale":
                {
                    Transform whale = game.Whale.transform;
                    Vector3 side = whale.right;
                    position = whale.position + side * 70f + Vector3.down * 4f;
                    look = whale.position;
                    day = 0.3f;
                    break;
                }
                case "dusk":
                {
                    Island island = layout.Route[3];
                    position = new Vector3(island.Centre.x, island.ExitHeight + 6f, island.Centre.y);
                    look = new Vector3(beacon.x, beacon.y - 10f, beacon.z);
                    day = 0.56f;
                    break;
                }
                case "night":
                {
                    Island island = layout.Route[4];
                    position = new Vector3(island.Centre.x, island.ExitHeight + 5f, island.Centre.y) - (new Vector3(beacon.x, 0, beacon.z) - new Vector3(island.Centre.x, 0, island.Centre.y)).normalized * 6f;
                    look = beacon + Vector3.up * 8f;
                    day = 0.97f;
                    break;
                }
                case "summit":
                {
                    Island start = layout.Route[layout.Route.Count - 2];
                    Vector3 from = new Vector3(start.Centre.x, beacon.y, start.Centre.y);
                    Vector3 dir = (from - beacon).normalized;
                    position = beacon + dir * 36f + Vector3.up * 4f;
                    look = beacon + Vector3.down * 12f;
                    day = 0.4f;
                    break;
                }
                default:
                    position = cam.transform.position;
                    look = position + cam.transform.forward;
                    break;
            }
            game.DayProgress = day;
            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(look - position);
        }
    }
}
