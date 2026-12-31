using Stealth.Level;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// The furniture showroom of the cheat panel (<see cref="FurnitureShowroom"/>, <see cref="CheatPlatforms.AddShowroom"/>):
    /// one of every piece the game has on a platform by the house (<see cref="GamePlatform"/>).
    /// </summary>
    public sealed class GameShowroom : GamePlatform
    {
        internal GameShowroom(GameManager owner) : base(owner) { }

        protected override OpenKind Kind => OpenKind.Showroom;
        protected override int Key(int visit) => OpenKeys.Showroom(visit);
        internal override string NameKey => "cheats.showroom";
        protected override bool Stands(LevelLayout layout) => layout.Showroom.width > 0f;

        /// <summary>Server, cheat: the showroom goes up by the house (if it does not stand yet) and everyone is sent onto it.</summary>
        public void ShowroomServer() => VisitServer();

        protected override IEnumerable<bool> BuildSteps(LevelLayout layout, GameObject root)
        {
            // every piece the game has: the themed ones are loaded now (a superset of the house's own: nothing of it is let go)
            foreach (var step in m_Game.Art.LoadSteps(FurnitureShowroom.Kinds(), FurnitureShowroom.Looks(), true)) yield return step;
            FrameBudget.Begin(HouseStep.Props);
            yield return true;
            CheatPlatforms.AddShowroom(m_Game.Art, layout, root);
            yield return true;
        }

        protected override Vector3 Arrival(LevelLayout layout, int player) =>
            FurnitureShowroom.Arrival(FurnitureShowroom.Origin(layout.SizeX, layout.Floors), player, Pieces(layout));

        /// <summary>How many pieces stand in the showroom (from its platform's size: the same count every peer placed).</summary>
        static int Pieces(LevelLayout layout)
        {
            int columns = Mathf.RoundToInt((layout.Showroom.width - 2f * FurnitureShowroom.Border) / FurnitureShowroom.Step) + 1;
            int rows = Mathf.RoundToInt((layout.Showroom.height - 2f * FurnitureShowroom.Border) / FurnitureShowroom.Step) + 1;
            return columns * rows;
        }
    }
}
