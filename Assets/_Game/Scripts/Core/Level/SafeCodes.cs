using System.Collections.Generic;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>A safe of the house that opens with a code typed on its keypad, and the note its code is written on.</summary>
    public struct CodeSafe
    {
        /// <summary>The safe: its index in <see cref="LevelLayout.Props"/>.</summary>
        public int Prop { get; init; }
        public CodeAlphabet Alphabet { get; init; }
        /// <summary>Its code (<see cref="CodeLock.RandomCode"/>).</summary>
        public int Code { get; init; }
        /// <summary>Where its note lies: a spot on a piece of furniture (a desk, a table, a shelf), never on the floor.</summary>
        public Vector3 Note { get; init; }
        /// <summary>The note's turn: its text reads from the front of the furniture it lies on.</summary>
        public float NoteYaw { get; init; }
    }

    /// <summary>
    /// Code safes (pure, from the house's seed): every dispensing machine of a pharmacy (<see cref="PropKind.DrugDispenser"/>) and some of the safes the furniture brought (<see cref="FeatureSettings.CodeSafeShare"/>)
    /// get a keypad instead of the dial — digits or letters — and a code of three symbols; for every one of them a note
    /// with that code lies somewhere in the house, on a desk, a table or a shelf (one of <see cref="LevelLayout.ItemSpots"/>,
    /// taken from the loot), never on the floor, preferably in another room than its safe and away from the other notes.
    /// Nothing says which note opens which safe. Two own streams: which safes and their codes, where the notes lie.
    /// </summary>
    public static class SafeCodes
    {
        /// <summary>A spot this high over its floor is on furniture, not on the floor, metres.</summary>
        public const float MinNoteHeight = 0.3f;
        /// <summary>Two notes this close are on the same desk: another spot is taken if there is one, metres.</summary>
        public const float NoteSpacing = 3f;
        /// <summary>How much a note is turned off square with its furniture, degrees either way.</summary>
        const float NoteSkew = 18f;

        /// <summary>The house's code safes and their notes (after the furniture and the extras; the notes' spots leave the loot's).</summary>
        public static void Plan(LevelLayout l, FeatureSettings s)
        {
            l.CodeSafes.Clear();
            l.CodeSafes.AddRange(Choose(l, s, l.ItemSpots));
        }

        /// <summary>
        /// Which safes take a code, their codes and their notes; each note's spot is taken out of <paramref name="spots"/>.
        /// Every code safe gets exactly one note; no two safes with the same keys share a code.
        /// </summary>
        public static List<CodeSafe> Choose(LevelLayout l, FeatureSettings s, List<Vector3> spots)
        {
            var result = new List<CodeSafe>();
            if (s == null) return result;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.CodeSafes, 0));
            var notes = new System.Random(LevelRandom.Mix(l.Seed, Salt.CodeNotes, 0));
            var used = new HashSet<(CodeAlphabet, int)>();
            for (int i = 0; i < l.Props.Count && s.CodeSafeShare > 0f; i++)
            {
                if (l.Props[i].Kind != PropKind.Safe) continue;
                // the same three draws for every safe, coded or not: one safe's choice never shifts another's
                bool coded = rng.NextDouble() < s.CodeSafeShare;
                var alphabet = rng.NextDouble() < s.LetterCodeShare ? CodeAlphabet.Letters : CodeAlphabet.Digits;
                int code = CodeLock.RandomCode(rng);
                if (!coded) continue;
                for (int k = 0; k < 64 && used.Contains((alphabet, code)); k++) code = CodeLock.RandomCode(rng);
                used.Add((alphabet, code));
                var spot = NoteSpot(l, l.Props[i].Position, spots, result, notes);
                result.Add(new CodeSafe { Prop = i, Alphabet = alphabet, Code = code, Note = spot, NoteYaw = NoteYaw(l, spot, notes) });
            }
            // the pharmacy's dispensing machines: always a keypad (they have no dial), from a stream of their own — the
            // safes' codes and notes stay what they were in a house without a pharmacy
            var drugs = new System.Random(LevelRandom.Mix(l.Seed, Salt.DrugCodes, 0));
            for (int i = 0; i < l.Props.Count; i++)
            {
                if (l.Props[i].Kind != PropKind.DrugDispenser) continue;
                var alphabet = drugs.NextDouble() < s.LetterCodeShare ? CodeAlphabet.Letters : CodeAlphabet.Digits;
                int code = CodeLock.RandomCode(drugs);
                for (int k = 0; k < 64 && used.Contains((alphabet, code)); k++) code = CodeLock.RandomCode(drugs);
                used.Add((alphabet, code));
                var spot = NoteSpot(l, l.Props[i].Position, spots, result, drugs);
                result.Add(new CodeSafe { Prop = i, Alphabet = alphabet, Code = code, Note = spot, NoteYaw = NoteYaw(l, spot, drugs) });
            }
            return result;
        }

        /// <summary>A spot that is on a piece of furniture, not on its floor.</summary>
        public static bool OffTheFloor(Vector3 spot) => spot.y - LevelLayout.FloorY(LevelLayout.FloorOf(spot.y)) >= MinNoteHeight;

        /// <summary>
        /// Where the note of safe <paramref name="safe"/> lies: one of <paramref name="spots"/> off the floor, outside the vault
        /// and the storage room (both stay shut till late), taken out of the list — in another room than the safe and away
        /// from the notes already placed, if such a spot is left; with no spot off the floor at all, on a room's floor.
        /// </summary>
        internal static Vector3 NoteSpot(LevelLayout l, Vector3 from, List<Vector3> spots, List<CodeSafe> placed, System.Random rng)
        {
            var safeRoom = l.RoomAt(from + Vector3.up * 0.3f);
            int best = int.MaxValue;
            var pick = new List<int>();
            for (int k = 0; k < spots.Count; k++)
            {
                var p = spots[k];
                if (!OffTheFloor(p)) continue;
                var room = l.RoomAt(p + Vector3.up * 0.3f);
                if (room == null || room.Id == l.VaultRoom || room.Id == l.StorageRoom || room.Id == l.SealedRoom) continue;
                int score = 0;
                if (safeRoom != null && room.Id == safeRoom.Id) score += 2; // (not a hint lying next to its safe)
                foreach (var c in placed)
                    if ((c.Note - p).sqrMagnitude < NoteSpacing * NoteSpacing) { score += 1; break; }
                if (score < best) { best = score; pick.Clear(); }
                if (score == best) pick.Add(k);
            }
            if (pick.Count > 0)
            {
                int k = pick[rng.Next(pick.Count)];
                var p = spots[k];
                spots.RemoveAt(k);
                return p;
            }
            // (no furniture to put it on at all: on the floor of a room that is open to the team)
            var rooms = new HashSet<int>();
            foreach (var r in l.Rooms)
                if (r.Id != l.VaultRoom && r.Id != l.StorageRoom && r.Id != l.HiddenRoom && r.Id != l.SealedRoom) rooms.Add(r.Id);
            var floor = LootPlanner.FloorSpots(l, rooms, 1, 0.6f);
            return floor.Count > 0 ? floor[0] : from + Vector3.up * 0.02f;
        }

        /// <summary>The note's turn: its text reads from the front of the furniture under it (its top away from the reader), a little askew.</summary>
        internal static float NoteYaw(LevelLayout l, Vector3 spot, System.Random rng)
        {
            float skew = (float)(rng.NextDouble() * 2.0 - 1.0) * NoteSkew;
            int under = PropUnder(l, spot);
            float front = under >= 0 ? l.Props[under].RotationY : rng.Next(4) * 90f;
            return Mathf.Repeat(front + 180f + skew, 360f);
        }

        /// <summary>
        /// The piece of furniture whose footprint holds the spot, −1 if none: the smallest such footprint (the desk, not the
        /// rug under it), a table or a rack before anything else.
        /// </summary>
        public static int PropUnder(LevelLayout l, Vector3 spot)
        {
            int found = -1;
            (int rank, float area) best = (int.MinValue, float.MaxValue);
            for (int i = 0; i < l.Props.Count; i++)
            {
                var p = l.Props[i];
                if (p.Position.y > spot.y || spot.y - p.Position.y > 2.5f) continue;
                var local = Quaternion.Inverse(Quaternion.Euler(0f, p.RotationY, 0f)) * (spot - p.Position);
                float scale = p.Scale > 0f ? p.Scale : 1f;
                var foot = PropFootprints.FootprintOf(p.Kind);
                if (!foot.Contains(new Vector2(local.x, local.z) / scale)) continue;
                int rank = HouseFeatures.OpenTops.Contains(p.Kind) || PropFootprints.Tall.Contains(p.Kind) ? 1 : 0;
                float area = foot.width * foot.height * scale * scale;
                if (rank > best.rank || (rank == best.rank && area < best.area)) { best = (rank, area); found = i; }
            }
            return found;
        }
    }
}
