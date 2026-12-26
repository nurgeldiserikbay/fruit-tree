using System;
using System.IO;
using UnityEngine;

namespace FruitTree.Garden
{
    /// <summary>
    /// The garden lives in its own small JSON file next to the orchard save, and
    /// (on the device) a second copy in PlayerPrefs, so one store failing never
    /// loses a planted tree. Every save is numbered; loading takes the newest
    /// readable copy, whichever store it is in.
    /// </summary>
    public sealed class GardenSaveRepository
    {
        private readonly string path;
        private readonly string temporary;
        private readonly string backup;
        private readonly string mirrorKey;

        /// <param name="mirrorKey">PlayerPrefs key for the second copy; null for none.</param>
        public GardenSaveRepository(string directory, string mirrorKey = null)
        {
            path = Path.Combine(directory, "fruit-tree-garden.json");
            temporary = path + ".tmp";
            backup = path + ".bak";
            this.mirrorKey = mirrorKey;
        }

        public bool Exists => File.Exists(path) || File.Exists(backup) || File.Exists(temporary) ||
            (mirrorKey != null && PlayerPrefs.HasKey(mirrorKey));

        public GardenSaveData Load()
        {
            GardenSaveData newest = null;
            // A later save always has a higher number; on a tie the main file wins.
            foreach (GardenSaveData candidate in new[] { TryRead(path), TryRead(temporary), TryRead(backup), ReadMirror() })
                if (candidate != null && (newest == null || candidate.saveCount > newest.saveCount))
                    newest = candidate;
            return newest;
        }

        /// <summary>True when the garden reached at least one store.</summary>
        public bool Save(GardenSaveData save)
        {
            if (save == null || save.plots == null || save.seeds == null) return false;
            save.saveCount++;
            string json = JsonUtility.ToJson(save, true);
            bool mirrored = WriteMirror(json);
            bool filed = WriteFile(json);
            return filed || mirrored;
        }

        /// <summary>
        /// Keeps copies of garden files that exist but cannot be read, before a
        /// fresh garden is written over them, so nothing is destroyed for good.
        /// </summary>
        public void KeepUnreadable()
        {
            foreach (string file in new[] { path, temporary, backup })
            {
                try
                {
                    if (File.Exists(file)) File.Copy(file, file + ".unreadable", true);
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Fruit Tree: could not keep an unreadable garden file: " + error.Message);
                }
            }
        }

        private bool WriteFile(string json)
        {
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(temporary, json);
                if (File.Exists(path) && TryRead(path) == null)
                {
                    // A broken old file must not become the backup: keep it aside instead.
                    string aside = path + ".unreadable";
                    if (File.Exists(aside)) File.Delete(aside);
                    File.Move(path, aside);
                }
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temporary, path, backup);
                        return true;
                    }
                    catch (Exception)
                    {
                        // Some device file systems refuse it; do the same by hand below.
                    }
                    if (File.Exists(path))
                    {
                        File.Copy(path, backup, true);
                        File.Delete(path);
                    }
                }
                File.Move(temporary, path);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Fruit Tree: garden file was not saved: " + error.Message);
                return false;
            }
        }

        private bool WriteMirror(string json)
        {
            if (mirrorKey == null) return false;
            try
            {
                PlayerPrefs.SetString(mirrorKey, json);
                PlayerPrefs.Save();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Fruit Tree: garden copy was not saved: " + error.Message);
                return false;
            }
        }

        private GardenSaveData ReadMirror()
        {
            if (mirrorKey == null) return null;
            try
            {
                return Parse(PlayerPrefs.GetString(mirrorKey, ""));
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GardenSaveData TryRead(string file)
        {
            try
            {
                return File.Exists(file) ? Parse(File.ReadAllText(file)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GardenSaveData Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var save = JsonUtility.FromJson<GardenSaveData>(json);
            // Version 1 saves (the first garden) are read too; their fields are the same.
            return save != null && save.plots != null && save.schemaVersion >= 1 &&
                save.schemaVersion <= GardenSaveData.CurrentVersion ? save : null;
        }
    }
}
