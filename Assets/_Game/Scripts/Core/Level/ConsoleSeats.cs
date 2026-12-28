using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The chairs that stand before the terminals' consoles (pure, tested): which chair belongs to which console, and where
    /// it is drawn up for its sitter to reach the keyboard. The furnisher leaves a chair out from its desk, as one leaves it
    /// on getting up; whoever works at the console sits down on it and rolls up to the keys (<see cref="DeskSeatRules"/>).
    /// </summary>
    public static class ConsoleSeats
    {
        /// <summary>A chair drawn up to the keyboard: its middle this far before the console's, metres (its sitter's knees under the desk, their belly clear of its edge whatever they wear, all the monitors in their sight).</summary>
        public const float DrawnUp = 0.64f;

        /// <summary>The sitter's middle is this far behind the chair's own, towards its backrest, metres.</summary>
        public const float SitterBack = 0.05f;

        /// <summary>How far to a side of the console, and how near and far before it, a chair may stand to be its own, metres; how far turned off it, degrees.</summary>
        const float Aside = 0.95f, Nearest = 0.4f, Farthest = 1.3f, Turned = 40f;

        /// <summary>The kinds of chair one sits down on to type.</summary>
        static bool IsChair(PropKind kind) => kind is PropKind.Chair or PropKind.OperatorChair;

        /// <summary>The chair (its index in <see cref="LevelLayout.Props"/>) that belongs to a console (its index there too): the nearest one before it that faces it; −1 — none.</summary>
        public static int ChairAt(LevelLayout l, int console)
        {
            int best = -1;
            float least = float.PositiveInfinity;
            var desk = l.Props[console];
            for (int i = 0; i < l.Props.Count; i++)
            {
                if (!IsChair(l.Props[i].Kind) || !Before(desk, l.Props[i], out float far) || far >= least) continue;
                least = far;
                best = i;
            }
            return best;
        }

        /// <summary>The console with a keyboard this chair belongs to; −1 — none (a chair at a plain desk).</summary>
        public static int ConsoleOf(LevelLayout l, int chair)
        {
            if (!IsChair(l.Props[chair].Kind)) return -1;
            foreach (var (prop, kind) in l.Terminals)
                if (TerminalRules.HasKeys(kind, l.KioskTerminals.Contains(prop)) && Before(l.Props[prop], l.Props[chair], out _) && ChairAt(l, prop) == chair) return prop;
            return -1;
        }

        /// <summary>Whether a chair stands before a desk, facing it; how far from where it is drawn up to.</summary>
        static bool Before(in PropPlacement desk, in PropPlacement chair, out float far)
        {
            var off = Quaternion.Euler(0f, -desk.RotationY, 0f) * (chair.Position - desk.Position);
            far = new Vector2(off.x, off.z - DrawnUp).magnitude;
            return Mathf.Abs(off.y) < 0.5f && Mathf.Abs(off.x) <= Aside && off.z >= Nearest && off.z <= Farthest
                && Mathf.Abs(Mathf.DeltaAngle(chair.RotationY, desk.RotationY + 180f)) <= Turned;
        }

        /// <summary>Where a console's chair stands drawn up to its keyboard: before the letters, which lie off the desk's middle — as far as the knees have room.</summary>
        public static Vector3 UpTo(in PropPlacement desk) => desk.Position + Quaternion.Euler(0f, desk.RotationY, 0f) * new Vector3(ToTheKeys, 0f, DrawnUp);

        /// <summary>How far off the desk's middle the chair is drawn up, to the side its keyboard lies on, metres (the letters' middle is 0.18 off it: LevelPrefabBuilder).</summary>
        internal const float ToTheKeys = 0.11f;
    }
}
