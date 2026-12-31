using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// The player: where the player stands: placed by the server, unstuck, into a duct, up the ladder, teleports (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerPlacement
    {
        // what it takes from the run (null with no game)
        static IRunCommands Commands => Run.Commands;
        static GameReconnects Reconnects => Run.Reconnects;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static SewerLocation TheSewer => SewerLocation.Active;

        readonly PlayerController m_Player;

        internal PlayerPlacement(PlayerController owner)
        {
            m_Player = owner;
        }

        internal SewerLocation PlacedSewer;

        internal Vector3? ServerPlace;

        float m_ServerPlaceYaw;

        /// <summary>Peers: the owner's identity arrived; the server gives a player who came back their things.</summary>
        public void ApplyIdentity(string identity)
        {
            if (string.IsNullOrEmpty(identity) || identity == m_Player.Identity) return;
            m_Player.Identity = identity;
            if (m_Player.IsServer) Reconnects?.PlayerJoinedServer(m_Player);
        }

        /// <summary>Server: tell the owner where to stand (a reconnect).</summary>
        public void PlaceServer(Vector3 position, float yaw)
        {
            m_Player.Link.PlaceOwner(position, yaw);
        }

        /// <summary>Owner: the server's spot wins over the usual spawn, once the house or the sewer is built here.</summary>
        public void PlaceFromServer(Vector3 position, float yaw)
        {
            ServerPlace = position;
            m_ServerPlaceYaw = yaw;
        }

        bool m_Aside;

        /// <summary>
        /// Owner, the loading screen up: the old place is coming down and the new one is not there yet — the body waits deep
        /// under the house, where there is no gas and nobody finds it, until <see cref="PlaceOnLevelIfNeeded"/> (or the cheat's platform) puts it down.
        /// </summary>
        internal void StandAside()
        {
            if (m_Aside) return;
            m_Player.SafeCracking.LeaveAllModes();
            m_Player.UseActions.ForgetSeat();
            var at = m_Player.transform.position;
            TeleportOwner(new Vector3(at.x, SewerLocation.Origin.y, at.z), m_Player.transform.rotation);
            m_Aside = true;
        }

        /// <summary>Still aside, and there is nothing to put the body on yet (or the place failed to go up): it goes on waiting, it does not fall.</summary>
        internal bool Nowhere => m_Aside && TheSewer == null && (ActiveLevel.Layout == null || !ActiveLevel.Ready);

        internal void PlaceOnLevelIfNeeded()
        {
            if (m_Aside)
            {
                // still down there, nobody put the body anywhere: placed anew where the team is now — also in a place it stood in before (a move that failed)
                m_Player.PlacedSeed = 0;
                PlacedSewer = null;
            }
            var sewer = TheSewer;
            if (ServerPlace is Vector3 place && (sewer != null || ActiveLevel.Layout != null))
            {
                ServerPlace = null;
                PlacedSewer = sewer;
                if (ActiveLevel.Layout != null) m_Player.PlacedSeed = ActiveLevel.Layout.Seed;
                m_Player.PlacedInHatch = m_Player.InHatch;
                TeleportOwner(place, Quaternion.Euler(0f, m_ServerPlaceYaw, 0f));
                m_Player.Motor.SetPitch(0f);
                return;
            }
            if (sewer != null && !sewer.UnderHouse && sewer != PlacedSewer)
            {
                // the sewer between houses (the run's start): everyone at its spawns. A house's own sewer under it puts nobody
                // anywhere: the team goes down the exit hatch and up again by itself
                PlacedSewer = sewer;
                int slot = m_Player.Slot; // (the bunker: by one's own bed)
                TeleportOwner(sewer.SpawnFor(slot), sewer.SpawnRotation(slot));
                m_Player.Motor.SetPitch(0f);
                m_Player.SafeCracking.LeaveAllModes();
                return;
            }
            var layout = ActiveLevel.Layout;
            if (layout == null || !ActiveLevel.Ready || layout.Seed == m_Player.PlacedSeed || layout.PlayerSpawns.Count == 0) return;
            m_Player.PlacedSeed = layout.Seed;
            if (m_Player.SeatIndex >= 0)
            {
                // arriving in the car: the seat holds us, rolling in with it
                m_Aside = false;
                m_Player.PlacedInHatch = false;
                m_Player.Motor.Stamina.Refill();
                m_Player.Gas.Reset();
                return;
            }
            var spawn = layout.PlayerSpawns[m_Player.Slot % layout.PlayerSpawns.Count];
            var toHatch = layout.HatchPosition - spawn;
            toHatch.y = 0;
            TeleportOwner(spawn + Vector3.up * 0.1f, Quaternion.LookRotation(toHatch.sqrMagnitude > 0.01f ? -toHatch : Vector3.forward));
            m_Player.PlacedInHatch = false; // the team starts in the entry hatch: sit down into it again
            m_Player.Motor.SetPitch(15f);
            m_Player.Motor.Stamina.Refill();
            m_Player.Gas.Reset();
        }

        float m_UnstuckAt = -100f;

        /// <summary>Owner: "I'm stuck" — move to the nearest spot where you stand free (a cooldown keeps it from being an escape).</summary>
        public void RequestUnstuck()
        {
            if (!m_Player.IsOwner || !m_Player.IsSpawned) return;
            if (m_Player.Downed || m_Player.InHatch) return;
            float wait = m_UnstuckAt + m_Player.Interaction.UnstuckCooldown - Time.time;
            if (wait > 0f)
            {
                Commands?.ShowBanner(Loc.F("unstuck.wait", Mathf.CeilToInt(wait)));
                return;
            }
            var fallback = new List<Vector3>();
            var sewer = TheSewer;
            if (sewer != null && (!sewer.UnderHouse || m_Player.transform.position.y < LevelLayout.Underground)) // (up in the house: its own spots)
                foreach (var s in sewer.Spawns) fallback.Add(s.position);
            else if (ActiveLevel.Layout is { } layout)
            {
                int floor = LevelLayout.FloorOf(m_Player.transform.position.y);
                foreach (var p in layout.PatrolPoints)
                    if (LevelLayout.FloorOf(p.y) == floor) fallback.Add(p);
                fallback.AddRange(layout.PlayerSpawns);
            }
            if (!Unstuck.FindSpot(m_Player.transform.position, m_Player.Controller.radius, m_Player.Controller.height, fallback, out var spot))
            {
                Commands?.ShowBanner(Loc.T("unstuck.none"));
                return;
            }
            m_UnstuckAt = Time.time;
            m_Player.SafeCracking.LeaveAllModes();
            TeleportOwner(spot, m_Player.transform.rotation);
            Debug.Log($"[Player] Unstuck: moved to {spot}");
        }

        float m_LastFeetY;

        /// <summary>
        /// Owner: a crouched jump up through an open vent grate (from the crates under it): once the feet are nearly at the
        /// duct's floor the body is set on it, crouched (the motor keeps it so under the duct's low top).
        /// </summary>
        internal void IntoDuctIfJumping()
        {
            var feet = m_Player.transform.position;
            bool rising = feet.y > m_LastFeetY + 0.0005f;
            m_LastFeetY = feet.y;
            if (m_Player.Motor.Grounded || m_Player.Climbing || m_Player.Downed) return;
            var grate = VentGrate.Under(feet, m_Player.Motor.IsCrouching, rising);
            if (grate == null) return;
            var at = grate.transform.position;
            TeleportOwner(new Vector3(feet.x, at.y + LevelMetrics.CeilingBoard + 0.03f, feet.z), m_Player.transform.rotation);
            m_Player.Motor.ForceCrouch();
        }

        /// <summary>
        /// Owner, every frame before the motor: the ladder. On it when walking into it (or out over the open shaft from
        /// above, or falling down it); W climbs the way the player looks — up the shaft or down it — and S the other way
        /// (<see cref="LadderMath.LookWay"/>); Jump lets go; off at the floor below, off onto the lobby's floor at the top when the lid is open (shut, the head stops
        /// against it). Off the ladder with the keys still held, they take it again only once let go (or the body has left
        /// it): a held W used to climb straight back. While on it the motor only turns the view (it is "seated").
        /// </summary>
        /// <summary>
        /// Owner, every frame: this body passes through the other players' while either is at a ladder (<see cref="LadderMath.PassThrough"/>),
        /// and stays solid to them elsewhere. Set again each frame: switching a controller off and on forgets it.
        /// </summary>
        internal void UpdatePassThrough()
        {
            if (m_Player.Controller == null || !m_Player.Controller.enabled) return; // (seated, a ghost: no collider to pair; IgnoreCollision would complain)
            bool me = AtLadder(m_Player);
            foreach (var other in PlayerController.All)
            {
                if (other == null || other == m_Player || other.Controller == null || !other.Controller.enabled) continue;
                Physics.IgnoreCollision(m_Player.Controller, other.Controller, LadderMath.PassThrough(me, AtLadder(other)));
            }
        }

        /// <summary>On a ladder, in its shaft or at its hole (a remote body by its replicated pose and place).</summary>
        static bool AtLadder(PlayerController p)
        {
            var feet = p.transform.position;
            return p.Climbing || p.Pose == BodyPose.Ladder || ShaftLadder.At(feet) != null || ShaftLadder.AtHole(feet) != null;
        }

        internal void UpdateLadder(in PlayerInputState input, float dt)
        {
            var feet = m_Player.transform.position;
            if (!m_Player.Climbing || Ladder == null) Ladder = ShaftLadder.At(feet) ?? ShaftLadder.AtHole(feet); // the entry's or the exit's: whichever we are at
            var ladder = Ladder;
            // (flying in ghost mode, F5, a ladder never catches the body: the user 2026-12-18)
            if (ladder == null || m_Player.Downed || m_Player.InHatch || m_Player.SeatIndex >= 0 || m_Player.Ghost) { m_Player.Climbing = false; ClimbingOut = false; m_LadderLatch = false; return; }
            if (!m_Player.Climbing)
            {
                bool inZone = ladder.InZone(feet);
                var wish = m_Player.transform.forward * input.Move.y + m_Player.transform.right * input.Move.x;
                if (m_LadderLatch && (input.Move.sqrMagnitude < 0.01f || (!inZone && !LadderMath.AtHole(feet, ladder.Shaft, ladder.ShaftHalf)))) m_LadderLatch = false;
                if (m_LadderLatch) wish = Vector3.zero; // (the keys that brought it off the ladder; in the air it is still caught)
                bool fromAbove = false;
                if (LadderMath.GetsOn(inZone, wish, ladder.Facing, m_Player.Motor.Grounded, feet.y, ladder.TopY))
                {
                    m_Player.Climbing = true;
                    fromAbove = !m_Player.Motor.Grounded && feet.y > ladder.Bottom + LadderMath.FellFrom;
                }
                // from the floor above: out over the open hole, the ladder holds the body (nothing reaches for it at the edge)
                else if (LadderMath.GetsOnFromAbove(feet, ladder.Shaft, ladder.ShaftHalf, ladder.Open))
                    m_Player.Climbing = fromAbove = true;
                if (!m_Player.Climbing) return;
                ClimbingOut = false;
                m_LadderLatch = false;
                m_LadderWay = fromAbove ? -1f : 1f; // (until the look says: LadderMath.LookWay)
            }
            if (ClimbingOut)
            {
                // over the top: the body rises straight up above the rim, then stands on the top of the ladder; the player
                // steps off it himself, the way he wants (nothing carries him aside)
                var rise = LadderMath.ClimbOut(feet, ladder.Shaft.y, dt);
                if (rise.sqrMagnitude > 1e-8f && Time.time < m_ClimbOutSince + 3f) { m_Player.Controller.Move(rise); return; }
                var wish = m_Player.transform.forward * input.Move.y + m_Player.transform.right * input.Move.x;
                m_Player.Controller.Move(LadderMath.StepOff(wish, dt, ladder.FloorSide));
                var state = LadderMath.AtTop(m_Player.transform.position, ladder.Shaft, ladder.ShaftHalf, input.Jump);
                if (state != LadderMath.TopState.Standing)
                {
                    m_Player.Climbing = false; // on the floor: the motor walks on; let go: the ladder catches the fall
                    ClimbingOut = false;
                    m_LadderLatch = state == LadderMath.TopState.OnFloor;
                }
                return;
            }
            if (input.Jump || !ladder.InZone(feet)) { m_Player.Climbing = false; return; }
            // W climbs the way the player looks: up the shaft or down it
            m_LadderWay = LadderMath.LookWay(m_Player.Motor.Pitch, m_LadderWay);
            float climb = input.Move.y * m_LadderWay;
            m_Player.Controller.Move(LadderMath.Step(feet, ladder.Column, climb, dt));
            feet = m_Player.transform.position;
            if (climb > 0.1f && LadderMath.OffAtTop(feet.y, ladder.TopY, ladder.Open))
            {
                ClimbingOut = true;
                m_ClimbOutSince = Time.time;
            }
            else if (LadderMath.OffAtBottom(climb, m_Player.Controller.isGrounded, feet.y, ladder.Bottom))
            {
                m_Player.Climbing = false;
                m_LadderLatch = true;
            }
        }

        float m_LadderWay = 1f;        // W's way on the ladder (1 up, −1 down): where the player last looked, up or down

        bool m_LadderLatch;            // just off the ladder, the keys still held: no getting on by them

        internal bool ClimbingOut;

        float m_ClimbOutSince;

        internal ShaftLadder Ladder;

        public void TeleportOwner(Vector3 position, Quaternion rotation)
        {
            m_Aside = false;
            m_Player.Controller.enabled = false;
            m_Player.transform.SetPositionAndRotation(position, rotation);
            m_Player.Controller.enabled = true;
            if (m_Player.Motor != null) m_Player.Motor.ResetMotion();
            m_Player.Link.Teleport(position, rotation);
            // A teleport is not running: motion and seismic sensors must not feel it (host side; remote jumps are filtered by speed).
            m_Player.ServerLastPos = position;
            m_Player.ServerSpeed = 0f;
            m_Player.ServerVelocity = Vector3.zero;
        }
    }
}
