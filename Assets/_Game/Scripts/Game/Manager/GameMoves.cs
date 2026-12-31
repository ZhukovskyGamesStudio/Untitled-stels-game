using Stealth.Level;
using System;
using System.Collections;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The team taken to another place behind the loading screen — not driven there: the cheat panel's houses and platforms,
    /// and on a client every house it puts up while the car does not drive (joining a game too). The place goes up a piece
    /// a frame with the screen moving over it. Meanwhile the server's rules rest (the old house is half gone, the new one
    /// half there) and each player's body is set aside, deep under the house (<see cref="Player.PlayerPlacement"/>).
    /// </summary>
    public sealed class GameMoves
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Player.PlayerController LocalPlayer => Player.PlayerController.Local;

        readonly GameManager m_Game;

        internal GameMoves(GameManager owner)
        {
            m_Game = owner;
        }

        Coroutine m_Routine;

        /// <summary>The kind of the house the server is putting up for everyone, plus one; 0 — none (replicated: every peer's screen is up from the first moment).</summary>
        public byte Target { get; private set; }

        float m_Since;

        /// <summary>The server is taking the team to another house.</summary>
        public bool Switching => Target != 0;

        /// <summary>This peer's player is on the way: the loading screen is up.</summary>
        internal bool Moving => Switching || m_Game.Arrivals.BuildsAside || Platform != null;

        /// <summary>The cheat's platform going up here for this player to go to (null: none).</summary>
        GamePlatform Platform => m_Game.Showroom.Moving ? m_Game.Showroom : m_Game.Zoo.Moving ? m_Game.Zoo : m_Game.Ward.Moving ? m_Game.Ward : null;

        /// <summary>Where to.</summary>
        internal string Title => Switching ? HouseKinds.Name((HouseKind)(Target - 1))
            : m_Game.Arrivals.BuildsAside ? HouseKinds.Name(HouseKinds.Of(m_Game.Level.Seed, m_Game.Level.Index))
            : Platform is { } p ? Loc.T(p.NameKey) : "";

        /// <summary>How far it is, 0..1 (the light, solved once the place stands, is the bar's last part: HudLoadingFade).</summary>
        internal float Progress
        {
            get
            {
                if (!Switching && Platform != null) return LoadingSteps.Reached(HouseStep.Furniture, HouseStep.NavBake, FrameBudget.Step, FrameBudget.Seconds);
                bool builds = m_Game.IsServerSide || m_Game.Arrivals.BuildsAside;
                return builds ? LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, FrameBudget.Step, FrameBudget.Seconds)
                    : LoadingSteps.Reached(HouseStep.Waiting, HouseStep.Light, HouseStep.Waiting, Time.realtimeSinceStartup - m_Since);
            }
        }

        /// <summary>A client: the server takes the team to a house (0: no more).</summary>
        public void ApplyTarget(byte target)
        {
            if (target == Target) return;
            if (Target == 0)
            {
                m_Since = Time.realtimeSinceStartup;
                if (LocalPlayer != null) LocalPlayer.Placement.ServerPlace = null; // (a spot in the house that goes)
            }
            Target = target;
            if (target == 0 && !m_Game.IsServerSide) m_Game.SewerScene.SyncLocation();
        }

        /// <summary>
        /// Server, cheat (F4 panel): the same as <see cref="GameStarts.StartHouseServer"/> — a house of this kind now, whatever
        /// is going on — but a piece a frame behind the loading screen.
        /// </summary>
        public void SwitchHouseServer(HouseKind kind)
        {
            if (Switching) return;
            m_Game.Starts.LeaveForCheat();
            ApplyTarget((byte)((int)kind + 1));
            FrameBudget.Begin(HouseStep.Waiting);
            m_Routine = m_Game.StartCoroutine(Switch(kind));
        }

        IEnumerator Switch(HouseKind kind)
        {
            // the screen first, here and on the other peers, their bodies out of the old house
            for (float until = Time.realtimeSinceStartup + ScreenFirst; Time.realtimeSinceStartup < until;) yield return null;
            var steps = GameArrival.Timed(m_Game.Starts.CheatHouseSteps(kind), "a house by the cheat");
            while (GameArrival.Step(steps, () => m_Game.BuiltSeed = 0)) yield return null;
            m_Routine = null;
            Target = 0;
            if (ActiveLevel.Ready) m_Game.Banner(Loc.Pack("banner.house", m_Game.Level.Index + 1));
        }

        /// <summary>Seconds the screens get to come up everywhere before the old house goes.</summary>
        const float ScreenFirst = 0.15f;

        /// <summary>Server: something else starts (a new run): the house going up is dropped.</summary>
        internal void CancelServer()
        {
            if (m_Routine != null) m_Game.StopCoroutine(m_Routine);
            m_Routine = null;
            Target = 0;
        }
    }
}
