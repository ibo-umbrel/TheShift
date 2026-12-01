using TheShift.World;
using UnityEngine;

namespace TheShift.Audio
{
    /// <summary>Plays one-shots with variation, keeps the world's ambience alive and runs the generative music.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const int PoolSize = 20;
        private AudioSource[] _pool;
        private int _next;

        private AudioSource _wind;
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

        public float FallIntensity { get; set; }
        public float NightAmount { get; set; }
        public bool MusicEnabled { get; set; } = true;

        // D major pentatonic over a slow I - vi - IV - V style cycle, expressed as semitone offsets from D.
        private static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21 };
        private static readonly int[] ChordRoots = { 0, -3, 5, 7 };

        private void Awake()
        {
            Instance = this;
        }

        public void Initialise(Transform listener)
        {
            _listener = listener;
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
                _pool[i] = s;
            }
            _wind = Loop("Wind", SoundId.WindLoop, 0.25f);
            _fallWind = Loop("Fall wind", SoundId.FallWindLoop, 0f);
            _crickets = Loop("Crickets", SoundId.CricketsLoop, 0f);
            _musicPad = Make2D("Music pad");
            _musicNotes = new AudioSource[4];
            for (int i = 0; i < _musicNotes.Length; i++)
            {
                _musicNotes[i] = Make2D($"Music note {i}");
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
            s.Play();
            return s;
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
            s.volume = volume;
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
            s.volume = volume;
            s.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            s.Play();
        }

        private AudioSource NextSource()
        {
            var s = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            return s;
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

        private void Update()
        {
            if (_listener == null)
            {
                return;
            }
            float altitude = _listener.position.y;
            float windTarget = Mathf.Lerp(0.12f, 0.32f, Mathf.InverseLerp(40f, 160f, altitude)) * (1f - FallIntensity);
            _wind.volume = Mathf.MoveTowards(_wind.volume, windTarget, Time.deltaTime * 0.5f);
            _fallWind.volume = Mathf.MoveTowards(_fallWind.volume, FallIntensity * 0.9f, Time.deltaTime * 2f);
            _fallWind.pitch = 0.8f + FallIntensity * 0.6f;
            _crickets.volume = Mathf.MoveTowards(_crickets.volume, NightAmount * 0.22f * (1f - FallIntensity), Time.deltaTime * 0.3f);

            if (Time.time > _nextBird && NightAmount < 0.4f && FallIntensity < 0.1f)
            {
                Vector3 offset = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * new Vector3(0, Random.Range(2f, 8f), Random.Range(10f, 25f));
                PlayAt(SoundId.Bird, _listener.position + offset, 0.35f * (1f - NightAmount), 0.15f, 60f);
                _nextBird = Time.time + Random.Range(7f, 16f);
            }
            UpdateMusic();
        }

        private void UpdateMusic()
        {
            float volume = (MusicEnabled ? 1f : 0f) * _musicVolume * (1f - FallIntensity);
            if (Time.time > _nextPad)
            {
                _chordIndex = (_chordIndex + 1) % ChordRoots.Length;
                _musicPad.clip = SoundBank.Get(SoundId.Pad);
                _musicPad.pitch = Mathf.Pow(2f, ChordRoots[_chordIndex] / 12f);
                _musicPad.volume = 0.16f * volume;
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
                    s.volume = Random.Range(0.08f, 0.14f) * volume;
                    s.Play();
                }
                float spacing = NightAmount > 0.6f ? 1.4f : 0.9f;
                _nextNote = Time.time + spacing * (Random.value < 0.3f ? 2f : 1f);
            }
        }
    }
}
