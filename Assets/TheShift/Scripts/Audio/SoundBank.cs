using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheShift.Audio
{
    public enum SoundId
    {
        FootSoft, FootStone, FootWood, FootSand, FootPlant,
        HitSoft, HitStone, HitWood, HitGlass, HitPlant,
        BreakSoft, BreakStone, BreakWood, BreakGlass, BreakPlant,
        Place, Pickup, Jump, Land, LandHard,
        UiHover, UiClick, UiOpen,
        WhaleCall, CreatureChirp, CreatureHop,
        WindLoop, WaterfallLoop, CricketsLoop, FallWindLoop, Bird,
        Whoosh, Summit, Pluck, Pad, Bell
    }

    /// <summary>
    /// Every sound in the game, synthesised in code at startup (noise, filters, oscillators and a small reverb).
    /// On the web build these clips are played through the browser's Web Audio API by Unity's audio backend.
    /// </summary>
    public static class SoundBank
    {
        public const int Rate = 44100;
        private static readonly Dictionary<SoundId, AudioClip[]> Clips = new Dictionary<SoundId, AudioClip[]>();
        private static System.Random _rng = new System.Random(1234);

        public static bool Ready { get; private set; }

        public static AudioClip Get(SoundId id)
        {
            if (!Clips.TryGetValue(id, out var variants) || variants.Length == 0)
            {
                return null;
            }
            return variants[UnityEngine.Random.Range(0, variants.Length)];
        }

        public static AudioClip Get(SoundId id, int variant)
        {
            var variants = Clips[id];
            return variants[Mathf.Abs(variant) % variants.Length];
        }

        public static void Build()
        {
            if (Ready)
            {
                return;
            }
            _rng = new System.Random(1234);
            Add(SoundId.FootSoft, 4, i => Footstep(1800f, 0.09f, 0.55f, i));
            Add(SoundId.FootStone, 4, i => Footstep(3200f, 0.07f, 0.5f, i, click: 0.6f));
            Add(SoundId.FootWood, 4, i => WoodKnock(180f + i * 20f, 0.12f, 0.5f));
            Add(SoundId.FootSand, 3, i => Footstep(4200f, 0.12f, 0.4f, i));
            Add(SoundId.FootPlant, 3, i => Rustle(0.12f, 0.35f));

            Add(SoundId.HitSoft, 3, i => Footstep(1200f, 0.1f, 0.8f, i));
            Add(SoundId.HitStone, 4, i => StoneHit(0.12f, 0.7f, 2400f + i * 300f));
            Add(SoundId.HitWood, 3, i => WoodKnock(240f + i * 25f, 0.14f, 0.75f));
            Add(SoundId.HitGlass, 3, i => Chime(1800f + i * 240f, 0.35f, 0.5f));
            Add(SoundId.HitPlant, 2, i => Rustle(0.15f, 0.5f));

            Add(SoundId.BreakSoft, 2, i => Crumble(0.35f, 1400f, 0.8f));
            Add(SoundId.BreakStone, 2, i => Crumble(0.4f, 2600f, 0.85f));
            Add(SoundId.BreakWood, 2, i => Splinter(0.35f));
            Add(SoundId.BreakGlass, 2, i => Shatter(0.7f));
            Add(SoundId.BreakPlant, 2, i => Rustle(0.25f, 0.6f));

            Add(SoundId.Place, 3, i => Thump(90f + i * 12f, 0.18f, 0.9f));
            Add(SoundId.Pickup, 3, i => Blip(520f * Mathf.Pow(1.122f, i), 0.12f, 0.35f));
            Add(SoundId.Jump, 2, i => Rustle(0.1f, 0.18f));
            Add(SoundId.Land, 2, i => Thump(70f, 0.16f, 0.55f));
            Add(SoundId.LandHard, 1, i => Thump(55f, 0.3f, 1f));

            Add(SoundId.UiHover, 1, i => Chime(2400f, 0.08f, 0.18f));
            Add(SoundId.UiClick, 1, i => WoodKnock(420f, 0.09f, 0.5f));
            Add(SoundId.UiOpen, 1, i => Rustle(0.3f, 0.35f));

            Add(SoundId.WhaleCall, 3, WhaleCall);
            Add(SoundId.CreatureChirp, 3, i => Chirp(i));
            Add(SoundId.CreatureHop, 2, i => Thump(220f, 0.08f, 0.3f));

            Add(SoundId.WindLoop, 1, i => WindLoop(8f, 500f, 0.5f));
            Add(SoundId.WaterfallLoop, 1, i => WaterLoop(4f));
            Add(SoundId.CricketsLoop, 1, i => Crickets(6f));
            Add(SoundId.FallWindLoop, 1, i => WindLoop(4f, 1600f, 0.9f));
            Add(SoundId.Bird, 3, i => Bird(i));

            Add(SoundId.Whoosh, 1, i => Whoosh(1.4f));
            Add(SoundId.Summit, 1, i => SummitChord());
            Add(SoundId.Pluck, 1, i => Pluck(293.66f, 2.2f));
            Add(SoundId.Pad, 1, i => Pad(146.83f, 9f));
            Add(SoundId.Bell, 1, i => Chime(880f, 2.5f, 0.4f));
            Ready = true;
        }

        private static void Add(SoundId id, int variants, Func<int, float[]> make)
        {
            var clips = new AudioClip[variants];
            for (int i = 0; i < variants; i++)
            {
                float[] data = make(i);
                var clip = AudioClip.Create($"{id}_{i}", data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                clips[i] = clip;
            }
            Clips[id] = clips;
        }

        // ---------------------------------------------------------------- building blocks

        private static float Rand()
        {
            return (float)(_rng.NextDouble() * 2.0 - 1.0);
        }

        private static float[] Buffer(float seconds)
        {
            return new float[Mathf.CeilToInt(seconds * Rate)];
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float s in data)
            {
                max = Mathf.Max(max, Mathf.Abs(s));
            }
            float g = peak / max;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= g;
            }
        }

        /// <summary>Two-pole state-variable filter, returns band or low pass.</summary>
        private struct Svf
        {
            private float _low;
            private float _band;

            public float Process(float input, float cutoff, float q, out float band)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, Rate * 0.2f) / Rate);
                _low += f * _band;
                float high = input - _low - q * _band;
                _band += f * high;
                band = _band;
                return _low;
            }
        }

        private static void FadeEdges(float[] data, float fadeIn, float fadeOut)
        {
            int fi = Mathf.Min(data.Length, Mathf.CeilToInt(fadeIn * Rate));
            int fo = Mathf.Min(data.Length, Mathf.CeilToInt(fadeOut * Rate));
            for (int i = 0; i < fi; i++)
            {
                data[i] *= (float)i / fi;
            }
            for (int i = 0; i < fo; i++)
            {
                data[data.Length - 1 - i] *= (float)i / fo;
            }
        }

        /// <summary>Makes a loop seamless by crossfading its tail into its head.</summary>
        private static float[] MakeLoop(float[] data, float crossfade)
        {
            int x = Mathf.CeilToInt(crossfade * Rate);
            int n = data.Length - x;
            var loop = new float[n];
            for (int i = 0; i < n; i++)
            {
                loop[i] = data[i];
            }
            for (int i = 0; i < x; i++)
            {
                float t = (float)i / x;
                loop[i] = data[i] * Mathf.Sqrt(t) + data[n + i] * Mathf.Sqrt(1f - t);
            }
            return loop;
        }

        private static float[] Reverb(float[] dry, float tail, float wet, float roomSize)
        {
            int extra = Mathf.CeilToInt(tail * Rate);
            var output = new float[dry.Length + extra];
            int[] combDelays = { 1557, 1617, 1491, 1422, 1277, 1356 };
            float feedback = 0.84f * roomSize;
            for (int c = 0; c < combDelays.Length; c++)
            {
                int d = Mathf.RoundToInt(combDelays[c] * (0.6f + roomSize * 0.8f));
                var buf = new float[d];
                int idx = 0;
                float lp = 0f;
                for (int i = 0; i < output.Length; i++)
                {
                    float input = i < dry.Length ? dry[i] : 0f;
                    float y = buf[idx];
                    lp = y * 0.6f + lp * 0.4f;
                    buf[idx] = input + lp * feedback;
                    idx = (idx + 1) % d;
                    output[i] += y * wet / combDelays.Length;
                }
            }
            int[] allpass = { 225, 556, 441 };
            foreach (int d in allpass)
            {
                var buf = new float[d];
                int idx = 0;
                for (int i = 0; i < output.Length; i++)
                {
                    float x = output[i];
                    float b = buf[idx];
                    float y = -x + b;
                    buf[idx] = x + b * 0.5f;
                    idx = (idx + 1) % d;
                    output[i] = y;
                }
            }
            for (int i = 0; i < dry.Length; i++)
            {
                output[i] += dry[i];
            }
            return output;
        }

        // ---------------------------------------------------------------- effects

        private static float[] Footstep(float cutoff, float length, float peak, int variant, float click = 0f)
        {
            var d = Buffer(length + 0.05f);
            var f = new Svf();
            float c = cutoff * (0.85f + variant * 0.08f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t / (length * 0.25f)) * Mathf.Min(1f, t * 600f);
                float s = f.Process(Rand(), c * (1f - t * 2f), 0.6f, out float band);
                float k = click > 0f && t < 0.006f ? Rand() * click : 0f;
                d[i] = (s * 0.7f + band * 0.5f) * env + k;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] Rustle(float length, float peak)
        {
            var d = Buffer(length);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)) * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 90f)));
                f.Process(Rand(), 3500f, 0.4f, out float band);
                d[i] = band * env;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] StoneHit(float length, float peak, float tone)
        {
            var d = Buffer(length + 0.1f);
            var f = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * 38f);
                float s = f.Process(Rand(), tone, 0.3f, out float band);
                phase += 2f * Mathf.PI * (tone * 0.31f) / Rate;
                d[i] = (band * 0.8f + Mathf.Sin(phase) * 0.35f * Mathf.Exp(-t * 60f)) * env;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] WoodKnock(float freq, float length, float peak)
        {
            var d = Buffer(length + 0.05f);
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                p1 += 2f * Mathf.PI * freq / Rate;
                p2 += 2f * Mathf.PI * freq * 2.76f / Rate;
                float env = Mathf.Exp(-t * 30f);
                d[i] = (Mathf.Sin(p1) + Mathf.Sin(p2) * 0.4f * Mathf.Exp(-t * 80f) + Rand() * 0.15f * Mathf.Exp(-t * 200f)) * env;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] Chime(float freq, float length, float peak)
        {
            var d = Buffer(length);
            float[] partials = { 1f, 2.76f, 5.4f, 8.93f };
            float[] amps = { 1f, 0.5f, 0.25f, 0.12f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int p = 0; p < partials.Length; p++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freq * partials[p] * t) * amps[p] * Mathf.Exp(-t * (3f + p * 4f) / length);
                }
                d[i] = s * Mathf.Min(1f, t * 2000f);
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] Crumble(float length, float cutoff, float peak)
        {
            var d = Buffer(length);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float grains = Mathf.Abs(Mathf.Sin(t * 260f + Mathf.Sin(t * 37f) * 4f));
                float env = Mathf.Exp(-t * 9f) * Mathf.Min(1f, t * 400f);
                float s = f.Process(Rand(), cutoff * (1f - t), 0.5f, out float band);
                d[i] = (s * 0.8f + band * 0.4f) * env * (0.5f + grains * 0.5f);
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] Splinter(float length)
        {
            var a = WoodKnock(150f, length, 1f);
            var b = Crumble(length, 3000f, 0.6f);
            var d = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] * 0.7f : 0f);
            }
            Normalize(d, 0.8f);
            return d;
        }

        private static float[] Shatter(float peak)
        {
            var d = Buffer(0.8f);
            for (int n = 0; n < 9; n++)
            {
                float start = n * 0.035f + (float)_rng.NextDouble() * 0.03f;
                float freq = 1800f + (float)_rng.NextDouble() * 2600f;
                int s0 = Mathf.FloorToInt(start * Rate);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (float)(i - s0) / Rate;
                    d[i] += Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 14f) * 0.3f;
                }
            }
            Normalize(d, peak);
            return Reverb(d, 0.4f, 0.3f, 0.5f);
        }

        private static float[] Thump(float freq, float length, float peak)
        {
            var d = Buffer(length + 0.05f);
            float phase = 0f;
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float pitch = freq * (1f + 1.5f * Mathf.Exp(-t * 40f));
                phase += 2f * Mathf.PI * pitch / Rate;
                float env = Mathf.Exp(-t / (length * 0.3f));
                float noise = f.Process(Rand(), 900f, 0.7f, out _) * Mathf.Exp(-t * 70f);
                d[i] = (Mathf.Sin(phase) + noise * 0.8f) * env;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] Blip(float freq, float length, float peak)
        {
            var d = Buffer(length);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * freq * (1f + t * 3f) / Rate;
                float env = Mathf.Exp(-t * 22f) * Mathf.Min(1f, t * 800f);
                d[i] = (Mathf.Sin(phase) + Mathf.Sin(phase * 2f) * 0.25f) * env;
            }
            Normalize(d, peak);
            return d;
        }

        private static float[] WhaleCall(int variant)
        {
            // A slow, deep moan that glides between pitches, with a breathy overtone and a vast reverb.
            float length = 6.5f + variant * 1.2f;
            var d = Buffer(length);
            float phase = 0f;
            float phase2 = 0f;
            var f = new Svf();
            float[][] contours =
            {
                new[] { 70f, 95f, 82f, 120f, 88f },
                new[] { 110f, 78f, 92f, 66f },
                new[] { 64f, 88f, 140f, 105f, 72f }
            };
            float[] c = contours[variant % contours.Length];
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / length * (c.Length - 1);
                int k = Mathf.Min(c.Length - 2, Mathf.FloorToInt(u));
                float frac = Mathf.SmoothStep(0f, 1f, u - k);
                float freq = Mathf.Lerp(c[k], c[k + 1], frac) * (1f + Mathf.Sin(t * 5.1f) * 0.006f);
                phase += 2f * Mathf.PI * freq / Rate;
                phase2 += 2f * Mathf.PI * freq * 3.01f / Rate;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length));
                env = Mathf.Pow(env, 0.7f);
                float body = Mathf.Sin(phase + Mathf.Sin(phase * 0.5f) * 1.2f);
                float overtone = Mathf.Sin(phase2) * 0.22f * (0.5f + 0.5f * Mathf.Sin(t * 1.3f));
                float breath = f.Process(Rand(), freq * 4f, 0.2f, out float band) * 0.0f + band * 0.18f;
                d[i] = (body * 0.8f + overtone + breath) * env;
            }
            Normalize(d, 0.7f);
            var wet = Reverb(d, 3.5f, 0.8f, 1.0f);
            FadeEdges(wet, 0.05f, 1.5f);
            Normalize(wet, 0.85f);
            return wet;
        }

        private static float[] Chirp(int variant)
        {
            float length = 0.22f + variant * 0.06f;
            var d = Buffer(length);
            float phase = 0f;
            float baseFreq = 2200f + variant * 380f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / length;
                float freq = baseFreq * (1f + 0.35f * Mathf.Sin(u * Mathf.PI * (2 + variant))) * (variant == 1 ? 1.2f - u * 0.4f : 1f);
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Sin(Mathf.PI * u) * (0.6f + 0.4f * Mathf.Sin(u * 50f));
                d[i] = Mathf.Sin(phase) * env;
            }
            Normalize(d, 0.45f);
            return d;
        }

        private static float[] WindLoop(float seconds, float cutoff, float peak)
        {
            var d = Buffer(seconds + 1f);
            var f = new Svf();
            float gust = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                gust = 0.55f + 0.25f * Mathf.Sin(t * 0.9f) + 0.2f * Mathf.Sin(t * 2.3f + 1f);
                float s = f.Process(Rand(), cutoff * (0.6f + gust * 0.6f), 0.35f, out float band);
                d[i] = (s * 0.6f + band * 0.6f) * gust;
            }
            var loop = MakeLoop(d, 1f);
            Normalize(loop, peak);
            return loop;
        }

        private static float[] WaterLoop(float seconds)
        {
            var d = Buffer(seconds + 0.6f);
            var lp = new Svf();
            var hp = new Svf();
            float pink = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float white = Rand();
                pink = pink * 0.97f + white * 0.03f;
                float low = lp.Process(white, 900f, 0.5f, out _);
                hp.Process(white, 4500f, 0.7f, out float hiss);
                float bubbles = Mathf.Sin(t * 2f * Mathf.PI * (300f + 200f * Mathf.Sin(t * 7f))) * 0.04f * Mathf.Max(0f, Mathf.Sin(t * 13f));
                d[i] = low * 0.7f + pink * 2.5f + hiss * 0.25f + bubbles;
            }
            var loop = MakeLoop(d, 0.6f);
            Normalize(loop, 0.75f);
            return loop;
        }

        private static float[] Crickets(float seconds)
        {
            var d = Buffer(seconds + 0.5f);
            for (int c = 0; c < 3; c++)
            {
                float freq = 4300f + c * 450f;
                float rate = 14f + c * 3f;
                float offset = c * 0.7f;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = (float)i / Rate + offset;
                    float burst = Mathf.Max(0f, Mathf.Sin(t * rate * Mathf.PI * 2f));
                    float phrase = Mathf.Max(0f, Mathf.Sin(t * (0.8f + c * 0.23f) * Mathf.PI));
                    d[i] += Mathf.Sin(2f * Mathf.PI * freq * t) * burst * burst * phrase * 0.3f;
                }
            }
            var loop = MakeLoop(d, 0.5f);
            Normalize(loop, 0.35f);
            return loop;
        }

        private static float[] Bird(int variant)
        {
            float length = 0.6f + variant * 0.2f;
            var d = Buffer(length);
            float phase = 0f;
            int notes = 3 + variant;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / length * notes;
                float local = u - Mathf.Floor(u);
                float freq = 2600f + 900f * Mathf.Sin(Mathf.Floor(u) * 1.7f + variant) + 600f * local;
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Sin(Mathf.PI * local) * (local < 0.8f ? 1f : 0f);
                d[i] = Mathf.Sin(phase) * env;
            }
            Normalize(d, 0.3f);
            return Reverb(d, 0.6f, 0.35f, 0.6f);
        }

        private static float[] Whoosh(float seconds)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float env = Mathf.Sin(Mathf.PI * u);
                f.Process(Rand(), 300f + 2500f * u, 0.5f, out float band);
                d[i] = band * env;
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Pluck(float freq, float length)
        {
            // Karplus-Strong string, softened like a kalimba tine.
            var d = Buffer(length);
            int period = Mathf.RoundToInt(Rate / freq);
            var ring = new float[period];
            for (int i = 0; i < period; i++)
            {
                ring[i] = Rand() * 0.6f + Mathf.Sin(2f * Mathf.PI * i / period) * 0.4f;
            }
            int idx = 0;
            float last = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float current = ring[idx];
                float next = (current + last) * 0.4985f;
                last = current;
                ring[idx] = next;
                idx = (idx + 1) % period;
                float t = (float)i / Rate;
                d[i] = current * Mathf.Min(1f, t * 3000f) + Mathf.Sin(2f * Mathf.PI * freq * t) * 0.3f * Mathf.Exp(-t * 2.5f);
            }
            Normalize(d, 0.5f);
            return Reverb(d, 1.2f, 0.35f, 0.7f);
        }

        private static float[] Pad(float root, float seconds)
        {
            var d = Buffer(seconds);
            float[] ratios = { 1f, 1.5f, 2f, 2.5198f, 3f };
            float[] detune = { 0.0f, 0.002f, -0.003f, 0.004f, -0.002f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Sin(Mathf.PI * t / seconds);
                env *= env;
                float s = 0f;
                for (int k = 0; k < ratios.Length; k++)
                {
                    float f = root * ratios[k] * (1f + detune[k]);
                    s += Mathf.Sin(2f * Mathf.PI * f * t + Mathf.Sin(t * (0.3f + k * 0.1f)) * 0.6f) / (1f + k * 0.6f);
                }
                d[i] = s * env;
            }
            Normalize(d, 0.4f);
            return d;
        }

        private static float[] SummitChord()
        {
            float seconds = 7f;
            var d = Buffer(seconds);
            float[] notes = { 146.83f, 220f, 293.66f, 369.99f, 440f, 587.33f };
            for (int n = 0; n < notes.Length; n++)
            {
                float start = n * 0.18f;
                for (int i = Mathf.FloorToInt(start * Rate); i < d.Length; i++)
                {
                    float t = (float)i / Rate - start;
                    float env = Mathf.Min(1f, t * 3f) * Mathf.Exp(-t * 0.35f);
                    d[i] += (Mathf.Sin(2f * Mathf.PI * notes[n] * t) + Mathf.Sin(2f * Mathf.PI * notes[n] * 2f * t) * 0.2f) * env * 0.3f;
                }
            }
            Normalize(d, 0.6f);
            var wet = Reverb(d, 3f, 0.6f, 0.9f);
            FadeEdges(wet, 0.01f, 1f);
            return wet;
        }
    }
}
