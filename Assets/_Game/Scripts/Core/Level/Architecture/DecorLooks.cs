using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Which room a piece of the architecture is in and which of the style's room looks dresses it (its walls, its ceiling).
    /// </summary>
    public static class DecorLooks
    {
        /// <summary>
        /// The room a face looks into, or null: probed in front of its middle, then of its quarters, ever deeper (behind a
        /// slanted wall the cells next to it are the sealed pocket, not the room).
        /// </summary>
        internal static PlanRoom RoomOf(WallFace f, LevelLayout layout)
        {
            if (layout == null || layout.Plan == null) return null;
            if (f.Room >= 0 && f.Room < layout.Plan.Rooms.Count) return layout.Plan.Rooms[f.Room]; // (the builder knew it)
            foreach (float depth in new[] { 0.3f, 0.7f, 1.2f })
                foreach (float t in new[] { 0.5f, 0.25f, 0.75f })
                {
                    var room = layout.Plan.RoomAt(f.At(f.Length * t) + f.Normal * depth + Vector3.up * 0.5f);
                    if (room != null) return room;
                }
            return null;
        }

        /// <summary>The style's own look (<see cref="StyleGeometry.RoomLooks"/>) for the room a face looks into, or −1.</summary>
        internal static int LookOf(WallFace f, LevelLayout layout, StyleGeometry g)
        {
            if (g.RoomLooks == null || g.RoomLooks.Length == 0) return -1;
            var room = RoomOf(f, layout);
            return room != null ? g.RoomLookOf(LookType(room, layout), LookPick(room, layout)) : -1;
        }

        /// <summary>
        /// Which of a room type's several looks this very room wears (<see cref="StyleGeometry.RoomLookOf"/>): from the house seed —
        /// a hospital's pharmacy, intensive care and archive by what they are (<see cref="ClinicRooms.PharmacyLayoutOf"/>, <see cref="ClinicRooms.IcuLayoutOf"/>, <see cref="ClinicRooms.ArchiveLayoutOf"/>: their looks are listed in that order),
        /// its treatment rooms, reception and imaging by what the hospital is (<see cref="ClinicRooms.SpecialtyOf"/>: the general look, the dental clinic's, the eye clinic's).
        /// </summary>
        /// <summary>
        /// The room type whose look a room wears: its own, but every room under the street floor (the apartment block's
        /// technical basement: its corridor and stair hall too) is dressed as a plant room — no stairwell paint down there.
        /// </summary>
        public static RoomType LookType(PlanRoom room, LevelLayout layout) =>
            layout != null && room != null && room.Floor < layout.Ground ? RoomType.Utility : room != null ? room.Type : default;

        /// <summary>Which of its accents a house has (<see cref="HouseLook.Accents"/>): a hospital's goes with its finish, listed in the same order.</summary>
        public static int AccentOf(LevelLayout layout) => layout != null && layout.PlanKind == HouseKind.Hospital ? HospitalProfile.FinishOf(layout.Seed) : 0;

        public static int LookPick(PlanRoom room, LevelLayout layout)
        {
            if (layout == null || room == null) return 0;
            if (room.Type == RoomType.Pharmacy) return (int)ClinicRooms.PharmacyLayoutOf(layout.Seed);
            if (room.Type == RoomType.IntensiveCare) return (int)ClinicRooms.IcuLayoutOf(layout.Seed, room);
            if (room.Type == RoomType.Archive) return (int)ClinicRooms.ArchiveLayoutOf(layout.Seed, room.Id);
            // (a hospital's treatment rooms, reception and imaging: the general look, the dental clinic's, the eye clinic's — in that order)
            if (room.Type is RoomType.Infirmary or RoomType.Lobby or RoomType.Imaging && layout.PlanKind == HouseKind.Hospital)
            {
                int specialty = (int)ClinicRooms.SpecialtyOf(layout.Seed), finish = HospitalProfile.FinishOf(layout.Seed);
                // (a general hospital's treatment rooms and reception wear the house's finish: listed after the two clinics')
                return specialty == 0 && finish > 0 && room.Type != RoomType.Imaging ? (int)HospitalSpecialty.Eye + finish : specialty;
            }
            // (the rest of a hospital in one finish, so two hospitals are not painted alike)
            if (layout.PlanKind == HouseKind.Hospital && HospitalProfile.WearsFinish(room.Type)) return HospitalProfile.FinishOf(layout.Seed);
            return LevelRandom.Mix(layout.Seed, Salt.RoomLooks, room.Id) & 0x7FFFFFFF;
        }

        /// <summary>
        /// The ceiling finish a wall face ends under: its room's own or the style's; none below the top storey of a tall
        /// room (no ceiling there to end under).
        /// </summary>
        internal static Material CeilingOver(WallFace f, LevelLayout layout, StyleGeometry g)
        {
            var room = RoomOf(f, layout);
            if (room == null) return g.CeilingFinish;
            if (f.Floor != room.Floor + room.Levels - 1) return null;
            int k = CeilingLookOf(room, g, layout);
            return k >= 0 ? g.RoomLooks[k].Ceiling : g.CeilingFinish;
        }

        /// <summary>The look of a room type with a ceiling of its own, or −1.</summary>
        internal static int CeilingLookOf(PlanRoom room, StyleGeometry g, LevelLayout layout)
        {
            int k = g != null ? g.RoomLookOf(LookType(room, layout), LookPick(room, layout)) : -1;
            return k >= 0 && g.RoomLooks[k].Ceiling != null && room.Levels == 1 ? k : -1;
        }
    }
}
