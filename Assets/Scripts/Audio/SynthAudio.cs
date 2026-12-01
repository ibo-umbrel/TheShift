using UnityEngine;

namespace Dawnreach.Audio
{
    /// <summary>
    /// Every sound in the game, synthesised into AudioClips at startup. No recorded audio is used.
    /// </summary>
    public static class SynthAudio
    {
        public const int SampleRate = 22050;

        private static System.Random random = new System.Random(7);

        private static float Rand() => (float)random.NextDouble() * 2f - 1f;

        private static AudioClip Make(string name, float[] data)
        {
            // Normalise softly so variants sit at a similar loudness.
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float gain = Mathf.Min(1f / peak, 4f) * 0.9f;
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * SampleRate)];

        /// <summary>One-pole low-pass, in place.</summary>
        private static void LowPass(float[] d, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float y = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                y += a * (d[i] - y);
                d[i] = y;
            }
        }

        private static void HighPass(float[] d, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                low += a * (d[i] - low);
                d[i] -= low;
            }
        }

        private static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) * decay);
        }

        // ---------- effects ----------

        public static AudioClip Footstep(string surface, int variant)
        {
            random = new System.Random(100 + variant * 13 + surface.GetHashCode() % 1000);
            float length = surface == "stone" ? 0.11f : 0.16f;
            float[] d = Buffer(length);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float grit = Rand();
                float grains = Rand() > 0.6f ? 1f : 0.35f;
                d[i] = grit * grains * Env(t, 0.004f, surface == "stone" ? 45f : 28f);
            }
            switch (surface)
            {
                case "grass": LowPass(d, 1500f + variant * 150f); HighPass(d, 180f); break;
                case "leaves": LowPass(d, 3500f); HighPass(d, 900f); break;
                case "wood": LowPass(d, 900f); break;
                case "crystal": LowPass(d, 5000f); HighPass(d, 1200f); break;
                default: LowPass(d, 2800f + variant * 200f); HighPass(d, 300f); break;
            }
            // A soft body thump under every step.
            float thumpFreq = surface == "wood" ? 150f : (surface == "stone" ? 110f : 85f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                d[i] += Mathf.Sin(2f * Mathf.PI * thumpFreq * t) * Env(t, 0.003f, 40f) * 0.6f;
                if (surface == "crystal") d[i] += Mathf.Sin(2f * Mathf.PI * (2400f + variant * 300f) * t) * Env(t, 0.001f, 30f) * 0.25f;
            }
            return Make($"step_{surface}_{variant}", d);
        }

        public static AudioClip MineHit(string surface, int variant)
        {
            random = new System.Random(300 + variant * 17 + surface.Length);
            float[] d = Buffer(0.14f);
            float ring = surface == "stone" ? 1150f + variant * 90f : (surface == "wood" ? 420f + variant * 40f : (surface == "crystal" ? 2100f + variant * 160f : 260f + variant * 30f));
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float click = Rand() * Env(t, 0.0008f, 160f);
                float tone = Mathf.Sin(2f * Mathf.PI * ring * t) * Env(t, 0.001f, surface == "crystal" ? 22f : 55f) * (surface == "soil" ? 0.3f : 0.55f);
                float body = Mathf.Sin(2f * Mathf.PI * 95f * t) * Env(t, 0.002f, 35f) * 0.5f;
                d[i] = click + tone + body;
            }
            if (surface == "soil") LowPass(d, 1400f);
            return Make($"hit_{surface}_{variant}", d);
        }

        public static AudioClip Break(string surface, int variant)
        {
            random = new System.Random(500 + variant * 19 + surface.Length * 7);
            float[] d = Buffer(0.42f);
            float grainChance = 0.08f;
            float level = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                // Crumble: bursts of grains that thin out.
                if ((float)random.NextDouble() < grainChance * Mathf.Exp(-t * 6f) * 0.06f) level = 1f;
                level *= 0.9975f;
                d[i] = Rand() * (0.25f + level) * Env(t, 0.003f, 9f);
            }
            LowPass(d, surface == "stone" ? 2600f : (surface == "crystal" ? 6000f : 1300f));
            HighPass(d, 120f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                d[i] += Mathf.Sin(2f * Mathf.PI * (70f + variant * 6f) * t) * Env(t, 0.003f, 18f) * 0.7f;
                if (surface == "crystal")
                {
                    d[i] += (Mathf.Sin(2f * Mathf.PI * 1760f * t) + Mathf.Sin(2f * Mathf.PI * 2637f * t) * 0.6f) * Env(t, 0.002f, 7f) * 0.3f;
                }
            }
            return Make($"break_{surface}_{variant}", d);
        }

        public static AudioClip Place(int variant)
        {
            random = new System.Random(700 + variant);
            float[] d = Buffer(0.16f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(190f, 95f, t / 0.16f) + variant * 8f;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Env(t, 0.002f, 26f) + Rand() * Env(t, 0.001f, 120f) * 0.5f;
            }
            LowPass(d, 2200f);
            return Make($"place_{variant}", d);
        }

        public static AudioClip Land(int variant)
        {
            random = new System.Random(800 + variant);
            float[] d = Buffer(0.25f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                d[i] = Mathf.Sin(2f * Mathf.PI * (65f + variant * 5f) * t) * Env(t, 0.003f, 16f) + Rand() * Env(t, 0.002f, 30f) * 0.5f;
            }
            LowPass(d, 900f);
            return Make($"land_{variant}", d);
        }

        public static AudioClip Jump()
        {
            random = new System.Random(900);
            float[] d = Buffer(0.22f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                d[i] = Rand() * Mathf.Sin(Mathf.PI * t / 0.22f);
            }
            LowPass(d, 900f);
            HighPass(d, 250f);
            return Make("jump", d);
        }

        public static AudioClip Chirp(int variant)
        {
            float[] d = Buffer(0.22f);
            float baseFreq = 2300f + variant * 380f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float pulse = t < 0.08f ? 1f : (t > 0.11f && t < 0.2f ? 0.8f : 0f);
                float f = baseFreq + Mathf.Sin(t * 70f) * 300f + t * 3000f;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * pulse * Env(t % 0.11f, 0.004f, 30f);
            }
            return Make($"chirp_{variant}", d);
        }

        public static AudioClip Squeak()
        {
            float[] d = Buffer(0.18f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(3400f, 1900f, t / 0.18f);
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Env(t, 0.005f, 14f);
            }
            return Make("squeak", d);
        }

        public static AudioClip UiTick(bool press)
        {
            float[] d = Buffer(press ? 0.12f : 0.05f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float a = Mathf.Sin(2f * Mathf.PI * (press ? 880f : 1760f) * t);
                float b = Mathf.Sin(2f * Mathf.PI * (press ? 1320f : 2640f) * t) * 0.5f;
                float c = press ? Mathf.Sin(2f * Mathf.PI * 1760f * Mathf.Max(0f, t - 0.04f)) * (t > 0.04f ? 0.7f : 0f) : 0f;
                d[i] = (a + b + c) * Env(t, 0.001f, press ? 26f : 90f);
            }
            return Make(press ? "ui_press" : "ui_hover", d);
        }

        // ---------- loops and long sounds ----------

        /// <summary>Crossfades the tail into the head so the clip loops without a click.</summary>
        private static AudioClip MakeLoop(string name, float[] d, int fade)
        {
            for (int i = 0; i < fade; i++)
            {
                float t = i / (float)fade;
                int tail = d.Length - fade + i;
                d[i] = d[i] * t + d[tail] * (1f - t);
            }
            var trimmed = new float[d.Length - fade];
            System.Array.Copy(d, trimmed, trimmed.Length);
            return Make(name, trimmed);
        }

        public static AudioClip Wind(bool strong)
        {
            random = new System.Random(strong ? 1200 : 1100);
            float[] d = Buffer(8f);
            float brown = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                brown = Mathf.Clamp(brown + Rand() * 0.04f, -1f, 1f) * 0.998f;
                float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.9f + Mathf.Sin(t * 0.31f) * 2f);
                d[i] = brown * gust + Rand() * (strong ? 0.35f : 0.05f) * gust;
            }
            LowPass(d, strong ? 2400f : 700f);
            HighPass(d, strong ? 120f : 60f);
            return MakeLoop(strong ? "wind_fall" : "wind", d, SampleRate);
        }

        public static AudioClip Waterfall()
        {
            random = new System.Random(1300);
            float[] d = Buffer(5f);
            float pink = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                pink = pink * 0.85f + Rand() * 0.15f;
                d[i] = pink * 0.7f + Rand() * 0.3f;
            }
            LowPass(d, 1800f);
            HighPass(d, 90f);
            return MakeLoop("waterfall", d, SampleRate / 2);
        }

        public static AudioClip WhaleSong(int variant)
        {
            random = new System.Random(1400 + variant);
            float length = 7.5f;
            float[] dry = Buffer(length);
            float phase = 0f;
            float start = 62f + variant * 9f;
            for (int i = 0; i < dry.Length; i++)
            {
                float t = i / (float)SampleRate;
                float u = t / length;
                // A long rising moan that bends down at the end, with slow vibrato.
                float glide = variant % 2 == 0
                    ? start * (1f + 1.1f * Mathf.Sin(Mathf.PI * Mathf.Min(u * 1.3f, 1f)))
                    : start * (1.6f - 0.7f * u + 0.3f * Mathf.Sin(u * 9f));
                float f = glide * (1f + 0.012f * Mathf.Sin(t * 5.5f));
                phase += 2f * Mathf.PI * f / SampleRate;
                float voice = Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 2f + 0.3f) + 0.28f * Mathf.Sin(phase * 3f) + 0.12f * Mathf.Sin(phase * 5f);
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 5f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) * 2.2f));
                dry[i] = voice * env;
            }
            LowPass(dry, 900f);
            // Cavernous echoes of open sky.
            float[] d = new float[dry.Length];
            int[] delays = { 0, (int)(0.37f * SampleRate), (int)(0.81f * SampleRate), (int)(1.4f * SampleRate) };
            float[] gains = { 1f, 0.45f, 0.28f, 0.16f };
            for (int k = 0; k < delays.Length; k++)
            {
                for (int i = delays[k]; i < d.Length; i++) d[i] += dry[i - delays[k]] * gains[k];
            }
            return Make($"whale_{variant}", d);
        }

        public static AudioClip Chord(float seconds, float[] frequencies, string name)
        {
            float[] d = Buffer(seconds);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 1.5f) * Mathf.Clamp01((seconds - t) / 3f);
                float s = 0f;
                for (int k = 0; k < frequencies.Length; k++)
                {
                    float f = frequencies[k] * (1f + 0.002f * Mathf.Sin(t * (0.7f + k)));
                    s += Mathf.Sin(2f * Mathf.PI * f * t) / (1f + k * 0.3f);
                    s += Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.15f;
                }
                d[i] = s * env;
            }
            return Make(name, d);
        }

        private static readonly float[][] Progression =
        {
            new[] { 146.83f, 220f, 277.18f, 369.99f },   // D maj7 (D A C# F#)
            new[] { 123.47f, 185f, 220f, 293.66f },      // B min7
            new[] { 98f, 146.83f, 196f, 246.94f, 369.99f }, // G maj7
            new[] { 110f, 164.81f, 220f, 277.18f, 329.63f }, // A6/9
        };

        private static readonly float[] Pentatonic = { 293.66f, 329.63f, 369.99f, 440f, 493.88f, 587.33f, 659.25f, 739.99f };

        /// <summary>A slow, warm ambient loop: soft pad chords with a sparse plucked line.</summary>
        public static AudioClip Music()
        {
            random = new System.Random(2024);
            const float chordLength = 9f;
            float length = chordLength * Progression.Length;
            float[] d = Buffer(length + 3f);
            float[] phases = new float[24];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SampleRate;
                int chord = Mathf.Min((int)(t / chordLength), Progression.Length - 1);
                float local = t - chord * chordLength;
                float s = 0f;
                float[] notes = Progression[chord % Progression.Length];
                float env = Mathf.Clamp01(local / 2.5f) * Mathf.Clamp01((chordLength + 1.5f - local) / 2.5f);
                for (int k = 0; k < notes.Length; k++)
                {
                    float f = notes[k] * (1f + 0.003f * Mathf.Sin(t * 0.4f + k));
                    // Two slightly detuned triangles per note for warmth.
                    s += Triangle(t * f) * 0.5f + Triangle(t * f * 1.004f + 0.3f) * 0.5f;
                }
                d[i] = s * env * 0.12f;
            }
            // Let each chord tail ring over the next.
            LowPass(d, 1100f);

            // Plucked line: one note every couple of beats, chosen from the scale.
            float beat = 0.75f;
            for (float t0 = 1.5f; t0 < length; t0 += beat)
            {
                if (random.NextDouble() > 0.42) continue;
                float f = Pentatonic[random.Next(Pentatonic.Length)];
                int startSample = (int)(t0 * SampleRate);
                int count = (int)(2.2f * SampleRate);
                for (int i = 0; i < count && startSample + i < d.Length; i++)
                {
                    float t = i / (float)SampleRate;
                    float pluck = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * Env(t, 0.004f, 2.4f);
                    d[startSample + i] += pluck * 0.1f;
                    // Echo.
                    int echo = startSample + i + (int)(0.56f * SampleRate);
                    if (echo < d.Length) d[echo] += pluck * 0.045f;
                }
            }
            return MakeLoop("music", d, 3 * SampleRate);
        }

        private static float Triangle(float x)
        {
            float f = x - Mathf.Floor(x);
            return 4f * Mathf.Abs(f - 0.5f) - 1f;
        }
    }
}
