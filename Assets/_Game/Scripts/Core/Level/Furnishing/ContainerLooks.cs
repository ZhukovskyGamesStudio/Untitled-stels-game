using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What share of a kind of house's containers is broken, what share look-alikes with nothing to open.</summary>
    [System.Serializable]
    public struct ContainerShare
    {
        [SerializeField] internal HouseKind House;
        [Tooltip("Share of the containers that are broken: torn, jammed or boarded up, nothing to open.")]
        [Range(0, 1)] [SerializeField] internal float Broken;
        [Tooltip("Share of the containers replaced by whole pieces like them without doors and drawers.")]
        [Range(0, 1)] [SerializeField] internal float Plain;

        public ContainerShare(HouseKind house, float broken, float plain) { House = house; Broken = broken; Plain = plain; }
    }

    /// <summary>Tuning of <see cref="ContainerLooks"/> (LevelConfig → Building).</summary>
    [System.Serializable]
    public class ContainerLookSettings
    {
        [Tooltip("By the kind of house; one not listed is as the first. What is left of 1 opens and may hold loot.")]
        [SerializeField] internal ContainerShare[] Shares =
        {
            new(HouseKind.Office, 0.3f, 0.32f),
            new(HouseKind.Hospital, 0.3f, 0.3f),
            new(HouseKind.Warehouse, 0.32f, 0.32f),
            new(HouseKind.Abandoned, 0.42f, 0.2f),
            new(HouseKind.Garage, 0.25f, 0.2f),
            new(HouseKind.Apartments, 0.18f, 0.22f), // (few containers, and people live by what is in them)
        };

        /// <summary>The shares of a kind of house.</summary>
        public ContainerShare Of(HouseKind house)
        {
            if (Shares == null || Shares.Length == 0) return default;
            foreach (var s in Shares) if (s.House == house) return s;
            return Shares[0];
        }
    }

    /// <summary>
    /// Which containers of a house open, which are broken and which are look-alikes (pure, its own stream
    /// <see cref="Salt.ContainerLooks"/>). A house had some 300 containers for 30 hidden things: nine in ten were opened for
    /// nothing (the user, 2026-12-24). The shares are dealt room by room, one container of every room at least still opens, and the
    /// models of a kind are gone through in turn, so neighbours differ. A piece keeps its kind, place and footprint — only
    /// its model changes (<see cref="PropLooks"/>).
    /// </summary>
    static class ContainerLooks
    {
        /// <summary>Last of what touches the furniture: the terminals, the ways up and the map's flat are known by now.</summary>
        public static void Plan(LevelLayout l, ContainerLookSettings settings)
        {
            if (l == null || settings == null || l.Kind == HouseKind.TestRooms) return;
            var share = settings.Of(l.Kind);
            if (share.Broken <= 0f && share.Plain <= 0f) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.ContainerLooks, 0));
            var order = new List<int>(); // (the rooms as their first container comes: the same on every peer)
            var rooms = new Dictionary<int, List<int>>();
            for (int i = 0; i < l.Props.Count; i++)
            {
                if (!Changes(l, i)) continue;
                int room = l.Plan?.RoomAt(l.Props[i].Position + Vector3.up * 0.3f)?.Id ?? -1;
                if (!rooms.TryGetValue(room, out var list)) { rooms[room] = list = new List<int>(); order.Add(room); }
                list.Add(i);
            }
            var turn = new Dictionary<(PropKind kind, bool broken), int>();
            foreach (int room in order)
            {
                var pieces = rooms[room];
                for (int i = pieces.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (pieces[i], pieces[j]) = (pieces[j], pieces[i]); }
                int broken = Rounded(pieces.Count * share.Broken, rng), plain = Rounded(pieces.Count * share.Plain, rng);
                int spare = pieces.Count - 1; // (one always opens)
                if (broken + plain > spare)
                {
                    // what does not fit is taken off either at random
                    for (int over = broken + plain - spare; over > 0; over--)
                        if (rng.Next(broken + plain) < broken) broken--; else plain--;
                }
                foreach (int i in pieces)
                {
                    var p = l.Props[i];
                    bool laden = Laden(l, p);
                    if (broken > 0 && Next(p.Kind, true, laden) is { } torn) { broken--; p.Look = torn; }
                    else if (plain > 0 && Next(p.Kind, false, laden) is { } whole) { plain--; p.Look = whole; }
                    else continue;
                    l.Props[i] = p;
                }
            }

            // the kind's models in turn, from one of its own to begin with; null: it has none a laden piece can wear
            byte? Next(PropKind kind, bool isBroken, bool laden)
            {
                int count = isBroken ? PropLooks.BrokenOf(kind) : PropLooks.PlainOf(kind);
                if (count == 0) return null;
                if (!turn.TryGetValue((kind, isBroken), out int n)) turn[(kind, isBroken)] = n = rng.Next(count);
                for (int k = 0; k < count; k++)
                {
                    byte look = isBroken ? PropLooks.Broken((n + k) % count) : PropLooks.Plain((n + k) % count);
                    if (laden && !PropLooks.HasRoom(kind, look)) continue;
                    turn[(kind, isBroken)] = n + k + 1;
                    return look;
                }
                return null;
            }
        }

        /// <summary>
        /// Something lies or may come to lie on the piece or on its shelves: a loot spot, a door's key, a safe's code, the
        /// conspiracy room's notes and loot (they took their spots out of the loot's).
        /// </summary>
        internal static bool Laden(LevelLayout l, PropPlacement p)
        {
            foreach (var s in l.ItemSpots) if (LiesOn(p, s, out _)) return true;
            foreach (var k in l.KeyDoors) if (LiesOn(p, k.Key, out _)) return true;
            foreach (var c in l.CodeSafes) if (LiesOn(p, c.Note, out _)) return true;
            foreach (var c in l.SealedNotes) if (LiesOn(p, c.Note, out _)) return true;
            foreach (var s in l.SealedLoot) if (LiesOn(p, s, out _)) return true;
            return false;
        }

        /// <summary>The point is over the piece's footprint, off the floor: on it or on a shelf of it; <paramref name="local"/> — where, in its own frame.</summary>
        internal static bool LiesOn(PropPlacement p, Vector3 at, out Vector3 local)
        {
            local = at - p.Position;
            if (local.y < 0.1f || local.y > LevelMetrics.WallHeight || local.x * local.x + local.z * local.z > 2f) return false;
            local = Quaternion.Inverse(Quaternion.Euler(0f, p.RotationY, 0f)) * local;
            var foot = PropFootprints.FootprintOf(p.Kind);
            return Mathf.Abs(local.x) <= foot.width / 2f && Mathf.Abs(local.z) <= foot.height / 2f;
        }

        /// <summary>
        /// The piece may wear another model: a container that has some, not a step of a way up to a grate (it was measured on the
        /// kind's own model), not in the flat the shelter map is hidden in.
        /// </summary>
        static bool Changes(LevelLayout l, int i)
        {
            var p = l.Props[i];
            if (PropLooks.BrokenOf(p.Kind) + PropLooks.PlainOf(p.Kind) == 0 || l.IsClimbPiece(p.Position)) return false;
            return l.MapFlat < 0 || HouseFeatures.FlatAt(l, p.Position) != l.MapFlat;
        }

        /// <summary>A share of a count as a whole number: the remainder by chance, so small rooms come to the share too.</summary>
        static int Rounded(float n, System.Random rng)
        {
            int whole = Mathf.FloorToInt(n);
            return rng.NextDouble() < n - whole ? whole + 1 : whole;
        }
    }
}
