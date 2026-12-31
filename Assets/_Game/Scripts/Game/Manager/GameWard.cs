using Stealth.Enemies;
using Stealth.Level;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The nurse's ward of the cheat panel (<see cref="NurseWard"/>, <see cref="CheatPlatforms.AddWard"/>): one room on a
    /// platform by the house (<see cref="GamePlatform"/>), the players on the walk before it. The server bakes the navmesh
    /// again (the room's floor is new) and then puts a nurse into the room.
    /// </summary>
    public sealed class GameWard : GamePlatform
    {
        internal GameWard(GameManager owner) : base(owner) { }

        protected override OpenKind Kind => OpenKind.Ward;
        protected override int Key(int visit) => OpenKeys.Ward(visit);
        internal override string NameKey => "cheats.ward";
        protected override bool Walked => true;
        protected override bool Stands(LevelLayout layout) => layout.Ward.width > 0f;

        /// <summary>Server, cheat: the ward goes up by the house (if it does not stand yet) and everyone is sent to its walk.</summary>
        public void WardServer() => VisitServer();

        protected override IEnumerable<bool> BuildSteps(LevelLayout layout, GameObject root)
        {
            // the bed is a themed piece: loaded now if this house has none, with the house's own list (LoadSteps
            // replaces what is wanted: the bed alone would let the house's pieces go at the next release)
            var kinds = new HashSet<PropKind>(HouseManifest.PropKinds(layout));
            kinds.UnionWith(NurseWard.Furniture);
            foreach (var step in m_Game.Art.LoadSteps(kinds, HouseManifest.Looks(layout), true)) yield return step;
            FrameBudget.Begin(HouseStep.Props);
            CheatPlatforms.AddWard(m_Game.Art, layout, root);
            yield return true;
        }

        protected override Vector3 Arrival(LevelLayout layout, int player) => NurseWard.Arrival(NurseWard.Origin(layout.Floors), player);

        /// <summary>Server: the nurse into her room (once per house: a second visit finds her as she was left).</summary>
        protected override void PopulateServer(LevelLayout layout)
        {
            var pose = NurseWard.Nurse(layout.Ward, layout.WardY);
            var at = pose.position;
            if (NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
            m_Game.SpawnRobotServer(RobotKind.Nurse, at, pose.rotation);
            Debug.Log("[Game] Nurse's ward: the nurse is in");
        }
    }
}
