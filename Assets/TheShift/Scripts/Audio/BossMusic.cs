using UnityEngine;

namespace TheShift.Audio
{
    /// <summary>
    /// The boss fight's own music and the freed whale's flight theme, sequenced on a sixteenth-note grid from the
    /// synthesised instrument hits. The fight is in D minor at 96 beats a minute and grows a layer each phase;
    /// the flight is in D major, slower, with a melody on the kalimba pluck the climb's music uses.
    /// </summary>
    public sealed class BossMusic : MonoBehaviour
    {
        public enum Track
        {
            None,
            Fight,
            Ride
        }

        private const int PoolSize = 20;
        private const int MusicPriority = 32;
        private const float LookAhead = 0.2f;

        // Chord roots per bar, in semitones from D: the fight walks Dm, Bb, Gm, A; the flight D, G, A, D.
        private static readonly int[] FightRoots = { 0, -4, -7, -5 };
        private static readonly int[] RideRoots = { 0, 5, 7, 0 };

        // The flight's melody in eighth notes over eight bars (semitones from D4; -99 is a rest).
        private static readonly int[] RideMelody =
        {
            7, -99, 9, -99, 11, -99, 12, -99,   14, -99, 12, -99, 11, -99, 9, -99,
            12, -99, 11, -99, 9, -99, 7, -99,   9, -99, -99, -99, 4, -99, 7, -99,
            7, -99, 9, -99, 11, -99, 14, -99,   16, -99, 14, -99, 12, -99, 11, -99,
            12, -99, 14, -99, 16, -99, 19, -99, 14, -99, -99, -99, -99, -99, -99, -99
        };

        private AudioSource[] _pool;
        private int _next;
        // Long held sounds (the pad and the choir) get their own voices so short hits never cut them off.
        private readonly AudioSource[] _long = new AudioSource[3];
        private int _nextLong;
        private Track _track = Track.None;
        private double _nextStepTime;
        private int _step;
        private float _volume;
        private float _targetVolume;
        private bool _immediate;

        /// <summary>0 = the reveal, 1 to 3 = the fight's phases (each adds a layer).</summary>
        public int Intensity { get; set; }
        /// <summary>The Tenant is spent: drums drop out, leaving the bass and the choir.</summary>
        public bool Breather { get; set; }

        public void Initialise()
        {
            _pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject($"Boss music {i}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.priority = MusicPriority;
                _pool[i] = s;
            }
            for (int i = 0; i < _long.Length; i++)
            {
                var go = new GameObject($"Boss music held {i}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                s.priority = MusicPriority;
                _long[i] = s;
            }
            // Assumption: sample-accurate scheduling is not relied on in the browser build; notes there start on the
            // frame they fall due instead.
#if UNITY_WEBGL && !UNITY_EDITOR
            _immediate = true;
#endif
        }

        public Track Current => _track;

        public void Play(Track track)
        {
            if (_track == track)
            {
                return;
            }
            _track = track;
            _step = 0;
            _nextStepTime = AudioSettings.dspTime + 0.1;
            _targetVolume = track == Track.None ? 0f : 1f;
            if (track != Track.None)
            {
                _volume = 1f;
            }
        }

        /// <summary>Fades the music out over a few seconds.</summary>
        public void FadeOut()
        {
            _targetVolume = 0f;
        }

        private double StepLength => _track == Track.Ride ? 60.0 / 84.0 / 4.0 : 60.0 / 96.0 / 4.0;

        private void Update()
        {
            if (_pool == null || _track == Track.None || Time.timeScale <= 0f)
            {
                if (_track != Track.None)
                {
                    // Paused: keep the grid from piling up notes to play on resume.
                    _nextStepTime = AudioSettings.dspTime + 0.1;
                }
                return;
            }
            _volume = Mathf.MoveTowards(_volume, _targetVolume, Time.unscaledDeltaTime * 0.3f);
            if (_volume <= 0f && _targetVolume <= 0f)
            {
                _track = Track.None;
                return;
            }
            double now = AudioSettings.dspTime;
            double horizon = now + (_immediate ? 0.0 : LookAhead);
            int guard = 0;
            while (_nextStepTime <= horizon && guard++ < 16)
            {
                double at = _immediate ? 0.0 : Mathf.Max(0f, (float)(_nextStepTime - now)) + now;
                if (_track == Track.Fight)
                {
                    FightStep(_step, at);
                }
                else
                {
                    RideStep(_step, at);
                }
                _step++;
                _nextStepTime += StepLength;
            }
            if (_nextStepTime < now - 0.5)
            {
                // Fell far behind (a hitch): skip ahead instead of firing a burst of stale notes.
                _nextStepTime = now + 0.05;
            }
        }

        private void FightStep(int step, double at)
        {
            int inBar = step % 16;
            int bar = step / 16;
            int root = FightRoots[bar % FightRoots.Length];
            int level = Intensity;
            bool drums = !Breather;
            bool lastBar = bar % 4 == 3;

            if (drums && (inBar == 0 || (level >= 1 && (inBar == 6 || inBar == 10)) || (level >= 3 && inBar == 8) || (lastBar && level >= 2 && (inBar == 12 || inBar == 14 || inBar == 15))))
            {
                Note(SoundId.BossBoom, at, inBar == 0 ? 0.55f : 0.4f, 1f);
            }
            if (drums && level >= 2 && (inBar == 4 || inBar == 12 || (level >= 3 && inBar % 2 == 1 && inBar > 12)))
            {
                Note(SoundId.BossClack, at, 0.22f, 1f, inBar % 4 == 0 ? 0 : 1);
            }
            if (level >= 1 && (inBar == 0 || inBar == 3 || inBar == 6 || inBar == 8 || inBar == 11 || inBar == 14))
            {
                float octave = inBar == 8 ? 2f : 1f;
                Note(SoundId.BossBass, at, Breather ? 0.25f : 0.38f, Semitones(root) * octave);
            }
            if (drums && level >= 2 && (inBar == 0 || inBar == 10))
            {
                Note(SoundId.BossStab, at, 0.22f, Semitones(root));
            }
            if ((level == 0 || level >= 3 || Breather) && inBar == 0 && bar % 2 == 0)
            {
                Note(SoundId.BossChoir, at, 0.3f, Semitones(root));
            }
        }

        private void RideStep(int step, double at)
        {
            int inBar = step % 16;
            int bar = step / 16;
            int root = RideRoots[bar % RideRoots.Length];
            if (inBar == 0 && bar % 2 == 0)
            {
                Note(SoundId.Pad, at, 0.22f, Semitones(root));
            }
            if (inBar == 0 || inBar == 8)
            {
                Note(SoundId.BossBoom, at, 0.16f, 1.3f);
            }
            if (inBar % 2 == 0)
            {
                int note = RideMelody[(step / 2) % RideMelody.Length];
                if (note > -99)
                {
                    Note(SoundId.Pluck, at, 0.2f, Semitones(note));
                }
            }
            if (inBar == 0 && bar % 4 == 0 && bar > 0)
            {
                Note(SoundId.BossChoir, at, 0.16f, Semitones(root + 12));
            }
        }

        private static float Semitones(int n)
        {
            return Mathf.Pow(2f, n / 12f);
        }

        private void Note(SoundId id, double at, float volume, float pitch, int variant = -1)
        {
            AudioClip clip = variant >= 0 ? SoundBank.Get(id, variant) : SoundBank.Get(id);
            if (clip == null)
            {
                return;
            }
            AudioSource s;
            if (id == SoundId.Pad || id == SoundId.BossChoir)
            {
                s = _long[_nextLong];
                _nextLong = (_nextLong + 1) % _long.Length;
            }
            else
            {
                s = _pool[_next];
                _next = (_next + 1) % _pool.Length;
            }
            s.Stop();
            s.clip = clip;
            s.pitch = pitch;
            s.volume = volume * _volume * GameConfig.MusicVolume;
            if (at <= 0.0)
            {
                s.Play();
            }
            else
            {
                s.PlayScheduled(at);
            }
        }
    }
}
