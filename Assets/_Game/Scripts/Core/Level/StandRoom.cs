using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The room to stand in before a terminal that is a stand and not a desk (pure, tested). It takes a desk's place, whose chair
    /// is on the very floor one works it from: a body stops at the chair, its hands short of the dial. The chair goes beside
    /// the stand, where the rest of the desk was. Or an armchair's, whose low table is there: it is pushed off that floor.
    /// </summary>
    public static class StandRoom
    {
        /// <summary>The floor one stands on before a stand, in the stand's own frame (x to its right, y ahead of it), metres: a body before its dial or its screen, and the last step up to it.</summary>
        internal static readonly Rect Before = Rect.MinMaxRect(-0.27f, 0.3f, 0.27f, 1.0f);

        /// <summary>A seat put beside a stand: its middle so far to a side of the stand's, so far ahead of it, metres, its back to where the desk's was.</summary>
        internal const float Beside = 0.6f, Ahead = -0.03f;

        /// <summary>Two footprints may run so far into each other, metres: they are boxes, the things in them are not.</summary>
        const float Slack = 0.06f;

        /// <summary>What a person sits on at a desk and shoves aside.</summary>
        static bool IsSeat(PropKind kind) => kind is PropKind.Chair or PropKind.OperatorChair or PropKind.MeetingChair or PropKind.GuestChair or PropKind.TallStool or PropKind.BarStool or PropKind.OperatorStool;

        /// <summary>A low table that is pushed a little out of the way, what lies on it too.</summary>
        static bool IsLowTable(PropKind kind) => kind is PropKind.CoffeeTable;

        /// <summary>A low table is pushed this far at most, metres (past it the seats round it have lost their table); clear of the floor by a little to spare.</summary>
        internal const float Push = 0.5f, Spare = 0.02f;

        /// <summary>A seat with no place beside the stand is shoved this far at most, metres.</summary>
        internal const float SeatPush = 1.2f;

        /// <summary>The gap a body walks through, metres: a pushed table leaves every such gap round it as wide.</summary>
        const float Gap = 0.55f;

        /// <summary>The loot on a low table lies between these heights over the floor, metres.</summary>
        const float LowTopFrom = 0.2f, LowTopTo = 0.7f;

        /// <summary>What stands on the floor one works the stand <paramref name="stand"/> (its index in <see cref="LevelLayout.Props"/>) from, seats aside; −1 — nothing. A wall there counts as the stand itself, a low table as in the way: it does not always find a place.</summary>
        public static int InTheWay(LevelLayout l, int stand)
        {
            var before = FloorBefore(l.Props[stand]);
            if (!OnItsFloor(l, stand, before)) return stand;
            foreach (int i in Standing(l, stand, before))
                if (!IsSeat(l.Props[i].Kind)) return i;
            return -1;
        }

        /// <summary>Everything on the floor before a stand, seats too (their indices in <see cref="LevelLayout.Props"/>).</summary>
        internal static List<int> StandingBefore(LevelLayout l, int stand) => Standing(l, stand, FloorBefore(l.Props[stand]));

        /// <summary>
        /// The seats left before a stand are put beside it, their backs to the wall: in the place of the desk it stands instead of,
        /// or wherever beside it is free, else shoved off the floor before it; a low table is pushed off the floor before it. Those with no place to go to stay.
        /// </summary>
        public static void SetAside(LevelLayout l, int stand)
        {
            var at = l.Props[stand];
            foreach (int i in StandingBefore(l, stand))
            {
                var seat = l.Props[i];
                if (IsLowTable(seat.Kind)) PushOff(l, stand, i, Push);
                if (!IsSeat(seat.Kind)) continue;
                bool beside = false;
                float side = (Quaternion.Euler(0f, -at.RotationY, 0f) * (seat.Position - at.Position)).x < 0f ? -1f : 1f;
                foreach (float to in new[] { side, -side })
                {
                    var place = at.Position + Quaternion.Euler(0f, at.RotationY, 0f) * new Vector3(to * Beside, 0f, Ahead);
                    var foot = Shrunk(PropFootprints.FootAt(seat.Kind, place, at.RotationY));
                    if (!OnItsFloor(l, stand, foot) || InADoorway(l, foot, place.y) || Standing(l, i, foot).Exists(other => other != stand)) continue;
                    l.Props[i] = new PropPlacement { Kind = seat.Kind, Look = seat.Look, Position = new Vector3(place.x, seat.Position.y, place.z), RotationY = at.RotationY };
                    beside = true;
                    break;
                }
                if (!beside) PushOff(l, stand, i, SeatPush);
            }
        }

        /// <summary>A low table (or a seat with no place beside the stand) is pushed off the floor before a stand, <paramref name="most"/> metres at most, the shortest way there is room for it and still for a body round it, the loot on it with it.</summary>
        static void PushOff(LevelLayout l, int stand, int table, float most)
        {
            var was = l.Props[table];
            if (l.IsClimbPiece(was.Position)) return;
            var floor = FloorBefore(l.Props[stand]);
            var top = PropFootprints.FootAt(was.Kind, was.Position, was.RotationY);
            var foot = Shrunk(top);
            var ways = new List<Vector2>
            {
                new(floor.xMax - foot.xMin + Spare, 0f), new(floor.xMin - foot.xMax - Spare, 0f),
                new(0f, floor.yMax - foot.yMin + Spare), new(0f, floor.yMin - foot.yMax - Spare),
            };
            ways.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            foreach (var way in ways)
            {
                if (way.sqrMagnitude > most * most) return;
                var to = new Rect(top.position + way, top.size);
                if (!OnItsFloor(l, stand, Shrunk(to)) || InADoorway(l, to, was.Position.y) || Standing(l, table, to).Count > 0 || Closes(l, stand, table, top, to) || IsSeat(was.Kind) && KeptFree(l, stand, table, to)) continue;
                var by = new Vector3(way.x, 0f, way.y);
                l.Props[table] = new PropPlacement { Kind = was.Kind, Look = was.Look, Position = was.Position + by, RotationY = was.RotationY };
                for (int i = 0; i < l.ItemSpots.Count; i++)
                {
                    var spot = l.ItemSpots[i];
                    float high = spot.y - was.Position.y;
                    if (high > LowTopFrom && high < LowTopTo && top.Contains(new Vector2(spot.x, spot.z))) l.ItemSpots[i] = spot + by;
                }
                return;
            }
        }

        /// <summary>A rect is on floor something else needs: before a door or a drawer that opens or a front looked at, or before another stand.</summary>
        static bool KeptFree(LevelLayout l, int stand, int piece, Rect r)
        {
            float y = l.Props[stand].Position.y;
            for (int i = 0; i < l.Props.Count; i++)
            {
                var p = l.Props[i];
                if (i != piece && i != stand && Mathf.Abs(p.Position.y - y) < 0.5f && PropOpening.NeedsFront(p.Kind) && PropOpening.SwingAt(p.Kind, p.Position, p.RotationY).Overlaps(r)) return true;
            }
            foreach (int other in l.KioskTerminals)
                if (other != stand && Mathf.Abs(l.Props[other].Position.y - y) < 0.5f && FloorBefore(l.Props[other]).Overlaps(Shrunk(r))) return true;
            return false;
        }

        /// <summary>A piece moved from one place to another comes nearer than a <see cref="Gap"/> to a wall or a thing it was not so near before.</summary>
        static bool Closes(LevelLayout l, int stand, int piece, Rect from, Rect to)
        {
            Rect wide = Grown(from, Gap), now = Grown(to, Gap);
            if (OnItsFloor(l, stand, wide) && !OnItsFloor(l, stand, now)) return true;
            var near = Standing(l, piece, wide);
            return Standing(l, piece, now).Exists(i => !near.Contains(i));
        }

        /// <summary>The floor before a stand, in the house.</summary>
        internal static Rect FloorBefore(in PropPlacement stand) => PropFootprints.RectAt(Before, stand.Position, stand.RotationY);

        static bool OnItsFloor(LevelLayout l, int stand, Rect r)
        {
            var at = l.Props[stand].Position;
            int floor = LevelLayout.FloorOf(at.y + 0.1f);
            return l.Plan.RoomAt(at + Vector3.up * 0.3f) is { } room && PropOpening.OnRoomFloor(l.Plan, floor, room.Id, r, 0f);
        }

        /// <summary>A rect of the floor reaches into the way through a doorway: its opening's width, so far before and behind its wall.</summary>
        static bool InADoorway(LevelLayout l, Rect r, float y)
        {
            var middle = new Vector3(r.center.x, y, r.center.y);
            float half = Mathf.Max(r.width, r.height) / 2f;
            foreach (var d in l.Doorways)
            {
                if (d.High || Mathf.Abs(d.Position.y - y) > 0.5f) continue;
                var off = Quaternion.Inverse(d.Rotation) * (middle - d.Position);
                if (Mathf.Abs(off.x) < d.Width / 2f + half && Mathf.Abs(off.z) < DoorWay + half) return true;
            }
            return false;
        }

        /// <summary>The way through a doorway goes this far on, off its wall's middle, metres.</summary>
        const float DoorWay = 0.7f;

        /// <summary>What a walker goes round that stands in a rect of the floor of <paramref name="but"/>, that one aside.</summary>
        static List<int> Standing(LevelLayout l, int but, Rect r)
        {
            var found = new List<int>();
            float y = l.Props[but].Position.y;
            for (int i = 0; i < l.Props.Count; i++)
            {
                var p = l.Props[i];
                if (i == but || Mathf.Abs(p.Position.y - y) > 0.5f || !PropFootprints.InTheWay(p.Kind)) continue;
                if (Shrunk(PropFootprints.FootAt(p.Kind, p.Position, p.RotationY)).Overlaps(r)) found.Add(i);
            }
            return found;
        }

        static Rect Shrunk(Rect r) => Grown(r, -Slack);
        static Rect Grown(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);
    }
}
