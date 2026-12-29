using System.IO;
using PyroCrafter.Core;
using PyroCrafter.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PyroCrafter.Tests
{
    /// <summary>Opens the real scene with a save folder of its own, so tests never read or overwrite the player's game.</summary>
    internal static class TestScene
    {
        public static AsyncOperation LoadNewGame()
        {
            SaveService.Folder = Path.Combine(Application.temporaryCachePath, "PlayModeTests");
            if (Directory.Exists(SaveService.Folder)) Directory.Delete(SaveService.Folder, true);
            VolumeSettings.Prefix = "PlayModeTests.Volume.";
            for (var channel = VolumeChannel.Master; channel <= VolumeChannel.Ambience; channel++) PlayerPrefs.DeleteKey(VolumeSettings.KeyOf(channel));
            return Reload();
        }

        /// <summary>Like closing the game and opening it again.</summary>
        public static AsyncOperation Reload() => SceneManager.LoadSceneAsync("Neighborhood");
    }
}
