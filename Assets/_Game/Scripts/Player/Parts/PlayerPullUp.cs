using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player: up by the arms into the ducts (<see cref="PullUp"/>): under an open grate jump, press E as the hands come to
    /// its edge, and the body pulls itself in (see <see cref="PlayerController"/>). The owner moves it, every peer sees the
    /// pose (<see cref="BodyPose.PullUp"/>) and puts the hands on the same edge.
    /// </summary>
    public sealed class PlayerPullUp
    {
        readonly PlayerController m_Player;

        internal PlayerPullUp(PlayerController owner)
        {
            m_Player = owner;
        }

        /// <summary>Owner: on the way up now; nothing else moves the body.</summary>
        public bool Active { get; private set; }

        /// <summary>Owner: the hands still hold the edge (the pose everyone sees).</summary>
        internal bool Holds => Active && PullUp.HandsHold(m_T);

        /// <summary>Owner: what E does for a way up here (the HUD's hint).</summary>
        public PullUpOffer Offer { get; private set; }

        PullUpSpot m_Spot;
        float m_T, m_Eyes, m_AskedAt = -10f;
        Vector3 m_From, m_At;

        /// <summary>Owner, every frame after the motor: E at a way up in reach takes hold; once holding, the body goes up. <paramref name="free"/>: the keys are the body's own.</summary>
        internal void Update(bool free, float dt)
        {
            if (Active) { Step(dt); return; }
            Offer = PullUpOffer.None;
            if (!free || !m_Player.Free || m_Player.Ghost || m_Player.SeatIndex >= 0 || m_Player.FurnitureHit.Strikes) { m_AskedAt = -10f; return; }
            // (in the air E is for the edge; on the floor only when it is for nothing else)
            if (m_Player.Motor.Grounded && Elsewhere) { m_AskedAt = -10f; return; }
            Offer = PullUpSpot.At(m_Player.transform.position, m_Player.transform.forward, PlayerController.StandHeight, out var spot);
            if (Offer != PullUpOffer.None && (Controls.Pressed(GameAction.Interact) || (DevFlags.AutoInteract && Offer == PullUpOffer.Grab)))
            {
                m_AskedAt = Time.time;
                m_Player.UseActions.UseWaitRelease = true; // (this press is for the edge, not for what hangs or stands by it)
            }
            if (Offer != PullUpOffer.Grab || Time.time - m_AskedAt > PullUp.Early) return;
            Begin(spot);
        }

        /// <summary>Owner: E is the edge's now — pressed for it a moment ago, or the body on its way up: nothing else takes it.</summary>
        internal bool TakesE => Active || Time.time - m_AskedAt <= PullUp.Early;

        /// <summary>E is for something else here (as the last frame found it): a teammate, a robot, a lock, a safe, a terminal, a drawer, a thing to use.</summary>
        bool Elsewhere => m_Player.ReviveTarget != null || m_Player.HackTarget != null || m_Player.DoorTarget != null || m_Player.SafeTarget != null
            || m_Player.TerminalTarget != null || m_Player.StorageTarget != null || m_Player.UseTarget != null;

        void Begin(in PullUpSpot spot)
        {
            m_AskedAt = -10f;
            Offer = PullUpOffer.None;
            m_Spot = spot;
            m_From = m_At = m_Player.transform.position;
            m_Eyes = m_From.y + m_Player.Head.localPosition.y;
            m_T = 0f;
            Active = true;
            m_Player.Controller.enabled = false;
            Audio.Sfx.At(Audio.SoundBank.Any(Audio.Sfx.Bank?.LadderHand), spot.Edge, 0.8f, Audio.Sfx.Group.Footsteps);
            if (Tuning.Player.Noise.PullUpRadius > 0f) m_Player.Noise.EmitNoise(Tuning.Player.Noise.PullUpRadius);
        }

        void Step(float dt)
        {
            // taken off it: knocked down, netted, carried off, put somewhere else
            if (!m_Player.Free || m_Player.Ghost || m_Player.SeatIndex >= 0 || (m_Player.transform.position - m_At).sqrMagnitude > 0.25f) { LetGo(); return; }
            m_T = Mathf.Min(1f, m_T + dt / Mathf.Max(0.2f, Tuning.Player.Movement.PullUpTime));
            m_Player.Motor.Pulled = PullUp.Crouched(m_T);
            var flat = PullUp.Place(new Vector2(m_From.x, m_From.z), new Vector2(m_Spot.Rim.x, m_Spot.Rim.z), new Vector2(m_Spot.Into.x, m_Spot.Into.z), m_T);
            // the eyes go up in one heave; the feet are as far under them as the body is tall just now
            float eyes = PullUp.Eyes(m_Eyes, m_Spot.Into.y + HumanMath.CrouchEyes, m_T);
            float feet = Mathf.Min(m_Spot.Into.y, eyes - m_Player.Head.localPosition.y);
            feet = Mathf.Lerp(feet, m_Spot.Into.y, Mathf.InverseLerp(PullUp.Over - 0.1f, PullUp.Over, m_T)); // (over the edge before it goes aside)
            m_Player.transform.position = m_At = new Vector3(flat.x, feet, flat.y);
            if (m_T < 1f) return;
            Audio.Sfx.At(Audio.SoundBank.Any(Audio.Sfx.Bank?.LadderFoot), m_At, 0.7f, Audio.Sfx.Group.Footsteps);
            Stand();
        }

        /// <summary>In the way, on its floor, crouched.</summary>
        void Stand()
        {
            Active = false;
            m_Player.Motor.Pulled = false;
            m_Player.Motor.ResetMotion();
            m_Player.Motor.ForceCrouch();
            m_Player.Controller.enabled = !m_Player.Ghost && m_Player.SeatIndex < 0;
        }

        /// <summary>Let go on the way: already over the edge, it is in; else it drops back where it came from.</summary>
        void LetGo()
        {
            bool over = m_T >= PullUp.Over && (m_Player.transform.position - m_At).sqrMagnitude <= 0.25f;
            if (over) m_Player.transform.position = m_Spot.Into;
            Stand();
        }

        bool m_Shown;
        PullUpSpot m_ShownSpot;

        /// <summary>Every peer, every frame: the rig's hands on the edge while the body pulls itself up.</summary>
        internal void ShowHands(HumanRig rig)
        {
            bool now = m_Player.Pose == BodyPose.PullUp;
            if (now && !m_Shown)
                m_Shown = m_Player.IsOwner ? Active : PullUpSpot.At(m_Player.transform.position, m_Player.transform.forward, PlayerController.StandHeight, out m_ShownSpot) != PullUpOffer.None;
            else if (!now) m_Shown = false;
            if (m_Shown && m_Player.IsOwner) m_ShownSpot = m_Spot;
            if (m_Shown) rig.Edge.Hold(m_ShownSpot.Hand(true), m_ShownSpot.Hand(false), m_ShownSpot.Way);
            else rig.Edge.LetGo();
        }
    }
}
