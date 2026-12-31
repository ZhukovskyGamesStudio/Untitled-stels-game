using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Lays the architecture of a visual style onto the house (pure, unit tested): trims along every wall face, panels,
    /// pipes and light strips around windows and openings, frames at doorways, beams under the ceilings that avoid the
    /// lamps and the stair holes, finish quads on floors and walls with windows cut out. Each subject has its own planner
    /// (<see cref="WallFaceDecor"/>, <see cref="OpeningDecor"/>, <see cref="CeilingDecor"/>, <see cref="FloorDecor"/>,
    /// <see cref="WallThingDecor"/>, <see cref="RuinDecor"/>, <see cref="HouseTraces"/>) over the shared <see cref="DecorGeometry"/> and <see cref="DecorLooks"/>.
    /// </summary>
    public static class ArchitecturePlanner
    {
        /// <summary>Every piece of the style's architecture for this house, subject by subject.</summary>
        public static List<DecorPiece> Plan(LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            var list = new List<DecorPiece>();
            foreach (var _ in PlanSteps(shell, layout, g, list)) { }
            return list;
        }

        /// <summary>
        /// The same into <paramref name="list"/> a wall face, then a subject at a time. On the main thread: it asks materials for
        /// their names and pictures. The house may change between two steps (a wall broken through): whoever takes them starts anew then.
        /// </summary>
        public static IEnumerable<bool> PlanSteps(LevelShell shell, LevelLayout layout, StyleGeometry g, List<DecorPiece> list)
        {
            if (shell == null || g == null) yield break;
            var switches = layout != null ? UtilityPlan.SwitchSpots(layout, shell) : null;
            var ways = Wayfinding.Of(layout);
            var hung = g.Handrail ? WallFaceDecor.HandrailBreaks(shell, layout) : null;
            var rails = new List<WallFaceDecor.RailRun>();
            foreach (var face in shell.Walls.ToArray())
            {
                if (WallFaceDecor.InVault(face, layout)) WallFaceDecor.PlanVaultFace(list, face);
                else
                {
                    var room = DecorLooks.RoomOf(face, layout);
                    WallFaceDecor.PlanFace(list, face, shell, g, DecorLooks.LookOf(face, layout, g), switches, DecorLooks.CeilingOver(face, layout, g), WallFaceDecor.CoveOf(room, layout, g),
                        layout != null && layout.InBasement(room), ways?.StripeOf(face, room), hung, hung != null && room != null && room.Type == RoomType.Corridor ? rails : null, layout);
                }
                yield return true;
            }
            WallFaceDecor.PlanHandrails(list, rails);
            if (g.Handrail && layout != null)
                foreach (bool step in WallFaceDecor.PlanCornerGuards(list, shell, layout)) yield return step;
            foreach (bool step in WallFaceDecor.PlanPosts(list, shell, g, layout)) yield return step;
            yield return true;
            foreach (var o in shell.Openings) OpeningDecor.PlanOpening(list, o, g, layout);
            yield return true;
            if (g.Wall != null || (g.RoomLooks != null && g.RoomLooks.Length > 0))
                foreach (var o in shell.Openings) OpeningDecor.PlanReveals(list, o, g, layout);
            yield return true;
            if (g.Ceiling != CeilingKind.None && layout != null) CeilingDecor.PlanCeilings(list, layout, g.Ceiling, g);
            yield return true;
            if (g.CeilingFinish != null && layout != null) CeilingDecor.PlanCeilingFinish(list, shell, layout);
            yield return true;
            if (layout != null) CeilingDecor.PlanRoomCeilings(list, shell, layout, g);
            yield return true;
            if (layout != null) FloorDecor.PlanThresholds(list, shell, layout, g);
            yield return true;
            if (layout != null && g.ThingChance > 0f)
                foreach (bool step in WallThingDecor.PlanThings(list, shell, layout, g)) yield return step;
            yield return true;
            // (rooms with a floor of their own get it even where the style keeps the bare slab: the shop's epoxy, Data/Styles/Houses/Garage)
            if (layout != null && (layout.VaultRoom >= 0 || g.RoomFloors != null && g.RoomFloors.Length > 0))
            {
                foreach (bool step in FloorDecor.PlanFloors(list, shell, layout, g)) yield return step;
            }
            else if (g.Floor != null)
                foreach (var r in shell.Floors)
                {
                    var size = r.Max - r.Min;
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.FloorFinish,
                        Position = new Vector3((r.Min.x + r.Max.x) / 2f, r.Y + 0.008f, (r.Min.y + r.Max.y) / 2f),
                        Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                        Scale = new Vector3(size.x, size.y, 1f),
                        Surface = new Vector4(size.x, size.y, r.Min.x, r.Min.y),
                    });
                }
            if (layout == null) yield break;
            foreach (bool step in RuinDecor.PlanDecay(list, shell, layout, g)) yield return step;
            yield return true;
            RuinDecor.PlanDead(list, shell, layout);
            yield return true;
            foreach (bool step in HouseTraces.Plan(list, shell, layout, g)) yield return step;
        }
    }
}
