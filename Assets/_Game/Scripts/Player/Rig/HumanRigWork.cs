using Stealth.Game;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// Plays what the hands do with a thing of the world (<see cref="HandAct"/>) on <see cref="HumanRig"/>, by its own clock
    /// from the moment it hears of it — the same for the owner and for everyone who watches: a finger to a key and in, a
    /// fist round a lever that goes down and leads the leaf, a palm on a door, a screwdriver from screw to screw with the
    /// other palm on the frame, ten fingers on a keyboard, one on a kiosk's screen, a hand round a power dial. The thing says where the hand goes
    /// (<see cref="Interactable.HandOn"/>), <see cref="HandWorkRules"/> say when, <see cref="HumanRigReach"/> moves the arm.
    /// </summary>
    public sealed class HumanRigWork
    {
        readonly HumanRig m_Rig;

        internal HumanRigWork(HumanRig rig) => m_Rig = rig;

        static HandWorkSettings Settings => Tuning.Player.HandWork;

        HandAct m_Act;
        Interactable m_Thing;
        SecurityTerminal m_Terminal;
        int m_Side;
        float m_Time;                // since it began, seconds
        int m_Mark;                  // the hand's place: another number, another way there (ReachPace.Mark)
        bool m_Tapped, m_Opens, m_Near, m_LetGo, m_Presses, m_Types;
        Vector3 m_ReadyAt;           // where the finger waits, eased after the eyes
        bool m_Flips;                // the terminal was flipped, no finger has shown it yet
        float m_KeyLeft = float.PositiveInfinity, m_KeyRight = float.PositiveInfinity; // since each hand's index pressed a key, seconds
        float m_Lingers;             // the finger stays before the kiosk's screen so much longer, seconds (0: the arm hangs)
        bool m_TouchesLeft;          // ...on its left half
        bool m_OnKnob;               // the hand is on a power dial, or on its way to it; false: beside it
        bool m_AtKnob;               // ...the one or the other: not come up from where the arm hangs any more
        float m_KnobTime;            // ...and takes so long there, or away from it, seconds
        float m_Share;               // of the grille's screws
        float m_Bent;                // the wrist on a door's lever last frame, degrees
        int m_HoldsAt = -1;          // which place of the grille the free hand holds
        float m_Tool;                // how far the tool has gone to its thing, 0…1 of the time it takes

        /// <summary>How long the hand takes to its thing, seconds.</summary>
        public float ReachTime { get; private set; }
        /// <summary>How far the thing is from the shoulder of the hand that takes it, in arm's lengths.</summary>
        public float Stretch { get; private set; }
        /// <summary>The hands are at a thing of the house, or on their way to one (a console aside).</summary>
        internal bool AtThing => m_Thing != null || AtScreen || (m_Terminal != null && m_Terminal.HasDial);
        /// <summary>It stands at a kiosk's screen: upright, whichever way the person walked up (from a crouch the screen, tilted to a standing person's eyes, is seen edgeways).</summary>
        internal bool AtScreen => m_Terminal != null && m_Terminal.HasTouch;
        /// <summary>The hands are on a console's keys, or on their way from near enough.</summary>
        internal bool Types => m_Types;
        /// <summary>The share of the grille's screws shown out.</summary>
        internal float Share => m_Share;

        /// <summary>
        /// This is what the hands do now: a new act begins from where the hands are, the same one goes on
        /// (<see cref="HandAct.GoesOn"/>). Asked every frame. <paramref name="at"/>: the very thing (a film of it, no house
        /// built); without it, the house's by its number.
        /// </summary>
        public void Play(HandAct act, Component at = null)
        {
            bool on = act.GoesOn(m_Act);
            bool same = on && act.Index == m_Act.Index;
            m_Flips |= same && act.Job == HandJob.Keys && act.Count != m_Act.Count;
            m_Act = act;
            m_Presses &= act.Job is HandJob.Ready or HandJob.Press;
            // (a thing not there yet — a house still building for who has just come in — is looked for until it is)
            bool found = act.Job is HandJob.None || (act.Job == HandJob.Keys ? m_Terminal != null : m_Thing != null);
            if (same && found) return;
            m_Thing = act.Job is HandJob.None or HandJob.Keys ? null : at as Interactable ?? Interactable.Find(act.Kind, act.Index);
            m_Terminal = act.Job == HandJob.Keys ? at as SecurityTerminal ?? SecurityTerminal.Find(act.Index) : null;
            // (a number of another house, on a peer that has not built this one yet: across the building)
            if (at == null && m_Thing != null && FlatMath.Distance(m_Thing.Point, m_Rig.transform.position) > Farthest) m_Thing = null;
            m_Side = 0;
            if (m_Thing != null) m_Thing.HandFor(m_Rig.transform.position, false, out m_Side);
            if (same && m_Thing == null && m_Terminal == null) return;
            if (on && found) return; // (ready at the next key: the hand glides over)
            m_Time = 0f;
            m_Mark++;
            m_Tapped = m_LetGo = m_Types = false;
            m_Flips = act.Job == HandJob.Keys; // (its first touch wakes the terminal)
            m_Lingers = 0f;
            m_OnKnob = m_AtKnob = false;
            m_HoldsAt = -1;
            m_Opens = m_Thing != null && m_Thing.OpenShare < 0.5f;
            m_Share = act.Job == HandJob.Screws ? act.Count / (float)HandAct.Steps : 0f;
            Stretch = m_Thing != null ? StretchTo(act.Left, m_Thing.HandOn(act.Job, m_Side).Point) : 0f;
            m_Near = false;
            ReachTime = act.Job switch
            {
                HandJob.Ready => ReadyTime,
                HandJob.Keys => Settings.KeysTime,
                _ => HandWorkRules.Reach(m_Thing != null ? DistanceTo(m_Thing.HandOn(act.Job, m_Side).Point) : 0f, Settings),
            };
            if (act.Job == HandJob.Ready) m_ReadyAt = ReadyPlace(m_Thing != null ? m_Thing.HandOn(HandJob.Press, m_Side) : default);
        }

        /// <summary>The hand comes up to a keypad unhurried, seconds; a tool goes to its thing in, seconds.</summary>
        const float ReadyTime = 0.4f, ToolTime = 0.32f;

        /// <summary>Nothing is used from farther off than this, metres.</summary>
        const float Farthest = 5f;

        /// <summary>How far a place is from a hand's shoulder, in arm's lengths.</summary>
        internal float StretchTo(bool left, Vector3 point) =>
            m_Rig.Reach.ArmNow(left, out var shoulder, out float arm) ? (point - shoulder).magnitude / arm : 0f;

        /// <summary>How far a place is from the fingers of the act's hand, metres.</summary>
        float DistanceTo(Vector3 point)
        {
            var hand = m_Act.Left ? m_Rig.m_HandL : m_Rig.HandR;
            return hand == null ? 0f : Mathf.Max(0f, (point - hand.position).magnitude - HandLength * m_Rig.transform.lossyScale.y);
        }

        /// <summary>From the wrist to where the fingers take a thing, metres.</summary>
        const float HandLength = 0.13f;

        static Vector3 ReadyPlace(in HandPlace key) => key.Point + key.Normal * HandWorkRules.ReadyOff + Vector3.down * HandWorkRules.ReadyUnder;

        /// <summary>
        /// One frame of it, before the rig is posed: the hands sent to where they are wanted. <paramref name="share"/>: how
        /// much of a held work is done — its owner knows; NaN: played on by the act's steps, <paramref name="hold"/> seconds
        /// the whole. <paramref name="end"/> and <paramref name="tip"/>: the held tool's working end and way
        /// (<see cref="ToolAtWork"/>; none held: <paramref name="tool"/> false).
        /// </summary>
        public void Step(float dt, float share = float.NaN, float hold = 0f, bool tool = false, Vector3 end = default, Vector3 tip = default)
        {
            m_Time += dt;
            bool screws = m_Act.Job == HandJob.Screws && tool && m_Thing is VentGrille grille && grille != null && ToolReaches(grille); // (not one of a house taken down)
            m_Tool = Mathf.MoveTowards(m_Tool, screws ? 1f : 0f, dt / ToolTime);
            m_Rig.Tool.Weight = tool ? HandMotion.MinJerk(m_Tool) : 0f;
            if (m_Side < 0) return; // (no face of it is towards the person)
            switch (m_Act.Job)
            {
                case HandJob.Ready when m_Thing != null: HoldReady(dt); break;
                case HandJob.Press when m_Thing != null: Press(); break;
                case HandJob.Lever or HandJob.Shove when m_Thing != null: Open(); break;
                case HandJob.Keys when m_Terminal != null && m_Terminal.HasKeys: Type(dt); break;
                case HandJob.Keys when m_Terminal != null && m_Terminal.HasTouch: TouchScreen(dt); break;
                case HandJob.Keys when m_Terminal != null && m_Terminal.HasDial: TurnKnob(dt); break;
                case HandJob.Screws when screws:
                    m_Share = float.IsNaN(share) ? UnscrewPlan.Follow(m_Share, hold > 0f ? dt / hold : 0f, m_Act.Count) : share;
                    Unscrew((VentGrille)m_Thing, end, tip);
                    break;
            }
        }

        bool m_ToolReaches;

        /// <summary>
        /// The arm gets the tool to where it is now on its way from screw to screw (not to the next screw: down to the lower ones
        /// the body goes along with it), or near it — farther off (the person has walked away) it stays in the hand.
        /// </summary>
        bool ToolReaches(VentGrille grille) =>
            m_ToolReaches = m_Side >= 0 && StretchTo(false, ToolAt(grille, UnscrewPlan.At(m_Share), out _)) <= HandWorkRules.ToolReach(m_ToolReaches);

        /// <summary>The tool's end now: on a screw, or on its way to it from the one before (<paramref name="way"/> of it gone), drawn back a little.</summary>
        Vector3 ToolAt(VentGrille grille, in UnscrewPlan.Moment now, out float way)
        {
            way = now.From < 0 ? 1f : HandMotion.MinJerk(now.Way);
            var from = grille.Screw(Mathf.Max(0, now.From), m_Side);
            return Vector3.Lerp(from, grille.Screw(now.Screw, m_Side), way) + grille.HandOn(HandJob.Screws, m_Side).Normal * (LiftOff * Mathf.Sin(way * Mathf.PI));
        }

        ReachPace Quick => new() { Time = ReachTime, Mark = m_Mark, Steady = true };

        /// <summary>The finger before the key the eyes are on, off its face and under its symbol, gliding from key to key.</summary>
        void HoldReady(float dt)
        {
            var key = m_Thing.HandOn(HandJob.Press, m_Side);
            m_ReadyAt = Vector3.Lerp(m_ReadyAt, ReadyPlace(key), 1f - Mathf.Exp(-HandWorkRules.ReadyFollow * dt));
            m_Rig.Reach.Touch(m_Act.Left, m_ReadyAt, key.Normal, HandShape.Point, pace: AtKeys);
        }

        /// <summary>At a keypad: the body bends to a low one with the first key pressed (not for a look at it) and stays so from key to key.</summary>
        ReachPace AtKeys
        {
            get
            {
                var pace = Quick;
                pace.Stoops = m_Presses;
                if (m_Presses) pace.Lean = HandWorkRules.PressLean;
                return pace;
            }
        }

        /// <summary>The finger to the key and in; the cap goes in under it.</summary>
        void Press()
        {
            m_Presses = true;
            var key = m_Thing.HandOn(HandJob.Press, m_Side);
            m_Rig.Reach.Touch(m_Act.Left, key.Point, key.Normal, HandShape.Point, pace: AtKeys);
            if (!m_Tapped && m_Time >= ReachTime)
            {
                m_Tapped = true;
                m_Rig.Reach.Tap(m_Act.Left);
            }
            float pressed = m_Rig.Reach.Pressed(m_Act.Left);
            if (pressed > 0f) m_Thing.HandWorks(m_Side, pressed);
        }

        /// <summary>
        /// A door: the fist on its lever, turning it down, or the palm on the leaf — and along with the leaf until the act
        /// is over or the leaf has gone out of reach. From farther off the open hand is held out to it until the body has
        /// stepped near enough, or the leaf that is pulled shut has come to it (<see cref="HandWorkRules.HeldOut"/>).
        /// </summary>
        void Open()
        {
            if (m_LetGo) return;
            if (m_Opens && m_Act.Job == HandJob.Lever) m_Thing.HandWorks(m_Side, HandWorkRules.Lever(m_Time - ReachTime, Settings));
            var on = m_Thing.HandOn(m_Act.Job, m_Side);
            if (!m_Rig.Reach.ArmNow(m_Act.Left, out var shoulder, out float arm)) return;
            Stretch = (on.Point - shoulder).magnitude / arm;
            m_Near |= Stretch <= HandWorkRules.DoorReach;
            // (as bent as it will be this frame: a leaf that passes edge-on folds the wrist over in one or two)
            float was = m_Bent;
            m_Bent = m_Rig.Reach.WristBend(m_Act.Left);
            if (m_Near && m_Time > ReachTime && Stretch > HandWorkRules.DoorReach + Slack
                || m_Time > ReachTime + HandWorkRules.TouchTime && m_Bent + Mathf.Max(0f, m_Bent - was) > HandWorkRules.WristMost) { m_LetGo = true; return; }
            var pace = Quick;
            pace.Lean = HandWorkRules.DoorLean;
            pace.HeldOut = HandWorkRules.HeldOut(Stretch);
            if (m_Act.Job == HandJob.Lever && on.Radius > 0f) m_Rig.Reach.Grip(m_Act.Left, on.Point, on.Along, on.Normal, on.Radius, pace);
            else m_Rig.Reach.Touch(m_Act.Left, on.Point, on.Normal, HandShape.Flat, palm: true, pace: pace);
        }

        /// <summary>A leaf is let go this much farther out than it is taken (in arm's lengths): the body's sway does not open the hand.</summary>
        const float Slack = 0.08f;

        /// <summary>
        /// A grille's screws: the tool from one to the next, lifted off between them, turning each out a wrist's turn at a
        /// time; the other hand holds the grille by a louvre at its side, a low one when the screws are low — at the last screw,
        /// low on the left, it rests on the thigh: that arm held up to a louvre hid the screw from its own eyes.
        /// </summary>
        void Unscrew(VentGrille grille, Vector3 end, Vector3 tip)
        {
            var now = UnscrewPlan.At(m_Share);
            grille.ShowScrews(m_Share, m_Side);
            var normal = grille.HandOn(HandJob.Screws, m_Side).Normal;
            m_Rig.Tool.Point = ToolAt(grille, now, out float way);
            // (over to the screw beside it the trunk goes at once; down to the lower ones, along with the tool)
            m_Rig.Tool.LeansFor = now.Screw == 2 ? m_Rig.Tool.Point : grille.Screw(now.Screw, m_Side);
            m_Rig.Tool.Into = -normal;
            m_Rig.Tool.Spin = now.Turned > 0f || now.From < 0 ? UnscrewPlan.Wrist(now.Turned) : Mathf.Lerp(UnscrewPlan.Wrist(1f), UnscrewPlan.Wrist(0f), way);
            (m_Rig.Tool.SpinFrom, m_Rig.Tool.SpinTo) = (UnscrewPlan.Wrist(0f), UnscrewPlan.Wrist(1f));
            m_Rig.Tool.End = end;
            m_Rig.Tool.Tip = tip;
            float floor = m_Rig.transform.position.y;
            bool low = UnscrewPlan.Kneels(m_Share) && HandWorkRules.Kneels(grille.Corner(UnscrewPlan.Screws - 1, m_Side).y - floor), right = UnscrewPlan.Column(m_Share) > 0.5f;
            m_Rig.Tool.Lean = low ? UnscrewPlan.LeanKneeling : UnscrewPlan.LeanStanding;
            int at = (low ? 2 : 0) + (right ? 1 : 0);
            if (at != m_HoldsAt) { m_HoldsAt = at; m_Mark++; }
            if (low && !right) RestOnThigh();
            else m_Rig.Reach.Grip(true, grille.Slat(floor + (low ? HoldsKneeling : HoldsStanding), right ? HoldsRight : HoldsLeft, m_Side), Vector3.Cross(Vector3.up, normal), normal, SlatHalf, new ReachPace { Mark = m_Mark, Lean = SlatLean });
        }

        /// <summary>The left hand flat on its thigh, as the body has it (the knees are bent: down on them) — the trunk does not bend for it: the other hand works.</summary>
        void RestOnThigh()
        {
            if (m_Rig.m_ThighL == null || m_Rig.m_ShinL == null) return;
            var hip = m_Rig.m_ThighL.position;
            var way = m_Rig.m_ShinL.position - hip;
            var top = Vector3.ProjectOnPlane(Vector3.up, way).normalized;
            m_Rig.Reach.Touch(true, hip + way * OnThigh + top * (ThighHalf * m_Rig.transform.lossyScale.y), top, HandShape.Flat, true, pace: new ReachPace { Mark = m_Mark, Lean = 1f });
        }

        // where on the thigh the hand rests: a share of the way from the hip to the knee, and the trouser leg's half there, metres
        const float OnThigh = 0.38f, ThighHalf = 0.075f;

        /// <summary>How far the tool is drawn back towards the body on its way from one screw to the next, metres: along the wall the arm was too short for it.</summary>
        const float LiftOff = 0.15f;

        // the free hand on a grille's louvre: how high over the floor (standing, kneeling) and how far to the person's right of
        // its middle (at the left screws, at the right ones), half a louvre's thickness, metres; how far the trunk leans for it, degrees
        const float HoldsStanding = 1.15f, HoldsKneeling = 0.72f, HoldsLeft = -0.38f, HoldsRight = -0.08f, SlatHalf = 0.007f, SlatLean = 12f;

        /// <summary>
        /// Both hands on the keys: the index fingers on their home keys, the wrists low, a finger down at a time. Until the
        /// body is near enough (it walks up, or sits down in the chair and rolls up) the arms are left as they are; on one's
        /// feet the trunk bows over the desk for them. At a map they only lie there, an index finger pressing a key for every floor flipped.
        /// </summary>
        void Type(float dt)
        {
            m_KeyLeft += dt;
            m_KeyRight += dt;
            var keys = m_Terminal.Keyboard;
            float size = m_Rig.transform.lossyScale.y;
            for (int i = 0; i < 2; i++)
                if (!m_Rig.Reach.ArmNow(i == 0, out var shoulder, out float arm)
                    || (keys.TransformPoint(new Vector3(i == 0 ? -HomeKey : HomeKey, 0f, 0f)) - shoulder).magnitude > arm * HandWorkRules.KeysReach(m_Rig.AtDesk, m_Types))
                {
                    m_Time = 0f;
                    m_Types = false;
                    return;
                }
            m_Types = true;
            if (m_Flips && m_Rig.Reach.There(m_Act.Left))
            {
                m_Flips = false;
                if (m_Act.Left) m_KeyLeft = TypingRules.Again(m_KeyLeft);
                else m_KeyRight = TypingRules.Again(m_KeyRight);
            }
            float after = m_Rig.AtDesk ? 0f : BowsFirst;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                if (!m_Rig.Fingers.Axes(left, out var alongLocal, out var palmLocal)) return;
                float time = m_Time - after - ReachTime;
                var hand = m_Terminal.TypedAt ? TypingRules.At(time, left, m_Act.Count > 0) : TypingRules.Resting(time, left, left ? m_KeyLeft : m_KeyRight);
                var shape = TypingRules.Shape(hand);
                var ahead = Quaternion.AngleAxis(left ? HandsIn : -HandsIn, keys.up) * keys.forward;
                var along = Quaternion.AngleAxis(FingersDown, Vector3.Cross(keys.up, ahead)) * ahead;
                var palm = Quaternion.AngleAxis(FingersDown, Vector3.Cross(keys.up, ahead)) * -keys.up;
                var turn = HandContact.Turn(alongLocal, palmLocal, along, palm);
                // (the wrist by the resting finger: the one that types goes down from it)
                var tip = m_Rig.Fingers.Tip(left, TypingRules.Shape(default)) * size;
                var home = keys.TransformPoint(new Vector3((left ? -HomeKey : HomeKey) + hand.Off.x * SwayAlong, OverKeys - hand.Down * KeyTravel, hand.Off.y * SwayAcross));
                m_Rig.Reach.Want(left, HandContact.Wrist(home, turn, tip), turn, shape: shape, pace: new ReachPace { Time = ReachTime, After = after, Mark = m_Mark, Lean = HandWorkRules.KeysLean });
            }
        }

        /// <summary>
        /// A kiosk's screen: for every flip of what it shows the right index finger comes up and touches it — on its right half, or
        /// on the left for the one before —, stays before it a moment for the next one, and the arm hangs again while one reads.
        /// </summary>
        void TouchScreen(float dt)
        {
            m_Lingers = m_Flips ? HandWorkRules.TouchLingers : Mathf.Max(0f, m_Lingers - dt);
            var on = m_Terminal.TouchOn(m_Act.Left);
            if (m_Lingers <= 0f || StretchTo(false, on.Point) > HandWorkRules.ScreenReach) return; // (not there yet: the body walks up)
            if (!m_Rig.Reach.Reaching(false) || m_TouchesLeft != m_Act.Left)
            {
                m_Mark++;
                m_ReadyAt = on.Point;
                m_TouchesLeft = m_Act.Left;
            }
            bool touches = m_Flips || m_Rig.Reach.Tapping(false);
            m_ReadyAt = Vector3.Lerp(m_ReadyAt, touches ? on.Point : on.Point + on.Normal * HandWorkRules.ReadyOff, 1f - Mathf.Exp(-HandWorkRules.ReadyFollow * dt));
            m_Rig.Reach.Touch(false, m_ReadyAt, on.Normal, HandShape.Point, pace: new ReachPace { Time = ScreenTime, Mark = m_Mark, Steady = true, Lean = HandWorkRules.DoorLean });
            if (!m_Flips || m_Rig.Reach.Tapping(false) || !m_Rig.Reach.There(false) || (m_ReadyAt - on.Point).sqrMagnitude > OnScreen * OnScreen) return;
            m_Flips = false;
            m_Rig.Reach.Tap(false);
        }

        /// <summary>A finger this near to the screen's place touches it, metres.</summary>
        const float OnScreen = 0.006f;

        /// <summary>The finger comes up to a kiosk's screen in, seconds: from the hip to its far half in less, the hand was flung there.</summary>
        const float ScreenTime = 0.5f;

        /// <summary>
        /// A charging room's power dial, crouched before it: the right hand takes the knob as one comes to it and for every turn of its
        /// setting, and turns with it — the knob waits for the hand (<see cref="SecurityTerminal.HandAtKnob"/>) —, stays on it a moment for
        /// the next one, then waits open beside it while one reads the pointer it hid.
        /// </summary>
        void TurnKnob(float dt)
        {
            var knob = m_Terminal.KnobPoint;
            m_Near = StretchTo(false, knob) <= HandWorkRules.KnobReach(m_Near); // (not there yet: the body walks up, and down)
            if (m_Near && (m_Flips || m_Terminal.KnobTurns)) (m_Lingers, m_Flips) = (HandWorkRules.KnobLingers, false);
            else if (m_OnKnob && m_Rig.Reach.There(false)) m_Lingers = Mathf.Max(0f, m_Lingers - dt);
            bool holds = m_Near && m_Lingers > 0f, on = holds && m_OnKnob && m_Rig.Reach.There(false);
            m_Terminal.HandAtKnob(on);
            if (!m_Near) { m_OnKnob = m_AtKnob = false; return; }
            bool comes = !m_AtKnob || !m_Rig.Reach.Reaching(false);
            if (comes || holds != m_OnKnob) m_KnobTime = comes ? ToKnob : holds ? BackToKnob : OffKnob;
            (m_OnKnob, m_AtKnob) = (holds, true);
            m_Rig.Controls.HoldDial(knob, m_Terminal.KnobOutward, SecurityTerminal.KnobRadius, m_Terminal.KnobTurn, time: m_KnobTime, beside: !holds, span: HumanMath.PowerRollSpan, by: KnobHold.Power);
        }

        // the hand to a power dial or beside it from where the arm hangs (the knob waits a little longer than that), back to the knob from beside
        // it, and off it, seconds
        const float ToKnob = 0.7f, BackToKnob = 0.22f, OffKnob = 0.35f;

        /// <summary>On one's feet the trunk bows over the desk this long before the hands go to the keys, seconds: from upright the arms went out straight through the view, which is over the desk already.</summary>
        const float BowsFirst = 0.3f;

        // the hands on a keyboard: turned in to one another and tipped down, degrees; the index fingers' home keys off its
        // middle, how far the hands sway over the rows, how high a resting fingertip is over the caps and how far a hand sinks with a stroke, metres
        const float HandsIn = 11f, FingersDown = 14f, HomeKey = 0.0285f, SwayAlong = 0.016f, SwayAcross = 0.01f, OverKeys = 0.006f, KeyTravel = 0.003f;
    }
}
