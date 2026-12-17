using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>Where the ceiling motion sensor is in its sequence (replicated as the detector's variant).</summary>
    public enum MotionPhase : byte
    {
        /// <summary>Nothing moves: the heads look out over the room.</summary>
        Idle,
        /// <summary>Something big moves: every head turns to it, the suspicion fills.</summary>
        Tracking,
        /// <summary>The motion stopped: the heads keep looking at where it was for a few seconds, then go back.</summary>
        Holding,
        /// <summary>The suspicion filled: «Motion detected, scanning» — it looks at the source for the scan time.</summary>
        Scanning,
        /// <summary>The scan found a player: «Intruders detected!» and the alarm.</summary>
        Intruder,
        /// <summary>The scan found nothing — the player got out of its sight: «Scan complete. No intruders», the heads go back.</summary>
        Clear,
        /// <summary>The scan found one of the house's robots: «Scan complete. Authorised unit», the heads go back.</summary>
        Verified,
    }

    /// <summary>What the component does on a tick of <see cref="MotionWatch"/>.</summary>
    public enum MotionAct : byte { None, Announce, Alarm, AllClear }

    /// <summary>A big thing moving in the sensor's view this tick: a player or a robot.</summary>
    public struct MotionSighting
    {
        /// <summary>The player's client id or the robot's network id.</summary>
        public ulong Id;
        public bool Player;
        public Vector3 At;
        /// <summary>Suspicion a second it adds while it moves (the sensor's rate × speed, distance and how much is seen).</summary>
        public float Rate;
    }

    /// <summary>
    /// The ceiling motion sensor's sequence (pure, unit tested). Motion of a big thing turns all its heads to it and fills
    /// the suspicion; when the motion stops the heads hold on that spot for <see cref="MotionWatchSettings.HoldTime"/>, then
    /// go back. A full meter announces a scan; <see cref="MotionWatchSettings.ScanTime"/> later the verdict: a player still in
    /// its sight is an intruder (alarm), a robot is verified and a player who got out of sight is all clear (each said aloud), and a robot it cleared is
    /// not scanned again for <see cref="MotionWatchSettings.TrustTime"/>.
    /// </summary>
    public sealed class MotionWatch
    {
        readonly MotionWatchSettings m_S;
        readonly List<(ulong id, float until)> m_Trusted = new();

        public MotionWatch(MotionWatchSettings s = null) => m_S = s ?? new MotionWatchSettings();

        public MotionPhase Phase { get; private set; }
        /// <summary>Suspicion 0..1.</summary>
        public float Value { get; private set; }
        /// <summary>What it looks at (valid while <see cref="HasSource"/>).</summary>
        public ulong Source { get; private set; }
        public bool SourceIsPlayer { get; private set; }
        public Vector3 SourceAt { get; private set; }
        public bool HasSource => Phase != MotionPhase.Idle;
        float m_PhaseAt;

        /// <summary>A robot it cleared a moment ago: its motion does not count.</summary>
        public bool Trusts(ulong robot, float now)
        {
            foreach (var (id, until) in m_Trusted) if (id == robot && now < until) return true;
            return false;
        }

        /// <summary>
        /// One tick. <paramref name="seen"/> is the strongest motion in view (null: nothing moves; trusted robots already left
        /// out). <paramref name="sourceVisible"/> says whether the thing it is scanning or alarmed at is still in its sight
        /// (any speed), and <paramref name="sourceAt"/> where it is now.
        /// </summary>
        public MotionAct Tick(float now, float dt, MotionSighting? seen, bool sourceVisible, Vector3 sourceAt, float forgetRate)
        {
            for (int i = m_Trusted.Count - 1; i >= 0; i--)
                if (now >= m_Trusted[i].until) m_Trusted.RemoveAt(i);
            switch (Phase)
            {
                case MotionPhase.Scanning:
                    if (sourceVisible) SourceAt = sourceAt;
                    if (now - m_PhaseAt < m_S.ScanTime) return MotionAct.None;
                    if (SourceIsPlayer && sourceVisible) { Enter(MotionPhase.Intruder, now); Value = 1f; return MotionAct.Alarm; }
                    if (!SourceIsPlayer) m_Trusted.Add((Source, now + m_S.TrustTime));
                    Enter(SourceIsPlayer ? MotionPhase.Clear : MotionPhase.Verified, now);
                    Value = 0f;
                    return MotionAct.AllClear;
                case MotionPhase.Intruder:
                    if (sourceVisible) SourceAt = sourceAt;
                    if (now - m_PhaseAt < m_S.IntruderTime) return MotionAct.None;
                    Enter(MotionPhase.Idle, now);
                    Value = 0f;
                    return MotionAct.None;
                case MotionPhase.Clear or MotionPhase.Verified:
                    if (now - m_PhaseAt < m_S.ClearTime) return MotionAct.None;
                    Enter(MotionPhase.Idle, now);
                    break; // and look at what moves now
            }
            if (seen is { } s)
            {
                if (Phase != MotionPhase.Tracking || s.Id != Source || s.Player != SourceIsPlayer)
                {
                    // a new source (the component offers the strongest motion, a player's before any robot's); what was
                    // filled for a player does not carry over to a robot (a patrol walking in must not scan off the player's suspicion)
                    if (SourceIsPlayer && !s.Player && Phase != MotionPhase.Idle) Value = 0f;
                    Source = s.Id;
                    SourceIsPlayer = s.Player;
                }
                SourceAt = s.At;
                if (Phase != MotionPhase.Tracking) Enter(MotionPhase.Tracking, now);
                Value = Mathf.Min(1f, Value + s.Rate * dt);
                if (Value < 1f) return MotionAct.None;
                Enter(MotionPhase.Scanning, now);
                return MotionAct.Announce;
            }
            Value = Mathf.Max(0f, Value - forgetRate * dt);
            if (Phase == MotionPhase.Tracking) Enter(MotionPhase.Holding, now);
            else if (Phase == MotionPhase.Holding && now - m_PhaseAt >= m_S.HoldTime) Enter(MotionPhase.Idle, now);
            return MotionAct.None;
        }

        /// <summary>Something else made it sure at once (a voice it heard to the end): scan that player now.</summary>
        public MotionAct Alert(ulong player, Vector3 at, float now)
        {
            if (Phase is MotionPhase.Scanning or MotionPhase.Intruder) return MotionAct.None;
            Source = player;
            SourceIsPlayer = true;
            SourceAt = at;
            Value = 1f;
            Enter(MotionPhase.Scanning, now);
            return MotionAct.Announce;
        }

        /// <summary>Hacked: forget everything.</summary>
        public void Clear()
        {
            Phase = MotionPhase.Idle;
            Value = 0f;
            m_Trusted.Clear();
        }

        void Enter(MotionPhase phase, float now)
        {
            Phase = phase;
            m_PhaseAt = now;
        }

        /// <summary>0 calm, 1 noticing, 2 detected — the status colour (a scan counts as noticing until its verdict).</summary>
        public byte AlertLevel => Phase switch
        {
            MotionPhase.Intruder => 2,
            MotionPhase.Scanning => 1,
            MotionPhase.Tracking or MotionPhase.Holding => Value > SuspicionMeter.NoticedAt ? (byte)1 : (byte)0,
            _ => 0,
        };

        /// <summary>The suspicion shown over it for the player it watches (just short of full while it scans).</summary>
        public float Awareness => Phase switch
        {
            MotionPhase.Intruder => 1f,
            MotionPhase.Scanning => 0.99f,
            MotionPhase.Clear or MotionPhase.Verified => 0f,
            _ => Mathf.Clamp01(Value),
        };
    }

    /// <summary>The motion sensor's timings (its profile, SensorMotionConfig).</summary>
    [System.Serializable]
    public class MotionWatchSettings
    {
        [Tooltip("Seconds the heads keep looking at where the motion stopped before they go back.")]
        [SerializeField] internal float HoldTime = 3f;
        [Tooltip("Seconds it scans after «Motion detected, scanning» before it decides: longer than that line, with time left to get out of its sight.")]
        [SerializeField] internal float ScanTime = 4f;
        [Tooltip("Seconds it stays alarmed at the intruder (its heads on them) before it watches again.")]
        [SerializeField] internal float IntruderTime = 6f;
        [Tooltip("Seconds it rests after an all-clear before it looks at motion again.")]
        [SerializeField] internal float ClearTime = 1.5f;
        [Tooltip("Seconds a robot it cleared is not scanned again (a patrol walking through does not set it off every time).")]
        [SerializeField] internal float TrustTime = 30f;
    }
}
