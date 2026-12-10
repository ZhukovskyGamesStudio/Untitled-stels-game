using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>Tuning of the things that belong to a piece of furniture (LevelConfig → Loot): how often each piece has its own.</summary>
    [System.Serializable]
    public class DressingSettings
    {
        [Tooltip("Chance of a toilet cubicle to have a spare roll of paper on the duct over the cistern.")]
        [Range(0, 1)] [SerializeField] internal float ToiletPaperChance = 0.4f;
        [Tooltip("Chance of a waste bin to have a piece of junk in it.")]
        [Range(0, 1)] [SerializeField] internal float BinChance = 0.3f;
        [Tooltip("What lies in a waste bin (shape ids, one cell or a long one: it must fit in).")]
        [SerializeField] internal string[] BinJunk = { "applecore", "tape", "matches", "pills", "socks", "gloves", "tomatoes" };
        [Tooltip("Chance of each of a piece's own spots (PropSpots: where its model had a keyboard, a magazine, shoes…) to have the real thing on it.")]
        [Range(0, 1)] [SerializeField] internal float SpotChance = 0.15f;
        [Tooltip("At most this many of one piece's spots hold a real thing (three magazines on one shelf read as a pile of loot).")]
        [Min(0)] [SerializeField] internal int SpotsPerPiece = 1;
        [Tooltip("At most this many spots of one room hold a real thing.")]
        [Min(0)] [SerializeField] internal int SpotsPerRoom = 2;
        [Tooltip("At most this many of one kind of thing on the spots of one room (five computer mice in a computer room).")]
        [Min(0)] [SerializeField] internal int SameInRoom = 1;
        [Tooltip("At most this many spots of the whole house hold a real thing: they come on top of the house's loot.")]
        [Min(0)] [SerializeField] internal int SpotsPerHouse = 10;
        [Tooltip("Chance of each compartment of furniture that opens (a cupboard's door, a drawer) to hold dull grey filler (PropFiller: never loot, never in loot's way).")]
        [Range(0, 1)] public float FillerChance = 0.5f;
    }

    /// <summary>
    /// The things that belong to furniture (pure, unit tested): the pieces show no loose things of their own any more — a
    /// book baked onto a board, a keyboard on a desk, a roll of paper on its holder looked like things to take and were not —
    /// so now and then the real thing lies there instead: on the piece's own spots (<see cref="PropSpots"/>: where its model
    /// had them, a bookcase's boards), a spare roll on a toilet cubicle's duct, junk in a waste bin. Placed by the server
    /// with the loot (its own stream), on top of the house's loot.
    /// </summary>
    public static class PropDressing
    {
        public struct Thing
        {
            public Vector3 Position { get; init; }
            /// <summary>Degrees about up of its long side (the whole pose: <see cref="Rotation"/>).</summary>
            public float Yaw { get; init; }
            /// <summary>Its pose in the world (upright on a bookcase's board, leaning in a magazine rack, flat elsewhere).</summary>
            public Quaternion Rotation { get; init; }
            public byte Shape { get; init; }
            /// <summary>The piece it lies with (index in <see cref="LevelLayout.Props"/>) and its spot there (−1: not a spot).</summary>
            public int Prop { get; init; }
            public int Spot { get; init; }
        }

        /// <summary>The top of a toilet cubicle's duct over the cistern, and its middle front to back (the model's +Z is the door: the duct is at the back).</summary>
        public const float DuctTop = 1.115f, DuctZ = -0.64f;
        /// <summary>How high over a waste bin's floor its junk is let go (it falls to the bottom).</summary>
        public const float BinDrop = 0.25f;

        /// <summary>The stream the house's dressing draws from (the server lays it, every peer works out which spots hold a real thing).</summary>
        public static System.Random Stream(LevelLayout l) => new(LevelRandom.Mix(l.Seed, (int)RandomChannel.Dressing, 0));

        /// <summary>
        /// What lies with the furniture of this house (in the order of its props; the same for the same seed).
        /// <paramref name="spotsOf"/>: a kind's own spots (its prefab's <see cref="PropSpots.Set"/>), or none.
        /// </summary>
        public static List<Thing> Plan(LevelLayout l, System.Random rng, DressingSettings s = null, System.Func<PropKind, SpotSet> spotsOf = null)
        {
            s ??= new DressingSettings();
            var junk = new List<byte>();
            foreach (var id in s.BinJunk ?? new string[0])
            {
                int i = System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == id);
                if (i >= 0) junk.Add((byte)i);
            }
            var result = new List<Thing>();
            // (caps on the furniture's own spots: since the decor of the pieces became spots, the same thing repeated far
            // too often — three magazines on a shelf, five mice in a computer room; play of P46, 2026-12-05)
            var inRoom = new Dictionary<int, int>();
            var sameInRoom = new Dictionary<(int room, int shape), int>();
            int inHouse = 0;
            for (int pi = 0; pi < l.Props.Count; pi++)
            {
                var p = l.Props[pi];
                var rot = Quaternion.Euler(0f, p.RotationY, 0f);
                float scale = p.Scale > 0f ? p.Scale : 1f;
                Vector3 At(Vector3 local) => p.Position + rot * (local * scale);
                var spots = spotsOf?.Invoke(p.Kind);
                int onPiece = 0, room = spots != null ? l.RoomAt(p.Position + Vector3.up * 0.3f)?.Id ?? -1 : -1;
                if (spots != null)
                    for (int k = 0; k < spots.Items.Length && k < spots.Points.Length; k++)
                    {
                        if (rng.NextDouble() >= s.SpotChance) continue;
                        int shape = System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == spots.Items[k]);
                        if (shape < 0) continue;
                        inRoom.TryGetValue(room, out int roomCount);
                        sameInRoom.TryGetValue((room, shape), out int sameCount);
                        if (!Allowed(onPiece, roomCount, sameCount, inHouse, s)) continue;
                        onPiece++;
                        inRoom[room] = roomCount + 1;
                        sameInRoom[(room, shape)] = sameCount + 1;
                        inHouse++;
                        float yaw = k < spots.Yaws.Length ? spots.Yaws[k] : 0f;
                        var pose = spots.PoseOf(k);
                        // (the same roll as ever: a book standing among books or a magazine in its slot barely turns)
                        float turn = rng.Range(-6f, 6f) * (pose == SpotPose.Flat ? 1f : 0.25f);
                        var (local, offset) = Pose(pose, spots.TiltOf(k), yaw + turn, ItemCatalog.ModelSize(shape));
                        float lift = pose == SpotPose.Flat ? 0.02f : 0.004f;
                        result.Add(new Thing { Position = At(spots.Points[k] + offset + Vector3.up * lift), Yaw = p.RotationY + yaw + turn, Rotation = rot * local,
                                               Shape = (byte)shape, Prop = pi, Spot = k });
                    }
                switch (p.Kind)
                {
                    case PropKind.ToiletStall when rng.NextDouble() < s.ToiletPaperChance:
                    {
                        var at = At(new Vector3(rng.Range(-0.3f, 0.3f), DuctTop + 0.02f, DuctZ));
                        float yaw = p.RotationY + rng.Range(0f, 360f);
                        result.Add(new Thing { Position = at, Yaw = yaw, Rotation = Quaternion.Euler(0f, yaw, 0f), Shape = ToiletPaper, Prop = pi, Spot = -1 });
                        break;
                    }
                    case PropKind.TrashBin when junk.Count > 0 && rng.NextDouble() < s.BinChance:
                    {
                        var at = At(new Vector3(0f, BinDrop, 0f));
                        float yaw = rng.Range(0f, 360f);
                        result.Add(new Thing { Position = at, Yaw = yaw, Rotation = Quaternion.Euler(0f, yaw, 0f), Shape = junk[rng.Next(junk.Count)], Prop = pi, Spot = -1 });
                        break;
                    }
                }
            }
            return result;
        }

        /// <summary>Whether one more spot may hold a real thing (pure): under every cap of <paramref name="s"/>.</summary>
        public static bool Allowed(int onPiece, int inRoom, int sameInRoom, int inHouse, DressingSettings s) =>
            onPiece < s.SpotsPerPiece && inRoom < s.SpotsPerRoom && sameInRoom < s.SameInRoom && inHouse < s.SpotsPerHouse;

        /// <summary>
        /// How an item rests on a spot, in the piece's frame: its turn (<paramref name="yaw"/> about up, then the pose) and
        /// the step from the spot's point (the middle of the bottom of what lies there) to the item's pivot, so the turned
        /// model's lowest point is on the spot and it is centred over it (<paramref name="size"/>: the model as
        /// <see cref="ItemCatalog.ModelSize"/> gives it — lying along X, centred, resting on y = 0).
        /// </summary>
        public static (Quaternion rotation, Vector3 offset) Pose(SpotPose pose, float tilt, float yaw, Vector3 size)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f) * Stance(pose, tilt);
            var box = Turned(rotation, size);
            return (rotation, new Vector3(-box.center.x, -box.min.y, -box.center.z));
        }

        /// <summary>
        /// The pose itself, before the spot's yaw: flat — as the model lies; upright — the top (the model's +X) up, the
        /// spine (+Z) to the front, the thickness (+Y) along the board; leaning — the cover (+Y) to the front, the top (+X)
        /// up, the spine (+Z) to the side, tipped back by <paramref name="tilt"/>°.
        /// </summary>
        public static Quaternion Stance(SpotPose pose, float tilt) => pose switch
        {
            SpotPose.Upright => Quaternion.Euler(0f, 0f, 90f),
            SpotPose.Leaning => Quaternion.Euler(-tilt, 0f, 0f) * Quaternion.LookRotation(Vector3.right, Vector3.forward),
            _ => Quaternion.identity,
        };

        /// <summary>The bounds of an item's model box (x and z centred, y from 0) turned by <paramref name="rotation"/>.</summary>
        public static Bounds Turned(Quaternion rotation, Vector3 size)
        {
            var b = new Bounds(rotation * new Vector3(-size.x / 2f, 0f, -size.z / 2f), Vector3.zero);
            for (int k = 1; k < 8; k++)
                b.Encapsulate(rotation * new Vector3((k & 1) == 0 ? -size.x / 2f : size.x / 2f, (k & 2) == 0 ? 0f : size.y, (k & 4) == 0 ? -size.z / 2f : size.z / 2f));
            return b;
        }

        /// <summary>Which spots of which pieces hold a real thing (by piece index): the spots' grey stand-ins step aside there (<see cref="Level.PropFiller"/>).</summary>
        public static Dictionary<int, HashSet<int>> Dressed(List<Thing> things)
        {
            var map = new Dictionary<int, HashSet<int>>();
            foreach (var t in things)
            {
                if (t.Spot < 0) continue;
                if (!map.TryGetValue(t.Prop, out var set)) map[t.Prop] = set = new HashSet<int>();
                set.Add(t.Spot);
            }
            return map;
        }

        static byte s_Paper = 255;

        /// <summary>The roll of toilet paper (junk).</summary>
        public static byte ToiletPaper
        {
            get
            {
                if (s_Paper == 255) s_Paper = (byte)System.Array.FindIndex(ItemCatalog.Shapes, x => x.Id == "toiletpaper");
                return s_Paper;
            }
        }
    }
}
