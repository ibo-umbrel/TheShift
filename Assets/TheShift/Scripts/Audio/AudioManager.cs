using TheShift.World;
using UnityEngine;

namespace TheShift.Audio
{
    /// <summary>Plays one-shots with variation, keeps the world's ambience alive and runs the generative music.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const int PoolSize = 24;
        // Lower numbers win when Unity runs out of voices: the bed of the mix must never drop out under effects.
        private const int AmbiencePriority = 16;
        private const int MusicPriority = 32;
        private const int EffectPriority = 128;
        private AudioSource[] _pool;

        private AudioSource _wind;
        private AudioSource _bed;
        private AudioSource _fallWind;
        private AudioSource _crickets;
        private AudioSource _musicPad;
        private AudioSource[] _musicNotes;
        private int _noteIndex;

        private Transform _listener;
        private float _nextNote;
        private float _nextPad;
        private float _nextBird;
        private int _chordIndex;
        private float _musicVolume = 1f;
        private float _duckUntil;
        private float _duck = 1f;

        public float FallIntensity { get; set; }
        public float NightAmount { get; set; }
        public bool MusicEnabled { get; set; } = true;

        // D major pentatonic over a slow I - vi - IV - V style cycle, expressed as semitone offsets from D.
        private static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21 };
        private static readonly int[] ChordRoots = { 0, -3, 5, 7 };

        private void Awake()
        {
            Instance = this;
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        }

        /// <summary>
        /// Unity resets its audio system when the output device changes (headphones, a Bluetooth headset, a monitor's
        /// speakers): every source stops and the synthesised clips lose their samples, so the game would stay silent.
        /// Rebuild the clips, give every source its new clip and start the loops again.
        /// </summary>
        private void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            var replacements = SoundBank.Rebuild();
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
            {
                if (source.clip == null || !replacements.TryGetValue(source.clip, out AudioClip fresh))
                {
                    continue;
                }
                source.clip = fresh;
                if (source.loop && source.isActiveAndEnabled)
                {
                    source.Play();
                }
            }
            foreach (AudioClip old in replacements.Keys)
            {
                Destroy(old);
            }
        }

        public void Initialise(Transform listener)
        {
            _listener = listener;
            AudioListener.volume = GameSettings.ListenerVolume;
            _pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"Sfx {i}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f;
                s.maxDistance = 40f;
                s.priority = EffectPriority;
                _pool[i] = s;
            }
            _wind = Loop("Wind", SoundId.WindLoop, 0.05f);
            _bed = Loop("Ambient bed", SoundId.AmbientBed, 0f);
            _fallWind = Loop("Fall wind", SoundId.FallWindLoop, 0f);
            _crickets = Loop("Crickets", SoundId.CricketsLoop, 0f);
            _musicPad = Make2D("Music pad");
            _musicPad.priority = MusicPriority;
            _musicNotes = new AudioSource[4];
            for (int i = 0; i < _musicNotes.Length; i++)
            {
                _musicNotes[i] = Make2D($"Music note {i}");
                _musicNotes[i].priority = MusicPriority;
            }
            _nextNote = Time.time + 3f;
            _nextPad = Time.time + 1f;
            _nextBird = Time.time + 6f;
        }

        private AudioSource Make2D(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            return s;
        }

        private AudioSource Loop(string name, SoundId id, float volume)
        {
            var s = Make2D(name);
            s.clip = SoundBank.Get(id);
            s.loop = true;
            s.volume = volume;
            s.priority = AmbiencePriority;
            s.Play();
            return s;
        }

        /// <summary>
        /// Sets a loop's volume and pauses it while silent, so loops that are not heard (crickets by day, the fall
        /// wind) do not hold voices that effects need.
        /// </summary>
        private static void SetLoopVolume(AudioSource source, float target, float speed)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, speed);
            if (source.volume <= 0.0005f && target <= 0.0005f)
            {
                if (source.isPlaying)
                {
                    source.Pause();
                }
            }
            else if (!source.isPlaying)
            {
                source.UnPause();
            }
        }

        /// <summary>Non-positional sound, with random pitch so repeats never sound identical.</summary>
        public void Play(SoundId id, float volume = 1f, float pitchJitter = 0.08f, float pitch = 1f)
        {
            var clip = SoundBank.Get(id);
            if (clip == null)
            {
                return;
            }
            var s = NextSource();
            s.transform.position = _listener != null ? _listener.position : Vector3.zero;
            s.spatialBlend = 0f;
            s.clip = clip;
            s.volume = volume * GameSettings.EffectsMix;
            s.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            s.Play();
        }

        public void PlayAt(SoundId id, Vector3 position, float volume = 1f, float pitchJitter = 0.08f, float maxDistance = 40f, float pitch = 1f)
        {
            var clip = SoundBank.Get(id);
            if (clip == null)
            {
                return;
            }
            var s = NextSource();
            s.transform.position = position;
            s.spatialBlend = 1f;
            s.maxDistance = maxDistance;
            s.minDistance = Mathf.Min(3f, maxDistance * 0.1f);
            s.clip = clip;
            s.volume = volume * GameSettings.EffectsMix;
            s.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            s.Play();
        }

        /// <summary>
        /// A free source, or if all are busy, the one closest to finishing. Taking slots strictly in turn used to cut
        /// long sounds (bells, the summit chord) off in the middle whenever footsteps and mining came fast.
        /// </summary>
        private AudioSource NextSource()
        {
            AudioSource best = null;
            float bestRemaining = float.MaxValue;
            foreach (var s in _pool)
            {
                if (!s.isPlaying)
                {
                    return s;
                }
                float remaining = s.clip != null ? (s.clip.length - s.time) / Mathf.Max(0.01f, Mathf.Abs(s.pitch)) : 0f;
                if (remaining < bestRemaining)
                {
                    bestRemaining = remaining;
                    best = s;
                }
            }
            return best;
        }

        public static SoundId FootFor(SoundMaterial m)
        {
            switch (m)
            {
                case SoundMaterial.Stone: return SoundId.FootStone;
                case SoundMaterial.Wood: return SoundId.FootWood;
                case SoundMaterial.Sand: return SoundId.FootSand;
                case SoundMaterial.Plant: return SoundId.FootPlant;
                case SoundMaterial.Glass: return SoundId.FootStone;
                default: return SoundId.FootSoft;
            }
        }

        public static SoundId HitFor(SoundMaterial m)
        {
            switch (m)
            {
                case SoundMaterial.Stone: return SoundId.HitStone;
                case SoundMaterial.Wood: return SoundId.HitWood;
                case SoundMaterial.Glass: return SoundId.HitGlass;
                case SoundMaterial.Plant: return SoundId.HitPlant;
                default: return SoundId.HitSoft;
            }
        }

        public static SoundId BreakFor(SoundMaterial m)
        {
            switch (m)
            {
                case SoundMaterial.Stone: return SoundId.BreakStone;
                case SoundMaterial.Wood: return SoundId.BreakWood;
                case SoundMaterial.Glass: return SoundId.BreakGlass;
                case SoundMaterial.Plant: return SoundId.BreakPlant;
                default: return SoundId.BreakSoft;
            }
        }

        public void SetMusicVolume(float v)
        {
            _musicVolume = v;
        }

        /// <summary>Softens ambience and music for a while, so a featured sound (the whale's song) stands out.</summary>
        public void Duck(float seconds)
        {
            _duckUntil = Mathf.Max(_duckUntil, Time.unscaledTime + seconds);
        }

        private void Update()
        {
            if (_listener == null)
            {
                return;
            }
            float altitude = _listener.position.y;
            // A gentle dip only: deep ducking read as the sound cutting out.
            _duck = Mathf.MoveTowards(_duck, Time.unscaledTime < _duckUntil ? 0.75f : 1f, Time.unscaledDeltaTime * 0.25f);
            float ambience = GameSettings.AmbienceMix * _duck * (1f - FallIntensity);
            float windTarget = Mathf.Lerp(0.07f, 0.16f, Mathf.InverseLerp(40f, 160f, altitude)) * ambience;
            SetLoopVolume(_wind, windTarget, Time.deltaTime * 0.2f);
            // The calm bed sits a little lower at night, when the crickets and the stars take over.
            float bedTarget = Mathf.Lerp(0.2f, 0.15f, NightAmount) * ambience;
            SetLoopVolume(_bed, bedTarget, Time.deltaTime * 0.1f);
            SetLoopVolume(_fallWind, FallIntensity * 0.5f, Time.deltaTime * 2f);
            _fallWind.pitch = 0.85f + FallIntensity * 0.35f;
            SetLoopVolume(_crickets, NightAmount * 0.11f * ambience, Time.deltaTime * 0.3f);

            if (Time.time > _nextBird && NightAmount < 0.4f && FallIntensity < 0.1f)
            {
                Vector3 offset = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * new Vector3(0, Random.Range(2f, 8f), Random.Range(10f, 25f));
                PlayAt(SoundId.Bird, _listener.position + offset, 0.25f * (1f - NightAmount), 0.15f, 60f);
                _nextBird = Time.time + Random.Range(7f, 16f);
            }
            UpdateMusic();
        }

        private void UpdateMusic()
        {
            float volume = (MusicEnabled ? 1f : 0f) * _musicVolume * GameSettings.MusicMix * _duck * (1f - FallIntensity);
            if (Time.time > _nextPad)
            {
                _chordIndex = (_chordIndex + 1) % ChordRoots.Length;
                _musicPad.clip = SoundBank.Get(SoundId.Pad);
                _musicPad.pitch = Mathf.Pow(2f, ChordRoots[_chordIndex] / 12f);
                _musicPad.volume = 0.12f * volume;
                if (volume > 0.01f)
                {
                    _musicPad.Play();
                }
                _nextPad = Time.time + 8f;
            }
            if (Time.time > _nextNote)
            {
                float rest = Random.value;
                if (rest > 0.25f && volume > 0.01f)
                {
                    int degree = Scale[Random.Range(0, Scale.Length)];
                    int octave = NightAmount > 0.6f && Random.value < 0.5f ? -12 : 0;
                    var s = _musicNotes[_noteIndex];
                    _noteIndex = (_noteIndex + 1) % _musicNotes.Length;
                    s.clip = SoundBank.Get(SoundId.Pluck);
                    s.pitch = Mathf.Pow(2f, (degree + octave + ChordRoots[_chordIndex] * 0) / 12f);
                    s.volume = Random.Range(0.06f, 0.1f) * volume;
                    s.Play();
                }
                float spacing = NightAmount > 0.6f ? 1.4f : 0.9f;
                _nextNote = Time.time + spacing * (Random.value < 0.3f ? 2f : 1f);
            }
        }
    }
}
