using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace PyroCrafter.Core
{
    public enum VolumeChannel { Master, Effects, Ambience }

    /// <summary>How loud the player wants things. It belongs to this computer and not to a game, so it is apart from the save.</summary>
    [NoAutoStaticsCleanup] // ResetPrefix does it.
    public static class VolumeSettings
    {
        private const string DefaultPrefix = "Volume.";

        /// <summary>Only tests change it, to leave the player's own settings alone.</summary>
        public static string Prefix { get; set; } = DefaultPrefix;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPrefix() => Prefix = DefaultPrefix;

        /// <summary>Where its slider is, from 0 to 1.</summary>
        public static float LevelOf(VolumeChannel channel) => Mathf.Clamp01(PlayerPrefs.GetFloat(KeyOf(channel), DefaultOf(channel)));

        /// <summary>What to multiply by. Ears are not linear: without the square, half of the slider would do almost nothing.</summary>
        public static float GainOf(VolumeChannel channel)
        {
            var level = LevelOf(channel);
            return level * level;
        }

        public static void Set(VolumeChannel channel, float level)
        {
            PlayerPrefs.SetFloat(KeyOf(channel), Mathf.Clamp01(level));
            EventBus.Publish(new VolumeChanged(channel));
        }

        public static string KeyOf(VolumeChannel channel) => Prefix + channel;

        private static float DefaultOf(VolumeChannel channel) => channel == VolumeChannel.Ambience ? 0.7f : 0.9f;
    }
}
