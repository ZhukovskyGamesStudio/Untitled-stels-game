using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// An eye clinic's own rooms (<see cref="HospitalSpecialty.Eye"/>): its treatment rooms are examination lanes (the
    /// refraction unit back to a wall, the acuity chart on the far wall before the patient, the instrument table, the trial
    /// lens cabinet), its reception an optician's (the front desk, the wall of frames, the fitting table, frame towers,
    /// rows of seats).
    /// </summary>
    internal sealed class EyeFurnishing : RoomFurnishing
    {
        public EyeFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            if (room.Type == RoomType.Lobby)
            {
                // an optician's: the wall of frames, seats along the walls, a frame tower, plants, a mirror's worth of wall, water
                if (roll < 26)
                {
                    s.Single(PropKind.FrameDisplayWall, PropFootprints.FootprintOf(PropKind.FrameDisplayWall).width + 0.05f);
                    if (Chance(0.4)) s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FrameDisplayWall) + ClinicRooms.FrameWallLoot, ClinicRooms.FrameWallTop));
                    return PropFootprints.FootprintOf(PropKind.FrameDisplayWall).width + 0.05f;
                }
                if (roll < 54) return s.Single(PropKind.WaitingSeats, 2.5f);
                if (roll < 62) return s.Single(PropKind.FrameDisplayTower, PropFootprints.FootprintOf(PropKind.FrameDisplayTower).width + 0.2f);
                if (roll < 76) return s.Single(PropKind.Plant, 0.75f);
                if (roll < 84) return s.Single(PropKind.MagazineRack, 0.6f);
                if (roll < 92) return s.Single(PropKind.WaterCooler, 0.5f);
                return s.Hung(PropKind.HandSanitizer, 0.3f);
            }
            // an eye room's walls: the instrument table, the trial lens cabinet, a cupboard, the basin, the sanitizer, a bin
            if (roll < 24) return InstrumentTable(s, Chance(0.5));
            if (roll < 44) return TrialLens(s);
            if (roll < 60) return s.Single(PropKind.Cabinet, 0.95f); // (no chart or stool here: away from the unit they mean nothing)
            if (roll < 70 && !Inside.Has(room, PropKind.MirrorSink)) return s.Single(PropKind.MirrorSink, 0.75f); // (one basin a room)
            if (roll < 70) return s.Single(PropKind.Cabinet, 0.95f);
            if (roll < 82) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 90) return s.Single(PropKind.Plant, 0.75f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        /// <summary>The instrument table with its auto-refractor against the wall, something on it when <paramref name="loot"/>.</summary>
        float InstrumentTable(GroupSpot s, bool loot)
        {
            s.Single(PropKind.EyeInstrumentTable, PropFootprints.FootprintOf(PropKind.EyeInstrumentTable).width + 0.1f);
            if (loot) s.Item(s.P(ClinicRooms.EyeTableLoot.x, PropFootprints.BackOf(PropKind.EyeInstrumentTable) + ClinicRooms.EyeTableLoot.y, ClinicRooms.EyeTableTop));
            return PropFootprints.FootprintOf(PropKind.EyeInstrumentTable).width + 0.1f;
        }

        /// <summary>The trial lens cabinet against the wall, something by its open case.</summary>
        float TrialLens(GroupSpot s)
        {
            s.Single(PropKind.TrialLensCabinet, PropFootprints.FootprintOf(PropKind.TrialLensCabinet).width + 0.1f);
            s.Item(s.P(ClinicRooms.TrialLensLoot.x, PropFootprints.BackOf(PropKind.TrialLensCabinet) + ClinicRooms.TrialLensLoot.y, ClinicRooms.TrialLensTop));
            return PropFootprints.FootprintOf(PropKind.TrialLensCabinet).width + 0.1f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option) => room.Type == RoomType.Lobby ? LobbyAnchor(s, option) : ExamAnchor(room, s, option);

        float LobbyAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Seats: return s.Row(PropKind.WaitingSeats, 2, 2.5f);
                case AnchorOption.Seats + 1: return s.Single(PropKind.WaitingSeats, 2.5f);
                // the optician's front desk out from a wall, the staff's chair between it and the wall
                case AnchorOption.OpticalDesk:
                {
                    var d = PropFootprints.FootprintOf(PropKind.OpticalReception);
                    float n = WallGap + 1.0f - d.yMin;
                    s.Add(PropKind.OpticalReception, s.P(0, n), s.Face);
                    s.Add(PropKind.Chair, s.P(R(-0.3f, 0.3f), WallGap + 0.45f), s.Face);
                    s.Item(s.P(ClinicRooms.OpticalDeskLoot.x, n + ClinicRooms.OpticalDeskLoot.y, ClinicRooms.OpticalDeskTop));
                    return d.width + 0.1f;
                }
                // the wall of frames: two units, one
                case AnchorOption.FrameWall:
                case AnchorOption.FrameWall + 1:
                {
                    var w = PropFootprints.FootprintOf(PropKind.FrameDisplayWall);
                    int units = option == AnchorOption.FrameWall ? 2 : 1;
                    for (int i = 0; i < units; i++)
                    {
                        float u = (i - (units - 1) / 2f) * w.width;
                        s.Add(PropKind.FrameDisplayWall, s.P(u, PropFootprints.BackOf(PropKind.FrameDisplayWall)), s.Face);
                    }
                    if (Chance(0.5)) s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FrameDisplayWall) + ClinicRooms.FrameWallLoot, ClinicRooms.FrameWallTop)); // (on its base cabinet)
                    return units * w.width + 0.1f;
                }
            }
            return 0f;
        }

        // the examination room (AnchorPlacer.EyeRoom): the refraction unit back to the wall — first where the room runs a
        // lane's length before it —, the acuity chart alone, the instrument table, the trial lens cabinet
        float ExamAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.EyeLane:
                case AnchorOption.EyeUnit:
                {
                    var c = PropFootprints.FootprintOf(PropKind.EyeExamUnit);
                    float n = WallGap + ClinicRooms.EyeUnitBack - c.yMin;
                    float width = c.width + 0.6f;
                    if (option == AnchorOption.EyeLane)
                    {
                        // (from where the patient's eyes end up: the anchor shifts the group by half its width after this)
                        var eyes = s.P(width / 2f - ClinicRooms.EyeStoolSide * 0.3f + ClinicRooms.EyeChairX, n + ClinicRooms.EyeFromMiddle);
                        float lane = Inside.RunTo(room, eyes, s.N);
                        if (lane < ClinicRooms.EyeLaneMin || lane > ClinicRooms.EyeLaneMax) return -1f; // (not here: the next spot along the wall)
                        // (nor where the far wall there is a window: the chart hangs on the wall, never over the glass)
                        var chart = eyes + s.N * (lane - PropFootprints.BackOf(PropKind.VisionChart));
                        if (Windows != null && Windows[room.Floor].Overlaps(PropFootprints.FootAt(PropKind.VisionChart, chart, s.Back))) return -1f;
                    }
                    UnitAt(s, -ClinicRooms.EyeStoolSide * 0.3f, n); // (the group's middle between the unit and its stool)
                    return width;
                }
                case AnchorOption.EyeChart:
                    s.Add(PropKind.VisionChart, s.P(0, PropFootprints.BackOf(PropKind.VisionChart)), s.Face, solid: false);
                    return PropFootprints.FootprintOf(PropKind.VisionChart).width + 0.1f;
                case AnchorOption.EyeTable:
                {
                    var t = PropFootprints.FootprintOf(PropKind.EyeInstrumentTable);
                    s.Add(PropKind.EyeInstrumentTable, s.P(0, PropFootprints.BackOf(PropKind.EyeInstrumentTable)), s.Face);
                    if (Chance(0.5)) s.Item(s.P(ClinicRooms.EyeTableLoot.x, PropFootprints.BackOf(PropKind.EyeInstrumentTable) + ClinicRooms.EyeTableLoot.y, ClinicRooms.EyeTableTop));
                    return t.width + 0.1f;
                }
                case AnchorOption.TrialLens:
                    s.Add(PropKind.TrialLensCabinet, s.P(0, PropFootprints.BackOf(PropKind.TrialLensCabinet)), s.Face);
                    s.Item(s.P(ClinicRooms.TrialLensLoot.x, PropFootprints.BackOf(PropKind.TrialLensCabinet) + ClinicRooms.TrialLensLoot.y, ClinicRooms.TrialLensTop));
                    return PropFootprints.FootprintOf(PropKind.TrialLensCabinet).width + 0.1f;
                case AnchorOption.Signature:
                    return s.Single(PropKind.EyeExamUnit, PropFootprints.FootprintOf(PropKind.EyeExamUnit).width + 0.1f);
            }
            return 0f;
        }

        /// <summary>The refraction unit at (u, from the wall) of a spot, its back to the wall, the doctor's stool on its free side.</summary>
        internal void UnitAt(GroupSpot s, float u, float n)
        {
            var c = PropFootprints.FootprintOf(PropKind.EyeExamUnit);
            s.Add(PropKind.EyeExamUnit, s.P(u, n), s.Face);
            s.Add(PropKind.OperatorStool, s.P(u + ClinicRooms.EyeStoolSide * (c.width / 2f + 0.3f), n + R(-0.1f, 0.2f)), s.Face + R(-60f, 60f));
            if (Chance(0.3)) s.Item(s.P(u + ClinicRooms.ExamUnitLoot.x, n + ClinicRooms.ExamUnitLoot.y, ClinicRooms.SlitLampTableTop)); // (on the slit lamp's table, past its chin rest)
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (room.Type == RoomType.Lobby)
            {
                // an optician's shop floor: the fitting table with its two chairs, a frame tower, rows of seats back to back
                if (roll < 0.35) { s.Add(PropKind.FittingTable, s.P(0, 0), s.Face); if (Chance(0.4)) s.Item(s.P(ClinicRooms.FittingLoot.x, ClinicRooms.FittingLoot.y, ClinicRooms.FittingTableTop)); }
                else if (roll < 0.6) { s.Add(PropKind.FrameDisplayTower, s.P(0, 0), s.Face + R(-30f, 30f)); s.Add(PropKind.Plant, s.P(0.8f, 0), s.Face); }
                else
                {
                    s.Add(PropKind.WaitingSeats, s.P(0, 0.35f), s.Face);
                    s.Add(PropKind.WaitingSeats, s.P(0, -0.35f), s.Back);
                }
                return;
            }
            // the refraction unit free in the room (no wall took it), the doctor's stool at its side
            UnitAt(s, 0f, 0f);
        }
    }
}
