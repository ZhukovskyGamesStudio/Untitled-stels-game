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
        public static float VisualScale
        {
            get => s_VisualScale;
            set
            {
                if (s_VisualScale == value) return;
                s_VisualScale = value;
                ShowAll();
            }
        }
        static float s_VisualScale = 1f;
        /// <summary>How much brighter the picture draws the moon than robots count it (the style's; 1 — as the game set it).</summary>
        public static float MoonShown
        {
            get => s_MoonShown;
            set
            {
                if (s_MoonShown == value) return;
                s_MoonShown = value;
                ShowAll();
            }
        }
        static float s_MoonShown = 1f;
        /// <summary>The share of that the picture draws now, by how well the lamps light the room the eye is in (<see cref="EyeExposure.MoonIn"/>).</summary>
        public static float MoonShare
        {
            get => s_MoonShare;
            internal set
            {
                if (s_MoonShare == value) return;
                s_MoonShare = value;
                if (!Application.isPlaying) return;
                foreach (var source in s_All)
                    if (source != null && !source.m_Undrawn && source.Light is { } l && l != null && l.type == LightType.Directional) source.Show();
            }
        }
        static float s_MoonShare = 1f;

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
        internal float VisualShare
        {
            get => m_Share;
            set
            {
                if (m_Share == value) return;
                m_Share = value;
                Show();
            }
        }
        float m_Share = 1f;

        /// <summary>
        /// The light is never drawn by its Light (a ceiling grid's panel the room's solved light carries: its Light stays
        /// switched off), but it is there: robots count it by the intensity the game set, as any other.
        /// </summary>
        internal bool Undrawn
        {
            get => m_Undrawn;
            set
            {
                if (m_Undrawn == value) return;
                m_Undrawn = value;
                Show();
            }
        }
        bool m_Undrawn;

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
        bool m_On;              // enabled: its Light holds what the eye sees; off, what the game set
        float m_Raw = -1f;      // the intensity the game set (lamp logic, flicker, alarm)
        float m_Shown = -1f;    // what we wrote into the light for the eye

        public Light Light => m_Light != null ? m_Light : m_Light = GetComponent<Light>();

        void OnEnable()
        {
            s_All.Add(this);
            m_On = true;
            if (Light == null) return;
            Set(Light.intensity);
            ShadowLights.Meet(Light);
        }

        void OnDisable()
        {
            float raw = RawIntensity;
            s_All.Remove(this);
            m_On = false;
            if (Light != null && Light.intensity != raw) Light.intensity = raw; // leave the light as the game set it
            m_Raw = m_Shown = -1f;
        }

        /// <summary>
        /// The game sets how strong it shines: robots count that, its Light is drawn with the style's scale over it — written
        /// here, once, when it changes (nothing looks at the lights every frame to see whether somebody has). Whatever
        /// changes the intensity of a light robots count goes through this, or through <see cref="SetIntensity"/>.
        /// </summary>
        public void Set(float intensity)
        {
            if (!m_On)
            {
                if (Light != null) Light.intensity = intensity;
                return;
            }
            m_Raw = intensity;
            Show();
        }

        /// <summary><see cref="Set"/> for a light that robots may count or not (one without a <see cref="LightSource"/> just gets it).</summary>
        public static void SetIntensity(Light light, float intensity)
        {
            if (light.TryGetComponent<LightSource>(out var source)) source.Set(intensity);
            else light.intensity = intensity;
        }

        /// <summary>The intensity the game set to a light, whether robots count it or not: never the style's scaled one.</summary>
        public static float IntensityOf(Light light) =>
            light.TryGetComponent<LightSource>(out var source) ? source.RawIntensity : light.intensity;

        /// <summary>Its Light as the eye sees it: the game's intensity times the style's scale.</summary>
        void Show()
        {
            var l = Light;
            if (!m_On || l == null) return;
            // (outside play, and where nothing shows its Light, the number it holds is the game's)
            float scale = m_Undrawn || !Application.isPlaying ? 1f : s_VisualScale * m_Share * (l.type == LightType.Directional ? s_MoonShown * s_MoonShare : 1f);
            m_Shown = m_Raw * scale;
            if (l.intensity != m_Shown) l.intensity = m_Shown;
        }

        /// <summary>The style's scale is another one now: every light is drawn with it.</summary>
        static void ShowAll()
        {
            if (!Application.isPlaying) return;
            foreach (var source in s_All)
                if (source != null && !source.m_Undrawn) source.Show();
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
            s_VisualScale = 1f;
            GlowScale = 1f;
            s_MoonShown = 1f;
            s_MoonShare = 1f;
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
