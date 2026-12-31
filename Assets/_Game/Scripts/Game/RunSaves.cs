using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>The host's saved runs on the disk: a folder of JSON files, one per run (<see cref="RunSave"/>), written over at every house.</summary>
    public static class RunSaves
    {
        const string Prefix = "run_";

        static string DefaultFolder => SaveFile.PathOf("runs");

        static string PathOf(string id, string folder) => Path.Combine(folder ?? DefaultFolder, Prefix + id + ".json");

        /// <summary>The runs that can be continued, the last played first (<paramref name="folder"/>: the tests' own).</summary>
        public static List<RunSave> All(string folder = null)
        {
            var runs = new List<RunSave>();
            foreach (var path in SaveFile.List(folder ?? DefaultFolder, Prefix + "*.json"))
            {
                var save = FromJson(SaveFile.Read(path));
                if (save != null) runs.Add(save);
                else Debug.LogWarning($"[Save] {path} is not a saved run: left out"); // (left where it is)
            }
            runs.Sort((a, b) => b.SavedAt.CompareTo(a.SavedAt));
            return runs;
        }

        /// <summary>Writes the run over its last save. False if it failed.</summary>
        internal static bool Write(RunSave save, string folder = null) => SaveFile.Write(PathOf(save.Id, folder), JsonUtility.ToJson(save, true));

        public static void Delete(string id, string folder = null)
        {
            if (!string.IsNullOrEmpty(id)) SaveFile.Delete(PathOf(id, folder));
        }

        /// <summary>The run of a file's text, or null: broken, or not one.</summary>
        internal static RunSave FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonUtility.FromJson<RunSave>(json) is { Valid: true } save ? save : null; }
            catch (Exception) { return null; }
        }
    }
}
