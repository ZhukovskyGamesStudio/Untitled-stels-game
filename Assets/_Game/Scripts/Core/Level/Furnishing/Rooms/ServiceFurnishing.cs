using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms of work on things: the garage's workshop hall and paint booth, the storage, the robots' charging room.
    /// </summary>
    internal sealed class ServiceFurnishing : RoomFurnishing
    {
        public ServiceFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.ChargingStation: return ChargingStationWall(s, roll);
                case RoomType.Workshop: return WorkshopWall(s, roll);
                case RoomType.PaintBooth: return PaintBoothWall(s, roll);
                case RoomType.Storage: return StorageWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.ChargingStation: return ChargingStationAnchor(room, s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.ChargingStation: ChargingStationIsland(s); return;
                case RoomType.Workshop: WorkshopIsland(s, roll); return;
                case RoomType.PaintBooth: PaintBoothIsland(s); return;
                case RoomType.Storage: StorageIsland(s); return;
            }
        }

        float WorkshopWall(GroupSpot s, int roll)
        {
            // the benches and machines along the walls behind the bays: a real shop's equipment list
            if (roll < 22) { s.Single(PropKind.ToolChest, 1.2f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.ToolChest) + 0.1f, 1.06f)); return 1.2f; } // (in front of the hutch at the back of its top: garage_shop.py)
            if (roll < 34) return s.Single(PropKind.TireRack, 2.1f);
            if (roll < 42) return s.Single(PropKind.TireChanger, 1.2f);
            if (roll < 50) return s.Single(PropKind.WheelBalancer, 1.2f);
            if (roll < 56) return s.Single(PropKind.AirCompressor, 1.3f);
            if (roll < 64) { s.Single(PropKind.OilDrums, 1.25f); return 1.25f; }
            if (roll < 70) return s.Single(PropKind.WeldingCart, 0.7f);
            if (roll < 76) return s.Single(PropKind.EngineHoist, 1.0f);
            if (roll < 86) { s.Single(PropKind.WorkTable, 1.7f); s.Item(s.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.WorkTable), DeskTop + 0.005f)); return 1.7f; }
            if (roll < 93) return s.Hung(PropKind.HoseReel, 0.6f);
            { s.Single(PropKind.MetalShelving, 1.85f); if (Chance(0.7)) s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.MetalShelving), IslandPlacer.StorageDecks[Rng.Next(3)])); return 1.85f; }
        }

        void WorkshopIsland(GroupSpot s, double roll)
        {
            // loose things on the floor between the bays and the benches
            if (roll < 0.3) s.Add(PropKind.TireStack, s.P(0, 0), 0);
            else if (roll < 0.55) { s.Add(PropKind.EngineStand, s.P(0, 0), s.Face); s.Item(s.P(-0.2f, 0, 1.14f)); }
            else if (roll < 0.75) s.Add(PropKind.OilDrain, s.P(0, 0), 0);
            else if (roll < 0.9) s.Add(PropKind.FloorJack, s.P(0, 0), s.Face);
            else { s.Add(PropKind.TireStack, s.P(-0.45f, 0), 0); s.Add(PropKind.TireStack, s.P(0.45f, 0), 0); }
        }

        float PaintBoothWall(GroupSpot s, int roll)
        {
            if (roll < 50) { s.Single(PropKind.PaintRack, 1.45f); s.Item(s.P(-0.3f, PropFootprints.BackOf(PropKind.PaintRack), 0.95f)); return 1.45f; }
            if (roll < 70) return s.Single(PropKind.ToolChest, 1.2f);
            if (roll < 85) return s.Hung(PropKind.HoseReel, 0.6f);
            return s.Single(PropKind.TireStack, 0.85f);
        }

        void PaintBoothIsland(GroupSpot s)
        {
            // the car being painted, lengthwise in the booth
            s.Add(PropKind.CarParked, s.P(0, 0), s.AlongU);
        }

        float StorageWall(GroupSpot s, int roll)
        {
            if (Layout.PlanKind == HouseKind.Garage && roll < 30) return s.Single(PropKind.TireRack, 2.1f); // the parts store keeps tyres too
            if (roll < 86)
            {
                // empty pallet racks all round (no boxes on them: the decks are for loot): now and then a thing
                // on an upper deck from the start, the bottom deck for the workers — three places along it
                s.Add(PropKind.StorageRack, s.P(0, PropFootprints.BackOf(PropKind.StorageRack)), s.Face);
                if (Chance(0.5)) s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.StorageRack), ShelfLevels[1 + Rng.Next(2)]));
                foreach (float along in new[] { -0.62f, 0f, 0.62f })
                    s.Drops.Add(new StorageDrop { Spot = s.P(along, PropFootprints.BackOf(PropKind.StorageRack), Enemies.CargoMotion.ShelfTop + 0.02f), Facing = -s.N, Shelf = true });
                return 2.05f;
            }
            // the rest of the walls: boxes, drums, crates
            if (roll < 91) { s.Add(PropKind.Boxes, s.P(-0.2f, 0.45f), s.Face + Rng.Next(4) * 90f); return 1.2f; }
            if (roll < 95) return s.Single(PropKind.DrumPair, 0.95f);
            if (roll < 98) { s.Single(PropKind.CrateStack, 1.25f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.CrateStack), 1.385f)); return 1.25f; }
            return s.Single(PropKind.RollingCage, 0.95f);
        }

        void StorageIsland(GroupSpot s)
        {
            // a wrapped pallet and a stack of boxes by the pile
            s.Add(PropKind.Pallet, s.P(0, 0), Rng.Next(2) * 90f);
            s.Add(PropKind.Boxes, s.P(0.2f, 1.2f), s.Face);
        }

        float ChargingStationWall(GroupSpot s, int roll)
        {
            if (roll < 28) return s.Single(PropKind.BatteryStack, 0.95f);
            if (roll < 46) return s.Single(PropKind.ScrapShrine, 1.5f);
            if (roll < 62) return s.Hung(PropKind.ConduitGrowth, 1.3f);
            if (roll < 78) { s.Add(PropKind.CableMass, s.P(0, 0.65f), s.Face, solid: false); return 2.1f; }
            if (roll < 88) return s.Single(PropKind.ChargingDock, 1.2f); // a spare dock
            return s.Row(PropKind.BatteryStack, 2, 0.95f);
        }

        float ChargingStationAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                // the robots' charging room: docks in pairs or alone, the generator against a wall, the humans' remnant askew
                case AnchorOption.DockPair:
                    foreach (float u in new[] { -0.62f, 0.62f }) s.Add(PropKind.ChargingDock, s.P(u, PropFootprints.BackOf(PropKind.ChargingDock)), s.Face);
                    return 2.45f;
                case AnchorOption.Dock:
                    return s.Single(PropKind.ChargingDock, 1.2f);
                case AnchorOption.Generator:
                    return s.Single(PropKind.Generator, 1.9f);
                case AnchorOption.Remnant:
                {
                    var k = ChargingRooms.Remnant(Layout.ChargingFrom.TryGetValue(room.Id, out var from) ? from : RoomType.Office);
                    var r = PropFootprints.FootprintOf(k);
                    s.Add(k, s.P(0f, PropFootprints.BackOf(k) + 0.15f), s.Face + (Chance(0.5) ? 14f : -14f));
                    return r.width + 0.5f;
                }
            }
            return 0f;
        }

        void ChargingStationIsland(GroupSpot s)
        {
            // the generator in the middle; later islands: battery stacks back to back
            if (!GeneratorPlaced) { s.Add(PropKind.Generator, s.P(0, 0), s.Face); return; }
            s.Add(PropKind.BatteryStack, s.P(0, 0.31f), s.Face);
            s.Add(PropKind.BatteryStack, s.P(0, -0.31f), s.Back);
        }
    }
}
