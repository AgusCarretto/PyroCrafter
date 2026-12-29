using System;
using System.IO;
using System.Text;
using PyroCrafter.Core;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// Writes what <see cref="SoundSynth"/> makes as real .wav files, and the library that says which ones go with each sound.
    /// Only the missing ones are written, so a file replaced by hand stays.
    /// </summary>
    public static class SoundBuilder
    {
        public const string Folder = "Assets/_PyroCrafter/Audio";
        public const string LibraryPath = "Assets/_PyroCrafter/Data/Config/SoundLibrary.asset";

        private static SoundId[] All => (SoundId[])Enum.GetValues(typeof(SoundId));

        [MenuItem("PyroCrafter/Audio/Draw Every Sound Again")]
        private static void DrawAgain()
        {
            foreach (var sound in All)
                for (var i = 0; i < SoundSynth.VariationsOf(sound); i++) Write(sound, i);
            AssetDatabase.Refresh();
            BuildLibrary();
        }

        public static string PathOf(SoundId sound, int variation) =>
            $"{Folder}/{sound}{(SoundSynth.VariationsOf(sound) > 1 ? $"{variation + 1}" : string.Empty)}.wav";

        public static SoundLibrarySO BuildLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrarySO>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrarySO>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            var so = new SerializedObject(library);
            var sounds = so.FindProperty("sounds");
            var known = sounds.arraySize;
            sounds.arraySize = All.Length;
            foreach (var sound in All)
            {
                var entry = sounds.GetArrayElementAtIndex((int)sound);
                entry.FindPropertyRelative("name").stringValue = sound.ToString();
                if ((int)sound >= known)
                {
                    entry.FindPropertyRelative("maxVoices").intValue = MaxVoicesOf(sound);
                    entry.FindPropertyRelative("pitchSpread").floatValue = PitchSpreadOf(sound);
                }

                var clips = entry.FindPropertyRelative("clips");
                clips.arraySize = SoundSynth.VariationsOf(sound);
                for (var i = 0; i < clips.arraySize; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = ClipOf(sound, i);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return library;
        }

        private static int MaxVoicesOf(SoundId sound) => sound is SoundId.Pop or SoundId.StrongPop or SoundId.Burst or SoundId.Crackle ? 4 : 3;

        // Something that plays a melody would sound out of tune; the rest should never be heard twice the same.
        private static float PitchSpreadOf(SoundId sound) =>
            sound is SoundId.Approval or SoundId.LevelUp or SoundId.Purchase or SoundId.CashIn or SoundId.StandBell or SoundId.Refuse ? 0.01f : 0.06f;

        private static AudioClip ClipOf(SoundId sound, int variation)
        {
            var path = PathOf(sound, variation);
            if (!File.Exists(path))
            {
                Write(sound, variation);
                AssetDatabase.ImportAsset(path);
            }

            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var isAmbience = SoundSynth.IsAmbience(sound);
            // Short ones are ready in memory. The long ones are read from disk little by little.
            var wanted = importer.defaultSampleSettings;
            wanted.loadType = isAmbience ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            wanted.compressionFormat = isAmbience ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            wanted.quality = 0.6f;
            wanted.preloadAudioData = !isAmbience;
            if (!importer.forceToMono || !importer.defaultSampleSettings.Equals(wanted))
            {
                importer.forceToMono = true;
                importer.defaultSampleSettings = wanted;
                // Already at the right level: Unity would raise the quiet ones.
                var so = new SerializedObject(importer);
                so.FindProperty("m_Normalize").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void Write(SoundId sound, int variation)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(PathOf(sound, variation), ToWav(SoundSynth.Render(sound, variation)));
        }

        /// <summary>One channel, 16 bits.</summary>
        public static byte[] ToWav(float[] samples)
        {
            const int header = 44;
            var stream = new MemoryStream(header + samples.Length * 2);
            using var writer = new BinaryWriter(stream, Encoding.ASCII);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(header - 8 + samples.Length * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SoundSynth.SampleRate);
            writer.Write(SoundSynth.SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(samples.Length * 2);
            foreach (var sample in samples) writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
            return stream.ToArray();
        }
    }
}
