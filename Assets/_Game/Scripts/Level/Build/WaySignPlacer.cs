using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's signs (<see cref="Wayfinding"/>): one hung at the mouth of every arm of a corridor fork
    /// (<see cref="WaySign"/>) and the floor's number in every stairwell (<see cref="FloorSign"/>), all of the house's one
    /// design (<see cref="HospitalProfile.SignsOf"/>). Decoration on every peer,
    /// from the plan alone; their plates merge with the shell
    /// (<see cref="PropBatches"/>: «StairNumber», not «Floor…», which is a slab's name).
    /// </summary>
    public sealed class WaySignPlacer : SiteBuilder
    {
        public WaySignPlacer(BuildSite site) : base(site) { }

        internal IEnumerable<bool> PlaceSigns()
        {
            foreach (var step in PlaceRoomPlates()) yield return step;
            var ways = Wayfinding.Of(Layout);
            if (ways == null) yield break;
            GameObject hung = OfDesign(Art.WaySigns), number = OfDesign(Art.FloorSigns);
            if (hung != null)
                for (int i = 0; i < ways.Posts.Count; i++)
                {
                    if (FrameBudget.Over) yield return true;
                    var p = ways.Posts[i];
                    var (tilt, lost, dusty, roll) = SignWear.OfPost(Layout.Seed, i, p.Rows.Count);
                    var go = Place(hung, $"WaySign_{i}", p.Position, Quaternion.LookRotation(p.Facing) * Quaternion.Euler(0f, 0f, tilt));
                    if (!go.TryGetComponent<WaySign>(out var sign)) continue;
                    sign.Show(p, Layout);
                    sign.Wear(lost, roll, dusty);
                }
            if (number != null)
                for (int i = 0; i < ways.Plates.Count; i++)
                {
                    if (FrameBudget.Over) yield return true;
                    var p = ways.Plates[i];
                    var go = Place(number, $"StairNumber_{i}", p.Position, Quaternion.LookRotation(p.Facing));
                    if (go.TryGetComponent<FloorSign>(out var sign)) sign.Show(p.Number);
                }
        }

        /// <summary>The sign of the house's design among a sign's prefabs (in the order of <see cref="SignDesign"/>).</summary>
        GameObject OfDesign(GameObject[] designs)
        {
            int k = (int)HospitalProfile.SignsOf(Layout.Seed);
            return designs != null && k < designs.Length ? designs[k] : null;
        }

        /// <summary>The plate by every room's door (<see cref="RoomPlates"/>); what hangs over a doorway keeps the pipes off it.</summary>
        IEnumerable<bool> PlaceRoomPlates()
        {
            var plates = RoomPlates.Of(Layout);
            var prefab = plates.Count > 0 ? OfDesign(Art.RoomPlates) : null;
            if (prefab == null) yield break;
            for (int i = 0; i < plates.Count; i++)
            {
                if (FrameBudget.Over) yield return true;
                var p = plates[i];
                var go = Place(prefab, $"RoomPlate_{i}", p.Position, Quaternion.LookRotation(p.Facing));
                if (go.TryGetComponent<RoomPlate>(out var plate)) plate.Show(p);
                if (p.Over)
                    Shell.Signs.Add(new WallSign { Center = p.Position - p.Facing * (LevelMetrics.WallThickness / 2f + 0.006f), Along = Vector3.Cross(Vector3.up, p.Facing), Floor = p.Floor, HalfWidth = RoomPlates.HalfWidth, HalfHeight = RoomPlates.HalfHeight });
            }
        }
    }
}
