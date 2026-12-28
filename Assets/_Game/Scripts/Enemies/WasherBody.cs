using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The body of the polluter, a washing machine on a pram's wheels (Tools/Blender/polluters). On every peer
    /// <see cref="RobotAnimator"/> tells it how the robot goes and <see cref="WasherSpin"/> works out what turns, swings and
    /// shakes; when the robot pours (<see cref="Pour"/>) the goo comes out of it — over the rim down its front, out of the
    /// drum onto the floor (<see cref="GooPour"/>, Stealth/Goo) — and there runs on by itself (<see cref="GooSheet"/>).
    /// </summary>
    public class WasherBody : MonoBehaviour
    {
        [Tooltip("The wheels, each a pivot at its hub with the axle along X: front left, front right, rear left, rear right.")]
        [SerializeField] internal Transform[] Wheels = new Transform[4];
        [Tooltip("Turn about their own Z: the drum, the timer's knob, the wringer's rollers (lower, upper) and crank; the pulley about its X.")]
        [SerializeField] internal Transform Drum, Knob, RollerLow, RollerHigh, Crank, Pulley;
        [Tooltip("Swing: the door about its Y, the lid about its X; the lens turns about both.")]
        [SerializeField] internal Transform Door, Lid, Camera;
        [Tooltip("The goo on it: the film down its front, the stream out of the drum, the pool in the tub (its surface at its own height 0).")]
        [SerializeField] internal MeshRenderer Film, Stream, Pool;
        [Tooltip("Where the stream comes down.")]
        [SerializeField] internal Transform Lands;
        [Tooltip("The house's goo it pours into.")]
        [SerializeField] internal GooSheet FloorPrefab;
        [Tooltip("The pool's surface over the body's foot: at rest and brimming, metres.")]
        [SerializeField] internal Vector2 PoolHeights;

        static readonly int s_Head = Shader.PropertyToID("_Head"), s_Tail = Shader.PropertyToID("_Tail"), s_Stir = Shader.PropertyToID("_Stir"), s_Clock = Shader.PropertyToID("_Clock");

        WasherSpin m_Spin;
        WhileMoving m_Pouring;
        MaterialPropertyBlock m_Block;
        float m_Since = -1f, m_PourTime, m_Volume, m_Lasts, m_Landed, m_Clock, m_Strength, m_Off;
        Quaternion m_DrumRest, m_KnobRest, m_LowRest, m_HighRest, m_CrankRest, m_LidRest;

        /// <summary>0..1: how hard it pours now.</summary>
        internal float Strength => m_Strength;

        void OnDisable()
        {
            m_Pouring?.Stop();
            if (m_Since < 0f) return;
            m_Since = -1f;
            m_Strength = 0f;
            Film.enabled = Stream.enabled = false;
            Pool.transform.localPosition = new Vector3(0f, PoolHeights.x, 0f);
        }

        /// <summary>
        /// Every peer: it pours for <paramref name="seconds"/> as much goo as covers a circle of <paramref name="radius"/>,
        /// which will be dry <paramref name="lasts"/> seconds later. It keeps rolling: the goo comes down where it is by then.
        /// </summary>
        internal void Pour(float seconds, float radius, float lasts)
        {
            m_Since = 0f;
            m_Landed = 0f;
            m_PourTime = seconds;
            m_Volume = GooFlow.Volume(radius);
            m_Lasts = lasts;
            (m_Pouring ??= new WhileMoving(this, () => StepPour(Time.deltaTime))).Wake();
        }

        /// <summary>One frame of the pour (a tool and a test step it themselves); false: nothing is left on it.</summary>
        internal bool StepPour(float dt)
        {
            m_Since += dt;
            if (m_Off > 0.5f && m_Since < m_PourTime) m_PourTime = m_Since; // (switched off it stops where it is)
            var pour = new GooPour(m_Since, m_PourTime);
            m_Strength = pour.Strength;
            float landed = pour.Landed;
            if (landed > m_Landed && m_Off <= 0.5f)
                GooSheet.Pour(FloorPrefab, transform.position, Lands.position, m_Volume * (landed - m_Landed), m_Lasts);
            m_Landed = Mathf.Max(m_Landed, landed);
            bool shows = pour.Shows;
            Show(Film, shows, pour.FilmHead, pour.FilmTail);
            Show(Stream, shows && pour.StreamTail < GooPour.StreamLength + 0.05f, pour.StreamHead, pour.StreamTail);
            Pool.transform.localPosition = new Vector3(0f, Mathf.Lerp(PoolHeights.x, PoolHeights.y, pour.Level), 0f);
            if (!shows) m_Since = -1f;
            return shows;
        }

        void Show(MeshRenderer goo, bool shows, float head, float tail)
        {
            if (goo.enabled != shows) goo.enabled = shows;
            if (shows) Put(goo, head, tail);
        }

        void Put(MeshRenderer goo, float head, float tail)
        {
            m_Block ??= new MaterialPropertyBlock();
            m_Block.SetFloat(s_Head, head);
            m_Block.SetFloat(s_Tail, tail);
            m_Block.SetFloat(s_Stir, m_Strength);
            m_Block.SetFloat(s_Clock, m_Clock);
            goo.SetPropertyBlock(m_Block);
        }

        /// <summary>One frame: what turns is put, <paramref name="lean"/> and <paramref name="shift"/> are the body's on its springs.</summary>
        internal void Ride(WasherMotion motion, float seed, float dt, out Quaternion lean, out Vector3 shift)
        {
            if (m_Spin == null)
            {
                m_Spin = new WasherSpin(seed);
                (m_DrumRest, m_KnobRest, m_LowRest) = (Drum.localRotation, Knob.localRotation, RollerLow.localRotation);
                (m_HighRest, m_CrankRest, m_LidRest) = (RollerHigh.localRotation, Crank.localRotation, Lid.localRotation);
            }
            m_Off = motion.Off;
            motion.Pour = m_Strength;
            m_Spin.Step(motion, dt);
            m_Clock += dt * m_Spin.Power;
            lean = Quaternion.Euler(m_Spin.Pitch, 0f, m_Spin.Roll);
            shift = m_Spin.Shift;
            for (int i = 0; i < Wheels.Length; i++)
                Wheels[i].localRotation = Quaternion.Euler(i % 2 == 0 ? m_Spin.RolledLeft : m_Spin.RolledRight, 0f, 0f);
            if (m_Spin.Power <= 0f && m_Strength <= 0f) return; // (off: it all stands)
            Drum.localRotation = m_DrumRest * Quaternion.Euler(0f, 0f, m_Spin.Drum);
            Pulley.localRotation = Quaternion.Euler(m_Spin.Drum, 0f, 0f);
            Knob.localRotation = m_KnobRest * Quaternion.Euler(0f, 0f, m_Spin.Timer);
            Crank.localRotation = m_CrankRest * Quaternion.Euler(0f, 0f, m_Spin.Crank);
            RollerLow.localRotation = m_LowRest * Quaternion.Euler(0f, 0f, m_Spin.Crank);
            RollerHigh.localRotation = m_HighRest * Quaternion.Euler(0f, 0f, -m_Spin.Crank);
            Door.localRotation = Quaternion.Euler(0f, m_Spin.Door, 0f);
            Lid.localRotation = m_LidRest * Quaternion.Euler(-m_Spin.Lid, 0f, 0f);
            Camera.localRotation = Quaternion.Euler(m_Spin.Gaze.x, m_Spin.Gaze.y, 0f);
            Put(Pool, 0f, 0f);
        }
    }
}
