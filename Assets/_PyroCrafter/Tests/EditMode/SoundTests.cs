using System;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Editor;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class SoundTests
    {
        private static readonly SoundId[] All = (SoundId[])Enum.GetValues(typeof(SoundId));

        private string _prefix;

        [SetUp]
        public void KeepThePlayersVolume()
        {
            _prefix = VolumeSettings.Prefix;
            VolumeSettings.Prefix = "EditModeTests.Volume.";
        }

        [TearDown]
        public void BringItBack()
        {
            foreach (VolumeChannel channel in Enum.GetValues(typeof(VolumeChannel))) PlayerPrefs.DeleteKey(VolumeSettings.KeyOf(channel));
            VolumeSettings.Prefix = _prefix;
            EventBus.Clear();
        }

        [Test]
        public void EverySound_IsSane_AndNeverClips([ValueSource(nameof(All))] SoundId sound)
        {
            for (var variation = 0; variation < SoundSynth.VariationsOf(sound); variation++)
            {
                var samples = SoundSynth.Render(sound, variation);
                Assert.IsFalse(samples.Any(sample => float.IsNaN(sample) || float.IsInfinity(sample)), "broken samples");
                var peak = samples.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(0.5f, SoundSynth.Peak + 0.001f), "loudness");
                Assert.Less(Mathf.Abs(samples.Average()), 0.01f, "centred");
                if (SoundSynth.IsLoop(sound)) continue;
                Assert.Less(Mathf.Abs(samples[0]), 0.05f, "it would click at the start");
                Assert.Less(Mathf.Abs(samples[^1]), 0.001f, "it would click at the end");
            }
        }

        // The step from the last sample to the first has to be one of those that are inside it anyway.
        [Test]
        public void Loops_HaveNoSeam([Values(SoundId.FuseHiss, SoundId.TipCharge, SoundId.Climb, SoundId.DayAmbience, SoundId.NightAmbience)] SoundId sound)
        {
            Assert.IsTrue(SoundSynth.IsLoop(sound));
            var samples = SoundSynth.Render(sound, 0);
            var steps = samples.Skip(1).Zip(samples, (next, sample) => Mathf.Abs(next - sample)).OrderBy(step => step).ToArray();
            Assert.LessOrEqual(Mathf.Abs(samples[0] - samples[^1]), steps[(int)(steps.Length * 0.999f)]);
        }

        [Test]
        public void TheSameSound_IsAlwaysIdentical_AndItsVersionsAreNot()
        {
            CollectionAssert.AreEqual(SoundSynth.Render(SoundId.Pop, 1), SoundSynth.Render(SoundId.Pop, 1));
            foreach (var sound in new[] { SoundId.Pop, SoundId.StrongPop, SoundId.Burst, SoundId.SkyBurst })
            {
                Assert.GreaterOrEqual(SoundSynth.VariationsOf(sound), 2);
                CollectionAssert.AreNotEqual(SoundSynth.Render(sound, 0), SoundSynth.Render(sound, 1), $"{sound}");
            }
        }

        [Test]
        public void Library_HasEveryFile_WithLightImportSettings()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrarySO>(SoundBuilder.LibraryPath);
            Assert.AreEqual(All.Length, library.Count);
            foreach (var sound in All)
            {
                var entry = library.SoundOf(sound);
                Assert.AreEqual(SoundSynth.VariationsOf(sound), entry.Clips.Count, $"{sound}");
                Assert.Greater(entry.MaxVoices, 0);
                foreach (var clip in entry.Clips)
                {
                    Assert.IsNotNull(clip, $"{sound}");
                    Assert.AreEqual(1, clip.channels, clip.name);
                    Assert.AreEqual(SoundSynth.SampleRate, clip.frequency, clip.name);
                    Assert.AreEqual(SoundSynth.IsAmbience(sound) ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad, clip.loadType, clip.name);
                    StringAssert.EndsWith(".wav", AssetDatabase.GetAssetPath(clip));
                }
            }
        }

        [Test]
        public void Wav_HasAValidHeader_AndKeepsTheSamples()
        {
            var bytes = SoundBuilder.ToWav(new[] { 0f, 0.5f, -1f, 2f });
            Assert.AreEqual(44 + 8, bytes.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.AreEqual(SoundSynth.SampleRate, BitConverter.ToInt32(bytes, 24));
            Assert.AreEqual(8, BitConverter.ToInt32(bytes, 40));
            Assert.AreEqual(16384, BitConverter.ToInt16(bytes, 46), 1);
            Assert.AreEqual(-32767, BitConverter.ToInt16(bytes, 48));
            Assert.AreEqual(32767, BitConverter.ToInt16(bytes, 50), "held at the limit instead of wrapping around");
        }

        [Test]
        public void Limiter_HoldsAPileOfExplosions_AndLeavesTheRestAlone()
        {
            var burst = SoundSynth.Render(SoundId.Burst, 0);
            var loud = burst.SelectMany(sample => new[] { sample * 6f, sample * 6f }).ToArray();
            var release = MasterLimiter.ReleasePerSample(48000);
            var level = 0f;
            MasterLimiter.Process(loud, 2, release, ref level);
            Assert.LessOrEqual(loud.Max(Mathf.Abs), MasterLimiter.Ceiling + 0.001f);

            var quiet = burst.Select(sample => sample * 0.5f).ToArray();
            var before = (float[])quiet.Clone();
            level = 0f;
            MasterLimiter.Process(quiet, 1, release, ref level);
            CollectionAssert.AreEqual(before, quiet);
        }

        [Test]
        public void Volume_IsKept_AndToldToWhoeverPlays()
        {
            var changes = 0;
            void OnChanged(VolumeChanged change) => changes += change.Channel == VolumeChannel.Effects ? 1 : 0;
            EventBus.Subscribe<VolumeChanged>(OnChanged);
            Assert.Greater(VolumeSettings.LevelOf(VolumeChannel.Effects), 0.5f, "heard from the start");

            VolumeSettings.Set(VolumeChannel.Effects, 0.5f);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(0.5f, PlayerPrefs.GetFloat(VolumeSettings.KeyOf(VolumeChannel.Effects)));
            Assert.AreEqual(0.25f, VolumeSettings.GainOf(VolumeChannel.Effects), 0.0001f);
            VolumeSettings.Set(VolumeChannel.Effects, 7f);
            Assert.AreEqual(1f, VolumeSettings.GainOf(VolumeChannel.Effects));
            VolumeSettings.Set(VolumeChannel.Effects, 0f);
            Assert.AreEqual(0f, VolumeSettings.GainOf(VolumeChannel.Effects));
            EventBus.Unsubscribe<VolumeChanged>(OnChanged);
        }
    }
}
