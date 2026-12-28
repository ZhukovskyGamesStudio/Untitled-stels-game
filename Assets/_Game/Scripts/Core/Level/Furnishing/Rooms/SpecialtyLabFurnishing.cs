using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A dental or eye clinic's lab (<see cref="HospitalSpecialty"/>): not the hospital's clinical lab but the clinic's own
    /// workshop — the dental laboratory (the technicians' double benches under their dust hoods, the plaster corner with its
    /// trimmer and sink, the milling machine) or the optician's glazing lab (the glazing bench with its tracer, blocker and
    /// lensmeter, the lens edgers, the racks of job trays).
    /// </summary>
    internal sealed class SpecialtyLabFurnishing : RoomFurnishing
    {
        public SpecialtyLabFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll) => Dental ? DentalWall(room, s, roll) : OpticalWall(room, s, roll);

        float DentalWall(PlanRoom room, GroupSpot s, int roll)
        {
            // benches most of all (a lab is rows of technicians' places), the plaster corner and the mill once, the clean corner
            // (sink, steriliser, glazed wall cupboards) once, tall cupboards and stock shelving — nothing of an office's
            // (2026-12-22: its filing cabinets and shelf of copy paper read as an office's back room)
            if (roll < 40) return Bench(s, PropKind.DentalLabBench, ClinicRooms.DentalLabBenchTop, ClinicRooms.DentalLabBenchLoot);
            if (roll < 50 && !Inside.Has(room, PropKind.PlasterUnit)) return Plaster(s);
            if (roll < 58 && !Inside.Has(room, PropKind.MillingUnit)) return s.Single(PropKind.MillingUnit, PropFootprints.FootprintOf(PropKind.MillingUnit).width + 0.1f);
            if (roll < 66 && !Inside.Has(room, PropKind.DentalCounter)) return Counter(s);
            if (roll < 74 && CupboardFits(room)) return Cupboard(s);
            if (roll < 84) return Stock(s);
            if (roll < 90) return s.Single(PropKind.MedWorkstation, 0.85f);
            if (roll < 96) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        float OpticalWall(PlanRoom room, GroupSpot s, int roll)
        {
            // glazing benches, the edgers, the racks of job trays, tall cupboards, stock shelving, the frame stock
            if (roll < 34) return Bench(s, PropKind.GlazingBench, ClinicRooms.GlazingBenchTop, ClinicRooms.GlazingBenchLoot);
            if (roll < 50) return s.Single(PropKind.LensEdger, PropFootprints.FootprintOf(PropKind.LensEdger).width + 0.1f);
            if (roll < 64) return s.Single(PropKind.LensTrayRack, PropFootprints.FootprintOf(PropKind.LensTrayRack).width + 0.05f);
            if (roll < 70 && CupboardFits(room)) return Cupboard(s);
            if (roll < 76) return Stock(s);
            if (roll < 84) return s.Single(PropKind.FrameDisplayWall, PropFootprints.FootprintOf(PropKind.FrameDisplayWall).width + 0.05f); // (the frame stock)
            if (roll < 92) return s.Single(PropKind.MedWorkstation, 0.85f);
            if (roll < 97) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Single(PropKind.TrashBin, 0.45f);
        }

        /// <summary>
        /// A bench of <paramref name="kind"/> against the wall, a lab stool before each of its two places, something on its
        /// top (<paramref name="top"/> high, at <paramref name="loot"/> from its middle: x along it, y toward its front) half the time.
        /// </summary>
        float Bench(GroupSpot s, PropKind kind, float top, Vector2 loot)
        {
            var f = PropFootprints.FootprintOf(kind);
            float back = PropFootprints.BackOf(kind);
            s.Add(kind, s.P(0, back), s.Face);
            for (int i = -1; i <= 1; i += 2)
                if (Chance(0.8)) s.Add(PropKind.OperatorStool, s.P(i * f.width / 4f + R(-0.1f, 0.1f), back + f.yMax + 0.35f), s.Back + R(-40f, 40f));
            if (Chance(0.5)) s.Item(s.P(loot.x, back + loot.y, top));
            Cupboards(s, 0f);
            return f.width + 0.05f;
        }

        /// <summary>
        /// A wall cupboard over a bench at <paramref name="u"/> along the wall, most times (a lab's wall is fitted: benches
        /// under cupboards; the bench's back panel ends 1.35 m up, the cupboard hangs from 1.43). Over a window it is left
        /// out of the group (PiecePlacer).
        /// </summary>
        void Cupboards(GroupSpot s, float u)
        {
            if (Chance(ClinicRooms.BenchCupboardChance)) s.Add(PropKind.WallCabinet, s.P(u, PropFootprints.BackOf(PropKind.WallCabinet)), s.Face, solid: false);
        }

        /// <summary>
        /// The lab has room for one more tall cupboard: two a room, as the filing cabinets before them (PropBelonging.CapOf) —
        /// once the plaster corner, the mill and the counter stand, a third of a dental lab's wall rolls come here, and a wall
        /// of doors to open is a chore. Not a cap of the kind: a dirty utility is lined with them.
        /// </summary>
        bool CupboardFits(PlanRoom room) => Inside.Count(room, PropKind.LouvredCupboard) < ClinicRooms.LabCupboards;

        /// <summary>A tall two-door cupboard: the lab's materials.</summary>
        float Cupboard(GroupSpot s) => s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);

        /// <summary>Open steel shelving with boxed stock.</summary>
        float Stock(GroupSpot s)
        {
            float w = s.Single(PropKind.PharmacySteelShelf, PropFootprints.FootprintOf(PropKind.PharmacySteelShelf).width + 0.05f);
            s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.PharmacySteelShelf), 1.1f));
            return w;
        }

        /// <summary>The clean corner: the surgery's cabinet run with its sink, steriliser and glazed wall cupboards.</summary>
        float Counter(GroupSpot s)
        {
            float w = s.Single(PropKind.DentalCounter, PropFootprints.FootprintOf(PropKind.DentalCounter).width + 0.05f);
            s.Item(s.P(R(-0.07f, 0.07f), PropFootprints.BackOf(PropKind.DentalCounter), ClinicRooms.DentalCounterTop));
            return w;
        }

        float Plaster(GroupSpot s)
        {
            float w = s.Single(PropKind.PlasterUnit, PropFootprints.FootprintOf(PropKind.PlasterUnit).width + 0.05f);
            if (Chance(0.5)) s.Item(s.P(ClinicRooms.PlasterUnitLoot.x, PropFootprints.BackOf(PropKind.PlasterUnit) + ClinicRooms.PlasterUnitLoot.y, ClinicRooms.PlasterUnitTop));
            return w;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            var bench = Dental ? PropKind.DentalLabBench : PropKind.GlazingBench;
            float top = Dental ? ClinicRooms.DentalLabBenchTop : ClinicRooms.GlazingBenchTop;
            var loot = Dental ? ClinicRooms.DentalLabBenchLoot : ClinicRooms.GlazingBenchLoot;
            switch (option)
            {
                // two benches side by side along a wall (a lab's run of places), then one
                case AnchorOption.SpecialtyBenches:
                {
                    var f = PropFootprints.FootprintOf(bench);
                    for (int i = 0; i < 2; i++)
                    {
                        var at = s.P((i - 0.5f) * f.width, PropFootprints.BackOf(bench));
                        s.Add(bench, at, s.Face);
                        for (int j = -1; j <= 1; j += 2)
                            if (Chance(0.8)) s.Add(PropKind.OperatorStool, s.P((i - 0.5f) * f.width + j * f.width / 4f + R(-0.1f, 0.1f), PropFootprints.BackOf(bench) + f.yMax + 0.35f), s.Back + R(-40f, 40f));
                    }
                    if (Chance(0.6)) s.Item(s.P(-f.width / 2f + loot.x, PropFootprints.BackOf(bench) + loot.y, top));
                    for (int i = 0; i < 2; i++) Cupboards(s, (i - 0.5f) * f.width);
                    return 2f * f.width + 0.05f;
                }
                case AnchorOption.SpecialtyBench: return Bench(s, bench, top, loot);
                // the dental lab's plaster corner, the optician's edger (two side by side: a lab grinds lenses all day, one)
                case AnchorOption.SpecialtyMachine:
                    if (Dental) return Plaster(s);
                    {
                        var e = PropFootprints.FootprintOf(PropKind.LensEdger);
                        int n = Chance(0.5) ? 2 : 1;
                        for (int i = 0; i < n; i++) s.Add(PropKind.LensEdger, s.P((i - (n - 1) / 2f) * (e.width + 0.1f), PropFootprints.BackOf(PropKind.LensEdger)), s.Face);
                        return n * (e.width + 0.1f);
                    }
                // the dental lab's milling machine, the glazing lab's rack of job trays
                case AnchorOption.SpecialtyStore:
                    return Dental
                        ? s.Single(PropKind.MillingUnit, PropFootprints.FootprintOf(PropKind.MillingUnit).width + 0.1f)
                        : s.Single(PropKind.LensTrayRack, PropFootprints.FootprintOf(PropKind.LensTrayRack).width + 0.05f);
                case AnchorOption.Signature: return Bench(s, bench, top, loot);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            var bench = Dental ? PropKind.DentalLabBench : PropKind.GlazingBench;
            var f = PropFootprints.FootprintOf(bench);
            if (room.Area < ClinicRooms.BenchIslandSnug)
            {
                // a small lab's middle: one bench standing free with its stool — two back to back with a stool on each side
                // are 2.6 m across and left a robot no way round them in a 6.5 m room with benches at its walls
                s.Add(bench, s.P(0, -(f.yMin + f.yMax) / 2f), s.Face);
                // (at one of the bench's two places, as at a wall: between them is its drawer pedestal)
                if (Chance(0.8)) s.Add(PropKind.OperatorStool, s.P((Chance(0.5) ? 1f : -1f) * f.width / 4f + R(-0.1f, 0.1f), (f.yMax - f.yMin) / 2f + 0.35f), s.Back);
                return;
            }
            // a big lab's middle: two benches back to back (their back panels between them), a stool at each place
            float half = -f.yMin;
            s.Add(bench, s.P(0, half), s.Face);
            s.Add(bench, s.P(0, -half), s.Back);
            for (int side = -1; side <= 1; side += 2)
                if (Chance(0.7)) s.Add(PropKind.OperatorStool, s.P(R(-0.5f, 0.5f), side * (half + f.yMax + 0.35f)), side > 0 ? s.Back : s.Face);
        }
    }
}
