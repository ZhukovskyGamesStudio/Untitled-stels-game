using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The ways through a house: corridors, stair halls and lobbies (each kind of house its own: the block's landing and
    /// entrance hall, the hospital's ward corridor and admissions, the garage's waiting area).
    /// </summary>
    internal sealed class PassageFurnishing : RoomFurnishing
    {
        public PassageFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            if (Layout.InBasement(room)) return BasementWall(s, roll);
            switch (room.Type)
            {
                case RoomType.Corridor when Layout.PlanKind == HouseKind.Apartments: return LandingWall(s, roll);
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Apartments: return EntranceHallWall(s, roll);
                case RoomType.Corridor when Layout.PlanKind == HouseKind.Hospital: return WardCorridorWall(s, roll);
                case RoomType.Corridor: return CorridorWall(s, roll);
                case RoomType.Hall when LiftAt(room) is PlanLift lift: return LiftLobbyWall(s, lift, roll);
                case RoomType.Hall: return HallWall(s, roll);
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Hospital: return AdmissionsWall(s, roll);
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Garage: return WaitingAreaWall(s, roll);
                case RoomType.Lobby: return LobbyWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Lobby: return LobbyAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (Layout.InBasement(room)) return; // (the basement's ways: nothing in the middle)
            switch (room.Type)
            {
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Hospital: AdmissionsIsland(s, roll); return;
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Garage: WaitingAreaIsland(s, roll); return;
                case RoomType.Lobby: LobbyIsland(s, roll); return;
                case RoomType.Hall when LiftAt(room) != null: return; // (the way to the lifts)
                case RoomType.Hall: HallIsland(s, roll); return;
            }
        }

        /// <summary>The apartment block's basement corridor and stair hall: what was left down there, far apart; mostly bare wall.</summary>
        float BasementWall(GroupSpot s, int roll)
        {
            if (roll < 18) return s.Single(PropKind.Boxes, 0.75f);
            if (roll < 30) return s.Single(PropKind.DrumPair, 0.75f);
            if (roll < 38) return s.Single(PropKind.HandTruck, 0.6f);
            return 0f;
        }

        float LandingWall(GroupSpot s, int roll)
        {
            // the landing: a notice board, the fire hose cabinet (the lift is a real one now: LiftPlanner.Doorways)
            if (roll < 50) return s.Hung(PropKind.NoticeBoard, 1.25f);
            if (roll < 80) return s.Hung(PropKind.FireCabinet, 0.45f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        /// <summary>The lift whose landing in a hospital this room is, or null (<see cref="LiftPlanner"/>).</summary>
        PlanLift LiftAt(PlanRoom room)
        {
            foreach (var lift in Layout.Lifts)
            {
                var at = lift.Area.center + new Vector2(lift.Out.x * lift.Area.width, lift.Out.y * lift.Area.height);
                if (Layout.Plan.SpaceAt(room.Floor, at) == room.Id) return lift;
            }
            return null;
        }

        float LiftLobbyWall(GroupSpot s, PlanLift lift, int roll)
        {
            // the bed lift's: what waits to go up to the theatres; the visitors': the board of the floors, a chair, a plant
            if (lift.Beds)
            {
                if (roll < 40) return s.Along(PropKind.Gurney);
                if (roll < 60) return s.Single(PropKind.LinenCart, 0.75f);
                if (roll < 85) return s.Hung(PropKind.HandSanitizer, 0.3f);
                return s.Hung(PropKind.FireCabinet, 0.45f);
            }
            if (roll < 30) return s.Single(PropKind.DirectoryBoard, 0.85f);
            if (roll < 50) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 70) return s.Single(PropKind.Plant, 0.75f);
            if (roll < 90) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Hung(PropKind.FireCabinet, 0.45f);
        }

        float WardCorridorWall(GroupSpot s, int roll)
        {
            // a ward corridor: trolleys and chairs along the walls, far apart (the beds pass in the middle)
            if (roll < 22) return s.Along(PropKind.Gurney);
            if (roll < 40) return s.Single(PropKind.WaitingSeats, 2.5f);
            if (roll < 55) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 68) return s.Single(PropKind.LinenCart, 0.75f);
            if (roll < 80) return s.Single(PropKind.MedicationCart, 1.05f);
            if (roll < 90) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Hung(PropKind.FireCabinet, 0.45f);
        }

        float CorridorWall(GroupSpot s, int roll)
        {
            // corridors are walkways: only slim things, far apart (Walls keeps 1.7 m free in front of them)
            if (roll < 28) return s.Hung(PropKind.FireCabinet, 0.45f);
            if (roll < 52) return s.Hung(PropKind.NoticeBoard, 1.25f);
            if (roll < 70) return s.Single(PropKind.BinPair, 0.75f);
            if (roll < 84) return s.Single(PropKind.UmbrellaStand, 0.35f);
            return s.Single(PropKind.CorridorBench, 1.45f);
        }

        float HallWall(GroupSpot s, int roll)
        {
            if (roll < 26) return s.Single(PropKind.Plant, 0.75f); // stair halls stay clear (no vending machines: they look like ATMs)
            if (roll < 34) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 40) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 46) return s.Single(PropKind.Armchair, 0.9f);
            if (roll < 58) { s.Single(PropKind.DisplayCase, 1.05f); return s.Clock(1.05f); }
            if (roll < 72) { s.Single(PropKind.HallBench, 1.85f); if (Chance(0.4)) s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.HallBench), 0.455f)); return 1.85f; }
            if (roll < 82) return s.Single(PropKind.DirectoryBoard, 0.85f);
            if (roll < 92) return s.Single(PropKind.PlanterLarge, 1.05f);
            { s.Add(PropKind.Sculpture, s.P(0, 0.45f), s.Face); return 0.7f; }
        }

        void HallIsland(GroupSpot s, double roll)
        {
            if (roll < 0.4) s.Add(PropKind.Sculpture, s.P(0, 0), s.Face);
            else if (roll < 0.7) s.Add(PropKind.RoundBenchPlanter, s.P(0, 0), 0f);
            else
            {
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Armchair, s.P(0, 0.85f), s.Back);
                s.Add(PropKind.Armchair, s.P(0, -0.85f), s.Face);
                s.Item(s.P(0, 0, 0.42f));
            }
        }

        float EntranceHallWall(GroupSpot s, int roll)
        {
            // the entrance hall: the mailboxes, the notice board, a bench and a plant
            if (roll < 45) return s.Hung(PropKind.Mailboxes, 1.25f);
            if (roll < 65) return s.Hung(PropKind.NoticeBoard, 1.25f);
            if (roll < 85) return s.Single(PropKind.CorridorBench, 1.45f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float AdmissionsWall(GroupSpot s, int roll)
        {
            // the admissions' waiting area: rows of seats, water, a wheelchair or two by the door
            if (roll < 40) return s.Single(PropKind.WaitingSeats, 2.5f);
            if (roll < 52) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 62) return s.Single(PropKind.WaterCooler, 0.5f);
            if (roll < 72) return s.Single(PropKind.VendingMachine, 1.0f);
            if (roll < 82) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 92) return s.Single(PropKind.Plant, 0.75f);
            return s.Single(PropKind.MagazineRack, 0.6f);
        }

        float WaitingAreaWall(GroupSpot s, int roll)
        {
            // the waiting area: chairs along the wall, the tyre display, coffee and water, a rack of brochures
            if (roll < 30) return s.Row(PropKind.GuestChair, 3, 0.65f);
            if (roll < 48) return s.Single(PropKind.TireRack, 2.1f);
            if (roll < 58) return s.Single(PropKind.VendingMachine, 1.0f);
            if (roll < 66) return s.Single(PropKind.WaterCooler, 0.5f);
            if (roll < 76) { s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face); s.Add(PropKind.CoffeeTable, s.P(0, 1.35f), s.Face); s.Item(s.P(0, 1.35f, 0.42f)); return 2.25f; }
            if (roll < 84) return s.Single(PropKind.MagazineRack, 0.6f);
            if (roll < 92) return s.Single(PropKind.Plant, 0.75f);
            return s.Single(PropKind.TireStack, 0.85f);
        }

        float LobbyWall(GroupSpot s, int roll)
        {
            if (roll < 18) { s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face); s.Add(PropKind.CoffeeTable, s.P(0, 1.35f), s.Face); s.Item(s.P(0, 1.35f, 0.42f)); return 2.25f; }
            if (roll < 30) { s.Add(PropKind.Lockers, s.P(-0.525f, PropFootprints.BackOf(PropKind.Lockers)), s.Face); s.Add(PropKind.Lockers, s.P(0.525f, PropFootprints.BackOf(PropKind.Lockers)), s.Face); return 2.1f; }
            if (roll < 40) return s.Single(PropKind.Plant, 0.75f);                  // no vending machines
            if (roll < 48) return s.Single(PropKind.Lockers, 1.05f);                 // lockers to open instead of a plant
            if (roll < 54) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 60) return s.Single(PropKind.FloorLamp, 0.45f);
            if (roll < 70) return s.Single(PropKind.LogoTotem, 0.85f);
            if (roll < 80) return s.Row(PropKind.InfoKiosk, 2, 0.7f);
            if (roll < 90) return s.Single(PropKind.PlanterLarge, 1.05f);
            return s.Single(PropKind.DirectoryBoard, 0.85f);
        }

        float LobbyAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Seats:
                    return s.Row(PropKind.WaitingSeats, 2, 2.5f);
                case AnchorOption.Seats + 1:
                    return s.Single(PropKind.WaitingSeats, 2.5f);
                case AnchorOption.AdmissionsDesk: return AdmissionsCounter(s, 2);
                case AnchorOption.AdmissionsDesk + 1: return AdmissionsCounter(s, 1);
                case AnchorOption.AdmissionsBoard: return s.Single(PropKind.DirectoryBoard, 0.85f);
                case AnchorOption.AdmissionsChair: return s.Single(PropKind.Wheelchair, 0.75f);
                case AnchorOption.Mailboxes:
                    { s.Add(PropKind.Mailboxes, s.P(0, PropFootprints.BackOf(PropKind.Mailboxes)), s.Face, solid: false); return 1.25f; } // on the wall
            }
            return 0f;
        }

        /// <summary>The hospital's reception: one or two desks end to end out from a wall, the staff's chairs between them and the wall.</summary>
        float AdmissionsCounter(GroupSpot s, int desks)
        {
            var d = PropFootprints.FootprintOf(PropKind.ReceptionDesk);
            float v = WallGap + 1.05f - d.yMin;
            for (int k = 0; k < desks; k++)
            {
                float u = (k - (desks - 1) / 2f) * d.width;
                s.Add(PropKind.ReceptionDesk, s.P(u, v), s.Face);
                s.Add(PropKind.Chair, s.P(u + R(-0.3f, 0.3f), WallGap + 0.5f), s.Face);
                s.Item(s.P(u - 0.4f, v + 0.33f, 1.31f)); // (on the transaction ledge, as below)
            }
            return desks * d.width + 0.1f;
        }

        /// <summary>The lobby has its reception already (<see cref="AnchorOption.AdmissionsDesk"/>).</summary>
        bool HasReception()
        {
            foreach (var p in Layout.Props)
                if (p.Kind == PropKind.ReceptionDesk) return true;
            return false;
        }

        void AdmissionsIsland(GroupSpot s, double roll)
        {
            // the admissions desk where no wall took it — whatever the roll: a lobby without its reception came by the luck
            // of the house's rolls (HospitalBuildingTests) —, then rows of waiting seats back to back
            if (!HasReception())
            {
                s.Add(PropKind.ReceptionDesk, s.P(0, 0), s.Face);
                s.Add(PropKind.Chair, s.P(0, -0.85f), s.Face);
                s.Item(s.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
            }
            else
            {
                s.Add(PropKind.WaitingSeats, s.P(0, 0.35f), s.Face); // (each looks away from the other: they stood face to face, seat into seat)
                s.Add(PropKind.WaitingSeats, s.P(0, -0.35f), s.Back);
            }
        }

        void WaitingAreaIsland(GroupSpot s, double roll)
        {
            // the shop's front desk: the service counter, a row of waiting chairs facing it, a stack of tyres on show
            if (roll < 0.45)
            {
                s.Add(PropKind.ReceptionDesk, s.P(0, 0), s.Face);
                s.Add(PropKind.Chair, s.P(0, -0.85f), s.Face);
                s.Item(s.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
            }
            else if (roll < 0.8)
                for (int i = -1; i <= 1; i++) s.Add(PropKind.GuestChair, s.P(i * 0.65f, 0), s.Face);
            else { s.Add(PropKind.TireStack, s.P(-0.45f, 0), 0f); s.Add(PropKind.TireStack, s.P(0.45f, 0), 0f); }
        }

        void LobbyIsland(GroupSpot s, double roll)
        {
            if (roll < 0.32)
            {   // the reception, the queue lines in front of it
                s.Add(PropKind.ReceptionDesk, s.P(0, 0), s.Face);
                s.Add(PropKind.Chair, s.P(0, -0.85f), s.Face);
                s.Add(PropKind.QueueBarrier, s.P(-0.85f, 1.55f), s.Face);
                s.Add(PropKind.QueueBarrier, s.P(0.85f, 1.55f), s.Face);
                s.Item(s.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
            }
            else if (roll < 0.55) s.Add(PropKind.RoundBenchPlanter, s.P(0, 0), 0f);
            else if (roll < 0.7)
            {   // the security line: turnstiles side by side, a kiosk at the end
                for (int i = -1; i <= 1; i++) s.Add(PropKind.SecurityTurnstile, s.P(i * 1.22f, 0), s.Face);
                s.Add(PropKind.InfoKiosk, s.P(2.2f, 0), s.Face);
            }
            else
            {
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Armchair, s.P(-1.1f, 0), s.Face + 90f);
                s.Add(PropKind.Armchair, s.P(1.1f, 0), s.Face - 90f);
                s.Item(s.P(0, 0, 0.42f));
            }
        }
    }
}
