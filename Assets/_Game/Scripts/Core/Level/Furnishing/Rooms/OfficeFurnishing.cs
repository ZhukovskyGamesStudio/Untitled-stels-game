using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The office's work rooms: offices (the boss's suite among them), the open space, meeting rooms, the copy room.
    /// </summary>
    internal sealed class OfficeFurnishing : RoomFurnishing
    {
        public OfficeFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Office: return OfficeWall(room, s, roll);
                case RoomType.OpenSpace: return OpenSpaceWall(room, s, roll);
                case RoomType.Meeting: return MeetingWall(s, roll);
                case RoomType.CopyRoom: return CopyRoomWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.CopyRoom: return CopyRoomAnchor(s, option);
                case RoomType.Office: return OfficeAnchor(s, option);
                case RoomType.OpenSpace: return OpenSpaceAnchor(s, option);
                case RoomType.Meeting: return MeetingAnchor(room, s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.OpenSpace: OpenSpaceIsland(s, roll); return;
                case RoomType.Meeting: MeetingIsland(room, s, roll); return;
                case RoomType.CopyRoom: CopyRoomIsland(s, roll); return;
                case RoomType.Office: OfficeIsland(s, roll); return;
            }
        }

        float OfficeWall(PlanRoom room, GroupSpot s, int roll)
        {
            if (roll < 20)
            {   // a work desk against the wall
                s.Add(PropKind.Desk, s.P(0, 0.4f + WallGap), s.Face);
                s.Add(PropKind.Chair, s.P(R(-0.1f, 0.1f), 1.2f), s.Back + R(-15f, 15f));
                if (Chance(0.6)) s.Add(PropKind.DeskLamp, s.P(0.55f, 0.3f, DeskTop), s.Face, solid: false);
                s.Item(s.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f));
                if (!Chance(0.5)) return 1.65f;
                s.Add(PropKind.FilePedestal, s.P(1.05f, PropFootprints.BackOf(PropKind.FilePedestal)), s.Face); // its drawers beside it
                return 2.55f;
            }
            if (roll < 32)
            {   // the manager's desk: bookcase behind, the desk facing the room, a guest chair
                s.Add(PropKind.Bookshelf, s.P(0, PropFootprints.BackOf(PropKind.Bookshelf)), s.Face);
                s.Add(PropKind.Chair, s.P(0, 0.85f), s.Face);
                s.Add(PropKind.Desk, s.P(0, 1.6f), s.Back);
                s.Add(PropKind.GuestChair, s.P(0, 2.4f), s.Back);
                s.Item(s.P(R(-0.5f, 0.5f), 1.6f, DeskTop + 0.005f));
                return 1.65f;
            }
            if (roll < 42)
            {   // the boss's suite: credenza at the wall, the big desk in front of it facing the door, two guest chairs;
                // the desk's drawers (the model's front) are at the boss's chair, far enough from the credenza for
                // both to open
                float doors = PropFootprints.BackOf(PropKind.Credenza) + PropFootprints.Foot[PropKind.Credenza].yMax + PropOpening.OpenReach(PropKind.Credenza);
                float desk = doors + PropOpening.OpenReach(PropKind.ExecutiveDesk) + PropFootprints.Foot[PropKind.ExecutiveDesk].yMax + 0.02f;
                s.Add(PropKind.Credenza, s.P(0, PropFootprints.BackOf(PropKind.Credenza)), s.Face);
                s.Add(PropKind.Chair, s.P(0, desk - 0.82f), s.Face);
                s.Add(PropKind.ExecutiveDesk, s.P(0, desk), s.Back);
                s.Add(PropKind.GuestChair, s.P(-0.45f, desk + 0.83f), s.Back);
                s.Add(PropKind.GuestChair, s.P(0.45f, desk + 0.83f), s.Back);
                s.Item(s.P(R(-0.5f, 0.5f), desk - 0.02f, 0.765f));
                s.Item(s.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.Credenza), 0.755f));
                return s.Clock(1.85f);
            }
            if (roll < 50) { s.Single(PropKind.Safe, 0.85f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Safe), 1.02f)); return 0.85f; }
            if (roll < 58) { s.Add(PropKind.Bookshelf, s.P(-0.51f, PropFootprints.BackOf(PropKind.Bookshelf)), s.Face); s.Add(PropKind.Bookshelf, s.P(0.51f, PropFootprints.BackOf(PropKind.Bookshelf)), s.Face); return 2.05f; }
            if (roll < 66) { s.Row(PropKind.FilingCabinet, 2, 0.5f); s.Item(s.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.FilingCabinet), 1.305f)); return s.Clock(1.05f); }
            if (roll < 73) { s.Single(PropKind.Credenza, 1.65f); s.Item(s.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.Credenza), 0.755f)); return s.Clock(1.65f); }
            if (roll < 80) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return s.Clock(0.95f); }
            if (roll < 86 && !HasPrinter) { HasPrinter = true; return s.Single(PropKind.Printer, 0.65f); }
            if (roll < 93) return s.Row(PropKind.GuestChair, 2, 0.65f);
            return s.Single(PropKind.Lockers, 1.05f);
        }

        float OfficeAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                // the signature pieces (Signature): compact, against a wall
                case AnchorOption.Signature:
                case AnchorOption.Signature + 1:
                    return DeskAgainstWall(s, option);
                case AnchorOption.Signature + 2:
                    s.Item(s.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f)); return s.Single(PropKind.Desk, 1.65f);
            }
            return 0f;
        }

        void OfficeIsland(GroupSpot s, double roll)
        {
            if (roll < 0.5)
            {   // the boss's desk in the middle: the chair behind it (at its drawers: the model's front), two guests in front
                s.Add(PropKind.ExecutiveDesk, s.P(0, 0), s.Back);
                s.Add(PropKind.Chair, s.P(0, -0.8f), s.Face);
                s.Add(PropKind.GuestChair, s.P(-0.45f, 0.85f), s.Back);
                s.Add(PropKind.GuestChair, s.P(0.45f, 0.85f), s.Back);
                s.Item(s.P(R(-0.5f, 0.5f), 0.1f, 0.765f));
            }
            else
            {
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Armchair, s.P(0, 0.85f), s.Back);
                s.Add(PropKind.Armchair, s.P(0, -0.85f), s.Face);
                s.Item(s.P(0, 0, 0.42f));
            }
        }

        float OpenSpaceWall(PlanRoom room, GroupSpot s, int roll)
        {
            if (roll < 8 && !HasPrinter) { HasPrinter = true; return s.Single(PropKind.Printer, 0.65f); } // one per room, rarely
            if (roll < 30) { s.Add(PropKind.Cabinet, s.P(-0.475f, PropFootprints.BackOf(PropKind.Cabinet)), s.Face); s.Add(PropKind.Cabinet, s.P(0.475f, PropFootprints.BackOf(PropKind.Cabinet)), s.Face); s.Item(s.P(0.4f, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return s.Clock(1.9f); }
            if (roll < 40) { s.Single(PropKind.StandingDesk, 1.45f); s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.StandingDesk), 1.105f)); return 1.45f; }
            if (roll < 48) return s.Row(PropKind.FilePedestal, 2, 0.45f);
            if (roll < 56) return s.Single(PropKind.MobileWhiteboard, 1.45f);
            if (roll < 64) return s.Single(PropKind.SofaPod, 1.85f);
            if (roll < 72) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 82) { s.Add(PropKind.Desk, s.P(0, 0.4f + WallGap), s.Face); s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back); s.Item(s.P(0.3f, 0.5f, DeskTop + 0.005f)); return 1.65f; }
            if (roll < 92) return s.Single(PropKind.PlanterDivider, 1.65f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        float OpenSpaceAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                // the signature pieces (Signature): compact, against a wall
                case AnchorOption.Signature + 1:
                    return DeskAgainstWall(s, option);
                case AnchorOption.Signature:
                    foreach (float u in new[] { -0.82f, 0.82f })
                    {
                        s.Add(PropKind.Desk, s.P(u, 0.4f + WallGap), s.Face);
                        s.Add(PropKind.Chair, s.P(u, 1.2f), s.Back);
                    }
                    s.Item(s.P(R(-1.2f, 1.2f), 0.5f, DeskTop + 0.005f));
                    return 3.3f;
                case AnchorOption.Signature + 2:
                    s.Single(PropKind.StandingDesk, 1.45f);
                    s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.StandingDesk), 1.105f));
                    return 1.45f;
            }
            return 0f;
        }

        void OpenSpaceIsland(GroupSpot s, double roll)
        {
            if (roll < 0.62) DeskCluster(s);
            else if (roll < 0.78)
            {   // standing desks back to back, a planter at the end
                s.Add(PropKind.StandingDesk, s.P(0, 0.38f), s.Face);
                s.Add(PropKind.StandingDesk, s.P(0, -0.38f), s.Back);
                s.Add(PropKind.PlanterDivider, s.P(1.12f, 0), s.Face + 90f);
                s.Item(s.P(R(-0.4f, 0.4f), Chance(0.5) ? 0.4f : -0.4f, 1.105f));
            }
            else if (roll < 0.88)
            {   // two quiet pods facing each other over a pedestal
                s.Add(PropKind.SofaPod, s.P(0, 0.75f), s.Back);
                s.Add(PropKind.SofaPod, s.P(0, -0.75f), s.Face);
            }
            else { s.Add(PropKind.RoundTable, s.P(0, 0), 0); s.Chairs(3); }
        }

        float MeetingWall(GroupSpot s, int roll)
        {
            if (roll < 20) { s.Single(PropKind.TvStand, 1.45f); return 1.45f; }
            if (roll < 34) { s.Add(PropKind.Whiteboard, s.P(0, 0.14f), s.Face); return 1.95f; }
            if (roll < 50)
            {   // the projector screen over the AV cabinet
                s.Add(PropKind.AvCredenza, s.P(0, PropFootprints.BackOf(PropKind.AvCredenza)), s.Face);
                s.Add(PropKind.ProjectorScreen, s.P(0, PropFootprints.BackOf(PropKind.ProjectorScreen)), s.Face, solid: false);
                s.Item(s.P(R(-0.6f, 0.1f), PropFootprints.BackOf(PropKind.AvCredenza), 0.755f));
                return 2.05f;
            }
            if (roll < 60) return s.Single(PropKind.Flipchart, 0.75f);
            if (roll < 70) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return s.Clock(0.95f); }
            if (roll < 78) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 90) return s.Row(PropKind.MeetingChair, 2, 0.62f);
            { s.Single(PropKind.Credenza, 1.65f); s.Item(s.P(R(-0.5f, 0.5f), PropFootprints.BackOf(PropKind.Credenza), 0.755f)); return s.Clock(1.65f); }
        }

        float MeetingAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Signature:
                case AnchorOption.Signature + 1:
                    // a small table against the wall, two chairs on the room side (or one)
                    s.Add(PropKind.RoundTable, s.P(0, 0.5f + WallGap), 0);
                    if (option == AnchorOption.Signature) { s.Add(PropKind.Chair, s.P(-0.35f, 1.3f), s.Back); s.Add(PropKind.Chair, s.P(0.35f, 1.3f), s.Back); }
                    else s.Add(PropKind.Chair, s.P(0, 1.3f), s.Back);
                    s.Item(s.P(0, 0.5f + WallGap, 0.76f));
                    return 1.25f;
            }
            return 0f;
        }

        void MeetingIsland(PlanRoom room, GroupSpot s, double roll)
        {
            if (room.Area > 26f && roll < 0.55)
            {   // the board table: chairs down both sides and one at each end
                s.Add(PropKind.ConferenceTable, s.P(0, 0), s.Face);
                for (int i = -1; i <= 1; i++)
                {
                    s.Add(PropKind.MeetingChair, s.P(i * 1.1f, 0.95f), s.Back);
                    s.Add(PropKind.MeetingChair, s.P(i * 1.1f, -0.95f), s.Face);
                }
                s.Add(PropKind.MeetingChair, s.P(-2.15f, 0), s.Face + 90f);
                s.Add(PropKind.MeetingChair, s.P(2.15f, 0), s.Face - 90f);
                s.Item(s.P(R(-1.4f, 1.4f), R(-0.3f, 0.3f), 0.755f));
            }
            else if (room.Area > 20f && roll < 0.85)
            {
                s.Add(PropKind.MeetingTable, s.P(0, 0), s.Face);
                for (int i = -1; i <= 1; i++)
                {
                    s.Add(PropKind.MeetingChair, s.P(i * 1.1f, 1.0f), s.Back);
                    s.Add(PropKind.MeetingChair, s.P(i * 1.1f, -1.0f), s.Face);
                }
                s.Item(s.P(R(-1.2f, 1.2f), R(-0.3f, 0.3f), 0.78f));
            }
            else { s.Add(PropKind.RoundTable, s.P(0, 0), 0); s.Chairs(4); s.Item(s.P(0, 0, 0.76f)); }
        }

        float CopyRoomWall(GroupSpot s, int roll)
        {
            if (roll < 22) { s.Single(PropKind.Copier, 1.0f); s.Item(s.P(0.2f, PropFootprints.BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
            if (roll < 36) { s.Single(PropKind.MailShelf, 1.25f); s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.MailShelf), 0.87f)); return 1.25f; }
            if (roll < 44) return s.Single(PropKind.PaperStack, 0.85f);
            if (roll < 50) return s.Single(PropKind.Shredder, 0.5f);
            if (roll < 56) return s.Single(PropKind.Printer, 0.65f);
            if (roll < 62) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return s.Clock(0.95f); }
            if (roll < 72) return s.Single(PropKind.Plotter, 1.55f);
            if (roll < 82) { s.Single(PropKind.SupplyShelf, 1.05f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.SupplyShelf), 0.915f)); return 1.05f; }
            if (roll < 91) return s.Single(PropKind.PaperBin, 0.65f);
            return s.Single(PropKind.MailCart, 0.95f);
        }

        float CopyRoomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    { s.Single(PropKind.Copier, 1.0f); s.Item(s.P(0.2f, PropFootprints.BackOf(PropKind.Copier), 1.05f)); return 1.0f; }
                case AnchorOption.Smaller:
                    return s.Single(PropKind.PaperStack, 0.85f);
                case AnchorOption.Smallest:
                    return s.Single(PropKind.Shredder, 0.5f);
            }
            return 0f;
        }

        void CopyRoomIsland(GroupSpot s, double roll)
        {
            if (roll < 0.5)
            {
                s.Add(PropKind.Desk, s.P(0, 0.4f), s.Face);
                s.Add(PropKind.Desk, s.P(0, -0.4f), s.Back);
                s.Add(PropKind.PaperStack, s.P(1.3f, 0), s.Face);
                s.Item(s.P(R(-0.5f, 0.5f), 0.3f, 0.77f));
            }
            else
            {   // the binding table, the mail cart beside it
                s.Add(PropKind.WorkTable, s.P(0, 0), s.Face);
                s.Add(PropKind.MailCart, s.P(1.35f, 0), s.Face + 90f);
                s.Item(s.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), DeskTop + 0.005f));
            }
        }

        /// <summary>the work desk against the wall, its chair, the drawers beside it for the signature option</summary>
        float DeskAgainstWall(GroupSpot s, int option)
        {
            s.Add(PropKind.Desk, s.P(0, 0.4f + WallGap), s.Face);
            s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back);
            s.Item(s.P(R(-0.5f, 0.5f), 0.5f, DeskTop + 0.005f));
            if (option != AnchorOption.Signature) return 1.65f;
            s.Add(PropKind.FilePedestal, s.P(1.05f, PropFootprints.BackOf(PropKind.FilePedestal)), s.Face);
            return 2.55f;
        }

        /// <summary>Back-to-back cluster of four desks with privacy screens, a planter closing one end sometimes; loot on some of them.</summary>
        void DeskCluster(GroupSpot s)
        {
            foreach (float u in new[] { -0.8f, 0.8f })
            {
                s.Add(PropKind.Desk, s.P(u, 0.4f), s.Face);
                s.Add(PropKind.Chair, s.P(u + R(-0.1f, 0.1f), 1.15f), s.Back + R(-12f, 12f));
                s.Add(PropKind.Desk, s.P(u, -0.4f), s.Back);
                s.Add(PropKind.Chair, s.P(u + R(-0.1f, 0.1f), -1.15f), s.Face + R(-12f, 12f));
                s.Add(PropKind.Partition, s.P(u, 0f), s.Face, solid: false);
                if (Chance(0.6)) s.Item(s.P(u + (Chance(0.5) ? -0.5f : 0.5f), Chance(0.5) ? 0.2f : -0.2f, DeskTop + 0.005f));
                if (Chance(0.35)) s.Add(PropKind.DeskLamp, s.P(u + 0.55f, 0.55f, DeskTop), s.Back, solid: false);
            }
            if (Chance(0.5)) s.Add(PropKind.PlanterDivider, s.P(Chance(0.5) ? 1.82f : -1.82f, 0), s.Face + 90f);
        }
    }
}
