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
    /// The top-left column that slides in while TAB is held: the house's card with the fuel bar and its ticks, the "+N" of
    /// fuel, the task note and the camp chief's errand.
    /// </summary>
    public sealed class HudHouseCard
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static ExplorationMap Exploration => Run.Exploration;
        static Stealth.Vehicles.CarUpgrades Upgrades => Run.Upgrades;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static SewerLocation TheSewer => SewerLocation.Active;

        readonly GameHUD m_Hud;

        readonly GainTracker m_Gain = new();
        float m_TopLeftShown, m_TopLeftX = float.NaN;
        UiPool<TaskRowView> m_TaskRows;
        int m_ErrandShown = -1, m_ErrandShownTarget, m_ErrandDone = -1;
        float m_NewsUntil = -1f;

        /// <summary>Fuel collected now (the "+N" shows what came in).</summary>
        public void ObserveFuel(int collected, float now) => m_Gain.Observe(collected, now);

        internal HudHouseCard(GameHUD hud)
        {
            m_Hud = hud;
            m_TaskRows = new UiPool<TaskRowView>(m_Hud.TaskRowPrefab, m_Hud.TaskRows);
        }

        /// <summary>
        /// The top-left column slides in from the left while TAB is held or the crosshair is on the car's shredder, and back
        /// out after (<see cref="TabPanelRules"/>); hidden, it is off the screen's edge and switched off. Whether any of it is
        /// on the screen: what stands on it (<see cref="ShowQuota"/>, the house's clock) is written only then.
        /// </summary>
        public bool ShowTopLeft(IRunView gm, PlayerController me)
        {
            FollowErrand(gm);
            if (m_Hud.TopLeftColumn == null) return false;
            if (float.IsNaN(m_TopLeftX)) m_TopLeftX = m_Hud.TopLeftColumn.anchoredPosition.x; // (where the builder put it: out)
            bool open = TabPanelRules.Open(Controls.Held(GameAction.Hands) || DevFlags.ForceHandsMode, GameMenu.IsOpen || CheatPanel.IsOpen,
                me != null && me.Choosing, gm.DriveUntil > 0, gm.Phase == RunPhase.Failed, me != null && me.UseTarget is Stealth.Vehicles.CarHopper,
                Time.unscaledTime < m_NewsUntil || gm.InCamp); // (in the camp the cards stay out: its name, the chief's errand)
            m_TopLeftShown = TabPanelRules.Step(m_TopLeftShown, open, Time.unscaledDeltaTime);
            float hidden = -(m_Hud.TopLeftColumn.rect.width + 24f); // past the edge, the zone tab and the shadows too
            var p = m_Hud.TopLeftColumn.anchoredPosition;
            float x = TabPanelRules.X(m_TopLeftShown, hidden, m_TopLeftX);
            if (!Mathf.Approximately(p.x, x)) m_Hud.TopLeftColumn.anchoredPosition = new Vector2(x, p.y);
            Ui.Show(m_Hud.TopLeftColumn, m_TopLeftShown > 0f);
            return m_TopLeftShown > 0f;
        }

        public void ShowQuota(IRunView gm, float now)
        {
            int collected = gm.Collected, quota = gm.FuelNeeded; // (the way the car stands in, else the cheapest)
            bool met = collected >= quota;
            if (gm.Level.Index < 0)
            {
                // the start of the run: the car comes with a full tank and the first drive costs nothing — no quota yet
                string where = Loc.T(gm.InCamp ? "hud.camp" : "hud.sewer");
                if (m_Hud.HouseLabel.text != where) m_Hud.HouseLabel.text = where;
                m_TitleKey = int.MinValue; // (the house title is written again when it comes back)
                Ui.Show(m_Hud.QuotaLabel, false);
                m_Hud.QuotaBar.Set(1f, UiPalette.Ready);
                m_FuelTicks.Clear();
                ShowFuelTicks();
                Ui.Show(m_Hud.GainLabel, false);
                ShowObjective(gm);
                return;
            }
            Ui.Show(m_Hud.QuotaLabel, true);
            var layout = ActiveLevel.Layout;
            // (the title and the count made anew only when they change: a made-up company's name — a generator, three
            // lists split, two formats — and the count's string were built every frame)
            bool sewer = InTheSewer(gm) || layout == null;
            int titleKey = System.HashCode.Combine(sewer, sewer ? 0 : gm.Level.Seed, sewer ? 0 : (int)layout.Kind, Loc.Version);
            if (titleKey != m_TitleKey)
            {
                m_TitleKey = titleKey;
                string house = sewer ? Loc.T("hud.sewer") : HouseKinds.Title(gm.Level.Seed, layout.Kind);
                if (m_Hud.HouseLabel.text != house) m_Hud.HouseLabel.text = house;
            }
            int countKey = System.HashCode.Combine(collected, quota);
            if (countKey != m_CountKey) { m_CountKey = countKey; m_CountText = $"{collected} / {quota}"; }
            Ui.Set(m_Hud.QuotaLabel, m_CountText, met ? UiPalette.Ready : UiPalette.Amber);
            // (the ways' prices change only with the house, the lane and the engine: not worked out every frame)
            int costKey = System.HashCode.Combine(gm.Level.Index, gm.Level.Lane, gm.Level.RunSeed, quota, gm.Quota, Upgrades.Level(Vehicles.CarUpgrade.Engine));
            if (costKey != m_CostKey) { m_CostKey = costKey; gm.RouteCosts(m_Costs); }
            float fill = FuelBarRules.Marks(collected, m_Costs, quota, m_FuelTicks);
            m_Hud.QuotaBar.Set(fill, met ? UiPalette.Ready : UiPalette.Amber);
            ShowFuelTicks();
            bool gain = m_Gain.Visible(now);
            Ui.Show(m_Hud.GainLabel, gain);
            if (gain)
            {
                float age = now - m_Gain.Time;
                m_Hud.GainRect.anchoredPosition = new Vector2(GameHUD.GainX, GameHUD.GainY + age * 8f);
                Ui.Set(m_Hud.GainLabel, m_GainText.Track(m_Gain.Amount) ? m_GainText.Keep($"+{m_Gain.Amount}") : m_GainText.Text, UiPalette.Exit.A(Mathf.Clamp01(2f - age)));
            }
            ShowObjective(gm);
        }

        readonly List<int> m_Costs = new();
        readonly LabelCache m_GainText = new(), m_ErrandText = new();
        // the task list as last made, with what it was made from (made again only when one of those changes)
        List<(string text, bool done)> m_Tasks;
        (bool sewer, bool exitSeen, ObjectiveState job, bool gateOpen, bool fueled, bool runStart, int loc) m_TasksFrom;
        int m_TitleKey = int.MinValue, m_CountKey = int.MinValue;
        string m_CountText = "";
        int m_CostKey;
        readonly List<(float at, bool reached, bool target)> m_FuelTicks = new();
        UiPool<Image> m_TickPool;

        /// <summary>The fuel bar's ticks (<see cref="FuelBarRules"/>): ink where the fuel is short, faint once reached, the way
        /// the team is after a little taller.</summary>
        void ShowFuelTicks()
        {
            if (m_Hud.FuelTick == null) return;
            m_TickPool ??= new UiPool<Image>(m_Hud.FuelTick, m_Hud.FuelTick.transform.parent);
            m_TickPool.Begin();
            foreach (var (at, reached, target) in m_FuelTicks)
            {
                if (at >= 0.999f && !target) continue; // (the bar's end is its own mark)
                var tick = m_TickPool.Next();
                var rt = tick.rectTransform;
                rt.anchorMin = new Vector2(at, target ? -0.25f : 0f);
                rt.anchorMax = new Vector2(at, target ? 1.25f : 1f);
                var color = reached ? UiPalette.EtchFaint : UiPalette.Etch;
                if (tick.color != color) tick.color = color;
            }
            m_TickPool.End();
        }

        /// <summary>
        /// The task list on a sticky note under the house's card: in a house find the exit, then the main job; in the sewer
        /// open the way, fuel the car, choose a tunnel. Done tasks stay, ticked and faded (<see cref="ObjectiveRules.Tasks"/>).
        /// </summary>
        void ShowObjective(IRunView gm)
        {
            ShowErrand(gm);
            if (m_Hud.ObjectiveNote == null) return;
            var l = ActiveLevel.Layout;
            bool sewer = InTheSewer(gm);
            if (!sewer && (gm.Phase != RunPhase.Playing || l == null)) { Ui.Show(m_Hud.ObjectiveNote, false); return; }
            bool exitSeen = !sewer && Exploration != null && MapSketch.AnyRevealed(Exploration, 0,
                new Rect(l.ExitHatchPosition.x - 0.8f, l.ExitHatchPosition.z - 0.8f, 1.6f, 1.6f));
            var job = sewer ? default : gm.ObjectiveStage;
            bool gateOpen = gm.GateOpen, fueled = gm.QuotaMet, runStart = sewer && gm.Level.Index < 0;
            var from = m_TasksFrom;
            if (m_Tasks == null || from.sewer != sewer || from.exitSeen != exitSeen || !SameJob(from.job, job) || from.gateOpen != gateOpen
                || from.fueled != fueled || from.runStart != runStart || from.loc != Loc.Version)
            {
                m_TasksFrom = (sewer, exitSeen, job, gateOpen, fueled, runStart, Loc.Version);
                m_Tasks = ObjectiveRules.Tasks(sewer, exitSeen, job, gateOpen, fueled, runStart);
            }
            var tasks = m_Tasks;
            Ui.Show(m_Hud.ObjectiveNote, tasks.Count > 0);
            m_TaskRows.Begin();
            foreach (var (line, done) in tasks)
            {
                var row = m_TaskRows.Next();
                Ui.Show(row.Tick, done);
                Ui.Set(row.Label, line, done ? UiPalette.InkFaint : UiPalette.Pen);
            }
            m_TaskRows.End();
        }

        /// <summary>The chief's errand given or done: news, the cards come out with it.</summary>
        void FollowErrand(IRunView gm)
        {
            if (m_Hud.ErrandNote == null || m_Hud.ErrandRow == null || gm.Errand == m_ErrandShown) return;
            if (gm.Errand >= 0) (m_ErrandDone, m_ErrandShown, m_ErrandShownTarget) = (-1, gm.Errand, gm.ErrandTarget);
            else (m_ErrandDone, m_ErrandShown) = (m_ErrandShown, -1); // (its target stays for the ticked line)
            m_NewsUntil = Time.unscaledTime + TabPanelRules.NewsSeconds;
        }

        /// <summary>
        /// The camp chief's errand on its note under the tasks, wherever the team is, until it is done; given or done, the
        /// cards come out by themselves for a moment (done: the line ticked, then gone).
        /// </summary>
        void ShowErrand(IRunView gm)
        {
            if (m_Hud.ErrandNote == null || m_Hud.ErrandRow == null) return;
            bool flash = gm.Errand < 0 && m_ErrandDone >= 0 && Time.unscaledTime < m_NewsUntil;
            int building = gm.Errand >= 0 ? gm.Errand : flash ? m_ErrandDone : -1;
            int have = building < 0 ? 0 : Camp.Count((CampBuilding)building), target = gm.Errand >= 0 ? gm.ErrandTarget : m_ErrandShownTarget;
            string line = building < 0 ? null
                : m_ErrandText.Track(building, ((long)have << 32) | (uint)target) ? m_ErrandText.Keep(ObjectiveRules.Errand(building, have, target)) : m_ErrandText.Text;
            Ui.Show(m_Hud.ErrandNote, line != null);
            if (line == null) return;
            Ui.Show(m_Hud.ErrandRow.Tick, flash);
            Ui.Set(m_Hud.ErrandRow.Label, line, flash ? UiPalette.InkFaint : UiPalette.Pen);
        }

        static bool SameJob(in ObjectiveState a, in ObjectiveState b) => a.Kind == b.Kind && a.Found == b.Found && a.Solved == b.Solved
            && a.Locks == b.Locks && a.KeyHeld == b.KeyHeld && a.Done == b.Done;

        /// <summary>
        /// The local player is in the sewer: between houses, or under the house past the basement's gate (the basement the
        /// team arrives in still counts as the house: its tasks, its name).
        /// </summary>
        static bool InTheSewer(IRunView gm)
        {
            if (gm.Phase == RunPhase.Sewer) return true;
            var me = LocalPlayer;
            var l = ActiveLevel.Layout;
            if (me == null || l == null || TheSewer == null) return false;
            var at = me.transform.position;
            return at.y < LevelLayout.Underground && !Basement.Contains(l.Cellar, at + Vector3.up * 0.5f);
        }
    }
}
