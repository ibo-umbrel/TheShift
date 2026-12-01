using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Dawnreach.Core;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Testing
{
    /// <summary>
    /// Lets automated tests see and steer the game. In a browser the state is published to
    /// window.dawnState and commands arrive through SendMessage("Game", ...). On Windows the same
    /// state goes to the log, and "-playtest" on the command line runs the bot and quits.
    /// </summary>
    public class WebBridge : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void DawnPublish(string json);
#else
        private static void DawnPublish(string json) { }
#endif

        private float publishTimer;
        private int frames;
        private float fpsWindow;
        private float fps;
        private float minFps = 999f;
        private int errorCount;
        private string lastError = "";
        private bool commandLinePlaytest;

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-playtest") commandLinePlaytest = true;
                // Lets the Windows playtest run faster than real time.
                if (args[i] == "-timescale" && i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale))
                {
                    Time.timeScale = Mathf.Clamp(scale, 0.1f, 4f);
                }
            }
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errorCount++;
                lastError = condition;
            }
        }

        private void Update()
        {
            frames++;
            fpsWindow += Time.unscaledDeltaTime;
            if (fpsWindow >= 1f)
            {
                fps = frames / fpsWindow;
                if (Time.realtimeSinceStartup > 8f) minFps = Mathf.Min(minFps, fps);
                frames = 0;
                fpsWindow = 0f;
            }

            GameRoot game = GameRoot.Instance;
            if (commandLinePlaytest && game != null && game.Phase == GamePhase.Title && game.Bot != null && !game.Bot.Active)
            {
                game.Bot.Run("full");
            }
            if (commandLinePlaytest && game != null && game.Bot != null && game.Bot.Finished)
            {
                Debug.Log("[Dawnreach] PLAYTEST " + game.Bot.Result + " " + BuildState());
                commandLinePlaytest = false;
                Application.Quit(game.Bot.Result == "success" ? 0 : 1);
            }

            publishTimer -= Time.unscaledDeltaTime;
            if (publishTimer > 0f) return;
            publishTimer = 0.25f;
            string state = BuildState();
            DawnPublish(state);
            if (Application.platform != RuntimePlatform.WebGLPlayer && commandLinePlaytest && Time.frameCount % 240 == 0) Debug.Log("[Dawnreach] state " + state);
        }

        private string BuildState()
        {
            GameRoot game = GameRoot.Instance;
            var sb = new StringBuilder(512);
            sb.Append('{');
            Field(sb, "phase", game != null ? game.Phase.ToString() : "None");
            Field(sb, "fps", fps);
            Field(sb, "minFps", minFps > 900f ? 0f : minFps);
            Field(sb, "errors", errorCount);
            Field(sb, "lastError", lastError);
            if (game != null && game.Player != null)
            {
                Vector3 p = game.Player.transform.position;
                Field(sb, "x", p.x);
                Field(sb, "y", p.y);
                Field(sb, "z", p.z);
                Field(sb, "yaw", game.Player.Yaw);
                Field(sb, "pitch", game.Player.Pitch);
                Field(sb, "grounded", game.Player.Grounded);
                Field(sb, "falling", game.Player.Falling);
                Field(sb, "falls", game.Player.FallCount);
                Field(sb, "blocks", game.Inventory.TotalBlocks);
                Field(sb, "selected", game.Inventory.Selected);
                Field(sb, "mined", game.Interaction.BlocksMined);
                Field(sb, "placed", game.Interaction.BlocksPlaced);
                Field(sb, "hasTarget", game.Interaction.HasTarget);
                Field(sb, "day", game.DayProgress);
                Field(sb, "night", game.Sky.Night);
                Field(sb, "playTime", game.PlayTime);
                Field(sb, "loadSeconds", game.LoadSeconds);
                Field(sb, "beaconY", game.Layout.BeaconPosition.y);
                Field(sb, "spawnX", game.Layout.SpawnPosition.x);
                Field(sb, "spawnY", game.Layout.SpawnPosition.y);
                Field(sb, "spawnZ", game.Layout.SpawnPosition.z);
                if (game.Whale != null)
                {
                    Field(sb, "whaleDistance", Vector3.Distance(game.Whale.Position, p));
                }
            }
            if (game != null && game.Bot != null)
            {
                Field(sb, "bot", game.Bot.Active);
                Field(sb, "botStatus", game.Bot.Status);
                Field(sb, "botResult", game.Bot.Result);
                Field(sb, "botFallbackPlacements", game.Bot.FallbackPlacements);
                Field(sb, "botAimedPlacements", game.Bot.AimedPlacements);
                Field(sb, "botFallTested", game.Bot.FallTested);
                Field(sb, "botIsland", game.Bot.IslandIndex);
            }
            sb.Length--;
            sb.Append('}');
            return sb.ToString();
        }

        private static void Field(StringBuilder sb, string name, string value)
        {
            sb.Append('"').Append(name).Append("\":\"");
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\');
                if (c == '\n' || c == '\r') { sb.Append(' '); continue; }
                sb.Append(c);
            }
            sb.Append("\",");
        }

        private static void Field(StringBuilder sb, string name, float value)
        {
            sb.Append('"').Append(name).Append("\":").Append(value.ToString("0.###", CultureInfo.InvariantCulture)).Append(',');
        }

        private static void Field(StringBuilder sb, string name, int value)
        {
            sb.Append('"').Append(name).Append("\":").Append(value).Append(',');
        }

        private static void Field(StringBuilder sb, string name, bool value)
        {
            sb.Append('"').Append(name).Append("\":").Append(value ? "true" : "false").Append(',');
        }

        // ---------- commands (SendMessage targets) ----------

        public void StartGame(string _)
        {
            GameRoot.Instance?.BeginClimb();
        }

        public void SetLook(string args)
        {
            float[] v = Parse(args);
            if (v.Length >= 2) GameRoot.Instance?.Player?.SetLook(v[0], v[1]);
        }

        public void Teleport(string args)
        {
            float[] v = Parse(args);
            if (v.Length >= 3 && GameRoot.Instance != null) GameRoot.Instance.Player.Teleport(new Vector3(v[0], v[1], v[2]), GameRoot.Instance.Player.Yaw, GameRoot.Instance.Player.Pitch);
        }

        public void SetDay(string args)
        {
            float[] v = Parse(args);
            if (v.Length >= 1 && GameRoot.Instance != null) GameRoot.Instance.DayProgress = v[0];
        }

        public void RunBot(string mode)
        {
            GameRoot.Instance?.Bot?.Run(string.IsNullOrEmpty(mode) ? "full" : mode);
        }

        public void SetTimeScale(string args)
        {
            float[] v = Parse(args);
            if (v.Length >= 1) Time.timeScale = Mathf.Clamp(v[0], 0.1f, 4f);
        }

        /// <summary>Frames a named beauty shot for screenshot checks.</summary>
        public void CameraShot(string name)
        {
            GameRoot game = GameRoot.Instance;
            if (game == null || game.Layout == null) return;
            ShotDirector.Frame(game, name);
        }

        private static float[] Parse(string args)
        {
            if (string.IsNullOrEmpty(args)) return new float[0];
            string[] parts = args.Split(',');
            var values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]);
            }
            return values;
        }
    }
}
