using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The way up of a robot that is a tripod (the listener; server). The navmesh agent carries it over the floor plan as any
    /// robot; how high its body goes and to which side it lies (<see cref="BraceWay"/>) is picked here by what is ahead and
    /// replicated (<see cref="Detector.Anchor"/>: x — the side, y — the crown over the floor); every peer props its legs
    /// itself (<see cref="TripodRig"/>). Its strike is a swing of the microphone: the windup of its attack
    /// (<see cref="RobotTraits.Windup"/>, <see cref="TelegraphRules"/>).
    /// </summary>
    public sealed class RobotTripodGait
    {
        readonly RobotController m_Robot;

        internal RobotTripodGait(RobotController owner)
        {
            m_Robot = owner;
        }

        BraceWay m_Way;
        float m_NextLook;
        System.Func<BraceLane, int, bool> m_Clear;

        /// <summary>It looks ahead this often, seconds, and this far, metres (by steps).</summary>
        const float LookEvery = 0.15f, LookStep = 0.5f;
        const int LookSteps = 4;
        /// <summary>What its body takes: from its crown along its up, this thick, metres.</summary>
        const float BodyLong = 0.55f, BodyRadius = 0.3f;
        /// <summary>A wall this near is one to prop against.</summary>
        const float WallWithin = 1.5f;

        /// <summary>The solid house: no bodies, no loose things.</summary>
        internal const int HoldMask = LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.MovingMask;

        /// <summary>Server, on spawn: it stands on the floor.</summary>
        internal void BeginTripodServer()
        {
            if (m_Robot.Tripod == null) return;
            m_Way = new BraceWay(new System.Random(LevelRandom.Mix(LevelRandom.Seed, Salt.ListenerWay, (int)m_Robot.NetId)));
            Tell();
        }

        void Tell() => m_Robot.SetAnchor(new Vector3(m_Way.Aside, BraceWay.Height(m_Way.Lane), 0f));

        /// <summary>The share of its speed it goes on with: its legs carry its body, it waits for them (1 — any other robot).</summary>
        internal float Pace => m_Way != null && m_Robot.Tripod.Props is { Placed: true } legs ? BraceLegs.Pace(legs.Lag) : 1f;

        /// <summary>Server, every frame after the brain: it waits for its legs; now and then it looks where its body goes next.</summary>
        internal void UpdateTripodServer(float now)
        {
            if (m_Way == null) return;
            if (m_Robot.AskedSpeed > 0f) m_Robot.Agent.speed = m_Robot.AskedSpeed * Pace;
            if (now < m_NextLook) return;
            m_NextLook = now + LookEvery;
            var s = m_Robot.Traits.Tripod;
            var at = m_Robot.transform.position;
            bool goes = !m_Robot.Agent.isStopped && m_Robot.Agent.hasPath && m_Robot.Agent.remainingDistance > 0.4f;
            var prey = m_Robot.FocusClient != Detector.Nobody ? PlayerController.Find(m_Robot.FocusClient) : null;
            bool near = prey != null && (prey.transform.position - at).sqrMagnitude < s.NearPrey * s.NearPrey;
            m_Way.Look(now, goes, near, CeilingOver(at), WallBeside(at, m_Robot.transform.right), m_Clear ??= Clear, s);
            Tell();
        }

        /// <summary>There is a ceiling of a room's height over this place of the floor (none in a stairwell, a hall of two floors, outside).</summary>
        internal static bool CeilingOver(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * BraceWay.Height(BraceLane.Ceiling), Vector3.up, out var over, LevelMetrics.WallHeight, HoldMask, QueryTriggerInteraction.Ignore)
            && Mathf.Abs(over.point.y - at.y - LevelMetrics.WallHeight) < 0.25f;

        /// <summary>The side a wall is near on: 1 right, −1 left, 0 none.</summary>
        internal static int WallBeside(Vector3 at, Vector3 right)
        {
            var from = at + Vector3.up * BraceWay.Height(BraceLane.Wall);
            float Off(Vector3 dir) => Physics.Raycast(from, dir, out var hit, WallWithin, HoldMask, QueryTriggerInteraction.Ignore) ? hit.distance : WallWithin;
            float r = Off(right), l = Off(-right);
            return r >= WallWithin && l >= WallWithin ? 0 : r < l ? 1 : -1;
        }

        /// <summary>Nothing is in its body's way in a lane, here and for the next steps of its path.</summary>
        bool Clear(BraceLane lane, int aside) => Free(m_Robot.transform.position, m_Robot.Agent.steeringTarget, m_Robot.transform.forward, lane, aside);

        internal static bool Free(Vector3 at, Vector3 corner, Vector3 ahead, BraceLane lane, int aside)
        {
            float high = BraceWay.Height(lane);
            for (int i = 0; i <= LookSteps; i++)
            {
                var to = corner - at;
                to.y = 0f;
                var way = to.sqrMagnitude > 1e-4f ? to.normalized : ahead;
                var up = BraceWay.Up(high, Vector3.Cross(Vector3.up, way) * aside);
                var crown = at + Vector3.up * high;
                var root = lane == BraceLane.Ceiling ? crown - up * 0.35f : crown; // (its legs reach up: a lintel is in their way)
                if (!CeilingOver(at)) return false;          // (a hall, a stairwell ahead: it comes down before the ceiling ends)
                if (Physics.CheckCapsule(root, crown + up * BodyLong, BodyRadius, HoldMask, QueryTriggerInteraction.Ignore)) return false;
                if (to.magnitude <= LookStep) break;         // (round the corner it looks again as it gets there)
                at += way * LookStep;
            }
            return true;
        }
    }
}
