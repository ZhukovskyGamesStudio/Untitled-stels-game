using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furniture of the zones (Docs/HouseZones.md): the living rooms keep what the people left; in the workshop the
    /// robots have begun to take it apart and sort it — racks, crate stacks, cages in the place of some human pieces; the
    /// core is what they took the house for, their machines in the place of most (the hospital mends and remakes robots,
    /// the offices compute, the station makes power…); the dead rooms keep their furniture, some of it junk now. A piece is
    /// swapped for one that fits in its footprint, its back where the old one's was: the walk round the room stays as it was.
    /// </summary>
    public sealed partial class Furnisher
    {
        /// <summary>Of the core's pieces so many are swapped for machines (the rest: what the humans left).</summary>
        const double CoreMachines = 0.65;
        /// <summary>Of the workshop's pieces so many are swapped for sorted stock.</summary>
        const double WorkshopStock = 0.35;
        /// <summary>Of a dead room's pieces so many are swapped for junk.</summary>
        const double DeadJunk = 0.2;
        /// <summary>Tries at a piece that fits in the old one's footprint.</summary>
        const int SwapTries = 6;

        /// <summary>The swaps' own stream (the rest of the furnishing draws as it did without zones).</summary>
        System.Random m_ZoneRng;
        System.Random ZoneRng => m_ZoneRng ??= new System.Random(LevelRandom.Mix(m_L.Seed, Salt.ZoneFurniture, 0));

        /// <summary>
        /// What is never swapped: the pieces something else is placed on or in later — desks and tables (terminals, the
        /// point of interest), counters, sofas and big shelves (the point of interest), crates (searched) — and the hospital's
        /// and the garage's own equipment.
        /// </summary>
        static readonly HashSet<PropKind> Kept = new()
        {
            PropKind.Desk, PropKind.StandingDesk, PropKind.ExecutiveDesk, PropKind.SupervisorDesk, PropKind.DoctorDesk, PropKind.ConsoleDesk,
            PropKind.ReceptionDesk, PropKind.Terminal, PropKind.Crate, PropKind.MeetingTable, PropKind.ConferenceTable, PropKind.DiningTable,
            PropKind.ReadingTable, PropKind.PokerTable, PropKind.PingPongTable, PropKind.PoolTable, PropKind.AirHockey, PropKind.Foosball,
            PropKind.SectionalSofa, PropKind.Sofa, PropKind.StudioCouch, PropKind.Daybed, PropKind.BenchIsland, PropKind.Shelf,
            PropKind.MetalShelving, PropKind.LabBench, PropKind.LabIsland, PropKind.BloodAnalyser, PropKind.BiosafetyCabinet, PropKind.RobotTable, PropKind.WorkTable, PropKind.BarCounter, PropKind.MixingDesk,
            PropKind.Credenza, PropKind.AvCredenza, PropKind.HallBench, PropKind.TireRack, PropKind.PaintRack, PropKind.StorageRack,
            PropKind.SurgicalTable, PropKind.SurgicalLights, PropKind.CtScanner, PropKind.XrayMachine, PropKind.Fridge, PropKind.AutopsyTable, PropKind.AutopsyTableCovered,
            PropKind.RoundTable, PropKind.NurseStationDesk, PropKind.HospitalBed, PropKind.BedHeadwall, PropKind.WaitingSeats,
            PropKind.LiftCar, PropKind.LiftEmpty, PropKind.CarParked, PropKind.CarHoodOpen, PropKind.CarOnStands, PropKind.Workbench,
            PropKind.PharmacyCounter, PropKind.PharmacyCounterBow, PropKind.PharmacyShelf, PropKind.PharmacyShelfWood, PropKind.PharmacyGondola,
            PropKind.PharmacySteelShelf, PropKind.PharmacyTable, PropKind.DrugDispenser,
            PropKind.IcuBed, PropKind.IcuBoom, PropKind.Ventilator, PropKind.InfusionPole, PropKind.PatientRecliner, PropKind.IcuWallCounter,
            PropKind.GlassPartition, PropKind.LouvredCupboard, PropKind.AdvancedPc, PropKind.TallStool,
            PropKind.DentalChair, PropKind.DentalCounter, PropKind.DentalPartition, PropKind.DentalReception, PropKind.Aquarium, // (a dental clinic's own: the chair is the surgery)
            PropKind.EyeExamUnit, PropKind.VisionChart, PropKind.OpticalReception, PropKind.FrameDisplayWall, // (an eye clinic's own: the unit and its chart are the room)
        };

                /// <summary>The room takes the furniture of its zone: not a corridor, the robots' own rooms, the intensive care and the archive (only their own pieces), the vault, the shop's bays and booth (the cars there are the robots' work already), nor the test house of every room type.</summary>
        bool Zoned(PlanRoom room) => m_L.Zones != null && m_L.Kind != HouseKind.TestRooms && !RoomTraits.Circulation(room.Type)
            && room.Id != m_L.VaultRoom && room.Type is not (RoomType.ChargingStation or RoomType.Storage or RoomType.IntensiveCare or RoomType.Archive)
            && !(m_L.PlanKind == HouseKind.Garage && room.Type is RoomType.Workshop or RoomType.PaintBooth);

        /// <summary>
        /// Once every room is furnished (before the walk is checked): swaps some pieces by their room's zone, each for one of
        /// the zone's that fits in its footprint, its back where the old one's back was. Placed whole as they were, the rooms
        /// are furnished as without zones; the new pieces only take less room (never taller where a window or a hung thing
        /// needs the height, never opening where nothing opened). The loot spots on a swapped piece go, one lies on the floor
        /// before the new one instead.
        /// </summary>
        public void ZoneFurniture()
        {
            if (m_L.Zones == null || m_L.Kind == HouseKind.TestRooms) return;
            // how many of a kind each room has: a swap keeps to Furnisher.CapOf (one hand truck a room)
            var have = new Dictionary<(int room, PropKind kind), int>();
            foreach (var q in m_L.Props)
                if (m_P.RoomAt(q.Position + Vector3.up * 0.3f) is PlanRoom r) have[(r.Id, q.Kind)] = have.TryGetValue((r.Id, q.Kind), out int n) ? n + 1 : 1;
            for (int i = 0; i < m_L.Props.Count; i++)
            {
                var p = m_L.Props[i];
                int floor = LevelLayout.FloorOf(p.Position.y + 0.1f);
                // a piece of a group, standing on the floor (not on a top or up on a wall), in someone's way, measured the
                // same by the walk and by the fit, not a piece something is placed on later
                if (i >= m_GroupOf.Count || m_GroupOf[i] < 0 || p.Scale is > 0f and < 0.999f || Mathf.Abs(p.Position.y - LevelLayout.FloorY(floor)) > 0.05f
                    || OnWall.Contains(p.Kind) || Hung.Contains(p.Kind) || !InTheWay(p.Kind) || Kept.Contains(p.Kind) || !Foot.ContainsKey(p.Kind)
                    || m_L.IsClimbPiece(p.Position)) continue;
                if (m_P.RoomAt(p.Position + Vector3.up * 0.3f) is not PlanRoom room || !Zoned(room)) continue;
                // what makes the room that room stays (the meeting room's table, the station's counter): the robots use it
                // and so does what a room has only one of (its bath, its toilet, its bed, its stove)
                if (CapOf(p.Kind) == 1 || (SignaturesOf(m_L, room) is PropKind[] own && System.Array.IndexOf(own, p.Kind) >= 0)) continue;
                var zone = m_L.ZoneOf(room.Id);
                double chance = zone switch { DangerZone.Red => CoreMachines, DangerZone.Yellow => WorkshopStock, DangerZone.Dead => DeadJunk, _ => 0.0 };
                if (ZoneRng.NextDouble() >= chance) continue;
                var old = FootprintOf(p.Kind);
                var oldRect = FootAt(p.Kind, p.Position, p.RotationY);
                var oldOpen = NeedsFront(p.Kind) ? SwingAt(p.Kind, p.Position, p.RotationY) : oldRect;
                var reach = Rect.MinMaxRect(Mathf.Min(oldRect.xMin, oldOpen.xMin), Mathf.Min(oldRect.yMin, oldOpen.yMin),
                    Mathf.Max(oldRect.xMax, oldOpen.xMax), Mathf.Max(oldRect.yMax, oldOpen.yMax));
                for (int t = 0; t < SwapTries; t++)
                {
                    var k = zone switch
                    {
                        DangerZone.Red => MachineFor(m_L.PlanKind, ZoneRng.Next(100)),
                        DangerZone.Yellow => StockFor(ZoneRng.Next(100)),
                        _ => JunkFor(ZoneRng.Next(100)),
                    };
                    var now = FootprintOf(k);
                    if (k == p.Kind || !Foot.ContainsKey(k) || (have.TryGetValue((room.Id, k), out int many) ? many : 0) >= CapOf(k) || now.width > old.width + 0.02f || now.height > old.height + 0.02f) continue;
                    if ((Tall.Contains(k) && !Tall.Contains(p.Kind)) || (BlocksHigh(k) && !BlocksHigh(p.Kind)) || (BlocksLow(k) && !BlocksLow(p.Kind))) continue;
                    var turn = Quaternion.Euler(0f, p.RotationY, 0f);
                    // the back stays where it was, the middle along the wall too
                    var at = p.Position + turn * new Vector3(old.center.x - now.center.x, 0f, old.yMin - now.yMin);
                    var newRect = FootAt(k, at, p.RotationY);
                    if (!Within(newRect, oldRect)) continue;
                    if (NeedsFront(k) && (!NeedsFront(p.Kind) || !Within(SwingAt(k, at, p.RotationY), reach))) continue;
                    int group = m_GroupOf[i];
                    for (int s = m_L.ItemSpots.Count - 1; s >= 0; s--)
                        if (LevelLayout.FloorOf(m_L.ItemSpots[s].y + 0.1f) == floor && oldRect.Contains(new Vector2(m_L.ItemSpots[s].x, m_L.ItemSpots[s].z)))
                        { m_L.ItemSpots.RemoveAt(s); m_ItemGroup.RemoveAt(s); }
                    have[(room.Id, p.Kind)]--;
                    have[(room.Id, k)] = (have.TryGetValue((room.Id, k), out int had) ? had : 0) + 1;
                    p.Kind = k;
                    p.Position = at;
                    m_L.Props[i] = p;
                    if (ZoneRng.NextDouble() < 0.5)
                    {
                        var spot = at + turn * new Vector3(now.center.x, 0f, now.yMax + 0.3f);
                        if (m_P.RoomAt(spot + Vector3.up * 0.3f) == room) { m_L.ItemSpots.Add(spot); m_ItemGroup.Add(group); }
                    }
                    break;
                }
            }
        }

        static bool Within(Rect a, Rect b) =>
            a.xMin >= b.xMin - 0.03f && a.yMin >= b.yMin - 0.03f && a.xMax <= b.xMax + 0.03f && a.yMax <= b.yMax + 0.03f;

        /// <summary>A machine of the core, by the kind of house (pure in the roll).</summary>
        public static PropKind MachineFor(HouseKind kind, int roll) => kind switch
        {
            // the robots' repair and remaking shop
            HouseKind.Hospital => roll < 22 ? PropKind.RobotArm : roll < 38 ? PropKind.ComponentShelf : roll < 52 ? PropKind.PartsCabinet
                : roll < 64 ? PropKind.Printer3d : roll < 74 ? PropKind.ChargingDock : roll < 84 ? PropKind.ScopeCart : roll < 94 ? PropKind.ConduitGrowth : PropKind.BatteryStack,
            // taking cars apart for metal and parts
            HouseKind.Garage => roll < 20 ? PropKind.TireStack : roll < 38 ? PropKind.OilDrums : roll < 54 ? PropKind.PartsCabinet
                : roll < 68 ? PropKind.ScrapShrine : roll < 80 ? PropKind.RobotArm : roll < 90 ? PropKind.DrumPair : PropKind.ConduitGrowth,
            // raw stock sorted and stored
            HouseKind.Warehouse => roll < 30 ? PropKind.CrateStack : roll < 50 ? PropKind.RollingCage : roll < 70 ? PropKind.BatteryStack
                : roll < 85 ? PropKind.DrumPair : PropKind.ConduitGrowth,
            // flats taken apart into materials
            HouseKind.Apartments => roll < 24 ? PropKind.RecyclingBins : roll < 44 ? PropKind.CrateStack : roll < 60 ? PropKind.ScrapShrine
                : roll < 78 ? PropKind.BatteryStack : PropKind.ConduitGrowth,
            // the station makes power
            HouseKind.Abandoned => roll < 26 ? PropKind.BatteryStack : roll < 44 ? PropKind.UpsUnit : roll < 58 ? PropKind.ChargingDock
                : roll < 78 ? PropKind.ConduitGrowth : PropKind.ScrapShrine,
            // the offices compute and talk
            _ => roll < 34 ? PropKind.ServerRack : roll < 48 ? PropKind.NetworkCabinet : roll < 60 ? PropKind.UpsUnit : roll < 70 ? PropKind.CracUnit
                : roll < 82 ? PropKind.RadioRack : PropKind.ConduitGrowth,
        };

        /// <summary>Sorted stock of the workshop: what the robots took out of the rooms, in racks, stacks and cages.</summary>
        public static PropKind StockFor(int roll) =>
            roll < 26 ? PropKind.CrateStack : roll < 46 ? PropKind.Boxes : roll < 62 ? PropKind.RollingCage : roll < 74 ? PropKind.HandTruck
            : roll < 86 ? PropKind.DrumPair : roll < 94 ? PropKind.PaperStack : PropKind.ConduitGrowth;

        /// <summary>Junk in a dead room: what nobody came back for.</summary>
        static PropKind JunkFor(int roll) => roll < 40 ? PropKind.Boxes : roll < 65 ? PropKind.PaperStack : roll < 85 ? PropKind.BinPair : PropKind.DrumPair;
    }
}
