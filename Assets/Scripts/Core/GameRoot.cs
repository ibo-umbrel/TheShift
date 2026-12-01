using System.Collections;
using System.Collections.Generic;
using Dawnreach.Audio;
using Dawnreach.Effects;
using Dawnreach.Environment;
using Dawnreach.Player;
using Dawnreach.Testing;
using Dawnreach.UI;
using Dawnreach.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Dawnreach.Core
{
    public enum GamePhase
    {
        Loading,
        Title,
        Entering,
        Playing,
        Paused,
        Ending
    }

    /// <summary>
    /// Builds the whole game in code (world, sky, creatures, player, interface) and runs its flow:
    /// title, the climb, pausing, and the sunrise ending.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot Instance { get; private set; }

        private Camera mainCamera;
        private Light sun;
        private VoxelWorld world;
        private WorldLayout layout;
        private SkySystem sky;
        private SummitBeacon beacon;
        private SkyWhale whale;
        private DebrisSystem debris;
        private PlayerController player;
        private PlayerInteraction interaction;
        private Inventory inventory;
        private HudView hud;
        private TitleView title;
        private PanelView pausePanel;
        private PanelView endPanel;
        private CanvasScaler scaler;
        private Material voxelMaterial;
        private Material creatureMaterial;
        private readonly List<Burrling> burrlings = new List<Burrling>();

        private float dayProgress;
        private float playTime;
        private float highestY;
        private float enterTimer;
        private Vector3 enterFromPosition;
        private Quaternion enterFromRotation;
        private float endingTimer;
        private float endingStartElevation;
        private float endingStartAzimuth;
        private bool cursorWasLocked;
        private bool nightHintShown;
        private bool firstPlaceDone;
        private bool firstMineDone;

        public GamePhase Phase { get; private set; } = GamePhase.Loading;
        public PlaytestBot Bot { get; private set; }
        public VoxelWorld World => world;
        public WorldLayout Layout => layout;
        public PlayerController Player => player;
        public PlayerInteraction Interaction => interaction;
        public Inventory Inventory => inventory;
        public SkySystem Sky => sky;
        public SkyWhale Whale => whale;
        public Camera MainCamera => mainCamera;
        public float DayProgress { get => dayProgress; set => dayProgress = Mathf.Clamp01(value); }
        public float PlayTime => playTime;
        public bool CinematicCamera { get; set; }
        public float LoadSeconds { get; private set; }

        /// <summary>Hides the title interface so screenshot checks see only the world.</summary>
        public void HideTitleForShots(bool hidden)
        {
            title.TargetAlpha = hidden ? 0f : 1f;
        }

        private void Awake()
        {
            Instance = this;
            RenderSetup.ConfigurePipeline();
            mainCamera = RenderSetup.CreateCamera();
            sun = RenderSetup.CreateSun();
            RenderSetup.CreatePostProcessing();
            new GameObject("Audio").AddComponent<AudioManager>();
            BuildUi();
            gameObject.AddComponent<WebBridge>();
        }

        private void Start()
        {
            StartCoroutine(Load());
        }

        // ---------- loading ----------

        private IEnumerator Load()
        {
            float start = Time.realtimeSinceStartup;
            Texture2DArray blockArray = BlockTextureFactory.Build();
            voxelMaterial = new Material(Shader.Find("Dawnreach/Voxel")) { name = "Voxel" };
            voxelMaterial.SetTexture("_BlockArray", blockArray);
            voxelMaterial.enableInstancing = false;
            creatureMaterial = new Material(voxelMaterial) { name = "Creatures" };
            var waterMaterial = new Material(Shader.Find("Dawnreach/VoxelWater")) { name = "Water" };
            waterMaterial.SetTexture("_BlockArray", blockArray);

            sky = new GameObject("Sky").AddComponent<SkySystem>();
            sky.Initialise(sun, new Material(Shader.Find("Dawnreach/Sky")) { name = "Sky" });
            sky.CloudLevel = WorldGenerator.CloudLevel;
            yield return null;

            world = new GameObject("World").AddComponent<VoxelWorld>();
            world.Initialise(voxelMaterial, waterMaterial);
            layout = new WorldGenerator(world).Generate();
            title.SetLoading("Lighting the caves...");
            yield return null;
            world.ComputeAllLighting();
            title.SetLoading("Shaping the islands...");
            yield return null;

            // The sun sits behind the summit as seen from the first island: the goal is backlit.
            Vector3 toSummit = layout.BeaconPosition - layout.SpawnPosition;
            sky.SunAzimuth = Mathf.Atan2(toSummit.x, toSummit.z) * Mathf.Rad2Deg + 18f;
            sky.SunElevation = SkySystem.ElevationForProgress(0f);

            List<Vector3Int> occupied = world.FindOccupiedChunks();
            float frameStart = Time.realtimeSinceStartup;
            for (int i = 0; i < occupied.Count; i++)
            {
                world.BuildChunk(occupied[i]);
                if (Time.realtimeSinceStartup - frameStart > 0.05f)
                {
                    title.SetLoading($"Shaping the islands... {Mathf.RoundToInt(100f * i / occupied.Count)}%");
                    yield return null;
                    frameStart = Time.realtimeSinceStartup;
                }
            }

            title.SetLoading("Tuning the wind...");
            yield return AudioManager.Instance.Build();
            foreach (Vector3 top in layout.WaterfallTops) AudioManager.Instance.AddWaterfall(top + Vector3.down * 6f);

            new GameObject("Clouds").AddComponent<CloudSea>().Initialise(Shader.Find("Dawnreach/CloudSea"), WorldGenerator.CloudLevel, mainCamera.transform);
            beacon = new GameObject("Summit beacon").AddComponent<SummitBeacon>();
            beacon.Initialise(Shader.Find("Dawnreach/Beam"), layout.BeaconPosition, sky);
            whale = new GameObject("Sky whale").AddComponent<SkyWhale>();
            whale.Initialise(world, layout.Summit.Centre, creatureMaterial);

            BuildPlayer(blockArray);
            foreach (Vector3 spawn in layout.CritterSpawns)
            {
                var critter = new GameObject("Burrling").AddComponent<Burrling>();
                critter.Initialise(world, player.transform, creatureMaterial, spawn);
                burrlings.Add(critter);
            }
            Burrling.PlayerNoise = () => interaction != null ? interaction.Noise : 0f;

            Bot = gameObject.AddComponent<PlaytestBot>();
            Bot.Initialise(this);

            LoadSeconds = Time.realtimeSinceStartup - start;
            Debug.Log($"[Dawnreach] World ready in {LoadSeconds:0.00}s, {occupied.Count} chunks.");
            title.SetLoading("");
            title.Interactive = true;
            Phase = GamePhase.Title;
            AudioManager.Instance.MusicVolume = 0.32f;
        }

        private void BuildPlayer(Texture2DArray blockArray)
        {
            player = new GameObject("Player").AddComponent<PlayerController>();
            player.Initialise(world, mainCamera, layout.SpawnPosition, layout.SpawnYaw);
            player.ControlEnabled = false;
            inventory = new Inventory();

            debris = new GameObject("Debris").AddComponent<DebrisSystem>();
            debris.Initialise(world, voxelMaterial, mainCamera.transform);

            var overlays = new GameObject("Block overlays").AddComponent<BlockOverlays>();
            overlays.Initialise(Shader.Find("Dawnreach/Overlay"), blockArray);
            var viewmodel = new GameObject("Viewmodel").AddComponent<Viewmodel>();
            viewmodel.Initialise(player, world, voxelMaterial, mainCamera.transform);
            viewmodel.gameObject.SetActive(false);

            interaction = player.gameObject.AddComponent<PlayerInteraction>();
            interaction.Initialise(world, player, inventory, debris, viewmodel, overlays);
            interaction.Mined += (_, __) => OnFirstMine();
            interaction.Placed += (_, __) => OnFirstPlace();
            interaction.PlaceFailedEmpty += () => hud.ShowHint("empty", "Dig some blocks first, then place them", 2.5f);
            player.Respawned += () =>
            {
                AudioManager.Instance?.Play(Sfx.Land, 0.5f, 0.05f, 0.7f);
                hud.ShowHint("respawn", "The clouds carried you back. Your blocks are safe", 4f);
            };

            hud = gameObject.AddComponent<HudView>();
            hud.Initialise(uiCanvas, player, interaction, inventory, layout);
            hud.Visibility = 0f;
            highestY = player.transform.position.y;
        }

        // ---------- interface ----------

        private Transform uiCanvas;

        private void BuildUi()
        {
            var canvasGo = new GameObject("Interface");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            canvasGo.AddComponent<GraphicRaycaster>();
            uiCanvas = canvasGo.transform;
            UpdateUiScale();

            var events = new GameObject("Event system");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            title = gameObject.AddComponent<TitleView>();
            title.Initialise(uiCanvas, Application.platform != RuntimePlatform.WebGLPlayer);
            title.BeginPressed = BeginClimb;
            title.SoundToggled = () => AudioListener.volume = AudioListener.volume > 0.5f ? 0f : 1f;
            title.QuitPressed = Application.Quit;

            pausePanel = new GameObject("Pause").AddComponent<PanelView>();
            pausePanel.transform.SetParent(uiCanvas, false);
            pausePanel.Initialise(uiCanvas, "Pause panel", new Vector2(620f, 460f), true);
            pausePanel.AddButton("Start over", 0, () => UnityEngine.SceneManagement.SceneManager.LoadScene(0));
            pausePanel.AddButton("Keep climbing", 1, Resume);

            endPanel = new GameObject("Ending").AddComponent<PanelView>();
            endPanel.transform.SetParent(uiCanvas, false);
            endPanel.Initialise(uiCanvas, "End panel", new Vector2(760f, 470f), false);
            endPanel.AddButton("Climb again", 0, () => UnityEngine.SceneManagement.SceneManager.LoadScene(0));
        }

        private void UpdateUiScale()
        {
            // Snap so one UI texel (3 units) always covers a whole number of screen pixels.
            float ideal = Screen.height / 1080f;
            float snapped = Mathf.Max(1f / 3f, Mathf.Round(ideal * 3f) / 3f);
            if (Screen.width / snapped < 1280f) snapped = Mathf.Max(1f / 3f, Mathf.Floor(Screen.width / 1280f * 3f) / 3f);
            scaler.scaleFactor = snapped;
        }

        // ---------- flow ----------

        public void BeginClimb()
        {
            if (Phase != GamePhase.Title) return;
            Phase = GamePhase.Entering;
            title.TargetAlpha = 0f;
            title.Interactive = false;
            enterTimer = 0f;
            enterFromPosition = mainCamera.transform.position;
            enterFromRotation = mainCamera.transform.rotation;
            LockCursor(true);
        }

        private void LockCursor(bool locked)
        {
            if (Bot != null && Bot.Active) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Pause()
        {
            if (Phase != GamePhase.Playing) return;
            Phase = GamePhase.Paused;
            player.ControlEnabled = false;
            pausePanel.Show("Paused", "The islands will wait for you.");
            LockCursor(false);
        }

        private void Resume()
        {
            if (Phase != GamePhase.Paused) return;
            pausePanel.Hide();
            Phase = GamePhase.Playing;
            player.ControlEnabled = true;
            LockCursor(true);
        }

        private void OnFirstMine()
        {
            if (firstMineDone) return;
            firstMineDone = true;
            hud.ClearHint("dig");
            hud.ShowHint("place", "Right click to place it. Look out over an edge to build a bridge", 8f);
        }

        private void OnFirstPlace()
        {
            if (firstPlaceDone) return;
            firstPlaceDone = true;
            hud.ClearHint("place");
            hud.ShowHint("goal", "Climb toward the light at the summit", 5f);
        }

        private void Update()
        {
            if (scaler != null) UpdateUiScale();
            float dt = Time.deltaTime;
            switch (Phase)
            {
                case GamePhase.Title:
                    TitleCamera();
                    break;
                case GamePhase.Entering:
                    UpdateEntering(dt);
                    break;
                case GamePhase.Playing:
                    UpdatePlaying(dt);
                    break;
                case GamePhase.Paused:
                    if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Resume();
                    break;
                case GamePhase.Ending:
                    UpdateEnding(dt);
                    break;
            }
            if (sky != null && Phase != GamePhase.Ending && Phase != GamePhase.Loading)
            {
                sky.SunElevation = SkySystem.ElevationForProgress(dayProgress);
            }
            if (debris != null) debris.NightAmount = sky.Night;
        }

        private void TitleCamera()
        {
            if (CinematicCamera) return;
            Island start = layout.Route[0];
            Vector3 beaconPos = layout.BeaconPosition;
            Vector3 focus = new Vector3(start.Centre.x, start.EntryHeight + 4f, start.Centre.y);
            Vector3 away = focus - new Vector3(beaconPos.x, focus.y, beaconPos.z);
            away.Normalize();
            float t = Time.time;
            float swing = Mathf.Sin(t * 0.05f) * 22f;
            Vector3 offset = Quaternion.Euler(0f, swing + 25f, 0f) * away * 30f;
            Vector3 position = focus + offset + Vector3.up * (12f + Mathf.Sin(t * 0.11f) * 2f);
            Vector3 look = Vector3.Lerp(focus + Vector3.up * 6f, beaconPos, 0.42f);
            mainCamera.transform.SetParent(null);
            mainCamera.transform.position = position;
            mainCamera.transform.rotation = Quaternion.LookRotation(look - position);
            mainCamera.fieldOfView = 62f;
        }

        private void UpdateEntering(float dt)
        {
            enterTimer += dt / 1.6f;
            float t = Mathf.SmoothStep(0f, 1f, enterTimer);
            Transform head = player.Head;
            mainCamera.transform.position = Vector3.Lerp(enterFromPosition, head.position, t);
            mainCamera.transform.rotation = Quaternion.Slerp(enterFromRotation, head.rotation, t);
            mainCamera.fieldOfView = Mathf.Lerp(62f, 72f, t);
            if (enterTimer >= 1f)
            {
                player.AttachCamera();
                player.ControlEnabled = true;
                foreach (Transform child in mainCamera.transform) child.gameObject.SetActive(true);
                hud.Visibility = 1f;
                Phase = GamePhase.Playing;
                hud.ShowHint("dig", "Hold left click on the ground to dig a block", 30f);
            }
        }

        private void UpdatePlaying(float dt)
        {
            bool botDriving = Bot != null && Bot.Active;
            if (!botDriving)
            {
                player.Input.ClearFrame();
                KeyboardMouseInput.Read(player.Input, true);
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !botDriving)
            {
                Pause();
                return;
            }
            // In a browser, Escape releases the pointer before the game sees the key.
            if (!botDriving && Application.platform == RuntimePlatform.WebGLPlayer)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                if (cursorWasLocked && !locked)
                {
                    cursorWasLocked = false;
                    Pause();
                    return;
                }
                cursorWasLocked = locked;
                if (!locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) LockCursor(true);
            }

            playTime += dt;
            highestY = Mathf.Max(highestY, player.Grounded ? player.transform.position.y : highestY);
            float climb = Mathf.InverseLerp(layout.SpawnPosition.y, layout.BeaconPosition.y, highestY);
            dayProgress = Mathf.Max(dayProgress, Mathf.Max(playTime / GameConfig.DayLengthSeconds, climb * GameConfig.ClimbDrivesDusk));

            if (!nightHintShown && sky.Night > 0.4f)
            {
                nightHintShown = true;
                hud.ShowHint("night", "Night is falling. Lanterns mark the crossings", 5f);
            }

            if (Vector3.Distance(player.EyePosition, layout.BeaconPosition) < GameConfig.BeaconReachDistance + 1.2f
                || (Vector3.Distance(player.transform.position, layout.BeaconPosition) < GameConfig.BeaconReachDistance + 1f))
            {
                BeginEnding();
            }
        }

        public void BeginEnding()
        {
            if (Phase == GamePhase.Ending) return;
            Phase = GamePhase.Ending;
            player.ControlEnabled = false;
            hud.Visibility = 0f;
            beacon.Ignite();
            endingTimer = 0f;
            endingStartElevation = sky.SunElevation;
            endingStartAzimuth = sky.SunAzimuth;
            AudioManager.Instance?.Play(Sfx.Ending, 0.8f, 0f);
            AudioManager.Instance.MusicVolume = 0.12f;
            mainCamera.transform.SetParent(null);
            foreach (Transform child in mainCamera.transform) child.gameObject.SetActive(false);
            LockCursor(false);
            Debug.Log($"[Dawnreach] Summit reached after {playTime:0.0}s.");
        }

        private void UpdateEnding(float dt)
        {
            endingTimer += dt;
            // Night turns to dawn: the sun swings round below the horizon and climbs into a pink sky.
            float t = Mathf.Clamp01(endingTimer / GameConfig.EndingSunriseSeconds);
            float rise = Mathf.SmoothStep(0f, 1f, t);
            sky.SunAzimuth = endingStartAzimuth + 180f;
            sky.SunElevation = Mathf.Lerp(Mathf.Min(endingStartElevation, -12f), 9f, rise);

            Vector3 beaconPos = layout.BeaconPosition;
            float orbit = endingStartAzimuth + 180f + 160f + endingTimer * 3f;
            float radius = Mathf.Lerp(10f, 34f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(endingTimer / 10f)));
            Vector3 position = beaconPos + Quaternion.Euler(0f, orbit, 0f) * Vector3.forward * radius + Vector3.up * Mathf.Lerp(2f, 9f, rise);
            mainCamera.transform.position = Vector3.Lerp(mainCamera.transform.position, position, 1f - Mathf.Exp(-dt * 2f));
            Quaternion look = Quaternion.LookRotation(beaconPos + Vector3.up * 4f - mainCamera.transform.position);
            mainCamera.transform.rotation = Quaternion.Slerp(mainCamera.transform.rotation, look, 1f - Mathf.Exp(-dt * 3f));
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, 64f, dt);

            if (endingTimer > 7f && !endPanel.Visible)
            {
                int minutes = Mathf.FloorToInt(playTime / 60f);
                int seconds = Mathf.FloorToInt(playTime % 60f);
                string falls = player.FallCount == 1 ? "1 fall" : $"{player.FallCount} falls";
                endPanel.Show("The lantern is lit", $"Dawn reaches the isles again.\n\nClimbed in {minutes}:{seconds:00}\n{interaction.BlocksMined} blocks dug · {interaction.BlocksPlaced} placed · {falls}");
            }
        }
    }
}
