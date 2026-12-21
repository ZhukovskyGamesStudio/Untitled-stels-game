using System;
using System.Collections;
using Stealth.Configs;
using Stealth.Player;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The scene's first act (P27): the boot screen for a frame or two, then the menu with its few pictures and the tuning
    /// (<see cref="StartRoot"/>, 3 MB), and everything else (<see cref="GameRoot"/>: the level art, the robots, the people,
    /// the styles — 1.5 GB) in the background, a slice a frame, while the studio's splash plays and the menu answers. Loaded
    /// in one call it held the main thread for 24 s on a cold disk, and Windows called the game hung. When all of it is in,
    /// the rest of the screens are made and the network layer is told (<see cref="WhenReady"/>: GameNetwork takes the
    /// session, the player and the networked prefabs). Nothing here may wait for content inside a frame. Runs before every
    /// other script of the scene.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class Boot : MonoBehaviour
    {
        [Tooltip("The boot screen (the scene's own canvas): shown until the menu is made")]
        [SerializeField] internal GameObject Screen;

        /// <summary>How much of a frame goes to taking in loaded objects, milliseconds: behind the menu, and once the player waits for it.</summary>
        const float MenuSlice = 4f, WaitedSlice = 14f;

        /// <summary>The whole game's content root, once all of it is in (null before, or if the content is missing).</summary>
        public static GameRoot Root { get; private set; }

        /// <summary>The root is in and the screens are made (handlers added after that are called at once).</summary>
        public static void WhenReady(Action<GameRoot> handler)
        {
            if (Root != null) handler(Root);
            else s_Ready += handler;
        }

        /// <summary>A <see cref="WhenReady"/> handler no longer wanted (the root has not come yet).</summary>
        public static void Forget(Action<GameRoot> handler) => s_Ready -= handler;

        /// <summary>The player waits for the content now (asked for a game from the menu): bigger slices, the menu may stutter.</summary>
        public static void Hurry()
        {
            if (Root != null || s_Hurry) return;
            s_Hurry = true;
            UploadPace.Set(true);
            if (s_Loading) ContentLoadInterface.SetIntegrationTimeMS(WaitedSlice);
        }

        static Action<GameRoot> s_Ready;
        static bool s_Hurry, s_Loading;

        // the longest frame since the menu came up, and what was being done in it (the log says it: the menu must not stutter)
        string m_Doing;
        float m_Longest;
        string m_LongestIn = "";

        void Awake()
        {
            Root = null;
            s_Ready = null;
            if (Screen != null) Screen.SetActive(true);
            StartCoroutine(Load());
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("Boot.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_Doing == null || Time.unscaledDeltaTime <= m_Longest) return;
            m_Longest = Time.unscaledDeltaTime;
            m_LongestIn = m_Doing;
        }

        IEnumerator Load()
        {
            yield return null; // (the boot screen drawn first)
            yield return null;
            float from = Time.realtimeSinceStartup;
            var start = GameContent.Root<StartRoot>();
            if (start == null) { Debug.LogError($"[Boot] no start root in the game's content ({GameContent.Problem}): the game cannot start"); yield break; }
            Tuning.Apply();
            GameSettings.EnsureLoaded();
            ScreenSmoothing.ApplyTextures(); // (before the textures come: at the player's size, not loaded whole and then again)
            AudioListener.volume = DevFlags.Mute ? 0f : GameSettings.MasterVolume; // (the splash sounds before the audio director is in)
            Make(start.Menu);
            yield return null; // (its first frame under the boot screen: the splash sets itself up in Start)
            if (Screen != null) Screen.SetActive(false);
            Debug.Log($"[Boot] the menu in {Time.realtimeSinceStartup - from:0.00} s, {Time.realtimeSinceStartup:0.0} s after the launch");
            yield return LoadTheRest(start);
        }

        /// <summary>Everything but the menu, behind it: loaded over frames, then what takes whole steps — after the splash, whose motion they would break.</summary>
        IEnumerator LoadTheRest(StartRoot start)
        {
            float from = Time.realtimeSinceStartup, slice = ContentLoadInterface.GetIntegrationTimeMS();
            s_Loading = true;
            ContentLoadInterface.SetIntegrationTimeMS(s_Hurry ? WaitedSlice : MenuSlice);
            m_Doing = "loading";
            var styles = start.Config != null ? start.Config.StylesAsset : null;
            GameContent.Begin(start.Audio); // (first: the menu's music and clicks)
            GameContent.Begin(start.Game);
            GameContent.Begin(styles);
            while (GameContent.Loading(start.Audio)) yield return null;
            Make(GameContent.Now(start.Audio));
            while (GameContent.Loading(start.Game) || GameContent.Loading(styles)) yield return null;
            var root = GameContent.Now(start.Game);
            if (root == null) { Debug.LogError("[Boot] the game's content root did not load: no game can start"); yield break; }
            // (a new play holds nothing yet: in the editor the level art outlives the play before, its loads do not)
            if (root.Session != null && root.Session.TryGetComponent<GameManager>(out var game) && game.Art != null) game.Art.ForgetHeld();
            var config = Tuning.Styles;
            if (config != null)
            {
                config.ForgetHeld(); // (the same for the styles' looks and families)
                // (the look put on at WhenReady keeps its family of models: here over frames, there it would load in one)
                if (config.Default != null && config.Default.Geometry != null)
                    foreach (var _ in config.KeepSteps(config.Default.Geometry.Family)) yield return null;
            }
            float loaded = Time.realtimeSinceStartup - from;
            while (UiFocus.Splash) yield return null;
            m_Doing = "shaders";
            yield return WarmShaders.WarmUp(root.WarmList, root.WarmedShaders, () => s_Hurry);
            m_Doing = "screens";
            foreach (var screen in root.Screens)
            {
                Make(screen);
                yield return null;
            }
            s_Loading = false;
            ContentLoadInterface.SetIntegrationTimeMS(slice);
            UploadPace.Set(false);
            m_Doing = "the look and the network";
            Ready(root);
            yield return null;
            yield return null; // (the frame after it is the one that tells how long it took)
            m_Doing = null;
            enabled = false; // (its Update only times the loading frames: none are left)
            Debug.Log($"[Boot] the whole game loaded behind the menu in {loaded:0.0} s, ready after {Time.realtimeSinceStartup - from:0.0} s; longest frame {m_Longest * 1000f:0} ms ({m_LongestIn})");
        }

        static void Make(GameObject prefab)
        {
            if (prefab != null) Instantiate(prefab).name = prefab.name;
        }

        static void Ready(GameRoot root)
        {
            Root = root;
            var ready = s_Ready;
            s_Ready = null;
            if (ready == null) return;
            // (each on its own: one that throws must not leave the others undone)
            foreach (Action<GameRoot> handler in ready.GetInvocationList())
            {
                try { handler(root); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Scopes.Begin(Scope.App); // entering Play: the process starts again as far as every scoped value goes
            Root = default;
            s_Ready = default;
            s_Hurry = default;
            s_Loading = default;
        }
    }
}
