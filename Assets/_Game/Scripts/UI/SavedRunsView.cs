using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The main menu's page of saved runs (prefab UI/Menu): the last played first, a few to a page. Continue opens the run's
    /// lobby, delete asks once before.
    /// </summary>
    public class SavedRunsView : MonoBehaviour
    {
        [SerializeField] internal SavedRunRowView[] Rows = new SavedRunRowView[0];
        [Tooltip("The pages: shown only when there is more than one.")]
        [SerializeField] internal GameObject Pages;
        [SerializeField] internal Button Previous;
        [SerializeField] internal Button Next;
        [SerializeField] internal Text PageLabel;
        [SerializeField] internal Button Back;

        List<RunSave> m_Runs = new();
        int m_Page, m_Loc = -1;
        /// <summary>The run whose delete was pressed once (its id).</summary>
        string m_Sure;
        bool m_SteamOn;

        /// <summary>The page is open: the main menu is hidden behind it.</summary>
        internal bool IsOpen { get; private set; }
        /// <summary>There is a run to continue (as the disk was last read).</summary>
        internal bool Any => m_Runs.Count > 0;

        int PageCount => PagesFor(m_Runs.Count, Rows.Length);

        /// <summary>How many pages so many runs take (pure).</summary>
        internal static int PagesFor(int runs, int rows) => Mathf.Max(1, (runs + rows - 1) / Mathf.Max(1, rows));

        void Awake()
        {
            Back.onClick.AddListener(Close);
            Previous.onClick.AddListener(() => Turn(-1));
            Next.onClick.AddListener(() => Turn(1));
            for (int i = 0; i < Rows.Length; i++)
            {
                int row = i;
                Rows[i].Continue.onClick.AddListener(() =>
                {
                    var run = At(row);
                    Close(); // (what goes wrong is said on the main page)
                    if (run != null) Session.Launcher.Continue(run);
                });
                Rows[i].Delete.onClick.AddListener(() => PressDelete(At(row)));
            }
        }

        /// <summary>Reads the saved runs anew (the main menu comes up: one was played, or failed, since).</summary>
        internal void Read()
        {
            m_Runs = RunSaves.All();
            m_Sure = null;
        }

        internal void Open()
        {
            Read();
            m_Page = 0;
            IsOpen = Any;
            m_Loc = -1;
        }

        internal void Close() => IsOpen = false;

        RunSave At(int row)
        {
            int i = m_Page * Rows.Length + row;
            return i < m_Runs.Count ? m_Runs[i] : null;
        }

        void Turn(int by)
        {
            m_Page = Mathf.Clamp(m_Page + by, 0, PageCount - 1);
            m_Sure = null;
            m_Loc = -1;
        }

        void PressDelete(RunSave run)
        {
            if (run == null) return;
            if (m_Sure == run.Id)
            {
                RunSaves.Delete(run.Id);
                Read();
                if (!Any) Close();
                Turn(0);
                return;
            }
            m_Sure = run.Id;
            m_Loc = -1;
        }

        /// <summary>Every frame while open: the rows are written again only on a change.</summary>
        internal void Show(bool steamOn)
        {
            if (m_Loc == Loc.Version && m_SteamOn == steamOn) return;
            (m_Loc, m_SteamOn) = (Loc.Version, steamOn);
            Fill(steamOn);
        }

        void Fill(bool steamOn)
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                var run = At(i);
                Ui.Show(Rows[i], run != null);
                if (run != null) Rows[i].Show(run, steamOn, m_Sure == run.Id);
            }
            Ui.Show(Pages, PageCount > 1);
            PageLabel.text = $"{m_Page + 1} / {PageCount}";
            Previous.interactable = m_Page > 0;
            Next.interactable = m_Page < PageCount - 1;
        }

        /// <summary>The page with these runs, without the disk (pictures).</summary>
        internal void ShowSample(List<RunSave> runs)
        {
            m_Runs = runs;
            Fill(true);
        }
    }
}
