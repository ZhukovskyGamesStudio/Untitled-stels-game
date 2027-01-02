using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A grate in a room's ceiling (prefab Level/VentGrate, spots from <see cref="VentPlan"/>): the way into the storey's
    /// crawl ducts. Open, it is a hole in the ceiling: a player jumps under it, presses E as the hands come to its edge and
    /// pulls up into the duct (<see cref="PullUp"/>, <see cref="PullUpSpot"/>) — and drops out by walking into it from the duct. Screwed shut, it is floor in the duct
    /// and ceiling below until a player with a screwdriver in hand takes its lid off (E, the server, for everyone).
    /// </summary>
    public class VentGrate : StateInteractable
    {
        [Tooltip("The grille: swings down on its hinge while the grate is open.")]
        [SerializeField] internal Transform Lid;

        public override UseKind Kind => UseKind.VentGrate;
        /// <summary>Under the ceiling: reached from the floor below (the screwdriver) and from the duct above.</summary>
        public override Vector3 Point => transform.position + Vector3.down * 0.6f;
        public override float AimRadius => 0.35f;
        /// <summary>Right under it (or right over it in the duct): a lid is unscrewed from close by, not across the room.</summary>
        public override float Reach => 0.9f;

        /// <summary>The room under it.</summary>
        public int Room { get; private set; } = -1;
        /// <summary>Its lid was screwed shut when the house was built.</summary>
        public bool Closed { get; private set; }

        /// <summary>Open: never shut, or its lid taken off with a screwdriver.</summary>
        public bool Open => !Closed || World.IsOpened(Key);

        /// <summary>Only a shut grate is used (E with a screwdriver in hand): into an open one one pulls oneself up (<see cref="PullUp"/>).</summary>
        public override bool Usable(PlayerController player) => !Open;

        Collider m_Floor;

        void Awake() => m_Floor = GetComponent<Collider>();

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Lid?.Stop();
        }

        public void Setup(int index, int room, bool closed = false)
        {
            Room = room;
            Closed = closed;
            Configure(index);
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            // screwed shut: a screwdriver in hand takes the lid off (the server does it, for everyone)
            var inv = player.GetComponent<PlayerInventory>();
            available = inv != null && inv.Backpack.Holds(Items.ItemCatalog.Screwdriver);
            return Loc.T(available ? "use.vent_unscrew" : "use.vent_shut");
        }

        OpenTween m_Open;

        WhileMoving m_Lid;

        /// <summary>The palm on the lid near its free edge: so far from its hinge, and off its middle to its faces, metres.</summary>
        const float PalmAt = 0.8f * (VentPlan.Res - 0.12f), LidHalf = 0.012f;

        /// <summary>The palm takes the lid's weight, from the room under it (0) or in the duct over it (1), and lets it down.</summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = from.y > transform.position.y - 0.5f ? 1 : 0;
            return Lid != null ? HandJob.Shove : HandJob.None;
        }

        public override HandPlace HandOn(HandJob job, int side)
        {
            float way = side == 1 ? 1f : -1f;
            return Lid == null ? default : new HandPlace { Job = job, Point = Lid.TransformPoint(new Vector3(0f, way * LidHalf, PalmAt)), Normal = Lid.up * way };
        }

        public override float OpenShare => m_Open.Value;
        internal override int StandsAs => Open ? 1 : 0;

        protected override int Key => OpenKeys.Vent(Index);

        protected override void Follow()
        {
            bool open = Open;
            // open: a hole (nothing to stand on); shut: floor in the duct, ceiling below
            if (m_Floor != null && m_Floor.enabled == open) m_Floor.enabled = !open;
            if (Lid != null) (m_Lid ??= new WhileMoving(this, StepLid)).Wake();
        }

        /// <summary>One frame of the lid on its way; false once it hangs (or lies) where the state has it.</summary>
        bool StepLid()
        {
            bool open = Open;
            if (m_Open.Step(open, Time.deltaTime, 1f / 3f) == OpenMove.StartedOpening) // its lid swings down: every peer hears it
                Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.GrilleOff : null, transform.position, 0.8f, Audio.Sfx.Group.Items);
            Lid.localRotation = Quaternion.Euler(m_Open.Value * 85f, 0f, 0f);
            return m_Open.Value != (open ? 1f : 0f);
        }

    }
}
