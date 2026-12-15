using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A hand closed round a steering wheel's rim (pure, tested): the rim as a ring with an oval section, how the hand lies
    /// on it — the rim across the palm, the fingers over its outer edge, the forearm straight behind — and how far each
    /// joint of a finger bends before its skin meets the rim, so no finger goes through it whatever the hand's size.
    /// </summary>
    public readonly struct RimGrip
    {
        /// <summary>The ring's middle, its axis (from the wheel's face to the driver, a unit), its centre line's radius.</summary>
        readonly Vector3 m_Hub, m_Axis;
        readonly float m_Radius;
        /// <summary>Half the section, across (from the hub out) and along the axis.</summary>
        readonly Vector2 m_Half;

        public RimGrip(Vector3 hub, Vector3 axis, float radius, Vector2 half)
        {
            m_Hub = hub;
            m_Axis = axis.normalized;
            m_Radius = radius;
            m_Half = half;
        }

        /// <summary>How far a point is off the rim's surface (negative: inside it), close to it exact enough for a finger.</summary>
        public float Off(Vector3 p)
        {
            var d = p - m_Hub;
            float along = Vector3.Dot(d, m_Axis);
            float across = (d - m_Axis * along).magnitude - m_Radius;
            // (an oval's distance by its gradient: exact on the surface, a little short far from it)
            float a = across / m_Half.x, b = along / m_Half.y;
            float k = Mathf.Sqrt(a * a + b * b);
            if (k < 1e-4f) return -Mathf.Min(m_Half.x, m_Half.y);
            float a2 = a / m_Half.x, b2 = b / m_Half.y;
            return k * (k - 1f) / Mathf.Sqrt(a2 * a2 + b2 * b2);
        }

        /// <summary>The way out of the rim at a point: square to its surface.</summary>
        public Vector3 Out(Vector3 p)
        {
            const float E = 0.0005f;
            var g = new Vector3(Off(p + Vector3.right * E) - Off(p - Vector3.right * E), Off(p + Vector3.up * E) - Off(p - Vector3.up * E), Off(p + Vector3.forward * E) - Off(p - Vector3.forward * E));
            return g.sqrMagnitude > 1e-12f ? g.normalized : m_Axis;
        }

        /// <summary>
        /// The turn about a finger's root (<paramref name="chain"/>[0]) that lifts its deepest point out of the rim, the least
        /// (none: nothing of it is nearer than <paramref name="skin"/>).
        /// </summary>
        public Quaternion Lift(Vector3[] chain, float skin)
        {
            float least = 0f;
            var deepest = Vector3.zero;
            for (int j = 0; j < 3; j++)
                for (int i = 1; i <= Points; i++)
                {
                    var p = Vector3.Lerp(chain[j], chain[j + 1], i / (float)Points);
                    float off = Off(p) - skin;
                    if (off < least) { least = off; deepest = p; }
                }
            if (least >= 0f) return Quaternion.identity;
            var arm = deepest - chain[0];
            var way = Vector3.ProjectOnPlane(Out(deepest), arm.normalized);
            if (way.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.FromToRotation(arm, arm + way.normalized * -least);
        }

        /// <summary>The least and the most the hand leans out over the rim, degrees: 0 — the palm to the hub, 90 — the palm pressed on the wheel's face.</summary>
        public const float LeanLeast = 15f, LeanMost = 55f;

        /// <summary>
        /// Which way the hand lies on the rim at <paramref name="at"/>: the fingers (<paramref name="along"/>) ahead over the
        /// outer edge and the palm facing the hub and ahead, leaning as the arm comes from <paramref name="elbow"/>.
        /// </summary>
        public void Lie(Vector3 at, Vector3 elbow, out Vector3 along, out Vector3 palm)
        {
            var outward = Vector3.ProjectOnPlane(at - m_Hub, m_Axis).normalized;
            var ahead = -m_Axis;
            var arm = at - elbow;
            float lean = Mathf.Atan2(Vector3.Dot(arm, outward), Mathf.Max(1e-4f, Vector3.Dot(arm, ahead))) * Mathf.Rad2Deg;
            float r = Mathf.Clamp(lean, LeanLeast, LeanMost) * Mathf.Deg2Rad;
            along = ahead * Mathf.Cos(r) + outward * Mathf.Sin(r);
            palm = ahead * Mathf.Sin(r) - outward * Mathf.Cos(r);
        }

        /// <summary>The rim's half thickness the way <paramref name="dir"/> goes through its section at <paramref name="at"/>.</summary>
        public float Half(Vector3 at, Vector3 dir)
        {
            var outward = Vector3.ProjectOnPlane(at - m_Hub, m_Axis).normalized;
            float a = Vector3.Dot(dir, outward) * m_Half.x, b = Vector3.Dot(dir, m_Axis) * m_Half.y;
            return Mathf.Sqrt(a * a + b * b);
        }

        /// <summary>
        /// Where the thumb's bones' end goes: on the rim's side to the driver and the hub, <paramref name="further"/> metres on
        /// along the rim from <paramref name="at"/> the way <paramref name="thumbSide"/> points, its flesh <paramref name="skin"/> thick.
        /// </summary>
        public Vector3 Thumb(Vector3 at, Vector3 thumbSide, float further, float skin)
        {
            var outward = Vector3.ProjectOnPlane(at - m_Hub, m_Axis).normalized;
            var tangent = Vector3.Cross(m_Axis, outward);
            float turn = Mathf.Sign(Vector3.Dot(tangent, thumbSide)) * further / m_Radius;
            var there = outward * Mathf.Cos(turn) + tangent * Mathf.Sin(turn);
            var face = (m_Axis * ThumbFace - there * (1f - ThumbFace)).normalized;
            var on = m_Hub + there * m_Radius;
            return on + face * (Half(on, face) + skin);
        }

        /// <summary>How much of the thumb's side of the rim is its face to the driver, the rest its side to the hub.</summary>
        const float ThumbFace = 0.65f;

        /// <summary>The step a joint closes by, degrees, and how many points of a bone are kept off the rim.</summary>
        const float Step = 4f;
        const int Points = 5;

        /// <summary>
        /// Closes a finger on the rim: <paramref name="chain"/> — its three joints and its tip, as it stands open; each joint
        /// in turn bends about <paramref name="hinge"/> up to <paramref name="most"/> degrees until the bone after it would come
        /// nearer the rim than <paramref name="skin"/>. The chain is left as it closed, the turns go to <paramref name="bends"/>.
        /// False: it met nothing, a fist beside the rim.
        /// </summary>
        public bool Close(Vector3[] chain, Vector3 hinge, float[] most, float skin, float[] bends)
        {
            bool met = false;
            for (int j = 0; j < 3; j++)
            {
                float a = 0f;
                // (a bone that starts in the rim opens out of it first; one that only presses on it stays)
                while (a > -MostOpen && Clear(chain, j, hinge, a, skin) < -Press) a -= Step;
                if (a == 0f)
                {
                    while (a < most[j] && Clear(chain, j, hinge, a + Step, skin) >= 0f) a += Step;
                    if (a < most[j])
                    {
                        float low = a, high = a + Step;
                        for (int i = 0; i < 4; i++)
                        {
                            float mid = (low + high) / 2f;
                            if (Clear(chain, j, hinge, mid, skin) >= 0f) low = mid; else high = mid;
                        }
                        a = low;
                    }
                }
                a = Mathf.Min(a, most[j]);
                met |= a < most[j];
                bends[j] = a;
                var q = Quaternion.AngleAxis(a, hinge);
                for (int k = j + 1; k < 4; k++) chain[k] = chain[j] + q * (chain[k] - chain[j]);
            }
            return met;
        }

        /// <summary>How much of a bone's flesh may press on the rim where the finger starts, metres.</summary>
        const float Press = 0.0015f;

        /// <summary>The most a joint opens back to come out of the rim, degrees.</summary>
        const float MostOpen = 40f;

        float Clear(Vector3[] chain, int joint, Vector3 hinge, float angle, float skin)
        {
            var from = chain[joint];
            var bone = Quaternion.AngleAxis(angle, hinge) * (chain[joint + 1] - from);
            float least = float.MaxValue;
            for (int i = 1; i <= Points; i++) least = Mathf.Min(least, Off(from + bone * (i / (float)Points)));
            return least - skin;
        }
    }
}
