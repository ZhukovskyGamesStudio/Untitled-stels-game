using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player's hands on the things they use (a door, a keypad's key, a grille's screws, a terminal's keyboard). The
    /// owner's side: which hand does what (<see cref="HandAct"/>), a use held back until the hand is there — a quarter of a
    /// second at most, never at a run (<see cref="HandWorkRules.SendAfter"/>) — and the body brought up to a longer work.
    /// Every peer plays the act on the body's rig (<see cref="HumanRigWork"/>); without a rig the things are used at once.
    /// </summary>
    public sealed class PlayerHandWork
    {
        readonly PlayerController m_Player;

        public PlayerHandWork(PlayerController player) => m_Player = player;

        static HandWorkSettings Settings => Tuning.Player.HandWork;

        HandAct m_Act;
        int m_Count;

        /// <summary>What the hands do, for the network (<see cref="HandAct.Packed"/>).</summary>
        public long Packed => m_Act.Packed;

        /// <summary>Other peers: what the owner's hands do.</summary>
        public void Apply(long packed) => m_Act = HandAct.Of(packed);

        /// <summary>A screwdriver is on a grille's screws (the hand's own turning in the air is not needed: <see cref="PlayerHand.AnchorNow"/>).</summary>
        internal bool AtScrews => m_Act.Job == HandJob.Screws;

        /// <summary>The hand turns a key in its lock.</summary>
        internal bool AtLock => m_Act.Job == HandJob.Turn;

        /// <summary>The hands are on a terminal's keyboard, its touch screen or its dial: busy, nothing is held (every peer).</summary>
        internal bool AtKeys => m_Act.Job == HandJob.Keys;

        /// <summary>The terminal the hands work (its index), −1: none (every peer).</summary>
        internal int KeysAt => AtKeys ? m_Act.Index : -1;

        /// <summary>Owner: the work is low, the body goes down on its knees for it.</summary>
        internal bool Kneels => AtScrews && UnscrewPlan.Kneels(m_Share) && m_Grille != null
            && HandWorkRules.Kneels(m_Grille.Corner(UnscrewPlan.Screws - 1, 0).y - m_Player.transform.position.y);

        // ------------------------------------------------------------------ every peer

        /// <summary>The right hand has a thing; both have (the map).</summary>
        internal bool RightHolds => m_RightHolds;
        internal bool BothHold => m_BothHold;
        bool m_RightHolds, m_BothHold;

        /// <summary>Every peer, before the rig is posed: the act on the rig. <paramref name="rightHolds"/>: the right hand has a thing; <paramref name="bothHold"/>: both have (the map).</summary>
        internal void Show(HumanRig rig, bool rightHolds, bool bothHold)
        {
            m_RightHolds = rightHolds;
            m_BothHold = bothHold;
            rig.Work.Play(m_Act);
            Vector3 end = default, tip = default;
            bool tool = rightHolds && !bothHold && m_Player.Hand.WorkingEnd(out end, out tip);
            rig.Strike.Play(m_Act);
            rig.Strike.Step(Time.deltaTime);
            if (bothHold) rig.Work.DropTool();
            rig.Work.Step(Time.deltaTime, m_Player.IsOwner ? m_Share : float.NaN, Tuning.Player.Interaction.VentGrilleTime, tool, end, tip);
        }

        // ------------------------------------------------------------------ the owner

        float m_ActTime;                 // since the act began
        float m_PressedAt = float.NegativeInfinity; // a key's last press
        IHandThing m_Waits;            // used, but the hand is not there yet
        int m_WaitsIndex, m_WaitsAs;
        float m_WaitLeft, m_WaitsFrom;   // it goes off in, seconds; pressed from so far, metres
        IHandThing m_Last;             // the thing used last, and when
        float m_LastAt = float.NegativeInfinity;
        IHandThing m_Used;             // what the act is about, how far open it was, and how long ago the use went off (−1: not yet)
        float m_UsedOpen, m_Since = -1f;
        IHandThing m_OutOf;            // shut with no hand on it (it has no handle, the hands are full): one still steps out of its way

        /// <summary>
        /// Owner: E on a thing. The hand goes to it and the use goes off when it is there; a thing with no place for a hand,
        /// or no hand free, is used at once.
        /// </summary>
        internal void Use(IHandThing target)
        {
            // (on the way up to it already: pressed again out of impatience, it would go off with nobody at it)
            if (ReferenceEquals(m_Waits, target) && target.WalksUp > 0f) return;
            Send(); // (one already on its way goes first: no press is lost, none overtakes another)
            m_OutOf = null;
            if (HandWorkRules.ShutsAlready(target.StandsAs == 0, target.OpenShare > 0.5f, ReferenceEquals(m_Last, target) ? Time.time - m_LastAt : float.PositiveInfinity)) return;
            if (!m_Player.Free) { GoesOff(target); return; }
            bool hurry = m_Player.Motor.IsSprinting && m_Player.Motor.HorizontalSpeed > m_Player.Motor.WalkSpeed;
            var job = target.HandFor(m_Player.transform.position, hurry, out _);
            // (it is walked up to — not at a run, nor crouched: nothing waits for a body that creeps)
            bool walks = target.WalksUp > 0f && !hurry && !m_Player.Motor.IsCrouching;
            if (job == HandJob.None || !Begin(job, target, walks))
            {
                if (target.OpenShare > 0.5f) (m_OutOf, m_Count) = (target, (m_Count + 1) % HandAct.Steps);
                GoesOff(target);
                return;
            }
            m_Waits = m_Used = target;
            m_WaitsIndex = target.Index;
            m_WaitsAs = target.StandsAs;
            m_WaitsFrom = FlatMath.Distance(m_Player.transform.position, target.Point);
            m_UsedOpen = target.OpenShare;
            m_Since = -1f;
            m_WaitLeft = HandWorkRules.SendAfter(job, m_Player.BodyView.Rig.Work.ReachTime, hurry, Settings, walks ? QuickStep(null).magnitude : 0f);
            if (m_WaitLeft <= 0f) Send();
        }

        /// <summary>A new act of a free hand; false: no body, no hand free, or the thing is too far off to stretch a hand out to it (and not <paramref name="walks"/>: walked up to first).</summary>
        bool Begin(HandJob job, IHandThing target, bool walks = false)
        {
            var rig = m_Player.BodyView.Rig;
            if (rig == null || m_BothHold || job == HandJob.Turn && !m_RightHolds) return false;
            target.HandFor(m_Player.transform.position, false, out int face);
            var point = target.HandOn(job, face).Point;
            float side = m_Player.transform.InverseTransformPoint(point).x;
            bool goesOn = m_Act.Job is HandJob.Ready or HandJob.Press && m_Act.Kind == target.Kind;
            m_Count = (m_Count + 1) % HandAct.Steps;
            var act = new HandAct(job, job != HandJob.Turn && HandWorkRules.Left(m_RightHolds, side, goesOn ? m_Act.Left : null), target.Kind, target.Index, job == HandJob.Ready ? 0 : m_Count);
            if (act.Packed == 0 || !walks && !HandWorkRules.Shows(rig.Work.StretchTo(act.Left, point))) return false;
            rig.Work.Play(act);
            m_Act = act;
            m_ActTime = 0f;
            if (job == HandJob.Press) m_PressedAt = Time.time;
            return true;
        }

        /// <summary>The use itself, told to the game.</summary>
        void GoesOff(IHandThing target)
        {
            m_Last = target;
            m_LastAt = Time.time;
            m_Player.UseActions.Use(target.Kind, target.Index);
        }

        /// <summary>The waiting use goes off — if the thing is still there to be used and nobody else has done it meanwhile.</summary>
        void Send()
        {
            if (ReferenceEquals(m_Waits, null)) return;
            var target = m_Waits;
            m_Waits = null;
            m_Since = 0f;
            if (!target.Stands || target.Index != m_WaitsIndex || !target.Usable(m_Player)) return;
            if (HandWorkRules.StillGoes(target.StandsAs == m_WaitsAs, ReferenceEquals(m_Last, target) ? Time.time - m_LastAt : float.PositiveInfinity, m_UsedOpen > 0.5f)) GoesOff(target);
        }

        /// <summary>The player walks off from a thing whose use waits for the hand: it goes off at once, still in reach — not dropped without a word.</summary>
        bool LeavesBehind(IHandThing thing) => m_GoesOff && HandThings.Is(thing) && HandWorkRules.LeftBehind(FlatMath.Distance(m_Player.transform.position, thing.Point), m_WaitsFrom);

        float m_Share;
        int m_WorksFrame = -1;
        VentGrille m_Grille;

        /// <summary>Owner, a frame of holding E at a thing: the hands at work on it, <paramref name="share"/> of it done.</summary>
        internal void Works(Interactable target, float share)
        {
            if (target is not VentGrille grille || !m_RightHolds || m_Player.BodyView.Rig == null || grille.HandFor(m_Player.transform.position, false, out _) != HandJob.Screws) return;
            m_WorksFrame = Time.frameCount;
            m_Grille = grille;
            m_Share = share;
        }

        Interactable m_Eyed;
        float m_EyedFor, m_EyesOff;

        /// <summary>Owner, once a frame after the uses: the waiting use, the act's end, the hand held ready at a keypad.</summary>
        internal void UpdateOwner(float dt)
        {
            if (!m_Player.Free)
            {
                Send(); // (pressed before that: not lost)
                m_Player.FurnitureHit.Stop();
                m_Act = default;
                return;
            }
            if (m_Player.FurnitureHit.Strikes)
            {
                Send();
                m_Act = m_Player.FurnitureHit.Act;
                return;
            }
            m_ActTime += dt;
            if (m_Since >= 0f && !(PullsShut && Walks)) m_Since += dt; // (stepping out of the doorway: it shuts as soon as they are out)
            if (!ReferenceEquals(m_Waits, null) && ((m_WaitLeft -= dt) <= 0f || LeavesBehind(m_Waits))) Send();

            var terminal = m_Player.UsingTerminal;
            if (terminal != null && terminal.WorkedAt != null)
            {
                bool hacks = m_Player.Terminals.TerminalHold > 0f;
                if (m_Act.Job != HandJob.Keys || m_Act.Index != terminal.Index) m_FlipsBack = false; // (at another one: its first touch is on the right)
                if (terminal.TypedAt)
                {
                    m_Act = new HandAct(HandJob.Keys, false, default, terminal.Index, hacks ? 1 : 0);
                    return;
                }
                if (!hacks) m_TouchIn = 0f;
                else if ((m_TouchIn -= dt) <= 0f)
                {
                    m_TouchIn = HandWorkRules.TouchEvery;
                    Flips(false);
                }
                m_Act = new HandAct(HandJob.Keys, m_FlipsBack, default, terminal.Index, m_Flips);
                return;
            }
            if (m_WorksFrame == Time.frameCount)
            {
                m_Act = new HandAct(HandJob.Screws, false, m_Grille.Kind, m_Grille.Index, UnscrewPlan.StepsAt(m_Share));
                return;
            }
            var rig = m_Player.BodyView.Rig;
            bool over = m_Act.Job switch
            {
                HandJob.None or HandJob.Ready => false,
                HandJob.Press => rig == null || (m_ActTime >= rig.Work.ReachTime + HandContact.TapTime && ReferenceEquals(m_Waits, null)),
                HandJob.Turn => rig == null || HandWorkRules.KeyDone(m_ActTime),
                HandJob.Lever or HandJob.Shove => rig == null || !HandThings.Is(m_Used) || LetsGo(rig, Mathf.Abs(m_Used.OpenShare - m_UsedOpen)),
                _ => true,
            };
            HoldReady(dt, over);
        }

        int m_Flips;         // what the terminal shows was flipped so many times, back the last time
        bool m_FlipsBack;
        float m_TouchIn;     // a kiosk that hacks is touched again in, seconds

        /// <summary>Owner: the terminal shows the next of what it has (a floor, a robot on its list), or the one before (<paramref name="back"/>): a finger goes to a key for it, or to the screen.</summary>
        internal void Flips(bool back)
        {
            m_Flips = (m_Flips + 1) % HandAct.Steps;
            m_FlipsBack = back;
        }

        bool LetsGo(HumanRig rig, float moved) => PullsShut && !m_GoesOff ? HandWorkRules.LetsGoShut(moved, m_Since, Settings)
            : HandWorkRules.LetsGo(moved, m_Since, m_ActTime - rig.Work.ReachTime, rig.Work.Stretch, rig.Work.Nears, Settings);

        /// <summary>The hand pulls a door shut by its handle.</summary>
        bool PullsShut => m_Act.Job == HandJob.Lever && m_UsedOpen > 0.5f;

        bool m_GoesOff;      // the player's own keys took over from the step up: they go somewhere else

        /// <summary>
        /// The eyes on a key within reach: a free hand comes up before it and follows them, so that a press is short; the
        /// eyes gone from the keypad, it stays a moment (<see cref="HandWorkSettings.Linger"/>) and goes back.
        /// </summary>
        void HoldReady(float dt, bool over)
        {
            var eyed = m_Player.UseTarget != null && m_Player.UseAvailable && m_Player.UseTarget.AmongKeys && m_Player.UseTarget.HandFor(m_Player.transform.position, false, out _) == HandJob.Press ? m_Player.UseTarget : null;
            m_EyedFor = eyed != null ? m_EyedFor + dt : 0f;
            m_EyesOff = eyed != null ? 0f : m_EyesOff + dt;
            if (eyed != null) m_Eyed = eyed;
            bool pressing = m_Act.Job == HandJob.Press;
            if (m_Act.Job == HandJob.None ? m_EyedFor < Settings.ReadyAfter : !(over && pressing) && m_Act.Job != HandJob.Ready)
            {
                if (over) m_Act = default;
                return;
            }
            if (m_Eyed == null || m_EyesOff > Settings.Linger) { m_Act = default; return; }
            bool taken = m_BothHold || m_RightHolds && !m_Act.Left; // (a thing drawn meanwhile: the other hand, or none)
            if (m_Act.Job == HandJob.Ready && m_Act.Index == m_Eyed.Index && !taken) return;
            if (!Begin(HandJob.Ready, m_Eyed)) m_Act = default;
        }

        // ------------------------------------------------------------------ up to the work

        /// <summary>Owner: on the way to where the work is done from, or stepping over from one column of a grille's screws to the other (the body walks; its working take waits for it to stand).</summary>
        internal bool SteppingUp { get; private set; }

        /// <summary>Owner: this frame's step is one of those (at a terminal no other step is let through).</summary>
        internal bool Walks { get; private set; }

        int m_StepsTo;       // the act it steps up for, and the time it has for it
        float m_StepLeft;
        bool m_AtWork;       // at the grille already: it goes over from screw to screw
        bool m_Creeps;       // crouched as the step began: a slow one
        Vector3 m_QuickSpot; // where a door, a key, a dial is used from (a swinging leaf takes its lever along: known as the step begins)

        /// <summary>
        /// Owner, before the body moves: at a grille, a terminal's keyboard, a kiosk's screen or a power dial a person who does not walk anywhere is walked
        /// the last steps to it, slowly, by their own legs — the arms are long enough only from there (a console with a free
        /// chair is typed at from the chair: <see cref="PlayerDeskSeat"/>), and over from one column of the grille's screws to
        /// the other (<see cref="UnscrewPlan.Stand"/>); to a door they open, a key they press, a safe's dial, one quick step as
        /// the hand goes to it. Any key of the player's own takes over, and it is not tried again for the same work; at a
        /// terminal they are the terminal's.
        /// </summary>
        internal PlayerInputState StepUp(PlayerInputState input, float dt)
        {
            SteppingUp = Walks = false;
            if (m_Player.FurnitureHit.Strikes)
            {
                (m_StepsTo, m_StepLeft, m_KeepsLook) = (0, 0f, false);
                var struck = m_Player.FurnitureHit.StepUp(input, dt, out bool walks);
                Walks = walks;
                return struck;
            }
            var dial = Dial(out int dialWork);
            bool quick = dial != null || m_Act.Job is HandJob.Lever or HandJob.Shove or HandJob.Press or HandJob.Turn, screws = m_Act.Job == HandJob.Screws;
            // (a crouched body creeps on to the key it pressed, the hand before the pad again long before it is there)
            bool creepsOn = m_Creeps && m_StepLeft > 0f && dial == null && m_Act.Job == HandJob.Ready && m_StepsTo != 0;
            bool clears = HandThings.Is(m_OutOf) && m_Act.Job is HandJob.None or HandJob.Ready && dial == null;
            quick |= creepsOn || clears;
            int work = clears ? 0xFE << 24 ^ m_Count << 16 ^ m_OutOf.Index : creepsOn ? m_StepsTo : dial != null ? dialWork
                : quick ? (int)m_Act.Job << 24 ^ m_Act.Count << 16 ^ m_Act.Index
                : screws || m_Act.Job == HandJob.Keys ? (int)m_Act.Job << 24 ^ m_Act.Index : 0;
            var body = m_Player.transform;
            if (work != m_StepsTo)
            {
                m_StepsTo = work;
                m_Creeps = quick && m_Player.Motor.IsCrouching;
                m_AtWork = m_GoesOff = false;
                m_Rounds = m_RoundTime = m_StoodFor = 0f;
                m_Nearest = float.MaxValue;
                m_TurnsBack = true;
                var step = quick ? QuickStep(dial) : Vector3.zero;
                if (quick) m_QuickSpot = body.position + step;
                // (out of a doorway it is a longer one)
                float far = clears ? step.magnitude : Mathf.Max(Settings.QuickStep, step.magnitude);
                m_StepLeft = clears && far < Near ? 0f : m_Creeps ? far / Mathf.Max(0.05f, Settings.CreepSpeed) : quick ? far / Mathf.Max(0.1f, Settings.QuickStepSpeed) + QuickStepSlows
                    : m_Act.Job == HandJob.Keys ? DeskTime : StepTime;
                m_LookRested = HandWorkRules.LookRested;
            }
            if (screws) LookAlong(input.Look, dt);
            KeepLook(input.Move == Vector2.zero);
            if (clears && m_StepLeft <= 0f) m_OutOf = null;
            if (m_Player.SeatIndex >= 0) m_StepLeft = 0f; // (nobody steps out of a seat: put down beside the car, they walked back at it)
            if (work == 0 || m_StepLeft <= 0f || (quick ? Settings.QuickStep : Settings.StepSpeed) <= 0f || m_Player.DeskSeat.Holds || m_Player.SeatIndex >= 0) return input;
            if (m_Act.Job != HandJob.Keys && (input.Move != Vector2.zero || input.Jump))
            {
                // (E held at a grille on the way past: the work goes on from its place once they stand — walked up to it again)
                m_StepLeft = screws ? StepTime : 0f;
                m_AtWork = false;
                m_GoesOff = true;
                SteppingUp = screws; // (up off the knees: they walk)
                return input;
            }
            if (!m_AtWork) m_StepLeft -= dt;
            Vector3 spot;
            bool rounds = false, stands = false; // (not at its desk yet, however near the next point of the way is; up to a stand, no desk)
            if (quick)
            {
                // (the thing stands: counted again as the body crouches and bends to it)
                if (dial != null || m_Act.Job is HandJob.Press or HandJob.Ready) m_QuickSpot = body.position + QuickStep(dial);
                spot = m_QuickSpot;
            }
            else if (screws)
            {
                if (m_Grille == null) return input;
                m_Grille.HandFor(body.position, false, out int side);
                var on = m_Grille.HandOn(HandJob.Screws, side);
                var stand = UnscrewPlan.Stand(m_Share, Kneels || HandWorkRules.Kneels(m_Grille.Corner(UnscrewPlan.Screws - 1, side).y - body.position.y), m_Grille.ScrewsBefore(side));
                spot = on.Point + on.Normal * stand.y - Vector3.Cross(Vector3.up, on.Normal) * stand.x;
            }
            else
            {
                var terminal = m_Player.UsingTerminal;
                var at = terminal != null ? terminal.WorkedAt : null;
                if (at == null) return input;
                var ahead = Flat(at.forward);
                var before = at.position - ahead * (terminal.HasKeys ? HandWorkRules.BeforeKeys : terminal.HasDial ? HandWorkRules.BeforeKnob : HandWorkRules.BeforeScreen);
                // (round something on its way already, which may stand on its place: at the thing itself, to where the arms are long enough from beside it,
                // or as near as the way round comes to it)
                if (m_Rounds != 0f)
                {
                    float off = FlatMath.Distance(body.position, at.position);
                    m_Nearest = Mathf.Min(m_Nearest, off);
                    if (off < FromBeside || off < FromBesideAtMost && off > m_Nearest + PastIt) return input;
                }
                spot = m_Rounds != 0f ? at.position : HandWorkRules.RoundTheDesk(body.position, before, -ahead);
                (rounds, stands) = (spot != before, !terminal.HasKeys);
                // (the view is on the screens: the body turns to the desk unseen)
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(ahead), TurnSpeed * dt);
                m_StepLeft = Mathf.Max(m_StepLeft, Quaternion.Angle(body.rotation, Quaternion.LookRotation(ahead)) > 1f ? dt : 0f);
            }
            spot.y = body.position.y;
            var to = stands ? RoundWhatStands(spot - body.position, dt) : AsFarAsItGoes(spot - body.position);
            if (screws && to.magnitude < StandsWithin) m_AtWork = true;
            if (to.magnitude < Near) return input;
            float pace = quick || m_AtWork ? Mathf.Min(m_Creeps ? Settings.CreepSpeed : Settings.QuickStepSpeed, to.magnitude * QuickStepEase) : Mathf.Min(Settings.StepSpeed, to.magnitude * StepEase);
            input = Towards(input, to, pace);
            Walks = true;
            // (up to a stand by how far it is: a short step round something is none of the last ones)
            SteppingUp = m_AtWork ? pace > Shuffle && !Kneels : rounds || (stands ? spot - body.position : to).magnitude > StandsWithin;
            return input;
        }

        /// <summary>The keys that walk the body <paramref name="to"/> somewhere over the floor at <paramref name="pace"/> metres a second.</summary>
        internal PlayerInputState Towards(PlayerInputState input, Vector3 to, float pace)
        {
            var local = m_Player.transform.InverseTransformDirection(to.normalized) * (pace / Mathf.Max(0.1f, m_Player.Motor.StepSpeed));
            input.Move = new Vector2(local.x, local.z);
            input.Sprint = false;
            return input;
        }

        float m_Rounds;      // the side it goes round something on (1: its own right as it walks; 0: straight on), and for how long it has
        float m_RoundTime;
        bool m_TurnsBack;    // it may still try the other side
        float m_Nearest;     // the nearest it has come to what it is worked for on the way round, metres
        Vector3 m_StoodAt;   // where the body was the last frame, and for how long it has not got on
        float m_StoodFor;

        /// <summary>
        /// The way up to a stand, round what stands in it (a chair, a crate): along it, on the side there is more room on, and once back
        /// to the other when that one is a dead end; <see cref="RoundsFor"/> at most, then up to it and no farther.
        /// </summary>
        Vector3 RoundWhatStands(Vector3 to, float dt)
        {
            var on = AsFarAsItGoes(to);
            // (a chair's feet stand out under what the cast sees of it: the body is stopped by them, the way looks free)
            var at = m_Player.transform.position;
            m_StoodFor = FlatMath.Distance(at, m_StoodAt) < Standstill * dt ? m_StoodFor + dt : 0f;
            m_StoodAt = at;
            bool stopped = m_Rounds == 0f && m_StoodFor > StopsAfter;
            // (once round it goes on along it till the way ahead is free again: a step on and a step back otherwise)
            if (!stopped && on.magnitude > (m_Rounds == 0f ? Near : Mathf.Min(RoundStep, to.magnitude - 2f * Near)) || to.magnitude < StandsWithin || m_RoundTime > RoundsFor) return on;
            m_RoundTime += dt;
            var ahead = to.normalized * RoundStep;
            foreach (float turn in s_RoundTurns)
            {
                Vector3 right = m_Rounds < 0f ? Vector3.zero : AsFarAsItGoes(Quaternion.AngleAxis(turn, Vector3.up) * ahead),
                    left = m_Rounds > 0f ? Vector3.zero : AsFarAsItGoes(Quaternion.AngleAxis(-turn, Vector3.up) * ahead);
                bool goesRight = right.sqrMagnitude >= left.sqrMagnitude;
                var way = goesRight ? right : left;
                if (way.magnitude < RoundStep * 0.5f) continue;
                m_Rounds = goesRight ? 1f : -1f;
                return way;
            }
            if (!m_TurnsBack || m_Rounds == 0f) return on;
            (m_Rounds, m_TurnsBack) = (-m_Rounds, false);
            return RoundWhatStands(to, 0f);
        }

        static readonly float[] s_RoundTurns = { 40f, 75f, 100f };

        // a step along what stands in the way, metres; how long it goes round things on one way, seconds
        const float RoundStep = 0.3f, RoundsFor = 2f;

        // slower than this the body has not got on, metres a second; so long, and something holds it, seconds
        const float Standstill = 0.05f, StopsAfter = 0.15f;

        // from so near to what a stand is worked by the arms reach it from beside its place as well; past a wider thing the way round ends where
        // it comes nearest, no farther off than the second one, a step past that; metres over the floor
        const float FromBeside = 0.52f, FromBesideAtMost = 0.7f, PastIt = 0.005f;

        /// <summary>
        /// A step of the body, as much of it as there is room for: up to what stands in the way (the desk under a high grille
        /// when one stands on the floor, a chair, the wall), and where there is a floor to stand on (the desk one stands on
        /// is not that wide).
        /// </summary>
        internal Vector3 AsFarAsItGoes(Vector3 to)
        {
            float far = to.magnitude;
            if (far < Near) return Vector3.zero;
            var way = to / far;
            var feet = m_Player.transform.position;
            float slim = PlayerController.BodyRadius * 0.8f;
            if (Physics.CapsuleCast(feet + Vector3.up * (slim + ClearOver), feet + Vector3.up * Mathf.Max(slim + ClearOver, m_Player.Motor.IsCrouching ? 0.7f : 1.2f), slim, way, out var hit, far,
                    LevelMetrics.BodyMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore))
                far = Mathf.Max(0f, hit.distance - (PlayerController.BodyRadius - slim) - Near);
            for (int parts = 4; parts > 0; parts--)
            {
                var there = way * (far * parts / 4f);
                if (Physics.Raycast(feet + there + Vector3.up * 0.3f, Vector3.down, 0.45f, LevelMetrics.BodyMask, QueryTriggerInteraction.Ignore)) return there;
            }
            return Vector3.zero;
        }

        /// <summary>What the player works with the mouse — a safe's dial, a vault's panel (none: null) —, and the number of that work.</summary>
        Vector3? Dial(out int work)
        {
            var safe = m_Player.CrackingSafe;
            var panel = m_Player.CrackingConsole != null ? m_Player.CrackingConsole : m_Player.AtConsole;
            work = safe != null ? 0xFF << 24 ^ safe.Index : panel != null ? 0xFD << 24 ^ panel.Index : 0;
            return safe != null ? safe.KnobPoint : panel != null ? panel.WorkedAt : null;
        }

        /// <summary>The quick step up to the thing the act is about, or a dial, over the floor (<see cref="HandWorkRules.StepUpTo"/>).</summary>
        Vector3 QuickStep(Vector3? dial)
        {
            var body = m_Player.transform.position;
            var rig = m_Player.BodyView.Rig;
            if (HandThings.Is(m_OutOf) && dial == null && m_Act.Job is HandJob.None or HandJob.Ready) return m_OutOf.StepClear(body, Vector3.zero);
            if (rig == null || !rig.Reach.ArmNow(dial != null ? m_RightHolds : m_Act.Left, out var shoulder, out _)) return Vector3.zero;
            if (dial is { } knob) return HandWorkRules.StepUpTo(HandJob.Press, body, shoulder, knob, Settings);
            if (!HandThings.Is(m_Used)) return Vector3.zero;
            m_Used.HandFor(body, false, out int side);
            var job = m_Act.Job == HandJob.Ready ? HandJob.Press : m_Act.Job;
            return side < 0 ? Vector3.zero : HandThings.StepUp(m_Used, job, side, m_Act.Left, body, shoulder, Settings);
        }

        Vector3 m_EyesWas;   // where the look was from a frame ago, kept on a key meanwhile
        bool m_KeepsLook;

        /// <summary>
        /// The step up to a keypad and the stoop to it leave the crosshair on the key it was on (<see cref="HandWorkRules.LookStays"/>);
        /// the mouse turns the look from there as ever.
        /// </summary>
        void KeepLook(bool stands)
        {
            var camera = m_Player.Camera;
            bool settles = Time.time - m_PressedAt < BodySettles || (m_Creeps && m_StepLeft > 0f);
            bool keeps = stands && camera != null && m_Eyed != null && m_Act.Kind == m_Eyed.Kind && m_Act.Job is HandJob.Press or HandJob.Ready && settles;
            // (before the turn: it swings a camera leant off the body's axis aside, and the motor puts it back where it was)
            var eyes = camera != null ? camera.transform.position : Vector3.zero;
            if (keeps && m_KeepsLook)
            {
                m_Eyed.HandFor(m_Player.transform.position, false, out int side);
                var key = m_Eyed.HandOn(HandJob.Press, side);
                var turn = HandWorkRules.LookStays(m_EyesWas, eyes, camera.transform.forward, key.Point, key.Normal);
                m_Player.transform.Rotate(0f, turn.x, 0f);
                m_Player.Motor.SetPitch(m_Player.Motor.Pitch + turn.y);
            }
            m_KeepsLook = keeps;
            m_EyesWas = eyes;
        }

        /// <summary>After a key's press the body has stepped up and stooped in this long, seconds.</summary>
        const float BodySettles = 1f;

        float m_LookRested;  // at the grille: since the player last moved the look, seconds

        /// <summary>
        /// At a grille the look goes along with the tool, unhurried (<see cref="HandWorkSettings.LookAlong"/>): the screws are a
        /// metre apart, and the hands worked out of the owner's sight. The mouse is the player's: the look is theirs as they
        /// move it, and goes along again once they let it rest before the grille (<see cref="HandWorkRules.LooksAlong"/>).
        /// </summary>
        void LookAlong(Vector2 looked, float dt)
        {
            m_LookRested = looked != Vector2.zero ? 0f : m_LookRested + dt;
            if (Settings.LookAlong <= 0f || m_Grille == null || m_Player.Camera == null) return;
            m_Grille.HandFor(m_Player.transform.position, false, out int side);
            var at = Vector3.Lerp(m_Grille.HandOn(HandJob.Screws, side).Point, m_Grille.Corner(UnscrewPlan.At(m_Share).Screw, side), LooksAtScrew);
            var to = at - m_Player.Camera.transform.position;
            float flat = new Vector2(to.x, to.z).magnitude;
            if (flat < 0.05f) return;
            float aside = Mathf.DeltaAngle(m_Player.transform.eulerAngles.y, FlatMath.Yaw(to)), along = HandWorkRules.LooksAlong(m_LookRested, aside);
            float Step(float off) => along * Mathf.Clamp(off * (1f - Mathf.Exp(-LookEase * dt)), -Settings.LookAlong * dt, Settings.LookAlong * dt);
            m_Player.transform.Rotate(0f, Step(aside), 0f);
            m_Player.Motor.SetPitch(m_Player.Motor.Pitch + Step(Mathf.Atan2(-to.y, flat) * Mathf.Rad2Deg - m_Player.Motor.Pitch));
        }

        /// <summary>The look at a grille is this share of the way from its middle to the screw; how it slows down to it, 1/s.</summary>
        const float LooksAtScrew = 0.8f, LookEase = 5f;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

        /// <summary>What lies on the floor lower than this does not stand in the way, metres.</summary>
        const float ClearOver = 0.25f;

        /// <summary>A step up ends this near to its spot, metres.</summary>
        internal const float Near = 0.03f;

        /// <summary>The longest a body steps up to its work, and round a desk to its keyboard, seconds; how near to the spot it stands to its work already, metres; how it slows down to it, 1/s; how fast it turns to a desk, degrees a second.</summary>
        const float StepTime = 1.4f, DeskTime = 3f, StandsWithin = 0.25f, StepEase = 5f, TurnSpeed = 220f;

        /// <summary>The same for the one quick step up to a door, a key, or out of a door's way: how much longer than at its full pace it may take, seconds, and how it slows down, 1/s; slower than this over to the next screws the body does not take it for a step, metres a second.</summary>
        const float QuickStepSlows = 0.3f, QuickStepEase = 10f, Shuffle = 0.35f;
    }
}
