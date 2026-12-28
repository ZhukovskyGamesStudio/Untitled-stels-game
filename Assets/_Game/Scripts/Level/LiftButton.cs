using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A button of the lift: on a landing beside its doors (calls the cab to this floor) or on the cab's panel (sends it to
    /// its floor). <see cref="Interactable.Index"/> is the lift and the floor (<see cref="LiftRules.Key"/>); the server sends the lift (<see cref="Game.GameManager.UseServer"/>).
    /// Its lamp glows while the lift goes to its floor, and while the cab stands there with its doors open.
    /// </summary>
    public class LiftButton : Interactable
    {
        [Tooltip("On the cab's panel (a floor button) rather than on a landing (a call button).")]
        [SerializeField] internal bool InCab;
        [Tooltip("The button's lamp.")]
        [SerializeField] internal Renderer Lamp;
        [Tooltip("The cab (a floor button): its own walls do not stand between the hands and the button.")]
        [SerializeField] internal Transform Cab;

        public override UseKind Kind => InCab ? UseKind.LiftFloor : UseKind.LiftCall;
        public override Vector3 Point => transform.position + transform.forward * 0.015f;
        public override float AimRadius => InCab ? 0.045f : 0.2f;
        public override float Reach => 1.5f;
        public override Transform ReachRoot => Cab != null ? Cab : transform;

        protected override HandJob PressedBy => HandJob.Press;
        internal override bool AmongKeys => InCab;

        static float FloorTime => Configs.Tuning.Level.Building.LiftFloorTime;
        static float DoorTime => Configs.Tuning.Level.Building.LiftDoorTime;

        int m_Shown = -1;

        int Floor => LiftRules.FloorOf(Index);
        LiftState State => World.State.LiftAt(LiftRules.LiftOf(Index));

        public override string Prompt(PlayerController player, out bool available)
        {
            var s = State;
            available = LiftRules.Phase(s, World.State.Now, FloorTime, DoorTime) == LiftPhase.Open && s.To != Floor;
            // (the floor as a resident says it: the street's is 1)
            if (!InCab) return Loc.T("use.lift_call");
            // asked every frame while aimed at: put together again only for another number or language
            int number = LevelLayout.FloorNumber(Floor, ActiveLevel.Layout != null ? ActiveLevel.Layout.Ground : 0);
            if (m_Prompt != null && number == m_PromptNumber && Loc.Version == m_PromptLoc) return m_Prompt;
            m_PromptNumber = number;
            m_PromptLoc = Loc.Version;
            return m_Prompt = Loc.F("use.lift_floor", number);
        }

        string m_Prompt;
        int m_PromptNumber, m_PromptLoc;

        protected override void OnEnable()
        {
            base.OnEnable();
            Look();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_Watch?.Stop();
        }

        protected override void OnConfigured() => Look();

        KeyWatch m_Watch;

        void Look()
        {
            if (Index < 0) return;
            (m_Watch ??= new KeyWatch(this, Follow, World.LiftChanged)).Set(LiftRules.LiftOf(Index));
            Follow();
        }

        void Follow()
        {
            if (Lamp == null) return;
            int lit = State.To == Floor ? 1 : 0;
            if (lit == m_Shown) return;
            if (m_Shown >= 0 && lit == 1) Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.SwitchOn : null, Point, 0.7f, Audio.Sfx.Group.Items);
            m_Shown = lit;
            Lamp.enabled = lit == 1;
        }
    }
}
