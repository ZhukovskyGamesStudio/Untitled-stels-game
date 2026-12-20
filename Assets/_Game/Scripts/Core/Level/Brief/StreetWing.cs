using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One floor of a hospital's brief laid out as a single street wing (pure; Docs/ProgramFirstGenerator.md, stage 2): one main
    /// corridor along the wing, rooms either side, each side one depth along the whole wing — the back side as deep as the
    /// floor's deepest rooms need, the front side the standard depth (shallow if the floor has only shallow rooms) — so a room's
    /// area is its width. The wing starts with the lobby on the front side (ground floor) and a stair core and the lift on the
    /// back; then the departments in the brief's order run on along both sides, each side keeping its own place (a department's
    /// rooms are together on each side): its deep rooms on the deep side, the rest dealt biggest first to the side that would
    /// end sooner with it, a room too small for a deeper back side on the front, its dead rooms last (at its end). Then the
    /// shorter side's rooms grow towards their biggest, a cell at a time round them from the wing's start, until both sides
    /// end together; what is left is spare, and a stair core across the whole wing closes it. No randomness: the brief decided.
    /// </summary>
    public static class StreetWing
    {
        public static WingPlan Plan(HouseBrief brief, int floor, StreetWingSettings s = null)
        {
            s ??= new StreetWingSettings();
            var departments = brief.Departments.FindAll(d => d.Floor == floor); // already in the brief's order
            bool deep = false, standard = false;
            foreach (var d in departments)
                foreach (var r in d.Rooms)
                {
                    deep |= r.Depth == DepthClass.Deep;
                    standard |= r.Depth == DepthClass.Standard;
                }
            var plan = new WingPlan
            {
                Floor = floor,
                FrontDepth = s.Cells(standard || deep ? DepthClass.Standard : DepthClass.Shallow),
                CorridorWidth = Cells(s.CorridorWidth),
                BackDepth = s.Cells(deep ? DepthClass.Deep : standard ? DepthClass.Standard : DepthClass.Shallow),
            };
            int[] depth = { plan.FrontDepth, plan.BackDepth };
            var sides = new[] { new List<(BriefRoom room, BriefDepartment department, int width)>(), new List<(BriefRoom room, BriefDepartment department, int width)>() };
            var end = Start(brief, floor, plan, s);
            int minWidth = Cells(s.MinRoomWidth);
            int Width(BriefRoom r, int side) => Mathf.Max(minWidth, Mathf.CeilToInt(r.Area / (depth[side] * HousePlan.Res * HousePlan.Res) - 0.001f));
            bool Fits(BriefRoom r, int side) => side == 0 || depth[1] == depth[0] || minWidth * depth[1] * HousePlan.Res * HousePlan.Res <= r.MaxArea;
            foreach (var d in departments)
                foreach (var r in Ordered(d))
                {
                    int side;
                    if (r.Depth == DepthClass.Deep && plan.BackDepth > plan.FrontDepth) side = 1;
                    else if (!Fits(r, 1)) side = 0;
                    else side = end[0] + Width(r, 0) <= end[1] + Width(r, 1) ? 0 : 1;
                    int w = Width(r, side);
                    sides[side].Add((r, d, w));
                    end[side] += w;
                }

            // the shorter side's rooms grown towards their biggest, one cell at a time round them from the start, the rest spare
            int length = Mathf.Max(end[0], end[1]);
            for (int side = 0; side < 2; side++)
            {
                var list = sides[side];
                bool grew = true;
                while (end[side] < length && grew)
                {
                    grew = false;
                    for (int i = 0; i < list.Count && end[side] < length; i++)
                    {
                        var (room, department, w) = list[i];
                        if ((w + 1) * depth[side] * HousePlan.Res * HousePlan.Res > room.MaxArea) continue;
                        list[i] = (room, department, w + 1);
                        end[side]++;
                        grew = true;
                    }
                }
                int z = side == 0 ? 0 : plan.FrontDepth + plan.CorridorWidth;
                int at = Begin(plan, side);
                foreach (var (room, department, w) in list)
                {
                    plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Room, Rect = new RectInt(at, z, w, depth[side]), Side = side, Room = room, Department = department });
                    at += w;
                }
                if (at < length)
                    plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Spare, Rect = new RectInt(at, z, length - at, depth[side]), Side = side });
            }
            int stairs = Cells(s.StairWidth);
            plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Stairs, Rect = new RectInt(length, 0, stairs, plan.Width), Side = 1 });
            plan.Length = length + stairs;
            plan.EndStairs = stairs;
            return plan;
        }

        /// <summary>Metres to plan cells, rounded up.</summary>
        static int Cells(float metres) => Mathf.CeilToInt(metres / HousePlan.Res - 0.001f);

        /// <summary>
        /// A department's rooms in the order they are dealt: the living before the dead (which end the department), in each the deep
        /// ones first, then the biggest first (the brief's order between equals).
        /// </summary>
        static List<BriefRoom> Ordered(BriefDepartment d)
        {
            var order = new List<BriefRoom>(d.Rooms);
            var index = new Dictionary<BriefRoom, int>();
            for (int i = 0; i < order.Count; i++) index[order[i]] = i;
            order.Sort((a, b) =>
            {
                if (a.Dead != b.Dead) return a.Dead ? 1 : -1;
                int deepA = a.Depth == DepthClass.Deep ? 0 : 1, deepB = b.Depth == DepthClass.Deep ? 0 : 1;
                if (deepA != deepB) return deepA.CompareTo(deepB);
                return a.Area != b.Area ? b.Area.CompareTo(a.Area) : index[a].CompareTo(index[b]);
            });
            return order;
        }

        /// <summary>Where a side's rooms begin: after the lobby on the ground floor's front side, after the stairs and the lift on the back.</summary>
        static int Begin(WingPlan plan, int side)
        {
            int at = 0;
            foreach (var sp in plan.Spaces)
                if (sp.Side == side && sp.Kind is WingSpaceKind.Lobby or WingSpaceKind.Stairs or WingSpaceKind.Lift) at = Mathf.Max(at, sp.Rect.xMax);
            return at;
        }

        /// <summary>
        /// The wing's start: a stair core and the lift on the back side; on the ground floor the lobby on the front side (the
        /// corridor before the stairs is the landing above). Returns where each side's rooms begin.
        /// </summary>
        static int[] Start(HouseBrief brief, int floor, WingPlan plan, StreetWingSettings s)
        {
            int stairs = Cells(s.StairWidth), lift = Cells(s.LiftWidth);
            int z = plan.FrontDepth + plan.CorridorWidth;
            plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Stairs, Rect = new RectInt(0, z, stairs, plan.BackDepth), Side = 1 });
            plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Lift, Rect = new RectInt(stairs, z, lift, plan.BackDepth), Side = 1 });
            int front = 0;
            if (floor == 0)
            {
                float lobby = brief.Profile.LobbyFront * brief.Profile.LobbyDepth;
                front = Mathf.CeilToInt(lobby / (plan.FrontDepth * HousePlan.Res * HousePlan.Res) - 0.001f);
                plan.Spaces.Add(new WingSpace { Kind = WingSpaceKind.Lobby, Rect = new RectInt(0, 0, front, plan.FrontDepth), Side = 0 });
            }
            return new[] { front, stairs + lift };
        }
    }
}
