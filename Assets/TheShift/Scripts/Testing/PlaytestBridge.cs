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
    /// commands come from the command line (-autoplay, -screenshots folder).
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
            public int level;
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
            public string spotNames;
            public int errors;
            // The continuous world: which levels are loaded, the checkpoint, and the last move between levels.
            public string loadedLevels;
            public int loadedCount;
            public int maxLoadedCount;
            public int loadingLevel;
            public int lastLevel;
            public float checkpointX;
            public float checkpointY;
            public float checkpointZ;
            public float fallLine;
            public string fallTests;
            public int levelsClimbed;
            public int transitionFrom;
            public int transitionTo;
            public int transitionUnloaded;
            public bool transitionLoadedDuringCutscene;
            public float transitionLoadSeconds;
            public float transitionCutsceneSeconds;
            public int transitionLoadFrames;
            public float transitionLoadWorstFrameMs;
            public float transitionLongestStepMs;
            public float transitionResumeOffset;
            public float transitionFinishX;
            public float transitionFinishY;
            public float transitionFinishZ;
            public string transitionLevelsAfterLoad;
            public string transitionLevelsAfterUnload;
            public int cutsceneFrames;
            public float cutsceneAverageFps;
            public float cutsceneWorstFrameMs;
        }

        private readonly Status _status = new Status();
        private PlaytestBot _bot;
        private float _timer;
        private int _errors;
        private int _spot = -1;
        private string _spotName = "";
        private static PlaytestBridge _instance;
        private int _maxLoaded;
        private int _cutsceneFrames;
        private float _cutsceneSeconds;
        private float _cutsceneWorstMs;

        /// <summary>The current level's screenshot views, as its generator describes them.</summary>
        private static string[] Spots
        {
            get
            {
                var d = GameDirector.Instance;
                if (d == null || d.World == null || d.World.Layout == null)
                {
                    return new string[0];
                }
                var views = d.World.Layout.Views;
                var names = new string[views.Count];
                for (int i = 0; i < views.Count; i++)
                {
                    names[i] = views[i].Name;
                }
                return names;
            }
        }

        private void Awake()
        {
            _instance = this;
            gameObject.name = "PlaytestBridge";
            _bot = gameObject.AddComponent<PlaytestBot>();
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

        /// <summary>
        /// The settings self-test (-settingstest [folder]): opens the settings from the title, steps the rows the way a
        /// player does and checks each change took effect: the volumes on the listener, the window mode and size, VSync
        /// and the frame rate limit, and the field of view on the player's camera once the climb begins. Saves nothing.
        /// Ends with a [TheShift test] SETTINGS line; with a folder, also saves pictures of the screen.
        /// </summary>
        private IEnumerator SettingsTest(GameDirector director, string folder)
        {
            int failures = 0;
            void Check(bool ok, string what)
            {
                Debug.Log($"[TheShift test] settings {(ok ? "ok" : "FAIL")}: {what}");
                if (!ok)
                {
                    failures++;
                }
            }
            IEnumerator Settle(float seconds)
            {
                float t = 0f;
                while (t < seconds)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            UI.UIButton RowStartingWith(string text)
            {
                foreach (UI.UIButton row in director.Settings.DebugRows)
                {
                    if (row.Label.Text.StartsWith(text, StringComparison.Ordinal))
                    {
                        return row;
                    }
                }
                return null;
            }

            GameSettings.WindowTest = true;
            Vector2Int startSize = new Vector2Int(Screen.width, Screen.height);
            FullScreenMode startMode = Screen.fullScreenMode;
            Debug.Log($"[TheShift test] settings start: {startMode} {startSize.x}x{startSize.y}, desktop {GameSettings.DesktopSize}, {GameSettings.ResolutionOptions().Count} resolution choices");

            director.OpenSettings();
            yield return Settle(1f);
            Check(director.SettingsShown && !director.TitleShown, "settings open over the title");
            int expectedRows = GameSettings.CanChangeWindow ? 11 : 9;
            Check(director.Settings.DebugRows.Count == expectedRows, $"{director.Settings.DebugRows.Count} rows");
            if (folder != null)
            {
                Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "settings.png"));
                yield return Settle(0.5f);
            }

            RowStartingWith("Master volume").Step(-1);
            Check(GameSettings.MasterVolumePercent == 90 && Mathf.Abs(AudioListener.volume - GameConfig.MasterVolume * 0.9f) < 0.001f, $"master volume 90%, listener {AudioListener.volume:F3}");
            RowStartingWith("Master volume").Step(1);
            RowStartingWith("Master volume").Step(1);
            Check(GameSettings.MasterVolumePercent == 0 && AudioListener.volume == 0f, "master volume wraps from 100% to 0% and mutes");
            RowStartingWith("Master volume").Activate();
            Check(GameSettings.MasterVolumePercent == 10, "a click steps the volume forward");
            RowStartingWith("Music").Step(-1);
            Check(GameSettings.MusicVolumePercent == 90 && Mathf.Abs(GameSettings.MusicMix - GameConfig.MusicVolume * 0.9f) < 0.001f, "music 90%");
            RowStartingWith("Effects").Step(-1);
            Check(GameSettings.EffectsVolumePercent == 90, "effects 90%");
            RowStartingWith("Wind and water").Step(-1);
            Check(GameSettings.AmbienceVolumePercent == 90, "wind and water 90%");
            RowStartingWith("Mouse sensitivity").Step(1);
            Check(GameSettings.MouseSensitivityPercent == 110 && Mathf.Abs(GameSettings.MouseSensitivity - GameConfig.MouseSensitivity * 1.1f) < 0.0001f, "mouse sensitivity 110%");
            RowStartingWith("Invert mouse").Step(1);
            Check(GameSettings.InvertMouseY, "invert mouse on");
            RowStartingWith("Field of view").Step(1);
            Check(GameSettings.FieldOfView == Mathf.RoundToInt(GameConfig.FieldOfView) + GameSettings.FieldOfViewStep, $"field of view {GameSettings.FieldOfView}");
            Check(RowStartingWith("Field of view").Label.Text.EndsWith(GameSettings.FieldOfView.ToString(), StringComparison.Ordinal), "the row shows the new value");

            UI.UIButton frameRow = RowStartingWith("Frame rate limit");
            Check(!frameRow.Interactable, "frame rate limit is set by VSync while VSync is on");
            RowStartingWith("VSync").Step(1);
            Check(!GameSettings.VSync && QualitySettings.vSyncCount == 0 && frameRow.Interactable, "VSync off");
            frameRow.Step(1);
            Check(GameSettings.FrameRateLimit == 30 && Application.targetFrameRate == 30, $"frame rate limit 30, target {Application.targetFrameRate}");
            yield return Settle(0.5f);
            int frames = 0;
            float elapsed = 0f;
            while (elapsed < 2f)
            {
                elapsed += Time.unscaledDeltaTime;
                frames++;
                yield return null;
            }
            float fps = frames / elapsed;
            Check(fps < 36f, $"the limit holds: {fps:F1} fps");
            RowStartingWith("VSync").Step(1);
            Check(GameSettings.VSync && QualitySettings.vSyncCount == 1 && Application.targetFrameRate == -1, "VSync back on");

            if (GameSettings.CanChangeWindow)
            {
                UI.UIButton windowRow = RowStartingWith("Window");
                windowRow.Step(1);
                yield return Settle(2f);
                Vector2Int size = GameSettings.TargetSize();
                Check(GameSettings.Window == WindowMode.Windowed && Screen.fullScreenMode == FullScreenMode.Windowed, $"windowed: {Screen.fullScreenMode}");
                Check(Screen.width == size.x && Screen.height == size.y, $"window size {Screen.width}x{Screen.height}, wanted {size.x}x{size.y}");
                if (folder != null)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, "settings-windowed.png"));
                    yield return Settle(0.5f);
                }
                RowStartingWith("Resolution").Step(1);
                yield return Settle(2f);
                Vector2Int chosen = GameSettings.Resolution;
                Check(chosen != Vector2Int.zero && Screen.width == chosen.x && Screen.height == chosen.y, $"window resized to {Screen.width}x{Screen.height}, chose {chosen.x}x{chosen.y}");
                RowStartingWith("Resolution").Step(-1);
                yield return Settle(2f);
                size = GameSettings.TargetSize();
                Check(GameSettings.Resolution == Vector2Int.zero && Screen.width == size.x && Screen.height == size.y, $"back to the default window {Screen.width}x{Screen.height}");
                windowRow.Step(1);
                yield return Settle(2.5f);
                Vector2Int desktop = GameSettings.DesktopSize;
                Check(Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == desktop.x && Screen.height == desktop.y, $"fullscreen: {Screen.fullScreenMode} {Screen.width}x{Screen.height}, desktop {desktop.x}x{desktop.y}");
            }

            // The field of view reaches the player's camera once the climb begins.
            director.Settings.OnBack();
            yield return Settle(1f);
            Check(!director.SettingsShown && director.TitleShown, "Back returns to the title");
            director.BeginClimb();
            yield return Settle(4f);
            Check(director.Player != null && Mathf.Abs(director.Player.Camera.fieldOfView - GameSettings.FieldOfView) < 1f, $"player camera field of view {(director.Player != null ? director.Player.Camera.fieldOfView : 0f):F1}");

            GameSettings.ResetToDefaults();
            Check(GameSettings.MasterVolumePercent == 100 && GameSettings.FieldOfView == Mathf.RoundToInt(GameConfig.FieldOfView) && !GameSettings.InvertMouseY && GameSettings.Window == WindowMode.Fullscreen, "reset to defaults");
            yield return Settle(1.5f);
            Debug.Log($"[TheShift test] SETTINGS passed={failures == 0} failures={failures} errors={_errors} final={Screen.fullScreenMode} {Screen.width}x{Screen.height}");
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
            int levelIndex = Array.IndexOf(args, "-level");
            bool fallTest = Array.IndexOf(args, "-falltest") >= 0;
            int settingsIndex = Array.IndexOf(args, "-settingstest");
            if (Array.IndexOf(args, "-streamtest") >= 0)
            {
                // A small third level after the last real one, so level N-1 can be seen to unload.
                LevelCatalog.AppendTestLevel();
            }
            if (!autoplay && !fallTest && shotIndex < 0 && lanIndex < 0 && settingsIndex < 0 && Array.IndexOf(args, "-presskit") < 0 && Array.IndexOf(args, "-coverkit") < 0)
            {
                yield break;
            }
            var director = GameDirector.Instance;
            // A level picked with -level reloads the scene and comes back here already playing it.
            while (director == null || (director.State != GameState.Title && director.State != GameState.Playing) || director.World == null || !director.World.Ready || director.Player == null)
            {
                director = GameDirector.Instance;
                yield return null;
            }
            if (levelIndex >= 0 && levelIndex + 1 < args.Length && int.TryParse(args[levelIndex + 1], out int level) && level != director.World.CurrentLevel)
            {
                director.StartLevel(level);
                yield break;
            }
            yield return new WaitForSeconds(2f);
            if (settingsIndex >= 0)
            {
                string folder = settingsIndex + 1 < args.Length && !args[settingsIndex + 1].StartsWith("-") ? args[settingsIndex + 1] : null;
                yield return SettingsTest(director, folder);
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
            if (fallTest)
            {
                // The fall line, high drops onto blocks and repeated falls with respawn, without the climb.
                director.AllowPointerPause = false;
                if (director.State == GameState.Title)
                {
                    director.BeginClimb();
                }
                yield return new WaitForSeconds(2.5f);
                yield return _bot.FallChecksOnly();
                Debug.Log($"[TheShift test] FALLTEST level={director.World.CurrentLevel} passed={_bot.FallTestPassed} falls={director.Fall.FallCount} errors={_errors} fps={director.AverageFps:F1} worst={director.WorstFrameMs:F1}ms");
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            if (autoplay)
            {
                director.AllowPointerPause = false;
                AudioWatch audioWatch = Array.IndexOf(args, "-audiowatch") >= 0 ? gameObject.AddComponent<AudioWatch>() : null;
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
                float limit = 1800f;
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
                Debug.Log($"[TheShift test] RESULT done={_bot.Done} level={director.World.CurrentLevel} levelsClimbed={_bot.LevelsClimbed} fallTest={_bot.FallTestPassed} fallTests={_bot.FallTests} teleports={_bot.Teleports} playTime={director.PlayTime:F0}s mined={director.Interaction.BlocksMined} placed={director.Interaction.BlocksPlaced} maxLoadedLevels={_maxLoaded} loaded={director.World.ActiveLevelList()} cutsceneFrames={_cutsceneFrames} cutsceneFps={(_cutsceneSeconds > 0f ? _cutsceneFrames / _cutsceneSeconds : 0f):F1} cutsceneWorst={_cutsceneWorstMs:F1}ms errors={_errors} failure={_bot.Failure}");
                LevelTransitionReport tr = director.LastTransition;
                if (tr != null)
                {
                    Debug.Log($"[TheShift test] TRANSITION {tr.FromLevel}->{tr.ToLevel} loadedDuringCutscene={tr.LoadedDuringCutscene} load={tr.LoadEnd - tr.LoadStart:F2}s frames={tr.LoadFrames} worstFrame={tr.LoadWorstFrameMs:F1}ms longestStep={tr.LongestStepMs:F1}ms cutscene={tr.CutsceneEnd - tr.CutsceneStart:F2}s finish={tr.Finish} resume={tr.Resume} offset={tr.ResumeOffset:F3} afterLoad={tr.LevelsAfterLoad} afterUnload={tr.LevelsAfterUnload} unloaded={tr.UnloadedLevel}");
                }
                if (audioWatch != null)
                {
                    Debug.Log($"[TheShift audio] RESULT {audioWatch.Summary()}");
                }
                yield return new WaitForSeconds(4f);
                Application.Quit();
            }
            else
            {
                Application.Quit();
            }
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

            string[] pressSpots = { "meadow", "falls-pool", "skyglass-cave", "summit", "night", "whale" };
            foreach (string name in pressSpots)
            {
                int spot = Array.IndexOf(Spots, name);
                if (spot < 0)
                {
                    continue;
                }
                GoToSpot(spot);
                yield return new WaitForSeconds(2.5f);
                director.DebugSetCleanView(true);
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"clean-{Spots[spot]}.png"), 2);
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

            // The long fall: step off the starting island's rim, away from the climb, and look back up at it.
            WorldLayout layout = director.World.Layout;
            IslandSpec start = layout.IslandAt(layout.Spawn) ?? layout.Islands[0];
            Vector3 firstStop = layout.Route.Count > 1 ? layout.Route[1].Position : layout.Beacon;
            Vector2 outward = new Vector2(layout.Spawn.x - firstStop.x, layout.Spawn.z - firstStop.z).normalized;
            Vector3 air = new Vector3(start.Center.x + outward.x * 17f, layout.Spawn.y + 2f, start.Center.y + outward.y * 17f);
            Place(air, new Vector3(start.Center.x, layout.Spawn.y + 6f, start.Center.y), 0f);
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
            string[] spots = Spots;
            for (int i = 0; i < spots.Length; i++)
            {
                GoToSpot(i);
                yield return new WaitForSeconds(2.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{i + 1:00}-{spots[i]}.png"));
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
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{spots.Length + 1:00}-mining.png"));
            yield return new WaitForSeconds(0.4f);
            input.MineHeld = false;
            input.Scripted = false;
        }

        private void Update()
        {
            var director = GameDirector.Instance;
            if (director != null && director.World != null)
            {
                _maxLoaded = Mathf.Max(_maxLoaded, director.World.ActiveRegionCount);
                if (director.State == GameState.Cutscene)
                {
                    _cutsceneFrames++;
                    _cutsceneSeconds += Time.unscaledDeltaTime;
                    _cutsceneWorstMs = Mathf.Max(_cutsceneWorstMs, Time.unscaledDeltaTime * 1000f);
                }
            }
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
            s.level = d.World != null && d.World.Layout != null ? d.World.CurrentLevel : Levels.Current;
            s.lastLevel = Levels.Last;
            s.spotNames = string.Join(",", Spots);
            if (d.World != null)
            {
                s.loadedLevels = d.World.ActiveLevelList();
                s.loadedCount = d.World.ActiveRegionCount;
                s.maxLoadedCount = _maxLoaded;
                s.loadingLevel = d.World.LoadingLevel;
            }
            if (d.Fall != null)
            {
                s.checkpointX = d.Fall.Checkpoint.x;
                s.checkpointY = d.Fall.Checkpoint.y;
                s.checkpointZ = d.Fall.Checkpoint.z;
                s.fallLine = d.Fall.LastFallLine;
            }
            s.fallTests = _bot.FallTests;
            s.levelsClimbed = _bot.LevelsClimbed;
            s.cutsceneFrames = _cutsceneFrames;
            s.cutsceneAverageFps = _cutsceneSeconds > 0f ? _cutsceneFrames / _cutsceneSeconds : 0f;
            s.cutsceneWorstFrameMs = _cutsceneWorstMs;
            LevelTransitionReport tr = d.LastTransition;
            if (tr != null)
            {
                s.transitionFrom = tr.FromLevel;
                s.transitionTo = tr.ToLevel;
                s.transitionUnloaded = tr.UnloadedLevel;
                s.transitionLoadedDuringCutscene = tr.LoadedDuringCutscene;
                s.transitionLoadSeconds = tr.LoadEnd - tr.LoadStart;
                s.transitionCutsceneSeconds = tr.CutsceneEnd > 0f ? tr.CutsceneEnd - tr.CutsceneStart : 0f;
                s.transitionLoadFrames = tr.LoadFrames;
                s.transitionLoadWorstFrameMs = tr.LoadWorstFrameMs;
                s.transitionLongestStepMs = tr.LongestStepMs;
                s.transitionResumeOffset = tr.CutsceneEnd > 0f ? tr.ResumeOffset : -1f;
                s.transitionFinishX = tr.Finish.x;
                s.transitionFinishY = tr.Finish.y;
                s.transitionFinishZ = tr.Finish.z;
                s.transitionLevelsAfterLoad = tr.LevelsAfterLoad;
                s.transitionLevelsAfterUnload = tr.LevelsAfterUnload;
            }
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
                case "level":
                    d.AllowPointerPause = false;
                    d.StartLevel(int.Parse(parts[1], CultureInfo.InvariantCulture));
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
                    // By number or by the view's name.
                    GoToSpot(int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int spotIndex) ? spotIndex : Array.IndexOf(Spots, parts[1]));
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
                case "streamtest":
                    LevelCatalog.AppendTestLevel();
                    break;
                case "summit":
                {
                    // Straight to the current level's beacon dais, to start the summit cutscene in tests.
                    Vector3 beacon = d.World.Layout.Beacon;
                    d.Player.Teleport(beacon + new Vector3(1.5f, 0.05f, 0f), d.Player.Yaw, 0f);
                    break;
                }
            }
            Publish();
        }

        /// <summary>Puts the player at one of the current level's screenshot views.</summary>
        private void GoToSpot(int index)
        {
            var d = GameDirector.Instance;
            WorldLayout layout = d.World.Layout;
            if (index < 0 || index >= layout.Views.Count)
            {
                return;
            }
            ViewSpot view = layout.Views[index];
            _spot = index;
            _spotName = view.Name;
            d.DebugSetTime(view.TimeOfDay);
            d.DebugAttachCamera();
            switch (view.Kind)
            {
                case ViewKind.Whale:
                    d.Whale.DebugJumpTo(layout.WhaleShotPoint);
                    Place(view.Feet, view.LookAt, view.PitchOffset);
                    break;
                case ViewKind.Tuft:
                {
                    // In front of a creature of this level, looking at it.
                    Transform tuft = null;
                    foreach (var creature in d.Creatures)
                    {
                        if (creature != null && layout.IslandAt(creature.transform.position) != null)
                        {
                            tuft = creature.transform;
                            break;
                        }
                    }
                    if (tuft == null)
                    {
                        Place(view.Feet, view.LookAt, view.PitchOffset);
                        break;
                    }
                    Vector3 front = tuft.position + tuft.forward * 2.4f;
                    front.y = d.World.TopSolidY(Mathf.FloorToInt(front.x), Mathf.FloorToInt(front.z), Mathf.FloorToInt(tuft.position.y) + 3) + 1.02f;
                    Place(front, tuft.position + Vector3.up * 0.3f, 0f);
                    break;
                }
                default:
                    Place(view.Feet, view.LookAt, view.PitchOffset);
                    break;
            }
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
