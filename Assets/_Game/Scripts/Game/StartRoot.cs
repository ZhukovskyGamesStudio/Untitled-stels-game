using Stealth.Configs;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// What the game opens with (<c>Data/Content/Start.asset</c>, a root of the built content): the tuning's numbers and the
    /// menu, linked — they load in one go, in the first frames — and the rest of the game as loadables, which
    /// <see cref="Boot"/> brings in behind the menu. A direct link added here (or to anything it links: the config, the menu)
    /// is loaded while the window stands still: StartRootTests keeps it small.
    /// </summary>
    public class StartRoot : ScriptableObject
    {
        [Tooltip("The tuning root (Data/Config/GameConfig.asset); its styles are a loadable")]
        [SerializeField] internal GameConfig Config;
        [Tooltip("The menu with the studio's splash: made at once")]
        [SerializeField] internal GameObject Menu;
        [Tooltip("The audio director with every sound: loaded first of the rest")]
        [SerializeField] internal Loadable<GameObject> Audio;
        [Tooltip("The whole game (Data/Game.asset)")]
        [SerializeField] internal Loadable<GameRoot> Game;
    }
}
