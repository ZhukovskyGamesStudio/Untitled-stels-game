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
    /// The last house's report on the drive: who did what and everyone's title — in the world, the same for the whole team: on
    /// each of the car's own screens (the van's: one for the couch, one for the front seats), or on a sheet before the
    /// windscreen of a car without screens. After a few seconds (<see cref="RouteBoard.ResultsFor"/>) the run's map takes its
    /// place, the car on it as far as the next house is loaded; a drive with no results (from the camp) shows the map at once.
    /// </summary>
    public sealed class HudDriveReport
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;

        // what it takes from the run (null with no game)
        static RunMap Route => Run.Route;

        readonly GameHUD m_Hud;

        /// <summary>One sheet and what its words were written from (it lies there for minutes: its lines are not made every frame).</summary>
        sealed class Sheet
        {
            public DriveReportView View;
            public HouseTitle[] Written = System.Array.Empty<HouseTitle>();
            public int[] WrittenLoc = System.Array.Empty<int>();
            public int HeaderHouse = int.MinValue, HeaderLoc = -1;
        }

        readonly List<Sheet> m_Sheets = new();
        bool m_OnScreens;
        float m_Since = -1f;            // when this drive's report came up (-1: no drive)
        (int run, int depth, int lane) m_Left = (0, int.MinValue, 0); // the place the car left, seen while the run still was there

        internal HudDriveReport(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>
        /// The drive to the next house: who did what in the last one, and everyone's title — on the car's screens (or the sheet
        /// before its windscreen), in the world, not on each player's screen.
        /// </summary>
        public void ShowHouseStats(IRunView gm)
        {
            var car = TheCar;
            bool drives = gm.DriveUntil > 0;
            if (!drives) m_Since = -1f;
            else if (m_Since < 0f) m_Since = Time.time;
            int fromLane = 0, toDepth = 0, toLane = 0;
            bool route = drives && Leg(gm, out fromLane, out toDepth, out toLane);
            bool results = drives && gm.ResultsFresh && (!route || Time.time - m_Since < RouteBoard.ResultsFor(gm.LastTitles.Count));
            bool on = car != null && (results || route);
            if (on)
            {
                int screens = car.OwnScreens.Count;
                on = Make(screens > 0 ? m_Hud.DriveScreenPrefab : m_Hud.DriveReportPrefab, screens > 0, screens > 0 ? screens : car.Windscreen != null ? 1 : 0);
            }
            for (int i = 0; i < m_Sheets.Count; i++)
            {
                var sheet = m_Sheets[i];
                if (sheet.View == null) continue; // (gone with its scene: made again on the next drive)
                Ui.Show(sheet.View.Panel, on);
                if (!on) continue;
                if (m_OnScreens) sheet.View.PlaceOn(car.OwnScreens[i]);
                else sheet.View.PlaceBefore(car); // (from outside, its lower edge a few centimetres off the glass: read through it from the cab)
                Ui.Show(sheet.View.Results, results);
                Ui.Show(sheet.View.Map, !results);
                if (results) Fill(sheet, gm);
                if (route) sheet.View.Map.Show(Route, fromLane, toDepth, toLane, gm.DriveProgress, seen: !results); // (under the results too: its pieces are made meanwhile)
            }
        }

        /// <summary>
        /// The way the car is on: into which house (column and row), from which row of the column before. Until the server has
        /// the next house up, the run's level is the one the car left and the row it chose is still told; then the level is the
        /// house it drives to.
        /// </summary>
        bool Leg(IRunView gm, out int fromLane, out int toDepth, out int toLane)
        {
            var level = gm.Level;
            bool left = gm.ChosenLane >= 0;
            if (left) m_Left = (level.RunSeed, level.Index, level.Lane);
            (toDepth, toLane, fromLane) = left ? (level.Index + 1, gm.ChosenLane, 0) : (level.Index, level.Lane, 0);
            var map = Route;
            if (map == null || toDepth < 0) return false;
            toLane = Mathf.Clamp(toLane, 0, map.LanesAt(toDepth) - 1);
            fromLane = RouteBoard.FromLane(map, toDepth, toLane, m_Left.run == level.RunSeed && m_Left.depth == toDepth - 1 ? m_Left.lane : -1);
            return true;
        }

        /// <summary>So many sheets of this prefab; the ones there already stay. False — none to show it on.</summary>
        bool Make(DriveReportView prefab, bool onScreens, int count)
        {
            if (prefab == null || count == 0) return false;
            bool whole = m_OnScreens == onScreens && m_Sheets.Count == count;
            for (int i = 0; whole && i < count; i++) whole = m_Sheets[i].View != null;
            if (whole) return true;
            foreach (var old in m_Sheets) if (old.View != null) Object.Destroy(old.View.gameObject);
            m_Sheets.Clear();
            m_OnScreens = onScreens;
            for (int i = 0; i < count; i++) m_Sheets.Add(new Sheet { View = Object.Instantiate(prefab) });
            return true;
        }

        static void Fill(Sheet sheet, IRunView gm)
        {
            var rows = sheet.View.Rows;
            if (rows == null) return;
            sheet.View.Fit(gm.LastTitles.Count);
            if (sheet.HeaderHouse != gm.LastTitlesHouse || sheet.HeaderLoc != Loc.Version)
            {
                (sheet.HeaderHouse, sheet.HeaderLoc) = (gm.LastTitlesHouse, Loc.Version);
                Ui.Set(sheet.View.Header, Loc.F("stats.header", gm.LastTitlesHouse), UiPalette.Etch);
            }
            if (sheet.Written.Length != rows.Length)
            {
                sheet.Written = new HouseTitle[rows.Length];
                sheet.WrittenLoc = new int[rows.Length];
                System.Array.Fill(sheet.WrittenLoc, -1);
            }
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                bool shown = i < gm.LastTitles.Count;
                Ui.Show(row, shown);
                if (!shown) continue;
                var t = gm.LastTitles[i];
                var who = PlayerController.Find(t.Player);
                var team = PlayerLooks.TeamColor(PlayerController.SlotOf(t.Player));
                Ui.Set(row.Name, who != null ? who.Nick : "—", UiPalette.EtchOf(team)); // (a player may come back meanwhile)
                if (row.Bar != null) row.Bar.color = team;
                if (sheet.WrittenLoc[i] == Loc.Version && Same(sheet.Written[i], t)) continue;
                (sheet.Written[i], sheet.WrittenLoc[i]) = (t, Loc.Version);
                Ui.Set(row.Title, Loc.T(HouseStats.TitleKey(t.Kind)), UiPalette.Amber);
                Ui.Set(row.Did, t.Kind == StatKind.None ? Loc.T(HouseStats.DidKey(t.Kind)) : string.Format(Loc.Plural(HouseStats.DidKey(t.Kind), Mathf.RoundToInt(t.Value)), Mathf.RoundToInt(t.Value)), UiPalette.EtchSoft);
                Ui.Set(row.Numbers, Loc.F("stats.numbers", t.Fuel, t.Downs, t.Revives, t.Metres), UiPalette.EtchFaint);
            }
        }

        static bool Same(in HouseTitle a, in HouseTitle b) => a.Player == b.Player && a.Kind == b.Kind && a.Value.Equals(b.Value)
            && a.Fuel == b.Fuel && a.Downs == b.Downs && a.Revives == b.Revives && a.Metres == b.Metres;
    }
}
