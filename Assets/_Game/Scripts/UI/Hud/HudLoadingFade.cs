using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// Black over everything while a location is set up, open once the player stands in place (<see cref="LoadingRules"/>) —
    /// with the loading screen and its bar over it when the team is taken there (<see cref="GameMoves"/>), until it opens;
    /// textures go up faster meanwhile (<see cref="Stealth.Game.UploadPace"/>).
    /// </summary>
    public sealed class HudLoadingFade
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;
        static SewerLocation TheSewer => SewerLocation.Active;

        readonly GameHUD m_Hud;

        internal HudLoadingFade(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>No session: nothing loads, the next one starts black.</summary>
        public void Reset()
        {
            Stealth.Game.UiFocus.Loading = false;
            Stealth.Game.UploadPace.Set(false);
            m_Fade = 1f; m_LoadingSince = -1f; m_LoadedFor = int.MinValue;
            if (m_Hud.LoadingFade != null) Ui.Show(m_Hud.LoadingFade, false);
            m_Taken = false;
            m_Hud.LoadingScreen.Hide();
        }

        /// <summary>The team is being taken to another place, and it has not opened yet; where to.</summary>
        bool m_Taken;
        string m_Where = "";

        float m_Fade = 1f, m_LoadingSince = -1f;
        int m_LoadedFor = int.MinValue; // the location (sewer instance / house seed) that already opened

        /// <summary>
        /// A location being set up (a new session, the sewer, a house started some other way) is black at once and opens
        /// only when the player stands in place (<see cref="LoadingRules"/>). The drive to the next house is never black:
        /// the house is built during the drive scene and its camera glides back into the player's eyes in the car
        /// (GameManager.Arrival) — the house counts as open once the player is in place there.
        /// </summary>
        public void ShowLoadingFade(IRunView gm, PlayerController me)
        {
            if (m_Hud.LoadingFade == null) { Stealth.Game.UploadPace.Set(false); return; }
            var sewer = TheSewer;
            if (sewer != null && sewer.UnderHouse) sewer = null; // (a house's own sewer is part of the house: nothing to load)
            int here = sewer != null ? sewer.GetHashCode() : ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0;
            bool loading = false;
            bool driving = gm.DriveUntil > 0; // the drive is the show
            float reached = 1f;
            if (gm.Moving)
            {
                (loading, m_Taken, m_Where, reached) = (true, true, gm.MoveTitle, gm.MoveProgress);
                m_LoadingSince = -1f; // (the wait for the player and the light begins once it stands)
            }
            else if (driving)
            {
                if (me != null && me.PlacedHere) m_LoadedFor = here;
                m_LoadingSince = -1f;
            }
            else if (here != m_LoadedFor)
            {
                if (m_LoadingSince < 0f) m_LoadingSince = Time.unscaledTime;
                loading = LoadingRules.StillLoading(me != null, me != null && me.PlacedHere, sewer != null, TheCar != null,
                    Time.unscaledTime - m_LoadingSince, lit: sewer != null ? sewer.LightReady : RoomGIField.LightReady(here) && RoomProbeField.PicturesReady(here));
                reached = LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.Light, Time.unscaledTime - m_LoadingSince);
                if (!loading) { m_LoadedFor = here; m_LoadingSince = -1f; }
            }
            m_Taken &= loading;
            m_Hud.LoadingScreen.Show(m_Taken, m_Where, reached);
            Stealth.Game.UiFocus.Loading = loading;
            Stealth.Game.UploadPace.Set(loading); // (textures go up faster while nothing is seen)
            if (loading) m_Fade = 1f; // no fade in: the jump must never be seen
            m_Fade = Mathf.MoveTowards(m_Fade, loading ? 1f : 0f, Time.unscaledDeltaTime / 0.9f);
            Ui.Show(m_Hud.LoadingFade, m_Fade > 0.001f);
            if (m_Fade > 0.001f) m_Hud.LoadingFade.color = new Color(0f, 0f, 0f, m_Fade);
        }
    }
}
