using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The free-standing groups in the middle of a room, with aisles round them: desk clusters, tables with chairs, the lab's benches.
    /// </summary>
    internal sealed class IslandPlacer : FurnishWorker
    {
        public IslandPlacer(FurnishSite site) : base(site) { }

        internal void Islands(PlanRoom room, int count)
        {
            if (count <= 0) return;
            if (room.Type == RoomType.Lab && Clinic && LabRowsPlaced) return; // (the lab's rows are its middle)
            if (room.Type == RoomType.Lab && Clinic && !BareIsland)
            {
                // no row out from a wall fit (doorways, windows, the terminal desk): free-standing rows of bench modules in
                // the middle — two end to end, else one — then the bench pairs: while the island fit nowhere every try asked
                // for it again, and the middle stayed bare
                m_IslandModules = 2;
                int got = IslandsAt(room, count);
                m_IslandModules = 1;
                if (got == 0) got = IslandsAt(room, 1);
                m_NoLabIsland = true;
                IslandsAt(room, count - got);
                m_NoLabIsland = false;
                return;
            }
            IslandsAt(room, count);
        }

        bool m_NoLabIsland; // (Islands: the lab island was tried; the benches now)

        int m_IslandModules = 1; // (Islands: bench modules end to end in a lab's free-standing row)

        /// <summary>Up to <paramref name="count"/> island groups, middle first; how many went in.</summary>
        int IslandsAt(PlanRoom room, int count)
        {
            if (count <= 0) return 0;
            var spots = new List<Vector3>();
            var b = room.Bounds;
            for (float x = b.xMin + 1.5f; x < b.xMax - 1.4f; x += 0.5f)
                for (float z = b.yMin + 1.5f; z < b.yMax - 1.4f; z += 0.5f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, LevelLayout.FloorY(room.Floor), z));
            // closest to the centre first, a little shuffled
            var c = room.Center;
            var keys = new Dictionary<Vector3, float>();
            foreach (var s in spots) keys[s] = (s - c).sqrMagnitude + (float)Rng.NextDouble() * 6f;
            spots.Sort((p, q) => keys[p].CompareTo(keys[q]));
            int placed = 0;
            foreach (var s in spots)
            {
                if (placed >= count) break;
                bool turn = Chance(0.5);
                var f = new WallFrame(s, turn ? Vector3.forward : Vector3.right, turn ? Vector3.left : Vector3.forward);
                var batch = new PieceBatch();
                Island(room, f, batch);
                // a small room keeps a narrower way round its table (the walk check at placement has the last word)
                float aisle = room.Area < 24f ? 0.8f : batch.Pieces.Exists(p => p.Kind == PropKind.LabIsland) ? ClinicRooms.LabIslandAisle : Aisle;
                if (batch.Pieces.Count > 0 && Placer.TryCommit(room, batch, 0.05f, aisle)) placed++;
            }
            return placed;
        }

        /// <summary>One island group of the room's type around frame origin.</summary>
        internal void Island(PlanRoom room, WallFrame f, PieceBatch b)
        {
            double roll = Rng.NextDouble();
            switch (room.Type)
            {
                case RoomType.Living:
                    // the rug and the coffee table on it, a magazine or a cup
                    b.Add(PropKind.AreaRug, f.P(0, 0), f.Face, solid: false);
                    b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                    if (roll < 0.6) b.Item(f.P(R(-0.3f, 0.3f), 0, 0.45f));
                    break;
                case RoomType.ChargingStation:
                    // the generator in the middle; later islands: battery stacks back to back
                    if (!GeneratorPlaced) { b.Add(PropKind.Generator, f.P(0, 0), f.Face); break; }
                    b.Add(PropKind.BatteryStack, f.P(0, 0.31f), f.Face);
                    b.Add(PropKind.BatteryStack, f.P(0, -0.31f), f.Back);
                    break;
                case RoomType.OpenSpace:
                    if (roll < 0.62) DeskCluster(f, b);
                    else if (roll < 0.78)
                    {   // standing desks back to back, a planter at the end
                        b.Add(PropKind.StandingDesk, f.P(0, 0.38f), f.Face);
                        b.Add(PropKind.StandingDesk, f.P(0, -0.38f), f.Back);
                        b.Add(PropKind.PlanterDivider, f.P(1.12f, 0), f.Face + 90f);
                        b.Item(f.P(R(-0.4f, 0.4f), Chance(0.5) ? 0.4f : -0.4f, 1.105f));
                    }
                    else if (roll < 0.88)
                    {   // two quiet pods facing each other over a pedestal
                        b.Add(PropKind.SofaPod, f.P(0, 0.75f), f.Back);
                        b.Add(PropKind.SofaPod, f.P(0, -0.75f), f.Face);
                    }
                    else { b.Add(PropKind.RoundTable, f.P(0, 0), 0); Chairs(f, b, 3); }
                    break;
                case RoomType.Meeting:
                    if (room.Area > 26f && roll < 0.55)
                    {   // the board table: chairs down both sides and one at each end
                        b.Add(PropKind.ConferenceTable, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, 0.95f), f.Back);
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, -0.95f), f.Face);
                        }
                        b.Add(PropKind.MeetingChair, f.P(-2.15f, 0), f.Face + 90f);
                        b.Add(PropKind.MeetingChair, f.P(2.15f, 0), f.Face - 90f);
                        b.Item(f.P(R(-1.4f, 1.4f), R(-0.3f, 0.3f), 0.755f));
                    }
                    else if (room.Area > 20f && roll < 0.85)
                    {
                        b.Add(PropKind.MeetingTable, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, 1.0f), f.Back);
                            b.Add(PropKind.MeetingChair, f.P(i * 1.1f, -1.0f), f.Face);
                        }
                        b.Item(f.P(R(-1.2f, 1.2f), R(-0.3f, 0.3f), 0.78f));
                    }
                    else { b.Add(PropKind.RoundTable, f.P(0, 0), 0); Chairs(f, b, 4); b.Item(f.P(0, 0, 0.76f)); }
                    break;
                case RoomType.Kitchen:
                    if (roll < 0.35)
                    {   // the island: worktop, cupboards to the back, three stools at its overhang
                        b.Add(PropKind.KitchenIsland, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.BarStool, f.P(i * 0.62f, 0.78f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), 0, 0.925f));
                    }
                    else if (roll < 0.55)
                    {   // a breakfast bar: the counter and its stools on the far side
                        b.Add(PropKind.BarCounter, f.P(0, 0), f.Face);
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.BarStool, f.P(i * 0.62f, 0.62f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), 0, 1.06f));
                    }
                    else if (roll < 0.85)
                    {   // the dining table, chairs round it
                        b.Add(PropKind.DiningTable, f.P(0, 0), f.Face);
                        foreach (float u in new[] { -0.42f, 0.42f })
                        {
                            b.Add(PropKind.Chair, f.P(u, 0.78f), f.Back);
                            b.Add(PropKind.Chair, f.P(u, -0.78f), f.Face);
                        }
                        if (Chance(0.5)) b.Add(PropKind.Chair, f.P(1.12f, 0), f.Face - 90f);
                        b.Item(f.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), 0.755f));
                    }
                    else
                    {
                        b.Add(PropKind.RoundTable, f.P(0, 0), 0);
                        Chairs(f, b, 3 + Rng.Next(2)); // the kitchen table, chairs all round
                        b.Item(f.P(R(-0.2f, 0.2f), 0, 0.76f));
                    }
                    break;
                case RoomType.Gym:
                    if (roll < 0.3) { b.Add(PropKind.WeightBench, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0.4f)); }
                    else if (roll < 0.5) { b.Add(PropKind.Treadmill, f.P(-0.5f, 0), f.Face); b.Add(PropKind.Treadmill, f.P(0.5f, 0), f.Face); }
                    else if (roll < 0.72) { b.Add(PropKind.PowerCage, f.P(0, 0), f.Face); b.Item(f.P(0, 0)); }
                    else { b.Add(PropKind.RowingMachine, f.P(-0.42f, 0), f.Face); b.Add(PropKind.RowingMachine, f.P(0.42f, 0), f.Face); }
                    break;
                case RoomType.Library:
                    if (roll < 0.38)
                    {   // a reading table, chairs along both sides
                        b.Add(PropKind.ReadingTable, f.P(0, 0), f.Face);
                        foreach (float u in new[] { -0.5f, 0.5f })
                        {
                            b.Add(PropKind.Chair, f.P(u, 0.75f), f.Back);
                            b.Add(PropKind.Chair, f.P(u, -0.75f), f.Face);
                        }
                        b.Item(f.P(R(-0.7f, 0.7f), R(-0.2f, 0.2f), 0.77f));
                    }
                    else if (roll < 0.72)
                    {   // a double-sided stack of bookcases
                        foreach (float u in new[] { -0.5f, 0.5f })
                        {
                            b.Add(PropKind.TallBookcase, f.P(u, 0.18f), f.Face);
                            b.Add(PropKind.TallBookcase, f.P(u, -0.18f), f.Back);
                        }
                        // (no loot spot on the boards: grey books fill them, a real one stands among them now and then — PropFiller;
                        // the rolls stay, so the rest is furnished as before)
                        R(-0.8f, 0.8f);
                        Chance(0.5);
                        Rng.Next(3);
                    }
                    else
                    {   // study carrels back to back, a chair at each
                        b.Add(PropKind.StudyCarrel, f.P(0, 0.36f), f.Face);
                        b.Add(PropKind.StudyCarrel, f.P(0, -0.36f), f.Back);
                        b.Add(PropKind.Chair, f.P(0, 1.05f), f.Back);
                        b.Add(PropKind.Chair, f.P(0, -1.05f), f.Face);
                        b.Item(f.P(R(-0.3f, 0.3f), 0.45f, 0.765f));
                    }
                    break;
                case RoomType.CopyRoom:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.Desk, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.Desk, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.PaperStack, f.P(1.3f, 0), f.Face);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.3f, 0.77f));
                    }
                    else
                    {   // the binding table, the mail cart beside it
                        b.Add(PropKind.WorkTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.MailCart, f.P(1.35f, 0), f.Face + 90f);
                        b.Item(f.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), DeskTop + 0.005f));
                    }
                    break;
                case RoomType.ControlRoom:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.ConsoleDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(-0.6f, 0.85f), f.Back);
                        b.Add(PropKind.OperatorChair, f.P(0.6f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.7f, 0.7f), 0.3f, DeskTop + 0.005f)); // (its top is the desks' now, in front of the keyboards and short of the phone: control_desks.py)
                    }
                    else
                    {   // the supervisor's desk: screens at its back, two operators at its front
                        b.Add(PropKind.SupervisorDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.OperatorChair, f.P(-0.45f, 0.85f), f.Back);
                        b.Add(PropKind.OperatorChair, f.P(0.45f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.6f, 0.6f), 0.2f, 1.105f));
                    }
                    break;
                case RoomType.Lab when Clinic && !BareIsland && !m_NoLabIsland:
                {
                    // a free-standing row of lab bench modules (hospital_lab.py: open shelves over a double-sided bench), end to
                    // end along u, a stool at each module's knee space on both sides
                    float length = PropFootprints.FootprintOf(PropKind.LabIsland).width, half = (m_IslandModules - 1) / 2f;
                    for (int m = 0; m < m_IslandModules; m++)
                    {
                        float u = (m - half) * length;
                        b.Add(PropKind.LabIsland, f.P(u, 0), f.Face);
                        if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + R(-0.15f, 0.15f), ClinicRooms.LabIslandStool), f.Back);
                        if (Chance(0.8)) b.Add(PropKind.BarStool, f.P(u + R(-0.15f, 0.15f), -ClinicRooms.LabIslandStool), f.Face);
                    }
                    b.Item(f.P((Rng.Next(m_IslandModules) - half) * length + R(-0.3f, 0.3f), Chance(0.5) ? ClinicRooms.LabIslandLoot : -ClinicRooms.LabIslandLoot, ClinicRooms.LabIslandTop)); // (the clear strips beside its duct, between its racks)
                    break;
                }
                case RoomType.Lab when Clinic:
                    if (BareIsland) { b.Add(PropKind.ClinicBench, f.P(0, 0), f.Face); break; }
                    if (roll < 0.65)
                    {   // the lab's island: two benches back to back, a stool at each
                        b.Add(PropKind.ClinicBench, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.ClinicBench, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 1.1f), f.Back);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), -1.1f), f.Face);
                        b.Item(f.P(R(-0.35f, 0.35f), Chance(0.5) ? 0.62f : -0.62f, 0.91f));
                    }
                    else
                    {   // a bench alone, the trolley of samples at its end
                        b.Add(PropKind.ClinicBench, f.P(0, 0), f.Face);
                        b.Add(PropKind.BarStool, f.P(R(-0.3f, 0.3f), 0.75f), f.Back);
                        b.Add(PropKind.MedicationCart, f.P(1.5f, 0), f.Face - 90f);
                        b.Item(f.P(R(-0.35f, 0.35f), 0.2f, 0.91f));
                    }
                    break;
                case RoomType.Lab:
                    if (roll < 0.45)
                    {   // two benches back to back
                        b.Add(PropKind.LabBench, f.P(0, 0.4f), f.Face);
                        b.Add(PropKind.LabBench, f.P(0, -0.4f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), 1.2f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), -1.2f), f.Face);
                        b.Item(f.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.5f : -0.5f, 0.91f));
                    }
                    else if (roll < 0.62) { b.Add(PropKind.RobotArm, f.P(0, 0), f.Face + Rng.Next(4) * 90f); b.Item(f.P(0.7f, 0.4f)); }
                    else
                    {   // the robot on its table, a stool each side and the scope cart
                        b.Add(PropKind.RobotTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(-0.5f, 0.85f), f.Back);
                        b.Add(PropKind.ScopeCart, f.P(1.3f, 0), f.Face - 90f);
                        b.Item(f.P(0.35f, 0.1f, 0.905f));
                    }
                    break;
                case RoomType.NapRoom:
                    if (roll < 0.32) b.Add(PropKind.Hammock, f.P(0, 0), f.Face);
                    else if (roll < 0.6)
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.BeanBag, f.P(-1.0f, 0.2f), f.Face + 60f);
                        b.Add(PropKind.BeanBag, f.P(1.0f, 0.2f), f.Face - 60f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    else if (roll < 0.8)
                    {   // a daybed screened off by its curtain, the night table at its head
                        b.Add(PropKind.Daybed, f.P(0, 0), f.Face);
                        b.Add(PropKind.CurtainDivider, f.P(0, -0.62f), f.Face);
                        b.Add(PropKind.NightTable, f.P(1.3f, -0.1f), f.Face);
                        b.Item(f.P(1.3f, -0.1f, 0.405f));
                    }
                    else { b.Add(PropKind.FloorCushions, f.P(0, 0), f.Face); b.Add(PropKind.FloorLamp, f.P(0.95f, -0.4f), f.Face); }
                    break;
                case RoomType.Studio:
                    if (roll < 0.4) { b.Add(PropKind.DrumKit, f.P(0, 0), f.Face); }
                    else if (roll < 0.7)
                    {   // two voices at their mics, facing each other
                        b.Add(PropKind.MicStand, f.P(0, 0.45f), f.Back);
                        b.Add(PropKind.MicStand, f.P(0, -0.45f), f.Face);
                        b.Add(PropKind.BarStool, f.P(0, 1.0f), f.Back);
                        b.Add(PropKind.BarStool, f.P(0, -1.0f), f.Face);
                    }
                    else
                    {   // the keyboard player: synth, stool, an amp beside
                        b.Add(PropKind.SynthStand, f.P(0, 0), f.Face);
                        b.Add(PropKind.BarStool, f.P(0, 0.75f), f.Back);
                        b.Add(PropKind.AmpCabinet, f.P(1.1f, 0), f.Face);
                    }
                    break;
                case RoomType.LockerRoom:
                    if (roll < 0.5) { b.Add(PropKind.Bench, f.P(0, 0), f.Face); if (Chance(0.5)) b.Item(f.P(R(-0.5f, 0.5f), 0, 0.46f)); }
                    else { b.Add(PropKind.BenchIsland, f.P(0, 0), f.Face); b.Item(f.P(R(-0.6f, 0.6f), Chance(0.5) ? 0.25f : -0.25f, 0.455f)); }
                    break;
                case RoomType.Infirmary:
                    if (roll < 0.5)
                    {
                        b.Add(PropKind.HospitalBed, f.P(0, 0), f.Face);
                        b.Add(PropKind.PrivacyScreen, f.P(1.25f, 0), f.Face + 90f);
                        b.Add(PropKind.IvStand, f.P(-0.8f, -0.6f), f.Face);
                        b.Item(f.P(0, 0.6f, 0.66f));
                    }
                    else
                    {   // the examination couch, the drip by it
                        b.Add(PropKind.ExamTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.IvStand, f.P(0.65f, -0.55f), f.Face);
                        b.Item(f.P(0, 0.3f, 0.725f));
                    }
                    break;
                case RoomType.GameRoom:
                    int game = Rng.Next(5);
                    if (game == 0) { b.Add(PropKind.PoolTable, f.P(0, 0), f.Face); b.Item(f.P(R(-0.15f, 0.15f), -0.25f + R(-0.02f, 0.02f), 0.81f)); } // (clear cloth on the side the cue does not cross — it lies through the middle — and off the balls: game_room.py, 17 cm and more either way the model is mirrored)
                    else if (game == 1) { b.Add(PropKind.Foosball, f.P(0, 0), f.Face); b.Item(f.P(Rng.Next(2) == 0 ? -0.45f : 0.45f, 0, 0.77f)); } // (by a goal: the rods' men stand over the rest of the field)
                    else if (game == 2) { b.Add(PropKind.PingPongTable, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0, 0.78f)); }
                    else if (game == 3) { b.Add(PropKind.AirHockey, f.P(0, 0), f.Face); b.Item(f.P(R(-0.6f, 0.6f), 0, 0.85f)); }
                    else { b.Add(PropKind.PokerTable, f.P(0, 0), f.Face); Chairs(f, b, 4); b.Item(f.P(R(-0.3f, 0.3f), R(-0.3f, 0.3f), 0.785f)); }
                    break;
                case RoomType.Server: // a cold aisle between two rows of racks
                    if (roll < 0.75)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            b.Add(PropKind.ServerRack, f.P(i * 0.72f, 1.25f), f.Back);
                            b.Add(PropKind.ServerRack, f.P(i * 0.72f, -1.25f), f.Face);
                        }
                        b.Item(f.P(R(-0.8f, 0.8f), 0));
                    }
                    else
                    {   // the tape library back to back with the power: a block in the middle of the floor
                        b.Add(PropKind.TapeLibrary, f.P(-0.3f, 0.42f), f.Face);
                        b.Add(PropKind.UpsUnit, f.P(0.6f, -0.42f), f.Back + 90f);
                        b.Add(PropKind.NetworkCabinet, f.P(-0.55f, -0.33f), f.Back);
                    }
                    break;
                case RoomType.Workshop: // loose things on the floor between the bays and the benches
                    if (roll < 0.3) b.Add(PropKind.TireStack, f.P(0, 0), 0);
                    else if (roll < 0.55) { b.Add(PropKind.EngineStand, f.P(0, 0), f.Face); b.Item(f.P(-0.2f, 0, 1.14f)); }
                    else if (roll < 0.75) b.Add(PropKind.OilDrain, f.P(0, 0), 0);
                    else if (roll < 0.9) b.Add(PropKind.FloorJack, f.P(0, 0), f.Face);
                    else { b.Add(PropKind.TireStack, f.P(-0.45f, 0), 0); b.Add(PropKind.TireStack, f.P(0.45f, 0), 0); }
                    break;
                case RoomType.NurseStation: // the counter facing the corridor's way, the nurses' chairs behind, a cart beside
                    b.Add(PropKind.NurseStationDesk, f.P(0, 0), f.Face);
                    b.Add(PropKind.Chair, f.P(-0.7f, -0.95f), f.Face);
                    b.Add(PropKind.Chair, f.P(0.7f, -0.95f), f.Face);
                    b.Item(f.P(R(-1f, 1f), -0.1f, 0.765f)); // (on the work top, 0.76, on the nurses' side of the monitors: hospital_ward.py)
                    break;
                case RoomType.Operating: // the table under its lamps, the anaesthesia machine at the head, the instruments at the side
                    b.Add(PropKind.SurgicalTable, f.P(0, 0), f.AlongU);
                    b.Add(PropKind.AnesthesiaMachine, f.P(-2.0f, 0), f.AlongU); // (its drawers open towards the table: room for them before it)
                    b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.5f), f.Back);
                    b.Add(PropKind.VitalsMonitor, f.P(-1.6f, 1.0f), f.Back);
                    break;
                case RoomType.Morgue:
                    if (BareIsland) { b.Add(PropKind.AutopsyTable, f.P(0, 0), f.AlongU); break; }
                    switch (MorgueKind)
                    {
                        case MorgueLayout.Suite: // the tables side by side, lengthwise, a walk between them; some under a sheet
                        {
                            float half = (MorgueTables - 1) / 2f;
                            for (int i = 0; i < MorgueTables; i++)
                                b.Add(i == 1 || (i == 0 && roll < 0.35) ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, f.P(0, (i - half) * ClinicRooms.MorgueTableStep), f.AlongU);
                            if (MorgueTables == 1) b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.0f), f.Back); // (a row: the tables alone, the walks between them)
                            break;
                        }
                        case MorgueLayout.Cold: // a row of trolleys side by side: bagged, sheeted, empty
                        {
                            PropKind[] kinds = { PropKind.BodyTrolley, PropKind.BodyTrolleySheet, PropKind.BodyTrolleyEmpty };
                            int n = MorgueTables, first = (int)(roll * 3) % 3;
                            for (int i = 0; i < n; i++) b.Add(kinds[(first + i) % 3], f.P(0, (i - (n - 1) / 2f) * 0.95f), f.AlongU);
                            break;
                        }
                        default: // the steel table (bare, or a body under a sheet), the instrument table, a sheeted trolley in a big room
                            b.Add(roll < 0.5 ? PropKind.AutopsyTableCovered : PropKind.AutopsyTable, f.P(0, 0), f.AlongU);
                            b.Add(PropKind.InstrumentTable, f.P(0.3f, 1.0f), f.Back);
                            if (room.Area >= 36f && roll > 0.3) b.Add(PropKind.BodyTrolleySheet, f.P(0, -1.2f), f.AlongU);
                            break;
                    }
                    break;
                case RoomType.Imaging: // a CT scanner where it fits, else the X-ray room's table and tube stand
                    if (room.Area >= 30f && roll < 0.6) b.Add(PropKind.CtScanner, f.P(0, 0), f.AlongU);
                    else b.Add(PropKind.XrayMachine, f.P(0, 0), f.AlongU);
                    break;
                case RoomType.PaintBooth: // the car being painted, lengthwise in the booth
                    b.Add(PropKind.CarParked, f.P(0, 0), f.AlongU);
                    break;
                case RoomType.Storage: // a wrapped pallet and a stack of boxes by the pile
                    b.Add(PropKind.Pallet, f.P(0, 0), Rng.Next(2) * 90f);
                    b.Add(PropKind.Boxes, f.P(0.2f, 1.2f), f.Face);
                    break;
                case RoomType.Lounge:
                    if (roll < 0.22) { b.Add(PropKind.PingPongTable, f.P(0, 0), f.Face); b.Item(f.P(0.6f, 0, 0.78f)); }
                    else if (roll < 0.72)
                    {   // the living corner on a rug: coffee table, sofa, armchairs at its ends
                        b.Add(PropKind.AreaRug, f.P(0, -0.3f), f.Face, solid: false);
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Sofa, f.P(0, -1.15f), f.Face);
                        b.Add(PropKind.Armchair, f.P(-1.35f, 0.2f), f.Face + 90f);
                        if (Chance(0.6)) b.Add(PropKind.Armchair, f.P(1.35f, 0.2f), f.Face - 90f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    else
                    {   // the big sectional round a coffee table
                        b.Add(PropKind.SectionalSofa, f.P(0, -0.55f), f.Face);
                        b.Add(PropKind.AreaRug, f.P(0, 0.6f), f.Face, solid: false);
                        b.Add(PropKind.CoffeeTable, f.P(0, 0.85f), f.Face);
                        b.Item(f.P(0, 0.85f, 0.42f));
                    }
                    break;
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Hospital:
                    // the admissions desk, rows of waiting seats back to back
                    if (roll < 0.45)
                    {
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else
                    {
                        b.Add(PropKind.WaitingSeats, f.P(0, 0.35f), f.Face); // (each looks away from the other: they stood face to face, seat into seat)
                        b.Add(PropKind.WaitingSeats, f.P(0, -0.35f), f.Back);
                    }
                    break;
                case RoomType.Lobby when Layout.PlanKind == HouseKind.Garage:
                    // the shop's front desk: the service counter, a row of waiting chairs facing it, a stack of tyres on show
                    if (roll < 0.45)
                    {
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else if (roll < 0.8)
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.GuestChair, f.P(i * 0.65f, 0), f.Face);
                    else { b.Add(PropKind.TireStack, f.P(-0.45f, 0), 0f); b.Add(PropKind.TireStack, f.P(0.45f, 0), 0f); }
                    break;
                case RoomType.Lobby:
                    if (roll < 0.32)
                    {   // the reception, the queue lines in front of it
                        b.Add(PropKind.ReceptionDesk, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(0, -0.85f), f.Face);
                        b.Add(PropKind.QueueBarrier, f.P(-0.85f, 1.55f), f.Face);
                        b.Add(PropKind.QueueBarrier, f.P(0.85f, 1.55f), f.Face);
                        b.Item(f.P(-0.4f, 0.33f, 1.31f)); // (on the transaction ledge, 1.258–1.299: office_tables.py)
                    }
                    else if (roll < 0.55) b.Add(PropKind.RoundBenchPlanter, f.P(0, 0), 0f);
                    else if (roll < 0.7)
                    {   // the security line: turnstiles side by side, a kiosk at the end
                        for (int i = -1; i <= 1; i++) b.Add(PropKind.SecurityTurnstile, f.P(i * 1.22f, 0), f.Face);
                        b.Add(PropKind.InfoKiosk, f.P(2.2f, 0), f.Face);
                    }
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(-1.1f, 0), f.Face + 90f);
                        b.Add(PropKind.Armchair, f.P(1.1f, 0), f.Face - 90f);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Office when Clinic:
                    if (CurrentPractice == Practice.Consulting)
                    {   // the examination couch behind its screen
                        b.Add(PropKind.ExamTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.PrivacyScreen, f.P(0.75f, 0), f.Face + 90f);
                        b.Item(f.P(0, 0.3f, 0.725f));
                    }
                    else if (CurrentPractice == Practice.Records)
                    {   // the sorting table in the middle: files are laid out on it, a chair at either side
                        b.Add(PropKind.ReadingTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), 0.75f), f.Back);
                        b.Add(PropKind.Chair, f.P(R(-0.4f, 0.4f), -0.75f), f.Face);
                        b.Item(f.P(R(-0.6f, 0.6f), R(-0.15f, 0.15f), 0.765f));
                    }
                    else
                    {   // the on-call room: two armchairs at a low table
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Office:
                    if (roll < 0.5)
                    {   // the boss's desk in the middle: the chair behind it (at its drawers: the model's front), two guests in front
                        b.Add(PropKind.ExecutiveDesk, f.P(0, 0), f.Back);
                        b.Add(PropKind.Chair, f.P(0, -0.8f), f.Face);
                        b.Add(PropKind.GuestChair, f.P(-0.45f, 0.85f), f.Back);
                        b.Add(PropKind.GuestChair, f.P(0.45f, 0.85f), f.Back);
                        b.Item(f.P(R(-0.5f, 0.5f), 0.1f, 0.765f));
                    }
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
                case RoomType.Hall:
                    if (roll < 0.4) b.Add(PropKind.Sculpture, f.P(0, 0), f.Face);
                    else if (roll < 0.7) b.Add(PropKind.RoundBenchPlanter, f.P(0, 0), 0f);
                    else
                    {
                        b.Add(PropKind.CoffeeTable, f.P(0, 0), f.Face);
                        b.Add(PropKind.Armchair, f.P(0, 0.85f), f.Back);
                        b.Add(PropKind.Armchair, f.P(0, -0.85f), f.Face);
                        b.Item(f.P(0, 0, 0.42f));
                    }
                    break;
            }
        }

        /// <summary>The metal shelving's decks within reach (Tools/Blender/rooms2_tech.py).</summary>
        internal static readonly float[] StorageDecks = { 0.61f, 1.09f, 1.57f };

        /// <summary>Back-to-back cluster of four desks with privacy screens, a planter closing one end sometimes; loot on some of them.</summary>
        void DeskCluster(WallFrame f, PieceBatch b)
        {
            foreach (float u in new[] { -0.8f, 0.8f })
            {
                b.Add(PropKind.Desk, f.P(u, 0.4f), f.Face);
                b.Add(PropKind.Chair, f.P(u + R(-0.1f, 0.1f), 1.15f), f.Back + R(-12f, 12f));
                b.Add(PropKind.Desk, f.P(u, -0.4f), f.Back);
                b.Add(PropKind.Chair, f.P(u + R(-0.1f, 0.1f), -1.15f), f.Face + R(-12f, 12f));
                b.Add(PropKind.Partition, f.P(u, 0f), f.Face, solid: false);
                if (Chance(0.6)) b.Item(f.P(u + (Chance(0.5) ? -0.5f : 0.5f), Chance(0.5) ? 0.2f : -0.2f, DeskTop + 0.005f));
                if (Chance(0.35)) b.Add(PropKind.DeskLamp, f.P(u + 0.55f, 0.55f, DeskTop), f.Back, solid: false);
            }
            if (Chance(0.5)) b.Add(PropKind.PlanterDivider, f.P(Chance(0.5) ? 1.82f : -1.82f, 0), f.Face + 90f);
        }

        /// <summary>
        /// A kitchen whose middle had no room for the table with chairs all round (its middle stays free for the robots'
        /// patrol stop): a round table with a chair on each of two sides and a narrower walkway, or else the table against a
        /// wall with chairs on its three open sides.
        /// </summary>
        internal void SmallTable(PlanRoom room)
        {
            if (FreeTable(room)) return;
            float y = LevelLayout.FloorY(room.Floor);
            foreach (var (w, n) in Inside.FacesOf(room))
            {
                var u = new Vector3(w.Dir.x, 0, w.Dir.y);
                for (float t = 1.4f; t < w.Length - 1.4f; t += 0.25f)
                {
                    var face = new Vector3(w.A.x, y, w.A.y) + u * t + n * (LevelMetrics.WallThickness / 2f);
                    var f = new WallFrame(face, u, n);
                    var batch = new PieceBatch();
                    var table = f.P(0, 0.5f + WallGap);
                    batch.Add(PropKind.RoundTable, table, 0);
                    foreach (var d in new[] { f.U, -f.U, f.N }) batch.Add(PropKind.Chair, table + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                    batch.Item(table + Vector3.up * 0.76f);
                    if (Placer.TryCommit(room, batch, 0.05f, front: n)) return;
                }
            }
        }

        bool FreeTable(PlanRoom room)
        {
            var b = room.Bounds;
            float y = LevelLayout.FloorY(room.Floor);
            var spots = new List<Vector3>();
            for (float x = b.xMin + 1.1f; x < b.xMax - 1.0f; x += 0.25f)
                for (float z = b.yMin + 1.1f; z < b.yMax - 1.0f; z += 0.25f)
                    if (Inside.InRoom(room.Floor, room.Id, x, z)) spots.Add(new Vector3(x, y, z));
            var c = room.Center;
            spots.Sort((p, q) => (p - c).sqrMagnitude.CompareTo((q - c).sqrMagnitude));
            // the chairs across the room: the robots' stop is along its long side (LevelGenerator.PatrolCentre)
            bool wide = b.width >= b.height;
            // two chairs, else one (a doorway's free floor on one side)
            foreach (int chairs in new[] { 2, 1 })
                foreach (var s in spots)
                    foreach (float side in chairs == 2 ? new[] { 1f } : new[] { 1f, -1f })
                    {
                        var f = new WallFrame(s, wide ? Vector3.forward : Vector3.right, wide ? Vector3.right : Vector3.forward);
                        var batch = new PieceBatch();
                        batch.Add(PropKind.RoundTable, f.P(0, 0), 0);
                        foreach (var d in chairs == 2 ? new[] { f.U, -f.U } : new[] { f.U * side })
                            batch.Add(PropKind.Chair, f.O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                        batch.Item(f.P(0, 0, 0.76f));
                        // a walkway round it, clear of other furniture (it may cross a doorway's or the patrol stop's free
                        // floor: those are walkways too)
                        var all = PropFootprints.FootAt(PropKind.RoundTable, f.O, 0);
                        foreach (var p in batch.Pieces) all = Union(all, PropFootprints.FootAt(p.Kind, p.Pos, p.Yaw));
                        if (Taken[room.Floor].Overlaps(Grow(all, 0.7f)) || !Inside.OnFloor(room.Floor, room.Id, all, 0.5f)) continue;
                        if (Placer.TryCommit(room, batch, 0.05f)) return true;
                    }
            return false;
        }

        internal void Chairs(WallFrame f, PieceBatch b, int n)
        {
            // around a round table: on its four sides, facing it
            var sides = new[] { -f.N, f.U, f.N, -f.U };
            for (int i = 0; i < Mathf.Min(n, 4); i++)
            {
                var d = sides[i];
                b.Add(PropKind.Chair, f.O + d * 1.0f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
            }
        }
    }
}
