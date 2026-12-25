using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A building's station in its room of the bunker (prefabs Level/Sewer/Bunker/Bunker&lt;Building&gt;, put by
    /// <see cref="SewerLocation"/> where <see cref="CampPlan.Buildings"/> says): one child per level
    /// (<see cref="CampPlan.StationParts"/>), the one of the building's level now shown — 0 what lies there broken or bare, then
    /// what it grows into.
    /// </summary>
    public class CampBuildingView : MonoBehaviour
    {
        [Tooltip("Which building this is.")]
        [SerializeField] internal CampBuilding Building;
        [Tooltip("What stands in the room at each level, level 0 (not built: bare or broken) first.")]
        [SerializeField] internal GameObject[] Stages = System.Array.Empty<GameObject>();

        /// <summary>The level shown now (−1: none yet).</summary>
        public int Shown { get; private set; } = -1;

        /// <summary>Shows the stage of <paramref name="level"/> (past the last: the last).</summary>
        public void Show(int level)
        {
            if (Stages.Length == 0) return;
            level = Mathf.Clamp(level, 0, Stages.Length - 1);
            if (level == Shown) return;
            Shown = level;
            for (int i = 0; i < Stages.Length; i++)
                if (Stages[i] != null) Stages[i].SetActive(i == level);
        }
    }
}
