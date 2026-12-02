using UnityEngine;

namespace TheShift.Audio
{
    /// <summary>
    /// The boss encounter's sounds, synthesised like the rest: the Tenant's voice (a babbling, formant-shaped
    /// murmur under its subtitles), its roars, wet hits and chitin clanks, the Glare, the Lodgers, the whale's groans,
    /// and the short instrument hits the fight music is sequenced from.
    /// </summary>
    public static partial class SoundBank
    {
        // Vowel formants (first and second, in Hz) for the Tenant's babble: a, o, e, u, i, ae.
        private static readonly Vector2[] Vowels =
        {
            new Vector2(730f, 1090f), new Vector2(570f, 840f), new Vector2(530f, 1840f),
            new Vector2(300f, 870f), new Vector2(390f, 1990f), new Vector2(660f, 1720f)
        };

        private static void BuildBoss()
        {
            Add(SoundId.TenantVoice, 6, Syllable);
            Add(SoundId.TenantRoar, 1, i => Roar(2.4f, 58f, 0.95f));
            Add(SoundId.TenantScreech, 1, i => Screech(1.3f));
            Add(SoundId.TenantHurt, 2, i => Hurt(0.7f, i));
            Add(SoundId.TentacleSlam, 2, i => Slam(1.3f, i));
            Add(SoundId.FleshHit, 3, i => FleshHit(0.24f, i));
            Add(SoundId.ChitinClank, 3, i => Clank(0.2f, i));
            Add(SoundId.EyeBurst, 1, i => EyeBurst(0.9f));
            Add(SoundId.BeamCharge, 1, i => BeamCharge(1.6f));
            Add(SoundId.BeamFire, 1, i => BeamFire(1.5f));
            Add(SoundId.Spit, 1, i => Spit(0.45f));
            Add(SoundId.Splat, 2, i => Splat(0.45f, i));
            Add(SoundId.LodgerChitter, 3, i => Chitter(0.38f, i));
            Add(SoundId.LodgerBurst, 1, i => Splat(0.4f, 3));
            Add(SoundId.SacBurst, 1, i => SacBurst(1.1f));
            Add(SoundId.WhaleGroan, 2, i => Groan(2.8f, i));
            Add(SoundId.Rumble, 1, i => MakeLoop(Rumble(4.6f), 0.6f));
            Add(SoundId.Dissolve, 1, i => Shimmer(2.6f));

            Add(SoundId.BossBoom, 1, i => Boom(0.7f));
            Add(SoundId.BossClack, 2, i => Clack(0.16f, i));
            Add(SoundId.BossBass, 1, i => Bass(73.42f, 0.55f));
            Add(SoundId.BossStab, 1, i => Stab(146.83f, 0.7f));
            Add(SoundId.BossChoir, 1, i => Choir(73.42f, 4.4f));
        }

        // ---------------------------------------------------------------- the Tenant

        /// <summary>A rich buzz at a pitch (the vocal folds) for formant filters to shape into vowels.</summary>
        private static float Glottal(ref float phase, float freq, int harmonics)
        {
            phase += 2f * Mathf.PI * freq / Rate;
            float s = 0f;
            for (int h = 1; h <= harmonics; h++)
            {
                s += Mathf.Sin(phase * h) / h;
            }
            return s;
        }

        private static float[] Syllable(int variant)
        {
            // One murmured syllable, low and pleased with itself, gliding from one vowel into another.
            float length = 0.16f + (variant % 3) * 0.04f;
            var d = Buffer(length + 0.04f);
            Vector2 from = Vowels[variant % Vowels.Length];
            Vector2 to = Vowels[(variant + 2) % Vowels.Length];
            var f1 = new Svf();
            var f2 = new Svf();
            var wet = new Svf();
            float phase = 0f;
            float baseFreq = 92f + variant * 6f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = Mathf.Clamp01(t / length);
                float freq = baseFreq * (1.12f - 0.18f * u) * (1f + Mathf.Sin(t * 31f) * 0.02f);
                float src = Glottal(ref phase, freq, 14) + Rand() * 0.08f;
                Vector2 formant = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, u));
                f1.Process(src, formant.x, 0.18f, out float a);
                f2.Process(src, formant.y, 0.22f, out float b);
                // A wet click at the start, like a tongue in too many teeth.
                wet.Process(Rand(), 2400f, 0.3f, out float click);
                float env = Mathf.Sin(Mathf.PI * u);
                d[i] = (a * 0.8f + b * 0.45f) * env + click * Mathf.Exp(-t * 90f) * 0.4f;
            }
            Normalize(d, 0.75f);
            return d;
        }

        private static float[] Roar(float seconds, float freq, float peak)
        {
            var d = Buffer(seconds);
            var f1 = new Svf();
            var f2 = new Svf();
            var rasp = new Svf();
            float phase = 0f;
            float phaseSub = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float pitch = freq * (1f + 0.5f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.3f))) * (1f + Mathf.Sin(t * 23f) * 0.03f);
                float src = Glottal(ref phase, pitch, 24);
                phaseSub += 2f * Mathf.PI * pitch * 0.5f / Rate;
                f1.Process(src, Mathf.Lerp(380f, 760f, Mathf.Sin(Mathf.PI * u)), 0.2f, out float a);
                f2.Process(src, 1200f, 0.25f, out float b);
                rasp.Process(Rand(), 900f + 600f * Mathf.Sin(Mathf.PI * u), 0.4f, out float noise);
                float env = Mathf.Min(1f, t * 6f) * Mathf.Pow(1f - u, 0.7f);
                float s = a * 0.7f + b * 0.3f + noise * 0.6f + Mathf.Sin(phaseSub) * 0.5f;
                d[i] = (float)System.Math.Tanh(s * 2.2f) * env;
            }
            Normalize(d, peak * 0.8f);
            var w = Reverb(d, 1.8f, 0.55f, 0.9f);
            FadeEdges(w, 0.01f, 0.8f);
            Normalize(w, peak);
            return w;
        }

        private static float[] Screech(float seconds)
        {
            var d = Buffer(seconds);
            var band = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float pitch = Mathf.Lerp(700f, 1500f, Mathf.Sin(Mathf.PI * 0.5f * Mathf.Min(1f, u * 2f))) * (1f + Mathf.Sin(t * 41f) * 0.05f);
                float src = Glottal(ref phase, pitch, 6);
                band.Process(Rand(), pitch * 2f, 0.3f, out float n);
                float env = Mathf.Min(1f, t * 20f) * (1f - u);
                d[i] = (float)System.Math.Tanh((src + n * 0.8f) * 1.8f) * env;
            }
            Normalize(d, 0.6f);
            return Reverb(d, 1f, 0.4f, 0.7f);
        }

        private static float[] Hurt(float seconds, int variant)
        {
            var d = Buffer(seconds);
            var f1 = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float pitch = (variant == 0 ? 420f : 360f) * Mathf.Lerp(1.3f, 0.45f, u) * (1f + Mathf.Sin(t * 47f) * 0.04f);
                float src = Glottal(ref phase, pitch, 12);
                f1.Process(src, 900f, 0.25f, out float a);
                float env = Mathf.Min(1f, t * 30f) * Mathf.Pow(1f - u, 1.4f);
                d[i] = (float)System.Math.Tanh((a + src * 0.2f) * 2f) * env;
            }
            Normalize(d, 0.7f);
            return Reverb(d, 0.8f, 0.35f, 0.6f);
        }

        private static float[] Slam(float seconds, int variant)
        {
            var thump = Thump(42f + variant * 6f, 0.7f, 1f);
            var crunch = Crumble(0.6f, 1900f, 0.7f);
            var d = Buffer(seconds);
            for (int i = 0; i < d.Length; i++)
            {
                float s = i < thump.Length ? thump[i] : 0f;
                s += i < crunch.Length ? crunch[i] * 0.8f : 0f;
                d[i] = (float)System.Math.Tanh(s * 1.6f);
            }
            Normalize(d, 0.8f);
            var w = Reverb(d, 1.2f, 0.4f, 0.8f);
            Normalize(w, 1f);
            return w;
        }

        private static float[] FleshHit(float seconds, int variant)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float pitch = (120f + variant * 25f) * (1f + 2f * Mathf.Exp(-t * 50f));
                phase += 2f * Mathf.PI * pitch / Rate;
                // The squelch: noise through a filter that sweeps down, like flesh closing over the blow.
                float low = f.Process(Rand(), Mathf.Lerp(3200f, 400f, Mathf.Clamp01(t / seconds)), 0.25f, out float band);
                float env = Mathf.Exp(-t * 18f);
                d[i] = (Mathf.Sin(phase) * 0.8f + band * 0.9f + low * 0.3f) * env;
            }
            Normalize(d, 0.85f);
            return d;
        }

        private static float[] Clank(float seconds, int variant)
        {
            var d = Buffer(seconds + 0.2f);
            float[] partials = { 1f, 2.31f, 3.9f, 5.7f };
            float baseFreq = 540f + variant * 70f;
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int p = 0; p < partials.Length; p++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * baseFreq * partials[p] * t) * Mathf.Exp(-t * (16f + p * 10f)) / (1f + p);
                }
                f.Process(Rand(), 3000f, 0.4f, out float band);
                d[i] = s + band * Mathf.Exp(-t * 120f) * 0.8f;
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] EyeBurst(float seconds)
        {
            var pop = Splat(0.5f, 1);
            var d = Buffer(seconds);
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                // A falling glassy whine as the light in the eye goes out.
                float pitch = Mathf.Lerp(1400f, 300f, Mathf.Clamp01(t / seconds));
                phase += 2f * Mathf.PI * pitch / Rate;
                d[i] = (i < pop.Length ? pop[i] : 0f) + Mathf.Sin(phase) * 0.35f * Mathf.Exp(-t * 3.5f);
            }
            Normalize(d, 0.8f);
            return Reverb(d, 0.9f, 0.35f, 0.7f);
        }

        private static float[] BeamCharge(float seconds)
        {
            var d = Buffer(seconds);
            float phase = 0f;
            float phase2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float pitch = Mathf.Lerp(110f, 660f, u * u);
                phase += 2f * Mathf.PI * pitch / Rate;
                phase2 += 2f * Mathf.PI * pitch * 1.01f / Rate;
                float tremolo = 0.6f + 0.4f * Mathf.Sin(t * Mathf.Lerp(8f, 40f, u) * Mathf.PI * 2f);
                d[i] = (Mathf.Sin(phase) + Mathf.Sin(phase2 * 2f) * 0.4f) * tremolo * Mathf.Min(1f, t * 4f) * (0.4f + u * 0.6f);
            }
            Normalize(d, 0.55f);
            return d;
        }

        private static float[] BeamFire(float seconds)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                phase += 2f * Mathf.PI * (220f + Mathf.Sin(t * 13f) * 6f) / Rate;
                float saw = (phase / Mathf.PI % 2f) - 1f;
                f.Process(Rand(), 2600f, 0.3f, out float band);
                float env = Mathf.Min(1f, t * 40f) * Mathf.Min(1f, (1f - u) * 6f);
                d[i] = (float)System.Math.Tanh((saw * 0.7f + band * 0.7f) * 1.5f) * env;
            }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Spit(float seconds)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                f.Process(Rand(), Mathf.Lerp(600f, 3000f, u), 0.2f, out float band);
                float gurgle = 0.6f + 0.4f * Mathf.Sin(t * 180f + Mathf.Sin(t * 23f) * 6f);
                d[i] = band * Mathf.Sin(Mathf.PI * u) * gurgle;
            }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Splat(float seconds, int variant)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float low = f.Process(Rand(), Mathf.Lerp(2400f, 300f, u) + variant * 150f, 0.3f, out float band);
                float drops = Mathf.Abs(Mathf.Sin(t * (140f + variant * 30f) + Mathf.Sin(t * 19f) * 5f));
                d[i] = (band * 0.8f + low * 0.6f) * Mathf.Exp(-t * 10f) * (0.5f + drops * 0.5f) * Mathf.Min(1f, t * 600f);
            }
            Normalize(d, 0.75f);
            return d;
        }

        private static float[] Chitter(float seconds, int variant)
        {
            var d = Buffer(seconds);
            float rate = 38f + variant * 9f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float cycle = t * rate % 1f;
                float click = cycle < 0.12f ? Mathf.Sin(cycle / 0.12f * Mathf.PI) : 0f;
                float tone = Mathf.Sin(2f * Mathf.PI * (2600f + variant * 300f) * t);
                d[i] = (tone * 0.6f + Rand() * 0.6f) * click * Mathf.Sin(Mathf.PI * u);
            }
            Normalize(d, 0.45f);
            return d;
        }

        private static float[] SacBurst(float seconds)
        {
            var a = Splat(0.7f, 2);
            var b = Thump(70f, 0.5f, 1f);
            var d = Buffer(seconds);
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] * 0.7f : 0f);
            }
            Normalize(d, 0.8f);
            return Reverb(d, 1f, 0.35f, 0.8f);
        }

        private static float[] Groan(float seconds, int variant)
        {
            // The whale in pain: a strained moan that bends down, with a rasp the healthy song never has.
            var d = Buffer(seconds);
            var f1 = new Svf();
            var f2 = new Svf();
            var rasp = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float pitch = (variant == 0 ? 120f : 96f) * Mathf.Lerp(1.15f, 0.6f, u * u) * (1f + Mathf.Sin(t * 5f) * 0.02f);
                float src = Glottal(ref phase, pitch, 10);
                f1.Process(src, 480f, 0.25f, out float a);
                f2.Process(src, 1100f, 0.3f, out float b);
                rasp.Process(Rand(), pitch * 4f, 0.5f, out float n);
                float env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.6f);
                d[i] = (Mathf.Sin(phase) * 0.5f + a * 0.45f + b * 0.2f + n * 0.25f) * env;
            }
            Normalize(d, 0.7f);
            var w = Reverb(d, 3.5f, 0.8f, 1f);
            FadeEdges(w, 0.05f, 1.5f);
            Normalize(w, 0.9f);
            return w;
        }

        private static float[] Rumble(float seconds)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            float slow = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                slow += (Rand() - slow) * 0.002f;
                float low = f.Process(Rand(), 110f + 40f * Mathf.Sin(t * 1.3f), 0.5f, out _);
                d[i] = low * (0.7f + slow * 4f);
            }
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Shimmer(float seconds)
        {
            var d = Buffer(seconds);
            float[] notes = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f, 1760f };
            for (int n = 0; n < 26; n++)
            {
                float start = (float)_rng.NextDouble() * (seconds - 0.8f);
                float freq = notes[_rng.Next(notes.Length)];
                int s0 = Mathf.FloorToInt(start * Rate);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (float)(i - s0) / Rate;
                    d[i] += Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 5f) * Mathf.Min(1f, t * 200f) * 0.2f;
                }
            }
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                f.Process(Rand(), 5000f, 0.5f, out float hiss);
                d[i] += hiss * 0.05f * Mathf.Sin(Mathf.PI * t / seconds);
            }
            Normalize(d, 0.5f);
            return Reverb(d, 1.5f, 0.5f, 0.8f);
        }

        // ---------------------------------------------------------------- music hits

        private static float[] Boom(float seconds)
        {
            // A taiko-like drum: a low pitched skin with a short slap of noise.
            var d = Buffer(seconds);
            float phase = 0f;
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float pitch = 62f * (1f + 1.2f * Mathf.Exp(-t * 30f));
                phase += 2f * Mathf.PI * pitch / Rate;
                f.Process(Rand(), 700f, 0.5f, out float band);
                d[i] = (Mathf.Sin(phase) * Mathf.Exp(-t * 6f) + band * Mathf.Exp(-t * 40f) * 0.7f);
            }
            Normalize(d, 0.9f);
            return Reverb(d, 0.6f, 0.25f, 0.6f);
        }

        private static float[] Clack(float seconds, int variant)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                f.Process(Rand(), variant == 0 ? 2200f : 3400f, 0.2f, out float band);
                d[i] = (band + Mathf.Sin(2f * Mathf.PI * (variant == 0 ? 520f : 760f) * t) * 0.6f) * Mathf.Exp(-t * 45f);
            }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Bass(float freq, float seconds)
        {
            var d = Buffer(seconds);
            var f = new Svf();
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                phase += 2f * Mathf.PI * freq / Rate;
                float saw = (phase / Mathf.PI % 2f) - 1f;
                float low = f.Process(saw, 200f + 900f * Mathf.Exp(-t * 14f), 0.35f, out _);
                float env = Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 3.2f);
                d[i] = (low + Mathf.Sin(phase) * 0.6f) * env;
            }
            Normalize(d, 0.75f);
            return d;
        }

        private static float[] Stab(float freq, float seconds)
        {
            // A brassy power chord (root, fifth, octave): neither major nor minor, so it can be pitched to any root.
            var d = Buffer(seconds);
            float[] ratios = { 1f, 1.4983f, 2f, 0.5f };
            float[] phases = new float[ratios.Length];
            var f = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int k = 0; k < ratios.Length; k++)
                {
                    phases[k] += 2f * Mathf.PI * freq * ratios[k] * (1f + (k - 1.5f) * 0.002f) / Rate;
                    s += ((phases[k] / Mathf.PI % 2f) - 1f) / (1f + k * 0.3f);
                }
                float low = f.Process(s, 400f + 2600f * Mathf.Exp(-t * 7f), 0.3f, out _);
                float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 4.5f);
                d[i] = low * env;
            }
            Normalize(d, 0.6f);
            return Reverb(d, 0.8f, 0.3f, 0.7f);
        }

        private static float[] Choir(float freq, float seconds)
        {
            // Voices on "ah" holding root and fifth over two octaves, slowly swelling and fading.
            var d = Buffer(seconds);
            float[] ratios = { 2f, 3f, 4f, 6f };
            float[] phases = new float[ratios.Length * 2];
            var f1 = new Svf();
            var f2 = new Svf();
            for (int i = 0; i < d.Length; i++)
            {
                float t = (float)i / Rate;
                float u = t / seconds;
                float src = 0f;
                for (int k = 0; k < ratios.Length; k++)
                {
                    for (int v = 0; v < 2; v++)
                    {
                        int idx = k * 2 + v;
                        float detune = 1f + (v == 0 ? -0.004f : 0.005f) + Mathf.Sin(t * (4.6f + idx * 0.3f)) * 0.003f;
                        phases[idx] += 2f * Mathf.PI * freq * ratios[k] * detune / Rate;
                        src += ((phases[idx] / Mathf.PI % 2f) - 1f) / (1f + k * 0.5f);
                    }
                }
                f1.Process(src, 760f, 0.2f, out float a);
                f2.Process(src, 1150f, 0.25f, out float b);
                float env = Mathf.Sin(Mathf.PI * u);
                d[i] = (a * 0.7f + b * 0.4f) * env;
            }
            Normalize(d, 0.45f);
            var w = Reverb(d, 2f, 0.5f, 0.9f);
            FadeEdges(w, 0.02f, 1f);
            return w;
        }
    }
}
