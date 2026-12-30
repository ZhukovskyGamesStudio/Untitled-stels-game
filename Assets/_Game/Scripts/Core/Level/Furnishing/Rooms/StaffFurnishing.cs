using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms that keep the staff going: the kitchen, restrooms, the locker room, the nap room, the first-aid room.
    /// </summary>
    internal sealed class StaffFurnishing : RoomFurnishing
    {
        public StaffFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Kitchen: return KitchenWall(s, roll);
                case RoomType.Restroom: return RestroomWall(s, roll);
                case RoomType.NapRoom: return NapRoomWall(s, roll);
                case RoomType.LockerRoom: return LockerRoomWall(s, roll);
                case RoomType.Infirmary: return InfirmaryWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Kitchen: return KitchenAnchor(s, option);
                case RoomType.Restroom: return RestroomAnchor(room, s, option);
                case RoomType.NapRoom: return NapRoomAnchor(s, option);
                case RoomType.LockerRoom: return LockerRoomAnchor(s, option);
                case RoomType.Infirmary: return InfirmaryAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.Kitchen: KitchenIsland(s, roll); return;
                case RoomType.NapRoom: NapRoomIsland(s, roll); return;
                case RoomType.LockerRoom: LockerRoomIsland(s, roll); return;
                case RoomType.Infirmary: InfirmaryIsland(s, roll); return;
            }
        }

        /// <summary>
        /// A hospital kitchen's missing table: the wall passes' first tries all ask for it (some 10 m of wall, a try every
        /// 0.25 m), after them these of 100 rolls (the rest go on down the roll table).
        /// </summary>
        const int KitchenTableTries = 40, KitchenTableRolls = 34;

        float KitchenWall(GroupSpot s, int roll)
        {
            if (!HasFridge) return s.Single(PropKind.Fridge, 0.75f); // every kitchen has its fridge
            // (a hospital's pantry asks for it at its first tries, then on a third of the rolls only: where its doors' and the
            // robots' kept floor left the table no wall, every group of the wall passes was this one, refused — the room stood
            // with a sink and a fridge)
            if (!HasTable && (!Clinic || TableTries++ < KitchenTableTries || roll < KitchenTableRolls))
            {   // and its table: by the wall, a chair on each side of it
                var table = s.P(0, 0.5f + WallGap);
                s.Add(PropKind.RoundTable, table, 0);
                foreach (var d in new[] { s.U, -s.U }) s.Add(PropKind.Chair, table + d * 0.95f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                s.Item(table + Vector3.up * 0.76f);
                return 2.6f;
            }
            if (roll < 26)
            {   // the kitchen run: sink, cooker (or the dishwasher), worktop with the microwave and the coffee machine, cupboards over it
                s.Add(PropKind.KitchenSink, s.P(-1.52f, PropFootprints.BackOf(PropKind.KitchenSink)), s.Face);
                var mid = Chance(0.5) ? PropKind.Stove : PropKind.Dishwasher;
                s.Add(mid, s.P(-0.62f, PropFootprints.BackOf(mid)), s.Face);
                s.Add(PropKind.KitchenCounter, s.P(0.92f, PropFootprints.BackOf(PropKind.KitchenCounter)), s.Face);
                // the counter has its microwave at its local −X: the coffee machine on the other end
                var cx = Quaternion.Euler(0, s.Face, 0) * Vector3.right;
                s.Add(PropKind.CoffeeMachine, s.P(0.92f, PropFootprints.BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, s.Face, solid: false);
                s.Add(PropKind.WallCabinet, s.P(-1.52f, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                s.Add(PropKind.WallCabinet, s.P(0.92f, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                s.Item(s.P(0.9f, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                return 4.3f;
            }
            if (roll < 40)
            {   // a shorter run: the sink and a worktop
                s.Add(PropKind.KitchenSink, s.P(-1.22f, PropFootprints.BackOf(PropKind.KitchenSink)), s.Face);
                s.Add(PropKind.KitchenCounter, s.P(0.62f, PropFootprints.BackOf(PropKind.KitchenCounter)), s.Face);
                s.Add(PropKind.WallCabinet, s.P(-1.22f, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                s.Item(s.P(0.3f, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                return 3.7f;
            }
            // the fridge is there already (one a kitchen): drawers, a pantry, the water, the recycling, the bin
            if (roll < 50) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 58) { s.Single(PropKind.PantryCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.PantryCabinet), 0.915f)); return 0.95f; }
            if (roll < 66) return s.Single(PropKind.RecyclingBins, 1.25f);
            if (roll < 72) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 84)
            {   // a table pushed against the wall, two chairs at it
                s.Add(PropKind.DiningTable, s.P(0, 0.45f + WallGap), s.Face);
                s.Add(PropKind.Chair, s.P(-0.42f, 1.25f), s.Back);
                s.Add(PropKind.Chair, s.P(0.42f, 1.25f), s.Back);
                s.Item(s.P(R(-0.5f, 0.5f), 0.4f, 0.755f));
                return s.Clock(1.65f);
            }
            if (roll < 92) return s.Single(PropKind.TrashBin, 0.45f);
            { s.Single(PropKind.PantryCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.PantryCabinet), 1.315f)); return 0.95f; }
        }

        /// <summary>The kitchen run by <paramref name="option"/> (the whole run, its shorter half, the sink and the fridge); a hospital's staff room takes the two smaller ones.</summary>
        internal static float KitchenAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                case AnchorOption.Smaller:
                {
                    // the kitchen run (or its shorter half): sink, cooker, worktop with its microwave and the coffee machine, cupboards
                    // over it, and the fridge at its end (every kitchen has one); the whole run shifted to centre it
                    bool full = option == AnchorOption.Biggest;
                    float shift = full ? -0.36f : -0.355f;
                    float sink = (full ? -1.52f : -1.22f) + shift, counter = (full ? 0.92f : 0.62f) + shift;
                    s.Add(PropKind.KitchenSink, s.P(sink, PropFootprints.BackOf(PropKind.KitchenSink)), s.Face);
                    if (full) s.Add(PropKind.Stove, s.P(-0.62f + shift, PropFootprints.BackOf(PropKind.Stove)), s.Face);
                    s.Add(PropKind.Fridge, s.P(counter + 1.22f + 0.37f, PropFootprints.BackOf(PropKind.Fridge)), s.Face);
                    s.Add(PropKind.KitchenCounter, s.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter)), s.Face);
                    var cx = Quaternion.Euler(0, s.Face, 0) * Vector3.right;
                    s.Add(PropKind.CoffeeMachine, s.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, s.Face, solid: false);
                    s.Add(PropKind.WallCabinet, s.P(sink, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                    if (full) s.Add(PropKind.WallCabinet, s.P(counter, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                    s.Item(s.P(counter, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                    return full ? 5.02f : 4.41f;
                }
                case AnchorOption.Smallest:
                    // the smallest: the sink and the fridge beside it
                    s.Add(PropKind.KitchenSink, s.P(-0.36f, PropFootprints.BackOf(PropKind.KitchenSink)), s.Face);
                    s.Add(PropKind.WallCabinet, s.P(-0.36f, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
                    s.Add(PropKind.Fridge, s.P(0.61f, PropFootprints.BackOf(PropKind.Fridge)), s.Face);
                    return 1.96f;
            }
            return 0f;
        }

        void KitchenIsland(GroupSpot s, double roll)
        {
            if (roll < 0.35)
            {   // the island: worktop, cupboards to the back, three stools at its overhang
                s.Add(PropKind.KitchenIsland, s.P(0, 0), s.Face);
                for (int i = -1; i <= 1; i++) s.Add(PropKind.BarStool, s.P(i * 0.62f, 0.78f), s.Back);
                s.Item(s.P(R(-0.7f, 0.7f), 0, 0.925f));
            }
            else if (roll < 0.55)
            {   // a breakfast bar: the counter and its stools on the far side
                s.Add(PropKind.BarCounter, s.P(0, 0), s.Face);
                for (int i = -1; i <= 1; i++) s.Add(PropKind.BarStool, s.P(i * 0.62f, 0.62f), s.Back);
                s.Item(s.P(R(-0.6f, 0.6f), 0, 1.06f));
            }
            else if (roll < 0.85)
            {   // the dining table, chairs round it
                s.Add(PropKind.DiningTable, s.P(0, 0), s.Face);
                foreach (float u in new[] { -0.42f, 0.42f })
                {
                    s.Add(PropKind.Chair, s.P(u, 0.78f), s.Back);
                    s.Add(PropKind.Chair, s.P(u, -0.78f), s.Face);
                }
                if (Chance(0.5)) s.Add(PropKind.Chair, s.P(1.12f, 0), s.Face - 90f);
                s.Item(s.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), 0.755f));
            }
            else
            {
                s.Add(PropKind.RoundTable, s.P(0, 0), 0);
                s.Chairs(3 + Rng.Next(2)); // the kitchen table, chairs all round
                s.Item(s.P(R(-0.2f, 0.2f), 0, 0.76f));
            }
        }

        float RestroomWall(GroupSpot s, int roll)
        {
            if (roll < 38)
            {
                for (int i = -1; i <= 1; i++) s.Add(PropKind.ToiletStall, s.P(i * 1.06f, PropFootprints.BackOf(PropKind.ToiletStall)), s.Face);
                s.Item(s.P(0, 2.1f));
                return 3.2f;
            }
            if (roll < 52)
            {   // basins with mirrors, the hand dryer beside them
                s.Add(PropKind.MirrorSink, s.P(-0.62f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                s.Add(PropKind.MirrorSink, s.P(0.18f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                s.Add(PropKind.HandDryer, s.P(0.82f, PropFootprints.BackOf(PropKind.HandDryer)), s.Face, solid: false);
                if (Chance(0.4)) s.Item(s.P(-0.62f, PropFootprints.BackOf(PropKind.MirrorSink), 0.86f));
                return 2.0f;
            }
            if (roll < 64)
            {   // the double vanity, the towels beside it
                s.Add(PropKind.DoubleSink, s.P(-0.15f, PropFootprints.BackOf(PropKind.DoubleSink)), s.Face);
                s.Add(PropKind.TowelDispenser, s.P(0.82f, PropFootprints.BackOf(PropKind.TowelDispenser)), s.Face, solid: false);
                if (Chance(0.4)) s.Item(s.P(-0.15f, PropFootprints.BackOf(PropKind.DoubleSink) + 0.05f, 0.855f));
                return 2.0f;
            }
            if (roll < 74) return s.Row(PropKind.Urinal, 3, 0.7f);
            if (roll < 82) return s.Single(PropKind.JanitorCart, 0.95f);
            if (roll < 88) return s.Hung(PropKind.ChangingTable, 0.95f);
            if (roll < 94) return s.Single(PropKind.SanitaryBin, 0.35f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        float RestroomAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                // the stalls: three, two, one
                case AnchorOption.Stalls:
                    return s.Row(PropKind.ToiletStall, room.Area > 14f ? 3 : 2, 1.06f);
                case AnchorOption.Stalls + 1:
                    return s.Row(PropKind.ToiletStall, room.Area > 14f ? 2 : 1, 1.06f);
                case AnchorOption.Stalls + 2:
                    return s.Row(PropKind.ToiletStall, 1, 1.06f);
                // the basins under their mirrors, the hand dryer beside them
                case AnchorOption.Basins:
                    s.Add(PropKind.MirrorSink, s.P(-0.62f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                    s.Add(PropKind.MirrorSink, s.P(0.18f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                    s.Add(PropKind.HandDryer, s.P(0.82f, PropFootprints.BackOf(PropKind.HandDryer)), s.Face, solid: false);
                    return 2.0f;
                case AnchorOption.Basins + 1:
                    s.Add(PropKind.MirrorSink, s.P(-0.22f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                    s.Add(PropKind.HandDryer, s.P(0.42f, PropFootprints.BackOf(PropKind.HandDryer)), s.Face, solid: false);
                    return 1.2f;
                case AnchorOption.Basins + 2:
                    return s.Single(PropKind.MirrorSink, 0.75f);
                case AnchorOption.Urinals:
                    return s.Row(PropKind.Urinal, 3, 0.7f);
                case AnchorOption.Urinals + 1:
                    return s.Row(PropKind.Urinal, 2, 0.7f);
                case AnchorOption.Urinals + 2:
                    return s.Single(PropKind.Urinal, 0.6f);
            }
            return 0f;
        }

        float LockerRoomWall(GroupSpot s, int roll)
        {
            if (roll < 26) return s.Row(PropKind.Lockers, 3, 1.05f);
            if (roll < 38) return s.Row(PropKind.ShowerStall, 2, 0.98f);
            if (roll < 47)
            {
                s.Add(PropKind.MirrorSink, s.P(-0.25f, PropFootprints.BackOf(PropKind.MirrorSink)), s.Face);
                s.Add(PropKind.HandDryer, s.P(0.45f, PropFootprints.BackOf(PropKind.HandDryer)), s.Face, solid: false);
                return 1.2f;
            }
            if (roll < 56) { s.Add(PropKind.Bench, s.P(0, 0.35f), s.Face); if (Chance(0.4)) s.Item(s.P(R(-0.5f, 0.5f), 0.35f, 0.46f)); return 1.65f; }
            if (roll < 60) return s.Single(PropKind.TrashBin, 0.45f);
            if (roll < 70) { s.Single(PropKind.TowelShelf, 0.95f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.TowelShelf), 0.865f)); return 0.95f; }
            // (loot in the middle of the top: a pair of boots may stand at each end — PropDressing)
            if (roll < 80) { s.Single(PropKind.ShoeRack, 1.05f); s.Item(s.P(R(-0.3f, 0.3f) * 0.1f, PropFootprints.BackOf(PropKind.ShoeRack), 0.605f)); return 1.05f; }
            if (roll < 88) return s.Single(PropKind.WeighingScale, 0.45f);
            return s.Single(PropKind.LaundryCart, 0.85f);
        }

        float LockerRoomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Row(PropKind.Lockers, 2, 1.05f);
                case AnchorOption.Smaller:
                    return s.Single(PropKind.Lockers, 1.05f);
                case AnchorOption.Smallest:
                    return s.Out(PropKind.Bench, 0.3f, 1.65f);
            }
            return 0f;
        }

        void LockerRoomIsland(GroupSpot s, double roll)
        {
            if (roll < 0.5) { s.Add(PropKind.Bench, s.P(0, 0), s.Face); if (Chance(0.5)) s.Item(s.P(R(-0.5f, 0.5f), 0, 0.46f)); }
            else { s.Add(PropKind.BenchIsland, s.P(0, 0), s.Face); s.Item(s.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.25f : -0.25f, 0.455f)); }
        }

        float NapRoomWall(GroupSpot s, int roll)
        {
            if (roll < 26) { s.Row(PropKind.SleepPod, 2, 1.15f); s.Item(s.P(R(-0.6f, 0.6f), 2.35f)); return 2.3f; }
            if (roll < 36) { s.Add(PropKind.Hammock, s.P(0, 0.55f), s.Face); return 2.65f; }
            if (roll < 42) { s.Add(PropKind.BeanBag, s.P(0, 0.6f), s.Face); return 0.95f; }
            if (roll < 46) return s.Single(PropKind.FloorLamp, 0.45f);
            if (roll < 60)
            {   // the bunk bed lengthwise along the wall, the night table at its head
                float w = s.Along(PropKind.BunkBed, 0.3f);
                s.Add(PropKind.NightTable, s.P(0.3f - w / 2f - 0.3f, PropFootprints.BackOf(PropKind.NightTable)), s.Face);
                s.Item(s.P(0.3f, 0.5f, 0.505f));
                return w + 0.6f;
            }
            if (roll < 74)
            {
                s.Add(PropKind.Daybed, s.P(-0.3f, PropFootprints.BackOf(PropKind.Daybed)), s.Face);
                s.Add(PropKind.NightTable, s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable)), s.Face);
                s.Item(s.P(1.0f, PropFootprints.BackOf(PropKind.NightTable), 0.405f));
                return 2.6f;
            }
            if (roll < 84) { s.Add(PropKind.FloorCushions, s.P(0, 0.7f), s.Face); return 1.2f; }
            if (roll < 92) return s.Single(PropKind.NightTable, 0.55f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float NapRoomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Single(PropKind.SleepPod, PropFootprints.FootprintOf(PropKind.SleepPod).width + 0.05f); // (head to the wall: the pod opens at its foot, rest_rooms.py)
                case AnchorOption.Smaller:
                    return s.Out(PropKind.BeanBag, 0.6f, 0.95f);
            }
            return 0f;
        }

        void NapRoomIsland(GroupSpot s, double roll)
        {
            if (roll < 0.32) s.Add(PropKind.Hammock, s.P(0, 0), s.Face);
            else if (roll < 0.6)
            {
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.BeanBag, s.P(-1.0f, 0.2f), s.Face + 60f);
                s.Add(PropKind.BeanBag, s.P(1.0f, 0.2f), s.Face - 60f);
                s.Item(s.P(0, 0, 0.42f));
            }
            else if (roll < 0.8)
            {   // a daybed screened off by its curtain, the night table at its head
                s.Add(PropKind.Daybed, s.P(0, 0), s.Face);
                s.Add(PropKind.CurtainDivider, s.P(0, -0.62f), s.Face);
                s.Add(PropKind.NightTable, s.P(1.3f, -0.1f), s.Face);
                s.Item(s.P(1.3f, -0.1f, 0.405f));
            }
            else { s.Add(PropKind.FloorCushions, s.P(0, 0), s.Face); s.Add(PropKind.FloorLamp, s.P(0.95f, -0.4f), s.Face); }
        }

        float InfirmaryWall(GroupSpot s, int roll)
        {
            if (roll < 22) { s.Row(PropKind.HospitalBed, 2, 1.15f); s.Item(s.P(R(-0.5f, 0.5f), 1.2f, 0.66f)); return 2.3f; }
            if (roll < 34) { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
            if (roll < 41) { s.Add(PropKind.PrivacyScreen, s.P(0, 0.35f), s.Face); return 1.65f; }
            if (roll < 47) { s.Single(PropKind.MirrorSink, 0.75f); return 0.75f; }
            if (roll < 52) return s.Single(PropKind.Cabinet, 0.95f);
            if (roll < 64)
            {   // the doctor's desk at the wall, the doctor's chair in front of it
                s.Add(PropKind.DoctorDesk, s.P(0, PropFootprints.BackOf(PropKind.DoctorDesk)), s.Face);
                s.Add(PropKind.Chair, s.P(-0.3f, 1.1f), s.Back);
                s.Item(s.P(0.35f, PropFootprints.BackOf(PropKind.DoctorDesk) + 0.1f, 0.765f));
                return s.Clock(1.45f);
            }
            if (roll < 74) { float w = s.Along(PropKind.ExamTable); s.Item(s.P(0, 0.35f + WallGap, 0.725f)); return w; }
            if (roll < 80) return s.Hung(PropKind.DefibCabinet, 0.45f);
            if (roll < 90) { s.Add(PropKind.Wheelchair, s.P(0, PropFootprints.BackOf(PropKind.Wheelchair)), s.Face); return 0.7f; }
            return s.Single(PropKind.IvStand, 0.5f);
        }

        float InfirmaryAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    { float w = s.Along(PropKind.HospitalBed); s.Item(s.P(0, 0.5f, 0.66f)); return w; }
                case AnchorOption.Smaller:
                    { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case AnchorOption.Smallest:
                    return s.Out(PropKind.PrivacyScreen, 0.3f, 1.65f);
                case AnchorOption.Signature:
                    return s.Along(PropKind.ExamTable);
            }
            return 0f;
        }

        void InfirmaryIsland(GroupSpot s, double roll)
        {
            if (roll < 0.5)
            {
                s.Add(PropKind.HospitalBed, s.P(0, 0), s.Face);
                s.Add(PropKind.PrivacyScreen, s.P(1.25f, 0), s.Face + 90f);
                s.Add(PropKind.IvStand, s.P(-0.8f, -0.6f), s.Face);
                s.Item(s.P(0.1f, -0.05f, 0.69f)); // (flat on every bedding of the bed)
            }
            else
            {   // the examination couch, the drip by it
                s.Add(PropKind.ExamTable, s.P(0, 0), s.Face);
                s.Add(PropKind.IvStand, s.P(0.65f, -0.55f), s.Face);
                s.Item(s.P(0, 0.3f, 0.725f));
            }
        }
    }
}
