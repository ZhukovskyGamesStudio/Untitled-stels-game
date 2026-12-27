using System.Collections.Generic;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// An office chair (on the prefabs Props/Chair and OperatorChair). Where it stands before a console with a keyboard
    /// (<see cref="ConsoleSeats"/>) it rolls: whoever sits down on it to type rolls up to the desk with it, and it rolls back
    /// when they get up — every peer by where the sitter's body is. Anywhere else it is furniture like the rest.
    /// </summary>
    public class DeskChair : MonoBehaviour
    {
        static readonly List<DeskChair> s_AtConsoles = new();
        /// <summary>The chairs that stand at a console.</summary>
        internal static readonly Registry<DeskChair> AtConsoles = new(s_AtConsoles);

        [Tooltip("The top of its seat under a sitter, over the floor, metres (the foam gives a little).")]
        [SerializeField] internal float SeatTop = 0.5f;

        /// <summary>The console it belongs to (its index in <see cref="LevelLayout.Props"/>); −1 — none: it never moves.</summary>
        public int Console { get; private set; } = -1;

        Vector3 m_Home, m_Up;
        Quaternion m_HomeTurn, m_UpTurn;
        SpringPart m_Rolls;

        /// <summary>It stands before that console: from here on it rolls (the level's builder, once it is in its place).</summary>
        internal void StandAt(int console, in PropPlacement desk)
        {
            Console = console;
            m_Home = transform.position;
            m_HomeTurn = transform.rotation;
            m_Up = ConsoleSeats.UpTo(desk);
            m_UpTurn = Quaternion.Euler(0f, desk.RotationY + 180f, 0f);
            if (isActiveAndEnabled && !s_AtConsoles.Contains(this)) s_AtConsoles.Add(this);
        }

        /// <summary>The console's chair, or null.</summary>
        public static DeskChair Of(int console)
        {
            foreach (var chair in s_AtConsoles)
                if (chair.Console == console) return chair;
            return null;
        }

        /// <summary>Where one sits on it (over the floor under it): as it stands, and drawn up to the desk.</summary>
        public Vector3 Seat => SeatOn(m_Home, m_HomeTurn);
        public Vector3 SeatUp => SeatOn(m_Up, m_UpTurn);

        /// <summary>The way its sitter faces: to the desk.</summary>
        public Quaternion Facing => m_UpTurn;

        static Vector3 SeatOn(Vector3 at, Quaternion turn) => at - turn * Vector3.forward * ConsoleSeats.SitterBack;

        /// <summary>A person sits on it this frame, their body there: it is under them, as far up to the desk as they are.</summary>
        internal void Carry(Vector3 body)
        {
            var way = SeatUp - Seat;
            way.y = 0f;
            float up = way.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(body - Seat, way) / way.sqrMagnitude) : 1f;
            (m_Rolls ??= new SpringPart(this, Roll, DeskSeatRules.RollTime)).Hold(up);
        }

        void Roll(float up)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(m_Home, m_Up, up), Quaternion.Slerp(m_HomeTurn, m_UpTurn, up));
            ShadowRests.StirParts(this);
        }

        void OnEnable()
        {
            if (Console >= 0 && !s_AtConsoles.Contains(this)) s_AtConsoles.Add(this);
        }

        void OnDisable()
        {
            s_AtConsoles.Remove(this);
            m_Rolls?.Stop();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_AtConsoles.Clear();
    }
}
