using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How a piece of furniture of a finished house stands: its back to a wall, whole on the floor of its room, on nothing else.</summary>
    public static class StandingPiece
    {
        /// <summary>Just past its back (local −Z) the floor is not its room's: it stands with its back to a wall.</summary>
        public static bool BackToAWall(LevelLayout l, int prop)
        {
            var p = l.Props[prop];
            var foot = PropFootprints.FootprintOf(p.Kind);
            var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
            var behind = p.Position + Quaternion.Euler(0f, p.RotationY, 0f) * new Vector3(foot.center.x, 0.3f, foot.yMin - 0.35f);
            return room != null && l.Plan.RoomAt(behind)?.Id != room.Id;
        }

        /// <summary>What is wrong with where it stands, or null: every point of it in its room, no other piece on it, no door or hatch within a step of it.</summary>
        public static string Trouble(LevelLayout l, int prop)
        {
            var p = l.Props[prop];
            var foot = PropFootprints.FootprintOf(p.Kind);
            var turn = Quaternion.Euler(0f, p.RotationY, 0f);
            var room = l.Plan.RoomAt(p.Position + Vector3.up * 0.3f);
            if (room == null) return "outside any room";
            const int n = 6;
            for (int i = 0; i <= n; i++)
                for (int k = 0; k <= 2; k++)
                {
                    var q = p.Position + turn * new Vector3(Mathf.Lerp(foot.xMin, foot.xMax, i / (float)n), 0.3f, Mathf.Lerp(foot.yMin, foot.yMax, k / 2f));
                    if (l.Plan.RoomAt(q)?.Id != room.Id) return $"out of its room at {q}";
                }
            var box = PropFootprints.FootAt(p.Kind, p.Position, p.RotationY);
            for (int i = 0; i < l.Props.Count; i++)
                if (i != prop && Mathf.Abs(l.Props[i].Position.y - p.Position.y) < 1.5f
                    && PropFootprints.FootAt(l.Props[i].Kind, l.Props[i].Position, l.Props[i].RotationY).Overlaps(Grown(box, -0.03f))) return $"in a {l.Props[i].Kind}";
            var step = Grown(box, 0.6f);
            foreach (var d in l.Doorways)
                if (d.Floor == room.Floor && d.Kind == EdgeType.Door && step.Contains(new Vector2(d.Position.x, d.Position.z))) return $"at the door {d.Position}";
            foreach (var h in new[] { l.HatchPosition, l.ExitHatchPosition })
                if (Mathf.Abs(h.y - p.Position.y) < 1.5f && step.Contains(new Vector2(h.x, h.z))) return "at a hatch";
            return null;
        }

        static Rect Grown(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);
    }
}
