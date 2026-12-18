using Stealth.Configs;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The root of the game's built content (P27 step 3a, <c>Data/Content/Game.asset</c>): everything the game needs that
    /// the scene once linked to itself — the tuning, the session, the player, the networked prefabs, the screens and the
    /// audio director. The scene is only a boot (<see cref="Boot"/>): it finds this root among the content and puts it
    /// to work, so every asset of the game is built once, into the content, and none is copied into the player as well
    /// (a copy would also be another object: the styles find materials by identity). The builder writes it
    /// (AssetBuilder.Scene). What a house needs alone moves out of these direct links into loadable ones.
    /// </summary>
    public class GameRoot : ScriptableObject
    {
        [Tooltip("The tuning root (Data/Config/GameConfig.asset)")]
        [SerializeField] internal GameConfig Config;
        [Tooltip("The session prefab: GameManager and its networked twin")]
        public GameObject Session;
        [Tooltip("The player prefab (Netcode's player prefab)")]
        public GameObject Player;
        [Tooltip("Netcode's list of networked prefabs (a NetworkPrefabsList; the network layer registers it)")]
        public ScriptableObject NetworkPrefabs;
        [Tooltip("The screens made at the start: HUD, menu, inventory, stash board")]
        [SerializeField] internal GameObject[] Screens = System.Array.Empty<GameObject>();
        [Tooltip("The audio director, made at the start")]
        [SerializeField] internal GameObject AudioDirector;
        [Tooltip("The shader variants made ready behind the boot screen (traced from real runs: Tools/warm_shaders.py)")]
        [SerializeField] internal TextAsset WarmList;
        [Tooltip("The shaders that list names")]
        [SerializeField] internal Shader[] WarmedShaders = System.Array.Empty<Shader>();
    }
}
