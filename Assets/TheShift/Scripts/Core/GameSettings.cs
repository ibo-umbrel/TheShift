using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift
{
    /// <summary>
    /// How the game window is shown. Fullscreen is a borderless window over the whole desktop (Direct3D 12, which
    /// the game uses, gives that even when exclusive fullscreen is asked for).
    /// </summary>
    public enum WindowMode
    {
        Fullscreen,
        Windowed
    }

    /// <summary>
    /// The player's settings: volumes, the window, frame rate and the mouse. Saved in PlayerPrefs on this computer and
    /// applied at start. Volumes and the mouse sensitivity are multipliers on top of the mix and feel in GameConfig,
    /// so 100% plays the game as tuned. Test runs (-autoplay, -screenshots and the other harness flags) use the
    /// defaults and never save, so a player's settings cannot change a test and a test cannot change them.
    /// </summary>
    public static class GameSettings
    {
        public const int VolumeStepPercent = 10;
        public const int MinSensitivityPercent = 20;
        public const int MaxSensitivityPercent = 300;
        public const int SensitivityStepPercent = 10;
        public const int MinFieldOfView = 60;
        public const int MaxFieldOfView = 100;
        public const int FieldOfViewStep = 5;
        public static readonly int[] FrameRateLimits = { 30, 60, 120, 144, 240, 0 };   // 0 is no limit
        /// <summary>The window size used the first time the game goes windowed, if the desktop is large enough.</summary>
        public static readonly Vector2Int DefaultWindowSize = new Vector2Int(1280, 720);
        private static readonly Vector2Int MinResolution = new Vector2Int(800, 600);

        private const string Prefix = "settings.";
        private static readonly string[] TestFlags = { "-autoplay", "-screenshots", "-falltest", "-lantest", "-presskit", "-coverkit", "-streamtest", "-settingstest" };

        /// <summary>Raised after any setting changes, so the audio and camera can follow.</summary>
        public static event Action Changed;

        public static int MasterVolumePercent { get; private set; } = 100;
        public static int MusicVolumePercent { get; private set; } = 100;
        public static int EffectsVolumePercent { get; private set; } = 100;
        public static int AmbienceVolumePercent { get; private set; } = 100;
        public static WindowMode Window { get; private set; } = WindowMode.Fullscreen;
        /// <summary>The chosen resolution, or zero for the desktop's own (fullscreen) or the default window size.</summary>
        public static Vector2Int Resolution { get; private set; } = Vector2Int.zero;
        public static bool VSync { get; private set; } = true;
        public static int FrameRateLimit { get; private set; }
        public static int MouseSensitivityPercent { get; private set; } = 100;
        public static bool InvertMouseY { get; private set; }
        public static int FieldOfView { get; private set; } = Mathf.RoundToInt(GameConfig.FieldOfView);

        /// <summary>True for test runs: the defaults are used and nothing is saved.</summary>
        public static bool Transient { get; private set; }

        /// <summary>Set by the settings self-test: window changes apply even in a test run.</summary>
        public static bool WindowTest { get; set; }

        private static bool _loaded;

        public static float ListenerVolume => GameConfig.MasterVolume * MasterVolumePercent / 100f;
        public static float MusicMix => GameConfig.MusicVolume * MusicVolumePercent / 100f;
        public static float EffectsMix => GameConfig.SfxVolume * EffectsVolumePercent / 100f;
        public static float AmbienceMix => GameConfig.AmbienceVolume * AmbienceVolumePercent / 100f;
        public static float MouseSensitivity => GameConfig.MouseSensitivity * MouseSensitivityPercent / 100f;

        /// <summary>True where the game can change its own window (not in the browser).</summary>
        public static bool CanChangeWindow => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Reads the saved settings once; later calls do nothing.</summary>
        public static void Load()
        {
            if (_loaded)
            {
                return;
            }
            _loaded = true;
            string[] args = System.Environment.GetCommandLineArgs();
            foreach (string flag in TestFlags)
            {
                if (Array.IndexOf(args, flag) >= 0)
                {
                    Transient = true;
                    return;
                }
            }
            MasterVolumePercent = ClampVolume(PlayerPrefs.GetInt(Prefix + "masterVolume", 100));
            MusicVolumePercent = ClampVolume(PlayerPrefs.GetInt(Prefix + "musicVolume", 100));
            EffectsVolumePercent = ClampVolume(PlayerPrefs.GetInt(Prefix + "effectsVolume", 100));
            AmbienceVolumePercent = ClampVolume(PlayerPrefs.GetInt(Prefix + "ambienceVolume", 100));
            int window = PlayerPrefs.GetInt(Prefix + "window", (int)WindowMode.Fullscreen);
            Window = Enum.IsDefined(typeof(WindowMode), window) ? (WindowMode)window : WindowMode.Fullscreen;
            Resolution = new Vector2Int(PlayerPrefs.GetInt(Prefix + "resolutionWidth", 0), PlayerPrefs.GetInt(Prefix + "resolutionHeight", 0));
            if (Resolution.x < MinResolution.x || Resolution.y < MinResolution.y)
            {
                Resolution = Vector2Int.zero;
            }
            VSync = PlayerPrefs.GetInt(Prefix + "vsync", 1) != 0;
            int limit = PlayerPrefs.GetInt(Prefix + "frameRateLimit", 0);
            FrameRateLimit = Array.IndexOf(FrameRateLimits, limit) >= 0 ? limit : 0;
            MouseSensitivityPercent = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "mouseSensitivity", 100), MinSensitivityPercent, MaxSensitivityPercent);
            InvertMouseY = PlayerPrefs.GetInt(Prefix + "invertMouseY", 0) != 0;
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "fieldOfView", Mathf.RoundToInt(GameConfig.FieldOfView)), MinFieldOfView, MaxFieldOfView);
        }

        private static int ClampVolume(int percent)
        {
            return Mathf.Clamp(percent, 0, 100);
        }

        private static void Save()
        {
            if (Transient)
            {
                return;
            }
            PlayerPrefs.SetInt(Prefix + "masterVolume", MasterVolumePercent);
            PlayerPrefs.SetInt(Prefix + "musicVolume", MusicVolumePercent);
            PlayerPrefs.SetInt(Prefix + "effectsVolume", EffectsVolumePercent);
            PlayerPrefs.SetInt(Prefix + "ambienceVolume", AmbienceVolumePercent);
            PlayerPrefs.SetInt(Prefix + "window", (int)Window);
            PlayerPrefs.SetInt(Prefix + "resolutionWidth", Resolution.x);
            PlayerPrefs.SetInt(Prefix + "resolutionHeight", Resolution.y);
            PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "frameRateLimit", FrameRateLimit);
            PlayerPrefs.SetInt(Prefix + "mouseSensitivity", MouseSensitivityPercent);
            PlayerPrefs.SetInt(Prefix + "invertMouseY", InvertMouseY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fieldOfView", FieldOfView);
            PlayerPrefs.Save();
        }

        private static void Commit(bool display)
        {
            Save();
            AudioListener.volume = ListenerVolume;
            if (display)
            {
                ApplyDisplay();
            }
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- changing settings

        public static void StepMasterVolume(int direction)
        {
            MasterVolumePercent = StepVolume(MasterVolumePercent, direction);
            Commit(false);
        }

        public static void StepMusicVolume(int direction)
        {
            MusicVolumePercent = StepVolume(MusicVolumePercent, direction);
            Commit(false);
        }

        public static void StepEffectsVolume(int direction)
        {
            EffectsVolumePercent = StepVolume(EffectsVolumePercent, direction);
            Commit(false);
        }

        public static void StepAmbienceVolume(int direction)
        {
            AmbienceVolumePercent = StepVolume(AmbienceVolumePercent, direction);
            Commit(false);
        }

        /// <summary>Steps a volume by 10%, wrapping from 100% to 0% and back so one button can reach every value.</summary>
        private static int StepVolume(int percent, int direction)
        {
            int next = percent + Math.Sign(direction) * VolumeStepPercent;
            if (next > 100)
            {
                return 0;
            }
            return next < 0 ? 100 : next;
        }

        public static void StepWindowMode(int direction)
        {
            int count = Enum.GetValues(typeof(WindowMode)).Length;
            Window = (WindowMode)(((int)Window + Math.Sign(direction) + count) % count);
            // A fullscreen size that is larger than the desktop cannot be a window: go back to the default size.
            if (Window == WindowMode.Windowed && Resolution != Vector2Int.zero && !FitsDesktop(Resolution))
            {
                Resolution = Vector2Int.zero;
            }
            Commit(true);
        }

        public static void StepResolution(int direction)
        {
            List<Vector2Int> options = ResolutionOptions();
            int index = options.IndexOf(Resolution);
            index = index < 0 ? 0 : (index + Math.Sign(direction) + options.Count) % options.Count;
            Resolution = options[index];
            Commit(true);
        }

        public static void ToggleVSync(int direction)
        {
            VSync = !VSync;
            Commit(true);
        }

        public static void StepFrameRateLimit(int direction)
        {
            int index = Array.IndexOf(FrameRateLimits, FrameRateLimit);
            index = (Mathf.Max(0, index) + Math.Sign(direction) + FrameRateLimits.Length) % FrameRateLimits.Length;
            FrameRateLimit = FrameRateLimits[index];
            Commit(true);
        }

        public static void StepMouseSensitivity(int direction)
        {
            int next = MouseSensitivityPercent + Math.Sign(direction) * SensitivityStepPercent;
            if (next > MaxSensitivityPercent)
            {
                next = MinSensitivityPercent;
            }
            else if (next < MinSensitivityPercent)
            {
                next = MaxSensitivityPercent;
            }
            MouseSensitivityPercent = next;
            Commit(false);
        }

        public static void ToggleInvertMouseY(int direction)
        {
            InvertMouseY = !InvertMouseY;
            Commit(false);
        }

        public static void StepFieldOfView(int direction)
        {
            int next = FieldOfView + Math.Sign(direction) * FieldOfViewStep;
            if (next > MaxFieldOfView)
            {
                next = MinFieldOfView;
            }
            else if (next < MinFieldOfView)
            {
                next = MaxFieldOfView;
            }
            FieldOfView = next;
            Commit(false);
        }

        public static void ResetToDefaults()
        {
            MasterVolumePercent = 100;
            MusicVolumePercent = 100;
            EffectsVolumePercent = 100;
            AmbienceVolumePercent = 100;
            Window = WindowMode.Fullscreen;
            Resolution = Vector2Int.zero;
            VSync = true;
            FrameRateLimit = 0;
            MouseSensitivityPercent = 100;
            InvertMouseY = false;
            FieldOfView = Mathf.RoundToInt(GameConfig.FieldOfView);
            Commit(true);
        }

        // ---------------------------------------------------------------- the window and frame rate

        /// <summary>The desktop's size: the largest a window can be and the size of a fullscreen game at its own resolution.</summary>
        public static Vector2Int DesktopSize
        {
            get
            {
                var display = UnityEngine.Display.main;
                int width = display != null && display.systemWidth > 0 ? display.systemWidth : Screen.currentResolution.width;
                int height = display != null && display.systemHeight > 0 ? display.systemHeight : Screen.currentResolution.height;
                return new Vector2Int(width, height);
            }
        }

        private static bool FitsDesktop(Vector2Int size)
        {
            Vector2Int desktop = DesktopSize;
            return size.x <= desktop.x && size.y <= desktop.y;
        }

        /// <summary>
        /// The resolutions to choose from: zero first (the desktop's own, or the default window size), then the
        /// monitor's modes from small to large, each size once. A window only offers sizes that fit on the desktop.
        /// </summary>
        public static List<Vector2Int> ResolutionOptions()
        {
            var options = new List<Vector2Int> { Vector2Int.zero };
            foreach (UnityEngine.Resolution mode in Screen.resolutions)
            {
                var size = new Vector2Int(mode.width, mode.height);
                if (size.x < MinResolution.x || size.y < MinResolution.y || options.Contains(size))
                {
                    continue;
                }
                if (Window == WindowMode.Windowed && !FitsDesktop(size))
                {
                    continue;
                }
                options.Add(size);
            }
            options.Sort((a, b) => a == Vector2Int.zero ? -1 : (b == Vector2Int.zero ? 1 : (a.x * a.y).CompareTo(b.x * b.y)));
            return options;
        }

        /// <summary>The size the window or screen is set to for the current choice.</summary>
        public static Vector2Int TargetSize()
        {
            if (Resolution != Vector2Int.zero)
            {
                return Resolution;
            }
            Vector2Int desktop = DesktopSize;
            if (Window != WindowMode.Windowed)
            {
                return desktop;
            }
            return FitsDesktop(DefaultWindowSize + new Vector2Int(0, 80)) ? DefaultWindowSize : new Vector2Int(desktop.x * 2 / 3, desktop.y * 2 / 3);
        }

        /// <summary>
        /// Applies the window mode, its size, VSync and the frame rate limit. Test runs keep the window they were
        /// started with, except the settings self-test.
        /// </summary>
        public static void ApplyDisplay()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync || FrameRateLimit == 0 ? -1 : FrameRateLimit;
            if (!CanChangeWindow || Application.isEditor || (Transient && !WindowTest))
            {
                return;
            }
            FullScreenMode mode = Window == WindowMode.Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            Vector2Int size = TargetSize();
            if (Screen.fullScreenMode != mode || Screen.width != size.x || Screen.height != size.y)
            {
                Screen.SetResolution(size.x, size.y, mode);
            }
        }

        // ---------------------------------------------------------------- text for the settings screen

        public static string WindowModeText => Window == WindowMode.Windowed ? "Windowed" : "Fullscreen";

        public static string ResolutionText
        {
            get
            {
                if (Resolution != Vector2Int.zero)
                {
                    return $"{Resolution.x} x {Resolution.y}";
                }
                Vector2Int size = TargetSize();
                return Window == WindowMode.Windowed ? $"Default ({size.x} x {size.y})" : $"Desktop ({size.x} x {size.y})";
            }
        }

        public static string FrameRateLimitText => VSync ? "Set by VSync" : (FrameRateLimit == 0 ? "No limit" : $"{FrameRateLimit} fps");
    }
}
