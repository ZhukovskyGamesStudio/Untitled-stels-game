using System;
using System.Text;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>A row of the main menu's saved runs: the house it goes on from, who is in it, how hard it is; continue and delete.</summary>
    public class SavedRunRowView : MonoBehaviour
    {
        [SerializeField] internal Text Title;
        [SerializeField] internal Text Details;
        [SerializeField] internal Button Continue;
        [Tooltip("Asks once: the first press changes its label, the second deletes.")]
        [SerializeField] internal Button Delete;

        /// <summary>The run on the row (<paramref name="sure"/>: its delete was pressed once).</summary>
        internal void Show(RunSave run, bool steamOn, bool sure)
        {
            Title.text = TitleOf(run);
            Details.text = DetailsOf(run, steamOn);
            Continue.interactable = !run.Steam || steamOn; // (the details say why not)
            Delete.GetComponentInChildren<Text>().text = Loc.T(sure ? "saves.delete_sure" : "saves.delete");
        }

        /// <summary>"House 4 of 8 · Hospital"; past the route's end only the house's number.</summary>
        internal static string TitleOf(RunSave run)
        {
            string kind = Loc.T(HouseKinds.NameKey(HouseKinds.Of(run.HouseSeed, run.House)));
            int house = run.House + 1, houses = Tuning.Run.Rules.HousesOf(run.Terms.Length);
            return house <= houses ? Loc.F("saves.house_of", house, houses, kind) : Loc.F("saves.house", house, kind);
        }

        /// <summary>"Zhora, Sasha · hard · no spiders · 2026-12-31 21:40", and that Steam is off when it is needed (pure).</summary>
        internal static string DetailsOf(RunSave run, bool steamOn)
        {
            var text = new StringBuilder(string.Join(", ", run.Team.ConvertAll(m => m.Name)));
            void Add(string part) => text.Append(" · ").Append(part);
            Add(Loc.T(RunTerms.NameKey(run.Terms.Difficulty)));
            if (run.Terms.NoSpiders) Add(Loc.T("saves.no_spiders"));
            Add(DateTimeOffset.FromUnixTimeSeconds(run.SavedAt).LocalDateTime.ToString("yyyy-MM-dd HH:mm"));
            if (!run.Steam) Add("LAN");
            else if (!steamOn) Add(Loc.T("friends.no_steam"));
            return text.ToString();
        }
    }
}
