using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The way of a track's links round two equal wheels (pure geometry, in the plane of the track: x forwards, y up, metres): along the
    /// floor from the front wheel to the rear one, up round it, forwards along the top, where it hangs a little, down round the front
    /// one. A length along it grows as the robot rolls forwards. It is the model's (<c>Tools/Blender/drillers/grinder.py</c>
    /// way(), on_way(), tooth_at()), change them together.
    /// </summary>
    public sealed class TrackPath
    {
        public readonly int Links, Teeth;
        /// <summary>The wheels' radius to the links' middle line, one link's length, the whole way round.</summary>
        public readonly float Radius, Pitch, Length;
        /// <summary>The axles: how far forwards, how high.</summary>
        public readonly Vector2 Front, Rear;
        readonly float m_Run, m_Sag;

        /// <param name="front">How far the track reaches forwards, <paramref name="rear"/> — backwards (over 0), out to the links' outer edge.</param>
        /// <param name="thick">From the links' middle line out to that edge.</param>
        /// <param name="teeth">So many links would close round a wheel.</param>
        /// <param name="sag">How far the top hangs in the middle.</param>
        public TrackPath(float front, float rear, float thick, int links, int teeth, float sag)
        {
            Links = links;
            Teeth = teeth;
            m_Sag = sag;
            Radius = (front + rear - 2f * thick) / (2f + Mathf.PI * (links / (float)teeth - 1f));
            Pitch = 2f * Mathf.PI * Radius / teeth;
            Length = Pitch * links;
            Front = new Vector2(front - Radius - thick, Radius + thick);
            Rear = new Vector2(Radius + thick - rear, Radius + thick);
            m_Run = Front.x - Rear.x;
        }

        /// <summary>The place <paramref name="s"/> metres along the way from under the front axle.</summary>
        public Vector2 Point(float s)
        {
            s = Mathf.Repeat(s, Length);
            if (s < m_Run) return new Vector2(Front.x - s, Front.y - Radius);
            s -= m_Run;
            float half = Mathf.PI * Radius;
            if (s < half) return Rear + new Vector2(-Mathf.Sin(s / Radius), -Mathf.Cos(s / Radius)) * Radius;
            s -= half;
            if (s < m_Run)
            {
                float hang = Mathf.Sin(Mathf.PI * s / m_Run);
                return new Vector2(Rear.x + s, Rear.y + Radius - m_Sag * hang * hang);
            }
            s -= m_Run;
            return Front + new Vector2(Mathf.Sin(s / Radius), Mathf.Cos(s / Radius)) * Radius;
        }

        /// <summary>
        /// The <paramref name="k"/>-th link after the track ran <paramref name="rolled"/> metres: its middle, and its turn about the axis to
        /// the right, degrees (0: on top, running forwards, its outer side up).
        /// </summary>
        public Vector2 Link(int k, float rolled, out float turn)
        {
            var a = Point(k * Pitch + rolled);
            var b = Point((k + 1) * Pitch + rolled);
            turn = Mathf.Atan2(a.y - b.y, b.x - a.x) * Mathf.Rad2Deg;
            return (a + b) * 0.5f;
        }

        /// <summary>How far up from straight back the rear wheel's tooth stands in the first joint on it, degrees: the wheel's turn, the same after every tooth.</summary>
        public float Tooth(float rolled)
        {
            rolled = Mathf.Repeat(rolled, Pitch);
            float on = Mathf.Ceil((m_Run - rolled) / Pitch) * Pitch + rolled - m_Run;
            return on / Radius * Mathf.Rad2Deg - 90f;
        }
    }
}
