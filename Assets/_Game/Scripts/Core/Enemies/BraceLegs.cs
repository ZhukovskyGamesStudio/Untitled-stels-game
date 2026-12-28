using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What a leg meets from <paramref name="from"/> along <paramref name="dir"/> within <paramref name="reach"/>: the place and the surface's normal.</summary>
    public delegate bool BraceProbe(Vector3 from, Vector3 dir, float reach, out Vector3 point, out Vector3 normal);

    /// <summary>
    /// Three legs propped between whatever is round them — the floor, the walls, the ceiling (pure; the listener,
    /// <see cref="TripodRig"/>). **The feet say where the body is** (the user 2026-12-28: a body that glides with its legs hurrying after it floats).
    /// Every foot is put down for a place of the body (<see cref="Foot.Rest"/>) and carries it there as it takes the weight: the crown is the
    /// middle of the loaded feet's places and moves by nothing else. So it goes in pulls: the foot left farthest behind gives up its weight and the body
    /// shifts onto the others; it swings round the body by the shorter side, the body waiting; it takes hold ahead, takes the weight, and the body is pulled on.
    /// What is wanted of the body only tells where the next foot goes. One foot is in the air at a time.
    /// </summary>
    public sealed class BraceLegs
    {
        public const int Count = 3;

        public struct Foot
        {
            /// <summary>Where it is now, and the normal of what it stands on (or goes to).</summary>
            public Vector3 At, Normal;
            /// <summary>It stands; otherwise it is on its way.</summary>
            public bool Holds;
            /// <summary>How much of its share of the body it carries, 0..1.</summary>
            public float Load;
            internal Vector3 Rest, RestUp;              // where it carries the crown, and the body's up there
            internal Vector3 Rest0, Rest0Up;            // the same of the hold it is about to go to
            internal Vector3 From, To;                  // of a step: from the crown to where it was; the place it goes to
            internal float T, Retry;
            internal float Sweep;                       // the side it swings round the body by: 1 or -1, as it turns about the up
        }

        public readonly Foot[] Feet = new Foot[Count];
        readonly float[] m_Sectors;                     // where each leg's own side is round the up axis, degrees

        /// <summary>Where the legs meet.</summary>
        public Vector3 Crown { get; private set; }
        /// <summary>The body's up: the legs are on the other side of it.</summary>
        public Vector3 Up { get; private set; } = Vector3.up;
        /// <summary>How far the body is from where it is wanted, metres — not turned over yet counts too (some of it always: it goes in pulls).</summary>
        public float Lag { get; private set; }
        /// <summary>A foot took hold in the last step: bit k — leg k.</summary>
        public int Landed { get; private set; }
        public bool Placed { get; private set; }
        /// <summary>It is on its way: its feet go by turns from behind to ahead.</summary>
        public bool Goes { get; private set; }

        Vector3 m_Speed, m_Ahead = Vector3.forward, m_Way = Vector3.forward;
        Vector3 m_LastRest, m_LastUp = Vector3.up;      // of the foot put down last (or going there)
        float m_Twist, m_Wait;                          // how the legs' sides are turned from m_Ahead; it looks for a hold again after this
        int m_Failed;                                   // so many times running it found no hold
        readonly Vector3[] m_Trail = new Vector3[16];   // where the body was wanted, every TrailStep metres; the newest at m_Trod
        int m_Trod;
        const float TrailStep = 0.2f;
        int m_Frees = -1;                               // the foot that gives up its weight to step

        public BraceLegs(float[] sectors) => m_Sectors = sectors;

        public int Holding
        {
            get
            {
                int n = 0;
                foreach (var f in Feet) n += f.Holds ? 1 : 0;
                return n;
            }
        }

        /// <summary>The robot waits for its legs: the share of its speed it goes on with, its body so far behind.</summary>
        public static float Pace(float lag) => Mathf.InverseLerp(1.1f, 0.6f, lag);

        void Begin(Vector3 crown, Vector3 up, Vector3 ahead)
        {
            (Crown, Up, m_Speed, m_Twist, m_Wait, Lag, Placed, m_Frees, Goes) = (crown, up, Vector3.zero, 0f, 0f, 0f, true, -1, false);
            (m_LastRest, m_LastUp) = (crown, up);
            for (int i = 0; i < m_Trail.Length; i++) m_Trail[i] = crown;
            m_Ahead = m_Way = Flat(ahead, up);
        }

        /// <summary>Put down where it is, all its feet at once (on spawning, or carried off somewhere).</summary>
        public void Place(Vector3 crown, Vector3 up, Vector3 ahead, BraceProbe probe, TripodSettings s)
        {
            Begin(crown, up, ahead);
            for (int k = 0; k < Count; k++) Feet[k] = new Foot { At = crown - up * 99f };
            for (int k = 0; k < Count; k++)
            {
                bool found = Find(k, crown, up, crown, up, 0f, probe, s, out var at, out var normal);
                Feet[k] = new Foot { At = found ? at : crown + Dir(Side(k), 35f) * TripodGait.Shortest, Normal = found ? normal : up, Holds = found, Load = found ? 1f : 0f, Rest = crown, RestUp = up, T = 1f };
            }
        }

        /// <summary>It gets up from where its feet lie: step by step, each foot raising it.</summary>
        public void Resume(Vector3 crown, Vector3 up, Vector3 ahead, Vector3[] feet)
        {
            Begin(crown, up, ahead);
            for (int k = 0; k < Count; k++) Feet[k] = new Foot { At = feet[k], Normal = Vector3.up, Holds = true, Load = 1f, Rest = crown, RestUp = up };
        }

        /// <summary>
        /// One frame: the crown is wanted at <paramref name="want"/> with its up <paramref name="up"/>, going on with
        /// <paramref name="velocity"/>. Its feet look for hold through <paramref name="probe"/>.
        /// </summary>
        public void Step(Vector3 want, Vector3 up, Vector3 ahead, Vector3 velocity, float dt, BraceProbe probe, TripodSettings s)
        {
            Landed = 0;
            if (dt <= 0f) return;
            if ((want - m_Trail[m_Trod]).sqrMagnitude > TrailStep * TrailStep) m_Trail[m_Trod = (m_Trod + 1) % m_Trail.Length] = want;
            var flat = Vector3.ProjectOnPlane(velocity, Up);
            Goes = flat.magnitude > (Goes ? 0.15f : 0.3f);
            m_Ahead = Flat(ahead, Up);
            m_Way = Goes ? Toward(Flat(m_Way, Up), flat.normalized, 300f * dt, Up) : Flat(m_Way, Up);
            Settle();
            // hurried, it steps quicker, but only so much: then the robot waits for its legs
            float quick = Mathf.Clamp(velocity.magnitude / s.ReferenceSpeed + Mathf.Max(0f, Lag - 0.45f) * 0.8f + Vector3.Angle(Up, up) / 150f, 0.85f, s.Quickest);
            float push = s.PushTime / quick, swing = s.StepTime / quick;

            for (int k = 0; k < Count; k++)
            {
                ref var f = ref Feet[k];
                if (!f.Holds) continue;
                f.Load = Mathf.MoveTowards(f.Load, k == m_Frees ? 0f : 1f, dt / push);
                if (k != m_Frees || f.Load > 0f) continue;
                (f.From, f.T, f.Holds, f.Rest, f.RestUp) = (f.At - Crown, 0f, false, f.Rest0, f.Rest0Up);
                m_Frees = -1;
            }
            Carry(want, up, dt, s);
            Lag = Vector3.Distance(Crown, want) + Vector3.Angle(Up, up) / 240f;
            Swing(dt, swing, probe, s);
            Choose(want, up, velocity, push + swing, dt, probe, s);
        }

        /// <summary>The body goes where its loaded feet have it.</summary>
        void Carry(Vector3 want, Vector3 up, float dt, TripodSettings s)
        {
            Vector3 at = Vector3.zero, over = up;
            float sum = 0f;
            foreach (var f in Feet)
            {
                if (!f.Holds || f.Load <= 0f) continue;
                float w = Mathf.SmoothStep(0f, 1f, f.Load);
                sum += w;
                at += f.Rest * w;
                over = sum == w ? f.RestUp : Toward(over, f.RestUp, Vector3.Angle(over, f.RestUp) * w / sum, m_Ahead);
            }
            at = sum > 0.01f ? at / sum - over * (s.Sway * (Count - sum)) : want;   // (on two legs it sinks a little, the third raises it)
            Up = Turned(over, TurnSpeed * dt);
            var (was, speedWas) = (Crown, m_Speed);
            var next = Vector3.SmoothDamp(Crown, at, ref m_Speed, s.Ease, 20f, dt);
            Crown = Held(next);
            if ((Crown - next).sqrMagnitude > 1e-8f) m_Speed = Vector3.Lerp(speedWas, (Crown - was) / dt, 0.5f);
        }

        /// <summary>The legs' own sides, as they stand now: a third of a turn between them, as near to their feet as may be.</summary>
        void Settle()
        {
            Vector3 sum = Vector3.zero, across = Vector3.Cross(Up, m_Ahead);
            for (int k = 0; k < Count; k++)
            {
                var to = Vector3.ProjectOnPlane(Feet[k].At - Crown, Up);
                if (to.magnitude > 0.15f) sum += About(to.normalized, Up, -m_Sectors[k]);
            }
            if (sum.magnitude > 0.3f) m_Twist = Mathf.Atan2(Vector3.Dot(sum, across), Vector3.Dot(sum, m_Ahead)) * Mathf.Rad2Deg;
        }

        /// <summary>It turns over no faster than this, degrees a second.</summary>
        const float TurnSpeed = 240f;

        /// <summary>The up turned to <paramref name="want"/> by no more than so much — and not on, while that would press a leg that holds into the body.</summary>
        Vector3 Turned(Vector3 want, float degrees)
        {
            var to = Toward(Up, want, degrees, Flat(m_Ahead, Up));
            foreach (var f in Feet)
            {
                if (!f.Holds) continue;
                float lean = Vector3.Angle(f.At - Crown, -to);
                if (lean > TripodGait.MaxLean + 6f && lean > Vector3.Angle(f.At - Crown, -Up)) return Up;
            }
            return to;
        }

        /// <summary>The nearest place to <paramref name="crown"/> that every foot that holds still reaches.</summary>
        Vector3 Held(Vector3 crown)
        {
            for (int round = 0; round < 12; round++)
            {
                bool moved = false;
                foreach (var f in Feet)
                {
                    if (!f.Holds) continue;
                    var to = crown - f.At;
                    float d = to.magnitude, fit = Mathf.Clamp(d, TripodGait.Shortest, TripodGait.Longest - 0.04f); // (a leg's hinge is a little off the crown)
                    if (d < 1e-3f || Mathf.Abs(fit - d) < 1e-4f) continue;
                    crown = f.At + to * (fit / d);
                    moved = true;
                }
                if (!moved) break;
            }
            return crown;
        }

        void Swing(float dt, float swing, BraceProbe probe, TripodSettings s)
        {
            for (int k = 0; k < Count; k++)
            {
                ref var f = ref Feet[k];
                if (f.Holds) continue;
                var goal = f.To - Crown;
                if (f.T >= 1f)
                {
                    // nothing to hold there (any more): it feels for another place, held out meanwhile
                    f.Retry -= dt;
                    if (f.Retry <= 0f)
                    {
                        f.Retry = 0.08f;
                        if (Find(k, Crown, Up, Crown, Up, 0f, probe, s, out f.To, out f.Normal)) (f.From, f.T, f.Rest, f.RestUp, f.Sweep) = (f.At - Crown, 0f, Crown, Up, SweepOf(k, f.To - Crown));
                    }
                    if (f.T >= 1f)
                    {
                        var from = f.At - Crown; // (round the body, never through it)
                        f.At = Crown + Toward(from.normalized, Dir(Side(k), 45f), 300f * dt, Up) * Mathf.Clamp(Mathf.MoveTowards(from.magnitude, TripodGait.Shortest, 4f * dt), TripodGait.Folded, TripodGait.Longest);
                        continue;
                    }
                    goal = f.To - Crown;
                }
                f.T = Mathf.Min(f.T + dt / swing, 1f);
                if (f.T >= 1f)
                {
                    float d = goal.magnitude;
                    if (d > TripodGait.Longest + 0.02f || d < TripodGait.Shortest - 0.06f) { f.Retry = 0f; continue; }
                    (f.At, f.Holds, f.Load) = (f.To, true, 0f);
                    Landed |= 1 << k;
                    continue;
                }
                // round the body, drawn in and off the surfaces, and out onto its place
                float t = Mathf.SmoothStep(0f, 1f, f.T), high = Mathf.Sin(f.T * Mathf.PI);
                var dir = Round(f.From.normalized, goal.normalized, f.Sweep, t);
                dir = (dir + Up * (s.Lift * high)).normalized;
                float length = Mathf.Lerp(f.From.magnitude, goal.magnitude, t) - 0.3f * high;
                if (probe(Crown, dir, TripodGait.Longest, out var at, out _)) length = Mathf.Min(length, Vector3.Distance(Crown, at) - 0.03f * Mathf.Min(1f, 10f * Mathf.Min(f.T, 1f - f.T)));
                f.At = Crown + dir * Mathf.Clamp(length, TripodGait.Folded, TripodGait.Longest);
            }
        }

        /// <summary>Part of the way round the body from one direction to another: a long way by the side chosen for this step (<see cref="SweepOf"/>).</summary>
        Vector3 Round(Vector3 from, Vector3 to, float sweep, float t)
        {
            Vector3 a = Vector3.ProjectOnPlane(from, Up), b = Vector3.ProjectOnPlane(to, Up);
            float angle = Vector3.Angle(from, to);
            if (angle < 60f || a.magnitude < 0.05f || b.magnitude < 0.05f) return Toward(from, to, angle * t, Up);
            float turn = Vector3.SignedAngle(a, b, Up);
            if (turn * sweep < 0f && Mathf.Abs(turn) >= 75f) turn += 360f * sweep;
            float lean = Mathf.Lerp(Vector3.Angle(from, -Up), Vector3.Angle(to, -Up), t);
            return Dir(About(a.normalized, Up, turn * t), lean);
        }

        /// <summary>A foot comes down this far to the side it was swung by, metres: the feet keep to two tracks.</summary>
        const float Track = 0.2f;
        /// <summary>A standing leg in the way is worth going round by so many degrees more.</summary>
        const float LegInTheWay = 70f;

        /// <summary>The side leg <paramref name="k"/> swings round by to come to <paramref name="to"/> (from the crown): the shorter one, unless the legs that stand are in its way there.</summary>
        float SweepOf(int k, Vector3 to)
        {
            Vector3 a = Vector3.ProjectOnPlane(Feet[k].At - Crown, Up), b = Vector3.ProjectOnPlane(to, Up);
            if (a.magnitude < 0.05f || b.magnitude < 0.05f) return 1f;
            float turn = Vector3.SignedAngle(a, b, Up), with = turn < 0f ? turn + 360f : turn, against = 360f - with; // (degrees to go by either side)
            float costWith = with, costAgainst = against;
            for (int o = 0; o < Count; o++)
            {
                var leg = Vector3.ProjectOnPlane(Feet[o].At - Crown, Up);
                if (o == k || !Feet[o].Holds || leg.magnitude < 0.15f) continue; // (one straight under the body is in nobody's way)
                float at = Vector3.SignedAngle(a, leg, Up);
                if (at < 0f) at += 360f;
                if (at < with) costWith += LegInTheWay;
                else costAgainst += LegInTheWay;
            }
            return costWith <= costAgainst ? 1f : -1f;
        }

        /// <summary>All three standing: does a foot go on, which one, and where will it carry the body.</summary>
        void Choose(Vector3 want, Vector3 up, Vector3 velocity, float takes, float dt, BraceProbe probe, TripodSettings s)
        {
            m_Wait -= dt;
            if (m_Frees >= 0 || m_Wait > 0f) return;
            foreach (var f in Feet)
                if (!f.Holds || f.Load < 0.35f) return; // (the last one has to bear first)
            int k = -1;
            var goal = want;
            if (Goes)
            {
                goal += velocity * takes + m_Way * (s.Stride * 0.85f); // (it carries the body only once the next one frees it: half a stride back)
                goal += m_Way * Mathf.Clamp(Vector3.Dot(want - Crown, m_Way) - 0.35f, 0f, 0.5f);
                if (Vector3.Distance(goal, m_LastRest) < s.Stride && Vector3.Angle(m_LastUp, up) < 35f) return;
                float most = float.MinValue;
                for (int i = 0; i < Count; i++)
                {
                    float behind = Vector3.Dot(Crown - Feet[i].At, m_Way) + Vector3.Angle(Feet[i].RestUp, up) / 90f;
                    if (behind > most) (k, most) = (i, behind);
                }
            }
            else
            {
                float most = 1f;
                for (int i = 0; i < Count; i++)
                {
                    var out_ = Vector3.ProjectOnPlane(Feet[i].At - Crown, Up);
                    float off = Vector3.ProjectOnPlane(Feet[i].Rest - want, up).magnitude / 0.3f + Mathf.Abs(Vector3.Dot(Feet[i].Rest - want, up)) / 0.08f + Vector3.Angle(Feet[i].RestUp, up) / 20f;
                    if (out_.magnitude > 0.2f) off = Mathf.Max(off, Vector3.Angle(out_, Side(i)) / 36f);
                    if (off > most) (k, most) = (i, off);
                }
                if (k < 0) return;
            }

            // where the body will hang as this foot comes down: on the other two
            Vector3 others = Vector3.zero, upThen = Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                if (i == k) continue;
                others += Feet[i].Rest / (Count - 1);
                upThen = upThen == Vector3.zero ? Feet[i].RestUp : Toward(upThen, Feet[i].RestUp, Vector3.Angle(upThen, Feet[i].RestUp) / 2f, m_Ahead);
            }
            var from = m_LastRest;
            goal = InSight(from, goal, want, probe);
            float turns = Vector3.Angle(m_LastUp, up);
            float sweep = SweepOf(k, m_Way);
            for (int tries = 0; tries < 8; tries++)
            {
                // as far as it can; a smaller turn, then a shorter way, where there is no hold for that
                float most = 65f - 15f * (tries % 4);
                if (tries % 4 > 0 && turns < most) continue;
                var over = Toward(m_LastUp, up, most, m_Ahead);
                var on = goal - from;
                on.y *= Mathf.Min(1f, most / Mathf.Max(turns, 1f)); // (it rises as it turns over)
                on = Vector3.ClampMagnitude(on, s.Stride * 1.12f) * (tries < 4 ? 1f : 0.45f);
                var rest = from + on;
                float far = Vector3.Distance(others, rest);
                if (far > 0.05f && probe(others, (rest - others) / far, far + 0.3f, out var wall, out _)) rest = others + (rest - others) / far * Mathf.Max(0f, Vector3.Distance(others, wall) - 0.3f);
                if (!Find(k, rest, over, others, upThen, sweep, probe, s, out var at, out var normal)) continue;
                ref var f = ref Feet[k];
                if (!Goes && (at - f.At).sqrMagnitude < 0.01f)
                {
                    (f.Rest, f.RestUp) = (rest, over);   // (it stands well already: it only carries the body elsewhere)
                    m_Wait = 0.1f;
                    return;
                }
                (f.To, f.Normal, f.Rest0, f.Rest0Up, f.Sweep) = (at, normal, rest, over, Goes ? sweep : SweepOf(k, at - Crown));
                (m_LastRest, m_LastUp, m_Frees, m_Failed) = (rest, over, k, 0);
                return;
            }
            m_Wait = 0.1f;
            m_Failed++;
        }

        /// <summary>
        /// Where it can go straight to from here: the goal, or — round a corner, over a doorstep — the newest place on the robot's own
        /// way that is seen from here (a body drawn straight after it hung in the corner).
        /// </summary>
        Vector3 InSight(Vector3 from, Vector3 goal, Vector3 want, BraceProbe probe)
        {
            if (Open(from, want, probe)) return goal;
            for (int i = 0; i < m_Trail.Length; i++)
            {
                var trod = m_Trail[(m_Trod - i + m_Trail.Length) % m_Trail.Length];
                if (Open(from, trod, probe)) return trod;
            }
            return goal;
        }

        /// <summary>Nothing between, for a body and not only for a line.</summary>
        static bool Open(Vector3 from, Vector3 to, BraceProbe probe)
        {
            var on = to - from;
            float far = on.magnitude;
            if (far < 0.05f) return true;
            on /= far;
            var aside = Vector3.Cross(on, Vector3.up);
            aside = aside.sqrMagnitude > 0.01f ? aside.normalized * 0.2f : Vector3.zero;
            return !probe(from, on, far, out _, out _) && !probe(from + aside, on, far, out _, out _) && !probe(from - aside, on, far, out _, out _);
        }

        /// <summary>The best hold for a leg that will carry the crown to <paramref name="rest"/> and comes down with it at <paramref name="crown"/>, its up <paramref name="upThen"/>, swung there by the side <paramref name="sweep"/>.</summary>
        bool Find(int k, Vector3 rest, Vector3 up, Vector3 crown, Vector3 upThen, float sweep, BraceProbe probe, TripodSettings s, out Vector3 at, out Vector3 normal)
        {
            (at, normal) = (default, up);
            float best = float.MinValue;
            Vector3 way = Flat(m_Way, up), across = Vector3.Cross(up, way), own = Goes ? across : Flat(Side(k), up);
            for (int turn = 0; turn < 360; turn += 30)
                foreach (float lean in s_Leans)
                {
                    var out_ = About(own, up, turn);
                    var dir = -up * Mathf.Cos(lean * Mathf.Deg2Rad) + out_ * Mathf.Sin(lean * Mathf.Deg2Rad);
                    if (!probe(rest, dir, TripodGait.Longest - 0.06f, out var p, out var n)) continue;
                    float d = Vector3.Distance(rest, p), far = Vector3.Distance(crown, p), grip = -Vector3.Dot(dir, n);
                    if (d < TripodGait.Shortest + 0.04f || far < TripodGait.Shortest || far > TripodGait.Longest - 0.06f || grip < 0.18f) continue;
                    float out0 = Vector3.Angle(p - crown, -upThen);
                    if (out0 > Mathf.Min(82f + 8f * m_Failed, 140f)) continue; // (into the recorder: only when it is stuck)
                    float score = 0.35f * grip - Mathf.Max(0f, out0 - TripodGait.MaxLean) / 12f;
                    var off = p - rest;
                    if (Goes)
                    {
                        // under where it will carry the body, on the side it is swung by; within its reach before and after
                        score -= 0.9f * Mathf.Abs(Vector3.Dot(off, way)) + 0.6f * Mathf.Abs(Vector3.Dot(off, across) + sweep * Track);
                        score -= 3f * Mathf.Max(0f, Vector3.Distance(p, rest + way * (s.Stride * 1.3f)) - TripodGait.Longest + 0.05f);
                    }
                    else score -= 0.4f * Mathf.Abs(turn > 180 ? 360 - turn : turn) / 55f + 0.9f * Mathf.Abs(lean - s.Stance) / 40f;
                    float other = 0f;
                    for (int o = 0; o < Count; o++)
                    {
                        if (o == k) continue;
                        score -= 1.5f * Mathf.Clamp01(1f - Vector3.Distance(p, Feet[o].At) / 0.7f);
                        other += (1f - Vector3.Dot(n, Feet[o].Normal)) * 0.5f;
                    }
                    score += s.Brace * other;                 // (propped against what the others are not)
                    if (score <= best || probe(crown, (p - crown) / far, far - 0.1f, out _, out _)) continue; // (nothing between)
                    (best, at, normal) = (score, p, n);
                }
            return best > float.MinValue;
        }

        static readonly float[] s_Leans = { 8f, 20f, 32f, 43f, 52f, 60f };

        /// <summary>The middle of a leg's own side, square to the up axis.</summary>
        Vector3 Side(int k) => About(m_Ahead, Up, m_Sectors[k] + m_Twist);

        /// <summary>Out to <paramref name="side"/>, <paramref name="lean"/> degrees from straight under the body.</summary>
        Vector3 Dir(Vector3 side, float lean) => -Up * Mathf.Cos(lean * Mathf.Deg2Rad) + side * Mathf.Sin(lean * Mathf.Deg2Rad);

        /// <summary>A vector turned about a unit axis, degrees (as Quaternion.AngleAxis).</summary>
        public static Vector3 About(Vector3 v, Vector3 axis, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(a);
            return v * cos + Vector3.Cross(axis, v) * Mathf.Sin(a) + axis * (Vector3.Dot(axis, v) * (1f - cos));
        }

        /// <summary>A unit vector turned to another by no more than so many degrees; straight opposite ones turn by way of <paramref name="by"/>.</summary>
        public static Vector3 Toward(Vector3 from, Vector3 to, float degrees, Vector3 by)
        {
            float angle = Vector3.Angle(from, to);
            if (angle <= degrees || angle < 0.01f) return to;
            var axis = Vector3.Cross(from, angle > 179f ? by : to);
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(from, Mathf.Abs(from.y) < 0.9f ? Vector3.up : Vector3.right);
            return About(from, axis.normalized, degrees);
        }

        static Vector3 Flat(Vector3 v, Vector3 up)
        {
            var flat = Vector3.ProjectOnPlane(v, up);
            return flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.ProjectOnPlane(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.forward, up).normalized;
        }
    }
}
