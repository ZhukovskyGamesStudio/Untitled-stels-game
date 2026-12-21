using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The last house's report on the drive: a world-space sheet on the car's windscreen from outside, who did what and
    /// everyone's title.
    /// </summary>
    public sealed class HudDriveReport
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;

        readonly GameHUD m_Hud;

        DriveReportView m_Report;
        // what each row's words were written from (the sheet lies there for minutes: its lines are not made every frame)
        HouseTitle[] m_Written = System.Array.Empty<HouseTitle>();
        int[] m_WrittenLoc = System.Array.Empty<int>();
        int m_HeaderHouse = int.MinValue, m_HeaderLoc = -1;

        internal HudDriveReport(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>
        /// The drive to the next house: who did what in the last one, and everyone's title — on a sheet lying on the car's
        /// windscreen from outside (the same for the whole team, in the world), not on each player's screen.
        /// </summary>
        public void ShowHouseStats(IRunView gm)
        {
            if (m_Hud.DriveReportPrefab == null) return;
            var car = TheCar;
            bool on = car != null && car.Windscreen != null && gm.DriveUntil > 0 && gm.LastTitles.Count > 0 && gm.LastTitlesAt >= 0f && Time.time - gm.LastTitlesAt < 240f;
            if (!on && m_Report == null) return;
            if (m_Report == null)
            {
                m_Report = Object.Instantiate(m_Hud.DriveReportPrefab);
                m_Written = System.Array.Empty<HouseTitle>(); // (a new sheet: everything written anew)
                m_HeaderLoc = -1;
            }
            Ui.Show(m_Report.Panel, on);
            if (!on) return;
            m_Report.PlaceBefore(car); // (from outside, its lower edge a few centimetres off the glass: read through it from the cab)
            var rows = m_Report.Rows;
            if (rows == null) return;
            if (m_HeaderHouse != gm.LastTitlesHouse || m_HeaderLoc != Loc.Version)
            {
                (m_HeaderHouse, m_HeaderLoc) = (gm.LastTitlesHouse, Loc.Version);
                Ui.Set(m_Report.Header, Loc.F("stats.header", gm.LastTitlesHouse), UiPalette.Etch);
            }
            if (m_Written.Length != rows.Length)
            {
                m_Written = new HouseTitle[rows.Length];
                m_WrittenLoc = new int[rows.Length];
                System.Array.Fill(m_WrittenLoc, -1);
            }
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                bool shown = i < gm.LastTitles.Count;
                Ui.Show(row, shown);
                if (!shown) continue;
                var t = gm.LastTitles[i];
                var who = PlayerController.Find(t.Player);
                var team = PlayerLooks.TeamColor(PlayerLooks.SlotOf(t.Player));
                Ui.Set(row.Name, who != null ? who.Nick : "—", UiPalette.EtchOf(team)); // (a player may come back meanwhile)
                if (row.Bar != null) row.Bar.color = team;
                if (m_WrittenLoc[i] == Loc.Version && Same(m_Written[i], t)) continue;
                (m_Written[i], m_WrittenLoc[i]) = (t, Loc.Version);
                Ui.Set(row.Title, Loc.T(HouseStats.TitleKey(t.Kind)), UiPalette.Amber);
                Ui.Set(row.Did, t.Kind == StatKind.None ? Loc.T(HouseStats.DidKey(t.Kind)) : string.Format(Loc.Plural(HouseStats.DidKey(t.Kind), Mathf.RoundToInt(t.Value)), Mathf.RoundToInt(t.Value)), UiPalette.EtchSoft);
                Ui.Set(row.Numbers, Loc.F("stats.numbers", t.Fuel, t.Downs, t.Revives, t.Metres), UiPalette.EtchFaint);
            }
        }

        static bool Same(in HouseTitle a, in HouseTitle b) => a.Player == b.Player && a.Kind == b.Kind && a.Value.Equals(b.Value)
            && a.Fuel == b.Fuel && a.Downs == b.Downs && a.Revives == b.Revives && a.Metres == b.Metres;
    }
}
