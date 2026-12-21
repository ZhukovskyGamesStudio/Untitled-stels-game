using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A ladder up a shaft into the house (prefab Level/ShaftLadder at the basement's foot, the passage's end in the sewer
    /// under the exit hatch, the conspiracy room's hatch; the lid's prefab has one at its top, unused), or a fire ladder up a
    /// hospital's facade to a roof terrace (no lid, floor on one side of its top: <see cref="FloorSide"/>): a ladder like any other — walk into it (or step out over the open shaft from above) and you are
    /// on it; W climbs the way you look — looking up, up; looking down, down — and S the other way, Jump lets go
    /// (<see cref="PlayerController"/>, its ladder mode). Off at the bottom when
    /// you reach the floor, off at the top onto the lobby's floor when the lid is open (<see cref="ShaftHatch"/>; shut, your
    /// head stops against it — E on its handle opens it from the ladder too).
    /// </summary>
    public class ShaftLadder : MonoBehaviour
    {
        [Tooltip("The lobby's end of the ladder (else its foot in the basement): only the foot carries the ladder's data.")]
        [SerializeField] internal bool Top;

        /// <summary>The ladders set up now (their feet): the entry's shaft to the basement, the exit's to the passage in the sewer, the sealed room's, the fire ladders.</summary>
        public static readonly System.Collections.Generic.List<ShaftLadder> All = new();

        /// <summary>The ladder whose column a body at <paramref name="feet"/> is on (within reach of its rungs), or null.</summary>
        public static ShaftLadder At(Vector3 feet)
        {
            foreach (var l in All)
                if (l != null && l.InZone(feet)) return l;
            return null;
        }

        /// <summary>The ladder whose hole in the floor a body at <paramref name="feet"/> stands at (over it or on its rim), or null.</summary>
        public static ShaftLadder AtHole(Vector3 feet)
        {
            foreach (var l in All)
                if (l != null && LadderMath.AtHole(feet, l.Shaft, l.ShaftHalf)) return l;
            return null;
        }

        /// <summary>The key of the lid over its top (<see cref="OpenKeys"/>): off at the top only through it open (<see cref="NoLid"/>: none, a fire ladder's).</summary>
        public int LidKey { get; private set; } = OpenKeys.Shaft;

        /// <summary>A ladder with no lid over its top (a fire ladder up the facade): always open.</summary>
        public const int NoLid = -1;

        /// <summary>The way to the floor from its top, flat unit (a fire ladder's: onto the terrace), or zero: floor all round its hole.</summary>
        public Vector3 FloorSide { get; private set; }

        /// <summary>Its top is open: no lid, or the lid open.</summary>
        public bool Open => LidKey == NoLid || World.IsOpened(LidKey);

        /// <summary>Where a climber is held (x, z) and how far up it goes: from the basement's road to the lobby's floor.</summary>
        public Vector3 Column { get; private set; }
        public float Bottom { get; private set; }
        public float TopY { get; private set; }
        /// <summary>Where a climber steps off in the lobby.</summary>
        public Vector3 TopExit { get; private set; }
        /// <summary>The way a climber faces: to the ladder (flat, unit).</summary>
        public Vector3 Facing { get; private set; }
        /// <summary>A point on the rungs' line (at the ladder's bottom): <see cref="LadderMath.ColumnToRungs"/> past the column.</summary>
        public Vector3 Rungs => Column + Facing * LadderMath.ColumnToRungs;
        /// <summary>The height of the ladder's rung zero: its rungs are 0.3 m apart from there (a climber's hands and feet go on them).</summary>
        public float RungZero => Bottom - LadderMath.RungZeroUnder;
        /// <summary>The shaft's hole in the lobby's floor: its middle (on the floor) and half its side.</summary>
        public Vector3 Shaft { get; private set; }
        public float ShaftHalf { get; private set; } = Basement.ShaftHalf;

        /// <summary>Sets it up from the climb (<see cref="Basement.ClimbPath"/>: foot, the ladder's bottom, its top, the lobby's floor) and the shaft's hole.</summary>
        public void Setup(Vector3[] path, Vector3 shaft, int lidKey, Vector3 floorSide = default)
        {
            if (Top || path == null || path.Length < 4) return;
            Shaft = shaft;
            LidKey = lidKey;
            FloorSide = floorSide;
            Column = path[1];
            Bottom = path[1].y;
            TopY = path[2].y;
            TopExit = path[3];
            var face = path[1] - path[0];
            face.y = 0f;
            Facing = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable() => All.Remove(this);

        /// <summary>A body at <paramref name="feet"/> is at the ladder: within reach of its rungs, or anywhere in the shaft's well.</summary>
        public bool InZone(Vector3 feet) => LadderMath.InZone(feet, Column, Shaft, ShaftHalf, Bottom, TopY);

        /// <summary>A body at <paramref name="feet"/> is in this shaft: on the ladder, in the well, or over the hole at the top.</summary>
        public bool Holds(Vector3 feet) => LadderMath.InShaft(feet, Column, Shaft, ShaftHalf, Bottom, TopY);

        /// <summary>
        /// Somebody is in the shaft under the lid of this key (any player, standing or knocked out): it may not be shut on
        /// them — E aimed into the open hole closed it on the team on the ladder (play of 2026-12-06).
        /// </summary>
        public static bool Busy(int lidKey)
        {
            foreach (var l in All)
            {
                if (l == null || l.LidKey != lidKey) continue;
                foreach (var p in Stealth.Player.PlayerController.All)
                    if (p != null && l.Holds(p.transform.position)) return true;
            }
            return false;
        }
    }
}
