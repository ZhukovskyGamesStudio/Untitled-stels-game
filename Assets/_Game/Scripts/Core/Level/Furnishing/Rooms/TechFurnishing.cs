using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The technical rooms: the server room, the robots' control room, the research lab.
    /// </summary>
    internal sealed class TechFurnishing : RoomFurnishing
    {
        public TechFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Server: return ServerWall(s, roll);
                case RoomType.ControlRoom: return ControlRoomWall(s, roll);
                case RoomType.Lab: return LabWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.ControlRoom: return ControlRoomAnchor(s, option);
                case RoomType.Lab: return LabAnchor(s, option);
                case RoomType.Server: return ServerAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.ControlRoom: ControlRoomIsland(s, roll); return;
                case RoomType.Lab: LabIsland(s, roll); return;
                case RoomType.Server: ServerIsland(s, roll); return;
            }
        }

        float ServerWall(GroupSpot s, int roll)
        {
            if (roll < 45)
            {
                for (int i = -1; i <= 1; i++) s.Add(PropKind.ServerRack, s.P(i * 0.72f, PropFootprints.BackOf(PropKind.ServerRack)), s.Face);
                return 2.2f;
            }
            if (roll < 56) return s.Row(PropKind.NetworkCabinet, 2, 0.62f);
            if (roll < 66) return s.Single(PropKind.CracUnit, 1.05f);
            if (roll < 75) return s.Single(PropKind.TapeLibrary, 1.25f);
            if (roll < 84) { s.Row(PropKind.UpsUnit, 2, 0.55f); s.Item(s.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.UpsUnit), 0.985f)); return 1.15f; }
            if (roll < 92) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            { s.Single(PropKind.CrashCart, 0.65f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.CrashCart), 0.815f)); return 0.65f; }
        }

        float ServerAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Signature:
                    for (int i = -1; i <= 1; i++) s.Add(PropKind.ServerRack, s.P(i * 0.72f, PropFootprints.BackOf(PropKind.ServerRack)), s.Face);
                    return 2.2f;
                case AnchorOption.Signature + 1:
                    return s.Row(PropKind.ServerRack, 2, 0.72f);
                case AnchorOption.Signature + 2:
                    return s.Row(PropKind.NetworkCabinet, 2, 0.62f);
            }
            return 0f;
        }

        void ServerIsland(GroupSpot s, double roll)
        {
            // a cold aisle between two rows of racks
            if (roll < 0.75)
            {
                for (int i = -1; i <= 1; i++)
                {
                    s.Add(PropKind.ServerRack, s.P(i * 0.72f, 1.25f), s.Back);
                    s.Add(PropKind.ServerRack, s.P(i * 0.72f, -1.25f), s.Face);
                }
                s.Item(s.P(R(-0.8f, 0.8f), 0));
            }
            else
            {   // the tape library back to back with the power: a block in the middle of the floor
                s.Add(PropKind.TapeLibrary, s.P(-0.3f, 0.42f), s.Face);
                s.Add(PropKind.UpsUnit, s.P(0.6f, -0.42f), s.Back + 90f);
                s.Add(PropKind.NetworkCabinet, s.P(-0.55f, -0.33f), s.Back);
            }
        }

        float ControlRoomWall(GroupSpot s, int roll)
        {
            if (roll < 30)
            {   // another robots' control console and its operator (TerminalPlan.Place; spare ones are desks)
                s.Add(PropKind.Terminal, s.P(0, PropFootprints.BackOf(PropKind.Terminal)), s.Face);
                s.Add(PropKind.OperatorChair, s.P(0, PropFootprints.BackOf(PropKind.Terminal) + 0.85f), s.Back);
                return 1.7f;
            }
            if (roll < 50)
            {   // the video wall, the operators' console in front of it facing it
                s.Add(PropKind.MonitorWall, s.P(0, PropFootprints.BackOf(PropKind.MonitorWall)), s.Face);
                s.Add(PropKind.ConsoleDesk, s.P(0, 1.55f), s.Face); // its screens face the operators, who face the wall
                s.Add(PropKind.OperatorChair, s.P(-0.6f, 2.35f), s.Back);
                s.Add(PropKind.OperatorChair, s.P(0.6f, 2.35f), s.Back);
                s.Item(s.P(R(-0.7f, 0.7f), 1.85f, DeskTop + 0.005f)); // (on its top in front of the keyboards and short of the phone: control_desks.py)
                return 2.45f;
            }
            if (roll < 44) return s.Row(PropKind.ServerRack, 2, 0.72f);
            if (roll < 52) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 56) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 66) return s.Row(PropKind.RadioRack, 2, 0.65f);
            if (roll < 78)
            {   // the supervisor at the wall: the desk, its chair in front
                s.Add(PropKind.SupervisorDesk, s.P(0, PropFootprints.BackOf(PropKind.SupervisorDesk)), s.Face);
                s.Add(PropKind.OperatorChair, s.P(0, 1.3f), s.Back);
                s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.SupervisorDesk) + 0.2f, 1.105f));
                return 1.85f;
            }
            if (roll < 90) return s.Hung(PropKind.MapBoard, 2.05f);
            return s.Hung(PropKind.AlarmPanel, 0.85f);
        }

        float ControlRoomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                // the robots' control consoles (the house's terminals, TerminalPlan.Place), an operator's chair at each
                case AnchorOption.TwoTerminals:
                    foreach (float u in new[] { -0.85f, 0.85f })
                    {
                        s.Add(PropKind.Terminal, s.P(u, PropFootprints.BackOf(PropKind.Terminal)), s.Face);
                        s.Add(PropKind.OperatorChair, s.P(u, PropFootprints.BackOf(PropKind.Terminal) + 0.85f), s.Back);
                    }
                    return 3.4f;
                case AnchorOption.OneTerminal:
                    s.Add(PropKind.Terminal, s.P(0, PropFootprints.BackOf(PropKind.Terminal)), s.Face);
                    s.Add(PropKind.OperatorChair, s.P(0, PropFootprints.BackOf(PropKind.Terminal) + 0.85f), s.Back);
                    return 1.7f;
                case AnchorOption.VideoWall:
                    return s.Single(PropKind.MonitorWall, 2.45f);
            }
            return 0f;
        }

        void ControlRoomIsland(GroupSpot s, double roll)
        {
            if (roll < 0.5)
            {
                s.Add(PropKind.ConsoleDesk, s.P(0, 0), s.Face);
                s.Add(PropKind.OperatorChair, s.P(-0.6f, 0.85f), s.Back);
                s.Add(PropKind.OperatorChair, s.P(0.6f, 0.85f), s.Back);
                s.Item(s.P(R(-0.7f, 0.7f), 0.3f, DeskTop + 0.005f)); // (its top is the desks' now, in front of the keyboards and short of the phone: control_desks.py)
            }
            else
            {   // the supervisor's desk: screens at its back, two operators at its front
                s.Add(PropKind.SupervisorDesk, s.P(0, 0), s.Face);
                s.Add(PropKind.OperatorChair, s.P(-0.45f, 0.85f), s.Back);
                s.Add(PropKind.OperatorChair, s.P(0.45f, 0.85f), s.Back);
                s.Item(s.P(R(-0.6f, 0.6f), 0.2f, 1.105f));
            }
        }

        float LabWall(GroupSpot s, int roll)
        {
            if (roll < 26)
            {
                s.Add(PropKind.LabBench, s.P(0, PropFootprints.BackOf(PropKind.LabBench)), s.Face);
                s.Add(PropKind.Chair, s.P(R(-0.3f, 0.3f), 1.2f), s.Back);
                s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.LabBench) + 0.1f, 0.91f));
                return 1.85f;
            }
            if (roll < 36) { s.Single(PropKind.PartsCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.PartsCabinet), 1.41f)); return 0.95f; }
            if (roll < 42) { s.Add(PropKind.RobotArm, s.P(0, PropFootprints.BackOf(PropKind.RobotArm)), s.Face); return 0.7f; }
            if (roll < 48) { s.Single(PropKind.Shelf, 2.05f); if (Chance(0.6)) s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.Shelf), ShelfLevels[Rng.Next(3)])); return 2.05f; }
            if (roll < 52) return s.Single(PropKind.TrashBin, 0.45f);
            if (roll < 63) { s.Single(PropKind.FumeHood, 1.55f); s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FumeHood) + 0.05f, 0.935f)); return 1.55f; }
            if (roll < 73) return s.Single(PropKind.ComponentShelf, 1.25f);
            if (roll < 82) return s.Single(PropKind.Printer3d, 0.78f);
            if (roll < 90) { s.Single(PropKind.ScopeCart, 0.65f); s.Item(s.P(0.1f, PropFootprints.BackOf(PropKind.ScopeCart), 0.955f)); return 0.65f; }
            {
                s.Add(PropKind.RobotTable, s.P(0, PropFootprints.BackOf(PropKind.RobotTable)), s.Face);
                s.Add(PropKind.Chair, s.P(0.35f, 1.3f), s.Back);
                s.Item(s.P(0.35f, PropFootprints.BackOf(PropKind.RobotTable), 0.905f));
                return 1.85f;
            }
        }

        float LabAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    s.Add(PropKind.LabBench, s.P(0, PropFootprints.BackOf(PropKind.LabBench)), s.Face);
                    s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.LabBench) + 0.1f, 0.91f));
                    return 1.85f;
                case AnchorOption.Smaller:
                    return s.Single(PropKind.PartsCabinet, 0.95f);
                case AnchorOption.Smallest:
                    return s.Single(PropKind.RobotArm, 0.7f);
                case AnchorOption.Signature:
                    s.Add(PropKind.WorkTable, s.P(0, PropFootprints.BackOf(PropKind.WorkTable)), s.Face);
                    s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back);
                    s.Item(s.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.WorkTable), DeskTop + 0.005f));
                    return 1.65f;
                case AnchorOption.Signature + 1:
                    return s.Single(PropKind.WorkTable, 1.65f);
            }
            return 0f;
        }

        void LabIsland(GroupSpot s, double roll)
        {
            if (roll < 0.45)
            {   // two benches back to back
                s.Add(PropKind.LabBench, s.P(0, 0.4f), s.Face);
                s.Add(PropKind.LabBench, s.P(0, -0.4f), s.Back);
                s.Add(PropKind.Chair, s.P(R(-0.4f, 0.4f), 1.2f), s.Back);
                s.Add(PropKind.Chair, s.P(R(-0.4f, 0.4f), -1.2f), s.Face);
                s.Item(s.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.5f : -0.5f, 0.91f));
            }
            else if (roll < 0.62) { s.Add(PropKind.RobotArm, s.P(0, 0), s.Face + Rng.Next(4) * 90f); s.Item(s.P(0.7f, 0.4f)); }
            else
            {   // the robot on its table, a stool each side and the scope cart
                s.Add(PropKind.RobotTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Chair, s.P(-0.5f, 0.85f), s.Back);
                s.Add(PropKind.ScopeCart, s.P(1.3f, 0), s.Face - 90f);
                s.Item(s.P(0.35f, 0.1f, 0.905f));
            }
        }
    }
}
