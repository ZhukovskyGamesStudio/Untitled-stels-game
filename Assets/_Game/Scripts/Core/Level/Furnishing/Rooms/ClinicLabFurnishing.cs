using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's lab by its layout (analysis, chemistry, culture): bench runs under their shelves, analysers, fume hoods,
    /// sample freezers, the free-standing rows of bench modules.
    /// </summary>
    internal sealed class ClinicLabFurnishing : RoomFurnishing
    {
        public ClinicLabFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Lab when Clinic: return LabWall(room, s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Lab: return LabAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.Lab when Clinic && !BareIsland && !IslandFill.NoLabIsland: LabRowIsland(s); return;
                case RoomType.Lab when Clinic: LabIsland(s, roll); return;
            }
        }

        float LabWall(PlanRoom room, GroupSpot s, int roll)
        {
            // a hospital's lab by what it is (LabLayoutOf); every one has its microscope bench, a sink and supplies:
            // the analysis lab more analysers and freezers, the chemistry lab walls of reagent bottles and vials, the
            // culture lab sample freezers and fridges (the research lab's electronics and the kitchen's fridge read wrong here);
            // benches most of all, so a wall reads as one long run of them under their shelves (2026-12-08 references)
            float Bench()
            {
                s.Add(PropKind.ClinicBench, s.P(0, PropFootprints.BackOf(PropKind.ClinicBench)), s.Face);
                s.Add(PropKind.BarStool, s.P(R(-0.3f, 0.3f), 1.05f), s.Back);
                s.Item(s.P(R(-0.35f, 0.35f), PropFootprints.BackOf(PropKind.ClinicBench) + 0.2f, 0.91f));
                return 1.85f;
            }
            float Hood() { s.Single(PropKind.FumeHood, 1.55f); s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FumeHood) + 0.05f, 0.935f)); return 1.55f; }
            float Reagents() => s.Single(PropKind.ReagentShelf, PropFootprints.FootprintOf(PropKind.ReagentShelf).width + 0.05f);
            float Freezer() => s.Single(PropKind.LabFreezer, PropFootprints.FootprintOf(PropKind.LabFreezer).width + 0.05f);
            float Analyser() => s.Single(PropKind.BloodAnalyser, PropFootprints.FootprintOf(PropKind.BloodAnalyser).width + 0.05f);
            // (steel shelving with boxed stock, not the office's shelf of copy paper and toner: 2026-12-22)
            float Supplies() { s.Single(PropKind.PharmacySteelShelf, 1.05f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.PharmacySteelShelf), 1.1f)); return 1.05f; }
            if (roll >= 92 && roll < 97) return ClinicRooms.AdvancedDesk(s, Rng); // (the results read at the workstation)
            switch (ClinicRooms.LabLayoutOf(Layout.Seed, room.Id))
            {
                case LabLayout.Analysis:
                    if (roll < 40) return Bench();
                    if (roll < 50) return Analyser();
                    if (roll < 60) return Reagents();
                    if (roll < 66) return s.Single(PropKind.MedFridge, 0.75f);
                    if (roll < 74) return Freezer();
                    if (roll < 80) return Supplies();
                    if (roll < 87) return s.Single(PropKind.ScrubSink, 1.6f);
                    if (roll < 92) return s.Single(PropKind.MedicationCart, 1.05f);
                    break;
                case LabLayout.Chemistry:
                    if (roll < 28) return Reagents();
                    if (roll < 52) return Bench();
                    if (roll < 62) return Hood();
                    if (roll < 70) return s.Single(PropKind.ScrubSink, 1.6f);
                    if (roll < 78) { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                    if (roll < 86) return Supplies();
                    if (roll < 92) return s.Single(PropKind.MedFridge, 0.75f);
                    break;
                default:
                    if (roll < 40) return Bench();
                    if (roll < 54) return Freezer();
                    if (roll < 62) return s.Single(PropKind.MedFridge, 0.75f);
                    if (roll < 70) return Reagents();
                    if (roll < 77) return s.Single(PropKind.ScrubSink, 1.6f);
                    if (roll < 85) return Supplies();
                    if (roll < 92) return s.Single(PropKind.MedicationCart, 1.05f);
                    break;
            }
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        float LabAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                // a hospital's lab (Clinic): the bench with its microscope and centrifuge, the sample fridge, the reagents
                case AnchorOption.Biggest:
                case AnchorOption.Signature:
                    s.Add(PropKind.ClinicBench, s.P(0, PropFootprints.BackOf(PropKind.ClinicBench)), s.Face);
                    s.Add(PropKind.BarStool, s.P(R(-0.3f, 0.3f), 1.05f), s.Back);
                    s.Item(s.P(R(-0.35f, 0.35f), PropFootprints.BackOf(PropKind.ClinicBench) + 0.2f, 0.91f));
                    return 1.85f;
                case AnchorOption.Smaller:
                    return s.Single(PropKind.MedFridge, 0.75f);
                case AnchorOption.Smallest:
                    { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
                case AnchorOption.Signature + 1:
                    return s.Single(PropKind.ClinicBench, 1.85f);
                // a hospital's lab by what it is (LabLayoutOf): two analysers side by side, the fume hood with the reagent shelf beside
                // it, the biosafety cabinet with a sample freezer beside it — then the first of them alone
                case AnchorOption.LabPair:
                case AnchorOption.LabOne:
                {
                    var (a, c) = LabKind switch
                    {
                        LabLayout.Analysis => (PropKind.BloodAnalyser, PropKind.BloodAnalyser),
                        LabLayout.Chemistry => (PropKind.FumeHood, PropKind.ReagentShelf),
                        _ => (PropKind.BiosafetyCabinet, PropKind.LabFreezer),
                    };
                    if (option == AnchorOption.LabOne) return s.Single(a, PropFootprints.FootprintOf(a).width + 0.05f);
                    float wa = PropFootprints.FootprintOf(a).width, wc = PropFootprints.FootprintOf(c).width, gap = 0.08f, half = (wa + gap + wc) / 2f;
                    s.Add(a, s.P(-half + wa / 2f, PropFootprints.BackOf(a)), s.Face);
                    s.Add(c, s.P(half - wc / 2f, PropFootprints.BackOf(c)), s.Face);
                    return wa + gap + wc + 0.05f;
                }
                // a hospital's lab's rows: bench modules end to end out from the wall (the first one's end at it), a stool at
                // each module's knee space on both sides, loot on a work strip beside the shelves; the rows side by side along the wall
                case >= AnchorOption.LabRows when option < AnchorOption.LabRows + ClinicRooms.LabRowShapes.Length:
                {
                    var (rows, modules) = ClinicRooms.LabRowShapes[option - AnchorOption.LabRows];
                    float length = PropFootprints.FootprintOf(PropKind.LabIsland).width, half = (rows - 1) / 2f;
                    for (int r = 0; r < rows; r++)
                    {
                        float u = (r - half) * ClinicRooms.LabRowStep;
                        for (int m = 0; m < modules; m++)
                        {
                            float v = WallGap + length * (m + 0.5f);
                            s.Add(PropKind.LabIsland, s.P(u, v), s.Face + 90f);
                            if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(u - ClinicRooms.LabIslandStool, v + R(-0.15f, 0.15f)), s.Face);
                            if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(u + ClinicRooms.LabIslandStool, v + R(-0.15f, 0.15f)), s.Face);
                        }
                        if (Chance(0.7)) s.Item(s.P(u + (Chance(0.5) ? ClinicRooms.LabIslandLoot : -ClinicRooms.LabIslandLoot), WallGap + length * (Rng.Next(modules) + 0.5f) + R(-0.3f, 0.3f), ClinicRooms.LabIslandTop));
                    }
                    return (rows - 1) * ClinicRooms.LabRowStep + PropFootprints.FootprintOf(PropKind.LabIsland).height + 2f * (ClinicRooms.LabIslandStool + 0.2f - PropFootprints.FootprintOf(PropKind.LabIsland).height / 2f) + 0.05f;
                }
            }
            return 0f;
        }

        void LabRowIsland(GroupSpot s)
        {
            // a free-standing row of lab bench modules (hospital_lab.py: open shelves over a double-sided bench), end to
            // end along u, a stool at each module's knee space on both sides
            float length = PropFootprints.FootprintOf(PropKind.LabIsland).width, half = (IslandFill.IslandModules - 1) / 2f;
            for (int m = 0; m < IslandFill.IslandModules; m++)
            {
                float u = (m - half) * length;
                s.Add(PropKind.LabIsland, s.P(u, 0), s.Face);
                if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(u + R(-0.15f, 0.15f), ClinicRooms.LabIslandStool), s.Back);
                if (Chance(0.8)) s.Add(PropKind.BarStool, s.P(u + R(-0.15f, 0.15f), -ClinicRooms.LabIslandStool), s.Face);
            }
            s.Item(s.P((Rng.Next(IslandFill.IslandModules) - half) * length + R(-0.3f, 0.3f), Chance(0.5) ? ClinicRooms.LabIslandLoot : -ClinicRooms.LabIslandLoot, ClinicRooms.LabIslandTop)); // (the clear strips beside its duct, between its racks)
        }

        void LabIsland(GroupSpot s, double roll)
        {
            if (BareIsland) { s.Add(PropKind.ClinicBench, s.P(0, 0), s.Face); return; }
            if (roll < 0.65)
            {   // the lab's island: two benches back to back, a stool at each
                s.Add(PropKind.ClinicBench, s.P(0, 0.4f), s.Face);
                s.Add(PropKind.ClinicBench, s.P(0, -0.4f), s.Back);
                s.Add(PropKind.BarStool, s.P(R(-0.3f, 0.3f), 1.1f), s.Back);
                s.Add(PropKind.BarStool, s.P(R(-0.3f, 0.3f), -1.1f), s.Face);
                s.Item(s.P(R(-0.35f, 0.35f), Chance(0.5) ? 0.62f : -0.62f, 0.91f));
            }
            else
            {   // a bench alone, the trolley of samples at its end
                s.Add(PropKind.ClinicBench, s.P(0, 0), s.Face);
                s.Add(PropKind.BarStool, s.P(R(-0.3f, 0.3f), 0.75f), s.Back);
                s.Add(PropKind.MedicationCart, s.P(1.5f, 0), s.Face - 90f);
                s.Item(s.P(R(-0.35f, 0.35f), 0.2f, 0.91f));
            }
        }
    }
}
