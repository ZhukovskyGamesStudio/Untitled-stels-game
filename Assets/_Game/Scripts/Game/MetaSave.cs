using System;
using System.IO;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The camp's progress on the host's disk: a small JSON file with a version (<see cref="MetaProgress"/>'s counters and seen
    /// levels by name, so new fields read old files as zero). Written whole through a temporary file, so a crash mid-write
    /// leaves the old file; a broken file is kept aside as <c>.bad</c> and the camp starts from nothing.
    /// </summary>
    public static class MetaSave
    {
        /// <summary>The file's format; a newer one than this build knows is read for what it has.</summary>
        public const int FormatVersion = 1;

        /// <summary>The file's name in the host's profile folder.</summary>
        public const string FileName = "camp.json";

        /// <summary>Where the host keeps the camp (Application.persistentDataPath).</summary>
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The file's fields (by name: JsonUtility).</summary>
        [Serializable]
        sealed class Data
        {
            public int Version;
            [SerializeField] internal int Houses, Burned, Rescued, Parts, Vaults;
            [SerializeField] internal int SeenHr, SeenStorehouse, SeenBarracks, SeenReactor, SeenRadio;
        }

        /// <summary>The progress as the file's text.</summary>
        public static string ToJson(MetaProgress progress)
        {
            var d = new Data
            {
                Version = FormatVersion,
                Houses = progress.Count(CampBuilding.Hr),
                Burned = progress.Count(CampBuilding.Storehouse),
                Rescued = progress.Count(CampBuilding.Barracks),
                Parts = progress.Count(CampBuilding.Reactor),
                Vaults = progress.Count(CampBuilding.Radio),
                SeenHr = progress.Seen(CampBuilding.Hr),
                SeenStorehouse = progress.Seen(CampBuilding.Storehouse),
                SeenBarracks = progress.Seen(CampBuilding.Barracks),
                SeenReactor = progress.Seen(CampBuilding.Reactor),
                SeenRadio = progress.Seen(CampBuilding.Radio),
            };
            return JsonUtility.ToJson(d, true);
        }

        /// <summary>The progress from the file's text into <paramref name="progress"/>; false (and nothing changed) if it is not one.</summary>
        public static bool FromJson(string json, MetaProgress progress)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            Data d;
            try { d = JsonUtility.FromJson<Data>(json); }
            catch (Exception) { return false; }
            if (d == null || d.Version <= 0) return false;
            progress.Clear();
            progress.Set(CampBuilding.Hr, d.Houses);
            progress.Set(CampBuilding.Storehouse, d.Burned);
            progress.Set(CampBuilding.Barracks, d.Rescued);
            progress.Set(CampBuilding.Reactor, d.Parts);
            progress.Set(CampBuilding.Radio, d.Vaults);
            progress.MarkSeen(CampBuilding.Hr, d.SeenHr);
            progress.MarkSeen(CampBuilding.Storehouse, d.SeenStorehouse);
            progress.MarkSeen(CampBuilding.Barracks, d.SeenBarracks);
            progress.MarkSeen(CampBuilding.Reactor, d.SeenReactor);
            progress.MarkSeen(CampBuilding.Radio, d.SeenRadio);
            return true;
        }

        /// <summary>
        /// Reads the camp from <paramref name="path"/>. No file: a fresh camp. A broken file: a fresh camp, the file moved
        /// aside to <c>&lt;path&gt;.bad</c> (not lost) and a warning in the log.
        /// </summary>
        public static MetaProgress Load(string path)
        {
            var progress = new MetaProgress();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return progress;
            string json;
            try { json = File.ReadAllText(path); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Camp] cannot read {path}: {e.Message} — the camp starts from nothing");
                return progress;
            }
            if (FromJson(json, progress)) return progress;
            Debug.LogWarning($"[Camp] {path} is broken — kept as {path}.bad, the camp starts from nothing");
            try { File.Copy(path, path + ".bad", true); }
            catch (Exception) { /* (keeping it aside is a courtesy) */ }
            return new MetaProgress();
        }

        /// <summary>Writes the camp to <paramref name="path"/> whole: into a temporary file, then over the old one. False if it failed.</summary>
        public static bool Save(string path, MetaProgress progress)
        {
            if (string.IsNullOrEmpty(path) || progress == null) return false;
            string temp = path + ".tmp";
            try
            {
                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(temp, ToJson(progress));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Camp] cannot save {path}: {e.Message}");
                return false;
            }
        }
    }
}
