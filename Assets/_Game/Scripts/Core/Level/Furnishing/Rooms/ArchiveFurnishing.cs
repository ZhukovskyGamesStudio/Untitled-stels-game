using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's records archive by its layout (<see cref="ArchiveLayout"/>): ranges of chart shelving or of box shelving
    /// out from a wall, the compact store's bank of carriages, the sorting table in the middle; its walls lined with its own
    /// shelving (<see cref="WallFurnisher.LineArchive"/>), the chart trolley, film racks, the microfiche reader, kick stools.
    /// </summary>
    internal sealed class ArchiveFurnishing : RoomFurnishing
    {
        public ArchiveFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            // by what the archive is (ArchiveLayoutOf), only its own: the walls lined with its shelving (charts, or
            // steel shelving of boxes), the chart trolley, the film racks, the microfiche reader's desk, kick stools
            // (the sorting table against a wall where the ranges took the middle: one a room, early in the pass — at one
            // group in eight the walls were lined before it came up, and half the small archives had none; on a roll of 40 in
            // a hundred a tight archive's spots went to the shelving and every second one had none: it is tried at every spot)
            if (!RoomCounts.ContainsKey(PropKind.SortingTable))
            {
                s.Item(s.P(R(ClinicRooms.SortingLoot.x, ClinicRooms.SortingLoot.y), PropFootprints.BackOf(PropKind.SortingTable), ClinicRooms.SortingTableTop));
                return s.Single(PropKind.SortingTable, PropFootprints.FootprintOf(PropKind.SortingTable).width + 0.1f);
            }
            switch (ClinicRooms.ArchiveLayoutOf(Layout.Seed, room.Id))
            {
                case ArchiveLayout.Charts:
                    if (roll < 62) { if (Chance(0.3)) s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.ChartShelf), ClinicRooms.ChartShelfTop)); return s.Single(PropKind.ChartShelf, PropFootprints.FootprintOf(PropKind.ChartShelf).width + 0.02f); }
                    if (roll < 78) return FileTrolley(s);
                    if (roll < 88) return s.Single(PropKind.FilmRack, PropFootprints.FootprintOf(PropKind.FilmRack).width + 0.05f);
                    return s.Single(PropKind.KickStool, 0.5f);
                case ArchiveLayout.Compact:
                    if (roll < 60) return BoxShelf(s);
                    if (roll < 76) return Microfiche(s);
                    if (roll < 88) return FileTrolley(s);
                    return s.Single(PropKind.KickStool, 0.5f);
                default:
                    if (roll < 55) return BoxShelf(s);
                    if (roll < 78) { if (Chance(0.4)) s.Item(s.P(R(-0.4f, 0.4f), PropFootprints.BackOf(PropKind.FilmRack), ClinicRooms.FilmRackTop)); return s.Single(PropKind.FilmRack, PropFootprints.FootprintOf(PropKind.FilmRack).width + 0.02f); }
                    if (roll < 90) return Microfiche(s);
                    return s.Single(PropKind.KickStool, 0.5f);
            }
        }

        /// <summary>Steel shelving of archive boxes, now and then something on its top deck.</summary>
        float BoxShelf(GroupSpot s)
        {
            if (Chance(0.3)) s.Item(s.P(R(ClinicRooms.ArchiveShelfLoot.x, ClinicRooms.ArchiveShelfLoot.y), PropFootprints.BackOf(PropKind.ArchiveShelf), ClinicRooms.ArchiveShelfTop));
            return s.Single(PropKind.ArchiveShelf, PropFootprints.FootprintOf(PropKind.ArchiveShelf).width + 0.02f);
        }

        /// <summary>The chart trolley, a stack of charts on its bottom shelf.</summary>
        float FileTrolley(GroupSpot s)
        {
            s.Single(PropKind.FileTrolley, PropFootprints.FootprintOf(PropKind.FileTrolley).width + 0.1f);
            s.Item(s.P(R(ClinicRooms.FileTrolleyLoot.x, ClinicRooms.FileTrolleyLoot.y), PropFootprints.BackOf(PropKind.FileTrolley), ClinicRooms.FileTrolleyShelf));
            return PropFootprints.FootprintOf(PropKind.FileTrolley).width + 0.1f;
        }

        /// <summary>The microfiche reader's desk, something by the reader.</summary>
        float Microfiche(GroupSpot s)
        {
            s.Single(PropKind.MicroficheDesk, PropFootprints.FootprintOf(PropKind.MicroficheDesk).width + 0.1f);
            s.Item(s.P(R(ClinicRooms.MicroficheLoot.x, ClinicRooms.MicroficheLoot.y), PropFootprints.BackOf(PropKind.MicroficheDesk), ClinicRooms.MicroficheDeskTop));
            return PropFootprints.FootprintOf(PropKind.MicroficheDesk).width + 0.1f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            // an archive's ranges out from a wall: a double-sided chart range of units in a row, or steel box shelving two
            // units back to back, each facing its aisle (ArchiveLayoutOf)
            if (option >= AnchorOption.ArchiveRows && option < AnchorOption.ArchiveRows + ClinicRooms.ArchiveRowShapes.Length)
            {
                var (rows, units) = ClinicRooms.ArchiveRowShapes[option - AnchorOption.ArchiveRows];
                bool charts = ArchiveKind == ArchiveLayout.Charts;
                var k = charts ? PropKind.ChartShelfDouble : PropKind.ArchiveShelf;
                float w = PropFootprints.FootprintOf(k).width, d = PropFootprints.FootprintOf(k).height, half = (rows - 1) / 2f, step = charts ? ClinicRooms.ChartRowStep : ClinicRooms.BoxRowStep;
                for (int r = 0; r < rows; r++)
                {
                    float u = (r - half) * step;
                    for (int m = 0; m < units; m++)
                    {
                        float v = WallGap + w * (m + 0.5f);
                        if (charts) s.Add(k, s.P(u, v), s.AgainstU); // (its closed end panel, the model's +x, to the room: +n)
                        else
                        {
                            s.Add(k, s.P(u - d / 2f, v), s.AgainstU);
                            s.Add(k, s.P(u + d / 2f, v), s.AlongU);
                        }
                    }
                }
                if (Chance(0.7))
                {
                    float u = (Rng.Next(rows) - half) * step, v = WallGap + w * (Rng.Next(units) + 0.5f);
                    if (charts) s.Item(s.P(u, v + R(-0.25f, 0.25f), ClinicRooms.ChartShelfTop));
                    else if (Chance(0.5)) s.Item(s.P(u + d / 2f, v - R(ClinicRooms.ArchiveShelfLoot.x, ClinicRooms.ArchiveShelfLoot.y), ClinicRooms.ArchiveShelfTop)); // (facing along u: its x is −n)
                    else s.Item(s.P(u - d / 2f, v + R(ClinicRooms.ArchiveShelfLoot.x, ClinicRooms.ArchiveShelfLoot.y), ClinicRooms.ArchiveShelfTop));
                }
                return (rows - 1) * step + (charts ? d : 2f * d) + 0.05f;
            }
            // the compact store's bank: carriages side by side along the wall, each running out from it on its rails with
            // its handwheel end to the room, one aisle open between two of them
            if (option >= AnchorOption.CompactBank && option < AnchorOption.CompactBank + 4)
            {
                int n = 6 - (option - AnchorOption.CompactBank), gap = 1 + Rng.Next(n - 1);
                var k = PropKind.CompactShelving;
                var fp = PropFootprints.FootprintOf(k);
                float depth = fp.height, total = n * depth + ClinicRooms.CompactAisle, v = WallGap + fp.width / 2f;
                // (the model's long axis is its x, the handwheel at its −x in Unity: turned so that end points into the room)
                float yaw = Vector3.Dot(Quaternion.Euler(0, s.AlongU, 0) * Vector3.left, s.N) > 0f ? s.AlongU : s.AgainstU;
                float u = -total / 2f;
                for (int i = 0; i < n; i++)
                {
                    if (i == gap) u += ClinicRooms.CompactAisle;
                    s.Add(k, s.P(u + depth / 2f, v), yaw);
                    u += depth;
                }
                // something left on the floor of the open aisle
                if (Chance(0.8)) s.Item(s.P(-total / 2f + gap * depth + ClinicRooms.CompactAisle / 2f + R(-0.15f, 0.15f), v + R(-0.5f, 0.5f)));
                return total + 0.05f;
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            // the sorting table with a kick stool by it (alone where the room is small)
            s.Add(PropKind.SortingTable, s.P(0, 0), s.Face);
            if (!BareIsland && Chance(0.6)) s.Add(PropKind.KickStool, s.P(R(-0.6f, 0.6f), -0.85f), s.Face);
            s.Item(s.P(R(ClinicRooms.SortingLoot.x, ClinicRooms.SortingLoot.y), R(-0.15f, 0.15f), ClinicRooms.SortingTableTop));
        }
    }
}
