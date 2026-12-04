using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A wall clock that goes (prefab Props/WallClock, Tools/Blender model wall_clock): its hands — the model's
    /// <c>AccentClockHour</c>, <c>AccentClockMinute</c>, <c>AccentClockSecond</c>, each made pointing at twelve — turn about
    /// the dial's middle by the shared server time (<see cref="World"/>: every peer shows the same time), from a start
    /// of its own (<see cref="ClockMath"/>). Picture only.
    /// </summary>
    public class ClockHands : MonoBehaviour
    {
        [Tooltip("The hour, minute and second hands (any may be missing).")]
        public Transform Hour, Minute, Second;
        [Tooltip("The dial's middle in this object's space: the hands turn about it.")]
        public Vector3 Pivot;

        (Vector3 pos, Quaternion rot) m_Hour, m_Minute, m_Second;
        bool m_Rest;
        float m_Start;
        int m_ShownSecond = -1;

        static readonly int MovingId = Shader.PropertyToID("_StorageMoving");

        void Awake()
        {
            // a property block keeps the hands out of the merged furniture (PropBatches): they move
            var block = new MaterialPropertyBlock();
            foreach (var t in new[] { Hour, Minute, Second })
                if (t != null && t.TryGetComponent<Renderer>(out var r))
                {
                    r.GetPropertyBlock(block);
                    block.SetFloat(MovingId, 1f);
                    r.SetPropertyBlock(block);
                }
        }

        void Start()
        {
            m_Hour = Rest(Hour);
            m_Minute = Rest(Minute);
            m_Second = Rest(Second);
            m_Rest = true;
            // each clock is a little off the others (its place in the house: the same on every peer)
            var p = transform.position;
            m_Start = ClockMath.StartOf(Mathf.RoundToInt(p.x * 10f) * 31 + Mathf.RoundToInt(p.z * 10f) * 17 + Mathf.RoundToInt(p.y));
        }

        static (Vector3, Quaternion) Rest(Transform t) => t != null ? (t.position, t.rotation) : default; // (a clock never moves: world space)

        void Update()
        {
            if (!m_Rest || World.State == null) return;
            double now = World.State.Now + m_Start;
            int second = (int)now;
            if (second == m_ShownSecond) return; // (the hands step once a second)
            m_ShownSecond = second;
            var (h, m, s) = ClockMath.Angles(second);
            Turn(Hour, m_Hour, h);
            Turn(Minute, m_Minute, m);
            Turn(Second, m_Second, s);
        }

        /// <summary>A hand to its angle, clockwise seen from the front (the dial faces this object's +Z).</summary>
        void Turn(Transform t, (Vector3 pos, Quaternion rot) rest, float degrees)
        {
            if (t == null) return;
            var turn = Quaternion.AngleAxis(degrees, -transform.forward); // (looking at the dial along −forward: about it is clockwise)
            var pivot = transform.TransformPoint(Pivot);
            t.SetPositionAndRotation(pivot + turn * (rest.pos - pivot), turn * rest.rot);
        }
    }

    /// <summary>The wall clocks' time (pure, unit tested).</summary>
    public static class ClockMath
    {
        /// <summary>The hands' angles for a time of day in seconds, degrees clockwise from twelve: hour, minute, second.</summary>
        public static (float hour, float minute, float second) Angles(long seconds)
        {
            long day = ((seconds % 43200) + 43200) % 43200;   // twelve hours on the dial
            float s = day % 60, m = day / 60 % 60, h = day / 3600f;
            return (h * 30f, (m + s / 60f) * 6f, s * 6f);
        }

        /// <summary>Where a clock starts, seconds of the day (from its seed): somewhere in the working day, each clock its own.</summary>
        public static float StartOf(int seed)
        {
            uint x = (uint)seed * 2654435761u;
            x ^= x >> 15;
            return 8 * 3600 + x % (10 * 3600);
        }
    }
}
