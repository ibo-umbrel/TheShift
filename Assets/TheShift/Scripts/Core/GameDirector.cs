using System.Collections;
using System.Collections.Generic;
using TheShift.Audio;
using TheShift.Environment;
using TheShift.Network;
using TheShift.Player;
using TheShift.UI;
using TheShift.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheShift
{
    public enum GameState
    {
        Loading,
        Title,
        Playing,
        Paused,
        /// <summary>The summit cutscene between two levels, while the next level streams in.</summary>
        Cutscene,
        Ending,
        Exploring
    }

    /// <summary>What happened during the last move from one level to the next, for the automated playtests.</summary>
    public sealed class LevelTransitionReport
    {
        public int FromLevel;
        public int ToLevel;
        public int UnloadedLevel;
        public float CutsceneStart;
        public float LoadStart;
        public float LoadEnd;
        public float CutsceneEnd;
        public int LoadFrames;
        public float LoadWorstFrameMs;
        public float LongestStepMs;
        public Vector3 Finish;
        public Vector3 Resume;
        public string LevelsAfterLoad = "";
        public string LevelsAfterUnload = "";
        public bool LoadedDuringCutscene => LoadStart >= CutsceneStart && LoadEnd > LoadStart && CutsceneEnd >= LoadEnd;
        public float ResumeOffset => Vector3.Distance(Finish, Resume);
    }

    /// <summary>
    /// Builds the whole game in code and runs its flow: title, the climb, pause, and the summits. The levels are one
    /// continuous world: a summit with a level after it plays a cutscene while the next level streams in, then the
    /// climb carries on from where the last one finished and the level before the previous one is unloaded. The last
    /// level's summit (and any summit in a LAN world, which stays on one level) ends with the ending screen.
    /// </summary>
    public sealed class GameDirector : MonoBehaviour
    {
        public static GameDirector Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Loading;
        public float PlayTime { get; private set; }
        public bool SummitReached { get; private set; }
        public string CurrentIslandName { get; private set; } = "";
        public GameWorld World => _world;
        public PlayerController Player => _player;
        public PlayerInteraction Interaction => _interaction;
        public FallSequence Fall => _fall;
        public DayNightCycle Cycle => _cycle;
        public WhaleController Whale => _whale;
        public Hud Hud => _hud;
        public PlayerTorch Torch => _torch;
        public LanSession Lan => _lan;
        public List<Creature> Creatures { get; } = new List<Creature>();
        public float AverageFps { get; private set; }
        public float WorstFrameMs { get; private set; }
        public bool AllowPointerPause { get; set; } = true;

        /// <summary>The last move from one level to the next, or null before the first.</summary>
        public LevelTransitionReport LastTransition { get; private set; }

        private Camera _camera;
        private GameWorld _world;
        private DayNightCycle _cycle;
        private PlayerController _player;
        private PlayerInteraction _interaction;
        private FirstPersonHands _hands;
        private PlayerTorch _torch;
        private FallSequence _fall;
        private WhaleController _whale;
        private Beacon _beacon;
        private TitleLettering _lettering;
        private Hud _hud;
        private TitleScreen _title;
        private LevelSelectScreen _levelSelect;
        private PauseMenu _pause;
        private SettingsScreen _settings;
        private EndingScreen _ending;
        private Fader _fader;
        private Canvas _canvas;
        private LanSession _lan;
        private LanBrowserScreen _lanBrowser;
        private DirectConnectScreen _directConnect;
        private LanDiscovery.Listener _lanListener;
        private PlayerTags _playerTags;

        private readonly HashSet<string> _visited = new HashSet<string>();
        private readonly HashSet<string> _hintsShown = new HashSet<string>();
        private float _titleTime;
        private Vector3 _titleFocus;
        private float _endingTime;
        private Vector3 _endingFrom;
        private Vector3 _orbitCentre;
        private bool _transitioning;
        private bool _reloading;
        private float _fpsTimer;
        private int _fpsFrames;
        private float _worstThisWindow;
        private float _lowFpsTime;
        private UniversalRenderPipelineAsset _urp;
        private Transform _envRoot;
        private float _cutsceneReturn = -1f;
        private Vector3 _cutsceneReturnFrom;
        private Quaternion _cutsceneReturnRotation;
        private float _cutsceneTimeTarget = -1f;

        // While a level streams in during the summit cutscene, generation and meshing take at most this much of each
        // frame, so the frame rate holds.
        private const float StreamFrameBudgetSeconds = 0.004f;
        private const float MinimumCutsceneSeconds = 6f;
        private const float CutsceneReturnSeconds = 1.6f;
        private const float SkyBlendSeconds = 5f;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            _lanListener?.Dispose();
            _lanListener = null;
        }

        private IEnumerator Start()
        {
            GameSettings.Load();
            GameSettings.ApplyDisplay();
            _urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            ApplyRenderScale(1f);

            BuildCamera();
            var post = new GameObject("Post").AddComponent<PostFx>();
            post.Initialise();

            _cycle = new GameObject("Day and night").AddComponent<DayNightCycle>();
            _world = new GameObject("World").AddComponent<GameWorld>();
            _world.Initialise();
            _world.RegionUnloading += OnRegionUnloading;
            LevelDefinition definition = Levels.CurrentDefinition;

            // The sun sits off to one side of the first level's climb, whatever level the scene starts on.
            LevelDefinition first = LevelCatalog.Get(Levels.First);
            Vector3 climb = first.SummitWorld - first.StartWorld;
            float summitBearing = Mathf.Atan2(climb.x, climb.z) * Mathf.Rad2Deg;
            _cycle.Initialise(summitBearing + 28f);
            _cycle.SetPreset(definition.sky, 0f);
            _cycle.TimeOfDay = GameConfig.TitleTimeOfDay;

            SoundBank.Build();
            var audio = new GameObject("Audio").AddComponent<AudioManager>();
            audio.Initialise(_camera.transform);

            new GameObject("Torch lights").AddComponent<TorchLights>();
            BuildUi();
            if (!string.IsNullOrEmpty(LanSession.LastDisconnectReason))
            {
                _title.SetNotice(LanSession.LastDisconnectReason);
                LanSession.LastDisconnectReason = null;
            }
            _title.Show();
            _title.SetLoading(0f, false);
            State = GameState.Title;
            PlaceTitleCamera(0f);
            _fader.Snap(1f);
            _fader.To(0f, 0.8f, new Color(0.1f, 0.06f, 0.08f));

            yield return null;
            _envRoot = new GameObject("Environment").transform;
            var clouds = new GameObject("Cloud sea").AddComponent<CloudSea>();
            clouds.transform.SetParent(_envRoot, false);
            clouds.Initialise(_camera.transform);

            // The current level and the one before it: the current level starts on that level's summit.
            yield return StartCoroutine(_world.BuildInitial(Levels.Current, 0.03f));
            _title.SetLoading(0.85f, false);
            WorldLayout layout = _world.Layout;

            _beacon = new GameObject("Beacon").AddComponent<Beacon>();
            _beacon.transform.SetParent(_envRoot, false);
            _beacon.Initialise(layout.Beacon);

            _whale = new GameObject("Sky whale").AddComponent<WhaleController>();
            _whale.Initialise(layout);

            BuildPlayer(layout);
            foreach (LevelRegion region in new List<LevelRegion>(_world.Regions))
            {
                yield return StartCoroutine(DressRegion(region, 0.03f));
            }
            BuildLan();

            var ambient = new GameObject("Ambient motes").AddComponent<AmbientParticles>();
            ambient.Initialise(_camera.transform, _cycle);

            _lettering = new GameObject("Title lettering").AddComponent<TitleLettering>();
            BuildTitleLettering(layout);

            _title.SetLoading(1f, true);
            Debug.Log($"[TheShift] Level {layout.Level} world ready (levels {_world.ActiveLevelList()} loaded): {_world.CountMeshVertices()} vertices, {_world.CountEmitters()} glowing blocks");
            // A level chosen from a menu was the reason for this load: go straight into its climb.
            if (Levels.BeginWhenReady)
            {
                Levels.BeginWhenReady = false;
                BeginClimb();
            }
            else if (LanSession.PendingJoin != null && _lan != null)
            {
                // Or a LAN world on this level, picked from the list on the other level's title.
                var endPoint = LanSession.PendingJoin;
                LanSession.PendingJoin = null;
                _title.SetNotice($"Joining {endPoint}");
                _lan.Join(endPoint);
            }
        }

        // ---------------------------------------------------------------- construction

        private void BuildCamera()
        {
            var go = new GameObject("Main camera");
            go.tag = "MainCamera";
            _camera = go.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.fieldOfView = GameSettings.FieldOfView;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 1400f;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = true;
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("Interface");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.6f;

            _hud = canvasGo.AddComponent<Hud>();
            _title = new TitleScreen(_canvas.transform);
            _title.OnBegin = OpenLevelSelect;
            _levelSelect = new LevelSelectScreen(_canvas.transform);
            _levelSelect.OnSelect = StartLevel;
            _levelSelect.OnBack = CloseLevelSelect;
            _title.OnQuit = Application.Quit;
            _title.OnJoinLan = OpenLanBrowser;
            _pause = new PauseMenu(_canvas.transform);
            _pause.OnResume = Resume;
            _pause.OnTitle = BackToTitle;
            _pause.OnOpenLan = OpenToLan;
            _pause.OnSettings = OpenSettings;
            _title.OnSettings = OpenSettings;
            _settings = new SettingsScreen(_canvas.transform);
            _settings.OnBack = CloseSettings;
            _lanBrowser = new LanBrowserScreen(_canvas.transform);
            _lanBrowser.OnJoin = JoinLanGame;
            _lanBrowser.OnBack = CloseLanBrowser;
            _lanBrowser.OnDirect = OpenDirectConnect;
            _directConnect = new DirectConnectScreen(_canvas.transform);
            _directConnect.OnJoin = JoinByAddress;
            _directConnect.OnBack = CloseDirectConnect;
            _ending = new EndingScreen(_canvas.transform);
            _ending.OnExplore = KeepExploring;
            _ending.OnTitle = BackToTitle;
            _fader = new Fader(_canvas.transform);
        }

        private void BuildPlayer(WorldLayout layout)
        {
            var go = new GameObject("Player");
            _player = go.AddComponent<PlayerController>();
            _player.Initialise(_world, _camera);
            _player.Teleport(layout.Spawn, layout.SpawnYaw, -5f);
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            // During the title the camera flies freely; it is parented back when the climb begins.
            _camera.transform.SetParent(null, true);

            _hands = new GameObject("Hands").AddComponent<FirstPersonHands>();
            _hands.Initialise(_player, _player.CameraRig, _world.OpaqueMaterial);
            _hands.gameObject.SetActive(false);

            _interaction = go.AddComponent<PlayerInteraction>();
            _interaction.Initialise(_player, _world, _hands);

            _torch = go.AddComponent<PlayerTorch>();
            _torch.Initialise(_player, _hands);
            _interaction.HintRequested += OnHintRequested;

            _fall = go.AddComponent<FallSequence>();
            _fall.Initialise(_player, _hands, _world);
            _fall.SetCheckpoint(layout.Spawn, layout.SpawnYaw);
            _fall.Respawned += () =>
            {
                if (_hintsShown.Add("fall"))
                {
                    _hud.ShowHint("The clouds always carry you back.", 4.5f);
                }
            };

            float startHeight = layout.Spawn.y;
            _hud.Build(_canvas.transform, _player, _interaction, layout.Beacon, startHeight);
            _hud.transform.SetAsFirstSibling();
        }

        /// <summary>
        /// The scenery that belongs to a level: its ring of distant islands, its waterfalls and its creatures, all
        /// under the level's scenery parent so they go when the level unloads.
        /// </summary>
        private IEnumerator DressRegion(LevelRegion region, float frameBudget)
        {
            var scenery = new GameObject("Distant islands").AddComponent<DistantScenery>();
            scenery.transform.SetParent(region.Dressing, false);
            yield return StartCoroutine(scenery.Build(_world, region, frameBudget));

            var falls = new GameObject("Waterfalls").AddComponent<Waterfalls>();
            falls.transform.SetParent(region.Dressing, false);
            falls.Build(region.Layout.Waterfalls, falls.transform);
            foreach (LiftSpec spec in region.Layout.Lifts)
            {
                var lift = new GameObject("Lift").AddComponent<Lift>();
                lift.transform.SetParent(region.Dressing, false);
                lift.Initialise(spec, _world);
            }
            yield return null;

            SpawnCreatures(region);
        }

        private void SpawnCreatures(LevelRegion region)
        {
            if (region.Layout.CreatureSpawns.Count == 0)
            {
                return;
            }
            var prefab = Resources.Load<GameObject>("Models/Tuft");
            var material = new Material(Resources.Load<Shader>("Shaders/ShiftVertexLit")) { name = "Tuft" };
            int i = Creatures.Count;
            foreach (var spawn in region.Layout.CreatureSpawns)
            {
                var go = new GameObject("Tuft " + i);
                go.transform.SetParent(region.Dressing, false);
                var creature = go.AddComponent<Creature>();
                creature.Initialise(_world, _player, spawn, prefab, material, i);
                Creatures.Add(creature);
                i++;
            }
        }

        private void OnRegionUnloading(LevelRegion region)
        {
            // The level's creatures go with its scenery parent; forget them first.
            Creatures.RemoveAll(c => c == null || c.transform.IsChildOf(region.Dressing));
        }

        private void BuildLan()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            _lan = new GameObject("LAN session").AddComponent<LanSession>();
            _lan.Initialise(_world, _player, _interaction, _torch, _cycle, _whale);
            _lan.Joined += OnLanJoined;
            _lan.JoinFailed += reason =>
            {
                if (_title.Shown)
                {
                    _title.SetNotice($"Could not join: {reason}");
                    return;
                }
                if (_directConnect.Shown)
                {
                    _directConnect.SetStatus($"Could not join: {reason}", false);
                    return;
                }
                _lanBrowser.SetStatus($"Could not join: {reason}");
                _lanStatusClearAt = Time.unscaledTime + 4f;
            };
            _lan.Disconnected += reason =>
            {
                LanSession.LastDisconnectReason = reason;
                BackToTitle();
            };
            _lan.Notice += message => _hud.ShowHint(message, 3.5f);
            _playerTags = new PlayerTags(_canvas.transform);
#endif
        }

        private void BuildTitleLettering(WorldLayout layout)
        {
            // Float the lettering out over the void beside the meadow, framed against the sunset.
            Vector3 spawn = layout.Spawn;
            Vector2 toSummit = new Vector2(layout.Beacon.x - spawn.x, layout.Beacon.z - spawn.z).normalized;
            float yaw = Mathf.Atan2(toSummit.x, toSummit.y) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            Vector3 eye = TitleEye(0f);
            _titleFocus = eye + rot * new Vector3(0f, 3.5f, 30f);
            _lettering.Build(_world, "The Shift", _titleFocus + Vector3.up * 2f, yaw);
        }

        private Vector3 TitleEye(float t)
        {
            WorldLayout layout = _world.Layout;
            Vector3 spawn = layout.Spawn;
            Vector2 toSummit = new Vector2(layout.Beacon.x - spawn.x, layout.Beacon.z - spawn.z).normalized;
            Vector3 back = new Vector3(-toSummit.x, 0, -toSummit.y);
            Vector3 side = new Vector3(toSummit.y, 0, -toSummit.x);
            return spawn + back * 16f + side * (4f + Mathf.Sin(t * 0.05f) * 3f) + Vector3.up * (8f + Mathf.Sin(t * 0.07f) * 1.2f);
        }

        private void PlaceTitleCamera(float t)
        {
            if (_world == null || _world.Layout == null)
            {
                return;
            }
            Vector3 focus = _titleFocus == Vector3.zero ? TitleEye(t) + Vector3.forward * 30f : _titleFocus;
            Vector3 eye = TitleEye(t);
            if (DebugTitlePullBack > 0f)
            {
                // Press renders: step back along the view so the lettering fits narrower frames.
                eye += (eye - focus).normalized * DebugTitlePullBack + Vector3.up * DebugTitlePullBack * 0.15f;
            }
            _camera.transform.position = eye;
            Quaternion look = Quaternion.LookRotation(focus - eye + Vector3.up * -4f);
            _camera.transform.rotation = look * Quaternion.Euler(Mathf.Sin(t * 0.11f) * 0.6f, Mathf.Sin(t * 0.08f) * 1.2f, 0);
        }

        // ---------------------------------------------------------------- flow

        /// <summary>Opens the level select popup over the title ("Begin the climb").</summary>
        public void OpenLevelSelect()
        {
            if (State != GameState.Title || _transitioning || _reloading || _world == null || !_world.Ready)
            {
                return;
            }
            _title.Hide();
            _levelSelect.Show();
        }

        /// <summary>Opens the settings popup over the title or the pause menu.</summary>
        public void OpenSettings()
        {
            if (State == GameState.Title && (_transitioning || _reloading))
            {
                return;
            }
            if (State != GameState.Title && State != GameState.Paused)
            {
                return;
            }
            _title.Hide();
            _pause.Hide();
            _settings.Show();
            AudioManager.Instance?.Play(SoundId.UiOpen, 0.4f);
        }

        private void CloseSettings()
        {
            if (!_settings.Shown)
            {
                return;
            }
            _settings.Hide();
            if (State == GameState.Paused)
            {
                _pause.Show();
            }
            else if (State == GameState.Title && !_transitioning && !_reloading)
            {
                _title.Show();
            }
        }

        public bool SettingsShown => _settings != null && _settings.Shown;
        public SettingsScreen Settings => _settings;
        public bool TitleShown => _title != null && _title.Shown;

        private void CloseLevelSelect()
        {
            _levelSelect.Hide();
            if (State == GameState.Title && !_transitioning && !_reloading)
            {
                _title.Show();
            }
        }

        /// <summary>
        /// Starts a level from the title or the level select: at once when its world is the one already built,
        /// otherwise after a scene reload builds that level's world.
        /// </summary>
        public void StartLevel(int level)
        {
            if (State != GameState.Title || _transitioning || _reloading || _world == null || !_world.Ready)
            {
                return;
            }
            _levelSelect.Hide();
            if (level == _world.CurrentLevel)
            {
                BeginClimb();
                return;
            }
            _title.Hide();
            LoadLevel(level);
        }

        private void LoadLevel(int level)
        {
            Levels.Select(level);
            Levels.BeginWhenReady = true;
            BackToTitle();
        }

        /// <summary>Starts the climb of the level whose world is built.</summary>
        public void BeginClimb()
        {
            if (State != GameState.Title || _transitioning || !_world.Ready || _player == null)
            {
                return;
            }
            StartCoroutine(BeginRoutine(false));
        }

        private IEnumerator BeginRoutine(bool guest)
        {
            _transitioning = true;
            LockCursor(true);
            _title.Hide();
            _levelSelect.Hide();
            AudioManager.Instance?.Play(SoundId.Whoosh, 0.4f, 0.05f, 1.1f);
            _fader.To(1f, 2.5f, new Color(1f, 0.93f, 0.86f));
            while (_fader.Alpha < 0.99f)
            {
                yield return null;
            }
            _lettering.gameObject.SetActive(false);
            _camera.transform.SetParent(_player.CameraRig, false);
            _camera.transform.localPosition = Vector3.zero;
            _camera.transform.localRotation = Quaternion.identity;
            var layout = _world.Layout;
            _player.Teleport(layout.Spawn, layout.SpawnYaw, -6f);
            _fall.SetCheckpoint(layout.Spawn, layout.SpawnYaw);
            _player.MovementEnabled = true;
            _player.LookEnabled = true;
            _interaction.InteractionEnabled = true;
            _hands.gameObject.SetActive(true);
            _cycle.TimeOfDay = guest ? _lan.WelcomeTimeOfDay : Levels.CurrentDefinition.startTimeOfDay;
            _cycle.Running = true;
            _whale.UseGamePath();
            if (guest)
            {
                _whale.PathDistance = _lan.WelcomeWhaleDistance;
            }
            PlayTime = 0f;
            State = GameState.Playing;
            _hud.Visible = true;
            _fader.To(0f, 1.2f, new Color(1f, 0.93f, 0.86f));
            _transitioning = false;
        }

        private void Pause()
        {
            if (State != GameState.Playing && State != GameState.Exploring)
            {
                return;
            }
            _stateBeforePause = State;
            _timeScaleBeforePause = Time.timeScale;
            // A LAN world keeps going for everyone else while one player has the menu open.
            if (!IsOnline)
            {
                Time.timeScale = 0f;
                _cycle.Running = false;
            }
            State = GameState.Paused;
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            _interaction.InteractionEnabled = false;
            LockCursor(false);
            RefreshLanButton();
            _pause.Show();
            AudioManager.Instance?.Play(SoundId.UiOpen, 0.4f);
        }

        private GameState _stateBeforePause = GameState.Playing;
        private float _timeScaleBeforePause = 1f;

        private void Resume()
        {
            if (State != GameState.Paused)
            {
                return;
            }
            State = _stateBeforePause;
            Time.timeScale = _timeScaleBeforePause;
            _pause.Hide();
            _player.MovementEnabled = true;
            _player.LookEnabled = true;
            _interaction.InteractionEnabled = true;
            _cycle.Running = State == GameState.Playing || IsOnline;
            LockCursor(true);
        }

        // ---------------------------------------------------------------- LAN

        public bool IsOnline => _lan != null && _lan.Online;

        private float _lanStatusClearAt = float.MaxValue;
        private float _nextLanScan;

        private void RefreshLanButton()
        {
            if (_lan == null)
            {
                _pause.SetLanState(false, "", false);
                return;
            }
            switch (_lan.Mode)
            {
                case LanMode.Host:
                    _pause.SetLanState(true, $"Open to LAN  ·  {_lan.PlayerCount} of {GameConfig.LanMaxPlayers}", false);
                    break;
                case LanMode.Offline:
                    _pause.SetLanState(true, "Open to LAN", true);
                    break;
                default:
                    _pause.SetLanState(false, "", false);
                    break;
            }
        }

        private void OpenToLan()
        {
            if (_lan == null || _lan.Mode != LanMode.Offline)
            {
                return;
            }
            bool opened = _lan.Host(out string error);
            Resume();
            _hud.ShowHint(opened
                ? $"Open to LAN at {_lan.HostAddress}:{_lan.HostPort}. Up to {GameConfig.LanMaxPlayers - 1} friends on your network can join"
                : $"Could not open to LAN: {error}", 8f);
        }

        private void OpenLanBrowser()
        {
            if (State != GameState.Title || _transitioning || !_world.Ready || _lan == null)
            {
                return;
            }
            _lanListener?.Dispose();
            _lanListener = new LanDiscovery.Listener();
            _lanBrowser.SetStatus(_lanListener.Error != null ? $"Cannot search the network: {_lanListener.Error}" : null);
            _lanBrowser.SetHosts(new List<LanHostInfo>());
            _title.Hide();
            _lanBrowser.Show();
        }

        private void CloseLanBrowser()
        {
            _lan?.CancelJoin();
            _lanListener?.Dispose();
            _lanListener = null;
            _lanBrowser.Hide();
            _title.Show();
        }

        private const string LastAddressKey = "lan.lastAddress";

        private void OpenDirectConnect()
        {
            if (!_lanBrowser.Shown || _lan == null || _lan.Mode != LanMode.Offline)
            {
                return;
            }
            try
            {
                _directConnect.Address = PlayerPrefs.GetString(LastAddressKey, "");
            }
            catch (System.Exception)
            {
                _directConnect.Address = "";
            }
            _directConnect.SetStatus("", false);
            _lanBrowser.Hide();
            _directConnect.Show();
        }

        private void CloseDirectConnect()
        {
            _lan?.CancelJoin();
            _directConnect.Hide();
            _lanBrowser.Show();
        }

        private void JoinByAddress(string text)
        {
            if (_lan == null || _lan.Mode != LanMode.Offline)
            {
                return;
            }
            if (!LanSession.TryParseAddress(text, out string host, out int port))
            {
                _directConnect.SetStatus($"Type an address like 192.168.1.20 or 192.168.1.20:{GameConfig.LanGamePort}", false);
                return;
            }
            PlayerPrefs.SetString(LastAddressKey, text.Trim());
            PlayerPrefs.Save();
            _directConnect.SetStatus($"Joining {host}:{port}", true);
            _lan.Join(host, port);
        }

        private void JoinLanGame(LanHostInfo host)
        {
            if (_lan == null || _lan.Mode != LanMode.Offline || host.Full)
            {
                return;
            }
            _lanBrowser.SetStatus($"Joining {host.WorldName}");
            _lanStatusClearAt = float.MaxValue;
            if (host.Level != _world.CurrentLevel)
            {
                // Host and guest must build the same world: switch to the host's level first, then join.
                _lanListener?.Dispose();
                _lanListener = null;
                LanSession.PendingJoin = host.EndPoint;
                Levels.Select(host.Level);
                BackToTitle();
                return;
            }
            _lan.Join(host.EndPoint);
        }

        private void OnLanJoined()
        {
            _lanListener?.Dispose();
            _lanListener = null;
            _lanBrowser.Hide();
            _lanBrowser.SetStatus(null);
            _directConnect.Hide();
            if (State == GameState.Title && !_transitioning)
            {
                StartCoroutine(BeginRoutine(true));
            }
        }

        private void UpdateLanBrowser()
        {
            if (!_lanBrowser.Shown || _lanListener == null)
            {
                return;
            }
            if (Time.unscaledTime > _lanStatusClearAt)
            {
                _lanStatusClearAt = float.MaxValue;
                _lanBrowser.SetStatus(null);
            }
            if (Time.unscaledTime >= _nextLanScan)
            {
                _nextLanScan = Time.unscaledTime + 0.5f;
                _lanBrowser.SetHosts(_lanListener.Snapshot());
            }
        }

        private void BackToTitle()
        {
            if (_reloading)
            {
                return;
            }
            _reloading = true;
            LockCursor(false);
            _fall?.ResetState();
            if (State == GameState.Paused)
            {
                Time.timeScale = _timeScaleBeforePause;
            }
            StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            _fader.To(1f, 2f, new Color(0.1f, 0.06f, 0.08f));
            while (_fader.Alpha < 0.99f)
            {
                yield return null;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void ReachSummit()
        {
            SummitReached = true;
            // A LAN world stays on its level: every player in it has to build the same world.
            if (Levels.HasNext && !IsOnline)
            {
                StartCoroutine(LevelTransition());
                return;
            }
            State = GameState.Ending;
            _endingTime = 0f;
            _endingFrom = _camera.transform.position;
            _orbitCentre = _beacon.Position;
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            _interaction.InteractionEnabled = false;
            _hands.gameObject.SetActive(false);
            _hud.Visible = false;
            _beacon.Flare();
            _camera.transform.SetParent(null, true);
            AudioManager.Instance?.Play(SoundId.Summit, 0.9f, 0f);
            AudioManager.Instance?.SetMusicVolume(0.4f);
            _ending.SetLevel(_world.CurrentLevel);
            _ending.SetStats(PlayTime, _interaction.Inventory.TotalGathered, _interaction.BlocksPlaced, _fall.FallCount);
            LockCursor(false);
            Debug.Log($"[TheShift] Level {_world.CurrentLevel} summit reached in {PlayTime:F1}s, mined {_interaction.BlocksMined}, placed {_interaction.BlocksPlaced}, falls {_fall.FallCount}");
        }

        /// <summary>
        /// The summit of a level with another after it. The camera circles the beacon while the next level streams in
        /// within a small slice of each frame; then that level becomes the current one, the level before the previous
        /// one unloads, and the camera comes back to the player, who carries on from this summit's finish, which is
        /// the next level's start and the checkpoint for falls.
        /// </summary>
        private IEnumerator LevelTransition()
        {
            int from = _world.CurrentLevel;
            LevelDefinition finished = LevelCatalog.Get(from);
            LevelDefinition next = LevelCatalog.Get(from + 1);
            var report = new LevelTransitionReport
            {
                FromLevel = from,
                ToLevel = next.number,
                UnloadedLevel = from - 1 >= Levels.First ? from - 1 : 0,
                CutsceneStart = Time.realtimeSinceStartup,
                Finish = finished.FinishWorld
            };
            LastTransition = report;

            State = GameState.Cutscene;
            _transitioning = true;
            _endingTime = 0f;
            _endingFrom = _camera.transform.position;
            _orbitCentre = _beacon.Position;
            _cutsceneReturn = -1f;
            _cutsceneTimeTarget = -1f;
            _player.MovementEnabled = false;
            _player.LookEnabled = false;
            _interaction.InteractionEnabled = false;
            _hands.gameObject.SetActive(false);
            _hud.Visible = false;
            _beacon.Flare();
            _camera.transform.SetParent(null, true);
            AudioManager.Instance?.Play(SoundId.Summit, 0.9f, 0f);
            AudioManager.Instance?.SetMusicVolume(0.4f);
            // The summit is the checkpoint from now on, even before the next level is in.
            _fall.SetCheckpoint(finished.FinishWorld, _world.Layout.FinishYaw);
            Debug.Log($"[TheShift] Level {from} summit reached in {PlayTime:F1}s, mined {_interaction.BlocksMined}, placed {_interaction.BlocksPlaced}, falls {_fall.FallCount}; streaming level {next.number} in");

            // Stream the next level in, counting frames and the worst frame while it loads.
            report.LoadStart = Time.realtimeSinceStartup;
            IEnumerator load = _world.StreamIn(next, StreamFrameBudgetSeconds);
            while (true)
            {
                float frameStart = Time.realtimeSinceStartup;
                if (!load.MoveNext())
                {
                    break;
                }
                report.LongestStepMs = Mathf.Max(report.LongestStepMs, (Time.realtimeSinceStartup - frameStart) * 1000f);
                yield return load.Current;
                report.LoadFrames++;
                report.LoadWorstFrameMs = Mathf.Max(report.LoadWorstFrameMs, Time.unscaledDeltaTime * 1000f);
            }
            LevelRegion region = _world.RegionOf(next.number);
            if (region == null)
            {
                Debug.LogError($"[TheShift] Level {next.number} did not load; staying on level {from}");
                report.LoadEnd = Time.realtimeSinceStartup;
                _transitioning = false;
                State = GameState.Ending;
                _ending.SetLevel(from);
                _ending.SetStats(PlayTime, _interaction.Inventory.TotalGathered, _interaction.BlocksPlaced, _fall.FallCount);
                LockCursor(false);
                yield break;
            }
            IEnumerator dress = DressRegion(region, StreamFrameBudgetSeconds);
            while (dress.MoveNext())
            {
                yield return dress.Current;
                report.LoadFrames++;
                report.LoadWorstFrameMs = Mathf.Max(report.LoadWorstFrameMs, Time.unscaledDeltaTime * 1000f);
            }
            report.LoadEnd = Time.realtimeSinceStartup;
            report.LevelsAfterLoad = _world.ActiveLevelList();

            // The next level is the current one now, and stays open in the level select (the test level is never kept).
            Levels.Select(next.number);
            if (next.generator != "ProvingGround")
            {
                Levels.RecordReached(next.number);
            }
            _world.SetCurrent(next.number);
            WorldLayout layout = _world.Layout;
            _beacon.MoveTo(layout.Beacon);
            _hud.SetGoal(layout.Beacon, layout.Spawn.y);
            _whale.UseLevel(layout);
            _cycle.SetPreset(next.sky, SkyBlendSeconds);
            _cutsceneTimeTarget = next.startTimeOfDay;
            _visited.Clear();

            // Then the level before the previous one goes.
            if (report.UnloadedLevel > 0)
            {
                IEnumerator unload = _world.Unload(report.UnloadedLevel, StreamFrameBudgetSeconds);
                while (unload.MoveNext())
                {
                    yield return unload.Current;
                }
            }
            report.LevelsAfterUnload = _world.ActiveLevelList();

            while (_endingTime < MinimumCutsceneSeconds)
            {
                yield return null;
            }

            // Back to the player, who stands on the finish: the next level's start.
            _player.Teleport(layout.Spawn, layout.SpawnYaw, -6f);
            _fall.SetCheckpoint(layout.Spawn, layout.SpawnYaw);
            _cutsceneReturn = 0f;
            _cutsceneReturnFrom = _camera.transform.position;
            _cutsceneReturnRotation = _camera.transform.rotation;
            while (_cutsceneReturn < 1f)
            {
                yield return null;
            }
            _camera.transform.SetParent(_player.CameraRig, false);
            _camera.transform.localPosition = Vector3.zero;
            _camera.transform.localRotation = Quaternion.identity;
            _camera.fieldOfView = GameSettings.FieldOfView;
            if (PostFx.Instance != null)
            {
                PostFx.Instance.EndingAmount = 0f;
            }
            _cutsceneReturn = -1f;
            _player.MovementEnabled = true;
            _player.LookEnabled = true;
            _interaction.InteractionEnabled = true;
            _hands.gameObject.SetActive(true);
            _hud.Visible = true;
            AudioManager.Instance?.SetMusicVolume(1f);
            SummitReached = false;
            State = GameState.Playing;
            _transitioning = false;
            _hud.ShowBanner($"Level {next.number}  ·  {next.name}", next.subtitle);
            report.CutsceneEnd = Time.realtimeSinceStartup;
            report.Resume = _player.Position;
            Debug.Log($"[TheShift] Level {next.number} begins at {report.Resume} (level {from} finished at {report.Finish}, {report.ResumeOffset:F2} m apart). Load {report.LoadEnd - report.LoadStart:F2}s over {report.LoadFrames} frames, worst frame {report.LoadWorstFrameMs:F1} ms, longest load step {report.LongestStepMs:F1} ms. Levels loaded: {report.LevelsAfterUnload}");
        }

        private void UpdateCutscene(float dt)
        {
            _endingTime += dt;
            OrbitBeacon(dt, false);
            if (_cutsceneTimeTarget >= 0f)
            {
                // The sky turns back to the start of the next level's evening along with its colours.
                _cycle.TimeOfDay = Mathf.MoveTowards(_cycle.TimeOfDay, _cutsceneTimeTarget, dt / SkyBlendSeconds);
            }
            if (_cutsceneReturn < 0f)
            {
                return;
            }
            _cutsceneReturn = Mathf.Min(1f, _cutsceneReturn + dt / CutsceneReturnSeconds);
            float f = Mathf.SmoothStep(0f, 1f, _cutsceneReturn);
            Transform rig = _player.CameraRig;
            _camera.transform.position = Vector3.Lerp(_cutsceneReturnFrom, rig.position, f);
            _camera.transform.rotation = Quaternion.Slerp(_cutsceneReturnRotation, rig.rotation, f);
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, GameSettings.FieldOfView, f);
            if (PostFx.Instance != null)
            {
                PostFx.Instance.EndingAmount *= 1f - f;
            }
        }

        private void KeepExploring()
        {
            _ending.Hide();
            State = GameState.Exploring;
            _camera.transform.SetParent(_player.CameraRig, false);
            _camera.transform.localPosition = Vector3.zero;
            _camera.transform.localRotation = Quaternion.identity;
            _player.MovementEnabled = true;
            _player.LookEnabled = true;
            _interaction.InteractionEnabled = true;
            _hands.gameObject.SetActive(true);
            _hud.Visible = true;
            _cycle.Running = true;
            AudioManager.Instance?.SetMusicVolume(1f);
            if (PostFx.Instance != null)
            {
                PostFx.Instance.EndingAmount = 0f;
            }
            LockCursor(true);
        }

        private void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            TrackPerformance(dt);
            _fader?.Tick(dt);
            _title?.Tick(dt);
            _levelSelect?.Tick(dt);
            _pause?.Tick(dt);
            _settings?.Tick(dt);
            _ending?.Tick(dt);
            _lanBrowser?.Tick(dt);
            _directConnect?.Tick(dt);
            UpdateLanBrowser();
            if (_playerTags != null)
            {
                _playerTags.Visible = _hud.Visible && (State == GameState.Playing || State == GameState.Exploring);
                _playerTags.Tick(_lan, _camera, dt);
            }

            switch (State)
            {
                case GameState.Title:
                    _titleTime += dt;
                    PlaceTitleCamera(_titleTime);
                    if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
                    {
                        if (_settings.Shown)
                        {
                            CloseSettings();
                        }
                        else if (_levelSelect.Shown)
                        {
                            CloseLevelSelect();
                        }
                    }
                    if (_world != null && !_world.Ready)
                    {
                        _title.SetLoading(_world.BuildProgress * 0.85f, false);
                    }
                    break;
                case GameState.Playing:
                case GameState.Exploring:
                    UpdatePlaying(dt);
                    break;
                case GameState.Paused:
                    if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame && !_pauseOpenedThisFrame)
                    {
                        if (_settings.Shown)
                        {
                            CloseSettings();
                        }
                        else
                        {
                            Resume();
                        }
                    }
                    break;
                case GameState.Cutscene:
                    UpdateCutscene(dt);
                    break;
                case GameState.Ending:
                    UpdateEnding(dt);
                    break;
            }
            _pauseOpenedThisFrame = false;
            if (AudioManager.Instance != null && _cycle != null)
            {
                AudioManager.Instance.NightAmount = _cycle.NightAmount;
            }
        }

        private bool _pauseOpenedThisFrame;
        private bool _hadPointerLock;

        private void UpdatePlaying(float dt)
        {
            if (State == GameState.Playing)
            {
                PlayTime += Time.deltaTime;
            }
            var input = _player.Input;
            if (input.PausePressed)
            {
                Pause();
                _pauseOpenedThisFrame = true;
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser drops pointer lock on Esc; once the lock has been held, losing it pauses the game.
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _hadPointerLock = true;
            }
            else if (_hadPointerLock && AllowPointerPause && !input.Scripted && !_transitioning)
            {
                _hadPointerLock = false;
                Pause();
                return;
            }
#endif
            if (!input.Scripted && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor(true);
            }

            TrackIslands();
            UpdateHints();

            if (State == GameState.Playing && !_fall.Active)
            {
                Vector3 beacon = _world.Layout.Beacon;
                Vector3 p = _player.Position;
                float horizontal = new Vector2(p.x - beacon.x, p.z - beacon.z).magnitude;
                if (horizontal < GameConfig.SummitReachRadius && p.y > beacon.y - 2.6f && _player.Grounded)
                {
                    ReachSummit();
                }
            }
        }

        private void TrackIslands()
        {
            if (!_player.Grounded)
            {
                return;
            }
            IslandSpec island = _world.Layout.IslandAt(_player.Position);
            if (island == null)
            {
                return;
            }
            CurrentIslandName = island.Name;
            WorldLayout layout = _world.Layout;
            if (_visited.Add(island.Name) && layout.Banners.TryGetValue(island.Name, out var names))
            {
                _hud.ShowBanner(names.name, names.sub);
                // A bell for every island after the one the climb starts on.
                if (island != layout.IslandAt(layout.Spawn))
                {
                    AudioManager.Instance?.Play(SoundId.Bell, 0.35f, 0f, island.Name == "Summit" ? 1.5f : 1f);
                }
            }
        }

        private void UpdateHints()
        {
            var inv = _interaction.Inventory;
            float t = PlayTime;
            if (_interaction.BlocksMined == 0 && t > 3.5f)
            {
                _hud.ShowHint("Hold left click on a block to mine it", 1f);
                return;
            }
            if (_interaction.BlocksPlaced == 0 && _interaction.BlocksMined > 0)
            {
                if (inv.CountAll() >= 3)
                {
                    _hud.ShowHint("Right click to place. Look down past an edge to build outward", 1f);
                }
                else
                {
                    _hud.ShowHint("Keep mining. Blocks you gather fill your pockets", 1f);
                }
                return;
            }
            if (_interaction.BlocksPlaced > 0 && _hintsShown.Add("bridge"))
            {
                _hud.ShowHint("Build across the gaps. The column of light marks the summit", 6f);
                return;
            }
            // Pressed against a wall taller than a step for a moment: explain how to climb it.
            _wallTime = FacingTallWall() && inv.CountAll() > 0 ? _wallTime + Time.deltaTime : 0f;
            if (_wallTime > 1.8f && PlayTime - _lastClimbHint > 25f && _climbHints < 3)
            {
                _lastClimbHint = PlayTime;
                _climbHints++;
                _hud.ShowHint("Place a block at the foot of the wall to make a step, or jump and place one beneath you", 7f);
                return;
            }
            if (_cycle.NightAmount > 0.5f && _hintsShown.Add("night"))
            {
                _hud.ShowHint("Night is falling. Lanterns mark the way", 6f);
                return;
            }
            foreach (var hint in _world.Layout.PlaceHints)
            {
                if (CurrentIslandName == hint.Island && _player.Position.y > hint.MinHeight && _hintsShown.Add(hint.Id))
                {
                    _hud.ShowHint(hint.Text, 6f);
                    return;
                }
            }
        }

        private float _wallTime;
        private float _lastClimbHint = -100f;
        private int _climbHints;

        private bool FacingTallWall()
        {
            if (!_player.Grounded)
            {
                return false;
            }
            Vector3 flat = _player.LookDirection;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f || _player.Input.Move.y <= 0.1f)
            {
                return false;
            }
            Vector3 ahead = _player.Position + flat.normalized * 0.8f;
            int x = Mathf.FloorToInt(ahead.x);
            int z = Mathf.FloorToInt(ahead.z);
            int y = Mathf.FloorToInt(_player.Position.y + 0.05f);
            return _world.IsSolid(x, y, z) && _world.IsSolid(x, y + 1, z);
        }

        private void OnHintRequested(string id)
        {
            if (id == "empty")
            {
                _hud.ShowHint("Your pockets are empty. Mine some blocks first", 3f);
            }
        }

        private void UpdateEnding(float dt)
        {
            _endingTime += dt;
            OrbitBeacon(dt, true);
            if (_endingTime > 3f && !_ending.Shown)
            {
                _ending.Show();
            }
        }

        /// <summary>The summit shot: the camera pulls away from the player and circles the beacon.</summary>
        private void OrbitBeacon(float dt, bool ending)
        {
            Vector3 beacon = _orbitCentre;
            float a = _endingTime * 0.08f + Mathf.Atan2(_endingFrom.z - beacon.z, _endingFrom.x - beacon.x);
            float radius = Mathf.Lerp(4f, 26f, Mathf.SmoothStep(0f, 1f, _endingTime / 6f));
            float height = Mathf.Lerp(2f, 14f, Mathf.SmoothStep(0f, 1f, _endingTime / 6f));
            Vector3 orbit = beacon + new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius);
            Vector3 pos = Vector3.Lerp(_endingFrom, orbit, Mathf.SmoothStep(0f, 1f, _endingTime / 2f));
            _camera.transform.position = pos;
            Vector3 lookAt = beacon + Vector3.up * Mathf.Lerp(2f, 10f, Mathf.Clamp01(_endingTime / 6f));
            _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, Quaternion.LookRotation(lookAt - pos), 1f - Mathf.Exp(-2f * dt));
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, 66f, dt);
            if (PostFx.Instance != null && (ending || _cutsceneReturn < 0f))
            {
                PostFx.Instance.EndingAmount = Mathf.Clamp01(1f - (_endingTime - 1f) / 5f) * 0.8f;
            }
        }

        // ---------------------------------------------------------------- performance

        private void TrackPerformance(float dt)
        {
            _fpsFrames++;
            _fpsTimer += dt;
            _worstThisWindow = Mathf.Max(_worstThisWindow, dt * 1000f);
            if (_fpsTimer >= 1f)
            {
                AverageFps = _fpsFrames / _fpsTimer;
                WorstFrameMs = _worstThisWindow;
                _fpsFrames = 0;
                _fpsTimer = 0f;
                _worstThisWindow = 0f;
                // Hold the frame rate: lower the internal resolution a step if frames run long for a few seconds.
                if (State == GameState.Playing || State == GameState.Exploring)
                {
                    _lowFpsTime = AverageFps < 55f ? _lowFpsTime + 1f : 0f;
                    if (_lowFpsTime >= 3f && _urp != null && _urp.renderScale > 0.62f)
                    {
                        ApplyRenderScale(_urp.renderScale - 0.1f);
                        _lowFpsTime = 0f;
                        Debug.Log($"[TheShift] Render scale lowered to {_urp.renderScale:F2} to hold frame rate");
                    }
                }
            }
        }

        private void ApplyRenderScale(float scale)
        {
            if (_urp == null)
            {
                return;
            }
            // Very tall screens render internally at about 1200 lines; the UI stays sharp at native size.
            float cap = Mathf.Min(1f, 1250f / Mathf.Max(1, Screen.height));
            _urp.renderScale = Mathf.Clamp(Mathf.Min(scale, cap), 0.5f, 1f);
        }

        public float RenderScale => _urp != null ? _urp.renderScale : 1f;

        // ---------------------------------------------------------------- playtest hooks

        public void DebugSetTitleCamera(Vector3 position, Vector3 lookAt)
        {
            _camera.transform.SetParent(null, true);
            _camera.transform.position = position;
            _camera.transform.rotation = Quaternion.LookRotation(lookAt - position);
        }

        /// <summary>Hides the interface and the first-person hands, for clean press screenshots.</summary>
        public void DebugSetCleanView(bool clean)
        {
            if (_canvas != null)
            {
                _canvas.enabled = !clean;
            }
            if (_hands != null && (State == GameState.Playing || State == GameState.Exploring))
            {
                _hands.gameObject.SetActive(!clean);
            }
        }

        public float DebugTitlePullBack { get; set; }

        public void DebugAttachCamera()
        {
            if (_player != null && (State == GameState.Playing || State == GameState.Exploring))
            {
                _camera.transform.SetParent(_player.CameraRig, false);
                _camera.transform.localPosition = Vector3.zero;
                _camera.transform.localRotation = Quaternion.identity;
            }
        }

        public void DebugSetTime(float t)
        {
            _cycle.TimeOfDay = Mathf.Clamp01(t);
        }

        public Camera MainCamera => _camera;

        public void DebugOpenLan()
        {
            OpenToLan();
        }

        /// <summary>Playtest hook: joins by typed address, as the Direct connect screen does.</summary>
        public void DebugJoinByAddress(string text)
        {
            OpenLanBrowser();
            OpenDirectConnect();
            _directConnect.Address = text;
            JoinByAddress(text);
        }
    }
}
