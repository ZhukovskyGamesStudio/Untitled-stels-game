using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The cheat platforms beside the house (F4 panel): the furniture showroom, the robot zoo and the nurse's ward.
    /// </summary>
    public static class CheatPlatforms
    {
        /// <summary>
        /// The cheat's furniture showroom added to the standing house (<see cref="FurnitureShowroom"/>; every peer, the same):
        /// a flat grey platform with lamps over it and an unseen wall round it, and one of every piece of furniture on a
        /// grid — each appended to the layout's props, so it is placed, indexed and used like the house's own. A piece
        /// that would sink into the platform (what hangs on a wall: its pivot is its middle) is lifted onto it. Nothing if it stands already.
        /// </summary>
        public static void AddShowroom(LevelArt art, LevelLayout layout, GameObject root)
        {
            if (art == null || layout == null || root == null || layout.Showroom.width > 0f) return;
            var pieces = FurnitureShowroom.Pieces();
            pieces.RemoveAll(p => art.Prop(p.kind, p.look) == null);
            int count = pieces.Count;
            var origin = FurnitureShowroom.Origin(layout.SizeX, layout.Floors);
            var area = FurnitureShowroom.Area(origin, count);
            var site = new BuildSite(art, layout) { Root = root.transform };
            var props = new PropPlacer(site);
            var centre = new Vector3(area.center.x, origin.y, area.center.y);
            if (art.ShowroomFloor != null)
                site.Block(art.ShowroomFloor, "ShowroomFloor", centre + Vector3.down * (FurnitureShowroom.Thickness / 2f), new Vector3(area.width, FurnitureShowroom.Thickness, area.height));
            if (art.Fence != null)
            {
                // nobody walks off the edge
                site.Block(art.Fence, "ShowroomFence", centre + new Vector3(0f, 4f, -area.height / 2f - 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "ShowroomFence", centre + new Vector3(0f, 4f, area.height / 2f + 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "ShowroomFence", centre + new Vector3(-area.width / 2f - 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
                site.Block(art.Fence, "ShowroomFence", centre + new Vector3(area.width / 2f + 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
            }
            if (art.ShowroomLamp != null)
                foreach (var at in FurnitureShowroom.Lamps(origin, count)) site.Place(art.ShowroomLamp, "ShowroomLamp", at, Quaternion.identity);
            for (int k = 0; k < count; k++)
            {
                int i = layout.Props.Count;
                var spot = FurnitureShowroom.Spot(origin, k, count);
                layout.Props.Add(new PropPlacement { Kind = pieces[k].kind, Look = pieces[k].look, Position = spot, RotationY = 180f });
                var go = props.PlaceProp(i);
                if (go == null) continue;
                // what would sink into the platform is lifted onto it (a wall clock's pivot is its middle); what hangs
                // over the floor in a room (a punching bag) hangs here too
                float low = float.MaxValue;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) low = Mathf.Min(low, r.bounds.min.y);
                if (low < origin.y - 0.01f)
                {
                    spot.y += origin.y - low;
                    go.transform.position = spot;
                    layout.Props[i] = new PropPlacement { Kind = pieces[k].kind, Look = pieces[k].look, Position = spot, RotationY = 180f };
                }
                ActiveLevel.AddProp(go);
                // its name on a little sign at the corner of its cell, by the aisle: E copies it
                Sign(site, pieces[k].kind + PropLooks.Suffix(pieces[k].look), FurnitureShowroom.Spot(origin, k, count) + FurnitureShowroom.SignOffset, k);
            }
            layout.Showroom = area;
            layout.ShowroomY = origin.y;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// The cheat's robot zoo added to the standing house (<see cref="RobotZoo"/>; every peer, the same): a platform on
        /// the house's other side from the furniture showroom, a walled pen for every kind of robot with a doorway onto
        /// the walk, a lamp over each. The walks' floor is not part of the navmesh (the ceiling layer); each pen has a
        /// floor of its own that is — so a robot's navmesh ends at its pen's walls and doorway. The robots are the
        /// server's to spawn (GameManager). Nothing if it stands already.
        /// </summary>
        public static void AddZoo(LevelArt art, LevelLayout layout, GameObject root)
        {
            if (art == null || layout == null || root == null || layout.Pens.Count > 0) return;
            int count = RobotZoo.Kinds().Count;
            var origin = RobotZoo.Origin(layout.Floors, count);
            var area = RobotZoo.Area(origin, count);
            var site = new BuildSite(art, layout) { Root = root.transform };
            var centre = new Vector3(area.center.x, origin.y, area.center.y);
            const float under = 0.4f, penFloor = 0.1f, lower = 0.01f;
            // the walks: under everything, a touch lower than the pens' floors, kept out of the navmesh by its layer
            if (art.OutsideGround != null)
                site.Block(art.OutsideGround, "ZooWalk", centre + Vector3.down * (under / 2f + lower), new Vector3(area.width, under, area.height));
            if (art.Fence != null)
            {
                site.Block(art.Fence, "ZooFence", centre + new Vector3(0f, 4f, -area.height / 2f - 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "ZooFence", centre + new Vector3(0f, 4f, area.height / 2f + 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "ZooFence", centre + new Vector3(-area.width / 2f - 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
                site.Block(art.Fence, "ZooFence", centre + new Vector3(area.width / 2f + 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
            }
            for (int i = 0; i < count; i++)
            {
                var pen = RobotZoo.PenOf(origin, i, count);
                var mid = new Vector3(pen.center.x, origin.y, pen.center.y);
                if (art.ShowroomFloor != null)
                    site.Block(art.ShowroomFloor, "ZooPen", mid + Vector3.down * (penFloor / 2f), new Vector3(pen.width, penFloor, pen.height));
                if (art.WallBlock != null)
                    foreach (var (at, size) in RobotZoo.Walls(pen, LevelMetrics.WallHeight, LevelMetrics.WallThickness))
                        site.Block(art.WallBlock, "ZooWall", new Vector3(at.x, origin.y + at.y, at.z), size);
                var lamp = art.ZooLamp != null ? art.ZooLamp : art.ShowroomLamp;
                if (lamp != null) site.Place(lamp, "ZooLamp", mid + Vector3.up * RobotZoo.LampHeight, Quaternion.identity);
                layout.Pens.Add(pen);
                // the robot's name on a sign on the walk, by the pen's doorway
                Sign(site, RobotZoo.Kinds()[i].ToString(), RobotZoo.SignSpot(pen, origin.y), 100000 + i);
            }
            layout.Zoo = area;
            layout.PensY = origin.y;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// The cheat's nurse's ward added to the standing house (<see cref="NurseWard"/>; every peer, the same): a platform
        /// before the robot zoo's place with one walled room, its doorway onto a walk, a hospital bed in its back corner
        /// (the nurse finds it as she finds a bed of the house: HaulRules.NearestBed), a lamp over the room she sees by and
        /// a weak one over the walk. As in the zoo, the walk is not part of the navmesh and the room's
        /// own floor is: the nurse never leaves the room. She is the server's to spawn (GameManager). Nothing if it stands already.
        /// </summary>
        public static void AddWard(LevelArt art, LevelLayout layout, GameObject root)
        {
            if (art == null || layout == null || root == null || layout.Ward.width > 0f) return;
            var origin = NurseWard.Origin(layout.Floors);
            var area = NurseWard.Area(origin);
            var room = NurseWard.Room(origin);
            var site = new BuildSite(art, layout) { Root = root.transform };
            var centre = new Vector3(area.center.x, origin.y, area.center.y);
            const float under = 0.4f, roomFloor = 0.1f, lower = 0.01f;
            // the walk: under everything, a touch lower than the room's floor, kept out of the navmesh by its layer
            if (art.OutsideGround != null)
                site.Block(art.OutsideGround, "WardWalk", centre + Vector3.down * (under / 2f + lower), new Vector3(area.width, under, area.height));
            if (art.Fence != null)
            {
                // nobody walks off the edge
                site.Block(art.Fence, "WardFence", centre + new Vector3(0f, 4f, -area.height / 2f - 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "WardFence", centre + new Vector3(0f, 4f, area.height / 2f + 0.5f), new Vector3(area.width + 2f, 8f, 1f));
                site.Block(art.Fence, "WardFence", centre + new Vector3(-area.width / 2f - 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
                site.Block(art.Fence, "WardFence", centre + new Vector3(area.width / 2f + 0.5f, 4f, 0f), new Vector3(1f, 8f, area.height + 2f));
            }
            var mid = new Vector3(room.center.x, origin.y, room.center.y);
            if (art.ShowroomFloor != null)
                site.Block(art.ShowroomFloor, "WardRoom", mid + Vector3.down * (roomFloor / 2f), new Vector3(room.width, roomFloor, room.height));
            if (art.WallBlock != null)
                foreach (var (at, size) in RobotZoo.Walls(room, LevelMetrics.WallHeight, LevelMetrics.WallThickness))
                    site.Block(art.WallBlock, "WardWall", new Vector3(at.x, origin.y + at.y, at.z), size);
            var lamp = art.ZooLamp != null ? art.ZooLamp : art.ShowroomLamp;
            if (lamp != null) site.Place(lamp, "WardLamp", NurseWard.RoomLamp(room, origin.y), Quaternion.identity);
            if (art.ShowroomLamp != null) site.Place(art.ShowroomLamp, "WardWalkLamp", NurseWard.WalkLamp(origin), Quaternion.identity);
            // the bed: its model only — not a prop of the layout (the props' numbers are keys the peers share, and the
            // platforms go up in a different order on a peer that joins later); HaulRules.NearestBed knows the ward's bed
            // by the ward itself, model or no model
            var bed = art.Prop(PropKind.HospitalBed);
            if (bed != null) site.Place(bed, "WardBed", NurseWard.Bed(room, origin.y), Quaternion.identity);
            layout.WardArea = area;
            layout.Ward = room;
            layout.WardY = origin.y;
            Physics.SyncTransforms();
        }

        /// <summary>A name sign (<see cref="NameSign"/>) on the floor here, read from the −z side.</summary>
        static void Sign(BuildSite site, string name, Vector3 at, int index)
        {
            if (site.Art.NameSign == null) return;
            var sign = site.Place(site.Art.NameSign, "NameSign", at, Quaternion.identity).GetComponent<NameSign>();
            if (sign != null) sign.Setup(index, name);
        }
    }
}
