using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital floor's landmark (<see cref="Landmark"/>, Docs/HospitalWayfinding.md, D), open to its main corridor: the
    /// café — its counter with the coffee machine and the fridge, round tables with chairs, plants; the waiting hall — rows
    /// of seats back to back round planters, a television on a wall, big plants, a water cooler; the light court's garden —
    /// planters and benches.
    /// </summary>
    internal sealed class LandmarkFurnishing : RoomFurnishing
    {
        public LandmarkFurnishing(FurnishSite site) : base(site) { }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            if (room.Landmark == Landmark.Court) return 0f; // (a garden: no piece of its own against a wall)
            if (room.Landmark == Landmark.Cafe && option == AnchorOption.LandmarkMain + 1)
            {   // a shorter wall (or none: standing free): the counter and its coffee machine alone
                s.Add(PropKind.KitchenCounter, s.P(0, PropFootprints.BackOf(PropKind.KitchenCounter)), s.Face);
                var mx = Quaternion.Euler(0, s.Face, 0) * Vector3.right;
                s.Add(PropKind.CoffeeMachine, s.P(0, PropFootprints.BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + mx * 0.75f, s.Face, solid: false);
                s.Item(s.P(-0.45f, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                return 2.5f;
            }
            if (option == AnchorOption.LandmarkMain + 1)
            {   // a shorter wall: a row of seats alone
                s.Add(PropKind.WaitingSeats, s.P(0, PropFootprints.BackOf(PropKind.WaitingSeats)), s.Face);
                return 2.5f;
            }
            if (option != AnchorOption.LandmarkMain) return 0f;
            if (room.Landmark == Landmark.Cafe)
            {   // the counter along a wall, the coffee machine on it, the fridge at its end, two stools before it
                s.Add(PropKind.KitchenCounter, s.P(-0.45f, PropFootprints.BackOf(PropKind.KitchenCounter)), s.Face);
                var cx = Quaternion.Euler(0, s.Face, 0) * Vector3.right;
                s.Add(PropKind.CoffeeMachine, s.P(-0.45f, PropFootprints.BackOf(PropKind.KitchenCounter) + 0.05f, 0.93f) + cx * 0.75f, s.Face, solid: false);
                s.Add(PropKind.Fridge, s.P(1.25f, PropFootprints.BackOf(PropKind.Fridge)), s.Face);
                s.Item(s.P(-0.9f, PropFootprints.BackOf(PropKind.KitchenCounter), 0.93f));
                return 3.3f;
            }
            // the television on a wall, a row of seats facing it
            s.Add(PropKind.TvStand, s.P(0, PropFootprints.BackOf(PropKind.TvStand)), s.Face);
            s.Add(PropKind.WaitingSeats, s.P(0, 2.4f), s.Back);
            return 2.5f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (room.Landmark == Landmark.Court)
            {   // the garden's beds: a round bench round a planter, or a big planter between two benches
                if (roll < 0.5) { s.Add(PropKind.RoundBenchPlanter, s.P(0, 0), s.Face); return; }
                s.Add(PropKind.PlanterLarge, s.P(0, 0), s.Face);
                s.Add(PropKind.HallBench, s.P(0, 0.95f), s.Face);
                s.Add(PropKind.HallBench, s.P(0, -0.95f), s.Back);
                return;
            }
            if (room.Landmark == Landmark.Cafe)
            {   // a round table and its chairs
                s.Add(PropKind.RoundTable, s.P(0, 0), 0);
                s.Chairs(roll < 0.5 ? 3 : 4);
                s.Item(s.P(0, 0, 0.76f));
                return;
            }
            if (roll < 0.35) { s.Add(PropKind.RoundBenchPlanter, s.P(0, 0), s.Face); return; }
            // two rows of seats back to back
            s.Add(PropKind.WaitingSeats, s.P(0, 0.35f), s.Face);
            s.Add(PropKind.WaitingSeats, s.P(0, -0.35f), s.Back);
        }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            if (room.Landmark == Landmark.Court)
            {   // planters along its walls, benches between them, a sculpture now and then
                if (roll < 35) return s.Single(PropKind.PlanterDivider, 1.8f);
                if (roll < 60) return s.Single(PropKind.HallBench, 1.9f);
                if (roll < 85) return s.Single(PropKind.PlanterLarge, 1.05f);
                return s.Single(PropKind.Sculpture, 0.7f);
            }
            if (room.Landmark == Landmark.Cafe)
            {
                // a café has its tables: by the wall where none stood free in the middle (a narrow room)
                if (roll >= 30 && roll < 55 || !HasTable)
                {   // a table by the wall, a chair either side
                    var table = s.P(0, 0.5f + WallGap);
                    s.Add(PropKind.RoundTable, table, 0);
                    foreach (var d in new[] { s.U, -s.U }) s.Add(PropKind.Chair, table + d * 0.95f, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
                    s.Item(table + Vector3.up * 0.76f);
                    return 2.6f;
                }
                if (roll < 30) return s.Single(PropKind.PlanterLarge, 1.05f);
                if (roll < 70) return s.Single(PropKind.Plant, 0.75f);
                if (roll < 85) return s.Single(PropKind.WaterCooler, 0.4f);
                return s.Single(PropKind.MagazineRack, 0.65f);
            }
            if (roll < 40) return s.Single(PropKind.WaitingSeats, 2.5f);
            if (roll < 60) return s.Single(PropKind.PlanterLarge, 1.05f);
            if (roll < 75) return s.Single(PropKind.Plant, 0.75f);
            if (roll < 87) return s.Single(PropKind.WaterCooler, 0.4f);
            return s.Single(PropKind.MagazineRack, 0.65f);
        }
    }
}
