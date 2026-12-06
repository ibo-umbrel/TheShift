using System.Collections.Generic;
using TheShift.Audio;
using UnityEngine;

namespace TheShift.Testing
{
    /// <summary>
    /// Listens to the game's mixed output during a desktop test run ("-audiowatch") and logs every stretch where the
    /// sound drops away, with the state of the ambience and music loops and the fall at that moment. The ambience bed
    /// and wind always play during the climb, so the output should never go quiet except in the pause menu.
    /// </summary>
    public sealed class AudioWatch : MonoBehaviour
    {
        // Output level (RMS of the mixed samples) below which a frame counts as silent.
        private const float SilentLevel = 0.0025f;
        // How long the output must stay silent before it is logged as a dropout.
        private const float DropoutSeconds = 0.3f;
        // Loops whose own level falling this far below normal counts as the ambience being cut.
        private const float AmbienceCutFraction = 0.25f;

        private readonly float[] _samples = new float[1024];
        private readonly List<float> _levels = new List<float>();
        private AudioSource _wind;
        private AudioSource _bed;
        private float _silentSince = -1f;
        private float _ambienceCutSince = -1f;
        private float _normalAmbience;
        private float _watched;

        public int Dropouts { get; private set; }
        public float LongestDropout { get; private set; }
        public int AmbienceCuts { get; private set; }
        public float LongestAmbienceCut { get; private set; }
        public int GroundedWhileFalling { get; private set; }
        public int NaNFrames { get; private set; }
        private bool _groundedThisFall;
        private float _nanSince = -1f;
        private int _nanEvents;
        private AudioSource _whale;
        private AudioClip _lastWhaleClip;
        private readonly Dictionary<string, int> _whaleSongs = new Dictionary<string, int>();
        // Each whale song is first played once directly, so every variant is heard whatever the whale picks later.
        private int _songCheckVariant = -1;
        private float _songCheckUntil;
        private AudioSource _songCheckSource;
        private readonly List<string> _songCheckResults = new List<string>();
        private int _songCheckNaN;

        private void Update()
        {
            var d = GameDirector.Instance;
            if (d == null || d.Player == null || (d.State != GameState.Playing && d.State != GameState.Exploring))
            {
                return;
            }
            if (_wind == null || _bed == null)
            {
                FindLoops();
                return;
            }
            float now = Time.unscaledTime;
            _watched += Time.unscaledDeltaTime;
            TrackWhaleSongs();

            AudioListener.GetOutputData(_samples, 0);
            double sum = 0.0;
            foreach (float s in _samples)
            {
                sum += s * s;
            }
            float level = Mathf.Sqrt((float)(sum / _samples.Length));
            UpdateSongCheck(now, level);
            if (float.IsNaN(level) || float.IsInfinity(level))
            {
                // Not-a-number samples in the mix: report which sources were playing when they appeared.
                NaNFrames++;
                if (_nanSince < 0f)
                {
                    _nanSince = now;
                    _nanEvents++;
                    if (_nanEvents <= 12)
                    {
                        Debug.Log($"[TheShift audio] output is NaN: {Describe(d)}{System.Environment.NewLine}{Sources()}");
                    }
                }
                return;
            }
            if (_nanSince >= 0f)
            {
                if (_nanEvents <= 12)
                {
                    Debug.Log($"[TheShift audio] output NaN for {now - _nanSince:F2}s, now {level:F4}: {Describe(d)}");
                }
                _nanSince = -1f;
            }
            _levels.Add(level);

            if (level < SilentLevel)
            {
                if (_silentSince < 0f)
                {
                    _silentSince = now;
                }
            }
            else if (_silentSince >= 0f)
            {
                EndDropout(now - _silentSince);
                _silentSince = -1f;
            }

            // The bed and wind together: what the ambience is set to right now, against its usual level.
            float ambience = (_wind.isPlaying ? _wind.volume : 0f) + (_bed.isPlaying ? _bed.volume : 0f);
            if (!d.Fall.Active)
            {
                _normalAmbience = Mathf.Max(_normalAmbience * 0.9995f, ambience);
            }
            bool cut = _normalAmbience > 0f && ambience < _normalAmbience * AmbienceCutFraction;
            if (cut && _ambienceCutSince < 0f)
            {
                _ambienceCutSince = now;
                Debug.Log($"[TheShift audio] ambience cut begins: {Describe(d)}");
            }
            else if (!cut && _ambienceCutSince >= 0f)
            {
                float length = now - _ambienceCutSince;
                AmbienceCuts++;
                LongestAmbienceCut = Mathf.Max(LongestAmbienceCut, length);
                Debug.Log($"[TheShift audio] ambience cut ends after {length:F2}s: {Describe(d)}");
                _ambienceCutSince = -1f;
            }

            // The long fall is only meant for a real drop into the clouds: standing on blocks during it is a false fall.
            if (d.Fall.IsFalling && d.Player.Grounded && !_groundedThisFall)
            {
                _groundedThisFall = true;
                GroundedWhileFalling++;
                Debug.Log($"[TheShift audio] fall sequence running while standing on ground: {Describe(d)}");
            }
            if (!d.Fall.Active)
            {
                _groundedThisFall = false;
            }
        }

        private void EndDropout(float length)
        {
            if (length < DropoutSeconds)
            {
                return;
            }
            Dropouts++;
            LongestDropout = Mathf.Max(LongestDropout, length);
            Debug.Log($"[TheShift audio] output silent for {length:F2}s: {Describe(GameDirector.Instance)}");
        }

        private void TrackWhaleSongs()
        {
            if (_whale == null)
            {
                return;
            }
            if (!_whale.isPlaying || _whale.clip == null)
            {
                _lastWhaleClip = null;
                return;
            }
            if (_whale.clip == _lastWhaleClip)
            {
                return;
            }
            _lastWhaleClip = _whale.clip;
            _whaleSongs.TryGetValue(_whale.clip.name, out int count);
            _whaleSongs[_whale.clip.name] = count + 1;
            Debug.Log($"[TheShift audio] whale sings {_whale.clip.name} ({_whale.clip.length:F1}s)");
        }

        /// <summary>Plays each whale song for a few seconds on its own source and counts NaN output while it plays.</summary>
        private void UpdateSongCheck(float now, float level)
        {
            const int variants = 3;
            if (_songCheckVariant >= variants)
            {
                return;
            }
            if (_songCheckVariant >= 0 && (float.IsNaN(level) || float.IsInfinity(level)))
            {
                _songCheckNaN++;
            }
            if (_songCheckVariant >= 0 && now < _songCheckUntil)
            {
                return;
            }
            if (_songCheckVariant >= 0)
            {
                _songCheckResults.Add($"WhaleCall_{_songCheckVariant}:{(_songCheckNaN == 0 ? "ok" : _songCheckNaN + " NaN frames")}");
                Debug.Log($"[TheShift audio] song check WhaleCall_{_songCheckVariant}: NaN frames {_songCheckNaN}");
                _songCheckSource.Stop();
            }
            _songCheckVariant++;
            _songCheckNaN = 0;
            if (_songCheckVariant >= variants)
            {
                Destroy(_songCheckSource);
                return;
            }
            if (_songCheckSource == null)
            {
                _songCheckSource = gameObject.AddComponent<AudioSource>();
                _songCheckSource.spatialBlend = 0f;
                _songCheckSource.volume = 0.3f;
            }
            _songCheckSource.clip = SoundBank.Get(SoundId.WhaleCall, _songCheckVariant);
            _songCheckSource.Play();
            _songCheckUntil = now + 2.5f;
        }

        private void FindLoops()
        {
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            {
                if (source.name == "Sky whale")
                {
                    _whale = source;
                }
                if (source.name == "Wind")
                {
                    _wind = source;
                }
                else if (source.name == "Ambient bed")
                {
                    _bed = source;
                }
            }
        }

        private string Describe(GameDirector d)
        {
            int playing = 0;
            int virtualVoices = 0;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude))
            {
                if (source.isPlaying)
                {
                    playing++;
                    if (source.isVirtual)
                    {
                        virtualVoices++;
                    }
                }
            }
            var p = d.Player;
            float fallIntensity = AudioManager.Instance != null ? AudioManager.Instance.FallIntensity : 0f;
            return $"t={d.PlayTime:F1} pos={p.Position} vy={p.Velocity.y:F1} grounded={p.Grounded} fallActive={d.Fall.Active} " +
                $"falling={d.Fall.IsFalling} fallIntensity={fallIntensity:F2} wind={Loop(_wind)} bed={Loop(_bed)} " +
                $"playing={playing} virtual={virtualVoices} timeScale={Time.timeScale:F2}";
        }

        private static string Sources()
        {
            var lines = new System.Text.StringBuilder();
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude))
            {
                if (!s.isPlaying)
                {
                    continue;
                }
                lines.Append($"    {s.name}: clip={(s.clip != null ? s.clip.name : "none")} vol={s.volume:F3} pitch={s.pitch:F3} blend={s.spatialBlend:F2} " +
                    $"pos={s.transform.position} time={s.time:F2} min={s.minDistance:F1} max={s.maxDistance:F1} rolloff={s.rolloffMode}{System.Environment.NewLine}");
            }
            return lines.ToString();
        }

        private static string Loop(AudioSource s)
        {
            return s == null ? "none" : $"{s.volume:F3}/{(s.isPlaying ? (s.isVirtual ? "virtual" : "on") : "off")}";
        }

        /// <summary>One line with the totals, for the end of a run.</summary>
        public string Summary()
        {
            float median = 0f;
            float low = 0f;
            if (_levels.Count > 0)
            {
                var sorted = new List<float>(_levels);
                sorted.Sort();
                median = sorted[sorted.Count / 2];
                low = sorted[sorted.Count / 100];
            }
            var songs = new List<string>();
            foreach (var pair in _whaleSongs)
            {
                songs.Add($"{pair.Key}x{pair.Value}");
            }
            string open = _ambienceCutSince >= 0f ? $" (one still open for {Time.unscaledTime - _ambienceCutSince:F1}s)" : "";
            return $"watched={_watched:F0}s dropouts={Dropouts} longestDropout={LongestDropout:F2}s ambienceCuts={AmbienceCuts}{open} " +
                $"longestAmbienceCut={LongestAmbienceCut:F2}s nanFrames={NaNFrames} nanEvents={_nanEvents} groundedWhileFalling={GroundedWhileFalling} " +
                $"songCheck=[{string.Join(" ", _songCheckResults)}] whaleSang=[{string.Join(" ", songs)}] medianLevel={median:F4} level1pct={low:F4}";
        }
    }
}
