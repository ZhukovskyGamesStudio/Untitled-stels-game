using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>How a moving part of furniture moves (<see cref="Storage"/>; by its name in the model).</summary>
    public enum PartMotion : byte { Drawer, Door, Flap, Sash }

    /// <summary>How storage parts move and where hidden loot goes (pure, unit tested).</summary>
    public static class StorageMath
    {
        /// <summary>
        /// A moving part by its name (pure): <c>BodyDrawer{n}</c>, <c>BodyDoor{n}</c> / <c>BodyDoorL{n}</c> / <c>BodyDoorR{n}</c>,
        /// <c>BodyFlap{n}</c>, <c>BodySash{n}</c>; <paramref name="side"/> — a door's hinge named in it (0: on the piece's own
        /// left, the model's −X in Unity; 1: its right), -1: not named.
        /// </summary>
        public static bool ParsePart(string name, out PartMotion motion, out int n, out int side)
        {
            motion = PartMotion.Door;
            n = -1;
            side = -1;
            string rest;
            if (name.StartsWith("BodyDrawer")) { motion = PartMotion.Drawer; rest = name.Substring(10); }
            else if (name.StartsWith("BodyFlap")) { motion = PartMotion.Flap; rest = name.Substring(8); }
            else if (name.StartsWith("BodySash")) { motion = PartMotion.Sash; rest = name.Substring(8); }
            else if (name.StartsWith("BodyDoor"))
            {
                rest = name.Substring(8);
                if (rest.StartsWith("L") || rest.StartsWith("R")) { side = rest[0] == 'R' ? 1 : 0; rest = rest.Substring(1); }
            }
            else return false;
            return int.TryParse(rest, out n);
        }

        /// <summary>A part riding on moving part n (<c>&lt;Role&gt;Door{n}</c>, …Drawer{n}, …Flap{n}, …Sash{n}; not the part itself).</summary>
        public static bool RiderOf(string name, out int n)
        {
            n = -1;
            if (ParsePart(name, out _, out _, out _)) return false;
            foreach (var word in Riders)
                if (Follows(name, word, out n)) return true;
            return false;
        }

        static readonly string[] Riders = { "Drawer", "Door", "Flap", "Sash" };

        /// <summary>How far a flap drops, degrees (an oven's door lies flat open).</summary>
        public const float FlapAngle = 88f;
        /// <summary>How far a sash slides up, a share of its own height.</summary>
        public const float SashLift = 0.8f;

        /// <summary>The axis a flap drops about: a point of its bottom front edge (world, from its closed bounds).</summary>
        public static Vector3 FlapHinge(Bounds flap, Vector3 forward)
        {
            forward.y = 0;
            forward.Normalize();
            float halfD = Mathf.Abs(Vector3.Dot(flap.extents, new Vector3(Mathf.Abs(forward.x), 0f, Mathf.Abs(forward.z))));
            return flap.center - Vector3.up * flap.extents.y + forward * halfD;
        }

        /// <summary>Furniture of sheet steel (the rest is wood): what it sounds like.</summary>
        public static bool Steel(PropKind kind) => kind is PropKind.Cabinet or PropKind.Lockers or PropKind.Safe or PropKind.FilingCabinet or PropKind.FilePedestal or PropKind.PartsCabinet
            or PropKind.MedicineCabinet or PropKind.Fridge or PropKind.Dishwasher or PropKind.MedFridge or PropKind.MorgueCooler or PropKind.MorgueCoolerSmall or PropKind.LabFreezer or PropKind.DrugDispenser;

        /// <summary>Seconds to open or close a part.</summary>
        public const float OpenSeconds = 0.35f;
        /// <summary>How far a drawer comes out at most, metres (nearly all of its tray: at 0.32 a wide item lay half under the top).</summary>
        public const float DrawerTravel = 0.38f;
        /// <summary>
        /// How far a door swings, degrees: square to the front. Past it (it was 105°) the leaf leaned across the next
        /// compartment and hid what stood in it from anyone not right in front.
        /// </summary>
        public const float DoorAngle = 90f;

        /// <summary>How far a searched, empty drawer stays out once another of its column is opened, metres: seen at a glance, in nobody's way.</summary>
        public const float AjarGap = 0.07f;

        /// <summary>
        /// How much of its travel a drawer comes out (0…1) when <paramref name="open"/> drawers of its column are out at once —
        /// knocked open with one blow; by hand one is out at a time —, <paramref name="under"/> of them under it: the lowest all
        /// the way, each over it a step less, so one looks down into every one of them.
        /// </summary>
        public static float Stair(int under, int open) => open < 2 ? 1f : 1f - StairMost * under / (open - 1);

        /// <summary>The top drawer of such a stair stays in by this share of its travel.</summary>
        const float StairMost = 0.6f;

        /// <summary>
        /// How far open a part knocked open is (0 shut … 1), <paramref name="t"/> (0…1) of its time gone: flung open, it is out
        /// by <see cref="FlungBy"/>, springs back off its stop a little and comes to rest.
        /// </summary>
        public static float Flung(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < FlungBy)
            {
                float left = 1f - t / FlungBy;
                return 1f - left * left;
            }
            return 1f - SpringsBack * Mathf.Sin(Mathf.PI * (t - FlungBy) / (1f - FlungBy));
        }

        /// <summary>A part knocked open is out by this share of its time; it springs back by this share of its way.</summary>
        public const float FlungBy = 0.6f;
        const float SpringsBack = 0.09f;

        /// <summary>
        /// How far out a drawer is (pure): <paramref name="open"/> of its travel (0 shut … 1 open), but no further in than
        /// <paramref name="ajar"/> of <see cref="AjarGap"/> (0 … 1: left ajar) — pushed back, it slides in and stops there.
        /// </summary>
        public static float Slide(float open, float ajar, float travel) => Mathf.Max(open * travel, ajar * Mathf.Min(AjarGap, travel));

        /// <summary>How far the drawers of a piece this deep inside come out: <see cref="DrawerTravel"/>, their back staying in the carcass.</summary>
        public static float Travel(float depth) => Mathf.Min(DrawerTravel, Mathf.Max(0.1f, depth - 0.04f));

        /// <summary>The eyes of a standing player over the floor (PlayerMotor), metres.</summary>
        public const float EyeHeight = 1.6f;
        /// <summary>A front taller than this is no drawer's (a dishwasher's pull-out, a deep bin): its floor stays where the model has it.</summary>
        public const float TallFront = 0.5f;
        /// <summary>The least depth of a drawer under its front's top, metres.</summary>
        public const float ShallowDrawer = 0.12f;
        /// <summary>
        /// How deep under its front's top a drawer's floor may lie for every metre the eyes are over that top: looking
        /// down over the front from a step away, this much of the floor behind it is hidden for each such metre.
        /// </summary>
        public const float SightDrop = 0.4f;

        /// <summary>
        /// The height of a drawer's floor (world), where its loot lies: the model's own bottom in a low drawer; in a high
        /// one — its front's top near the eyes — a floor close under that top (the builder puts a board there:
        /// AssetBuilder.Opening), or the tall front hid everything on the bottom from a standing player.
        /// </summary>
        public static float DrawerFloor(Bounds part, float floorY)
        {
            float bottom = part.min.y + 0.03f;
            if (part.size.y > TallFront) return bottom;
            float drop = Mathf.Max(ShallowDrawer, SightDrop * (EyeHeight - (part.max.y - floorY)));
            return Mathf.Max(bottom, part.max.y - drop);
        }

        /// <summary>How much narrower a drawer's tray is inside than its front, metres.</summary>
        public const float TraySides = 0.07f;

        /// <summary>The height inside a drawer, metres: from its floor to a finger under its front's top (what is taller keeps it from shutting).</summary>
        public static float DrawerRoom(Bounds part, float floorY) => part.max.y - DrawerFloor(part, floorY) - 0.02f;

        /// <summary>Two drawers of one column: one over the other (they overlap across by over half the narrower one).</summary>
        public static bool SameColumn(Bounds a, Bounds b, Vector3 right)
        {
            right.y = 0f;
            right.Normalize();
            float ca = Vector3.Dot(a.center, right), cb = Vector3.Dot(b.center, right);
            float ha = Mathf.Abs(Vector3.Dot(a.extents, Abs(right))), hb = Mathf.Abs(Vector3.Dot(b.extents, Abs(right)));
            float overlap = Mathf.Min(ca + ha, cb + hb) - Mathf.Max(ca - ha, cb - hb);
            return overlap > Mathf.Min(ha, hb);
        }

        /// <summary>
        /// The hinge of a door: the front edge on its left (looking at the furniture from the front, <paramref name="forward"/>
        /// pointing at the viewer) — or on its right for the right leaf of a pair — from the door's world bounds.
        /// </summary>
        public static Vector3 Hinge(Bounds door, Vector3 right, Vector3 forward, bool rightHinge = false)
        {
            right.y = 0; forward.y = 0;
            right.Normalize(); forward.Normalize();
            float halfW = Mathf.Abs(Vector3.Dot(door.extents, Abs(right)));
            float halfD = Mathf.Abs(Vector3.Dot(door.extents, Abs(forward)));
            return door.center + right * (rightHinge ? halfW : -halfW) + forward * halfD;
        }

        /// <summary>
        /// Which doors are the right leaves of pairs (pure): doors at the same height (overlapping over half the shorter one)
        /// form a row; in a row read left to right, every second door of a pair of neighbours (nearly touching) is hinged on
        /// its right, so a two-door cupboard opens from the middle. A lone door, or the odd one out, keeps its hinge left.
        /// </summary>
        public static bool[] RightHinged(IReadOnlyList<Bounds> doors, Vector3 right)
        {
            right.y = 0f;
            right.Normalize();
            var result = new bool[doors.Count];
            var used = new bool[doors.Count];
            for (int i = 0; i < doors.Count; i++)
            {
                if (used[i]) continue;
                var row = new List<int>();
                for (int j = 0; j < doors.Count; j++)
                {
                    float overlap = Mathf.Min(doors[i].max.y, doors[j].max.y) - Mathf.Max(doors[i].min.y, doors[j].min.y);
                    if (!used[j] && overlap > 0.5f * Mathf.Min(doors[i].size.y, doors[j].size.y)) { row.Add(j); used[j] = true; }
                }
                row.Sort((a, b) => Vector3.Dot(doors[a].center, right).CompareTo(Vector3.Dot(doors[b].center, right)));
                for (int k = 0; k + 1 < row.Count; k += 2)
                {
                    var a = doors[row[k]];
                    var b = doors[row[k + 1]];
                    float aRight = Vector3.Dot(a.center, right) + Mathf.Abs(Vector3.Dot(a.extents, Abs(right)));
                    float bLeft = Vector3.Dot(b.center, right) - Mathf.Abs(Vector3.Dot(b.extents, Abs(right)));
                    if (bLeft - aRight < 0.06f) result[row[k + 1]] = true; // neighbours: a pair opening from the middle
                }
            }
            return result;
        }

        /// <summary>Size of one cell of a loot item, metres.</summary>
        public const float ItemCell = 0.22f;

        /// <summary>
        /// An item of this model size fits behind a part (pure): lying in a drawer — its length across the drawer's width,
        /// its width front to back, its thickness under the front's top (the drawer shuts over it); on end behind a door — its
        /// length up the door's height, its width across the door, its thickness within the compartment's depth.
        /// </summary>
        public static bool Fits(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            float width = Mathf.Abs(part.size.x * right.x) + Mathf.Abs(part.size.z * right.z);
            float along = Mathf.Max(size.x, size.z), across = Mathf.Min(size.x, size.z);
            if (drawer) return along <= width - TraySides && across <= Mathf.Min(depth, Travel(depth) + 0.06f) && size.y <= DrawerRoom(part, floorY);
            return along <= part.size.y - 0.04f && across <= width - 0.02f && size.y <= depth;
        }

        /// <summary>
        /// How an item of this size (x its length, y its thickness, z its width: <see cref="ItemCatalog.ModelSize"/>) is put
        /// behind a part so it fits (pure). In a drawer it lies flat, its long side along the drawer's width. In a locker it
        /// stands on end: the long side up, the short side across the width, the thickness front to back;
        /// <paramref name="depth"/> is the compartment's depth behind a door (the item stands on the compartment's floor,
        /// at the bottom of the door, in its middle); in a drawer it lies on the drawer's floor (<see cref="DrawerFloor"/>,
        /// <paramref name="floorY"/>: the floor the furniture stands on).
        /// </summary>
        public static (Vector3 pos, Quaternion rot) LootPose(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            forward.y = 0;
            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            bool alongX = size.x >= size.z;                     // the long side is the model's X (else its Z)
            float along = Mathf.Max(size.x, size.z);
            float thickness = size.y;
            if (drawer)
            {
                var c = part.center + forward * Travel(depth);
                var rot = alongX ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.LookRotation(right, Vector3.up);
                return (new Vector3(c.x, DrawerFloor(part, floorY) + 0.01f, c.z), rot);
            }
            // a locker: the long side up; the model's Y (its thickness) points to the front or the back
            var stand = alongX ? Quaternion.LookRotation(right, forward) : Quaternion.LookRotation(Vector3.up, -forward);
            var thick = stand * Vector3.up;
            var mid = part.center - forward * (depth / 2f + 0.01f);
            var pos = new Vector3(mid.x, part.min.y + 0.01f + along / 2f, mid.z) - thick * (thickness / 2f);
            return (pos, stand);
        }

        /// <summary>
        /// Where a thing hidden behind a part begins to fly when the part is knocked open (pure): turned and as high as it lies
        /// behind it (<see cref="LootPose"/>), but just before the part's front — from farther in it would hit the drawer's
        /// own front, or the compartment's sides.
        /// </summary>
        public static (Vector3 pos, Quaternion rot) ThrownFrom(Vector3 size, Bounds part, Vector3 forward, float depth, bool drawer, float floorY = 0f)
        {
            var (pos, rot) = LootPose(size, part, forward, depth, drawer, floorY);
            forward.y = 0;
            forward.Normalize();
            var middle = pos + rot * Vector3.up * (size.y / 2f);
            float half = (drawer ? Mathf.Min(size.x, size.z) : size.y) / 2f;
            float front = Vector3.Dot(part.center, forward) + Vector3.Dot(part.extents, Abs(forward));
            return (pos + forward * (front + ThrownGap + half - Vector3.Dot(middle, forward)), rot);
        }

        /// <summary>Room between a front and what begins to fly before it, metres.</summary>
        const float ThrownGap = 0.03f;

        /// <summary>
        /// Where loot hidden behind a part appears: in a drawer — on its bottom where it is pulled out to; in a locker — on
        /// the floor of the compartment behind the door.
        /// </summary>
        public static Vector3 LootSpot(Bounds part, Vector3 forward, float floorY, bool drawer, float travel = DrawerTravel)
        {
            forward.y = 0;
            forward.Normalize();
            if (drawer)
            {
                var c = part.center + forward * (travel * 0.85f);
                return new Vector3(c.x, DrawerFloor(part, floorY) + 0.05f, c.z);
            }
            var back = part.center - forward * 0.22f;
            return new Vector3(back.x, floorY + 0.14f, back.z);
        }

        /// <summary>
        /// Should this loot item hide in furniture, and behind which part: with <paramref name="chance"/>, a random free part
        /// (one item per part) is taken out of <paramref name="free"/> and returned; otherwise (or with none free) −1.
        /// With <paramref name="pieceOf"/> (the piece of furniture a part belongs to) a piece is drawn first, those with
        /// nothing in them yet (<paramref name="holding"/>) before the others: the loot is spread over as many pieces as it
        /// can be, and a cart of six drawers draws no more of it than a cupboard of one door.
        /// </summary>
        public static int Hide(List<int> free, System.Random rng, float chance, System.Func<int, bool> fits = null,
            System.Func<int, int> pieceOf = null, HashSet<int> holding = null)
        {
            if (free.Count == 0 || rng.NextDouble() >= chance) return -1;
            var ok = fits == null ? free : free.FindAll(k => fits(k));
            if (ok.Count == 0) return -1;
            if (pieceOf != null)
            {
                var pieces = new List<int>(); // (in the order of the parts: the same draw on every run)
                foreach (int k in ok) if (pieces.Count == 0 || pieces[pieces.Count - 1] != pieceOf(k)) pieces.Add(pieceOf(k));
                var bare = holding == null ? pieces : pieces.FindAll(p => !holding.Contains(p));
                if (bare.Count == 0) bare = pieces;
                int piece = bare[rng.Next(bare.Count)];
                holding?.Add(piece);
                ok = ok.FindAll(k => pieceOf(k) == piece);
            }
            int key = ok[rng.Next(ok.Count)];
            free.Remove(key);
            return key;
        }

        /// <summary>
        /// The chance for the next of <paramref name="left"/> things not placed yet to hide, so that <paramref name="want"/> of
        /// all of them end up hidden, <paramref name="hidden"/> being so already: a house's share is the same every time, and
        /// things too big for any part are made up for by the ones after them.
        /// </summary>
        public static float HideChance(int want, int hidden, int left) => left <= 0 ? 0f : Mathf.Clamp01((want - hidden) / (float)left);

        public static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A part named <c>&lt;Role&gt;Door{k}</c> (not the door itself, <c>BodyDoor{k}</c>) belongs to door k.</summary>
        public static bool Follows(string name, string what, out int k)
        {
            k = -1;
            int at = name.IndexOf(what, System.StringComparison.Ordinal);
            if (at <= 0 || name.StartsWith("Body" + what)) return false;
            return int.TryParse(name.Substring(at + what.Length), out k);
        }
    }
}
