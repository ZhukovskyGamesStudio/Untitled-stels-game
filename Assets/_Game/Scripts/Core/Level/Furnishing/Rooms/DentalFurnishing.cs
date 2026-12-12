using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A dental clinic's own rooms (<see cref="HospitalSpecialty.Dental"/>): its treatment rooms are surgeries (the chair head
    /// to a wall with the dentist's stool and the X-ray arm, two of them either side of a partition in a big room, the
    /// cabinet run with its sink, the mobile cabinet), its reception a practice's (the front desk, the fish tank, the
    /// children's corner, the oral-care stand, rows of seats).
    /// </summary>
    internal sealed class DentalFurnishing : RoomFurnishing
    {
        public DentalFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            if (room.Type == RoomType.Lobby)
            {
                // a dental practice's waiting room: seats along the walls, the fish tank, the oral-care stand, plants, magazines, water
                if (roll < 36) return s.Single(PropKind.WaitingSeats, 2.5f);
                if (roll < 46) return s.Single(PropKind.Aquarium, PropFootprints.FootprintOf(PropKind.Aquarium).width + 0.1f);
                if (roll < 54) return s.Single(PropKind.OralCareDisplay, PropFootprints.FootprintOf(PropKind.OralCareDisplay).width + 0.1f);
                if (roll < 68) return s.Single(PropKind.Plant, 0.75f);
                if (roll < 78) return s.Single(PropKind.MagazineRack, 0.6f);
                if (roll < 86) return s.Single(PropKind.WaterCooler, 0.5f);
                if (roll < 94) return s.Hung(PropKind.HandSanitizer, 0.3f);
                return s.Single(PropKind.CoatRack, 0.6f);
            }
            // a dental surgery's walls: the cabinet run, the mobile cabinet, a cupboard, the sanitizer, a plant, a bin
            if (roll < 28) { s.Single(PropKind.DentalCounter, PropFootprints.FootprintOf(PropKind.DentalCounter).width + 0.05f); s.Item(s.P(R(-0.07f, 0.07f), PropFootprints.BackOf(PropKind.DentalCounter), ClinicRooms.DentalCounterTop)); return PropFootprints.FootprintOf(PropKind.DentalCounter).width + 0.05f; }
            if (roll < 44) { s.Single(PropKind.DentalCart, PropFootprints.FootprintOf(PropKind.DentalCart).width + 0.1f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.DentalCart) + 0.11f, ClinicRooms.DentalCartTop)); return PropFootprints.FootprintOf(PropKind.DentalCart).width + 0.1f; } // (loot on the front half: trays at the back)
            if (roll < 66) return s.Single(PropKind.Cabinet, 0.95f); // (no X-ray arm or stool here: away from a chair they mean nothing)
            if (roll < 80) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 88) return s.Single(PropKind.Plant, 0.75f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option) => room.Type == RoomType.Lobby ? LobbyAnchor(s, option) : SurgeryAnchor(s, option);

        float LobbyAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Seats: return s.Row(PropKind.WaitingSeats, 2, 2.5f);
                case AnchorOption.Seats + 1: return s.Single(PropKind.WaitingSeats, 2.5f);
                // the practice's front desk out from a wall, the staff's chair between it and the wall
                case AnchorOption.DentalDesk:
                {
                    var d = PropFootprints.FootprintOf(PropKind.DentalReception);
                    s.Add(PropKind.DentalReception, s.P(0, WallGap + 1.0f - d.yMin), s.Face);
                    s.Add(PropKind.Chair, s.P(R(-0.3f, 0.3f), WallGap + 0.45f), s.Face);
                    s.Item(s.P(R(-0.5f, 0.5f), WallGap + 1.0f - d.yMin + d.yMax - 0.12f, ClinicRooms.DentalReceptionLedge));
                    return d.width + 0.1f;
                }
                // its fish tank
                case AnchorOption.FishTank:
                {
                    var a = PropFootprints.FootprintOf(PropKind.Aquarium);
                    s.Add(PropKind.Aquarium, s.P(0, PropFootprints.BackOf(PropKind.Aquarium)), s.Face);
                    if (Chance(0.5)) s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.Aquarium), ClinicRooms.AquariumTop)); // (on its flat hood)
                    return a.width + 0.1f;
                }
            }
            return 0f;
        }

        // the surgery (AnchorPlacer.DentalSurgery): two chairs either side of their partition (running out from the wall
        // between them), one chair, the chair lying along the wall with the stool at its head; the cabinet run with the
        // mobile cabinet beside it
        float SurgeryAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.DentalPair:
                {
                    float h = ClinicRooms.DentalPairStep / 2f;
                    DentalBay(s, -h, -1f);
                    DentalBay(s, h, 1f);
                    var p = PropFootprints.FootprintOf(PropKind.DentalPartition);
                    s.Add(PropKind.DentalPartition, s.P(0, p.width / 2f + WallGap), s.Face + 90f);
                    return ClinicRooms.DentalPairStep + PropFootprints.FootprintOf(PropKind.DentalChair).width + 2f * PropFootprints.FootprintOf(PropKind.XrayArm).width;
                }
                case AnchorOption.DentalChair:
                {
                    float side = Chance(0.5) ? 1f : -1f, w = DentalBay(s, 0f, side);
                    for (int i = 0; i < s.Pieces.Count; i++) { var q = s.Pieces[i]; q.Pos -= s.U * (side * PropFootprints.FootprintOf(PropKind.XrayArm).width / 2f); s.Pieces[i] = q; }
                    return w + 0.05f;
                }
                case AnchorOption.DentalBare: return DentalBay(s, 0f, 0f) + 0.05f;
                case AnchorOption.DentalAlong:
                {
                    float w = s.Along(PropKind.DentalChair);
                    var last = s.Pieces[^1];
                    s.Pieces[^1] = new FurniturePiece { Kind = PropKind.DentalChair, Pos = last.Pos + s.U * 0.3f, Yaw = last.Yaw, Solid = true };
                    s.Add(PropKind.OperatorStool, s.P(-w / 2f, 0.5f), s.Face);
                    return w + 0.6f;
                }
                case AnchorOption.DentalCounter:
                {
                    var k = PropFootprints.FootprintOf(PropKind.DentalCounter);
                    bool cart = Chance(0.6);
                    var c = PropFootprints.FootprintOf(PropKind.DentalCart);
                    float wide = k.width + (cart ? c.width + 0.1f : 0f), at = -wide / 2f + k.width / 2f;
                    s.Add(PropKind.DentalCounter, s.P(at, PropFootprints.BackOf(PropKind.DentalCounter)), s.Face);
                    s.Item(s.P(at + R(-0.07f, 0.07f), PropFootprints.BackOf(PropKind.DentalCounter), ClinicRooms.DentalCounterTop)); // (between the sink and the sterilizer)
                    if (cart) s.Add(PropKind.DentalCart, s.P(wide / 2f - c.width / 2f, PropFootprints.BackOf(PropKind.DentalCart)), s.Face);
                    return wide + 0.05f;
                }
                case AnchorOption.Signature: return s.Along(PropKind.DentalChair);
            }
            return 0f;
        }

        /// <summary>
        /// One dental chair at <paramref name="u"/> along the wall, head to it (the model's back): the dentist's stool in the
        /// headroom behind, the X-ray arm on the wall to the <paramref name="side"/> (±1; 0: none). Its width along the wall.
        /// </summary>
        float DentalBay(GroupSpot s, float u, float side)
        {
            var c = PropFootprints.FootprintOf(PropKind.DentalChair);
            s.Add(PropKind.DentalChair, s.P(u, WallGap + ClinicRooms.DentalHeadroom - c.yMin), s.Face);
            s.Add(PropKind.OperatorStool, s.P(u + R(-0.15f, 0.15f), WallGap + ClinicRooms.DentalHeadroom * 0.5f), s.Face + R(-40f, 40f));
            if (side == 0f) return c.width;
            var x = PropFootprints.FootprintOf(PropKind.XrayArm);
            s.Add(PropKind.XrayArm, s.P(u + side * (c.width / 2f + x.width / 2f), PropFootprints.BackOf(PropKind.XrayArm)), s.Face, solid: false);
            return c.width + x.width;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (room.Type == RoomType.Lobby)
            {
                // a dental practice's waiting room: the children's corner, the oral-care stand, rows of seats back to back
                if (roll < 0.3) s.Add(PropKind.KidsCorner, s.P(0, 0), s.Face);
                else if (roll < 0.45) { s.Add(PropKind.OralCareDisplay, s.P(0, 0), s.Face); s.Add(PropKind.Plant, s.P(0.75f, 0), s.Face); }
                else
                {
                    s.Add(PropKind.WaitingSeats, s.P(0, 0.35f), s.Face);
                    s.Add(PropKind.WaitingSeats, s.P(0, -0.35f), s.Back);
                }
                return;
            }
            // a dental chair free in the room (no wall took it), the dentist's stool at its head
            s.Add(PropKind.DentalChair, s.P(0, 0), s.Face);
            s.Add(PropKind.OperatorStool, s.P(R(-0.15f, 0.15f), PropFootprints.FootprintOf(PropKind.DentalChair).yMin - 0.35f), s.Face);
        }
    }
}
