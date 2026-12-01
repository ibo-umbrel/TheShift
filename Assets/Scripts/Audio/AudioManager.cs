using System.Collections;
using System.Collections.Generic;
using Dawnreach.World;
using UnityEngine;

namespace Dawnreach.Audio
{
    public enum Sfx
    {
        StepGrass,
        StepStone,
        StepWood,
        StepLeaves,
        StepCrystal,
        HitStone,
        HitSoil,
        HitWood,
        HitCrystal,
        BreakStone,
        BreakSoil,
        BreakWood,
        BreakCrystal,
        Place,
        Land,
        Jump,
        Chirp,
        Squeak,
        UiHover,
        UiPress,
        Whale,
        Ending
    }

    /// <summary>Owns all clips and audio sources. One-shots get random variants and pitch so nothing repeats exactly.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private readonly Dictionary<Sfx, AudioClip[]> clips = new Dictionary<Sfx, AudioClip[]>();
        private readonly List<AudioSource> pool2D = new List<AudioSource>();
        private readonly List<AudioSource> pool3D = new List<AudioSource>();
        private AudioSource windSource;
        private AudioSource fallSource;
        private AudioSource musicSource;
        private readonly List<AudioSource> waterfallSources = new List<AudioSource>();
        private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
        private AudioClip waterfallClip;

        public bool Ready { get; private set; }
        public float MusicVolume { get; set; } = 0.32f;
        public float FallIntensity { get; set; }
        public float MasterVolume { get => AudioListener.volume; set => AudioListener.volume = value; }

        private void Awake()
        {
            Instance = this;
        }

        /// <summary>Synthesises everything over several frames so the title screen stays responsive.</summary>
        public IEnumerator Build()
        {
            Add(Sfx.StepGrass, 4, i => SynthAudio.Footstep("grass", i));
            Add(Sfx.StepStone, 4, i => SynthAudio.Footstep("stone", i));
            yield return null;
            Add(Sfx.StepWood, 3, i => SynthAudio.Footstep("wood", i));
            Add(Sfx.StepLeaves, 3, i => SynthAudio.Footstep("leaves", i));
            Add(Sfx.StepCrystal, 3, i => SynthAudio.Footstep("crystal", i));
            Add(Sfx.HitStone, 3, i => SynthAudio.MineHit("stone", i));
            Add(Sfx.HitSoil, 3, i => SynthAudio.MineHit("soil", i));
            Add(Sfx.HitWood, 3, i => SynthAudio.MineHit("wood", i));
            Add(Sfx.HitCrystal, 3, i => SynthAudio.MineHit("crystal", i));
            yield return null;
            Add(Sfx.BreakStone, 3, i => SynthAudio.Break("stone", i));
            Add(Sfx.BreakSoil, 3, i => SynthAudio.Break("soil", i));
            Add(Sfx.BreakWood, 2, i => SynthAudio.Break("wood", i));
            Add(Sfx.BreakCrystal, 2, i => SynthAudio.Break("crystal", i));
            Add(Sfx.Place, 3, SynthAudio.Place);
            Add(Sfx.Land, 3, SynthAudio.Land);
            Add(Sfx.Jump, 1, _ => SynthAudio.Jump());
            Add(Sfx.Chirp, 3, SynthAudio.Chirp);
            Add(Sfx.Squeak, 1, _ => SynthAudio.Squeak());
            Add(Sfx.UiHover, 1, _ => SynthAudio.UiTick(false));
            Add(Sfx.UiPress, 1, _ => SynthAudio.UiTick(true));
            yield return null;
            Add(Sfx.Whale, 3, SynthAudio.WhaleSong);
            yield return null;
            Add(Sfx.Ending, 1, _ => SynthAudio.Chord(10f, new[] { 146.83f, 220f, 293.66f, 369.99f, 440f, 587.33f }, "ending"));
            yield return null;

            windSource = MakeLoopSource("Wind", SynthAudio.Wind(false), 0.35f);
            yield return null;
            fallSource = MakeLoopSource("Fall wind", SynthAudio.Wind(true), 0f);
            yield return null;
            waterfallClip = SynthAudio.Waterfall();
            yield return null;
            musicSource = MakeLoopSource("Music", SynthAudio.Music(), 0f);

            for (int i = 0; i < 10; i++) pool2D.Add(MakeSource("2D " + i, false));
            for (int i = 0; i < 12; i++) pool3D.Add(MakeSource("3D " + i, true));
            Ready = true;
        }

        private void Add(Sfx id, int variants, System.Func<int, AudioClip> factory)
        {
            var list = new AudioClip[variants];
            for (int i = 0; i < variants; i++) list[i] = factory(i);
            clips[id] = list;
        }

        private AudioSource MakeSource(string name, bool spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4f;
            source.maxDistance = 48f;
            source.dopplerLevel = 0f;
            return source;
        }

        private AudioSource MakeLoopSource(string name, AudioClip clip, float volume)
        {
            AudioSource source = MakeSource(name, false);
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.Play();
            return source;
        }

        public void Play(Sfx id, float volume = 1f, float pitchVariance = 0.08f, float pitch = 1f)
        {
            if (!Ready || !clips.TryGetValue(id, out AudioClip[] list)) return;
            if (Throttled(id)) return;
            AudioSource source = Next(pool2D);
            source.clip = list[Random.Range(0, list.Length)];
            source.volume = volume;
            source.pitch = pitch * (1f + Random.Range(-pitchVariance, pitchVariance));
            source.Play();
        }

        public void PlayAt(Sfx id, Vector3 position, float volume = 1f, float pitchVariance = 0.08f, float maxDistance = 40f)
        {
            if (!Ready || !clips.TryGetValue(id, out AudioClip[] list)) return;
            AudioSource source = Next(pool3D);
            source.transform.position = position;
            source.clip = list[Random.Range(0, list.Length)];
            source.volume = volume;
            source.maxDistance = maxDistance;
            source.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            source.Play();
        }

        /// <summary>A dedicated, long-range source (the whale's song carries across the sky).</summary>
        public AudioSource CreateEmitter(string name, Transform parent, float minDistance, float maxDistance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        public AudioClip Clip(Sfx id, int variant = -1)
        {
            if (!clips.TryGetValue(id, out AudioClip[] list)) return null;
            return variant < 0 ? list[Random.Range(0, list.Length)] : list[variant % list.Length];
        }

        public void AddWaterfall(Vector3 position)
        {
            if (waterfallClip == null) return;
            var go = new GameObject("Waterfall sound");
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = waterfallClip;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 34f;
            source.volume = 0.55f;
            source.dopplerLevel = 0f;
            source.time = Random.Range(0f, 4f);
            source.Play();
            waterfallSources.Add(source);
        }

        private bool Throttled(Sfx id)
        {
            // Stops identical sounds stacking into a buzz when triggered in the same instant.
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(id, out float last) && now - last < 0.03f) return true;
            lastPlayed[id] = now;
            return false;
        }

        private static AudioSource Next(List<AudioSource> pool)
        {
            foreach (AudioSource s in pool)
            {
                if (!s.isPlaying) return s;
            }
            return pool[Random.Range(0, pool.Count)];
        }

        public static Sfx StepFor(StepSound sound)
        {
            return sound switch
            {
                StepSound.Stone => Sfx.StepStone,
                StepSound.Wood => Sfx.StepWood,
                StepSound.Leaves => Sfx.StepLeaves,
                StepSound.Crystal => Sfx.StepCrystal,
                _ => Sfx.StepGrass
            };
        }

        public static Sfx HitFor(StepSound sound)
        {
            return sound switch
            {
                StepSound.Stone => Sfx.HitStone,
                StepSound.Wood => Sfx.HitWood,
                StepSound.Crystal => Sfx.HitCrystal,
                StepSound.Leaves => Sfx.HitSoil,
                _ => Sfx.HitSoil
            };
        }

        public static Sfx BreakFor(StepSound sound)
        {
            return sound switch
            {
                StepSound.Stone => Sfx.BreakStone,
                StepSound.Wood => Sfx.BreakWood,
                StepSound.Crystal => Sfx.BreakCrystal,
                _ => Sfx.BreakSoil
            };
        }

        private void Update()
        {
            if (!Ready) return;
            float dt = Time.unscaledDeltaTime;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, MusicVolume * (1f - FallIntensity), dt * 0.15f);
            windSource.volume = Mathf.Lerp(0.3f, 0.05f, FallIntensity);
            fallSource.volume = Mathf.MoveTowards(fallSource.volume, FallIntensity * 0.9f, dt * 2f);
            fallSource.pitch = 0.8f + FallIntensity * 0.5f;
        }
    }
}
