using Stealth.Game;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// The camp of survivors' progress board (prefab Level/Sewer/Camp/CampBoard, put by Level.SewerLocation where
    /// Level.CampPlan.Board says; Docs/Metaprogression.md, section 4): a line per building from <see cref="MetaRules.Board"/> —
    /// all four seen from the start, the menu of goals for tonight. Not built: «?», the condition and the count; built: the
    /// name, the level, what is open and the next step, its reward «?»; a level the board has not shown yet wears a «new»
    /// sticker until the car leaves the camp. Fills itself again when the host's camp or the language changes.
    /// </summary>
    public class CampBoardView : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;

        [Tooltip("A line per building, in CampBuilding's order.")]
        [SerializeField] internal CampBoardRowView[] Rows = System.Array.Empty<CampBoardRowView>();

        int m_Shown = int.MinValue;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CampBoardView.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var camp = InRun ? Camp : null;
            int key = (camp?.Version ?? -1) * 31 + Loc.Version;
            if (key == m_Shown) return;
            m_Shown = key;
            Fill(camp);
        }

        void Fill(MetaProgress camp)
        {
            var rules = GameManager.CampRules;
            var lines = MetaRules.Board(camp, rules);
            for (int i = 0; i < Rows.Length && i < lines.Length; i++)
            {
                var row = Rows[i];
                var line = lines[i];
                if (row == null) continue;
                Ui.Set(row.Name, line.Built ? Loc.T(MetaRules.NameKey(line.Building)) : "?", UiPalette.Ink);
                Ui.Set(row.Level, line.Built ? Loc.F("camp.level", line.Level, line.MaxLevel) : "", UiPalette.InkSoft);
                string open = "";
                if (line.Building == CampBuilding.Reactor) open = line.Built ? Loc.F("camp.parts", line.Have, line.MaxLevel) : "";
                else
                {
                    var keys = MetaRules.OpenKeys(line.Building, camp, rules);
                    for (int k = 0; k < keys.Count; k++) open += (k > 0 ? ", " : "") + Loc.T(keys[k]);
                }
                Ui.Set(row.Open, open, UiPalette.InkSoft);
                Ui.Set(row.Goal, line.Done ? Loc.T("camp.done") : string.Format(Loc.Plural(MetaRules.GoalKey(line.Building), line.Target), line.Target), UiPalette.Ink);
                Ui.Set(row.Count, line.Done ? "" : $"{Mathf.Min(line.Have, line.Target)}/{line.Target}", UiPalette.Ink);
                Ui.Set(row.Reward, line.Done ? "" : "?", UiPalette.Ink);
                Ui.Show(row.New, line.New);
            }
        }
    }
}
