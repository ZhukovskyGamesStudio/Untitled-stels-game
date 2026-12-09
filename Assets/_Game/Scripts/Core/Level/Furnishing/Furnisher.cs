using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Furniture for rooms of any size and shape (pure, part of <see cref="LevelGenerator"/>). Works on the plan's raster
    /// and the exact footprints of the models: groups stand along the walls (backs to the wall, clear of doorways,
    /// stairs and windows' sills), islands fill the middle of big rooms with aisles around them, small things take
    /// the free corners. Every room type has its own groups (after office planning guides: back-to-back desk
    /// clusters, storage walls, a kitchenette with tables, a lounge corner, cold aisles between racks).
    /// Loot spots ride on the furniture (desk tops, shelves, counters). The work is done by its parts over one
    /// <see cref="FurnishSite"/>: <see cref="RoomFurnisher"/> runs a room through <see cref="AnchorPlacer"/>,
    /// <see cref="IslandPlacer"/>, <see cref="WallFurnisher"/> and <see cref="CornerFurnisher"/>; every group goes through
    /// <see cref="PiecePlacer"/>, which asks <see cref="OpeningSpace"/> and <see cref="WalkGuard"/>.
    /// </summary>
    public sealed class Furnisher
    {
        readonly FurnishSite m_Site;

        public Furnisher(LevelLayout l, System.Random rng)
        {
            var s = m_Site = new FurnishSite(l, rng);
            s.Inside = new RoomInside(s);
            s.Placer = new PiecePlacer(s);
            s.Openings = new OpeningSpace(s);
            s.Walker = new WalkGuard(s);
            s.WallFill = new WallFurnisher(s);
            s.CornerFill = new CornerFurnisher(s);
            s.Climber = new ClimbPlacer(s);
            s.Anchors = new AnchorPlacer(s);
            s.IslandFill = new IslandPlacer(s);
            s.RoomFill = new RoomFurnisher(s);
            s.Furnishings = new FurnishingBook(s);
            s.Zoner = new FurnitureZoner(s);
            s.Openings.InitOpening(s.Plan.Floors);
            foreach (var d in l.Doorways) s.KeepDoorway(d);
            s.KeepStairs();
        }

        /// <summary>The ways up to vent grates (room → under the grate, the step's side; <see cref="DuctGrate.ClimbDir"/>).</summary>
        public Dictionary<int, (Vector3 under, Vector3 side)> Climbs => m_Site.Climbs;

        /// <summary>Reserves a spot (the hatch, player spawns) before the furniture comes.</summary>
        public void Reserve(int floor, Vector3 centre, float half) => m_Site.Keep(floor, centre - new Vector3(half, 0, half), centre + new Vector3(half, 0, half));

        /// <summary>
        /// A doorway was widened or slid along its wall after this furnisher was made (the vault's door): its new place stays
        /// free too, and the walk grid of the bare building (which knew the old one) is made again on the next check.
        /// </summary>
        public void DoorwayMoved(Doorway d)
        {
            m_Site.KeepDoorway(d);
            m_Site.WalkFree = null;
            m_Site.WalkOwner = null;
        }

        /// <summary>Puts one piece where it is told, outside the rooms' groups (the hatch, a feature's piece): never taken out.</summary>
        public void Put(PlanRoom room, PropKind k, Vector3 p, float yaw) => m_Site.Placer.Put(room, k, p, yaw);

        /// <summary>Under every high vent, on both sides, an ordinary desk against the wall to climb (<see cref="PiecePlacer.PlaceVentDesks"/>).</summary>
        public void PlaceVentDesks() => m_Site.Placer.PlaceVentDesks();

        /// <summary>Furnishes one room: islands first in big rooms, then the walls, then the corners.</summary>
        public void FurnishRoom(PlanRoom room) => m_Site.RoomFill.FurnishRoom(room);

        /// <summary>The robots' machines and stock in the place of some pieces (<see cref="FurnitureZoner"/>).</summary>
        public void ZoneFurniture() => m_Site.Zoner.ZoneFurniture();

        /// <summary>Rooms whose middle cannot be walked to from the hatch (walls, doorways, stairs, furniture placed so far).</summary>
        public List<PlanRoom> Unreached() => m_Site.Walker.Unreached();

        /// <summary>A walker as wide as a robot gets from the hatch to every room: the groups that wall rooms off go (<see cref="WalkGuard.EnsureWalkable"/>).</summary>
        public void EnsureWalkable() => m_Site.Walker.EnsureWalkable();

        /// <summary>A kitchen whose fridge had to go gets one back; true if one was put back (then check the walking again).</summary>
        public bool RestoreFridges() => m_Site.Walker.RestoreFridges();

        /// <summary>Takes the walk grid of the bare building from another furnisher of the same layout (it is built only once).</summary>
        public void ShareWalk(Furnisher other)
        {
            if (other.m_Site.Layout != m_Site.Layout) return;
            m_Site.WalkFree = other.m_Site.WalkFree;
            m_Site.WalkOwner = other.m_Site.WalkOwner;
        }
    }
}
