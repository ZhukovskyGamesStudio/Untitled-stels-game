using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>Status colours shared by every robot and device: one visual language for "calm / suspicious / alarm".</summary>
    public static class SecurityPalette
    {
        public static readonly Color Calm = new(0.2f, 0.85f, 1f);
        public static readonly Color Suspicious = new(1f, 0.85f, 0.1f);
        public static readonly Color Investigating = new(1f, 0.5f, 0.1f);
        public static readonly Color Alarm = new(1f, 0.1f, 0.05f);
        public static readonly Color Hacked = new(0.12f, 0.12f, 0.12f);
        /// <summary>A robot that hears: its ear lamps glow this while it is calm (the eyes glow <see cref="Calm"/>).</summary>
        public static readonly Color Hearing = new(1f, 0.74f, 0.18f);
        /// <summary>A motion sensor's lens and light while it is calm: purple — told apart from a camera's pale blue at a glance.</summary>
        public static readonly Color Motion = new(0.7f, 0.2f, 1f);
        /// <summary>A motion sensor scanning what moved: bright green — neither calm nor an alarm yet.</summary>
        public static readonly Color Scanning = new(0.3f, 1f, 0.5f);
        /// <summary>The red of every laser: next to no green and blue, or the tonemapper shows it orange (a shader dims it, see Stealth/Beam).</summary>
        public static readonly Color Laser = new(1f, 0f, 0.02f);
        /// <summary>A lamp that does not glow: dark glass.</summary>
        public static readonly Color Off = new(0.05f, 0.055f, 0.06f);

        /// <summary>
        /// What glows on a robot (pure, unit tested): the eye (the visual sensor) in its colour, the ear lamps yellow while
        /// calm, both in the alert colour when it is not; what a robot does not have stays dark, and so does its light.
        /// </summary>
        public static (Color eye, Color ear, Color light, bool lit) Glow(Color status, bool calm, bool eyes, bool ears) =>
        (
            eyes ? status : Off,
            ears ? (calm ? Hearing : status) : Off,
            eyes ? status : ears ? (calm ? Hearing : status) : Off,
            eyes || ears
        );

        /// <summary>How bright a lamp with an emission of 1 is in the scene: the style's exposure is some 2.5 times, and past about 1 on the screen AgX bleaches any colour.</summary>
        const float LampScale = 0.16f;

        /// <summary>
        /// What a status lamp gives out (linear) so that its colour still reads on the picture: deep (the weaker channels
        /// taken down — the tonemapper lifts them back), and divided by the stops the picture is brightened by in a dark
        /// room (<paramref name="lift"/>, VisualStyles.EyeLift): at two and a half times the plain colour every lens was white there.
        /// </summary>
        public static Vector4 Lamp(Color colour, float emission, float lift)
        {
            float top = Mathf.Max(colour.maxColorComponent, 1e-4f), k = top * emission * LampScale * Mathf.Pow(2f, -lift);
            return new Vector4(Deep(colour.r / top) * k, Deep(colour.g / top) * k, Deep(colour.b / top) * k, 1f);
        }

        static float Deep(float share) => Mathf.Pow(share, 2.2f);

        /// <summary>Device alert level (0 idle, 1 noticing, 2 detected) → colour.</summary>
        public static Color ForAlert(byte alert, Color idle) => alert switch
        {
            0 => idle,
            1 => Suspicious,
            _ => Alarm,
        };

        /// <summary>
        /// The ceiling motion sensor's eyes by its phase: purple calm (and after an all-clear), yellow while it follows or
        /// holds on a motion, green while it scans, red on an intruder.
        /// </summary>
        public static Color ForMotion(MotionPhase phase) => phase switch
        {
            MotionPhase.Tracking or MotionPhase.Holding => Suspicious,
            MotionPhase.Scanning => Scanning,
            MotionPhase.Intruder => Alarm,
            _ => Motion,
        };

        public static Color ForState(RobotState state, Color calm) => state switch
        {
            RobotState.Patrol => calm,
            RobotState.Suspicious => Suspicious,
            RobotState.Investigate => Investigating,
            _ => Alarm,
        };
    }

    /// <summary>
    /// The glowing parts that show what a robot senses and its status (<see cref="SecurityPalette.Glow"/>): the eye — the
    /// visual sensor — blue, the ear lamps yellow, the rest never lit; and an optional light in the leading colour (off on a
    /// robot with neither). Uses a property block, so the shared materials stay untouched.
    /// </summary>
    [Serializable]
    public class StatusLights
    {
        [Tooltip("The visual sensor's lenses: lit when the robot sees.")]
        public Renderer[] Renderers = Array.Empty<Renderer>();
        [Tooltip("The ear lamps (the body's own glowing parts on a mobile robot): yellow when the robot hears.")]
        public Renderer[] Ears = Array.Empty<Renderer>();
        [Tooltip("Glowing parts that stay dark (the nose, the ground probes, a lift's lamps).")]
        public Renderer[] Dark = Array.Empty<Renderer>();
        public Light Light;
        [Tooltip("Emission multiplier of the status colour.")]
        [SerializeField] internal float Emission = 2.5f;

        MaterialPropertyBlock m_Block;

        /// <summary>A change of the eye's adaptation smaller than this repaints nothing, stops.</summary>
        const float LiftStep = 0.08f;
        float m_Lift;
        Color m_Eye, m_Ear;
        bool m_EyesLit, m_EarsLit;
        /// <summary>The line's share of the colour (<see cref="Line"/>); below 0: the lamps are an eye's and an ear's.</summary>
        float m_Line = -1f;

        /// <summary>The stops the picture is brightened by now: the lamps are painted anew when it changes (every frame; mostly nothing to do).</summary>
        public void Follow(float lift)
        {
            if (Mathf.Abs(lift - m_Lift) < LiftStep) return;
            m_Lift = lift;
            if (m_Block != null) Repaint();
        }

        /// <summary>The leading colour now (the eye's, else the ears'; dark without either).</summary>
        public Color Current { get; private set; }

        public void Apply(Color status, bool calm, bool eyes, bool ears)
        {
            var (eye, ear, light, lit) = SecurityPalette.Glow(status, calm, eyes, ears);
            Current = light;
            m_Block ??= new MaterialPropertyBlock();
            (m_Eye, m_EyesLit, m_Ear, m_EarsLit, m_Line) = (eye, eyes, ear, ears, -1f);
            Repaint();
            if (Light != null)
            {
                Light.color = light;
                if (Light.enabled != lit) Light.enabled = lit;
            }
        }

        /// <summary>The state of a device with no eye and no ear (<see cref="Detector.StateLine"/>): its parts in the status colour, dimly lit of themselves; no light.</summary>
        public void Line(Color status, float share)
        {
            if (Renderers == null) return;
            m_Block ??= new MaterialPropertyBlock();
            (m_Eye, m_Line) = (status, Mathf.Clamp(share, 0f, 2f));
            Repaint();
            Current = share > 0f ? status * Mathf.Clamp(share, 0f, 2f) : SecurityPalette.Off;
        }

        void Repaint()
        {
            if (m_Line >= 0f) { Paint(Renderers, Color.Lerp(SecurityPalette.Off, m_Eye, 0.5f), m_Eye, m_Line * LineEmission); return; }
            Paint(Renderers, m_Eye, m_Eye, m_EyesLit ? Emission : 0f);
            Paint(Ears, m_Ear, m_Ear, m_EarsLit ? Emission : 0f);
            Paint(Dark, SecurityPalette.Off, SecurityPalette.Off, 0f);
        }

        /// <summary>The emission of a whole share of a line: a little under an eye's.</summary>
        const float LineEmission = 1.8f;

        void Paint(Renderer[] parts, Color glass, Color glow, float emission)
        {
            if (parts == null) return;
            m_Block.SetColor("_BaseColor", glass);
            m_Block.SetVector("_EmissionColor", SecurityPalette.Lamp(glow, emission, m_Lift));
            foreach (var r in parts)
                if (r != null) r.SetPropertyBlock(m_Block);
        }
    }
}
