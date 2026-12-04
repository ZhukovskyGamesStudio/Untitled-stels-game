using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Level;
using Stealth.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>The player: in the car, and what E uses (see <see cref="PlayerController"/>).</summary>
    public partial class PlayerController
    {
        // ------------------------------------------------------------------ in the car

        /// <summary>The seat of the car this player sits on (0 the driver's … 3), −1 = on foot (from the car's replicated seats).</summary>
        public int SeatIndex => Vehicles.Car.Active != null ? Vehicles.Car.Active.SeatOf(ClientId) : -1;
        public bool Driving => SeatIndex == 0;

        /// <summary>Feet this far under the seat's cushion: a sitting player's eyes are ~0.8 m above it.</summary>
        public const float SeatDrop = 0.72f;
        /// <summary>
        /// The model's feet this far under the cushion when sitting: its hips (the legs' pivot, 0.92 m over the feet,
        /// <c>generate_models.LEG_PIVOT</c>) rest on the seat, so the head stays under the cab's roof (1.85 m).
        /// </summary>
        const float ModelUnderSeat = 0.85f;
        bool m_WasSeated;
        int m_LastSeat;

        /// <summary>
        /// Owner: sitting in the car the player is carried by it (looking around freely, turning with it); E gets out on the
        /// car's side. The server decides the seats (<see cref="Vehicles.Car.SitServer"/>).
        /// </summary>
        void UpdateSeat(bool menu)
        {
            var car = Vehicles.Car.Active;
            int seat = SeatIndex;
            bool seated = seat >= 0 && car.Seats[seat] != null;
            if (seated != m_WasSeated)
            {
                m_WasSeated = seated;
                // getting out beside the car
                if (!seated && car != null) TeleportOwner(car.ExitPoint(m_LastSeat), transform.rotation);
                if (seated)
                {
                    // sitting down: eyes on the road
                    Motor.ResetLook();
                    transform.rotation = Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f);
                    Motor.SetPitch(6f);
                }
                m_Controller.enabled = !seated;
                if (!seated) Stealth.Level.PassableForPlayers.Refresh(m_Controller); // (out of the seat: through desk monitors again)
                Audio.Sfx.At(Audio.Sfx.Bank?.Land, transform.position, 0.6f, Audio.Sfx.Group.Footsteps);
            }
            if (!seated) return;
            m_LastSeat = seat;
            transform.position = car.Seats[seat].position - Vector3.up * SeatDrop;
            // the body sits facing the road (turned on the seat a little at most, Motor.BodyYaw), turning with the car
            transform.rotation = Quaternion.Euler(0f, car.transform.eulerAngles.y + Motor.BodyYaw, 0f);
            // the front seats get out through their door (CarDoor: look at it, E — E is also the glovebox's button); the bed's
            // seats have no door: E anywhere
            if (seat >= 2 && !menu && !CursorMode && Controls.Pressed(GameAction.Interact))
            {
                // this press is spent: on the host the seat is freed at once, and the same E must not sit us down again
                // on the seat we are still standing on (UpdateUse runs later this frame)
                m_UseWaitRelease = true;
                Link.SendUse(UseKind.CarSeat, seat);
            }
        }

        /// <summary>
        /// Owner, before the motor: the body held while it hangs on the ladder (facing the rungs, hands and feet on them) or
        /// sits in the car (facing the road) — the mouse turns the head within <see cref="LookSettings"/>, never round the
        /// back (<see cref="PlayerMotor.LookHeld"/>). Climbing out over the top, the body is free again.
        /// </summary>
        void HoldLook()
        {
            var s = Tuning.Player.Look;
            var car = Vehicles.Car.Active;
            if (Climbing && !m_ClimbingOut && m_Ladder != null)
            {
                Motor.LookHeld = true;
                Motor.HoldYaw = Mathf.Atan2(m_Ladder.Facing.x, m_Ladder.Facing.z) * Mathf.Rad2Deg;
                Motor.HoldHead = s.LadderHead;
                Motor.HoldBody = 0f;
            }
            else if (SeatIndex >= 0 && car != null)
            {
                Motor.LookHeld = true;
                Motor.HoldYaw = car.transform.eulerAngles.y;
                Motor.HoldHead = s.SeatHead;
                Motor.HoldBody = s.SeatBody;
            }
            else Motor.LookHeld = false;
        }

        float m_NextWorkTick;

        /// <summary>
        /// Owner: the sound of the hands at work while E is held — keys tapped hacking a robot, a pick ticking in a lock, a
        /// screwdriver's ratchet at a grille (the end of it has its own sound: the robot's, the lock's, the grille's).
        /// </summary>
        Vector4 m_WorkWas;

        void WorkSounds()
        {
            var bank = Audio.Sfx.Bank;
            // only while the work goes on: a hold's progress is kept when E is let go (and shown when aiming at it again),
            // so it is the progress growing this frame that sounds, not its being there
            float hack = HackTarget != null ? HackProgress : 0f, pick = DoorTarget != null ? DoorProgress : 0f;
            float screw = UseTarget != null && UseTarget.Kind is UseKind.VentGrille or UseKind.VentGrate ? UseProgress : 0f;
            float desk = UsingTerminal != null ? TerminalHackShare : 0f; // at a hacking terminal
            bool hacking = hack > m_WorkWas.x || desk > m_WorkWas.w, picking = pick > m_WorkWas.y, screwing = screw > m_WorkWas.z;
            m_WorkWas = new Vector4(hack, pick, screw, desk);
            if (bank == null || Time.time < m_NextWorkTick) return;
            AudioClip clip = null;
            float gap = 0.3f;
            if (hacking) { clip = Audio.SoundBank.Any(bank.WorkHack); gap = 0.22f; }
            else if (picking && DoorTarget.Lock == LockKind.Electronic) { clip = Audio.SoundBank.Any(bank.WorkUnit); gap = 0.34f; }
            else if (picking) { clip = Audio.SoundBank.Any(bank.WorkPick); gap = 0.2f; }
            else if (screwing) { clip = Audio.SoundBank.Any(bank.WorkScrew); gap = 0.42f; }
            if (clip == null) return;
            m_NextWorkTick = Time.time + gap * Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.85f, 1.15f);
            Audio.Sfx.At(clip, Hands, 0.7f, Audio.Sfx.Group.Items, Stealth.Level.LevelRandom.Shared(Stealth.Level.RandomChannel.Audio).Range(0.93f, 1.07f));
        }

        /// <summary>Something in reach to use with E (a crate, the med table, a seat of the car…), or null.</summary>
        public Interactable UseTarget { get; private set; }
        /// <summary>The hint for <see cref="UseTarget"/>, whether E does something now, and the hold progress (0..1).</summary>
        public string UsePrompt { get; private set; }
        public bool UseAvailable { get; private set; }
        public float UseProgress { get; private set; }
        readonly HoldProgress<Interactable> m_UseHeld = new();
        bool m_UseWaitRelease;

        /// <summary>Owner: press (or hold) E at a crate, the med table, the workbench, a key lock, a lever, the car.</summary>
        void UpdateUse(bool holdE)
        {
            bool busy = ReviveTarget != null || HackTarget != null || DoorTarget != null || SafeTarget != null || TerminalTarget != null || StorageTarget != null
                        || Cracking != null || AtConsole != null || CursorMode || SeatIndex >= 2 || AtUpgrades || AtCamp != null; // (in a front seat: its door, the button)
            UseTarget = busy ? null : Interactable.Near(this, Hands, View);
            bool available = false;
            UsePrompt = UseTarget != null ? UseTarget.Prompt(this, out available) : null;
            UseAvailable = UseTarget != null && available;
            if (!holdE) m_UseWaitRelease = false;
            if (UseTarget == null || !UseAvailable || m_UseWaitRelease) { UseProgress = 0f; return; }
            float hold = UseTarget.HoldTime;
            bool done = hold <= 0f ? Controls.Pressed(GameAction.Interact) : holdE && m_UseHeld.Hold(UseTarget, WorkDt, hold);
            UseProgress = hold > 0f ? m_UseHeld.Of(UseTarget) / hold : 0f; // the ring is a share of the hold, not seconds
            if (!done) return;
            m_UseWaitRelease = true; // one use per press
            if (UseTarget is NameSign sign) { sign.Copy(); return; } // a showroom sign: its name into this player's clipboard, here
            if (UseTarget is VaultConsole console) { StartConsole(console); return; } // its minigame, here; the server hears when solved
            if (UseTarget.Kind == UseKind.CarBench) { AtBench = true; AtShelf = -1; return; }      // the bench opens here; its moves are asked of the server
            if (UseTarget.Kind == UseKind.CarShelf) { AtShelf = UseTarget.Index; AtBench = false; return; } // a shelf's grid, the same way
            if (UseTarget.Kind == UseKind.Workbench) { OpenUpgrades(); return; }
            if (UseTarget is CampStand stand) { OpenCamp(stand); return; }        // a camp's stand: its sheet here, the pick asked of the server   // the car upgrade bench: its screen here, the upgrades asked of the server
            Link.SendUse(UseTarget.Kind, UseTarget.Index);
        }

        /// <summary>Server: the med table raised this player's health.</summary>
        public void HealServer(int hp)
        {
            m_Health.Heal(hp);
            PublishHealth();
        }

        /// <summary>Owner: hide in the hatch or climb out (also a test hook).</summary>
        public void SetHatch(bool hide)
        {
            Link.SendHatch(hide);
        }

        /// <summary>The drawer cabinet / lockers looked at and which part (E opens or closes it), or null.</summary>
        public Items.Storage StorageTarget { get; private set; }
        public int StoragePart { get; private set; } = -1;

        /// <summary>Owner: look right at a drawer or a locker door and press E to open or close it (the server decides).</summary>
        void UpdateStorage()
        {
            StorageTarget = null;
            StoragePart = -1;
            if (ReviveTarget != null || HackTarget != null || DoorTarget != null || SafeTarget != null || Cracking != null || Camera == null) return;
            var storage = LookTarget.At<Items.Storage>(Camera.transform, transform, m_Interaction.LookReach, m_Interaction.LookRadius, out var hit);
            if (storage == null || storage.Index < 0 || storage.Locked) return; // (a safe's door: its dial first)
            // only the very front looked at, a small drawer's too: the carcass, a glass top, the worktop offer nothing
            // (the nearest door used to answer for them — the hand showed on what does not open)
            int part = storage.PartUnder(Camera.transform.position, Camera.transform.forward);
            if (part < 0) return;
            StorageTarget = storage;
            StoragePart = part;
            if (CursorMode || !Controls.Pressed(GameAction.Interact)) return;
            Link.SendUse(UseKind.StoragePart, OpenKeys.StoragePart(storage.Index, StoragePart));
        }

        /// <summary>Locked door in reach (hold E to hack), or null.</summary>
        public AutoDoor DoorTarget { get; private set; }

        /// <summary>At the door terminal, looking at it: the storage room's door, while it is locked (hold E opens it from here).</summary>
        AutoDoor StorageDoorAtTerminal()
        {
            var t = SecurityTerminal.Near(transform.position, Hands, SecurityTerminal.Reach, View);
            if (t == null || t.Kind != TerminalKind.Doors) return null;
            var d = AutoDoor.StorageDoor;
            return d != null && !d.TerminalOpen ? d : null; // even while a worker holds it open: unlocking it is for good
        }
        public float DoorProgress { get; private set; }
        public float DoorShare => DoorProgress / m_Interaction.DoorHackTime;
    }
}
