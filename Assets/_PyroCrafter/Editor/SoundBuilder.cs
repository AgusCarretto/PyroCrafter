using System;
using System.IO;
using System.Text;
using PyroCrafter.Core;
using UnityEditor;
using UnityEngine;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The library that says which files go with each sound. Fireworks and the lighter are recordings, cut by
    /// Audio/raw/edit-recordings.mjs: nothing here ever writes them. The rest is what <see cref="SoundSynth"/> makes, and only the
    /// missing ones are written, so a file replaced by hand stays.
    /// </summary>
    public static class SoundBuilder
    {
        public const string Folder = "Assets/_PyroCrafter/Audio";
        public const string LibraryPath = "Assets/_PyroCrafter/Data/Config/SoundLibrary.asset";

        // Raise it to put back the levels below in a library that already exists, over whatever was set by ear.
        private const int LevelsVersion = 2;

        // The clips of each recorded sound: name and how many versions.
        private static (string Name, int Versions) RecordingOf(SoundId sound) => sound switch
        {
            SoundId.Lighter => ("lighter", 8),
            SoundId.FuseHiss => ("mecha_loop", 1),
            SoundId.TipCharge => ("mecha_punta_loop", 1),
            SoundId.DryClick => ("mecha_apagada", 1),
            SoundId.Pop => ("fosforito", 3),
            SoundId.StrongPop => ("fosforito_fuerte", 3),
            SoundId.HarshBurst => ("fosforito_roto", 2),
            SoundId.Burst => ("bomba", 3),
            SoundId.Crackle => ("bomba_crackle", 2),
            SoundId.RainBurst => ("canita_estallido", 3),
            SoundId.Launch => ("canita_launch", 1),
            SoundId.Whistle => ("canita_whistle", 1),
            SoundId.HeavyLaunch => ("canita_launch_grande", 1),
            SoundId.SkyBurst => ("canita_plac", 2),
            SoundId.Fountain => ("volcan_chorro", 1),
            _ => default
        };

        public static bool IsRecorded(SoundId sound) => RecordingOf(sound).Versions > 0;

        public static int VersionsOf(SoundId sound) => IsRecorded(sound) ? RecordingOf(sound).Versions : SoundSynth.VariationsOf(sound);

        public static bool IsLoop(SoundId sound) => SoundSynth.IsAmbience(sound) || sound is SoundId.FuseHiss or SoundId.TipCharge;

        private static SoundId[] All => (SoundId[])Enum.GetValues(typeof(SoundId));

        // The recordings stay as they are.
        [MenuItem("PyroCrafter/Audio/Draw Every Sound Again")]
        private static void DrawAgain()
        {
            foreach (var sound in All)
                for (var i = 0; !IsRecorded(sound) && i < SoundSynth.VariationsOf(sound); i++) Write(sound, i);
            AssetDatabase.Refresh();
            BuildLibrary();
        }

        public static string PathOf(SoundId sound, int variation)
        {
            var (name, versions) = RecordingOf(sound);
            if (versions > 0) return $"{Folder}/{name}{(versions > 1 ? $"_{variation + 1:00}" : string.Empty)}.wav";
            return $"{Folder}/{sound}{(SoundSynth.VariationsOf(sound) > 1 ? $"{variation + 1}" : string.Empty)}.wav";
        }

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
            var version = so.FindProperty("version");
            var known = version.intValue < LevelsVersion ? 0 : sounds.arraySize;
            version.intValue = LevelsVersion;
            sounds.arraySize = All.Length;
            foreach (var sound in All)
            {
                var entry = sounds.GetArrayElementAtIndex((int)sound);
                entry.FindPropertyRelative("name").stringValue = sound.ToString();
                if ((int)sound >= known)
                {
                    entry.FindPropertyRelative("volume").floatValue = VolumeOf(sound);
                    entry.FindPropertyRelative("maxVoices").intValue = MaxVoicesOf(sound);
                    entry.FindPropertyRelative("pitchSpread").floatValue = PitchSpreadOf(sound);
                    entry.FindPropertyRelative("volumeSpread").floatValue = VolumeSpreadOf(sound);
                    entry.FindPropertyRelative("reach").floatValue = ReachOf(sound);
                }

                var clips = entry.FindPropertyRelative("clips");
                clips.arraySize = VersionsOf(sound);
                for (var i = 0; i < clips.arraySize; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = ClipOf(sound, i);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return library;
        }

        // Every clip is as loud as it can be, so this is what makes a fuse quieter than a bomb.
        private static float VolumeOf(SoundId sound) => sound switch
        {
            // The small ones make room for the bomb, and the bomb for the great rocket.
            SoundId.Pop => 0.45f,
            SoundId.StrongPop => 0.55f,
            SoundId.HarshBurst => 0.6f,
            SoundId.SkyBurst => 0.8f,
            SoundId.Burst => 0.9f,
            SoundId.FuseHiss or SoundId.TipCharge => 0.55f,
            SoundId.Lighter => 0.65f,
            _ => 1f
        };

        private static float VolumeSpreadOf(SoundId sound) =>
            sound is SoundId.Pop or SoundId.StrongPop or SoundId.HarshBurst or SoundId.Burst or SoundId.Crackle or SoundId.SkyBurst
                or SoundId.Launch or SoundId.Lighter ? 0.12f : 0f;

        // What is meant to be heard across the yard, or from way up.
        private static float ReachOf(SoundId sound) => sound switch
        {
            SoundId.Pop or SoundId.Crackle or SoundId.Launch => 5f,
            SoundId.StrongPop or SoundId.HarshBurst or SoundId.Fountain => 6f,
            SoundId.Burst => 8f,
            SoundId.Whistle => 18f,
            SoundId.HeavyLaunch => 9f,
            SoundId.SkyBurst => 20f,
            // It opens 27 metres up, and there is nothing louder.
            SoundId.RainBurst => 34f,
            _ => 0f
        };

        private static int MaxVoicesOf(SoundId sound) => sound is SoundId.Pop or SoundId.StrongPop or SoundId.Burst or SoundId.Crackle ? 6 : 3;

        // Something that plays a melody would sound out of tune; the rest should never be heard twice the same.
        private static float PitchSpreadOf(SoundId sound) =>
            sound switch
        {
            SoundId.Approval or SoundId.LevelUp or SoundId.Purchase or SoundId.CashIn or SoundId.StandBell or SoundId.Refuse => 0.01f,
            // These have to last as long as what is seen.
            SoundId.Fountain => 0.05f,
            // It ends right before the burst.
            SoundId.Whistle => 0.03f,
            _ => 0.06f
        };

        private static AudioClip ClipOf(SoundId sound, int variation)
        {
            var path = PathOf(sound, variation);
            if (!File.Exists(path))
            {
                if (IsRecorded(sound))
                {
                    Debug.LogError($"The recording {path} is missing. Audio/raw/edit-recordings.mjs makes it again.");
                    return null;
                }

                Write(sound, variation);
                AssetDatabase.ImportAsset(path);
            }

            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var isAmbience = SoundSynth.IsAmbience(sound);
            // Short ones are ready in memory, and the recorded ones untouched. What burns stays compressed there, and the long ones
            // are read from disk little by little.
            var wanted = importer.defaultSampleSettings;
            wanted.loadType = LoadTypeOf(sound);
            wanted.compressionFormat = wanted.loadType != AudioClipLoadType.DecompressOnLoad ? AudioCompressionFormat.Vorbis
                : IsRecorded(sound) ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM;
            wanted.quality = IsRecorded(sound) ? 0.85f : 0.6f;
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

        public static AudioClipLoadType LoadTypeOf(SoundId sound) => SoundSynth.IsAmbience(sound) ? AudioClipLoadType.Streaming
            : sound is SoundId.FuseHiss or SoundId.TipCharge or SoundId.Fountain ? AudioClipLoadType.CompressedInMemory
            : AudioClipLoadType.DecompressOnLoad;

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
