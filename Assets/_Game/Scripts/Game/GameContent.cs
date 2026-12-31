using Unity.Loading;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The game's built content (P27, per-house loading): what is loaded on demand instead of with the scene. Unity 6.6
    /// content directories — catalogues (root assets in <c>Data/Content</c>) hold <see cref="Loadable{T}"/> references, not
    /// the assets; the editor builds them (<c>Stealth.EditorTools.ContentBuild</c>) and the player build carries them in its
    /// streaming assets, registered here at the first ask. In the editor the catalogues come straight from the project and
    /// their <see cref="Loadable{T}"/>s load from it, built or not (Unity resolves them through the asset database).
    /// A catalogue must never be referenced directly by the scene or a prefab in the player build: there its loadables
    /// would be emptied (and the asset copied into the player as well).
    /// </summary>
    public static class GameContent
    {
        /// <summary>The folder of the built content inside the player's streaming assets.</summary>
        public const string Folder = "Content";

        /// <summary>Where the catalogues (the content's root assets) live in the project.</summary>
        public const string CatalogueFolder = "Assets/_Game/Data/Content";

        static ContentDirectoryHandle s_Directory; // survives Play: a player registers its content once per launch (the editor reads the project)
        static bool s_Tried; // survives Play: as s_Directory

        /// <summary>Why there is no built content (empty when there is): written once, at the first ask.</summary>
        public static string Problem { get; private set; } = ""; // survives Play: as s_Directory

        /// <summary>The catalogue of this type (the first, if several): null if the game has none.</summary>
        public static T Root<T>() where T : ScriptableObject
        {
#if UNITY_EDITOR
            // (the editor, playing or not: the project's own catalogue — its loadables load from the project)
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { CatalogueFolder }))
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
#else
            if (!Register()) return null;
            var found = ContentLoadManager.GetRootAssets<T>();
            foreach (var r in found) return r;
            return null;
#endif
        }

        /// <summary>Registers the built content once (a player only). False if it is missing: the reason is in <see cref="Problem"/>.</summary>
        static bool Register()
        {
            if (s_Tried) return s_Directory.IsValid;
            s_Tried = true;
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, Folder);
            if (!System.IO.Directory.Exists(path)) { Problem = $"no built content at {path}"; Debug.LogError("[Content] " + Problem); return false; }
            s_Directory = ContentLoadManager.RegisterContentDirectory(path);
            if (!s_Directory.IsValid) { Problem = $"the content at {path} did not register"; Debug.LogError("[Content] " + Problem); return false; }
            Debug.Log($"[Content] registered {s_Directory.BuildName} from {path}");
            return true;
        }

        /// <summary>Starts loading it over the next frames, unless it is in or on its way (ask <see cref="Loading"/>, then take it by <see cref="Now"/>).</summary>
        internal static void Begin<T>(Loadable<T> l) where T : Object
        {
            if (!Set(l) || l.Status is LoadableStatus.Loading || l.Status is LoadableStatus.Loaded && l.Target != null) return;
            _ = l.LoadAsync();
        }

        /// <summary>It is on its way.</summary>
        internal static bool Loading<T>(Loadable<T> l) where T : Object => Set(l) && l.Status == LoadableStatus.Loading;

        /// <summary>Its target; if it is not in, loaded within this frame, however long that takes (null: not set, or it failed).</summary>
        internal static T Now<T>(Loadable<T> l) where T : Object =>
            !Set(l) ? null : l.Status == LoadableStatus.Loaded && l.Target != null ? l.Target : l.Load();

        static readonly ContentDirectoryLoadInfo s_Info = new();

        /// <summary>
        /// How much of what was asked for is in, 0..1, by the content's files (a load asks for all it needs at once); −1 where
        /// it cannot be told: the editor, which loads from the project.
        /// </summary>
        internal static float LoadedShare(out int files)
        {
            files = 0;
            if (Application.isEditor || !s_Tried || !s_Directory.IsValid) return -1f;
            ContentDirectoryDiagnostics.GetContentDirectoryLoadInfo(s_Directory, s_Info);
            int done = 0;
            foreach (var file in s_Info.LoadState.Files)
            {
                files++;
                if (file.Status is not LoadableStatus.Loading) done++;
            }
            return files == 0 ? -1f : done / (float)files;
        }

        static bool Set<T>(Loadable<T> l) where T : Object => l != null && l.LoadableObjectId.IsValid;
    }
}
