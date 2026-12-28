using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The owner's holds of E — lifting a downed teammate, hacking a robot or a device, working a locked door — and the server's check of a finished one.
    /// </summary>
    public sealed class PlayerHolds
    {
        static readonly Unity.Profiling.ProfilerMarker s_PcIHackTarget = new("PC.I.HackTarget");
        static readonly Unity.Profiling.ProfilerMarker s_PcIDoorTarget = new("PC.I.DoorTarget");
        // what it takes from the run (null with no game)
        static GameHacks Hacks => Run.Hacks;
        static bool InRun => Run.Active;
        static GameStats Stats => Run.Stats;

        readonly PlayerController m_Player;

        internal PlayerHolds(PlayerController owner)
        {
            m_Player = owner;
        }

        readonly HoldProgress<Detector> m_HackHeld = new();

        readonly HoldProgress<AutoDoor> m_DoorHeld = new();

        /// <summary>Revive: hold E next to a downed teammate (looking at them).</summary>
        internal void UpdateRevive(bool holdE)
        {
            m_Player.ReviveTarget = null;
            foreach (var p in PlayerController.All)
            {
                if (p == m_Player || !p.CanBeFreed) continue;
                var at = p.transform.position;
                if (m_Player.View is { } view && !view.At(at, at + Vector3.up * 0.5f, 0.7f)) continue; // looking at them
                if ((at - m_Player.transform.position).magnitude <= m_Player.Interaction.ReviveDistance) { m_Player.ReviveTarget = p; break; }
            }
            if (m_Player.ReviveTarget != null && holdE)
            {
                m_Player.ReviveProgress += m_Player.Loadout.WorkDt;
                if (m_Player.ReviveProgress >= m_Player.Captivity.FreeTimeOf(m_Player.ReviveTarget))
                {
                    m_Player.Link.SendRevive(m_Player.ReviveTarget);
                    m_Player.ReviveProgress = 0;
                }
            }
            else m_Player.ReviveProgress = 0;
        }

        /// <summary>
        /// Hack: hold E next to a device, or behind a robot that is not chasing you. Walking away keeps the progress on that
        /// machine: coming back goes on from there.
        /// </summary>
        internal void UpdateHack(bool holdE)
        {
            var pcIHackTargetMark = s_PcIHackTarget.Auto();
            m_Player.HackTarget = m_Player.ReviveTarget == null ? m_Player.Terminals.FindHackTarget() : null;
            pcIHackTargetMark.Dispose();
            // the upgraded screwdriver (once per house): a robot or a device is taken apart instead of hacked — off for good,
            // no hack slot, its innards fall out (a hack is the keyboard's: two slots, three with the upgraded one)
            m_Player.Unscrewing = m_Player.HackTarget != null && !m_Player.TakesCargo && m_Player.CraftedGear.CanUnscrew(m_Player.m_Inventory);
            // (a hack needs the keyboard in the hand; taking a device apart needs only the screwdriver)
            if (m_Player.HackTarget != null && !m_Player.HackNeedsKeyboard && holdE && m_HackHeld.Hold(m_Player.HackTarget, m_Player.Loadout.WorkDt, m_Player.HackHoldTime))
            {
                if (m_Player.Unscrewing) m_Player.Link.SendGear(GearAction.Unscrew, m_Player.HackTarget, m_Player.HackTarget.Position);
                else m_Player.Link.SendHack(m_Player.HackTarget);
            }
            m_Player.HackProgress = m_HackHeld.Of(m_Player.HackTarget);
        }

        /// <summary>A locked door: hold E next to it to hack the lock (when nothing more urgent is in reach).</summary>
        internal void UpdateDoorHack(bool holdE)
        {
            var pcIDoorTargetMark = s_PcIDoorTarget.Auto();
            m_Player.DoorTarget = m_Player.ReviveTarget == null && m_Player.HackTarget == null ? AutoDoor.LockedNear(m_Player.transform.position, AutoDoor.HackReach, m_Player.View) ?? m_Player.UseActions.StorageDoorAtTerminal() : null;
            pcIDoorTargetMark.Dispose();
            if (m_Player.DoorTarget != null && holdE && m_DoorHeld.Hold(m_Player.DoorTarget, m_Player.Loadout.WorkDt, m_Player.Interaction.DoorHackTime))
            {
                m_Player.UseActions.Use(UseKind.DoorLock, m_Player.DoorTarget.Index);
            }
            m_Player.DoorProgress = m_DoorHeld.Of(m_Player.DoorTarget);
        }

        /// <summary>Server: the owner finished holding E over a downed teammate.</summary>
        public void OnReviveRequest(PlayerController other)
        {
            if (m_Player.Downed || other == null || !other.CanBeFreed) return; // (not off a robot's back: stop the robot first)
            if ((other.transform.position - m_Player.transform.position).magnitude > m_Player.Interaction.ReviveDistance + 1f) return;
            other.Captivity.FreeServer();
            Stats?.NoteServer(m_Player, StatKind.Revives);
        }

        /// <summary>Server: the owner finished holding E at a robot / device.</summary>
        public void OnHackRequest(IHackable target)
        {
            if (m_Player.Downed || target == null || !target.CanBeHackedFrom(m_Player.transform.position, m_Player.HackReach + 0.5f) || !target.ReachableFrom(m_Player.Hands)) return;
            // a worker with something in its bed: the thing is simply taken (no hack, no keyboard); it drives on
            if (target is Enemies.RobotController { GivesCargo: true } worker) { worker.TakeCargoServer(m_Player); return; }
            // every robot and sensor needs the keyboard in the hand (terminals hack for anyone); without it, a robot that
            // carries something is only searched: it drops it
            if (target is Enemies.Detector && !m_Player.CanHackByHand)
            {
                if (target is Enemies.RobotController robot && robot.Cargo >= 0) robot.SearchServer();
                return;
            }
            if (target is Enemies.Detector d && InRun) { Hacks.TeamHackServer(d); Stats.NoteHackServer(m_Player); }
            else target.HackServer(m_Player.Interaction.HackDuration);
        }
    }
}
