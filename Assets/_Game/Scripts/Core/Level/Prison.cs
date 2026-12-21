using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Where the servants keep the players they knock out (pure): spots on the open floor of a room of its own, in every house
    /// (user, 2026-12-21) — a hospital's brief names it (<see cref="BriefClaim.Prison"/>), in another house the robots make one of a
    /// deep plain room (<see cref="Ensure"/>), as they do their charging rooms; <see cref="RoomType.Prison"/>, furnished as a cell
    /// (<see cref="PrisonFurnishing"/>). A teammate walks in and brings the prisoner round.
    /// </summary>
    public static class Prison
    {
        /// <summary>How many prisoners lie apart from each other.</summary>
        public const int Spots = 4;

        /// <summary>A prison's floor area, m²: room for the bunks and the prisoners, no hall.</summary>
        public static readonly Vector2 Area = new(9f, 50f);

        /// <summary>A house of big rooms only (a warehouse) makes do with one up to this big, rather than one among the renegades.</summary>
        const float TooBig = 120f;

        /// <summary>
        /// A house without a prison turns a room into one (after the zones and the charging rooms, before the furniture): the
        /// deepest plain one that is not green — not the way in or out, the vault, the cage, the locked storage, the hidden or the boarded-up room,
        /// a landmark, a room the brief names, on the stairs, open to another storey or with a way up to the ducts, best a closed one with one door; the last of its kind
        /// (the only kitchen, the only lab) only where there is no other.
        /// </summary>
        internal static void Ensure(LevelLayout l)
        {
            foreach (var r in l.Plan.Rooms) if (r.Type == RoomType.Prison) return;
            PlanRoom best = null;
            float bestScore = float.MinValue;
            foreach (var r in l.Plan.Rooms)
            {
                float score = Plain(r.Type);
                if (score <= 0f || r.Levels != 1 || r.Area < Area.x || r.Area > TooBig || r.Landmark != Landmark.None || r.Claim != BriefClaim.None) continue;
                if (Taken(l, r) || r.Id == l.EntryRoom || r.Id == l.ExitRoom || r.Id == l.StorageRoom || l.HoldsCage(r.Id)) continue;
                bool onStairs = false;
                foreach (var st in l.Stairs) onStairs |= st.Room == r.Id || st.RoomAbove == r.Id;
                if (onStairs || ChargingRooms.HasClimb(l, r)) continue;
                int same = 0;
                foreach (var o in l.Plan.Rooms) if (o.Type == r.Type) same++;
                if (same <= 1) score -= 4f;
                if (!HouseRules.Of(l).ChargingRoomOn(l, r)) score -= 2f; // (a flat's room only where the ground floor and the basement have none)
                score += Depth(l, r) + Shut(l.Plan, r.Id) - (r.Area > Area.y ? 7f : 0f) - Tight(r);
                if (score > bestScore) { bestScore = score; best = r; }
            }
            if (best == null) return;
            l.PrisonFrom = best.Type;
            best.Type = RoomType.Prison;
        }

        /// <summary>How little floor a room has for bunks along its walls and a way past them (0: enough): a small one, a narrow one, one cut into by its neighbour.</summary>
        static float Tight(PlanRoom r) => (r.Area < 22f ? 0.6f : 0f) + (Mathf.Min(r.Bounds.width, r.Bounds.height) < 4.5f ? 0.6f : 0f)
            + (r.Area < 0.9f * r.Bounds.width * r.Bounds.height ? 0.6f : 0f);

        /// <summary>
        /// How shut in a room is (0, one door; less for more ways in): an open front, a breach or a window without glass is hardly a
        /// cell, nor is a room with a door to the street, and doors all round leave no wall for a bunk.
        /// </summary>
        static float Shut(HousePlan plan, int room)
        {
            float score = 0f;
            int doors = 0;
            foreach (var o in plan.Openings)
            {
                var w = plan.Walls[o.Wall];
                if (w.RoomA != room && w.RoomB != room) continue;
                if (w.Exterior) score -= o.Kind != EdgeType.Door ? 0f : w.Floor == 0 ? 3f : 1f; // (a way to the street; a balcony)
                else if (o.Kind is EdgeType.Open or EdgeType.Breach or EdgeType.InnerWindow) score -= 6f;
                else if (o.Kind != EdgeType.Door) score -= 0.4f; // (a vent, a hole, a slot: a way out, and its strip of wall)
                else if (++doors > 1) score -= 0.4f;
            }
            return score;
        }

        /// <summary>How well a room of this type makes a prison (0: never): the plain ones, not those built round a machine, a bath or a hall.</summary>
        static float Plain(RoomType t) => t switch
        {
            RoomType.Storage => 1.2f,
            RoomType.Office or RoomType.NapRoom or RoomType.LockerRoom or RoomType.CopyRoom => 1f,
            RoomType.Meeting or RoomType.Ward or RoomType.Bedroom or RoomType.Infirmary => 0.8f,
            RoomType.Lounge or RoomType.Living or RoomType.Lab or RoomType.Studio or RoomType.Library or RoomType.GameRoom or RoomType.Gym
                or RoomType.Server or RoomType.OpenSpace or RoomType.Restroom => 0.5f,
            RoomType.Utility => 0.3f, // (a block's spare plant room; never the way in's)
            _ => 0f,
        };

        /// <summary>Plans <see cref="LevelLayout.PrisonSpots"/> (after the furniture and the docks).</summary>
        public static void Plan(LevelLayout l)
        {
            l.PrisonSpots.Clear();
            l.PrisonRoom = Room(l);
            if (l.PrisonRoom < 0) return;
            var room = l.Plan.Rooms[l.PrisonRoom];
            float y = LevelLayout.FloorY(room.Floor);
            var b = room.Bounds;
            for (float margin = 0.9f; margin >= 0.5f && l.PrisonSpots.Count < Spots; margin -= 0.2f)
                for (float x = b.xMin + margin; x < b.xMax - margin && l.PrisonSpots.Count < Spots; x += 0.5f)
                    for (float z = b.yMin + margin; z < b.yMax - margin && l.PrisonSpots.Count < Spots; z += 0.5f)
                    {
                        var p = new Vector3(x, y, z);
                        if (l.Plan.SpaceAt(room.Floor, new Vector2(x, z)) != room.Id || !Items.LootPlanner.ClearOfFurniture(l, p, room.Floor, margin - 0.2f)) continue;
                        bool apart = true;
                        foreach (var d in l.ChargingDocks) apart &= (d.position - p).magnitude > 1.3f;
                        foreach (var q in l.PrisonSpots) apart &= (q - p).magnitude > 1.3f;
                        if (apart) l.PrisonSpots.Add(p);
                    }
            if (l.PrisonSpots.Count == 0) l.PrisonSpots.Add(new Vector3(room.Center.x, y, room.Center.z));
        }

        /// <summary>The prison's room; a house with no room to make one of (the rooms test): the deepest room that is not green, not a charging room (a green one if there is nothing else).</summary>
        static int Room(LevelLayout l)
        {
            foreach (var r in l.Plan.Rooms) if (r.Type == RoomType.Prison) return r.Id;
            int best = -1;
            float bestDepth = -1f;
            foreach (var r in l.Plan.Rooms)
            {
                if (Taken(l, r)) continue;
                float depth = Depth(l, r);
                if (depth > bestDepth) { bestDepth = depth; best = r.Id; }
            }
            return best;
        }

        static bool Taken(LevelLayout l, PlanRoom r) =>
            r.Id == l.VaultRoom || r.Id == l.HiddenRoom || r.Id == l.SealedRoom || r.Id == l.LobbyRoom || RoomTraits.Circulation(r.Type) || l.IsChargingRoom(r.Id);

        /// <summary>How deep in the house the room is (0–1), a green one after all others and a dead one last (the renegades': no servant goes there).</summary>
        static float Depth(LevelLayout l, PlanRoom r) =>
            l.DepthShare(r.Id) + (l.ZoneOf(r.Id) == DangerZone.Dead ? -8f : DangerZones.Rank(l.ZoneOf(r.Id)) == 0 ? -2f : 0f);
    }
}
