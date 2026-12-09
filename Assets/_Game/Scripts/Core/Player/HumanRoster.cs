using System;
using System.Collections.Generic;
using System.Text;

namespace Stealth.Player
{
    /// <summary>A character the player made: a name (may be empty — then it is shown by its number) and a look.</summary>
    [Serializable]
    public struct HumanCharacter
    {
        public string Name;
        public HumanLook Look;
    }

    /// <summary>
    /// The player's characters from the character editor (pure): any number of them, each with its own look and outfit,
    /// and the one that goes into a game (<see cref="Current"/>). Saved as text: a line per character — the look's saved
    /// form, a bar, the name — after a first line with the index of the current one.
    /// </summary>
    public sealed class HumanRoster
    {
        /// <summary>The longest name kept.</summary>
        public const int NameLength = 24;
        /// <summary>The most characters kept (the editor's "new" stops there).</summary>
        public const int Most = 24;

        public readonly List<HumanCharacter> Characters = new();

        int m_Current;

        /// <summary>The character that plays (-1: none made — the slot's person plays).</summary>
        public int Current
        {
            get => Characters.Count == 0 ? -1 : Math.Clamp(m_Current, 0, Characters.Count - 1);
            set => m_Current = Characters.Count == 0 ? 0 : Math.Clamp(value, 0, Characters.Count - 1);
        }

        public int Count => Characters.Count;

        /// <summary>The look that plays: the current character's, or the slot's person when none is made.</summary>
        public HumanLook CurrentLook => Current >= 0 ? Characters[Current].Look : default;

        /// <summary>Changes the current character's look (none yet: makes the first).</summary>
        public void SetCurrentLook(HumanLook look)
        {
            if (Characters.Count == 0) { Add(look); return; }
            var c = Characters[Current];
            c.Look = look;
            Characters[Current] = c;
        }

        /// <summary>Renames the current character (cleaned: one line, at most <see cref="NameLength"/> letters).</summary>
        public void SetCurrentName(string name)
        {
            if (Characters.Count == 0) return;
            var c = Characters[Current];
            c.Name = CleanName(name);
            Characters[Current] = c;
        }

        /// <summary>A new character at the end, made current (false: there are <see cref="Most"/> already).</summary>
        public bool Add(HumanLook look, string name = "")
        {
            if (Characters.Count >= Most) return false;
            Characters.Add(new HumanCharacter { Name = CleanName(name), Look = look });
            m_Current = Characters.Count - 1;
            return true;
        }

        /// <summary>Removes the current character; the one before it plays (false: it is the last one — one always stays).</summary>
        public bool RemoveCurrent()
        {
            if (Characters.Count <= 1) return false;
            int i = Current;
            Characters.RemoveAt(i);
            m_Current = Math.Max(0, i - 1);
            return true;
        }

        /// <summary>The next (+1) or the previous (-1) character, round the list.</summary>
        public void Step(int by)
        {
            if (Characters.Count == 0) return;
            m_Current = ((Current + by) % Characters.Count + Characters.Count) % Characters.Count;
        }

        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder(name.Length);
            foreach (char ch in name) sb.Append(char.IsControl(ch) ? ' ' : ch);
            string clean = sb.ToString().Trim();
            return clean.Length > NameLength ? clean.Substring(0, NameLength).TrimEnd() : clean;
        }

        public string Save()
        {
            var sb = new StringBuilder();
            sb.Append(Math.Max(0, Current));
            foreach (var c in Characters) sb.Append('\n').Append(HumanLookRules.Save(c.Look)).Append('|').Append(c.Name);
            return sb.ToString();
        }

        /// <summary>The roster from its saved text (unreadable lines are skipped; nothing readable — an empty roster).</summary>
        public static HumanRoster Load(string saved)
        {
            var roster = new HumanRoster();
            if (string.IsNullOrEmpty(saved)) return roster;
            var lines = saved.Split('\n');
            int.TryParse(lines[0], out int current);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                int bar = line.IndexOf('|');
                string look = bar < 0 ? line : line.Substring(0, bar);
                if (look.Length == 0) continue;
                roster.Add(HumanLookRules.Load(look), bar < 0 ? "" : line.Substring(bar + 1));
            }
            roster.Current = current;
            return roster;
        }
    }
}
