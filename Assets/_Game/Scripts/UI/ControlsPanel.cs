using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The list of every control (prefab UI/Menu, the controls page of the settings): click a key, press another one — it is
    /// used at once and kept by the page's Apply (its Default and Back put the keys back too). Esc cancels.
    /// Rows are instances of a pre-built row prefab, one per action.
    /// </summary>
    public class ControlsPanel : MonoBehaviour
    {
        /// <summary>Waiting for a key: Esc cancels instead of closing the menu, gameplay keys do nothing.</summary>
        public static bool Rebinding => s_Waiting != null;

        [SerializeField] internal RectTransform[] Columns;
        [SerializeField] internal ControlRowView RowPrefab;
        [SerializeField] internal Text GroupPrefab;
        [SerializeField] internal Text Hint;

        // the key's paper: plain, highlighter yellow while it waits for a press, the pink copy when two actions share it
        static readonly Color KeyNormal = Color.white;
        static readonly Color KeyWaiting = UiPalette.Amber;
        static readonly Color KeyConflict = UiPalette.Alert;
        static ControlsPanel s_Waiting;

        readonly List<(GameAction action, ControlRowView row)> m_Rows = new();
        readonly List<(Text text, string key)> m_Labels = new();
        GameAction m_Target;
        bool m_Built;
        int m_LocVersion = -1;

        /// <summary>Not rebindable, listed so that the page holds every control of the game (table keys of the title and the key).</summary>
        static readonly (string title, string key)[] Fixed =
        {
            ("controls.look", "key.mouse"),
            ("controls.drag", "key.lmb"),
            ("controls.menu", "key.esc"),
        };

        void Awake() => Build();

        void Build()
        {
            if (m_Built) return;
            m_Built = true;
            // Movement and actions on the left, the team and the rest on the right.
            string group = null;
            foreach (var info in Controls.All)
            {
                if (!Controls.Offered(info.Action)) continue; // (the cheats' keys: development players only)
                var column = Columns[info.Group == "move" || info.Group == "actions" ? 0 : Columns.Length - 1];
                if (info.Group != group)
                {
                    group = info.Group;
                    m_Labels.Add((Instantiate(GroupPrefab, column, false), Controls.GroupKey(group)));
                }
                var row = Instantiate(RowPrefab, column, false);
                m_Labels.Add((row.Title, Controls.TitleKey(info.Action)));
                var action = info.Action;
                row.Key.onClick.AddListener(() => Begin(action));
                m_Rows.Add((action, row));
            }
            var last = Columns[Columns.Length - 1];
            m_Labels.Add((Instantiate(GroupPrefab, last, false), "controls.group.fixed"));
            foreach (var (title, key) in Fixed)
            {
                var row = Instantiate(RowPrefab, last, false);
                m_Labels.Add((row.Title, title));
                m_Labels.Add((row.KeyLabel, key));
                row.Key.interactable = false;
                row.KeyBackground.color = UiPalette.EtchFaint;
                row.KeyLabel.color = UiPalette.EtchFaint;
            }
        }

        void Begin(GameAction action)
        {
            s_Waiting = this;
            m_Target = action;
            EventSystem.current?.SetSelectedGameObject(null); // Space / Enter must not "click" the button again
        }

        public void Cancel()
        {
            if (s_Waiting == this) s_Waiting = null;
        }

        void OnDisable() => Cancel();

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("ControlsPanel.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (m_LocVersion != Loc.Version)
            {
                m_LocVersion = Loc.Version;
                foreach (var (text, key) in m_Labels) text.text = Loc.T(key);
            }
            if (s_Waiting == this && Controls.CapturePress(out var binding))
            {
                Controls.Set(m_Target, binding);
                s_Waiting = null;
            }
            string conflict = null;
            foreach (var (action, row) in m_Rows)
            {
                bool waiting = s_Waiting == this && m_Target == action;
                bool clash = Controls.Conflicts(action, out var other);
                if (clash && conflict == null) conflict = Loc.F("controls.conflict", Controls.Label(action), Controls.All[(int)action].Title, Controls.All[(int)other].Title);
                string label = waiting ? Loc.T("controls.waiting") : Controls.Label(action);
                if (row.KeyLabel.text != label) row.KeyLabel.text = label;
                row.KeyBackground.color = waiting ? KeyWaiting : clash ? KeyConflict : KeyNormal;
                row.KeyLabel.color = UiPalette.Etch; // (a clash is told by the key's red: red letters on it would not read)
            }
            string hint = s_Waiting == this
                ? Loc.F("controls.rebinding", Controls.All[(int)m_Target].Title)
                : conflict ?? Loc.T("controls.hint");
            if (Hint.text != hint) Hint.text = hint;
            Hint.color = s_Waiting != this && conflict != null ? UiPalette.AlertText : UiPalette.EtchSoft;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Waiting = default;
        }
    }
}
