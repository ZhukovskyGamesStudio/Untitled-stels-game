using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The rooms to rest in: the lounge, the game room, the gym, the library, the studio.
    /// </summary>
    internal sealed class LeisureFurnishing : RoomFurnishing
    {
        public LeisureFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Lounge: return LoungeWall(s, roll);
                case RoomType.Gym: return GymWall(s, roll);
                case RoomType.Library: return LibraryWall(room, s, roll);
                case RoomType.Studio: return StudioWall(s, roll);
                case RoomType.GameRoom: return GameRoomWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Gym: return GymAnchor(s, option);
                case RoomType.Library: return LibraryAnchor(s, option);
                case RoomType.Studio: return StudioAnchor(s, option);
                case RoomType.Lounge: return LoungeAnchor(s, option);
                case RoomType.GameRoom: return GameRoomAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.Gym: GymIsland(s, roll); return;
                case RoomType.Library: LibraryIsland(s, roll); return;
                case RoomType.Studio: StudioIsland(s, roll); return;
                case RoomType.GameRoom: GameRoomIsland(s); return;
                case RoomType.Lounge: LoungeIsland(s, roll); return;
            }
        }

        float LoungeWall(GroupSpot s, int roll)
        {
            if (roll < 16)
            {
                s.Add(PropKind.TvStand, s.P(0, PropFootprints.BackOf(PropKind.TvStand)), s.Face);
                s.Add(PropKind.Armchair, s.P(-0.6f, 2.0f), s.Back);
                s.Add(PropKind.Armchair, s.P(0.6f, 2.0f), s.Back);
                return 1.45f;
            }
            if (roll < 30)
            {
                s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face);
                s.Add(PropKind.CoffeeTable, s.P(0, 1.35f), s.Face);
                s.Item(s.P(0, PropFootprints.BackOf(PropKind.Sofa), 0.46f));
                s.Item(s.P(0, 1.35f, 0.42f));
                return s.Clock(2.25f);
            }
            if (roll < 40)
            {   // the sectional against the wall, a lamp table at its end
                s.Add(PropKind.SectionalSofa, s.P(-0.3f, PropFootprints.BackOf(PropKind.SectionalSofa)), s.Face);
                s.Add(PropKind.SideTable, s.P(1.2f, PropFootprints.BackOf(PropKind.SideTable)), s.Face);
                return 3.0f; // (no loot spot: the top beside the lamp is a book's, a real one now and then — PropSpots, PropDressing)
            }
            if (roll < 47) return s.Single(PropKind.ArcadeMachine, 0.8f);
            if (roll < 53) return s.Single(PropKind.Plant, 0.75f);                  // no vending machines
            if (roll < 58) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 65) { s.Add(PropKind.BeanBag, s.P(0, 0.6f), s.Face); return 0.95f; }
            if (roll < 76) { s.Add(PropKind.EggChair, s.P(-0.3f, PropFootprints.BackOf(PropKind.EggChair)), s.Face); s.Add(PropKind.SideTable, s.P(0.45f, PropFootprints.BackOf(PropKind.SideTable)), s.Face); return 1.45f; }
            if (roll < 84) return s.Single(PropKind.MagazineRack, 0.65f); // (no loot spot: its slots hold magazines, grey or a real one — PropFiller, PropDressing)
            if (roll < 92) return s.Single(PropKind.FloorLamp, 0.45f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float LoungeAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.StaffDesk:
                    s.Add(PropKind.Desk, s.P(0, 0.4f + WallGap), s.Face);
                    s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back);
                    return 1.65f;
            }
            return 0f;
        }

        void LoungeIsland(GroupSpot s, double roll)
        {
            if (roll < 0.22) { s.Add(PropKind.PingPongTable, s.P(0, 0), s.Face); s.Item(s.P(0.6f, 0, 0.78f)); }
            else if (roll < 0.72)
            {   // the living corner on a rug: coffee table, sofa, armchairs at its ends
                s.Add(PropKind.AreaRug, s.P(0, -0.3f), s.Face, solid: false);
                s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                s.Add(PropKind.Sofa, s.P(0, -1.15f), s.Face);
                s.Add(PropKind.Armchair, s.P(-1.35f, 0.2f), s.Face + 90f);
                if (Chance(0.6)) s.Add(PropKind.Armchair, s.P(1.35f, 0.2f), s.Face - 90f);
                s.Item(s.P(0, 0, 0.42f));
            }
            else
            {   // the big sectional round a coffee table
                s.Add(PropKind.SectionalSofa, s.P(0, -0.55f), s.Face);
                s.Add(PropKind.AreaRug, s.P(0, 0.6f), s.Face, solid: false);
                s.Add(PropKind.CoffeeTable, s.P(0, 0.85f), s.Face);
                s.Item(s.P(0, 0.85f, 0.42f));
            }
        }

        float GameRoomWall(GroupSpot s, int roll)
        {
            if (roll < 12) { s.Add(PropKind.DartBoard, s.P(0, PropFootprints.BackOf(PropKind.DartBoard)), s.Face, solid: false); return 0.65f; }
            if (roll < 24) return s.Row(PropKind.ArcadeMachine, 2, 0.8f);
            if (roll < 36)
            {   // the bar with stools in front of it
                s.Add(PropKind.BarCounter, s.P(0, PropFootprints.BackOf(PropKind.BarCounter)), s.Face);
                s.Add(PropKind.BarStool, s.P(-0.55f, 0.95f), s.Back);
                s.Add(PropKind.BarStool, s.P(0.55f, 0.95f), s.Back);
                s.Item(s.P(R(-0.7f, 0.7f), PropFootprints.BackOf(PropKind.BarCounter), 1.06f));
                return 2.05f;
            }
            if (roll < 46)
            {
                s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face);
                s.Add(PropKind.CoffeeTable, s.P(0, 1.35f), s.Face);
                s.Item(s.P(0, 1.35f, 0.42f));
                return 2.25f;
            }
            if (roll < 52) return s.Single(PropKind.VendingMachine, 0.95f);
            if (roll < 56) { s.Add(PropKind.BeanBag, s.P(0, 0.6f), s.Face); return 0.95f; }
            if (roll < 66) return s.Single(PropKind.Jukebox, 0.85f);
            if (roll < 78) return s.Row(PropKind.Pinball, 2, 0.8f);
            if (roll < 90)
            {   // the console corner: the TV on its stand, two bean bags in front of it
                s.Add(PropKind.GamingCorner, s.P(0, PropFootprints.BackOf(PropKind.GamingCorner)), s.Face);
                // turned by 15° a 0.9 m bean bag takes 1.1 m: 1.16 m apart, or the two sink into each other
                s.Add(PropKind.BeanBag, s.P(-0.58f, 1.45f), s.Back + 15f);
                s.Add(PropKind.BeanBag, s.P(0.58f, 1.45f), s.Back - 15f);
                s.Item(s.P(0.65f, PropFootprints.BackOf(PropKind.GamingCorner), 0.38f));
                return 1.65f;
            }
            return s.Single(PropKind.Pinball, 0.8f);
        }

        float GameRoomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Row(PropKind.ArcadeMachine, 2, 0.8f);
                case AnchorOption.Smaller:
                    return s.Single(PropKind.ArcadeMachine, 0.8f);
                case AnchorOption.Smallest:
                    { s.Add(PropKind.DartBoard, s.P(0, PropFootprints.BackOf(PropKind.DartBoard)), s.Face, solid: false); return 0.65f; }
            }
            return 0f;
        }

        void GameRoomIsland(GroupSpot s)
        {
            int game = Rng.Next(5);
            if (game == 0) { s.Add(PropKind.PoolTable, s.P(0, 0), s.Face); s.Item(s.P(R(-0.15f, 0.15f), -0.25f + R(-0.02f, 0.02f), 0.81f)); } // (clear cloth on the side the cue does not cross — it lies through the middle — and off the balls: game_room.py, 17 cm and more either way the model is mirrored)
            else if (game == 1) { s.Add(PropKind.Foosball, s.P(0, 0), s.Face); s.Item(s.P(Rng.Next(2) == 0 ? -0.45f : 0.45f, 0, 0.77f)); } // (by a goal: the rods' men stand over the rest of the field)
            else if (game == 2) { s.Add(PropKind.PingPongTable, s.P(0, 0), s.Face); s.Item(s.P(0.6f, 0, 0.78f)); }
            else if (game == 3) { s.Add(PropKind.AirHockey, s.P(0, 0), s.Face); s.Item(s.P(R(-0.6f, 0.6f), 0, 0.85f)); }
            else { s.Add(PropKind.PokerTable, s.P(0, 0), s.Face); s.Chairs(4); s.Item(s.P(R(-0.3f, 0.3f), R(-0.3f, 0.3f), 0.785f)); }
        }

        float GymWall(GroupSpot s, int roll)
        {
            if (roll < 18) return s.Row(PropKind.Treadmill, 2, 0.95f);
            if (roll < 30) return s.Row(PropKind.ExerciseBike, 2, 0.65f);
            if (roll < 40) { s.Single(PropKind.DumbbellRack, 1.5f); return 1.5f; }
            if (roll < 47) { s.Add(PropKind.PunchingBag, s.P(0, 0.75f), s.Face); return 0.8f; }
            if (roll < 52) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 58) return s.Single(PropKind.Bench, 1.7f);
            if (roll < 67) return s.Single(PropKind.KettlebellRack, 1.05f);
            if (roll < 75) return s.Single(PropKind.MatRack, 0.85f);
            if (roll < 85) return s.Single(PropKind.CableMachine, 1.25f);
            if (roll < 94) return s.Along(PropKind.RowingMachine);
            return s.Single(PropKind.PowerCage, 1.45f);
        }

        float GymAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Single(PropKind.DumbbellRack, 1.5f);
                case AnchorOption.Smaller:
                    return s.Single(PropKind.ExerciseBike, 0.65f);
                case AnchorOption.Smallest:
                    return s.Out(PropKind.PunchingBag, 0.5f, 0.7f);
            }
            return 0f;
        }

        void GymIsland(GroupSpot s, double roll)
        {
            if (roll < 0.3) { s.Add(PropKind.WeightBench, s.P(0, 0), s.Face); s.Item(s.P(0.6f, 0.4f)); }
            else if (roll < 0.5) { s.Add(PropKind.Treadmill, s.P(-0.5f, 0), s.Face); s.Add(PropKind.Treadmill, s.P(0.5f, 0), s.Face); }
            else if (roll < 0.72) { s.Add(PropKind.PowerCage, s.P(0, 0), s.Face); s.Item(s.P(0, 0)); }
            else { s.Add(PropKind.RowingMachine, s.P(-0.42f, 0), s.Face); s.Add(PropKind.RowingMachine, s.P(0.42f, 0), s.Face); }
        }

        float LibraryWall(PlanRoom room, GroupSpot s, int roll)
        {
            if (roll < 36)
            {
                s.Row(PropKind.TallBookcase, 2, 1.02f);
                // (no loot spot on the boards any more: they are full of grey books, a real book stands among them now and
                // then — PropFiller, PropDressing; the rolls stay, so the rest of the room is furnished as before)
                if (Chance(0.6)) { R(-0.8f, 0.8f); Rng.Next(3); }
                return 2.05f;
            }
            if (roll < 48)
            {   // a reading corner: the wingback under a floor lamp
                s.Add(PropKind.WingbackChair, s.P(-0.3f, PropFootprints.BackOf(PropKind.WingbackChair) + 0.1f), s.Face);
                s.Add(PropKind.FloorLamp, s.P(0.45f, 0.3f), s.Face);
                return 1.4f;
            }
            if (roll < 54) { s.Add(PropKind.Globe, s.P(0, 0.4f), s.Face + R(-40f, 40f)); return 0.7f; }
            if (roll < 60) return s.Row(PropKind.Bookshelf, 2, 1.02f);
            if (roll < 70) { s.Single(PropKind.CardCatalog, 0.85f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.CardCatalog), 1.305f)); return 0.85f; }
            if (roll < 82)
            {   // a study carrel with its chair
                s.Add(PropKind.StudyCarrel, s.P(0, PropFootprints.BackOf(PropKind.StudyCarrel)), s.Face);
                s.Add(PropKind.Chair, s.P(0, 1.12f), s.Back);
                s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.StudyCarrel) + 0.1f, 0.765f));
                return 1.05f;
            }
            if (roll < 92) return s.Single(PropKind.BookCart, 0.8f);
            { s.Add(PropKind.Lectern, s.P(0, 0.45f), s.Face); return 0.55f; }
        }

        float LibraryAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    return s.Row(PropKind.TallBookcase, 2, 1.02f);
                case AnchorOption.Smaller:
                    return s.Single(PropKind.TallBookcase, 1.05f);
                case AnchorOption.Smallest:
                    return s.Out(PropKind.Globe, 0.4f, 0.7f);
            }
            return 0f;
        }

        void LibraryIsland(GroupSpot s, double roll)
        {
            if (roll < 0.38)
            {   // a reading table, chairs along both sides
                s.Add(PropKind.ReadingTable, s.P(0, 0), s.Face);
                foreach (float u in new[] { -0.5f, 0.5f })
                {
                    s.Add(PropKind.Chair, s.P(u, 0.75f), s.Back);
                    s.Add(PropKind.Chair, s.P(u, -0.75f), s.Face);
                }
                s.Item(s.P(R(-0.7f, 0.7f), R(-0.2f, 0.2f), 0.77f));
            }
            else if (roll < 0.72)
            {   // a double-sided stack of bookcases
                foreach (float u in new[] { -0.5f, 0.5f })
                {
                    s.Add(PropKind.TallBookcase, s.P(u, 0.18f), s.Face);
                    s.Add(PropKind.TallBookcase, s.P(u, -0.18f), s.Back);
                }
                // (no loot spot on the boards: grey books fill them, a real one stands among them now and then — PropFiller;
                // the rolls stay, so the rest is furnished as before)
                R(-0.8f, 0.8f);
                Chance(0.5);
                Rng.Next(3);
            }
            else
            {   // study carrels back to back, a chair at each
                s.Add(PropKind.StudyCarrel, s.P(0, 0.36f), s.Face);
                s.Add(PropKind.StudyCarrel, s.P(0, -0.36f), s.Back);
                s.Add(PropKind.Chair, s.P(0, 1.05f), s.Back);
                s.Add(PropKind.Chair, s.P(0, -1.05f), s.Face);
                s.Item(s.P(R(-0.3f, 0.3f), 0.45f, 0.765f));
            }
        }

        float StudioWall(GroupSpot s, int roll)
        {
            if (roll < 20)
            {
                s.Add(PropKind.MixingDesk, s.P(0, PropFootprints.BackOf(PropKind.MixingDesk)), s.Face);
                s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back);
                s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.MixingDesk) + 0.25f, 0.76f));
                return 1.65f;
            }
            if (roll < 34) { s.Add(PropKind.AcousticPanel, s.P(-0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), s.Face, solid: false); s.Add(PropKind.AcousticPanel, s.P(0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), s.Face, solid: false); return 2.45f; }
            if (roll < 42) { s.Add(PropKind.DrumKit, s.P(0, 0.75f), s.Face); return 1.65f; }
            if (roll < 48) { s.Add(PropKind.MicStand, s.P(0, 0.5f), s.Face); return 0.55f; }
            if (roll < 56) { s.Single(PropKind.StudioCouch, 2.05f); s.Item(s.P(R(-0.6f, 0.6f), PropFootprints.BackOf(PropKind.StudioCouch), 0.465f)); return 2.05f; }
            if (roll < 66) { s.Add(PropKind.SynthStand, s.P(0, PropFootprints.BackOf(PropKind.SynthStand)), s.Face); s.Add(PropKind.BarStool, s.P(0, 0.95f), s.Back); return 1.35f; }
            if (roll < 76) { s.Add(PropKind.AmpCabinet, s.P(-0.25f, PropFootprints.BackOf(PropKind.AmpCabinet)), s.Face); s.Add(PropKind.GuitarStand, s.P(0.4f, PropFootprints.BackOf(PropKind.GuitarStand) + 0.05f), s.Face); s.Item(s.P(-0.25f, PropFootprints.BackOf(PropKind.AmpCabinet), 0.675f)); return 1.2f; }
            if (roll < 84) return s.Row(PropKind.GuitarStand, 2, 0.5f);
            if (roll < 93) return s.Single(PropKind.VocalBooth, 1.25f);
            return s.Single(PropKind.AmpCabinet, 0.75f);
        }

        float StudioAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    s.Add(PropKind.AcousticPanel, s.P(-0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), s.Face, solid: false);
                    s.Add(PropKind.AcousticPanel, s.P(0.62f, PropFootprints.BackOf(PropKind.AcousticPanel)), s.Face, solid: false);
                    s.Add(PropKind.MicStand, s.P(0, 0.9f), s.Face);
                    return 2.45f;
                case AnchorOption.Smaller:
                    return s.Single(PropKind.MixingDesk, 1.65f);
                case AnchorOption.Smallest:
                    { s.Add(PropKind.AcousticPanel, s.P(0, PropFootprints.BackOf(PropKind.AcousticPanel)), s.Face, solid: false); return 1.25f; }
            }
            return 0f;
        }

        void StudioIsland(GroupSpot s, double roll)
        {
            if (roll < 0.4) { s.Add(PropKind.DrumKit, s.P(0, 0), s.Face); }
            else if (roll < 0.7)
            {   // two voices at their mics, facing each other
                s.Add(PropKind.MicStand, s.P(0, 0.45f), s.Back);
                s.Add(PropKind.MicStand, s.P(0, -0.45f), s.Face);
                s.Add(PropKind.BarStool, s.P(0, 1.0f), s.Back);
                s.Add(PropKind.BarStool, s.P(0, -1.0f), s.Face);
            }
            else
            {   // the keyboard player: synth, stool, an amp beside
                s.Add(PropKind.SynthStand, s.P(0, 0), s.Face);
                s.Add(PropKind.BarStool, s.P(0, 0.75f), s.Back);
                s.Add(PropKind.AmpCabinet, s.P(1.1f, 0), s.Face);
            }
        }
    }
}
