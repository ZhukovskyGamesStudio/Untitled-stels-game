using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the spider, a sewing machine on eight needles (Tools/Blender/spiders). On every peer <see cref="SpiderBot"/>
    /// steps it: how fast it goes over its wall is measured here, <see cref="SpiderStitch"/> works out its needle, lever,
    /// handwheel and reel, and gathered for a leap it draws its legs in and presses itself down (<see cref="ProceduralLegs"/>).
    /// </summary>
    public class SpiderBody : MonoBehaviour
    {
        [Tooltip("All of it: shaken by its stitches, pressed down before a leap.")]
        [SerializeField] internal Transform Model;
        [Tooltip("Slide along their own Y: the needle's bar and the thread's lever.")]
        [SerializeField] internal Transform Needle, Lever;
        [Tooltip("Turn: the handwheel about its Z, the reel about its X.")]
        [SerializeField] internal Transform Wheel, Yarn;
        [SerializeField] internal ProceduralLegs Legs;

        /// <summary>Coiled, the body sinks this far onto what it stands on, metres.</summary>
        internal const float CoilPress = 0.053f;
        /// <summary>The body goes this share of the way its feet stand off their rest, at most so far (metres), as quickly (a second).</summary>
        const float GiveShare = 0.3f, MostGive = 0.05f, GiveRate = 9f;
        /// <summary>A step longer than this in a frame is a jump (spawned, hacked in the air), not a move, metres.</summary>
        const float Jump = 1.5f;
        /// <summary>How quickly the speed it is seen to go at follows the real one, seconds.</summary>
        const float SpeedSmoothing = 0.08f;

        readonly SpiderStitch m_Stitch = new();
        Vector3 m_Give, m_Was, m_ModelRest, m_NeedleRest, m_LeverRest;
        float m_Speed;
        bool m_Started;

        /// <summary>Stitches a second now.</summary>
        internal float Rate => m_Stitch.Rate;

        /// <summary>
        /// One frame (a tool and a test step it themselves), <paramref name="sinceCoil"/> seconds after it began to gather for a
        /// leap (below 0: it does not). How many times its needle went down.
        /// </summary>
        internal int Step(float sinceCoil, float coilTime, float leapTime, bool off, float dt)
        {
            if (dt <= 0f) return 0;
            var at = transform.position;
            if (!m_Started)
            {
                m_Started = true;
                m_Was = at;
                (m_ModelRest, m_NeedleRest, m_LeverRest) = (Model.localPosition, Needle.localPosition, Lever.localPosition);
            }
            float moved = (at - m_Was).magnitude;
            m_Was = at;
            if (moved < Jump) m_Speed = Mathf.Lerp(m_Speed, moved / dt, 1f - Mathf.Exp(-dt / SpeedSmoothing));

            bool leaping = !off && sinceCoil >= 0f;
            int stitches = m_Stitch.Step(new StitchMotion
            {
                Speed = m_Speed, Off = off,
                Coiled = leaping && sinceCoil < coilTime, Leaps = leaping && sinceCoil >= coilTime && sinceCoil < coilTime + leapTime,
            }, dt);
            Needle.localPosition = m_NeedleRest + Vector3.up * m_Stitch.Needle;
            Lever.localPosition = m_LeverRest + Vector3.up * m_Stitch.Lever;
            Wheel.localRotation = Quaternion.Euler(0f, 0f, m_Stitch.Wheel);
            Yarn.localRotation = Quaternion.Euler(m_Stitch.Yarn, 0f, 0f);

            // drawn in through the windup, flung out with the leap
            float coil = leaping && !TelegraphRules.Done(sinceCoil, coilTime) ? Mathf.Max(-TelegraphRules.Swing(sinceCoil, coilTime), 0f) : 0f;
            Legs.Tuck = coil;
            // it gives after its legs: they take hold, it follows
            m_Give = Vector3.Lerp(m_Give, Vector3.ClampMagnitude(Legs.Give * GiveShare, MostGive), 1f - Mathf.Exp(-GiveRate * dt));
            Model.localPosition = m_ModelRest + m_Give + Vector3.up * (m_Stitch.Shift - CoilPress * coil);
            Model.localRotation = Quaternion.Euler(m_Stitch.Tip, 0f, 0f);
            return stitches;
        }
    }
}
