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
    /// The player: in the car, and what E uses (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerUseActions
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;

        readonly PlayerController m_Player;

        internal PlayerUseActions(PlayerController owner)
        {
            m_Player = owner;
        }

        /// <summary>
        /// The model's feet this far under the cushion when sitting: its hips (the legs' pivot, 0.92 m over the feet,
        /// <c>generate_models.LEG_PIVOT</c>) rest on the seat, so the head stays under the cab's roof (1.85 m).
        /// </summary>
        internal const float ModelUnderSeat = 0.85f;

        bool m_WasSeated;

        int m_LastSeat;

        /// <summary>Owner: asked to get out through the seat's own door (<see cref="Vehicles.CarDoor"/>), not to get up inside the car.</summary>
        bool m_OutByDoor;

        /// <summary>Owner: taken from the seat to another place: there is no getting out beside the car.</summary>
        internal void ForgetSeat() => (m_WasSeated, m_OutByDoor) = (false, false);

        /// <summary>
        /// Owner: sitting in the car the player is carried by it (looking around freely, turning with it); E gets up inside the
        /// van, or out on the car's side. The server decides the seats (<see cref="Vehicles.Car.SitServer"/>).
        /// </summary>
        internal void UpdateSeat()
        {
            var car = TheCar;
            int seat = m_Player.SeatIndex;
            bool seated = seat >= 0 && car.Seats[seat] != null;
            if (seated != m_WasSeated)
            {
                m_WasSeated = seated;
                // getting up inside the van, or out beside the car
                if (!seated && car != null)
                {
                    var stand = m_OutByDoor ? null : car.StandPoint(m_LastSeat);
                    m_Player.Placement.TeleportOwner(stand ?? car.ExitPoint(m_LastSeat), m_Player.transform.rotation);
                }
                m_OutByDoor = false;
                if (seated)
                {
                    m_LastSeat = seat;
                    FaceAhead(car, seat);
                }
                m_Player.Controller.enabled = !seated;
                Audio.Sfx.At(Audio.Sfx.Bank?.Land, m_Player.transform.position, 0.6f, Audio.Sfx.Group.Footsteps);
            }
            if (!seated) return;
            if (m_LastSeat != seat)
            {
                // moved over to another seat (one that faces another way — the couch from the front: the look with it)
                m_OutByDoor = false;
                Audio.Sfx.At(Audio.Sfx.Bank?.Land, car.Seats[seat].position, 0.6f, Audio.Sfx.Group.Footsteps);
                if (Mathf.Abs(Mathf.DeltaAngle(car.SeatYaw(m_LastSeat), car.SeatYaw(seat))) > 1f) FaceAhead(car, seat);
            }
            m_LastSeat = seat;
            m_Player.transform.position = car.Seats[seat].position - Vector3.up * PlayerController.SeatDrop;
            // the body sits facing the seat's way (turned on the seat a little at most, Motor.BodyYaw), turning with the car
            m_Player.transform.rotation = Quaternion.Euler(0f, car.SeatYaw(seat) + m_Player.Motor.BodyYaw, 0f);
        }

        /// <summary>Just sat down: eyes straight ahead of the seat — on the road, from the couch on its screen.</summary>
        void FaceAhead(Vehicles.Car car, int seat)
        {
            m_Player.Motor.ResetLook();
            m_Player.transform.rotation = Quaternion.Euler(0f, car.SeatYaw(seat), 0f);
            m_Player.Motor.SetPitch(car.SeatPitch(seat));
        }

        /// <summary>
        /// One sitting here gets up with E at nothing: from the van's seats into its walkway, from the pickup's bed; its cab
        /// seats are left through their doors only. Nobody gets up on the drive to the next house.
        /// </summary>
        internal static bool GetsUp(int seat) =>
            TheCar is not { Scripted: true } && (seat >= 2 || (seat >= 0 && TheCar != null && TheCar.StandPoint(seat) != null));

        /// <summary>The same for the seat this player is on now (the HUD's hint).</summary>
        public bool GetsUpHere => GetsUp(m_Player.SeatIndex);

        /// <summary>
        /// Owner, before the motor: the body held while it hangs on the ladder (facing the rungs, hands and feet on them) or
        /// sits in the car (facing the seat's way) — the mouse turns the head within <see cref="LookSettings"/>, never round the
        /// back (<see cref="PlayerMotor.LookHeld"/>). Climbing out over the top, the body is free again.
        /// </summary>
        internal void HoldLook()
        {
            var s = Tuning.Player.Look;
            var car = TheCar;
            if (m_Player.Climbing && !m_Player.Placement.ClimbingOut && m_Player.Placement.Ladder != null)
            {
                m_Player.Motor.LookHeld = true;
                m_Player.Motor.HoldYaw = Mathf.Atan2(m_Player.Placement.Ladder.Facing.x, m_Player.Placement.Ladder.Facing.z) * Mathf.Rad2Deg;
                m_Player.Motor.HoldHead = s.LadderHead;
                m_Player.Motor.HoldBody = 0f;
            }
            else if (m_Player.SeatIndex >= 0 && car != null)
            {
                m_Player.Motor.LookHeld = true;
                m_Player.Motor.HoldYaw = car.SeatYaw(m_Player.SeatIndex);
                m_Player.Motor.HoldHead = s.SeatHead;
                m_Player.Motor.HoldBody = s.SeatBody;
            }
            else m_Player.Motor.LookHeld = false;
        }

        float m_NextWorkTick;

        /// <summary>
        /// Owner: the sound of the hands at work while E is held — keys tapped hacking a robot, a pick ticking in a lock, a
        /// screwdriver's ratchet at a grille (the end of it has its own sound: the robot's, the lock's, the grille's).
        /// </summary>
        Vector4 m_WorkWas;

        internal void WorkSounds()
        {
            var bank = Audio.Sfx.Bank;
            // only while the work goes on: a hold's progress is kept when E is let go (and shown when aiming at it again),
            // so it is the progress growing this frame that sounds, not its being there
            float hack = m_Player.HackTarget != null ? m_Player.HackProgress : 0f, pick = m_Player.DoorTarget != null ? m_Player.DoorProgress : 0f;
            float screw = m_Player.UseTarget != null && m_Player.UseTarget.Kind is UseKind.VentGrille or UseKind.VentGrate ? m_Player.UseProgress : 0f;
            float desk = m_Player.UsingTerminal != null ? m_Player.TerminalHackShare : 0f; // at a hacking terminal
            bool hacking = hack > m_WorkWas.x || desk > m_WorkWas.w, picking = pick > m_WorkWas.y, screwing = screw > m_WorkWas.z;
            m_WorkWas = new Vector4(hack, pick, screw, desk);
            if (bank == null || Time.time < m_NextWorkTick) return;
            AudioClip clip = null;
            float gap = 0.3f, heard = 0f;
            var noise = Tuning.Player.Noise;
            if (hacking) { clip = Audio.SoundBank.Any(bank.WorkHack); gap = 0.22f; heard = desk > 0f ? noise.HackRadius : 0f; } // (by hand it is silent: the robot under the hands would hear it and turn)
            else if (picking && m_Player.DoorTarget.Lock == LockKind.Electronic) { clip = Audio.SoundBank.Any(bank.WorkUnit); gap = 0.34f; heard = noise.PickRadius; }
            else if (picking) { clip = Audio.SoundBank.Any(bank.WorkPick); gap = 0.2f; heard = noise.PickRadius; }
            else if (screwing) { clip = Audio.SoundBank.Any(bank.WorkScrew); gap = 0.42f; heard = noise.ScrewRadius; }
            m_Player.Noise.WorkNoise(heard);
            if (clip == null) return;
            m_NextWorkTick = Time.time + gap * Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.85f, 1.15f);
            Audio.Sfx.At(clip, m_Player.Hands, 0.7f, Audio.Sfx.Group.Items, Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.93f, 1.07f));
        }

        readonly HoldProgress<Interactable> m_UseHeld = new();
        System.Func<Interactable, bool> m_Takes;

        internal bool UseWaitRelease;

        /// <summary>Owner: press (or hold) E at a crate, the med table, the workbench, a key lock, a lever, the car.</summary>
        internal void UpdateUse(bool holdE)
        {
            bool busy = m_Player.ReviveTarget != null || m_Player.HackTarget != null || m_Player.DoorTarget != null || m_Player.SafeTarget != null || m_Player.TerminalTarget != null || m_Player.StorageTarget != null
                        || m_Player.FurnitureHit.Strikes || m_Player.Cracking != null || m_Player.AtConsole != null || m_Player.CursorMode || m_Player.AtUpgrades || m_Player.AtCamp != null;
            m_Player.UseTarget = busy ? null : ReachSearch.Nearest(m_Player.transform.position, m_Player.Hands, float.PositiveInfinity, m_Player.View,
                m_Takes ??= i => i.WorksFrom(m_Player.SeatIndex >= 0) && i.Usable(m_Player));
            // (among the things lying in the car — the one looked at, not the nearest: on the van's shelves they lie one over the other)
            if (m_Player.UseTarget is Vehicles.CargoPiece near && m_Player.View is { } look) m_Player.UseTarget = Vehicles.CargoPiece.LookedAt(look) ?? near;
            bool available = false;
            m_Player.UsePrompt = m_Player.UseTarget != null ? m_Player.UseTarget.Prompt(m_Player, out available) : null;
            m_Player.UseAvailable = m_Player.UseTarget != null && available;
            if (!holdE) UseWaitRelease = false;
            // E at nothing else gets one up (GetsUp); out of the car a front seat's door leads (CarDoor: look at it, E)
            if (GetsUp(m_Player.SeatIndex) && m_Player.UseTarget == null && !m_Player.CursorMode && !UseWaitRelease && Controls.Pressed(GameAction.Interact))
            {
                UseWaitRelease = true;
                m_Player.UseProgress = 0f;
                m_OutByDoor = false;
                Use(UseKind.CarSeat, m_Player.SeatIndex);
                return;
            }
            if (m_Player.UseTarget == null || !m_Player.UseAvailable || UseWaitRelease) { m_Player.UseProgress = 0f; return; }
            float hold = m_Player.UseTarget.HoldTime;
            bool done = hold <= 0f ? Controls.Pressed(GameAction.Interact) : holdE && m_UseHeld.Hold(m_Player.UseTarget, m_Player.Loadout.WorkDt, hold);
            m_Player.UseProgress = hold > 0f ? m_UseHeld.Of(m_Player.UseTarget) / hold : 0f; // the ring is a share of the hold, not seconds
            if (hold > 0f && holdE) m_Player.HandWork.Works(m_Player.UseTarget, done ? 1f : m_Player.UseProgress); // (done, its count is back at nothing)
            if (!done) return;
            UseWaitRelease = true; // one use per press
            if (m_Player.UseTarget is NameSign sign) { sign.Copy(); return; } // a showroom sign: its name into this player's clipboard, here
            if (m_Player.UseTarget is VaultConsole console) { m_Player.VaultPanels.StartConsole(console); return; } // its minigame, here; the server hears when solved
            if (m_Player.UseTarget.Kind == UseKind.CarBench) { m_Player.AtBench = true; return; }      // the bench opens here; its moves are asked of the server
            if (m_Player.UseTarget.Kind == UseKind.CarCrates) { m_Player.AtCrates = true; return; }    // the crates open here, the same way
            if (m_Player.UseTarget.Kind == UseKind.Workbench) { m_Player.UpgradeBench.OpenUpgrades(); return; }   // the car upgrade bench: its screen here, the upgrades asked of the server
            if (m_Player.UseTarget is CampStand stand) { m_Player.CampStands.OpenCamp(stand); return; }        // a camp's stand: its sheet here, the pick asked of the server
            if (m_Player.UseTarget is Vehicles.CarTerminal terminal && !terminal.Ask()) return; // the car's terminal: the AI answers here; the server only gives an errand
            if (m_Player.UseTarget.Kind == UseKind.CarOut) m_OutByDoor = true;
            if (m_Player.UseTarget.Kind == UseKind.SafeKey) m_Player.Noise.WorkNoise(Tuning.Player.Noise.KeysRadius); // (a key of a keypad: a wrong code's clank is the server's, GameCodeSafes)
            if (hold > 0f) Use(m_Player.UseTarget.Kind, m_Player.UseTarget.Index); // (the hands were at it all along)
            else m_Player.HandWork.Use(m_Player.UseTarget);
        }

        /// <summary>Owner: a thing used, asked of the server; the HUD's speaker shows how loud it is (the server makes the robots' noise when it is done).</summary>
        internal void Use(UseKind kind, int index)
        {
            m_Player.Noise.ShowNoise(UseNoise.Radius(kind, Tuning.Player.Noise));
            m_Player.Link.SendUse(kind, index);
        }

        /// <summary>Server: a cure (the med table, a medkit, a bandage) took traumas off this player.</summary>
        public void HealServer(Cure cure)
        {
            if (m_Player.Downed) return;
            m_Player.Vitals.HurtServer(TraumaRules.Heal(m_Player.Traumas, cure));
        }

        /// <summary>Owner: hide in the hatch or climb out (also a test hook).</summary>
        public void SetHatch(bool hide)
        {
            m_Player.Link.SendHatch(hide);
        }

        /// <summary>Owner: look right at a drawer or a locker door and press E to open or close it (the server decides).</summary>
        internal void UpdateStorage()
        {
            m_Player.StorageTarget = null;
            m_Player.StoragePart = -1;
            if (m_Player.FurnitureHit.Strikes) return;
            if (m_Player.ReviveTarget != null || m_Player.HackTarget != null || m_Player.DoorTarget != null || m_Player.SafeTarget != null || m_Player.Cracking != null || m_Player.Camera == null) return;
            var storage = LookTarget.At<Items.Storage>(m_Player.Camera.transform, m_Player.transform, m_Player.Interaction.LookReach, m_Player.Interaction.LookRadius, out var hit);
            if (storage == null || storage.Index < 0 || storage.Locked) return; // (a safe's door: its dial first)
            // only the very front looked at, a small drawer's too: the carcass, a glass top, the worktop offer nothing
            // (the nearest door used to answer for them — the hand showed on what does not open)
            int part = storage.PartUnder(m_Player.Camera.transform.position, m_Player.Camera.transform.forward);
            if (part < 0) return;
            m_Player.StorageTarget = storage;
            m_Player.StoragePart = part;
            if (m_Player.CursorMode || !Controls.Pressed(GameAction.Interact)) return;
            m_Player.HandWork.Use(storage.PartAt(part));
        }

        /// <summary>At the door terminal, looking at it: the storage room's door, while it is locked (hold E opens it from here).</summary>
        internal AutoDoor StorageDoorAtTerminal()
        {
            var t = SecurityTerminal.Near(m_Player.transform.position, m_Player.Hands, SecurityTerminal.Reach, m_Player.View);
            if (t == null || t.Kind != TerminalKind.Doors) return null;
            var d = AutoDoor.StorageDoor;
            return d != null && !d.TerminalOpen ? d : null; // even while a worker holds it open: unlocking it is for good
        }
    }
}
