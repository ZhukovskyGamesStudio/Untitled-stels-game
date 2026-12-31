using Stealth.Level;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The robot zoo of the cheat panel (<see cref="RobotZoo"/>, <see cref="CheatPlatforms.AddZoo"/>): one robot of every
    /// kind, each in a pen of its own, on a platform by the house (<see cref="GamePlatform"/>). The server bakes the navmesh
    /// again (the pens' floors are new) and then fills the pens.
    /// </summary>
    public sealed class GameZoo : GamePlatform
    {
        internal GameZoo(GameManager owner) : base(owner) { }

        protected override OpenKind Kind => OpenKind.Zoo;
        protected override int Key(int visit) => OpenKeys.Zoo(visit);
        internal override string NameKey => "cheats.zoo";
        protected override bool Walked => true;
        protected override bool Stands(LevelLayout layout) => layout.Pens.Count > 0;

        /// <summary>Server, cheat: the zoo goes up by the house (if it does not stand yet) and everyone is sent to it.</summary>
        public void ZooServer() => VisitServer();

        protected override IEnumerable<bool> BuildSteps(LevelLayout layout, GameObject root)
        {
            FrameBudget.Begin(HouseStep.Props);
            CheatPlatforms.AddZoo(m_Game.Art, layout, root);
            yield return true;
        }

        protected override Vector3 Arrival(LevelLayout layout, int player)
        {
            int count = layout.Pens.Count;
            return RobotZoo.Arrival(RobotZoo.Origin(layout.Floors, count), player, count);
        }

        /// <summary>Server: one robot of every kind into its pen (once per house: a second visit finds them as they were left).</summary>
        protected override void PopulateServer(LevelLayout layout)
        {
            var kinds = RobotZoo.Kinds();
            for (int i = 0; i < kinds.Count && i < layout.Pens.Count; i++)
            {
                var pose = RobotZoo.Spot(kinds[i], layout.Pens[i]);
                var at = pose.position + Vector3.up * layout.PensY;
                bool hangs = pose.position.y > 0.01f;
                if (!hangs && NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
                m_Game.SpawnRobotServer(kinds[i], at, pose.rotation);
            }
            Debug.Log($"[Game] Robot zoo: {Mathf.Min(kinds.Count, layout.Pens.Count)} pens filled");
        }
    }
}
