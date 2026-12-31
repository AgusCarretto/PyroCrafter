using System;
using System.Linq;
using NUnit.Framework;
using PyroCrafter.Core;
using PyroCrafter.Editor;
using PyroCrafter.Pyrotechnics;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Tests
{
    public sealed class SoundTests
    {
        private static readonly SoundId[] All = (SoundId[])Enum.GetValues(typeof(SoundId));
        private static readonly SoundId[] Drawn = All.Where(sound => !SoundBuilder.IsRecorded(sound)).ToArray();
        private static readonly SoundId[] Recorded = All.Where(SoundBuilder.IsRecorded).ToArray();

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
        public void EveryDrawnSound_IsSane_AndNeverClips([ValueSource(nameof(Drawn))] SoundId sound)
        {
            for (var variation = 0; variation < SoundSynth.VariationsOf(sound); variation++)
            {
                var samples = SoundSynth.Render(sound, variation);
                Assert.IsFalse(samples.Any(sample => float.IsNaN(sample) || float.IsInfinity(sample)), "broken samples");
                var peak = samples.Max(Mathf.Abs);
                Assert.That(peak, Is.InRange(0.5f, SoundSynth.Peak + 0.001f), "loudness");
                Assert.Less(Mathf.Abs(samples.Average()), 0.01f, "centred");
                if (SoundSynth.IsAmbience(sound)) continue;
                Assert.Less(Mathf.Abs(samples[0]), 0.05f, "it would click at the start");
                Assert.Less(Mathf.Abs(samples[^1]), 0.001f, "it would click at the end");
            }
        }

        [Test]
        public void EveryRecording_StartsAtOnce_AndNeverClips([ValueSource(nameof(Recorded))] SoundId sound)
        {
            for (var version = 0; version < SoundBuilder.VersionsOf(sound); version++)
            {
                var samples = ReadWav(SoundBuilder.PathOf(sound, version));
                var peak = samples.Max(Mathf.Abs);
                Assert.AreEqual(SoundSynth.Peak, peak, 0.003f, "a decibel under the limit");
                Assert.Less(Mathf.Abs(samples.Average()), 0.01f, "centred");
                if (SoundBuilder.IsLoop(sound)) continue;
                Assert.Less(Array.FindIndex(samples, sample => Mathf.Abs(sample) > peak * 0.05f), SoundSynth.SampleRate / 50, "silence at the start");
                Assert.Less(Mathf.Abs(samples[0]), 0.1f, "it would click at the start");
                Assert.Less(samples.TakeLast(20).Max(Mathf.Abs), 0.003f, "it would click at the end");
            }
        }

        [Test]
        public void Recordings_CannotBeDrawn_AndWhatTheyReplacedIsGone()
        {
            foreach (var sound in Recorded)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => SoundSynth.Render(sound, 0), $"{sound}");
                for (var version = 1; version <= 3; version++) FileAssert.DoesNotExist($"{SoundBuilder.Folder}/{sound}{version}.wav");
                FileAssert.DoesNotExist($"{SoundBuilder.Folder}/{sound}.wav");
            }
        }

        [Test]
        public void RawRecordings_AreNotInTheGame()
        {
            var used = AssetDatabase.GetDependencies(EditorBuildSettings.scenes.Select(scene => scene.path).ToArray(), true);
            Assert.IsTrue(used.Contains(SoundBuilder.PathOf(SoundId.Burst, 0)), "the edited ones are");
            Assert.IsEmpty(used.Where(path => path.StartsWith(SoundBuilder.Folder + "/raw", StringComparison.OrdinalIgnoreCase)));
        }

        [Test]
        public void WhatIsHeard_LastsAsLongAsWhatIsSeen()
        {
            var effect = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_PyroCrafter/Prefabs/PyroEffect.prefab");
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrarySO>(SoundBuilder.LibraryPath);
            var jet = new SerializedObject(effect.GetComponentInChildren<FountainJet>(true)).FindProperty("seconds").floatValue;
            var pour = library.SoundOf(SoundId.Fountain);
            Assert.GreaterOrEqual(pour.Clips[0].length / (1f + pour.PitchSpread), jet, "at its fastest");
            // The whistle and what pushes it have to fit in the climb.
            var flight = new SerializedObject(effect.GetComponentInChildren<RocketFlight>(true));
            Assert.Less(library.SoundOf(SoundId.Whistle).Clips[0].length + 0.5f, flight.FindProperty("whistling.seconds").floatValue);
            Assert.Less(library.SoundOf(SoundId.HeavyLaunch).Clips[0].length, flight.FindProperty("raining.seconds").floatValue);
        }

        // The step from the last sample to the first has to be one of those that are inside it anyway.
        [Test]
        public void Loops_HaveNoSeam([Values(SoundId.FuseHiss, SoundId.TipCharge, SoundId.DayAmbience, SoundId.NightAmbience)] SoundId sound)
        {
            Assert.IsTrue(SoundBuilder.IsLoop(sound));
            var samples = ReadWav(SoundBuilder.PathOf(sound, 0));
            var steps = samples.Skip(1).Zip(samples, (next, sample) => Mathf.Abs(next - sample)).OrderBy(step => step).ToArray();
            Assert.LessOrEqual(Mathf.Abs(samples[0] - samples[^1]), steps[(int)(steps.Length * 0.999f)]);
        }

        [Test]
        public void TheSameSound_IsAlwaysIdentical_AndItsVersionsAreNot()
        {
            CollectionAssert.AreEqual(SoundSynth.Render(SoundId.PaperRoll, 1), SoundSynth.Render(SoundId.PaperRoll, 1));
            CollectionAssert.AreNotEqual(SoundSynth.Render(SoundId.PaperRoll, 0), SoundSynth.Render(SoundId.PaperRoll, 1));
            foreach (var sound in new[] { SoundId.Pop, SoundId.StrongPop, SoundId.Burst, SoundId.SkyBurst, SoundId.RainBurst, SoundId.Lighter })
            {
                Assert.GreaterOrEqual(SoundBuilder.VersionsOf(sound), 2);
                CollectionAssert.AreNotEqual(ReadWav(SoundBuilder.PathOf(sound, 0)), ReadWav(SoundBuilder.PathOf(sound, 1)), $"{sound}");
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
                Assert.AreEqual(SoundBuilder.VersionsOf(sound), entry.Clips.Count, $"{sound}");
                Assert.Greater(entry.MaxVoices, 0);
                Assert.Greater(entry.Volume, 0f, $"{sound}");
                for (var version = 0; version < entry.Clips.Count; version++)
                {
                    var clip = entry.Clips[version];
                    Assert.IsNotNull(clip, $"{sound}");
                    Assert.AreEqual(1, clip.channels, clip.name);
                    Assert.AreEqual(SoundSynth.SampleRate, clip.frequency, clip.name);
                    Assert.AreEqual(SoundBuilder.LoadTypeOf(sound), clip.loadType, clip.name);
                    Assert.AreEqual(SoundBuilder.PathOf(sound, version), AssetDatabase.GetAssetPath(clip));
                    // Padding would leave a hole each time it goes round.
                    if (SoundBuilder.IsRecorded(sound)) Assert.AreEqual(ReadWav(SoundBuilder.PathOf(sound, version)).Length, clip.samples, clip.name);
                }
            }
        }

        // Every clip has the same peak, so what makes one bigger is how much of it is that loud, and its level.
        [Test]
        public void Explosions_GetBigger_FromTheCrackerToTheGreatRocket()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrarySO>(SoundBuilder.LibraryPath);
            float Weight(SoundId sound) => Enumerable.Range(0, SoundBuilder.VersionsOf(sound)).Average(version =>
                Mathf.Sqrt(ReadWav(SoundBuilder.PathOf(sound, version)).Take(SoundSynth.SampleRate * 2 / 5).Average(sample => sample * sample))) * library.SoundOf(sound).Volume;
            Assert.Greater(Weight(SoundId.Burst), 2f * Weight(SoundId.StrongPop));
            Assert.Greater(Weight(SoundId.Burst), 2f * Weight(SoundId.SkyBurst));
            Assert.Greater(Weight(SoundId.RainBurst), 1.1f * Weight(SoundId.Burst));
            Assert.Greater(library.SoundOf(SoundId.RainBurst).Reach, 27f, "at full strength from where it opens");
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
            var burst = ReadWav(SoundBuilder.PathOf(SoundId.Burst, 0));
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

        // One channel, 16 bits and the usual rate, or it fails here.
        private static float[] ReadWav(string path)
        {
            var bytes = System.IO.File.ReadAllBytes(path);
            Assert.AreEqual((1, SoundSynth.SampleRate, 16), ((int)BitConverter.ToInt16(bytes, 22), BitConverter.ToInt32(bytes, 24), (int)BitConverter.ToInt16(bytes, 34)), path);
            var samples = new float[BitConverter.ToInt32(bytes, 40) / 2];
            for (var i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, 44 + i * 2) / 32767f;
            return samples;
        }
    }
}
