using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Every peer's sewer location: the sewer between houses built when the run is there and flooded when it ends there, a house's own sewer built on from its basement's gate a piece of a frame at a time, and moved down out of the way the moment the car drives off.
    /// </summary>
    public sealed class GameSewerScene
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        readonly GameManager m_Game;

        internal GameSewerScene(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Every peer: build the sewer when the run is there, take it away when a house starts, flood it when the run ends there.</summary>
        internal void SyncLocation()
        {
            // on the drive the sewer stays as it is (the next house goes up meanwhile; UpdateDrive takes it away behind the car)
            if (m_Game.DriveUntil > 0 && m_Game.SewerSite != null && m_Game.Phase is RunPhase.Sewer or RunPhase.Playing) { if (m_Game.Phase == RunPhase.Playing && ActiveLevel.Layout == null) m_Game.Arrivals.BuildLocal(); return; }
            // a new run after the water rose (or another run's sewer): built afresh, dry
            if (m_Game.Phase == RunPhase.Sewer && m_Game.SewerSite != null && (m_Game.SewerSite.Flooded || m_SewerFor != (m_Game.Level.RunSeed, m_Game.Level.Index))) LeaveSewerLocal();
            if (m_Game.Phase == RunPhase.Sewer && m_Game.SewerSite == null) EnterSewerLocal();
            else if (m_Game.Phase == RunPhase.Playing)
            {
                // The new house and the phase arrive as separate updates: the house may have been built (and taken
                // away by the sewer) before the phase said "playing" — then it is built again now.
                if (m_Game.SewerSite != null && !IsHouseSewer(m_Game.SewerSite)) LeaveSewerLocal(); // (this house's own stays: EnsureHouseSewer)
                if (ActiveLevel.Layout == null) m_Game.Arrivals.BuildLocal();
            }
            else if (m_Game.Phase == RunPhase.Failed && m_Game.SewerSite != null) m_Game.SewerSite.Flood();
        }

        void EnterSewerLocal()
        {
            m_Game.Arrivals.DropLocalBuild(); // (a house and the phase come apart: this one goes up once the phase says so)
            ActiveLevel.Clear();
            m_Game.BuiltSeed = 0;
            m_Game.Exploration = null;
            m_Game.Pings.Clear();
            if (m_Game.Art.Sewer == null) { Debug.LogError("[Game] LevelArt has no sewer"); return; }
            m_Game.SewerSite = Object.Instantiate(m_Game.Art.Sewer, SewerLocation.Origin, Quaternion.identity).GetComponent<SewerLocation>();
            m_Game.SewerSite.Build(SewerPlan.Make(m_Game.Level.RunSeed, m_Game.Level.Index));
            m_SewerFor = (m_Game.Level.RunSeed, m_Game.Level.Index);
            GameManager.ApplyAtmosphere();
            VisualStyles.Dress(m_Game.SewerSite.gameObject);
            Debug.Log("[Game] In the sewer");
        }

        internal void LeaveSewerLocal()
        {
            if (m_SewerBuild != null) m_Game.StopCoroutine(m_SewerBuild);
            m_SewerBuild = null;
            if (m_Game.SewerSite != null) Object.Destroy(m_Game.SewerSite.gameObject);
            m_Game.SewerSite = null;
            m_SewerShifted = false;
        }

        Coroutine m_SewerBuild;

        /// <summary>The house's sewer went down out of the way on the drive (<see cref="ShiftSewerForDrive"/>).</summary>
        bool m_SewerShifted;

        /// <summary>This house's own sewer (under it, of its depth), not the one between houses or another house's.</summary>
        bool IsHouseSewer(SewerLocation sewer) => sewer != null && sewer.UnderHouse && m_SewerFor == (m_Game.Level.RunSeed, m_Game.Level.Index);

        /// <summary>
        /// Every peer, a house standing (not on the drive): its sewer goes on from the basement's gate under it — the descent
        /// from the exit hatch, the hall, the tunnels on — built a piece of a frame at a time; the basement's own gate and
        /// the stretch past it give way to it. Another house's sewer (left from the drive) goes first.
        /// </summary>
        internal void EnsureHouseSewer()
        {
            if (m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || m_Game.Moves.Moving || m_Game.Art == null || m_Game.Art.Sewer == null) return;
            var l = ActiveLevel.Layout;
            if (l == null || !ActiveLevel.Ready || l.Seed != m_Game.Level.Seed) return;
            if (m_Game.SewerSite != null)
            {
                if (IsHouseSewer(m_Game.SewerSite)) return;
                LeaveSewerLocal();
            }
            var frame = l.Cellar;
            var exit = frame.ToLocal(l.ExitHatchPosition); // (the passage to its shaft: SewerPlan.Passage)
            var plan = SewerPlan.Make(m_Game.Level.RunSeed, m_Game.Level.Index, new Vector2(exit.x, exit.z));
            var at = frame.ToWorld(new Vector3(Basement.GateX - plan.GateX, 0f, 0f)); // its gate where the basement's stands
            m_Game.SewerSite = Object.Instantiate(m_Game.Art.Sewer, at, frame.Rotation).GetComponent<SewerLocation>();
            m_Game.SewerSite.MarkUnderHouse(); // (before any frame passes: nobody takes it for the sewer between houses)
            m_SewerFor = (m_Game.Level.RunSeed, m_Game.Level.Index);
            m_SewerShifted = false;
            m_SewerBuild = m_Game.StartCoroutine(BuildHouseSewer(m_Game.SewerSite, plan));
        }

        IEnumerator BuildHouseSewer(SewerLocation sewer, SewerPlan plan)
        {
            var steps = sewer.BuildSteps(plan).GetEnumerator();
            while (FrameBudget.Run(steps)) yield return null;
            if (sewer == null) yield break;
            VisualStyles.Dress(sewer.gameObject);
            // the basement's stand-in gate and the stretch past it (built with the house) give way to the sewer's own
            var root = ActiveLevel.Root;
            if (root != null)
                foreach (Transform piece in root.transform)
                    if (piece.name == "BasementGate" || piece.name == "BasementFarCap" || piece.name.StartsWith("BasementBeyond", System.StringComparison.Ordinal))
                        piece.gameObject.SetActive(false);
            m_SewerBuild = null;
        }

        /// <summary>
        /// Every peer, the moment the car drives off: the house's sewer (the car in its tunnel, the team in the car) goes down
        /// deep under the house in one frame, as the sewer between houses always stood (<see cref="SewerLocation.Origin"/>):
        /// the next house goes up where this one stands, its basement and sewer with it. Everything in it moves together —
        /// the car's drive is worked out in its tunnel's frame — so nothing changes on screen; a body on foot down here
        /// (lying, left behind) moves with it.
        /// </summary>
        internal void ShiftSewerForDrive()
        {
            if (m_SewerShifted || m_Game.SewerSite == null || !m_Game.SewerSite.UnderHouse || m_Game.DriveUntil <= 0) return;
            m_SewerShifted = true;
            var delta = new Vector3(0f, SewerLocation.Origin.y - m_Game.SewerSite.transform.position.y, 0f);
            var me = LocalPlayer;
            bool carry = me != null && me.SeatIndex < 0 && me.transform.position.y < LevelLayout.Underground;
            m_Game.SewerSite.transform.position += delta;
            Physics.SyncTransforms();
            if (carry) me.Placement.TeleportOwner(me.transform.position + delta, me.transform.rotation);
        }

        (int seed, int depth) m_SewerFor;
    }
}
