using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The car's unique upgrades that do something (server-decided, replicated by the network twin): the teleport — the red
    /// button on the glovebox brings everyone to the car, then recharges on fuel put into the shredder over what the drive
    /// needs (<see cref="TeleportServer"/>, <see cref="ChargeTeleport"/>); the radio — cassettes lie in the houses, one put in
    /// plays near the car and on the drive (<see cref="InsertCassetteServer"/>, Vehicles.CarRadio).
    /// </summary>
    public sealed class GameCarExtras
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameCarExtras(GameManager owner)
        {
            m_Game = owner;
        }

        internal static int TeleportNeed => Mathf.Max(1, GameUpgradeBench.UpgradeSettings.TeleportRecharge);

        /// <summary>Peers: the server's charge, as a share 0..100.</summary>
        public void ApplyTeleportCharge(byte percent)
        {
            if (!m_Game.IsServerSide) m_Game.TeleportCharge = percent * TeleportNeed / 100; // (the server keeps its exact count)
        }

        /// <summary>Server: fuel just went into the tank — what is over the drive's need charges the button.</summary>
        internal void ChargeTeleport(int before, int added)
        {
            if (m_Game.Upgrades.Level(CarUpgrade.Teleport) <= 0) return;
            m_Game.TeleportCharge = Mathf.Min(TeleportNeed, m_Game.TeleportCharge + GameManager.OverTheNeed(before, added, m_Game.FuelNeeded));
        }

        /// <summary>Server: the teleport was just fitted (or a new run) — it comes charged.</summary>
        internal void FillTeleport() => m_Game.TeleportCharge = m_Game.Upgrades.Level(CarUpgrade.Teleport) > 0 ? TeleportNeed : 0;

        /// <summary>
        /// Server: one at a red button of the car (<see cref="Car.ReachesPanic"/>) pressed it — everyone who is up gets into a free seat of the car
        /// (beside it when the seats are taken), whoever is down is laid beside it; the button is spent until recharged.
        /// </summary>
        public void TeleportServer(PlayerController presser)
        {
            var car = TheCar;
            if (car == null || presser == null || !m_Game.TeleportReady || m_Game.DriveUntil > 0) return;
            if (!car.ReachesPanic(presser)) return;
            int n = 0;
            foreach (var p in PlayerController.All)
            {
                if (p == null || car.SeatOf(p.ClientId) >= 0 || (p.InCar && !p.Downed)) continue; // (who stands in the car is there already)
                int free = -1;
                for (int i = 0; i < car.SeatCount && free < 0 && !p.Downed; i++)
                    if (car.OccupantOf(i) == Car.Nobody) free = i;
                if (free >= 0) car.SitServer(p, free, anyDoor: true);
                else p.Placement.PlaceServer(car.ExitPoint(n % car.SeatCount) + car.transform.forward * (0.6f * (n / car.SeatCount)), car.transform.eulerAngles.y);
                n++;
            }
            m_Game.TeleportCharge = 0;
            m_Game.Banner(Loc.Pack("banner.teleport", presser.Nick));
            m_Game.Features.SoundServer(Audio.GameSound.Stun, car.transform.position + Vector3.up, presser);
        }

        /// <summary>Peers: the server's cassette.</summary>
        public void ApplyCassette(sbyte song)
        {
            if (!m_Game.IsServerSide) m_Game.Cassette = song;
        }

        /// <summary>
        /// Server: a player put a cassette from their backpack into the radio (the radio fitted, at the car): it plays; the
        /// one that was in comes out into their backpack (into the car's bed if it is full, behind the tailgate if both are).
        /// </summary>
        public void InsertCassetteServer(PlayerController player, int index)
        {
            if (player == null || m_Game.Upgrades.Level(CarUpgrade.Radio) <= 0 || !m_Game.Sewer.AtCar(player.transform.position)) return;
            var inv = player.GetComponent<PlayerInventory>();
            if (inv == null || !inv.TakeCassetteServer(index, out int song)) return;
            inv.ItemNoiseServer();
            int was = m_Game.Cassette;
            m_Game.Cassette = song;
            if (was >= 0 && !inv.GiveServer(ItemCatalog.Cassette, (byte)was))
            {
                var bed = TheCar.Bed;
                if (bed == null || !m_Game.Sewer.DropOnCarServer(ItemCatalog.Cassette, (byte)was, bed.position, player.transform.eulerAngles.y))
                    m_Game.SpawnItemServer(ItemCatalog.Cassette, (byte)was,
                        bed != null ? bed.position - bed.forward * 0.6f + Vector3.up * 0.3f : player.transform.position + Vector3.up * 0.3f, 0f);
            }
            m_Game.Banner(Loc.Pack("banner.cassette", player.Nick, "@" + ItemCatalog.CassetteKey(song)));
        }

        /// <summary>Server: a new run — the radio is empty.</summary>
        internal void ClearRadioServer() => m_Game.Cassette = -1;
    }
}
