using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Something in the world a player uses with E — press, or hold for <see cref="HoldTime"/>: a crate to search, the
    /// med table, the workbench, a key lock, the sewer gate's lever, a seat of the car, its engine hopper. Built on every
    /// peer (with the level, the sewer or the car); <see cref="Index"/> tells the server which one. The player finds the
    /// one under the crosshair (<see cref="ReachSearch"/>), the HUD shows <see cref="Prompt"/>, the request goes through
    /// <see cref="IPlayerLink.SendUse"/> and the server checks it again.
    /// </summary>
    public abstract class Interactable : MonoBehaviour, IReachTarget
    {
        static readonly List<Interactable> s_All = new();
        public static readonly Registry<Interactable> All = new(s_All);

        static readonly Numbered<Interactable>[] s_ByKind = NewNumbers();

        static Numbered<Interactable>[] NewNumbers()
        {
            var all = new Numbered<Interactable>[System.Enum.GetValues(typeof(UseKind)).Length];
            for (int i = 0; i < all.Length; i++) all[i] = new Numbered<Interactable>();
            return all;
        }

        /// <summary>The usable thing of this kind with this index in the house, or null.</summary>
        public static Interactable Find(UseKind kind, int index) => (int)kind < s_ByKind.Length ? s_ByKind[(int)kind].Of(index) : null;

        public abstract UseKind Kind { get; }
        /// <summary>Which one of its kind (prop index in the layout, door index, seat number…); -1 = not set up yet.</summary>
        public int Index
        {
            get => m_Index;
            protected set
            {
                if (value == m_Index) return;
                s_ByKind[(int)Kind].Drop(m_Index, this);
                m_Index = value;
                if (isActiveAndEnabled) s_ByKind[(int)Kind].Put(m_Index, this);
            }
        }
        int m_Index = -1;
        /// <summary>Seconds E is held to use it (0 = a press).</summary>
        public virtual float HoldTime => 0f;
        /// <summary>Horizontal reach from the player, metres.</summary>
        public virtual float Reach => 1.8f;
        /// <summary>Where the hands go (a clear line from the player's hands to here is needed).</summary>
        public virtual Vector3 Point => transform.position + Vector3.up * 0.8f;
        /// <summary>How close to <see cref="Point"/> the crosshair must pass for the player to be looking at it, metres.</summary>
        public virtual float AimRadius => 0.45f;
        /// <summary>The span the crosshair must pass near (its point, unless the thing is bigger than that).</summary>
        protected virtual (Vector3 from, Vector3 to, float radius) Span { get { var p = Point; return (p, p, AimRadius); } }
        [Tooltip("The zone of that span the look from the eyes meets (put here by the asset builder).")]
        [SerializeField] internal AimShape AimZone;

        /// <summary>Its zone over its span as it is now: once set up, and by itself whenever the span changes otherwise than by riding along.</summary>
        internal void FitAim()
        {
            if (AimZone != null) AimZone.Fit(Span);
        }
        /// <summary>Colliders under this do not stand between the hands and <see cref="Point"/> (the thing's own body: a car's cab).</summary>
        public virtual Transform ReachRoot => transform;

        /// <summary>The hint for this player, and whether pressing E does something now.</summary>
        public abstract string Prompt(PlayerController player, out bool available);

        /// <summary>Taken by E at all just now (an open vent grate is climbed through, not used).</summary>
        public virtual bool Usable(PlayerController player) => true;

        /// <summary>Within the hands of one sitting in the car, or of one who is not: a car's door handle only from a seat, its seats and the teleport's buttons from both, everything else not from a seat.</summary>
        public virtual bool WorksFrom(bool seat) => !seat;

        public void Configure(int index)
        {
            Index = index;
            FitAim();
            OnConfigured();
        }

        protected virtual void OnConfigured() { }

        protected virtual void OnEnable()
        {
            s_All.Add(this);
            s_ByKind[(int)Kind].Put(m_Index, this);
        }

        protected virtual void OnDisable()
        {
            s_All.Remove(this);
            s_ByKind[(int)Kind].Drop(m_Index, this);
        }

        bool IReachTarget.CanReach(Vector3 player) => Index >= 0 && isActiveAndEnabled;
        Vector3 IReachTarget.ReachPoint => Point;
        float IReachTarget.MaxReach => Reach;
        (Vector3, Vector3, float) IReachTarget.AimSpan => Span;
        Vector3? IReachTarget.HandsTo => Point;
        Transform IReachTarget.ReachRoot => ReachRoot;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            foreach (var kind in s_ByKind) kind.Clear();
        }
    }
}
