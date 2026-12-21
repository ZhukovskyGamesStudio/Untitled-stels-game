using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The ceiling motion sensor: hangs in the middle of a room, four snake-like heads with motion cameras, each on a thick
    /// flexible neck from the hub (<see cref="MotionNeck"/>, bent along <see cref="NeckCurve"/>), its eyes coloured by its
    /// phase (<see cref="SecurityPalette.ForMotion"/>). Motion of a big thing — a
    /// player or one of the house's robots — turns every head to it and fills its suspicion; when the motion stops the heads
    /// hold on the spot a few seconds, then go back. A full meter: «Motion detected, scanning» and a few seconds' scan — a player still
    /// in its sight is «Intruders detected!» and the alarm, a robot is all clear (<see cref="MotionWatch"/> decides; its phase
    /// is replicated as the variant, what it looks at as the anchor, so every peer turns the heads and hears the lines).
    /// Sneaking slowly (crouched) or freezing beats it, and so does getting out of its sight while it scans.
    /// </summary>
    public class MotionSensor : SecurityDevice
    {
        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("MotionSensor.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        [Tooltip("Tuning (MotionSensorProfile): empty on the shell, its definition's (DeviceParts) once put together.")]
        [SerializeField] internal MotionSensorProfile Profile;
        protected override DeviceProfile Device => Profile;
        [Tooltip("Where its lines come from: a voice of its own at its body, with the house between it and the player.")]
        [SerializeField] internal Audio.RobotMouth Mouth;

        /// <summary>The four head pivots and their necks: the body's (<see cref="MotionSensorRig"/>), once put together.</summary>
        internal Transform[] Heads = new Transform[0];
        internal MotionNeck[] Necks = new MotionNeck[0];

        protected override void UseBehaviour(DeviceProfile behaviour)
        {
            Profile = behaviour as MotionSensorProfile;
            if (Profile == null) Debug.LogError($"[MotionSensor] {name}: its definition's behaviour is a {behaviour.GetType().Name}, not a MotionSensorProfile", this);
        }

        protected override void UseBody(DeviceBody body)
        {
            var rig = body.GetComponent<MotionSensorRig>();
            if (rig == null) return;
            Heads = rig.Heads;
            Necks = rig.Necks;
        }

        protected override Color IdleColor => SecurityPalette.Motion; // purple: not a camera
        /// <summary>Its eyes say where it is in its sequence: calm, following a motion, scanning, alarm.</summary>
        protected override Color StatusColor => SecurityPalette.ForMotion(Phase);

        /// <summary>Its eyes look out from just under the hub.</summary>
        const float EyeDrop = 0.25f;
        /// <summary>The anchor is sent again once what it looks at moved this far, metres.</summary>
        const float AnchorStep = 0.2f;
        /// <summary>It knows where the robots this much beyond its range stand too, metres: one that comes into range has a speed already.</summary>
        const float AroundMargin = 2f;
        /// <summary>A hacked head hangs this far down, degrees.</summary>
        const float HackedPitch = 75f;
        /// <summary>While it scans the heads twitch side to side by this much, degrees, this often a second.</summary>
        const float ScanTwitch = 4f, ScanTwitchRate = 7f;

        MotionWatch m_Watch;
        Dictionary<Detector, Vector3> m_Last = new(), m_Now = new(); // where those near it stood a tick ago, and stand now
        Quaternion[] m_RestLook;
        Vector3[] m_HeadRest;
        /// <summary>Each neck segment at rest: where it sat, and the rest curve's point and direction at its place.</summary>
        Vector3[][] m_SegRest, m_CurveRest, m_TangentRest;
        MotionPhase m_Shown;

        public static bool Triggers(float speed, float threshold) => speed > threshold;

        Vector3 Eye => transform.position + Vector3.down * EyeDrop;

        /// <summary>Its view: the cone straight down from the heads, in its phase's colour — violet at rest. It has no light of its own: no spot is as wide, and a narrower one lay on the floor as a zone that was not there.</summary>
        public override bool Field(out FieldView field)
        {
            field = default;
            if (IsHacked || Profile == null) return false;
            field = FieldView.Cone(Eye, Vector3.down, Profile.ViewDown, Profile.Range, StatusColor);
            return true;
        }
        public override bool IsScanning => !IsHacked && Phase == MotionPhase.Scanning;
        MotionPhase Phase => Variant < 0 ? MotionPhase.Idle : (MotionPhase)Variant;

        protected override void OnDeviceSpawned()
        {
            m_Watch = new MotionWatch(Profile.Watch);
            m_RestLook = new Quaternion[Heads.Length];
            for (int i = 0; i < Heads.Length; i++)
            {
                // where the head looks at rest: along its neck's end (a head may be turned off the line from the hub), else straight out
                var out_ = Heads[i] == null ? Vector3.forward
                    : i < Necks.Length && Necks[i] != null && Necks[i].EndDirection.sqrMagnitude > 1e-6f ? Vector3.ProjectOnPlane(Necks[i].EndDirection, Vector3.up)
                    : Vector3.ProjectOnPlane(Heads[i].localPosition, Vector3.up);
                m_RestLook[i] = Quaternion.LookRotation(out_.sqrMagnitude > 1e-6f ? out_.normalized : Vector3.forward);
            }
            m_HeadRest = new Vector3[Heads.Length];
            for (int i = 0; i < Heads.Length; i++) m_HeadRest[i] = Heads[i] != null ? Heads[i].localPosition : Vector3.zero;
            // the necks as built (the heads still at rest): later they move by how far the curve moved from this one
            int n = Mathf.Min(Necks.Length, Heads.Length);
            m_SegRest = new Vector3[n][];
            m_CurveRest = new Vector3[n][];
            m_TangentRest = new Vector3[n][];
            for (int i = 0; i < n; i++)
            {
                var neck = Necks[i];
                int k = neck != null ? Mathf.Min(neck.Segments.Length, neck.At.Length) : 0;
                m_SegRest[i] = new Vector3[k];
                m_CurveRest[i] = new Vector3[k];
                m_TangentRest[i] = new Vector3[k];
                if (k == 0 || Heads[i] == null) continue;
                var (p3, t3) = NeckEnd(i, m_HeadRest[i], Quaternion.identity);
                for (int j = 0; j < k; j++)
                {
                    m_SegRest[i][j] = neck.Segments[j] != null ? neck.Segments[j].localPosition : Vector3.zero;
                    m_CurveRest[i][j] = NeckCurve.Point(neck.Start, neck.StartDirection, p3, t3, neck.At[j]);
                    m_TangentRest[i][j] = NeckCurve.Tangent(neck.Start, neck.StartDirection, p3, t3, neck.At[j]);
                }
            }
            m_Shown = Phase;
        }

        /// <summary>Where neck <paramref name="i"/> meets its head and its direction there, for the head at this local pose (the sensor's space).</summary>
        (Vector3 at, Vector3 direction) NeckEnd(int i, Vector3 headPos, Quaternion headRot) =>
            (headPos + headRot * Necks[i].End, headRot * Necks[i].EndDirection);

        /// <summary>Every peer: each neck bent from the hub to where its head is now (its segments moved and turned as the curve did).</summary>
        void PoseNecks()
        {
            for (int i = 0; i < m_SegRest.Length; i++)
            {
                var neck = Necks[i];
                var head = Heads[i];
                if (neck == null || head == null || m_SegRest[i].Length == 0) continue;
                var (p3, t3) = NeckEnd(i, head.localPosition, head.localRotation);
                for (int j = 0; j < m_SegRest[i].Length; j++)
                {
                    var seg = neck.Segments[j];
                    if (seg == null) continue;
                    var p = NeckCurve.Point(neck.Start, neck.StartDirection, p3, t3, neck.At[j]);
                    var tangent = NeckCurve.Tangent(neck.Start, neck.StartDirection, p3, t3, neck.At[j]);
                    seg.localPosition = m_SegRest[i][j] + (p - m_CurveRest[i][j]);
                    seg.localRotation = Quaternion.FromToRotation(m_TangentRest[i][j], tangent);
                }
            }
        }

        protected override byte AlertNow(float now) => m_Watch != null ? m_Watch.AlertLevel : (byte)0;
        protected override float AwarenessNow(float now) => m_Watch != null ? m_Watch.Awareness : 0f;

        /// <summary>A voice its microphone heard to the end (only with <see cref="DeviceProfile.Hearing"/> set): it scans that player.</summary>
        protected override void OnDetected(IIntruder p) => m_Watch?.Alert(p.ClientId, Perception.AimPoint(p, 0.6f), Time.time);

        protected override void OnHackedServer()
        {
            base.OnHackedServer();
            m_Watch?.Clear();
            m_Last.Clear(); // (back on, a robot's step is measured afresh, not from where it was before the hack)
            SetVariant((sbyte)MotionPhase.Idle);
            SetAnchor(NoAnchor);
            SetSuspect(null);
        }

        // ------------------------------------------------------------------ server: what moves, and the sequence

        protected override void TickServer()
        {
            float now = Time.time, dt = Time.deltaTime;
            var eye = Eye;
            var vision = Tuning.Perception.Vision;
            var vibration = Tuning.Perception.Vibration;

            // a player's motion first: any moving player is looked at before any robot
            MotionSighting? best = null;
            foreach (var p in PlayerController.All)
            {
                if (p.IsDown || !Triggers(p.GroundSpeed, Profile.SpeedThreshold)) continue;
                if (!Perception.Look(eye, Vector3.down, p, Profile.Range, Profile.ViewDown, vision, out var g)) continue;
                float rate = SensorMath.MotionRate(Profile.DetectionRate, p.GroundSpeed, g.Distance, Profile.Range, g.Exposure, vibration, vision);
                if (rate > 0f && (best == null || rate > best.Value.Rate))
                    best = new MotionSighting { Id = p.ClientId, Player = true, At = Perception.AimPoint(p, 0.6f), Rate = rate };
            }
            var robot = MovingRobot(eye, now, dt, vibration, vision);
            if (best == null) best = robot;

            bool visible = false;
            var at = m_Watch.SourceAt;
            if (m_Watch.Phase is MotionPhase.Scanning or MotionPhase.Intruder) visible = SourceInSight(eye, vision, out at);

            var act = m_Watch.Tick(now, dt, best, visible, at, Profile.ForgetRate);
            if (act == MotionAct.Alarm) RaiseAlarm(m_Watch.SourceAt);

            SetVariant((sbyte)m_Watch.Phase);
            if (!m_Watch.HasSource) SetAnchor(NoAnchor);
            else if (!HasAnchor || (Anchor - m_Watch.SourceAt).sqrMagnitude > AnchorStep * AnchorStep) SetAnchor(m_Watch.SourceAt);
            SetSuspect(m_Watch.HasSource && m_Watch.SourceIsPlayer ? PlayerController.Find(m_Watch.Source) : null);
        }

        /// <summary>
        /// Server: the house robot moving most in its view (speed from where each was a tick ago), one it cleared a moment
        /// ago left out. Walls, slabs and shut doors hide them; furniture does not (a robot is big).
        /// </summary>
        MotionSighting? MovingRobot(Vector3 eye, float now, float dt, VibrationSettings vibration, VisionSettings vision)
        {
            MotionSighting? best = null;
            m_Now.Clear();
            foreach (var d in Around(eye, Profile.Range + AroundMargin))
            {
                if (d == this || d is MotionSensor) continue;
                var pos = d.transform.position;
                bool known = m_Last.TryGetValue(d, out var last);
                m_Now[d] = pos;
                if (!known || dt <= 0f || d.IsHacked || m_Watch.Trusts(d.NetId, now)) continue;
                var step = pos - last;
                step.y = 0f;
                float speed = step.magnitude / dt;
                if (!Triggers(speed, Profile.SpeedThreshold)) continue;
                var aim = d.Position;
                var to = aim - eye;
                float distance = to.magnitude;
                if (distance > Profile.Range || Vector3.Angle(Vector3.down, to) > Profile.ViewDown / 2f || Perception.WallBetween(eye, aim, Perception.SightMask)) continue;
                float rate = SensorMath.MotionRate(Profile.DetectionRate, speed, distance, Profile.Range, 1f, vibration, vision);
                if (rate > 0f && (best == null || rate > best.Value.Rate))
                    best = new MotionSighting { Id = d.NetId, Player = false, At = aim, Rate = rate };
            }
            (m_Last, m_Now) = (m_Now, m_Last);
            return best;
        }

        /// <summary>Server: whether what it scans (or is alarmed at) is still in its sight, at any speed, and where it is.</summary>
        bool SourceInSight(Vector3 eye, VisionSettings vision, out Vector3 at)
        {
            at = m_Watch.SourceAt;
            if (m_Watch.SourceIsPlayer)
            {
                var p = PlayerController.Find(m_Watch.Source);
                if (p == null || p.IsDown || !Perception.Look(eye, Vector3.down, p, Profile.Range, Profile.ViewDown, vision, out _)) return false;
                at = Perception.AimPoint(p, 0.6f);
                return true;
            }
            var robot = Find(m_Watch.Source);
            if (robot == null) return false;
            var aim = robot.Position;
            if ((aim - eye).sqrMagnitude > Profile.Range * Profile.Range || Perception.WallBetween(eye, aim, Perception.SightMask)) return false;
            at = aim;
            return true;
        }

        // ------------------------------------------------------------------ every peer: the heads and the voice

        protected override void TickLocal() => TurnHeads(Time.deltaTime);

        /// <summary>The heads and necks this much later, and the line for a new phase (the stand's pictures take their own step).</summary>
        internal void TurnHeads(float dt)
        {
            var phase = Phase;
            if (phase != m_Shown)
            {
                var line = MotionSensorVoice.LineOf(m_Shown, phase);
                m_Shown = phase;
                if (line != null && !IsHacked) Say(line);
            }
            if (m_RestLook == null) return;
            bool looks = !IsHacked && phase is not (MotionPhase.Idle or MotionPhase.Clear or MotionPhase.Verified) && HasAnchor;
            float t = Session.ServerTimeF + NetId % 7 * 0.9f;
            float sway = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.5f, Profile.RestSwayPeriod)) * Profile.RestSway;
            float twitch = phase == MotionPhase.Scanning ? Mathf.Sin(t * Mathf.PI * 2f * ScanTwitchRate) * ScanTwitch : 0f;
            float step = Profile.TurnSpeed * dt;
            float reach = Profile.HeadReach * 4f * dt; // (a head leans over in about a quarter of a second)
            for (int i = 0; i < Heads.Length; i++)
            {
                var head = Heads[i];
                if (head == null) continue;
                var rest = m_RestLook[i];
                // the head leans a little toward what it looks at; at rest it bobs as if breathing, each in its own beat
                var lean = Vector3.up * (Mathf.Sin((t + i * 0.7f) * Mathf.PI * 2f / Mathf.Max(0.5f, Profile.HeadBobPeriod)) * Profile.HeadBob);
                if (IsHacked) lean = Vector3.down * Profile.HeadReach;
                else if (looks) lean = transform.InverseTransformDirection(Anchor - head.position).normalized * Profile.HeadReach;
                head.localPosition = Vector3.MoveTowards(head.localPosition, m_HeadRest[i] + lean, reach);
                Quaternion goal;
                if (IsHacked) goal = rest * Quaternion.Euler(HackedPitch, 0f, 0f) * Quaternion.Inverse(rest);
                else if (looks)
                {
                    var dir = transform.InverseTransformDirection(Anchor - head.position);
                    if (dir.sqrMagnitude < 1e-6f) dir = Vector3.down;
                    dir = MotionHeads.WithinReach(rest * Vector3.forward, dir, Profile.MaxTurn); // (a head on the far side turns part way: its neck would cross it)
                    var look = Quaternion.LookRotation(dir.normalized, Mathf.Abs(dir.normalized.y) > 0.98f ? rest * Vector3.forward : Vector3.up);
                    goal = look * Quaternion.Euler(0f, twitch, 0f) * Quaternion.Inverse(rest);
                }
                else goal = rest * Quaternion.Euler(Profile.RestPitch, sway + (i % 2 == 0 ? 0f : -2f * sway), 0f) * Quaternion.Inverse(rest);
                head.localRotation = Quaternion.RotateTowards(head.localRotation, goal, step);
            }
            if (m_SegRest != null) PoseNecks();
        }

        /// <summary>Says a line aloud from the sensor, in the game's language (its sound set's clips).</summary>
        void Say(string key)
        {
            var sounds = Sounds;
            if (sounds == null) return;
            // (a line not recorded in the game's language: the other language's, rather than silence)
            var clip = sounds.Line(MotionSensorVoice.ClipName(key, Loc.Language))
                ?? sounds.Line(MotionSensorVoice.ClipName(key, Loc.Language == Language.Ru ? Language.En : Language.Ru));
            Stealth.Audio.Sfx.Line(Mouth, clip);
        }
    }
}
