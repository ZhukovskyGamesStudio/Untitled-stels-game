using Stealth.Game;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The way onto a console's chair and up to its keyboard (pure, tested), by the time spent on it: from where one stood
    /// round the chair to its seat, then with it to the keys. Getting up is the same way backwards, from wherever one is on
    /// it — broken off half way it is simply gone back, never across the chair. At a walk: whoever feels or sees somebody
    /// walk takes it for that, not for a run.
    /// </summary>
    public readonly struct DeskWay
    {
        readonly Vector3 m_From, m_Beside, m_Chair, m_Keys;
        /// <summary>How long it takes over to the seat, and the whole way, seconds.</summary>
        public readonly float Over, Whole;

        /// <summary>From where one stands to a chair whose sitter faces <paramref name="facing"/>, past its <paramref name="side"/> (1 right, −1 left: <see cref="DeskSeatRules.SideOf"/>), then to the keyboard.</summary>
        public DeskWay(Vector3 from, Vector3 chair, Vector3 facing, Vector3 keys, float side)
        {
            m_From = from;
            m_Chair = chair;
            m_Keys = keys;
            // (from behind the backrest the way goes out round it; from beside it, straight over: bent towards its own middle, it runs evenly)
            float behind = Mathf.Clamp01(Vector3.Dot(chair - from, facing) / DeskSeatRules.WellBehind);
            m_Beside = Vector3.Lerp((from + chair) / 2f, DeskSeatRules.Beside(chair, facing, side), behind);
            Over = 0f;
            Whole = 0f;
            float length = 0f;
            var was = from;
            for (int i = 1; i <= Parts; i++)
            {
                var at = Round(i / (float)Parts);
                length += FlatMath.Distance(was, at);
                was = at;
            }
            Over = Mathf.Max(DeskSeatRules.OverLeast, length / DeskSeatRules.Speed);
            Whole = Over + Mathf.Max(DeskSeatRules.RollTime, FlatMath.Distance(chair, keys) / DeskSeatRules.Speed);
        }

        const int Parts = 8;

        /// <summary>Where the body is <paramref name="time"/> seconds along the way.</summary>
        public Vector3 At(float time) => time < Over ? Round(HandMotion.MinJerk(time / Over))
            : Vector3.Lerp(m_Chair, m_Keys, HandMotion.MinJerk((time - Over) / (Whole - Over)));

        Vector3 Round(float k) => (1f - k) * (1f - k) * m_From + 2f * k * (1f - k) * m_Beside + k * k * m_Chair;

        /// <summary>The body is down on the seat, or goes down on it: over the last of the way on the way to it; going back, until it is about to leave the seat.</summary>
        public bool Sits(float time, bool back) => time >= Over * (back ? 0.85f : 0.5f);
    }

    /// <summary>The numbers of sitting down at a desk and getting up again (<see cref="DeskWay"/>).</summary>
    public static class DeskSeatRules
    {
        /// <summary>How fast one goes over to the chair, metres a second on average (at the fastest nearly twice that: a walk), and the least time for it, seconds.</summary>
        internal const float Speed = 1.9f, OverLeast = 0.35f;

        /// <summary>The chair rolls up to the desk with its sitter in this long, seconds; let go, back where it stood.</summary>
        public const float RollTime = 0.4f;

        /// <summary>Getting up goes this much quicker; how fast one turns about on the way (its pace, 1/s).</summary>
        const float UpRate = 1.35f, Turnabout = 12f;

        /// <summary>The time along the way a frame later: on to the keys, or back to where one stood (<paramref name="pace"/>: how fast it runs now, −: back).</summary>
        public static float Along(float time, ref float pace, bool back, float whole, float dt)
        {
            pace = Mathf.MoveTowards(pace, back ? -UpRate : 1f, Turnabout * dt);
            return Mathf.Clamp(time + pace * dt, 0f, whole);
        }

        /// <summary>One passes a chair this far off its middle, metres (the way bends towards that point); farther behind it than this it is gone round in full.</summary>
        const float BesideIt = 0.75f;
        internal const float WellBehind = 0.5f;

        /// <summary>The side of a chair one comes from: 1 its sitter's right, −1 the left.</summary>
        public static float SideOf(Vector3 from, Vector3 chair, Vector3 facing) => Vector3.Dot(from - chair, Vector3.Cross(Vector3.up, facing)) < 0f ? -1f : 1f;

        /// <summary>The point beside a chair the way round it bends towards.</summary>
        public static Vector3 Beside(Vector3 chair, Vector3 facing, float side) => chair + Vector3.Cross(Vector3.up, facing) * (side * BesideIt);

        /// <summary>One sits down only from the floor the chair stands on: no farther over or under it, metres (not from a crate, not in a jump).</summary>
        public const float SameFloor = 0.2f;

        /// <summary>The body is down on the seat (and up off it) in this long, seconds; at the keyboard it looks this far down, degrees: the screens and the keys.</summary>
        public const float SitTime = 0.35f, LooksDown = 8f;
    }
}
