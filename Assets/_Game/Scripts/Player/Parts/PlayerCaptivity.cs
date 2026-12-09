using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// Knocked out and held: a player that lies does not get up alone — a servant carries them to the prison, a renegade
    /// to its own place (a spider's cocoon), a teammate brings them round with E (<see cref="CaptiveRules"/>). The server
    /// owns the state; the owner keeps the body where it is held (dragged behind a robot, in the place).
    /// </summary>
    public sealed class PlayerCaptivity
    {
        readonly PlayerController m_Player;

        internal PlayerCaptivity(PlayerController owner)
        {
            m_Player = owner;
        }

        internal CaptiveSettings CaptiveTuning = new();

        /// <summary>How far the cocoon's point hangs under the held body's soles, metres for a person of the model's height.</summary>
        const float CocoonBelowSoles = 0.1f;

        /// <summary>How much wider the net is pulled with each heave of a struggling player (a share of its size).</summary>
        const float NetStretch = 0.12f;

        /// <summary>Every peer: the cocoon and the net show while the player is in them.</summary>
        internal void ShowHeld()
        {
            bool cocoon = m_Player.Captive == CaptiveKind.Cocoon, net = m_Player.Netted && !m_Player.Downed;
            if (m_Player.CocoonView != null && m_Player.CocoonView.activeSelf != cocoon)
            {
                m_Player.CocoonView.SetActive(cocoon);
                // the cocoon is made round a person of the model's height: as tall as this one, and a little lower than the soles
                // (its point is under the drooping toes, its top over the head)
                float tall = m_Player.BodyView.Rig != null ? m_Player.BodyView.Rig.transform.localScale.y : 1f;
                m_Player.CocoonView.transform.localScale = Vector3.one * tall;
                m_Player.CocoonView.transform.localPosition = Vector3.down * (CocoonBelowSoles * tall);
            }
            if (m_Player.NetView != null && m_Player.NetView.activeSelf != net) m_Player.NetView.SetActive(net);
            if (m_Player.NetView != null && net)
            {
                // torn at: the net stretches across with each pull of the hands (the same clock as the body's struggle)
                float pull = m_Player.Pose == BodyPose.Struggle ? HumanMath.StrugglePull(Time.time) : 0f;
                m_Player.NetView.transform.localScale = new Vector3(1f + NetStretch * pull, 1f - NetStretch * 0.5f * pull, 1f + NetStretch * 0.5f * pull);
            }
        }

        /// <summary>Every peer: the rig is dragged by the robot's hand while a robot has the body (<see cref="DragRules"/>).</summary>
        internal void DragRig()
        {
            var robot = m_Player.Dragger;
            if (robot == null) { m_Player.BodyView.Rig.LetGoOfDrag(); return; }
            // the robot's own hand, where it has one to reach with (RobotAnimator.HoldAnkle), else the point by its side
            if (m_DraggerArmOf != robot) { m_DraggerArmOf = robot; m_DraggerArm = robot.GetComponent<RobotAnimator>(); }
            var grip = m_DraggerArm != null ? m_DraggerArm.HoldAnkle(robot.Traits.DragGrip)
                : DragRules.Grip(robot.transform.position, robot.transform.rotation, robot.Traits.DragGrip);
            m_Player.BodyView.Rig.DragBy(grip, robot.transform);
        }

        RobotController m_DraggerArmOf;

        RobotAnimator m_DraggerArm;

        /// <summary>
        /// Owner: held, the body stays where it is held — where the drag has it while a robot drags it by the ankle (so
        /// that, dropped, it lies where it was), at the spot in a place; the motor does not run. True while held.
        /// </summary>
        internal bool HoldCaptive()
        {
            if (!CaptiveRules.Held(m_Player.Captive)) return false;
            var at = m_Player.CaptiveSpot;
            if (m_Player.Captive == CaptiveKind.Carried)
            {
                var robot = m_Player.Captor;
                if (robot == null) return true; // (not spawned here yet: stay put)
                at = m_Player.BodyView.Rig != null && m_Player.BodyView.Rig.Dragged ? m_Player.BodyView.Rig.DragFloor : PlayerController.DragPoint(robot);
            }
            m_Player.Controller.enabled = false; // (no step-up, no pushing out of the robot's capsule)
            m_Player.transform.position = at;
            m_Player.Controller.enabled = true;
            return true;
        }

        internal void ClearCaptivityServer()
        {
            m_Player.Captive = CaptiveKind.None;
            m_Player.CaptorId = 0;
            m_Player.Fetcher = null;
            m_Player.DownedBy = DownCause.Self;
        }
    }
}
