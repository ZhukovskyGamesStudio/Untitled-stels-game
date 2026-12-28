using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A door's leaves as something to use: E opens it, E again shuts it (<see cref="AutoDoor.ToggleServer"/>). On every door
    /// but the vault's. Not while it is locked (its lock is worked at instead) nor when doors open by themselves.
    /// </summary>
    public class DoorHandle : DoorPart
    {
        [Tooltip("The zones on the leaves, riding with them: met while the door stands open (the empty doorway is not the door).")]
        [SerializeField] internal AimShape[] OnLeaves = System.Array.Empty<AimShape>();

        [Tooltip("What a hand takes: the main leaf's front (+Z) and back, then the second leaf's.")]
        [SerializeField] internal DoorBar[] Bars = System.Array.Empty<DoorBar>();

        public override UseKind Kind => UseKind.Door;
        public override float Reach => 2f;
        public override float AimRadius => 0.6f;
        public override Vector3 Point => transform.position + Vector3.up * 1.1f;

        /// <summary>Shut: anywhere on the leaves. (Open: on a leaf where it stands now, <see cref="OnLeaves"/>.)</summary>
        protected override (Vector3 from, Vector3 to, float radius) Span => (transform.position + Vector3.up * 0.3f, transform.position + Vector3.up * 2f, AimRadius);

        /// <summary>The zone on a leaf whose middle is at <paramref name="leaf"/> (the asset builder hangs it there).</summary>
        internal (Vector3 from, Vector3 to, float radius) SpanOn(Vector3 leaf) =>
            (new Vector3(leaf.x, transform.position.y + 0.4f, leaf.z), new Vector3(leaf.x, transform.position.y + 1.9f, leaf.z), 0.4f);

        public override string Prompt(PlayerController player, out bool available)
        {
            bool stands = OpenShare > 0.5f;
            available = !stands || !Door.Occupied(but: player); // (it does not shut on them; who shuts it steps out of its way: StepClear)
            return Loc.T(stands ? "use.door_shut" : "use.door_open");
        }

        public override float OpenShare => Door != null ? Door.OpenAmount : 0f;
        internal override int StandsAs => Door != null ? Door.SwungTo : 0;

        /// <summary>
        /// The bar nearest to the person on the face they stand at; the lever, or the palm on the leaf
        /// (<see cref="HandWorkRules.OnDoor"/>).
        /// </summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = Door != null ? DoorBar.Nearest(Bars, from) : -1;
            if (side < 0) return HandJob.None;
            if (Door.Swing == null) return HandJob.Shove; // (it slides: the palm on the panel leads it aside and back, from either face)
            bool shut = OpenShare <= 0.5f;
            // which way the handle goes when it is used: shut — out to +Z (a both-ways door: away from who comes); open — back to its frame
            var bar = Bars[side];
            var hinge = bar.On.parent;
            var goes = !shut ? hinge.parent.TransformPoint(hinge.localPosition + Vector3.Scale(hinge.localScale, bar.On.localPosition)) - bar.On.position
                : Door.BothWays ? -bar.Face : Door.transform.forward;
            return HandWorkRules.OnDoor(shut, Vector3.Dot(goes, bar.Face) < 0f, hurry, bar.Radius > 0f);
        }

        /// <summary>The palm goes on the leaf this far from the handle: towards the hinges (or a sliding panel's middle) and up, metres; <paramref name="handle"/>: the handle's place on its leaf.</summary>
        internal static Vector3 PalmOff(Vector3 handle) => new(handle.x < 0f ? 0.1f : -0.1f, 0.22f, 0f);

        public override HandPlace HandOn(HandJob job, int side)
        {
            if (side < 0 || side >= Bars.Length || Bars[side].On == null) return default;
            var bar = Bars[side];
            return job == HandJob.Lever ? bar.Held
                : new HandPlace { Job = job, Normal = bar.Face, Point = bar.On.parent.TransformPoint(bar.On.localPosition + PalmOff(bar.On.localPosition)) };
        }

        internal override Vector3 StepClear(Vector3 from, Vector3 step) => Door == null ? step : OpenShare > 0.5f ? Door.ShutStep(from, step) : Door.StepClear(from, step);

        /// <summary>A lever pressed down turns this far, degrees.</summary>
        const float LeverTurn = 38f;

        SpringPart[] m_Levers;

        public override void HandWorks(int side, float amount)
        {
            if (side < 0 || side >= Bars.Length || !Bars[side].Turns || Bars[side].On == null) return;
            m_Levers ??= new SpringPart[(Bars.Length + 1) / 2];
            // (both sides' levers are on one spindle, a hand on either holds it)
            int leaf = side / 2;
            (m_Levers[leaf] ??= new SpringPart(this, k => Turn(leaf, k))).Hold(amount);
        }

        void Turn(int leaf, float amount)
        {
            TurnBar(leaf * 2, amount);
            TurnBar(leaf * 2 + 1, amount);
        }

        void TurnBar(int i, float amount)
        {
            if (i < Bars.Length && Bars[i].On != null && Bars[i].Turns)
                Bars[i].On.localRotation = Quaternion.AngleAxis(LeverTurn * amount, Vector3.forward); // (a lever points to the hinges, its leaf's −X: its end goes down)
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (m_Levers != null) foreach (var lever in m_Levers) lever?.Stop();
        }

        protected override void Follow()
        {
            Index = Door.Spot >= 0 && !Door.Vault && !Door.Locked && !AutoDoor.Automatic ? Door.Spot : -1;
            bool open = Door.IsOpen;
            if (AimZone != null) AimZone.Show(!open);
            foreach (var leaf in OnLeaves) leaf.Show(open);
        }
    }
}
