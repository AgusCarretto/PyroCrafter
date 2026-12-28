using System;
using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Synthesizes stand-in sounds, distinct enough to tell the outcomes apart, until real ones are recorded.</summary>
    internal static class PlaceholderSounds
    {
        private const int SampleRate = 44100;
        private const float Tau = Mathf.PI * 2f;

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
    }
}
