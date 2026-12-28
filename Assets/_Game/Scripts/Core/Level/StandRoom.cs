using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The room to stand in before a terminal that is a stand and not a desk (pure, tested). It takes a desk's place, whose chair
    /// is on the very floor one works it from: a body stops at the chair, its hands short of the dial. The chair goes beside
    /// the stand, where the rest of the desk was.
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
        static bool IsSeat(PropKind kind) => kind is PropKind.Chair or PropKind.OperatorChair or PropKind.MeetingChair or PropKind.GuestChair or PropKind.TallStool or PropKind.BarStool;

        /// <summary>What stands on the floor one works the stand <paramref name="stand"/> (its index in <see cref="LevelLayout.Props"/>) from, seats aside; −1 — nothing. A wall there counts as the stand itself.</summary>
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

        /// <summary>The seats left before a stand are put beside it, their backs to the wall: in the place of the desk it stands instead of, or wherever beside it is free. Those with no place there stay.</summary>
        public static void SetSeatsAside(LevelLayout l, int stand)
        {
            var at = l.Props[stand];
            foreach (int i in StandingBefore(l, stand))
            {
                var seat = l.Props[i];
                if (!IsSeat(seat.Kind)) continue;
                float side = (Quaternion.Euler(0f, -at.RotationY, 0f) * (seat.Position - at.Position)).x < 0f ? -1f : 1f;
                foreach (float to in new[] { side, -side })
                {
                    var place = at.Position + Quaternion.Euler(0f, at.RotationY, 0f) * new Vector3(to * Beside, 0f, Ahead);
                    var foot = Shrunk(PropFootprints.FootAt(seat.Kind, place, at.RotationY));
                    if (!OnItsFloor(l, stand, foot) || InADoorway(l, foot, place.y) || Standing(l, i, foot).Exists(other => other != stand)) continue;
                    l.Props[i] = new PropPlacement { Kind = seat.Kind, Look = seat.Look, Position = new Vector3(place.x, seat.Position.y, place.z), RotationY = at.RotationY };
                    break;
                }
            }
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

        static Rect Shrunk(Rect r) => Rect.MinMaxRect(r.xMin + Slack, r.yMin + Slack, r.xMax - Slack, r.yMax - Slack);
    }
}
