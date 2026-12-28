using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The air the owner's camera looks through: a dark haze indoors (it only takes the distance away, it does not light
    /// anything), the gas drawn outside (<see cref="GasView"/>), a smoke machine's grey cloud, the black haze and dimmed
    /// ambient of the sewer and the basement's tunnels.
    /// </summary>
    public sealed class PlayerAir
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static SewerLocation TheSewer => SewerLocation.Active;

        readonly PlayerController m_Player;

        internal PlayerAir(PlayerController owner)
        {
            m_Player = owner;
        }

        /// <summary>Underground: the haze's least density, and how much of the style's ambient light is left.</summary>
        internal const float UndergroundFog = 0.085f, UndergroundAmbient = 0.15f;
        bool m_AmbientDimmed;
        static readonly Color SmokeColor = new(0.32f, 0.33f, 0.35f);

        /// <summary>
        /// The air of where the camera is, at once (not eased in): after a house is built under a camera in the sewer the
        /// game's atmosphere and the style were put back on — easing back from the street's haze and the style's full
        /// ambient read as the style changing for a second.
        /// </summary>
        public void SnapAir() => UpdateFog(true);

        internal void UpdateFog(bool snap = false)
        {
            float Toward(float from, float to, float rate) => snap ? to : Mathf.MoveTowards(from, to, Time.deltaTime * rate);
            Color Blend(Color from, Color to, float rate) => snap ? to : Color.Lerp(from, to, Time.deltaTime * rate);
            var layout = ActiveLevel.Layout;
            if (layout == null || m_Player.Camera.transform.position.y < LevelLayout.Underground)
            {
                // The sewer (and the basement's tunnels): a damp indoor haze, the background is the haze too (never the default
                // sky colour) — the same on the drive in the sewer and in the basement's approach (Level.DrivePath).
                GasView.Hide();
                if (layout == null && TheSewer == null) return;
                var a = VisualStyles.World;
                // a thick black haze: the far tunnel sinks into black whatever the style's indoor haze looks like; the style's
                // own ambient (the picture's, not gameplay's) all but gone
                float thick = RenderSettings.fogDensity;
                FogDensity(thick, Toward(thick, Mathf.Max(UndergroundFog, a.IndoorFogDensity * 3f), 3f));
                var fog = RenderSettings.fogColor;
                FogColor(fog, Blend(fog, a.IndoorFog * 0.1f, 4f));
                var ambient = RenderSettings.ambientLight;
                var dimmed = Blend(ambient, VisualStyles.StyleAmbient * UndergroundAmbient, 4f);
                if (!dimmed.Equals(ambient)) RenderSettings.ambientLight = dimmed;
                VisualStyles.Underground = Toward(VisualStyles.Underground, 1f, 1.2f); // the tunnels' lamps as the style shows them there
                m_AmbientDimmed = true;
                m_Player.Camera.backgroundColor = RenderSettings.fogColor;
                return;
            }
            if (m_AmbientDimmed)
            {
                m_AmbientDimmed = false;
                RenderSettings.ambientLight = VisualStyles.StyleAmbient;
            }
            // The engine's fog is only the dark haze, inside and out. The gas is drawn in the world by the gas pass
            // (GasView): none at the walls, full 15 m out (lose sight of the house and you are lost), the sky above it.
            // Visual only — the gas still hurts where it did (UpdateGas).
            var air = VisualStyles.World;
            VisualStyles.Underground = Toward(VisualStyles.Underground, 0f, 1.2f);
            // in a smoke machine's cloud the air is thick and grey: a few steps of sight — the cloud the eyes are in (watching a
            // teammate, theirs: one's own body lying in smoke fogged their whole view)
            bool smoke = m_Player.Watching != null ? m_Player.Ailments.SmokeAt(m_Player.Watching.transform.position) : m_Player.InSmoke;
            float density = RenderSettings.fogDensity;
            FogDensity(density, Toward(density, smoke ? Mathf.Max(air.IndoorFogDensity, m_Player.Ailments.AilmentTuning.SmokeDensity) : air.IndoorFogDensity, smoke ? 1.2f : 3f));
            var haze = RenderSettings.fogColor;
            FogColor(haze, Blend(haze, smoke ? SmokeColor : air.IndoorFog, 2f));
            m_Player.Camera.backgroundColor = Color.black; // the gas pass adds the sky where nothing was drawn
            GasView.Show(layout, air, layout.IsInside(m_Player.Camera.transform.position));
        }

        // every frame: the engine's fog is written only when it changes (Equals: exact, Color's == is approximate)
        static void FogDensity(float was, float value)
        {
            if (Stealth.Game.DevFlags.ClearAir) value = 0f; // (a scenario's far view: no haze, the fog stays on)
            if (was != value) RenderSettings.fogDensity = value;
        }

        static void FogColor(Color was, Color value)
        {
            if (!was.Equals(value)) RenderSettings.fogColor = value;
        }
    }
}
