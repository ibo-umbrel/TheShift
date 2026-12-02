using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using TheShift.World;
using UnityEngine;

namespace TheShift.Testing
{
    /// <summary>
    /// Lets automated tests talk to the game. In the browser, JavaScript sends commands with
    /// SendMessage("PlaytestBridge", "Command", "...") and reads window.__shiftStatus. On desktop the same
    /// commands come from the command line (-autoplay, -screenshots folder, -bosstest [folder], -uncapped).
    /// </summary>
    public sealed class PlaytestBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void ShiftPostStatus(string json);
        [DllImport("__Internal")] private static extern void ShiftPostEvent(string text);
#endif

        [Serializable]
        private sealed class Status
        {
            public string state;
            public bool worldReady;
            public float buildProgress;
            public float fps;
            public float worstFrameMs;
            public float renderScale;
            public int screenWidth;
            public int screenHeight;
            public float x;
            public float y;
            public float z;
            public float yaw;
            public float pitch;
            public bool grounded;
            public int inventory;
            public int selectedSlot;
            public int mined;
            public int placed;
            public int falls;
            public bool falling;
            public string island;
            public float timeOfDay;
            public float playTime;
            public bool summit;
            public float whaleX;
            public float whaleY;
            public float whaleZ;
            public float whaleDistance;
            public int creatures;
            public int creaturesFleeing;
            public string hint;
            public string botPhase;
            public int botWaypoint;
            public int botWaypoints;
            public int botTeleports;
            public bool botDone;
            public bool botFallTest;
            public string botFailure;
            public int vertices;
            public int spot;
            public string spotName;
            public int errors;
            public string bossStage;
            public string bossPhase;
            public float bossHealth;
            public int bossLodgers;
            public bool bossOnDeck;
            public string bossBot;
        }

        private readonly Status _status = new Status();
        private PlaytestBot _bot;
        private BossBot _bossBot;
        private float _timer;
        private int _errors;
        private int _spot = -1;
        private string _spotName = "";
        private static PlaytestBridge _instance;

        private static readonly string[] SpotNames = { "meadow", "steps-to-falls", "falls-pool", "skyglass-cave", "garden", "summit", "island-edge", "night", "whale", "tuft" };

        private void Awake()
        {
            _instance = this;
            gameObject.name = "PlaytestBridge";
            _bot = gameObject.AddComponent<PlaytestBot>();
            _bossBot = gameObject.AddComponent<BossBot>();
            Application.logMessageReceived += OnLog;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors++;
            }
        }

        /// <summary>
        /// Two-player LAN check on desktop: start one copy with "-lantest host" and another with "-lantest join".
        /// The host opens its world; the guest finds it on the network and joins; each mines a block and checks the
        /// other's edit arrives; then the host leaves and the guest must notice. "-lantest direct" joins by typed
        /// address (Direct connect) instead of from the list. Results go to the player log.
        /// </summary>
        private IEnumerator LanTest(GameDirector director, string role)
        {
            var lan = director.Lan;
            if (lan == null)
            {
                Debug.LogError("[LAN test] no LAN session in this build");
                yield break;
            }
            director.AllowPointerPause = false;
            Vector3Int spawn = Vector3Int.FloorToInt(director.World.Layout.Spawn);
            Vector3Int hostCell = spawn + new Vector3Int(2, -1, 0);
            Vector3Int guestCell = spawn + new Vector3Int(-2, -1, 0);
            Debug.Log($"[LAN test] role={role} host cell {hostCell}={director.World.GetBlock(hostCell)} guest cell {guestCell}={director.World.GetBlock(guestCell)}");

            if (role == "host")
            {
                director.BeginClimb();
                while (director.State != GameState.Playing)
                {
                    yield return null;
                }
                director.DebugOpenLan();
                Debug.Log($"[LAN test] host mode={lan.Mode}");
                float t = 0f;
                while (lan.PlayerCount < 2 && t < 60f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                Debug.Log($"[LAN test] host sees {lan.PlayerCount} players after {t:F1}s");
                yield return new WaitForSecondsRealtime(4f);
                lan.DebugLocalEdit(hostCell, BlockType.Air);
                Debug.Log($"[LAN test] host mined {hostCell}");
                t = 0f;
                while (director.World.GetBlock(guestCell) != BlockType.Air && t < 15f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                Debug.Log($"[LAN test] host received guest edit: {director.World.GetBlock(guestCell) == BlockType.Air}");
                foreach (var remote in lan.Remotes)
                {
                    Debug.Log($"[LAN test] host sees '{remote.DisplayName}' at {remote.transform.position} hasState={remote.HasState} torch={remote.TorchOn}");
                }
                yield return new WaitForSecondsRealtime(3f);
                Debug.Log("[LAN test] host leaving");
                yield break;
            }

            bool disconnected = false;
            lan.Disconnected += reason =>
            {
                disconnected = true;
                Debug.Log($"[LAN test] guest disconnected: {reason}");
            };
            lan.JoinFailed += reason => Debug.LogError($"[LAN test] join failed: {reason}");
            if (role == "direct")
            {
                // Direct connect: first a typo that must be refused, then the real address typed by hand.
                bool parsed = TheShift.Network.LanSession.TryParseAddress("192.168.1.20:notaport", out _, out _);
                Debug.Log($"[LAN test] bad address refused: {!parsed}");
                yield return new WaitForSecondsRealtime(3f);
                string address = "127.0.0.1:" + GameConfig.LanGamePort;
                Debug.Log($"[LAN test] direct connect to {address}");
                director.DebugJoinByAddress(address);
            }
            else
            {
                var listener = new TheShift.Network.LanDiscovery.Listener();
                float wait = 0f;
                System.Collections.Generic.List<TheShift.Network.LanHostInfo> hosts;
                do
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    wait += 0.5f;
                    hosts = listener.Snapshot();
                }
                while (hosts.Count == 0 && wait < 60f);
                listener.Dispose();
                if (hosts.Count == 0)
                {
                    Debug.LogError("[LAN test] guest found no world");
                    yield break;
                }
                Debug.Log($"[LAN test] guest found '{hosts[0].WorldName}' at {hosts[0].EndPoint} ({hosts[0].Players} of {hosts[0].MaxPlayers}) after {wait:F1}s");
                lan.Join(hosts[0].EndPoint);
            }
            float joinWait = 0f;
            while (director.State != GameState.Playing && joinWait < 20f)
            {
                joinWait += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[LAN test] guest state={director.State} mode={lan.Mode} players={lan.PlayerCount} time={director.Cycle.TimeOfDay:F3}");
            director.Torch.SetOn(true);
            float t2 = 0f;
            while (director.World.GetBlock(hostCell) != BlockType.Air && t2 < 20f)
            {
                t2 += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[LAN test] guest received host edit: {director.World.GetBlock(hostCell) == BlockType.Air}");
            lan.DebugLocalEdit(guestCell, BlockType.Air);
            Debug.Log($"[LAN test] guest mined {guestCell}");
            foreach (var remote in lan.Remotes)
            {
                Debug.Log($"[LAN test] guest sees '{remote.DisplayName}' at {remote.transform.position} hasState={remote.HasState}");
            }
            float t3 = 0f;
            while (!disconnected && t3 < 30f)
            {
                t3 += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[LAN test] guest done, noticed host leaving: {disconnected}");
        }

        public static void Event(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShiftPostEvent(text);
#endif
        }

        private IEnumerator Start()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            bool autoplay = Array.IndexOf(args, "-autoplay") >= 0;
            int shotIndex = Array.IndexOf(args, "-screenshots");
            int scaleIndex = Array.IndexOf(args, "-timescale");
            int lanIndex = Array.IndexOf(args, "-lantest");
            int bossIndex = Array.IndexOf(args, "-bosstest");
            if (!autoplay && shotIndex < 0 && lanIndex < 0 && bossIndex < 0 && Array.IndexOf(args, "-presskit") < 0 && Array.IndexOf(args, "-coverkit") < 0)
            {
                yield break;
            }
            var director = GameDirector.Instance;
            while (director == null || director.State != GameState.Title || director.World == null || !director.World.Ready || director.Player == null)
            {
                director = GameDirector.Instance;
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            if (bossIndex >= 0)
            {
                string folder = bossIndex + 1 < args.Length && !args[bossIndex + 1].StartsWith("-") ? args[bossIndex + 1] : null;
                yield return BossTest(director, folder, Array.IndexOf(args, "-uncapped") >= 0);
                Application.Quit();
                yield break;
            }
            if (lanIndex >= 0 && lanIndex + 1 < args.Length)
            {
                yield return LanTest(director, args[lanIndex + 1]);
                Application.Quit();
                yield break;
            }
            int coverIndex = Array.IndexOf(args, "-coverkit");
            if (coverIndex >= 0 && coverIndex + 1 < args.Length)
            {
                yield return CoverKit(args[coverIndex + 1]);
                Application.Quit();
                yield break;
            }
            int pressIndex = Array.IndexOf(args, "-presskit");
            if (pressIndex >= 0 && pressIndex + 1 < args.Length)
            {
                yield return PressKit(args[pressIndex + 1]);
                Application.Quit();
                yield break;
            }
            if (shotIndex >= 0 && shotIndex + 1 < args.Length)
            {
                yield return ScreenshotTour(args[shotIndex + 1]);
            }
            if (autoplay)
            {
                director.AllowPointerPause = false;
                if (scaleIndex >= 0 && scaleIndex + 1 < args.Length && float.TryParse(args[scaleIndex + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
                {
                    Time.timeScale = scale;
                }
                if (director.State == GameState.Title)
                {
                    director.BeginClimb();
                }
                yield return new WaitForSeconds(2.5f);
                _bot.Begin(false);
                float limit = 900f;
                float t = 0f;
                while (!_bot.Done && _bot.Running && t < limit)
                {
                    t += Time.unscaledDeltaTime;
                    if (Mathf.FloorToInt(t) % 10 == 0 && Mathf.FloorToInt(t - Time.unscaledDeltaTime) % 10 != 0)
                    {
                        Debug.Log($"[TheShift test] t={t:F0}s phase={_bot.Phase} pos={director.Player.Position} fps={director.AverageFps:F1} worst={director.WorstFrameMs:F1}ms");
                    }
                    yield return null;
                }
                Debug.Log($"[TheShift test] RESULT done={_bot.Done} fallTest={_bot.FallTestPassed} teleports={_bot.Teleports} playTime={director.PlayTime:F0}s mined={director.Interaction.BlocksMined} placed={director.Interaction.BlocksPlaced} errors={_errors}");
                yield return new WaitForSeconds(4f);
                Application.Quit();
            }
            else
            {
                Application.Quit();
            }
        }

        /// <summary>
        /// The boss encounter from the summit to the ending, played by the boss bot, with the frame rate measured
        /// throughout. "-uncapped" turns vertical sync off so the measurement shows the headroom above 60.
        /// </summary>
        private IEnumerator BossTest(GameDirector director, string folder, bool uncapped)
        {
            director.AllowPointerPause = false;
            director.BeginClimb();
            while (director.State != GameState.Playing)
            {
                yield return null;
            }
            if (uncapped)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            yield return new WaitForSeconds(2f);
            _bossBot.Begin(folder);
            float t = 0f;
            while (!_bossBot.Done && string.IsNullOrEmpty(_bossBot.Failure) && t < 900f)
            {
                t += Time.unscaledDeltaTime;
                if (Mathf.FloorToInt(t) % 10 == 0 && Mathf.FloorToInt(t - Time.unscaledDeltaTime) % 10 != 0)
                {
                    var boss = director.Boss;
                    Debug.Log($"[TheShift boss] t={t:F0}s bot={_bossBot.Phase} stage={(boss != null ? boss.CurrentStage.ToString() : "-")} phase={(boss != null ? boss.CurrentPhase.ToString() : "-")} health={(boss != null ? boss.Health : 0f):F0} fps={director.AverageFps:F1} worst={director.WorstFrameMs:F1}ms");
                }
                yield return null;
            }
            Debug.Log($"[TheShift boss] RESULT done={_bossBot.Done} failure=\"{_bossBot.Failure}\" falls={director.Fall.FallCount} errors={_errors} time={t:F0}s");
            yield return new WaitForSeconds(3f);
        }

        /// <summary>The title scene from a little further back, for a store cover in a squarer frame.</summary>
        private IEnumerator CoverKit(string folder)
        {
            Directory.CreateDirectory(folder);
            var director = GameDirector.Instance;
            director.DebugSetCleanView(true);
            director.DebugTitlePullBack = 14f;
            for (int k = 0; k < 10; k++)
            {
                yield return new WaitForSeconds(2.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"cover-{k}.png"), 2);
            }
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Clean, double-resolution renders of the real game for the cover, icon and store page.</summary>
        private IEnumerator PressKit(string folder)
        {
            Directory.CreateDirectory(folder);
            var director = GameDirector.Instance;
            director.AllowPointerPause = false;
            director.DebugSetCleanView(true);
            // The whale glides across the title view; take a sequence and keep the best frame.
            for (int k = 0; k < 8; k++)
            {
                yield return new WaitForSeconds(2.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"title-{k}.png"), 2);
            }
            director.DebugSetCleanView(false);
            director.BeginClimb();
            yield return new WaitForSeconds(3.5f);

            int[] spots = { 0, 2, 3, 5, 7, 8 };
            foreach (int spot in spots)
            {
                GoToSpot(spot);
                yield return new WaitForSeconds(2.5f);
                director.DebugSetCleanView(true);
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"clean-{SpotNames[spot]}.png"), 2);
                yield return new WaitForSeconds(0.5f);
                director.DebugSetCleanView(false);
            }

            // A low camera close to a tuft, framed against the sky, for the app icon.
            director.DebugSetTime(0.04f);
            // The garden's tufts live high up with open sky behind them.
            for (int c = director.Creatures.Count - 1; c >= 0 && c >= director.Creatures.Count - 2; c--)
            {
                Transform tuft = director.Creatures[c].transform;
                director.DebugSetCleanView(true);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 face = tuft.position + Vector3.up * 0.4f;
                    director.DebugSetTitleCamera(face + tuft.forward * 1.15f + Vector3.down * 0.3f, face + Vector3.up * 0.12f);
                    yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"tuft-{c}-{k}.png"), 2);
                    yield return new WaitForSeconds(1.0f);
                }
            }
            director.DebugSetCleanView(false);
            director.DebugAttachCamera();

            // The long fall: step off the meadow's rim and look back up at it.
            WorldLayout layout = director.World.Layout;
            IslandSpec meadow = layout.Find("Meadow");
            Vector2 outward = (meadow.Center - layout.Find("Steps").Center).normalized;
            Vector3 air = new Vector3(meadow.Center.x + outward.x * 17f, layout.Spawn.y + 2f, meadow.Center.y + outward.y * 17f);
            Place(air, new Vector3(meadow.Center.x, layout.Spawn.y + 6f, meadow.Center.y), 0f);
            director.Player.Input.HasLookOverride = false;
            yield return new WaitForSeconds(2.1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "hud-falling.png"));
            while (director.Fall.Active)
            {
                yield return null;
            }
            yield return new WaitForSeconds(1f);

            // Arrival: stand on the beacon's dais and let the ending play.
            director.DebugSetTime(0.82f);
            Place(layout.Beacon + new Vector3(1.5f, 0.05f, 0f), layout.Beacon + Vector3.up * 3f, 0f);
            yield return new WaitForSeconds(7f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "hud-ending.png"));
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator ScreenshotTour(string folder)
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "00-title.png"));
            yield return new WaitForSeconds(0.5f);
            var director = GameDirector.Instance;
            director.AllowPointerPause = false;
            director.BeginClimb();
            yield return new WaitForSeconds(3f);
            for (int i = 0; i < SpotNames.Length; i++)
            {
                GoToSpot(i);
                yield return new WaitForSeconds(2.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{i + 1:00}-{SpotNames[i]}.png"));
                yield return new WaitForSeconds(0.5f);
            }

            // Mid-mining: cracks, dust and debris in flight.
            GoToSpot(0);
            yield return new WaitForSeconds(1f);
            var input = director.Player.Input;
            input.Scripted = true;
            input.HasLookOverride = true;
            input.OverrideYaw = director.Player.Yaw + 30f;
            input.OverridePitch = -48f;
            input.MineHeld = true;
            yield return new WaitForSeconds(1.15f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{SpotNames.Length + 1:00}-mining.png"));
            yield return new WaitForSeconds(0.4f);
            input.MineHeld = false;
            input.Scripted = false;
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
            {
                return;
            }
            _timer = 0.25f;
            Publish();
        }

        private void Publish()
        {
            var d = GameDirector.Instance;
            if (d == null)
            {
                return;
            }
            var s = _status;
            s.state = d.State.ToString();
            s.worldReady = d.World != null && d.World.Ready;
            s.buildProgress = d.World != null ? d.World.BuildProgress : 0f;
            s.fps = d.AverageFps;
            s.worstFrameMs = d.WorstFrameMs;
            s.renderScale = d.RenderScale;
            s.screenWidth = Screen.width;
            s.screenHeight = Screen.height;
            s.errors = _errors;
            s.spot = _spot;
            s.spotName = _spotName;
            if (d.Player != null)
            {
                Vector3 p = d.Player.Position;
                s.x = p.x;
                s.y = p.y;
                s.z = p.z;
                s.yaw = d.Player.Yaw;
                s.pitch = d.Player.Pitch;
                s.grounded = d.Player.Grounded;
                s.inventory = d.Interaction.Inventory.CountAll();
                s.selectedSlot = d.Interaction.Inventory.Selected;
                s.mined = d.Interaction.BlocksMined;
                s.placed = d.Interaction.BlocksPlaced;
                s.falls = d.Fall.FallCount;
                s.falling = d.Fall.Active;
                s.island = d.CurrentIslandName;
                s.hint = d.Hud != null ? d.Hud.CurrentHint : "";
            }
            if (d.Cycle != null)
            {
                s.timeOfDay = d.Cycle.TimeOfDay;
            }
            s.playTime = d.PlayTime;
            s.summit = d.SummitReached;
            if (d.Whale != null)
            {
                Vector3 w = d.Whale.Position;
                s.whaleX = w.x;
                s.whaleY = w.y;
                s.whaleZ = w.z;
                s.whaleDistance = d.MainCamera != null ? Vector3.Distance(w, d.MainCamera.transform.position) : 0f;
            }
            s.creatures = d.Creatures.Count;
            int fleeing = 0;
            foreach (var c in d.Creatures)
            {
                if (c != null && c.IsFleeing)
                {
                    fleeing++;
                }
            }
            s.creaturesFleeing = fleeing;
            s.botPhase = _bot.Phase;
            s.botWaypoint = _bot.WaypointIndex;
            s.botWaypoints = _bot.WaypointCount;
            s.botTeleports = _bot.Teleports;
            s.botDone = _bot.Done;
            s.botFallTest = _bot.FallTestPassed;
            s.botFailure = _bot.Failure;
            var boss = d.Boss;
            s.bossStage = boss != null ? boss.CurrentStage.ToString() : "";
            s.bossPhase = boss != null ? boss.CurrentPhase.ToString() : "";
            s.bossHealth = boss != null ? boss.Health : 0f;
            s.bossLodgers = boss != null ? boss.LodgerCount : 0;
            s.bossOnDeck = boss != null && boss.PlayerOnDeck;
            s.bossBot = _bossBot.Phase;
            if (s.vertices == 0 && s.worldReady)
            {
                s.vertices = d.World.CountMeshVertices();
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            ShiftPostStatus(JsonUtility.ToJson(s));
#endif
        }

        /// <summary>Entry point for SendMessage from the browser.</summary>
        public void Command(string command)
        {
            var d = GameDirector.Instance;
            if (d == null || string.IsNullOrEmpty(command))
            {
                return;
            }
            string[] parts = command.Split(' ');
            float F(int i) => float.Parse(parts[i], CultureInfo.InvariantCulture);
            switch (parts[0])
            {
                case "begin":
                    d.AllowPointerPause = false;
                    d.BeginClimb();
                    break;
                case "bot":
                    d.AllowPointerPause = false;
                    _bot.Begin(parts.Length > 1 && parts[1] == "nofall");
                    break;
                case "look":
                    d.Player.Input.HasLookOverride = true;
                    d.Player.Input.OverrideYaw = F(1);
                    d.Player.Input.OverridePitch = F(2);
                    break;
                case "freelook":
                    d.Player.Input.HasLookOverride = false;
                    break;
                case "tp":
                    d.Player.Teleport(new Vector3(F(1), F(2), F(3)), parts.Length > 4 ? F(4) : d.Player.Yaw, parts.Length > 5 ? F(5) : 0f);
                    if (parts.Length > 5)
                    {
                        d.Player.Input.HasLookOverride = true;
                        d.Player.Input.OverrideYaw = F(4);
                        d.Player.Input.OverridePitch = F(5);
                    }
                    break;
                case "spot":
                    GoToSpot(int.Parse(parts[1], CultureInfo.InvariantCulture));
                    break;
                case "time":
                    d.DebugSetTime(F(1));
                    break;
                case "timescale":
                    Time.timeScale = F(1);
                    break;
                case "nopause":
                    d.AllowPointerPause = false;
                    break;
                case "boss":
                    // Stand at the beacon: the summit check starts the encounter.
                    Vector3 beacon = d.World.Layout.Beacon;
                    d.Player.Teleport(new Vector3(beacon.x + 1.5f, Mathf.Floor(beacon.y) - 3f + 0.02f, beacon.z + 0.5f), 0f, 0f);
                    break;
                case "bossboard":
                    d.Boss?.DebugBoard();
                    break;
                case "bossphase":
                    d.Boss?.DebugPhase(int.Parse(parts[1], CultureInfo.InvariantCulture));
                    break;
                case "bosswin":
                    d.Boss?.DebugWin();
                    break;
                case "bossbot":
                    d.AllowPointerPause = false;
                    _bossBot.Begin(null);
                    break;
                case "rideauto":
                    if (d.Boss != null)
                    {
                        d.Boss.Ride.Autopilot = true;
                    }
                    break;
            }
            Publish();
        }

        /// <summary>Puts the player at a scenic spot for screenshots.</summary>
        private void GoToSpot(int index)
        {
            var d = GameDirector.Instance;
            WorldLayout layout = d.World.Layout;
            _spot = index;
            _spotName = index >= 0 && index < SpotNames.Length ? SpotNames[index] : "";
            Vector3 beacon = layout.Beacon;
            IslandSpec steps = layout.Find("Steps");
            IslandSpec falls = layout.Find("Falls");
            IslandSpec hollow = layout.Find("Hollow");
            IslandSpec garden = layout.Find("Garden");
            IslandSpec meadow = layout.Find("Meadow");
            d.DebugSetTime(0.04f);
            d.DebugAttachCamera();
            switch (index)
            {
                case 0:
                    Place(layout.Spawn, beacon, -2f);
                    break;
                case 1:
                    Place(steps.Checkpoint, Flat(falls.Center, 72f), 0f);
                    break;
                case 2:
                {
                    var wf = layout.Waterfalls[0];
                    Vector3 side = new Vector3(wf.Outward.z, 0, -wf.Outward.x);
                    Vector3 stand = wf.Lip + wf.Outward * 9f + side * 3.5f;
                    stand.y = d.World.TopSolidY(Mathf.FloorToInt(stand.x), Mathf.FloorToInt(stand.z), 90) + 1.02f;
                    Place(stand, wf.Lip + Vector3.down * 5f, 0f);
                    break;
                }
                case 3:
                {
                    Vector2 toFalls = (falls.Center - hollow.Center).normalized;
                    float theta = Mathf.Atan2(toFalls.y, toFalls.x) + 0.45f * 1.3f * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    Vector3 stand = new Vector3(hollow.Center.x + dir.x * 7.2f, 0, hollow.Center.y + dir.y * 7.2f);
                    int floor = Mathf.FloorToInt(80 + 0.45f * (hollow.Top - 80));
                    stand.y = d.World.TopSolidY(Mathf.FloorToInt(stand.x), Mathf.FloorToInt(stand.z), floor + 2) + 1.02f;
                    Place(stand, new Vector3(hollow.Center.x, 85f, hollow.Center.y), 0f);
                    break;
                }
                case 4:
                    Place(garden.Checkpoint, beacon + Vector3.up * 8f, 0f);
                    break;
                case 5:
                    Place(beacon + new Vector3(4f, -2f, -4f), Flat(meadow.Center, 50f), 0f);
                    break;
                case 6:
                {
                    Vector2 dir = (meadow.Center - steps.Center).normalized;
                    Vector3 edge = new Vector3(meadow.Center.x, 0, meadow.Center.y);
                    for (float t = 0f; t < 30f; t += 0.5f)
                    {
                        Vector3 probe = new Vector3(meadow.Center.x + dir.x * t, 0, meadow.Center.y + dir.y * t);
                        int top = d.World.TopSolidY(Mathf.FloorToInt(probe.x), Mathf.FloorToInt(probe.z), 80);
                        if (top < 30)
                        {
                            break;
                        }
                        edge = new Vector3(probe.x, top + 1.02f, probe.z);
                    }
                    edge -= new Vector3(dir.x, 0, dir.y) * 0.8f;
                    Place(edge, edge + new Vector3(dir.x, 0, dir.y) * 30f + Vector3.down * 26f, 0f);
                    break;
                }
                case 7:
                    d.DebugSetTime(0.86f);
                    Place(garden.Checkpoint, beacon + Vector3.up * 4f, 0f);
                    break;
                case 9:
                {
                    var tuft = d.Creatures.Count > 0 ? d.Creatures[0].transform : null;
                    if (tuft != null)
                    {
                        Vector3 front = tuft.position + tuft.forward * 2.4f;
                        front.y = d.World.TopSolidY(Mathf.FloorToInt(front.x), Mathf.FloorToInt(front.z), Mathf.FloorToInt(tuft.position.y) + 3) + 1.02f;
                        Place(front - Vector3.up * 0.9f + Vector3.up * 0.9f, tuft.position + Vector3.up * 0.3f, 0f);
                    }
                    break;
                }
                case 8:
                {
                    d.Whale.DebugJumpTo(4);
                    IslandSpec summitIsland = layout.Find("Summit");
                    Place(summitIsland.Checkpoint, new Vector3(118f, 166f, 92f), 0f);
                    break;
                }
            }
        }

        private static Vector3 Flat(Vector2 xz, float y)
        {
            return new Vector3(xz.x, y, xz.y);
        }

        private static void Place(Vector3 feet, Vector3 lookAt, float pitchOffset)
        {
            var d = GameDirector.Instance;
            Vector3 eye = feet + Vector3.up * GameConfig.EyeHeight;
            Vector3 dir = lookAt - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg + pitchOffset;
            d.Player.Teleport(feet, yaw, pitch);
            d.Player.Input.HasLookOverride = true;
            d.Player.Input.OverrideYaw = yaw;
            d.Player.Input.OverridePitch = pitch;
        }
    }
}
