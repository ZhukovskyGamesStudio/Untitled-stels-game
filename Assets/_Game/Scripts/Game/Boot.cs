using System;
using System.Collections;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The scene's first act (P27): shows the boot screen for a frame (the scene's own, the only picture the player holds),
    /// then loads the game's content root (<see cref="GameRoot"/>) — on a cold disk after a restart that is a minute and
    /// more, and the window stood black — applies the tuning, makes the screens and the audio director and tells the
    /// network layer (<see cref="WhenReady"/>: GameNetwork takes the session, the player and the networked prefabs). Runs
    /// before every other script of the scene.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class Boot : MonoBehaviour
    {
        [Tooltip("The boot screen (the scene's own canvas): shown until the game's content is in")]
        [SerializeField] internal GameObject Screen;

        /// <summary>The game's content root, once loaded (null before, or if the content is missing).</summary>
        public static GameRoot Root { get; private set; }

        /// <summary>The root is in and the screens are made (handlers added after that are called at once).</summary>
        public static void WhenReady(Action<GameRoot> handler)
        {
            if (Root != null) handler(Root);
            else s_Ready += handler;
        }

        /// <summary>A <see cref="WhenReady"/> handler no longer wanted (the root has not come yet).</summary>
        public static void Forget(Action<GameRoot> handler) => s_Ready -= handler;

        static Action<GameRoot> s_Ready;

        void Awake()
        {
            Root = null;
            s_Ready = null;
            if (Screen != null) Screen.SetActive(true);
            StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            yield return null; // (the boot screen drawn first: the load below holds the frame)
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            var root = GameContent.Root<GameRoot>();
            if (root == null) { Debug.LogError($"[Boot] no game content root ({GameContent.Problem}): the game cannot start"); yield break; }
            // (a new play holds nothing yet: in the editor the level art outlives the play before, its loads do not)
            if (root.Session != null && root.Session.TryGetComponent<GameManager>(out var game) && game.Art != null) game.Art.ForgetHeld();
            Tuning.Apply();
            Tuning.Styles?.ForgetHeld(); // (the same for the styles' looks and families)
            Debug.Log($"[Boot] the game's content in {Time.realtimeSinceStartup - t0:0.0} s");
            yield return WarmShaders.WarmUp(root.WarmList, root.WarmedShaders);
            foreach (var screen in root.Screens)
                if (screen != null) Instantiate(screen).name = screen.name;
            if (root.AudioDirector != null) Instantiate(root.AudioDirector).name = root.AudioDirector.name;
            Root = root;
            var ready = s_Ready;
            s_Ready = null;
            // (each on its own: one that throws must not leave the others undone and the boot screen up for good)
            if (ready != null)
                foreach (Action<GameRoot> handler in ready.GetInvocationList())
                {
                    try { handler(root); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            if (Screen != null) Screen.SetActive(false);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Scopes.Begin(Scope.App); // entering Play: the process starts again as far as every scoped value goes
            Root = default;
            s_Ready = default;
        }
    }
}
