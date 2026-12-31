using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The breaches a driller knocks in walls (<see cref="WallBreaks"/>): the server decides and keeps a key per breach
    /// with the opened things; every peer cuts the wall when the key arrives and puts the style on again; the server
    /// bakes the navmesh anew so that robots walk through.
    /// </summary>
    public sealed class GameWalls
    {
        readonly GameManager m_Game;

        internal GameWalls(GameManager owner)
        {
            m_Game = owner;
        }

        IEnumerator<bool> m_WallRestyle;

        /// <summary>The walls this peer has broken in the house it stands in: gone with the house.</summary>
        sealed class HouseWalls
        {
            public readonly HashSet<int> Cut = new();
            public int Seen = -1;
            public IEnumerator<bool> NavRebake;
        }

        readonly Scoped<HouseWalls> m_House = new(Scope.House, () => new HouseWalls());

        /// <summary>The breaches made in this house: the wall and where on it.</summary>
        IEnumerable<(int wall, float at)> WallBreaksMade()
        {
            foreach (int key in m_Game.OpenedKeys.Of(OpenKind.Wall)) yield return OpenKeys.WallBreakOf(key);
        }

        /// <summary>Server: a driller breaks through a wall here, if the rule lets it (<see cref="WallBreaks.CanBreak"/>). True if it did.</summary>
        public bool BreakWallServer(int wall, float at)
        {
            var layout = ActiveLevel.Layout;
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || layout == null || !ActiveLevel.Ready) return false;
            at = WallBreaks.Snap(at);
            if (!WallBreaks.CanBreak(layout, wall, at, WallBreaksMade())) return false;
            if (!m_Game.OpenedKeys.Add(OpenKeys.WallBreak(wall, at))) return false;
            var w = layout.Plan.Walls[wall];
            var p = w.At(at);
            NoiseSystem.EmitServer(new Vector3(p.x, LevelLayout.FloorY(w.Floor), p.y), 16f);
            return true;
        }

        /// <summary>Every peer, every frame: the breaches whose keys have arrived are cut into the house (in the same order everywhere).</summary>
        internal void UpdateWallBreaks()
        {
            if (m_WallRestyle != null && !FrameBudget.Run(m_WallRestyle)) m_WallRestyle = null;
            var h = m_House.Value;
            if (h.NavRebake != null && !FrameBudget.Run(h.NavRebake)) h.NavRebake = null;
            var root = ActiveLevel.Root;
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedKeys.VersionOf(OpenKind.Wall) == h.Seen) return;
            h.Seen = m_Game.OpenedKeys.VersionOf(OpenKind.Wall);
            var fresh = new List<int>();
            foreach (int key in m_Game.OpenedKeys.Of(OpenKind.Wall))
                if (!h.Cut.Contains(key)) fresh.Add(key);
            if (fresh.Count == 0) return;
            fresh.Sort();
            foreach (int key in fresh)
            {
                h.Cut.Add(key);
                var (wall, at) = OpenKeys.WallBreakOf(key);
                if (wall < 0 || wall >= layout.Plan.Walls.Count || WallBreaks.OpenAt(layout.Plan, wall, at)) continue;
                WallBreaks.Cut(layout, wall, at, LevelRandom.Mix(layout.Seed, Salt.WallBreaks, key));
            }
            m_WallRestyle = VisualStyles.ReapplySteps().GetEnumerator();
            if (m_Game.IsServerSide && root.TryGetComponent<NavMeshSurface>(out var surface)) h.NavRebake = Rebake(surface);
        }

        /// <summary>Server: the navmesh baked again after a wall changed (a frame for the destroyed blocks to go, then on worker threads).</summary>
        internal static IEnumerator<bool> Rebake(NavMeshSurface surface)
        {
            FrameBudget.EndFrame();
            yield return true;
            AsyncOperation bake = null;
            foreach (var _ in NavBake.Steps(surface, op => bake = op)) yield return true;
            while (bake != null && !bake.isDone)
            {
                FrameBudget.EndFrame();
                yield return true;
            }
        }
    }
}
