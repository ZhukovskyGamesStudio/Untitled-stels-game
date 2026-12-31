using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The host's profile folder, the only code that writes the disk: small text files written whole through a temporary one,
    /// so a crash mid-write leaves the old file. What fails is a warning in the log, never an exception: the game goes on.
    /// The camp (<see cref="MetaSave"/>) and the saved runs (<see cref="RunSaves"/>) are kept through it.
    /// </summary>
    static class SaveFile
    {
        /// <summary>A file or folder of the profile (Application.persistentDataPath).</summary>
        internal static string PathOf(string name) => Path.Combine(Application.persistentDataPath, name);

        /// <summary>The file's text; null — no such file, or it cannot be read.</summary>
        internal static string Read(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try { return File.ReadAllText(path); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] cannot read {path}: {e.Message}");
                return null;
            }
        }

        /// <summary>Writes the file whole: into a temporary one, then over the old. False if it failed.</summary>
        internal static bool Write(string path, string text)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string temp = path + ".tmp";
            try
            {
                var folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(temp, text);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] cannot write {path}: {e.Message}");
                return false;
            }
        }

        /// <summary>Keeps a copy of a broken file aside as <c>.bad</c>, before it is written over.</summary>
        internal static void KeepBroken(string path)
        {
            try { File.Copy(path, path + ".bad", true); }
            catch (Exception) { /* (keeping it aside is a courtesy) */ }
        }

        internal static void Delete(string path)
        {
            try { File.Delete(path); }
            catch (Exception e) { Debug.LogWarning($"[Save] cannot delete {path}: {e.Message}"); }
        }

        /// <summary>The files of a folder by a pattern; none if there is no folder.</summary>
        internal static IReadOnlyList<string> List(string folder, string pattern)
        {
            try { return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern) : Array.Empty<string>(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] cannot list {folder}: {e.Message}");
                return Array.Empty<string>();
            }
        }
    }
}
