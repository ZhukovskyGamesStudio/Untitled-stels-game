using System.Collections;
using System.Threading.Tasks;
using Stealth.Configs;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>The arrival's timings (pure): when the house is built and the earliest the car may change into its basement.</summary>
    public static class Arrival
    {
        /// <summary>The server puts the house up this long after the departure (the car is under way).</summary>
        public const float BuildAfter = 1f;
        /// <summary>The longest the server waits for the background generation after the departure before it generates the house itself.</summary>
        public const float GiveUpWaiting = 15f;
        /// <summary>Seconds the other peers get to build the house after the server has.</summary>
        public const float ClientSlack = 2.5f;

        /// <summary>
        /// The longest the car drives on waiting for a peer that has not built the house yet (P27: a peer loads the house's
        /// content first — a cold disk after a restart is slow), then its light (<see cref="LightWait"/>) and its rooms'
        /// pictures (<see cref="PicturesWait"/>). Past it the
        /// car arrives all the same.
        /// </summary>
        public const float MostPeerWait = 60f + LightWait + PicturesWait;

        /// <summary>
        /// The longest a peer waits for its house's bounce light (RoomGIField.LightReady) before it says the house is
        /// built: the car drives on and a new session stays black meanwhile (a hospital's solve took 12 s, 2026-12-14;
        /// its lamp shadows after it are given to the graphics card a share a frame, as much as the frames stay short with: a big house is seven seconds of an RTX 3070's work).
        /// </summary>
        public const float LightWait = 60f;

        /// <summary>
        /// The longest a peer then waits for its rooms' reflection pictures (RoomProbeField.PicturesReady), taken a view a
        /// frame while the car drives on: about 0.1–0.15 s a room at 60 frames a second.
        /// </summary>
        public const float PicturesWait = 45f;

        /// <summary>
        /// Whether the car may change into the basement: every peer says it has built this house (<paramref name="built"/>:
        /// each player's last built house seed), or the server has waited long enough (pure).
        /// </summary>
        public static bool PeersReady(int seed, System.Collections.Generic.IEnumerable<int> built, double waited)
        {
            if (waited >= MostPeerWait) return true;
            foreach (int b in built) if (b != seed) return false;
            return true;
        }

        /// <summary>The earliest change into the basement: no sooner than the drive's own length, late enough for every peer to build the house.</summary>
        public static double SwapAt(double departed, double built, float driveTime) =>
            System.Math.Max(departed + driveTime, built + ClientSlack);
    }
}
