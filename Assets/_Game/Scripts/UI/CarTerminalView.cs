using Stealth.Game;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The van's terminal's tube (amber letters on dark glass, a world canvas under <see cref="CarTerminal"/>): the AI's line typed
    /// out as it is said, and between its lines the errand the team is on; under them the fuel in the tank against what the
    /// way on takes. Nothing to say and no errand — a blinking cursor.
    /// </summary>
    public class CarTerminalView : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;
        static MetaProgress Camp => Run.Camp;

        [SerializeField] internal CarTerminal Terminal;
        [Tooltip("What the AI says, or the errand.")]
        [SerializeField] internal Text Line;
        [Tooltip("The tank: what is in it / what the way on takes.")]
        [SerializeField] internal Text Fuel;
        [Tooltip("The tank's bar: full when the way on is fuelled.")]
        [SerializeField] internal Image FuelBar;

        const string Cursor = "_";
        /// <summary>The cursor is on and off this long, seconds.</summary>
        const float Blink = 0.55f;

        CarAiLine m_SayOf;
        int m_SayLoc = -1;
        string m_Say = "";
        int m_LineKey = int.MinValue, m_FuelKey = int.MinValue;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarTerminalView.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!InRun || Terminal == null) return;
            ShowLine();
            ShowFuel();
        }

        void ShowLine()
        {
            if (Terminal.Said != m_SayOf || m_SayLoc != Loc.Version)
            {
                (m_SayOf, m_SayLoc) = (Terminal.Said, Loc.Version);
                m_Say = m_SayOf == CarAiLine.None ? "" : Loc.T(CarAiRules.Key(m_SayOf));
            }
            float since = Time.time - Terminal.SaidAt;
            bool says = m_Say.Length > 0 && CarAiRules.Shown(since, m_Say.Length);
            int letters = says ? CarAiRules.Letters(since, m_Say.Length) : 0;
            bool cursor = says && letters < m_Say.Length || (int)(Time.time / Blink) % 2 == 0;
            int have = View.Errand < 0 ? 0 : Camp.Count((CampBuilding)View.Errand);
            // (the words are put together only when one of these changes)
            int key = System.HashCode.Combine(says, says ? (int)m_SayOf : -1, letters, cursor, View.Errand, have, View.ErrandTarget, Loc.Version);
            if (key == m_LineKey) return;
            m_LineKey = key;
            string text = says ? m_Say.Substring(0, letters) : ObjectiveRules.Errand(View.Errand, have, View.ErrandTarget) ?? "";
            Ui.Set(Line, cursor ? text + Cursor : text, UiPalette.Amber);
        }

        void ShowFuel()
        {
            int fuel = View.Collected, need = View.FuelNeeded;
            int key = fuel * 4001 + need;
            if (key == m_FuelKey) return;
            m_FuelKey = key;
            Ui.Set(Fuel, need > 0 ? $"{fuel}/{need}" : fuel.ToString(), UiPalette.Amber);
            float share = need > 0 ? Mathf.Clamp01(fuel / (float)need) : 1f;
            FuelBar.rectTransform.anchorMax = new Vector2(share, 1f);
        }
    }
}
