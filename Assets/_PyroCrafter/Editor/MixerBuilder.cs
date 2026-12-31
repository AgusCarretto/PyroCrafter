using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using PyroCrafter.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace PyroCrafter.Editor
{
    /// <summary>
    /// The mixer: what sounds outside goes through its own group, which is muffled while the player is inside, and everything
    /// goes through a gentle compressor. It is only made if it is missing, so whatever is changed in its window stays.
    /// Unity has no public way of making one, hence the reflection.
    /// </summary>
    internal static class MixerBuilder
    {
        private const string Path = "Assets/_PyroCrafter/Settings/Mixer.mixer";
        private const string Outside = "Outside", Inside = "Inside";
        // Duller and a little quieter, but still there: the house has openings without a door.
        private const float WallCutoff = 2600f, WallVolume = -3f;

        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static AudioMixerGroup Outdoors => Load().FindMatchingGroups("Outdoors").Single();

        public static void Assign(AudioService sounds)
        {
            var mixer = Load();
            var so = new SerializedObject(sounds);
            so.FindProperty("indoors").objectReferenceValue = mixer.FindMatchingGroups("Indoors").Single();
            so.FindProperty("outdoors").objectReferenceValue = Outdoors;
            so.FindProperty("outsideMix").objectReferenceValue = mixer.FindSnapshot(Outside);
            so.FindProperty("insideMix").objectReferenceValue = mixer.FindSnapshot(Inside);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AudioMixer Load()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
            return mixer != null ? mixer : Create();
        }

        private static AudioMixer Create()
        {
            var editor = typeof(UnityEditor.Editor).Assembly;
            var effectType = editor.GetType("UnityEditor.Audio.AudioMixerEffectController", true);
            var mixer = (AudioMixer)editor.GetType("UnityEditor.Audio.AudioMixerController", true)
                .GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { Path });
            var master = Get(mixer, "masterGroup");

            object AddGroup(string name)
            {
                var group = Call(mixer, "CreateNewGroup", name, false);
                Call(mixer, "AddChildToParent", group, master);
                return group;
            }

            object AddEffect(object group, string name)
            {
                var effect = Activator.CreateInstance(effectType, name);
                AssetDatabase.AddObjectToAsset((Object)effect, mixer);
                Call(effect, "PreallocateGUIDs");
                // After the volume of the group.
                Call(group, "InsertEffect", effect, 1);
                return effect;
            }

            AddGroup("Indoors");
            var outdoors = AddGroup("Outdoors");
            var wall = AddEffect(outdoors, "Lowpass Simple");
            var press = AddEffect(master, "Compressor");

            ((Object)Get(mixer, "TargetSnapshot")).name = Outside;
            Call(mixer, "CloneNewSnapshotFromTarget", false);
            var snapshots = ((IEnumerable)Get(mixer, "snapshots")).Cast<Object>().ToArray();
            snapshots[1].name = Inside;
            foreach (var snapshot in snapshots)
            {
                var isInside = snapshot.name == Inside;
                Call(wall, "SetValueForParameter", mixer, snapshot, "Cutoff freq", isInside ? WallCutoff : 22000f);
                Call(outdoors, "SetValueForVolume", mixer, snapshot, isInside ? WallVolume : 0f);
                // Only the loudest: it gives weight to several explosions at once. The limiter by the ears has the last word.
                Call(press, "SetValueForParameter", mixer, snapshot, "Threshold", -4f);
                Call(press, "SetValueForParameter", mixer, snapshot, "Attack", 12f);
                Call(press, "SetValueForParameter", mixer, snapshot, "Release", 180f);
                Call(press, "SetValueForParameter", mixer, snapshot, "Make up gain", 0f);
            }

            Set(mixer, "TargetSnapshot", snapshots[0]);
            Set(mixer, "startSnapshot", snapshots[0]);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Path);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
        }

        private static object Get(object target, string property) => target.GetType().GetProperty(property, Any).GetValue(target);

        private static void Set(object target, string property, object value) => target.GetType().GetProperty(property, Any).SetValue(target, value);

        private static object Call(object target, string method, params object[] arguments) => target.GetType()
            .GetMethods(Any).First(candidate => candidate.Name == method && !candidate.IsStatic && candidate.GetParameters().Length == arguments.Length)
            .Invoke(target, arguments);
    }
}
