using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The scene's first act (P27 step 3a): finds the game's content root (<see cref="GameRoot"/>) and makes what the
    /// scene once held itself — the screens and the audio director. The network layer takes the session, the player and
    /// the networked prefabs from the same root (GameNetwork). Runs before every other script of the scene.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public class Boot : MonoBehaviour
    {
        /// <summary>The game's content root, once the scene has booted (null before, or if the content is missing).</summary>
        public static GameRoot Root { get; private set; }

        void Awake()
        {
            Root = GameContent.Root<GameRoot>();
            if (Root == null) { Debug.LogError($"[Boot] no game content root ({GameContent.Problem}): the game cannot start"); return; }
            // (a new play holds nothing yet: in the editor the level art outlives the play before, its loads do not)
            if (Root.Session != null && Root.Session.TryGetComponent<GameManager>(out var game) && game.Art != null) game.Art.ForgetHeld();
            foreach (var screen in Root.Screens)
                if (screen != null) Instantiate(screen).name = screen.name;
            if (Root.AudioDirector != null) Instantiate(Root.AudioDirector).name = Root.AudioDirector.name;
        }
    }
}
