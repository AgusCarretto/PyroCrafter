using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace PyroCrafter.Save
{
    /// <summary>
    /// The save on disk. It is replaced in one go, so a crash or a power cut while saving leaves the previous one intact.
    /// Nothing here throws: a failed save is reported, and a file that cannot be read means a new game.
    /// </summary>
    public sealed class SaveFile
    {
        public const string FileName = "save.json";

        private readonly string _path;

        public SaveFile(string folder) => _path = Path.Combine(folder, FileName);

        private string TemporaryPath => _path + ".tmp";
        private string UnreadablePath => _path + ".unreadable";

        public bool TryWrite(SaveData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                using (var stream = new FileStream(TemporaryPath, FileMode.Create))
                {
                    var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
                    stream.Write(bytes, 0, bytes.Length);
                    // Makes sure it reached the disk before it takes the place of the good one.
                    stream.Flush(true);
                }

                if (File.Exists(_path)) File.Replace(TemporaryPath, _path, null);
                else File.Move(TemporaryPath, _path);
                return true;
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogWarning($"The game could not be saved: {e.Message}");
                return false;
            }
        }

        public bool TryRead(out SaveData data)
        {
            data = null;
            if (!File.Exists(_path)) return false;

            try
            {
                var json = File.ReadAllText(_path);
                data = JsonUtility.FromJson<SaveData>(json);
                SaveMigration.Apply(data, json);
            }
            catch (ArgumentException)
            {
                // Not valid JSON. Handled below, like a file that parses into nonsense.
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogWarning($"The save could not be read: {e.Message}");
                return false;
            }

            if (data is { IsUsable: true }) return true;
            data = null;
            SetAside();
            return false;
        }

        public void Delete()
        {
            try
            {
                File.Delete(_path);
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogWarning($"The save could not be deleted: {e.Message}");
            }
        }

        // Renamed instead of deleted, so the next save does not destroy a game that might be rescued by hand.
        private void SetAside()
        {
            Debug.LogWarning($"The save is damaged or from a newer version. Starting a new game; the old file is kept as {UnreadablePath}");
            try
            {
                File.Delete(UnreadablePath);
                File.Move(_path, UnreadablePath);
            }
            catch (Exception e) when (IsDiskProblem(e))
            {
                Debug.LogWarning($"The damaged save could not be set aside: {e.Message}");
            }
        }

        private static bool IsDiskProblem(Exception e) => e is IOException or UnauthorizedAccessException;
    }
}
