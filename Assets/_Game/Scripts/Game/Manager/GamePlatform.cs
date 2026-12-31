using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// A platform of the cheat panel put up by the standing house (the furniture showroom, the robot zoo, the nurse's ward):
    /// the server keeps a key with the opened things (the visit's number in it); every peer puts the platform up when the
    /// first key arrives, a piece a frame behind the loading screen (<see cref="GameMoves"/>), and sends its own player there
    /// on each new visit. A new house takes it all away.
    /// </summary>
    public abstract class GamePlatform
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;

        protected readonly GameManager m_Game;

        protected GamePlatform(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>What this peer did about the platform of the house it stands in: gone with the house.</summary>
        sealed class HousePlatform
        {
            public int Seen = -1, Visit = -1;
            public IEnumerator<bool> Build;
        }

        readonly Scoped<HousePlatform> m_House = new(Scope.House, () => new HousePlatform());

        /// <summary>Its visits' keys among the opened things.</summary>
        protected abstract OpenKind Kind { get; }
        protected abstract int Key(int visit);
        /// <summary>Its name on the loading screen.</summary>
        internal abstract string NameKey { get; }
        protected abstract bool Stands(LevelLayout layout);
        /// <summary>Puts it up, a piece a step.</summary>
        protected abstract IEnumerable<bool> BuildSteps(LevelLayout layout, GameObject root);
        /// <summary>Robots walk on it: the server bakes the navmesh again and then lets them in (<see cref="PopulateServer"/>).</summary>
        protected virtual bool Walked => false;
        protected virtual void PopulateServer(LevelLayout layout) { }
        /// <summary>Where the player of this number arrives.</summary>
        protected abstract Vector3 Arrival(LevelLayout layout, int player);

        /// <summary>It is going up and this peer's player goes there once it stands (one who joined later stays in the house).</summary>
        internal bool Moving => m_House.Value is { Build: not null } h && Visit() != h.Visit;

        /// <summary>The latest visit the keys speak of (−1: none).</summary>
        int Visit()
        {
            int visit = -1;
            foreach (int key in m_Game.OpenedKeys.Of(Kind)) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the platform goes up by the house (if it does not stand yet) and everyone is sent to it.</summary>
        protected void VisitServer()
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || m_Game.Moves.Moving || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            TheCar?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Game.OpenedKeys.Add(Key(Visit() + 1));
        }

        /// <summary>Every peer, every frame: the platform put up once its key is here; the local player sent there on each new visit.</summary>
        internal void UpdatePlatform()
        {
            var h = m_House.Value;
            var layout = ActiveLevel.Layout;
            if (h.Build != null)
            {
                if (GameArrival.Step(h.Build, budget: true)) return;
                h.Build = null;
                GoOnVisit(h, layout);
                return;
            }
            var root = ActiveLevel.Root;
            if (!ActiveLevel.Ready || root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedKeys.VersionOf(Kind) == h.Seen) return;
            bool joined = h.Seen < 0 && m_Game.JoinedHouse == layout.Seed; // the keys as one who joined this house first sees them: no trip (one who was here and still built it goes)
            h.Seen = m_Game.OpenedKeys.VersionOf(Kind);
            int visit = Visit();
            if (joined) h.Visit = visit;
            if (visit < 0) return;
            if (Stands(layout)) GoOnVisit(h, layout);
            else
            {
                FrameBudget.Begin(HouseStep.Furniture);
                h.Build = Steps(layout, root).GetEnumerator();
            }
        }

        IEnumerable<bool> Steps(LevelLayout layout, GameObject root)
        {
            for (int i = 0; i < 2; i++) // (the loading screen first)
            {
                FrameBudget.EndFrame();
                yield return true;
            }
            foreach (var step in BuildSteps(layout, root)) yield return step;
            FrameBudget.Begin(HouseStep.Style);
            foreach (var step in VisualStyles.ReapplySteps()) yield return step; // the style on the new pieces
            if (!Walked || !m_Game.IsServerSide || !root.TryGetComponent<NavMeshSurface>(out var surface)) yield break;
            FrameBudget.Begin(HouseStep.NavBake);
            for (var bake = GameWalls.Rebake(surface); bake.MoveNext();) yield return true;
            PopulateServer(layout);
        }

        void GoOnVisit(HousePlatform h, LevelLayout layout)
        {
            int visit = Visit();
            if (visit == h.Visit || layout == null || !Stands(layout)) return;
            h.Visit = visit;
            var me = LocalPlayer;
            if (me != null) me.Placement.TeleportOwner(Arrival(layout, (int)(me.ClientId % 64)), Quaternion.identity);
        }
    }
}
