using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>A part of a body a net lies on: a capsule from <see cref="A"/> to <see cref="B"/>.</summary>
    public struct NetLimb
    {
        public Vector3 A, B;
        public float Radius;
    }

    /// <summary>A flat thing a net does not go through: the floor, a wall.</summary>
    public struct NetWall
    {
        public Vector3 Point, Normal;
    }

    /// <summary>
    /// The capture net as cloth of cords (pure: knots stepped by time, cords that hold but do not push). Thrown, its weights fly apart
    /// round the line to the target and pull it open; on a body the weights swing on round it and the net comes down over
    /// the head and hangs to the floor; thrown past, it flies on and falls. Every peer works it out for itself from the same
    /// throw: it only shows what the server decided.
    /// </summary>
    public sealed class NetSheet
    {
        /// <summary>One step, seconds (<see cref="Tick"/> makes as many as fit into a frame).</summary>
        public const float Step = 1f / 240f;
        const int Holds = 5, MostSteps = 12;
        const float Gravity = 9.8f;
        /// <summary>How easily a cord moves the knot in the middle and a weight, of one between (1): what much hangs on gives way last, so the cords do not stretch.</summary>
        const float MiddleShare = 0.2f, WeightShare = 0.5f;
        /// <summary>Half a cord's thickness and a hair: it lies on things, not in them, metres.</summary>
        const float Lift = 0.009f;
        /// <summary>Seconds the weights take round a caught body.</summary>
        const float WrapTime = 0.5f;
        /// <summary>So far from its middle the net is caught on a head and shoulders, metres.</summary>
        const float Caught = 0.65f;
        /// <summary>The net turns so far on its way, degrees; its weights fly this much ahead of its middle, metres.</summary>
        const float Turns = 100f, Ahead = 0.1f;
        /// <summary>No knot moved farther than this in this long: it lies still, metres, seconds.</summary>
        const float RestMove = 0.012f, RestAfter = 0.5f;
        /// <summary>How hard cloth and the floor hold a cord drawn along them (a share of what presses it on).</summary>
        const float OnBody = 0.7f, OnWall = 0.6f;

        readonly Vector3[] m_At, m_Was, m_Still;
        readonly float[] m_Share;           // how easily a cord moves the knot
        readonly bool[] m_Cut, m_Weight;
        readonly List<NetWall> m_Walls = new();
        Vector3 m_From, m_To, m_Right, m_Up, m_Along;
        float m_Flight = -1f, m_Time, m_Left, m_Wrap = -1f, m_Quiet;

        readonly int[] m_Held = { -1, -1 };
        readonly Vector3[] m_Hand = new Vector3[2];

        /// <summary>Where the knots are now, world space.</summary>
        public IReadOnlyList<Vector3> At => m_At;
        internal Vector3[] Knots => m_At;
        /// <summary>The cord was cut (the net torn open).</summary>
        public bool IsCut(int cord) => m_Cut[cord];
        /// <summary>It lies still: nothing to step until something moves it (<see cref="Stir"/>).</summary>
        public bool Resting { get; private set; }
        /// <summary>On its way to where it was thrown.</summary>
        public bool Flying => m_Flight >= 0f;
        public bool Torn { get; private set; }
        /// <summary>How long it has been moved, seconds.</summary>
        public float Age => m_Time;

        public NetSheet()
        {
            int n = NetPattern.Knots.Length;
            m_At = new Vector3[n];
            m_Was = new Vector3[n];
            m_Still = new Vector3[n];
            m_Share = new float[n];
            m_Cut = new bool[NetPattern.Cords.Length];
            m_Weight = new bool[n];
            for (int i = 0; i < n; i++) m_Share[i] = Mathf.Lerp(MiddleShare, 1f, ((Vector2)NetPattern.Knots[i]).magnitude * NetPattern.Mesh / NetPattern.Radius);
            foreach (int w in NetPattern.Weights) (m_Share[w], m_Weight[w]) = (WeightShare, true);
        }

        /// <summary>The floor and the walls round where it goes (one the net starts behind is no wall to it).</summary>
        public void Between(IEnumerable<NetWall> walls)
        {
            m_Walls.Clear();
            foreach (var w in walls)
                if (Vector3.Dot(m_From - w.Point, w.Normal) > 0f) m_Walls.Add(w);
        }

        /// <summary>Thrown from a muzzle at a point, there in <paramref name="flight"/> seconds (<see cref="NetThrow.Flight"/>).</summary>
        public void Throw(Vector3 from, Vector3 to, float flight)
        {
            m_From = from;
            m_To = to;
            m_Flight = Mathf.Max(flight, Step);
            Frame(to - from);
            for (int i = 0; i < m_At.Length; i++)
            {
                var k = NetPattern.Knots[i];
                m_At[i] = from + (m_Right * k.x + m_Up * k.y) * 0.004f;       // (a bundle as thick as the tube)
                m_Was[i] = m_At[i] - (to - from) / m_Flight * Step;
            }
            Begin();
        }

        /// <summary>Over a body at once, as it hangs after a while (someone who joined later sees it so).</summary>
        public void Hang(Vector3 feet, float height, Vector3 facing)
        {
            m_From = feet + Vector3.up * height;
            Frame(new Vector3(facing.x, 0f, facing.z));
            for (int i = 0; i < m_At.Length; i++) m_At[i] = m_Was[i] = Draped(i, feet, feet + Vector3.up * height);
            m_Flight = -1f;
            Begin();
            m_Wrap = WrapTime;
        }

        void Begin()
        {
            m_Time = m_Left = m_Quiet = 0f;
            m_Wrap = -1f;
            Resting = Torn = false;
            LetGo();
            System.Array.Clear(m_Cut, 0, m_Cut.Length);
        }

        void Frame(Vector3 along)
        {
            m_Along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward;
            m_Right = Vector3.Cross(Vector3.up, m_Along);
            m_Right = m_Right.sqrMagnitude > 1e-4f ? m_Right.normalized : Vector3.right;
            m_Up = Vector3.Cross(m_Along, m_Right);
        }

        /// <summary>It caught a body: its weights go round it.</summary>
        public void Catch()
        {
            if (Torn || m_Wrap >= 0f) return;
            m_Wrap = 0f;
            // (it ran into them: most of its speed is gone)
            for (int i = 0; i < m_At.Length; i++) m_Was[i] = Vector3.Lerp(m_At[i], m_Was[i], 0.25f);
            Stir();
        }

        /// <summary>Something moved under it or pulled at it.</summary>
        public void Stir()
        {
            Resting = false;
            m_Quiet = 0f;
        }

        /// <summary>A hand (0 or 1) has hold of the net and tears at it: the knot nearest to it goes with it until <see cref="LetGo"/>.</summary>
        public void Grab(int hand, Vector3 at)
        {
            if (m_Held[hand] < 0)
            {
                float nearest = float.MaxValue;
                for (int i = 0; i < m_At.Length; i++)
                {
                    float d = (m_At[i] - at).sqrMagnitude;
                    if (d < nearest && i != m_Held[1 - hand]) (nearest, m_Held[hand]) = (d, i);
                }
            }
            m_Hand[hand] = at;
            Stir();
        }

        public void LetGo() => m_Held[0] = m_Held[1] = -1;

        /// <summary>Torn open down the side that faces <paramref name="facing"/>, from the hem nearly to the middle, and thrown back off the shoulders.</summary>
        public void Tear(Vector3 facing)
        {
            if (Torn) return;
            Torn = true;
            LetGo();
            m_Flight = -1f;
            m_Wrap = -1f;
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
            // the mesh line whose hem hangs the most before them
            var best = Vector2Int.right;
            float most = float.MinValue;
            foreach (var axis in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
            {
                var sum = Vector3.zero;
                foreach (int h in NetPattern.Hem)
                    if (Vector2.Dot(axis, NetPattern.Knots[h]) * NetPattern.Mesh > NetPattern.Radius * 0.99f) sum += m_At[h] - m_At[NetPattern.Middle];
                float ahead = Vector3.Dot(sum, facing);
                if (ahead > most) (most, best) = (ahead, axis);
            }
            var across = new Vector2Int(-best.y, best.x);
            for (int c = 0; c < m_Cut.Length; c++)
            {
                Vector2 a = NetPattern.Knots[NetPattern.Cords[c].A], b = NetPattern.Knots[NetPattern.Cords[c].B];
                float sa = Vector2.Dot(a, across) - 0.5f, sb = Vector2.Dot(b, across) - 0.5f;
                if (sa * sb < 0f && Vector2.Dot((a + b) * 0.5f, best) > 0.5f) m_Cut[c] = true;
            }
            for (int i = 0; i < m_At.Length; i++)
            {
                float high = Mathf.Clamp01((m_At[i].y - m_At[NetPattern.Weights[0]].y) / 1.5f);
                m_Was[i] = m_At[i] - (-facing * (0.6f + 2.2f * high) + Vector3.up * (0.7f * high)) * Step;
            }
            Stir();
        }

        /// <summary>A frame: the steps that fit into it. <paramref name="limbs"/>: the body it lies on (none: null), standing at <paramref name="feet"/>.</summary>
        public void Tick(float dt, IReadOnlyList<NetLimb> limbs, Vector3 feet, float height)
        {
            if (Resting) return;
            m_Left = Mathf.Min(m_Left + dt, Step * MostSteps);
            for (; m_Left >= Step; m_Left -= Step) OneStep(limbs, feet, height);
        }

        void OneStep(IReadOnlyList<NetLimb> limbs, Vector3 feet, float height)
        {
            m_Time += Step;
            bool flying = m_Flight >= 0f;
            // in the air it sails and hardly falls (the throw was aimed so); after that the cords' rubbing takes the speed off it
            float keep = flying ? 0.9925f : m_Wrap >= 0f || Torn ? 0.9875f : 0.996f;
            var fall = Vector3.down * (flying ? 0f : Gravity * Step * Step);
            for (int i = 0; i < m_At.Length; i++)
            {
                var p = m_At[i];
                m_At[i] = p + (p - m_Was[i]) * keep + fall;
                m_Was[i] = p;
            }
            if (flying) Fly();
            if (!flying && m_Wrap >= 0f)
            {
                var crown = limbs != null && limbs.Count > 0 ? limbs[0].B + Vector3.up * limbs[0].Radius : feet + Vector3.up * height;
                if (m_Wrap < WrapTime) Wrap(feet, crown);
                else Hang(feet, crown);
            }
            for (int k = 0; k < Holds; k++)
            {
                for (int h = 0; h < m_Held.Length; h++)
                    if (m_Held[h] >= 0) m_At[m_Held[h]] = Vector3.Lerp(m_At[m_Held[h]], m_Hand[h], 0.12f); // (it comes to the hand, not at once)
                Hold(flying);
            }
            if (limbs != null && !flying && (m_Wrap < 0f || m_Wrap > WrapTime * 0.8f)) for (int l = 0; l < limbs.Count; l++) KeepOut(limbs[l]);
            foreach (var w in m_Walls) KeepOut(w);
            Rest();
        }

        /// <summary>On the way: the weights fly out on a widening ring that turns round the line of the throw, the cords drag the rest after them.</summary>
        void Fly()
        {
            float t = Mathf.Min(m_Time / m_Flight, 1f);
            float open = Mathf.Sin(Mathf.Min(t * 1.08f, 1f) * Mathf.PI * 0.5f);
            var middle = Vector3.Lerp(m_From, m_To, t) + m_Along * (Ahead * open);
            var turn = Quaternion.AngleAxis(Turns * (t - 1f), m_Along);       // (there it stands with its lines upright)
            foreach (int w in NetPattern.Weights)
            {
                var k = NetPattern.Knots[w];
                m_At[w] = middle + turn * (m_Right * k.x + m_Up * k.y) * (NetPattern.Mesh * 0.94f * open);
            }
            if (t >= 1f) m_Flight = -1f;
        }

        /// <summary>Round a body: every knot is drawn to where it will hang, the harder the longer, then let go to hang by itself.</summary>
        void Wrap(Vector3 feet, Vector3 crown)
        {
            float t = m_Wrap / WrapTime;
            m_Wrap += Step;
            float draw = 0.01f + 0.085f * t;
            for (int i = 0; i < m_At.Length; i++)
            {
                var to = Draped(i, feet, crown);
                var k = NetPattern.Knots[i];
                if (k.y > 0)
                {
                    // the upper half goes over the head, spread, and only then down behind them (never through the body)
                    var spread = crown + Vector3.up * 0.2f + (m_Right * k.x + Behind * k.y) * (NetPattern.Mesh * 0.95f);
                    to = Vector3.Lerp(spread, to, Mathf.SmoothStep(0f, 1f, t * 1.5f - 0.4f));
                }
                m_At[i] = Vector3.Lerp(m_At[i], to, draw);
            }
        }

        /// <summary>Away from who threw it, level: what was up in the air comes down on that side of the body.</summary>
        Vector3 Behind
        {
            get
            {
                var way = new Vector3(m_Along.x, 0f, m_Along.z);
                return way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.Cross(m_Right, Vector3.up);
            }
        }

        /// <summary>It has caught on hair, collar and shoulders: up there it goes with them and does not slide off, however they turn.</summary>
        void Hang(Vector3 feet, Vector3 crown)
        {
            for (int i = 0; i < m_At.Length; i++)
            {
                float far = ((Vector2)NetPattern.Knots[i]).magnitude * NetPattern.Mesh;
                if (far > Caught) continue;
                var by = (Draped(i, feet, crown) - m_At[i]) * (0.05f * (1f - far / Caught));
                m_At[i] += by;
                m_Was[i] += by * 0.8f;
            }
        }

        /// <summary>
        /// Where a knot hangs on a body: the sheet's middle on the crown, what was up in the air behind them, what was low
        /// before them; over the head, off the shoulders, down round the legs to the floor.
        /// </summary>
        Vector3 Draped(int knot, Vector3 feet, Vector3 crown)
        {
            var k = NetPattern.Knots[knot];
            var way = m_Right * k.x + Behind * k.y;
            float far = way.magnitude * NetPattern.Mesh;
            float height = crown.y - feet.y;
            if (far < 1e-4f) return crown + Vector3.up * 0.02f;
            way = way.normalized;
            float out_ = Out(far, height, out float down);
            // (from the head, wherever they lean it, down to round the feet)
            var at = Vector3.Lerp(new Vector3(crown.x, feet.y, crown.z), feet, down / Mathf.Max(height, 0.1f));
            return at + way * out_ + Vector3.up * Mathf.Max(height + 0.02f - down, Lift);
        }

        /// <summary>How far out and how far down a net hung on a person is, <paramref name="far"/> along it from the crown.</summary>
        static float Out(float far, float height, out float down)
        {
            const float head = 0.14f, slope = 0.34f;
            if (far < head) { down = 0.02f * far / head; return far; }
            float s = Mathf.Min(far - head, slope);
            down = 0.02f + s * 0.82f;
            float r = head + s * 0.55f;
            float left = far - head - s, drop = Mathf.Max(height - down, 0f), hang = Mathf.Min(left * 0.985f, drop);
            down += hang;
            return r - hang * 0.05f + (left * 0.985f - hang);                 // (what is left lies on the floor)
        }

        /// <summary>The cords hold: one longer than it was tied draws its knots together (in flight nothing draws a weight off its ring).</summary>
        void Hold(bool flying)
        {
            var cords = NetPattern.Cords;
            for (int c = 0; c < cords.Length; c++)
            {
                if (m_Cut[c]) continue;
                ref readonly var cord = ref cords[c];
                var d = m_At[cord.B] - m_At[cord.A];
                float sqr = d.sqrMagnitude;
                if (sqr <= cord.Length * cord.Length) continue;
                float wa = m_Share[cord.A], wb = m_Share[cord.B];
                if (flying) { if (m_Weight[cord.A]) wa = 0f; if (m_Weight[cord.B]) wb = 0f; }
                if (wa + wb <= 0f) continue;
                float long_ = Mathf.Sqrt(sqr);
                d *= (long_ - cord.Length) / (long_ * (wa + wb));
                m_At[cord.A] += d * wa;
                m_At[cord.B] -= d * wb;
            }
        }

        void KeepOut(in NetLimb limb)
        {
            var d = limb.B - limb.A;
            float len = d.sqrMagnitude, r = limb.Radius + Lift;
            var middle = (limb.A + limb.B) * 0.5f;
            float near = Mathf.Sqrt(len) * 0.5f + r;
            near = (near + NetPattern.Mesh) * (near + NetPattern.Mesh);
            for (int i = 0; i < m_At.Length; i++)
            {
                if ((m_At[i] - middle).sqrMagnitude > near || !Out(limb.A, d, len, r, m_At[i], out var push)) continue;
                m_At[i] += push;
                Rub(i, push, OnBody);
            }
            // a cord's middle too: a limb narrower than a mesh would cut through it
            var cords = NetPattern.Cords;
            for (int c = 0; c < cords.Length; c++)
            {
                if (m_Cut[c]) continue;
                var p = (m_At[cords[c].A] + m_At[cords[c].B]) * 0.5f;
                if ((p - middle).sqrMagnitude > near || !Out(limb.A, d, len, r, p, out var push)) continue;
                m_At[cords[c].A] += push;
                m_At[cords[c].B] += push;
            }
        }

        static bool Out(Vector3 a, Vector3 d, float len, float r, Vector3 p, out Vector3 push)
        {
            float t = len > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / len) : 0f;
            var off = p - (a + d * t);
            float sqr = off.sqrMagnitude;
            if (sqr >= r * r) { push = default; return false; }
            float far = Mathf.Sqrt(sqr);
            push = far > 1e-5f ? off * ((r - far) / far) : Vector3.up * r;
            return true;
        }

        void KeepOut(in NetWall wall)
        {
            for (int i = 0; i < m_At.Length; i++)
            {
                // (cords lie over one another: each knot a little higher or lower than the next)
                float own = Mathf.Repeat(i * 0.618034f, 1f), deep = Lift + own * 0.022f - Vector3.Dot(m_At[i] - wall.Point, wall.Normal);
                if (deep <= 0f) continue;
                float into = Vector3.Dot(m_Was[i] - m_At[i], wall.Normal);
                m_At[i] += wall.Normal * deep;
                Rub(i, wall.Normal * deep, OnWall);
                // thrown at a wall it comes off it, crumpled, and falls this side
                if (wall.Normal.y < 0.5f && into > 0.5f * Step) m_Was[i] -= wall.Normal * (into * (0.4f + 0.36f * Mathf.Sin(NetPattern.Knots[i].x * 0.9f) * Mathf.Cos(NetPattern.Knots[i].y * 0.7f)));
            }
        }

        /// <summary>Pushed out of a thing it no longer goes into it, and what presses it on holds it from sliding.</summary>
        void Rub(int i, Vector3 push, float hold)
        {
            float deep = push.magnitude;
            if (deep < 1e-7f) return;
            var normal = push / deep;
            var way = m_At[i] - m_Was[i];
            float off = Vector3.Dot(way, normal);
            var along = way - normal * off;
            float far = along.magnitude;
            along = far <= deep * hold ? Vector3.zero : along * (1f - deep * hold / far);
            m_Was[i] = m_At[i] - along - normal * Mathf.Clamp(off, 0f, deep * 0.2f);
        }

        void Rest()
        {
            m_Quiet += Step;
            if (m_Quiet < RestAfter) return;
            m_Quiet = 0f;
            float most = 0f;
            for (int i = 0; i < m_At.Length; i++)
            {
                most = Mathf.Max(most, (m_At[i] - m_Still[i]).sqrMagnitude);
                m_Still[i] = m_At[i];
            }
            if (most > RestMove * RestMove || Flying) return;
            Resting = true;
            System.Array.Copy(m_At, m_Was, m_At.Length);
        }
    }
}
