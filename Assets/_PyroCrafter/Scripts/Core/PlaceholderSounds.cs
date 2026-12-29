using System;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Synthesizes stand-in sounds, distinct enough to tell the outcomes apart, until real ones are recorded.</summary>
    internal static class PlaceholderSounds
    {
        private const int SampleRate = 44100;
        private const float Tau = Mathf.PI * 2f;
        // Longer than any flight, so it is always cut by the explosion and never starts over.
        private const float WhistleSeconds = 2.6f;

        /// <param name="time">Seconds since the start of the clip.</param>
        /// <param name="noise">White noise, from -1 to 1.</param>
        /// <param name="previousNoise">Noise of the previous sample. Subtracting it leaves only the treble.</param>
        private delegate float Synth(float time, float noise, float previousNoise);

        public static AudioClip Create(SoundId sound) => sound switch
        {
            SoundId.FuseHiss => Render(sound, 1f, Hiss),
            SoundId.Pop => Render(sound, 0.3f, Pop),
            SoundId.DryClick => Render(sound, 0.12f, DryClick),
            SoundId.HarshBurst => Render(sound, 0.75f, HarshBurst),
            SoundId.StandBell => Render(sound, 1.2f, StandBell),
            SoundId.CashIn => Render(sound, 0.45f, CashIn),
            SoundId.Purchase => Render(sound, 0.6f, Purchase),
            SoundId.Refill => Render(sound, 0.35f, Refill),
            SoundId.Lighter => Render(sound, 0.28f, Lighter),
            SoundId.Approval => Render(sound, 1.1f, Approval),
            SoundId.LevelUp => Render(sound, 1.4f, LevelUp),
            SoundId.Whistle => Render(sound, WhistleSeconds, Whistle),
            _ => throw new ArgumentOutOfRangeException(nameof(sound), sound, null)
        };

        private static AudioClip Render(SoundId sound, float seconds, Synth synth)
        {
            // A fixed seed keeps every session sounding the same.
            var random = new System.Random((int)sound + 1);
            var samples = new float[(int)(seconds * SampleRate)];
            var previous = 0f;
            for (var i = 0; i < samples.Length; i++)
            {
                var noise = (float)(random.NextDouble() * 2.0 - 1.0);
                samples[i] = Mathf.Clamp(synth(i / (float)SampleRate, noise, previous), -1f, 1f);
                previous = noise;
            }

            var clip = AudioClip.Create(sound.ToString(), samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // It loops, so the flutter must complete whole cycles within its one second.
        private static float Hiss(float time, float noise, float previousNoise)
        {
            var flutter = 0.75f + 0.15f * Mathf.Sin(Tau * 7f * time) + 0.1f * Mathf.Sin(Tau * 17f * time);
            return (noise - previousNoise) * 0.3f * flutter;
        }

        private static float Pop(float time, float noise, float previousNoise)
        {
            var body = Mathf.Sin(Tau * (90f + 160f * Mathf.Exp(-40f * time)) * time) * Mathf.Exp(-22f * time);
            return 0.8f * body + 0.9f * noise * Mathf.Exp(-55f * time);
        }

        private static float DryClick(float time, float noise, float previousNoise) =>
            Tick(time, noise) + 0.5f * Tick(time - 0.05f, noise);

        private static float Tick(float time, float noise) => time < 0f ? 0f
            : (0.6f * Mathf.Sin(Tau * 2400f * time) + 0.3f * noise) * Mathf.Exp(-320f * time);

        // Driven into clipping and chopped up, so it sounds torn next to the clean pop.
        private static float HarshBurst(float time, float noise, float previousNoise)
        {
            var sputter = Mathf.PerlinNoise(time * 45f, 0f) > 0.42f ? 1f : 0.25f;
            var blast = 5f * noise * sputter + 3f * Mathf.Sin(Tau * 55f * time);
            return Mathf.Clamp(blast, -1f, 1f) * 0.95f * Mathf.Exp(-6f * time);
        }

        // Two strokes, like a shop door bell.
        private static float StandBell(float time, float noise, float previousNoise) =>
            0.45f * (Chime(time, 1320f, 5f) + Chime(time - 0.22f, 1056f, 5f));

        // Two quick rising notes, so it never gets mistaken for the bell.
        private static float CashIn(float time, float noise, float previousNoise) =>
            0.5f * (Chime(time, 1568f, 18f) + Chime(time - 0.09f, 2093f, 12f));

        // Three soft steps up, like an order confirmation on a website.
        private static float Purchase(float time, float noise, float previousNoise) =>
            0.4f * (Chime(time, 660f, 10f) + Chime(time - 0.1f, 830f, 10f) + Chime(time - 0.2f, 990f, 8f));

        // Rattling grains that settle.
        private static float Refill(float time, float noise, float previousNoise) =>
            (noise - previousNoise) * 0.5f * Mathf.Abs(Mathf.Sin(Tau * 9f * time)) * Mathf.Exp(-7f * time);

        // The lid clinks open and then the wheel scrapes.
        private static float Lighter(float time, float noise, float previousNoise) =>
            0.6f * Chime(time, 3100f, 60f) + (time < 0.12f ? 0f : (noise - previousNoise) * 0.45f * Mathf.Exp(-22f * (time - 0.12f)));

        // A little fanfare: a major chord, one note at a time.
        private static float Approval(float time, float noise, float previousNoise) =>
            0.4f * (Chime(time, 784f, 7f) + Chime(time - 0.12f, 988f, 7f) + Chime(time - 0.24f, 1175f, 6f) + Chime(time - 0.36f, 1568f, 5f));

        // Starts lower and ends higher, so it stands out when it follows the fanfare.
        private static float LevelUp(float time, float noise, float previousNoise) =>
            0.4f * (Chime(time, 523f, 5f) + Chime(time - 0.18f, 784f, 5f) + Chime(time - 0.36f, 1047f, 3.5f));

        // Keeps rising. The angle is the integral of the pitch: multiplying a changing pitch by the time would make it run away.
        private static float Whistle(float time, float noise, float previousNoise)
        {
            const float start = 900f, octavesPerSecond = 0.95f, growth = octavesPerSecond * 0.6931472f;
            var angle = Tau * start * (Mathf.Exp(growth * time) - 1f) / growth + 1.6f * Mathf.Sin(Tau * 13f * time);
            var tone = 0.72f * Mathf.Sin(angle) + 0.2f * Mathf.Sin(2f * angle);
            return 0.6f * Mathf.Clamp01(time * 12f) * (tone + 0.12f * (noise - previousNoise));
        }

        // The second partial is out of tune on purpose: that is what makes it sound like metal.
        private static float Chime(float time, float pitch, float decay) => time < 0f ? 0f
            : (0.75f * Mathf.Sin(Tau * pitch * time) + 0.25f * Mathf.Sin(Tau * pitch * 2.76f * time)) * Mathf.Exp(-decay * time);
    }
}
