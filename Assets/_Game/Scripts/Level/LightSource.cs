using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A light that matters for stealth: robots see a player as well as the lights around light them up
    /// (<see cref="Enemies.Perception.Illumination"/>). Sits next to a <see cref="UnityEngine.Light"/> on ceiling lamps,
    /// desk and floor lamps, exit signs, vending machines, street lamps and the moon. Reads the light as it is right now:
    /// switched off, flickering or pulsing red during an alarm.
    /// </summary>
    [RequireComponent(typeof(Light)), ExecuteAlways]
    public class LightSource : MonoBehaviour
    {
        static readonly List<LightSource> s_All = new();
        public static readonly Registry<LightSource> All = new(s_All);

        /// <summary>
        /// How bright the lights LOOK in the current visual style (<see cref="Configs.StyleWorld.LightScale"/>). Purely visual:
        /// <see cref="Brightness"/> keeps reading the intensity the game set, so robots see exactly the same in every style.
        /// </summary>
        public static float VisualScale = 1f;
        /// <summary>How much brighter the picture draws the moon than robots count it (the style's; 1 — as the game set it).</summary>
        public static float MoonShown = 1f;

        /// <summary>How bright the glowing lamp diffusers look in the current style (<see cref="Configs.StyleWorld.LampGlow"/>). Visual only.</summary>
        public static float GlowScale = 1f;

        /// <summary>The soft look of the ceiling lamps in the current style (<see cref="Configs.StyleWorld.CeilingGlow"/>): 0 none. Visual only.</summary>
        public static float CeilingGlow;
        /// <summary>The ceiling lamps gather their light under them in the current style (<see cref="Configs.StyleWorld.LampPool"/>): 0 an even room. Visual only.</summary>
        public static float LampPool;

        /// <summary>
        /// How much of this light is shown to the eye (1: all of it), on top of the style's scale: a lamp a hand's breadth from
        /// the camera (the fuel finder's) would burn the picture out. Visual only: robots read the whole light.
        /// </summary>
        [System.NonSerialized] internal float VisualShare = 1f;

        /// <summary>
        /// The light is never drawn by its Light (a ceiling grid's panel the room's solved light carries: its Light stays
        /// switched off), but it is there: robots count it by the intensity the game set, as any other.
        /// </summary>
        [System.NonSerialized] internal bool Undrawn;

        /// <summary>
        /// The light hangs where it was built and keeps its reach (a ceiling grid's panel: hundreds a house): where and how
        /// far, remembered, so those out of reach of a point cost robots' eyes no call into the engine.
        /// </summary>
        [System.NonSerialized] public bool Still;
        [System.NonSerialized] internal Vector3 StillAt;
        [System.NonSerialized] internal float StillRange;

        /// <summary>The light stays where it is with the reach it has now (<see cref="Still"/>).</summary>
        public void Stay()
        {
            var l = Light;
            if (l == null) return;
            Still = true;
            StillAt = l.transform.position;
            StillRange = l.range;
        }

        Light m_Light;
        float m_Raw = -1f;      // the intensity the game set (lamp logic, flicker, alarm)
        float m_Shown = -1f;    // what we wrote into the light for the eye
        float m_Scale = -1f;    // the scale it was written with

        public Light Light => m_Light != null ? m_Light : m_Light = GetComponent<Light>();

        void OnEnable() => s_All.Add(this);
        void OnDisable()
        {
            s_All.Remove(this);
            if (m_Raw >= 0f && Light != null) Light.intensity = m_Raw; // leave the light as the game set it
            m_Raw = m_Shown = m_Scale = -1f;
        }

        /// <summary>The intensity the game set, without the visual scale of the style.</summary>
        public float RawIntensity
        {
            get
            {
                var l = Light;
                if (l == null) return 0f;
                return LightMath.RawIntensity(l.intensity, m_Raw, m_Shown);
            }
        }

        void LateUpdate()
        {
            if (Undrawn) return; // (nothing shows its Light: the number it holds is the game's — most of a house's: asked first)
            if (!Application.isPlaying) return;
            var l = Light;
            if (l == null) return;
            float now = l.intensity, scale = VisualScale * VisualShare * (l.type == LightType.Directional ? MoonShown : 1f);
            // (nothing wrote to the light and the scale is the same: nothing to do — most lamps, most frames)
            if (m_Raw >= 0f && scale == m_Scale && Mathf.Abs(now - m_Shown) < 1e-4f) return;
            m_Raw = LightMath.RawIntensity(now, m_Raw, m_Shown);
            m_Scale = scale;
            m_Shown = m_Raw * scale;
            l.intensity = m_Shown;
        }

        /// <summary>Brightness right now (raw intensity × luminance of the colour); 0 when off. Ignores the style's scale.</summary>
        public float Brightness
        {
            get
            {
                var l = Light;
                float raw = RawIntensity;
                if (l == null || raw <= 0f || !(Undrawn ? isActiveAndEnabled : l.isActiveAndEnabled)) return 0f;
                var c = m_Tinted ? m_OwnColor : l.color;
                return raw * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            VisualScale = 1f;
            GlowScale = 1f;
            MoonShown = 1f;
            CeilingGlow = default;
            LampPool = default;
        }

        bool m_Tinted;
        Color m_OwnColor;

        /// <summary>
        /// The colour the picture draws this light in (the sky's light by the time of day: VisualStyles). Robots keep
        /// counting the colour the game gave it (<see cref="Brightness"/>).
        /// </summary>
        public void Tint(Color shown)
        {
            var l = Light;
            if (l == null) return;
            if (!m_Tinted) { m_OwnColor = l.color; m_Tinted = true; }
            l.color = shown;
        }
    }
}
