using System;
using System.Collections;
using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Player;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The scene's first act (P27): the boot screen for a frame or two, then the menu with its few pictures and the tuning
    /// (<see cref="StartRoot"/>, 3 MB), and everything else (<see cref="GameRoot"/>: the level art, the robots, the people,
    /// the styles — 1.5 GB) over frames: small slices while the studio's splash plays, then big ones behind the loading
    /// screen with its bar (<see cref="Loading"/>, <see cref="Progress"/>: GameMenu shows it), and only then the menu's
    /// buttons (user, 2026-12-31: nobody reaches the menu before its music is in). Loaded in one call it held the main thread for 24 s on a cold disk, and Windows called the game hung. When all of it is in,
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

        /// <summary>The settings' numbers and the player's own are in: the picture can be set up by them (<see cref="ScreenSmoothing"/>).</summary>
        public static bool Tuned { get; private set; }

        /// <summary>The game is still coming in: the menu shows the loading screen instead of its pages.</summary>
        public static bool Loading { get; private set; }

        /// <summary>The game's content did not load: no game can start (the log says why).</summary>
        public static bool Failed { get; private set; }

        /// <summary>How far the loading is, 0..1.</summary>
        public static float Progress => LoadingSteps.Reached(s_Step, s_Done);

        static BootStep s_Step;
        static float s_Done;

        static void Reach(BootStep step, float done) => (s_Step, s_Done) = (step, done);

        /// <summary>The root is in and the screens are made (handlers added after that are called at once).</summary>
        public static void WhenReady(Action<GameRoot> handler)
        {
            if (Root != null) handler(Root);
            else s_Ready += handler;
        }

        /// <summary>A <see cref="WhenReady"/> handler no longer wanted (the root has not come yet).</summary>
        public static void Forget(Action<GameRoot> handler) => s_Ready -= handler;

        /// <summary>The player waits for the content now (the splash is over, or a game was asked for at the launch): bigger slices.</summary>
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
            Tuned = false;
            s_Ready = null;
            Loading = true;
            if (Screen != null) Screen.SetActive(true);
            StartCoroutine(Load());
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("Boot.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (s_Loading && !UiFocus.Splash) Hurry(); // (nothing moves but the bar)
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
            ScreenSmoothing.PrepareTextures(); // (before the textures come: at the player's size, not loaded whole and then again)
            AudioListener.volume = DevFlags.Mute ? 0f : GameSettings.MasterVolume; // (the splash sounds before the audio director is in)
            // (the player's smoothing now, under this still screen: an upscaler makes the whole pipeline anew and loads its
            // library from the disk — put on with the last of the content it held the loading screen for 2.2 s, 2027-01-01; the scene's own profile
            // has the style's film curve, so the final pass is made ready here as well; the card's work on the models' maps,
            // just asked for, ends here too)
            Tuned = true;
            float shown = Time.realtimeSinceStartup;
            for (int i = 0; i < PictureFrames; i++) yield return null;
            Debug.Log($"[Boot] the picture set up in {Time.realtimeSinceStartup - shown:0.00} s");
            Make(start.Menu);
            yield return null; // (its first frame under the boot screen: the splash sets itself up in Start)
            if (Screen != null) Screen.SetActive(false);
            Debug.Log($"[Boot] the loading screen in {Time.realtimeSinceStartup - from:0.00} s, {Time.realtimeSinceStartup:0.0} s after the launch");
            yield return Guarded(LoadTheRest(start));
        }

        /// <summary>The loading with the coroutines it waits for; one that throws ends it as failed: the loading screen says so and lets the player out.</summary>
        static IEnumerator Guarded(IEnumerator work)
        {
            var nested = new Stack<IEnumerator>();
            nested.Push(work);
            while (nested.Count > 0)
            {
                bool more;
                try { more = nested.Peek().MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Failed = true;
                    yield break;
                }
                if (!more) nested.Pop();
                else if (nested.Peek().Current is IEnumerator inner) nested.Push(inner);
                else yield return nested.Peek().Current;
            }
        }

        /// <summary>Everything but the menu, behind the splash and the loading screen: loaded over frames, then what takes whole steps — after the splash, whose motion they would break.</summary>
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
            _ = GameContent.LoadedShare(out int asked);
            while (GameContent.Loading(start.Audio)) { ReachContent(from); yield return null; }
            Make(GameContent.Now(start.Audio));
            var music = Audio.Sfx.Bank != null ? Audio.Sfx.Bank.MenuMusic : null; // (its data is not loaded with the bank: asked for now, waited for below)
            if (music != null) music.LoadAudioData();
            while (GameContent.Loading(start.Game) || GameContent.Loading(styles)) { ReachContent(from); yield return null; }
            var root = GameContent.Now(start.Game);
            if (root == null) { Failed = true; Debug.LogError("[Boot] the game's content root did not load: no game can start"); yield break; }
            // (a new play holds nothing yet: in the editor the level art outlives the play before, its loads do not)
            if (root.Session != null && root.Session.TryGetComponent<GameManager>(out var game) && game.Art != null) game.Art.ForgetHeld();
            var config = Tuning.Styles;
            if (config != null)
            {
                config.ForgetHeld(); // (the same for the styles' looks and families)
                // (the look put on at WhenReady keeps its family of models: here over frames, there it would load in one)
                if (config.Default != null && config.Default.Geometry != null)
                    foreach (var _ in config.KeepSteps(config.Default.Geometry.Family)) { ReachContent(from); yield return null; }
            }
            float loaded = Time.realtimeSinceStartup - from;
            _ = GameContent.LoadedShare(out int files);
            while (UiFocus.Splash) yield return null;
            m_Doing = "shaders";
            Reach(BootStep.Shaders, 0f);
            yield return WarmShaders.WarmUp(root.WarmList, root.WarmedShaders, () => s_Hurry, share => Reach(BootStep.Shaders, share));
            m_Doing = "screens";
            for (int i = 0; i < root.Screens.Length; i++)
            {
                Reach(BootStep.Screens, i / (float)root.Screens.Length);
                yield return null;
                Make(root.Screens[i]);
            }
            Reach(BootStep.Screens, 1f);
            for (float until = Time.realtimeSinceStartup + MusicWait; music != null && music.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < until;) yield return null;
            yield return null; // (the full bar seen)
            s_Loading = false;
            ContentLoadInterface.SetIntegrationTimeMS(slice);
            UploadPace.Set(false);
            m_Doing = "the look and the network";
            Ready(root);
            Loading = false;
            yield return null;
            yield return null; // (the frame after it is the one that tells how long it took)
            m_Doing = null;
            enabled = false; // (its Update only times the loading frames: none are left)
            Debug.Log($"[Boot] the whole game loaded in {loaded:0.0} s ({files} files, {asked} known at the start), ready after {Time.realtimeSinceStartup - from:0.0} s; longest frame {m_Longest * 1000f:0} ms ({m_LongestIn})");
        }

        /// <summary>Frames the picture's setup takes: the switch, the new pipeline's first picture, and two for the card to be done with it.</summary>
        const int PictureFrames = 4;

        /// <summary>Seconds the menu waits at most for its music.</summary>
        const float MusicWait = 5f;

        /// <summary>Seconds the content takes on a warm disk (2026-12).</summary>
        const float UsualLoad = 4f;

        /// <summary>The content's part of the bar: by its files, but no faster than it ever comes (files a load has not asked for yet are not counted).</summary>
        static void ReachContent(float from)
        {
            if (Time.frameCount % 4 != 0) return; // (asking lists every file loaded)
            float share = GameContent.LoadedShare(out _);
            Reach(BootStep.Content, Mathf.Max(s_Done, Mathf.Min(share >= 0f ? share : 1f, LoadingSteps.Creep(Time.realtimeSinceStartup - from, UsualLoad))));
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
            Loading = Failed = Tuned = default;
            Reach(default, 0f);
        }
    }
}
