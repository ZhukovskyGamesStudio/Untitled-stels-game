using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's signs (<see cref="Wayfinding"/>): one hung at the mouth of every arm of a corridor fork
    /// (<see cref="WaySign"/>) and the floor's number in every stairwell (<see cref="FloorSign"/>). Decoration on every peer,
    /// from the plan alone; their plates merge with the shell
    /// (<see cref="PropBatches"/>: «StairNumber», not «Floor…», which is a slab's name).
    /// </summary>
    public sealed class WaySignPlacer : SiteBuilder
    {
        public WaySignPlacer(BuildSite site) : base(site) { }

        internal void PlaceSigns()
        {
            PlaceRoomPlates();
            var ways = Wayfinding.Of(Layout);
            if (ways == null) return;
            if (Art.WaySign != null)
                for (int i = 0; i < ways.Posts.Count; i++)
                {
                    var p = ways.Posts[i];
                    var go = Place(Art.WaySign, $"WaySign_{i}", p.Position, Quaternion.LookRotation(p.Facing));
                    if (go.TryGetComponent<WaySign>(out var sign)) sign.Show(p, Layout.Ground);
                }
            if (Art.FloorSign != null)
                for (int i = 0; i < ways.Plates.Count; i++)
                {
                    var p = ways.Plates[i];
                    var go = Place(Art.FloorSign, $"StairNumber_{i}", p.Position, Quaternion.LookRotation(p.Facing));
                    if (go.TryGetComponent<FloorSign>(out var sign)) sign.Show(p.Number);
                }
        }

        /// <summary>The plate by every room's door (<see cref="RoomPlates"/>); what hangs over a doorway keeps the pipes off it.</summary>
        void PlaceRoomPlates()
        {
            if (Art.RoomPlate == null) return;
            var plates = RoomPlates.Of(Layout);
            for (int i = 0; i < plates.Count; i++)
            {
                var p = plates[i];
                var go = Place(Art.RoomPlate, $"RoomPlate_{i}", p.Position, Quaternion.LookRotation(p.Facing));
                if (go.TryGetComponent<RoomPlate>(out var plate)) plate.Show(p);
                if (p.Over)
                    Shell.Signs.Add(new WallSign { Center = p.Position - p.Facing * (LevelMetrics.WallThickness / 2f + 0.006f), Along = Vector3.Cross(Vector3.up, p.Facing), Floor = p.Floor, HalfWidth = RoomPlates.HalfWidth, HalfHeight = RoomPlates.HalfHeight });
            }
        }
    }
}
