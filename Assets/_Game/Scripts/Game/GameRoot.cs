using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The whole game as one asset (P27, <c>Data/Game.asset</c>): the session, the player, the networked prefabs and the
    /// screens of a game — what the scene once linked to itself. A loadable of <see cref="StartRoot"/>, not a root of the
    /// content itself (a root loads at the first ask, all of it in one frame): <see cref="Boot"/> loads it behind the menu
    /// and puts it to work, so every asset of the game is built once, into the content, and none is copied into the player
    /// as well (a copy would also be another object: the styles find materials by identity). The builder writes it
    /// (SceneBuilder). What a house needs alone moves out of these direct links into loadable ones.
    /// </summary>
    public class GameRoot : ScriptableObject
    {
        /// <summary>Where it lives in the project (not among the catalogues: those are the content's roots).</summary>
        public const string AssetPath = "Assets/_Game/Data/Game.asset";

        [Tooltip("The session prefab: GameManager and its networked twin")]
        public GameObject Session;
        [Tooltip("The player prefab (Netcode's player prefab)")]
        public GameObject Player;
        [Tooltip("Netcode's list of networked prefabs (a NetworkPrefabsList; the network layer registers it)")]
        public ScriptableObject NetworkPrefabs;
        [Tooltip("The screens made once the game is in: HUD, inventory, stash board (the menu is the start root's)")]
        [SerializeField] internal GameObject[] Screens = System.Array.Empty<GameObject>();
        [Tooltip("The shader variants made ready behind the menu (traced from real runs: Tools/warm_shaders.py)")]
        [SerializeField] internal TextAsset WarmList;
        [Tooltip("The shaders that list names")]
        [SerializeField] internal Shader[] WarmedShaders = System.Array.Empty<Shader>();
    }
}
