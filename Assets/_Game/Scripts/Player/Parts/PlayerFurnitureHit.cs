using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The owner's side of a blow that knocks a piece of furniture open (<see cref="HitRules"/>): the key held while the body
    /// steps before it and swings; let go before the blow lands, nothing happens. The blow itself is asked of the server
    /// as any use (<see cref="UseKind.FurnitureHit"/>); every peer sees the swing from the hand act (<see cref="HumanRigStrike"/>).
    /// </summary>
    public sealed class PlayerFurnitureHit
    {
        readonly PlayerController m_Player;

        internal PlayerFurnitureHit(PlayerController player) => m_Player = player;

        static FurnitureHitSettings Settings => Tuning.Player.FurnitureHit;

        /// <summary>The furniture looked at (any of it, not only a front) that one blow opens now, or null.</summary>
        public Storage Target { get; private set; }

        /// <summary>A blow is on: the swing, or getting over it.</summary>
        internal bool Strikes => m_Time >= 0f;

        /// <summary>The swing so far, 0…1 of the time the key is held; 0 when there is none.</summary>
        public float Progress => Strikes && !m_Landed ? Mathf.Clamp01(m_Time / Mathf.Max(0.01f, Settings.HoldTime)) : 0f;

        /// <summary>The body plays the blow's take: from when it stands before the piece (it walks up first).</summary>
        internal bool Swings => Strikes && !m_WalksUp;

        /// <summary>What the body does, for every peer.</summary>
        internal HandAct Act { get; private set; }

        float m_Time = -1f;    // since the key went down, seconds; under 0: no blow
        float m_Rested;        // the mouse, since it was last moved, seconds
        float m_OutBy;         // how far its parts will come at who strikes it, metres
        bool m_Landed, m_WalksUp;
        Storage m_Storage;
        HitPiece m_Piece;
        HandPlace m_On;
        HitMove m_Move;
        HitMove? m_Last;
        int m_Blows;

        /// <summary>The body still swings or follows the blow through: nothing of the player's own ends it yet.</summary>
        bool Follows => HitRules.Follows(m_Time, Settings);

        /// <summary>Owner, before the other uses: a blow struck, E is for them again and ends it.</summary>
        internal void GiveWay()
        {
            if (Strikes && !Follows && Controls.Held(GameAction.Interact)) Stop();
        }

        /// <summary>Owner, once a frame with the other uses.</summary>
        internal void UpdateHit(float dt)
        {
            if (Strikes) { GoOn(dt); return; }
            Target = Looked();
            if (Target != null && Controls.Pressed(GameAction.HitOpen)) Begin(Target);
        }

        Storage Looked()
        {
            var p = m_Player;
            if (!p.Free || p.CursorMode || p.SeatIndex >= 0 || p.ReviveTarget != null || p.HackTarget != null || p.DoorTarget != null || p.Cracking != null || p.AtConsole != null
                || p.Camera == null || p.Motor.BlockedByCeiling || !p.Motor.Grounded) return null;
            var storage = LookTarget.At<Storage>(p.Camera.transform, p.transform, p.Interaction.LookReach, p.Interaction.LookRadius);
            if (storage == null || !storage.Knockable) return null;
            storage.PieceFor(p.transform.position, out var on);
            return Vector3.Dot(p.transform.position - on.Point, on.Normal) > 0f && FlatMath.Distance(p.transform.position, on.Point) < Reach ? storage : null;
        }

        /// <summary>A blow is begun from no farther before the front than this, metres (the body walks the rest).</summary>
        const float Reach = 1.5f;

        void Begin(Storage storage)
        {
            var at = m_Player.transform.position;
            m_Storage = storage;
            m_Piece = storage.PieceFor(at, out m_On);
            m_OutBy = storage.ComesOut(m_On);
            m_Rested = LookRests;
            float before = Vector3.Dot(at - m_On.Point, m_On.Normal), back = HitRules.Before(HitMove.Kick) - before;
            float room = back > 0f ? before + m_Player.HandWork.AsFarAsItGoes(m_On.Normal * back).magnitude : float.PositiveInfinity;
            m_Move = HitRules.Pick(m_Piece, storage.Index + m_Blows, m_Last, m_Player.HandWork.BothHold, room);
            m_Last = m_Move;
            m_Blows++;
            // (a hand that holds nothing; the leg, the hip now the one, now the other)
            bool left = HitRules.ByHand(m_Move) ? m_Player.HandWork.RightHolds : (m_Blows & 1) == 0;
            Act = new HandAct(HandJob.Hit, left, UseKind.FurnitureHit, storage.Index, HitRules.Count(m_Move, m_Blows));
            m_Time = 0f;
            m_Landed = false;
            m_WalksUp = true;
        }

        void GoOn(float dt)
        {
            m_Time += dt;
            var s = Settings;
            if (m_Storage == null || m_Player.Motor.BlockedByCeiling) { Stop(); return; }
            if (m_Landed)
            {
                if (m_Time >= s.HoldTime + s.RecoverTime) Stop();
                return;
            }
            if (!Controls.Held(GameAction.HitOpen) || !m_Storage.Knockable) { Stop(); return; }
            if (m_Time < s.HoldTime) return;
            m_Landed = true;
            Target = null;
            m_Player.UseActions.Use(UseKind.FurnitureHit, m_Storage.Index);
            m_Player.Motor.AddTrauma(s.ViewShake);
        }

        /// <summary>Owner: the blow is over, or never landed.</summary>
        internal void Stop()
        {
            m_Time = -1f;
            m_Landed = m_WalksUp = false;
            Target = null;
            m_Storage = null;
            Act = default;
        }

        /// <summary>
        /// Owner, before the body moves: it steps to where the blow is struck from, straight before the front, turns to it
        /// and looks to where it lands; struck, it steps back out of the way of what comes out at it. The player's own keys take
        /// over a moment after it has landed (<see cref="HitRules.Follows"/>), their mouse the look at any time.
        /// </summary>
        internal PlayerInputState StepUp(PlayerInputState input, float dt, out bool walks)
        {
            walks = false;
            if (!Follows && (input.Move != Vector2.zero || input.Jump)) { Stop(); return input; }
            input.Move = Vector2.zero;
            input.Jump = false;
            input.Upright = true;
            if (m_Storage == null) return input;
            var body = m_Player.transform;
            if (!m_Landed)
            {
                float aside = Mathf.DeltaAngle(body.eulerAngles.y, FlatMath.Yaw(-m_On.Normal));
                body.Rotate(0f, Mathf.Clamp(aside * (1f - Mathf.Exp(-TurnEase * dt)), -TurnMost * dt, TurnMost * dt), 0f);
            }
            m_Rested = input.Look == Vector2.zero ? m_Rested + dt : 0f;
            if (!m_Landed && m_Rested >= LookRests && m_Player.Camera != null) // (between two moves of the mouse there are frames without any)
            {
                var spot = m_On.Point + Vector3.up * HitRules.Height(m_Move, m_Piece) - m_Player.Camera.transform.position;
                float down = Mathf.Atan2(-spot.y, new Vector2(spot.x, spot.z).magnitude) * Mathf.Rad2Deg, pitch = m_Player.Motor.Pitch;
                m_Player.Motor.SetPitch(pitch + HitRules.LooksBy(pitch, down) * (1f - Mathf.Exp(-LookEase * dt)));
            }
            var to = m_On.Point + m_On.Normal * HitRules.Before(m_Move) - body.position;
            to.y = 0f;
            float late = m_Time / Mathf.Max(0.01f, Settings.HoldTime);
            m_WalksUp &= to.magnitude > StandsWithin && late < SwingsBy;
            if (m_Landed) to = m_On.Normal * PartHandle.StepBack(Vector3.Dot(body.position - m_On.Point, m_On.Normal), m_OutBy);
            to = m_Player.HandWork.AsFarAsItGoes(to);
            if (to.magnitude < PlayerHandWork.Near) return input;
            walks = true;
            return m_Player.HandWork.Towards(input, to, Mathf.Min(m_Player.Motor.WalkSpeed, to.magnitude * StepEase));
        }

        /// <summary>How fast the body turns to the front (1/s, degrees a second at most), the look goes to the spot and the last step slows down, 1/s.</summary>
        const float TurnEase = 9f, TurnMost = 300f, LookEase = 6f, StepEase = 9f;

        /// <summary>The look goes to the spot once the mouse has rested this long, seconds.</summary>
        const float LookRests = 0.35f;

        /// <summary>The swing begins once the body is this near to its spot, metres, or this share of the held time has gone.</summary>
        const float StandsWithin = 0.15f, SwingsBy = 0.55f;
    }
}
