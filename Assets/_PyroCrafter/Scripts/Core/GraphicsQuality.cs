using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace PyroCrafter.Core
{
    public enum GraphicsLevel { High, Light }

    /// <summary>How the game is drawn. Like the volumes, it belongs to this computer and not to a game, so it is apart from the save.</summary>
    [NoAutoStaticsCleanup] // ResetPrefix does it.
    public static class GraphicsQuality
    {
        private const string DefaultPrefix = "Graphics.";

        /// <summary>Only tests change it, to leave the player's own settings alone.</summary>
        public static string Prefix { get; set; } = DefaultPrefix;

        public static string Key => Prefix + "Quality";

        /// <summary>What the player chose, or the best one until they choose.</summary>
        public static GraphicsLevel Chosen => PlayerPrefs.GetString(Key) == NameOf(GraphicsLevel.Light) ? GraphicsLevel.Light : GraphicsLevel.High;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPrefix() => Prefix = DefaultPrefix;

        /// <summary>Its name in the project's quality settings. It is also what is saved: the order there changes from the Editor to a build.</summary>
        public static string NameOf(GraphicsLevel level) => level == GraphicsLevel.Light ? "Integrated" : "PC";

        public static void Choose(GraphicsLevel level)
        {
            PlayerPrefs.SetString(Key, NameOf(level));
            Apply();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            var index = Array.IndexOf(QualitySettings.names, NameOf(Chosen));
            // Changing it rebuilds the whole renderer, so not without a reason.
            if (index >= 0 && index != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(index, true);
        }
    }
}
