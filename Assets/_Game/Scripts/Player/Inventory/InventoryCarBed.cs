using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Vehicles;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The backpack and the car's bed (and a worker robot's bed): things onto it, off it, about on it.
    /// </summary>
    public sealed class InventoryCarBed
    {
        // what it takes from the run (null with no game)
        static Cargo Cargo => Run.Cargo;
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly PlayerInventory m_Inv;

        internal InventoryCarBed(PlayerInventory owner)
        {
            m_Inv = owner;
        }

        public void RequestTakeCargo(Vehicles.CargoItem item, byte x, byte y, byte rot)
        {
            m_Inv.Link.RequestTakeCargo(item.Pack(), x, y, rot);
        }

        /// <summary>Server: a thing from the car's bed into this cell (standing at the car in the sewer).</summary>
        public void TakeCargoServer(Vehicles.CargoItem item, byte x, byte y, byte rot)
        {
            var car = TheCar;
            if (!InRun || car == null || !m_Inv.CanAct || View.Phase is not (RunPhase.Sewer or RunPhase.Playing)) return;
            if ((car.transform.position - m_Inv.transform.position).magnitude > CarReach || !m_Inv.Backpack.CanTake(item.Shape, rot, x, y)) return;
            if (!Cargo.Remove(item)) return; // taken by somebody else meanwhile
            m_Inv.Backpack.PlaceTaken(item.Shape, item.Color, x, y, rot, out var evicted);
            // what it pushed out of the backpack: into the bed where it lay, else at the feet
            if (evicted is { } held && !Cargo.TryPut(held.Shape, held.Color, Vehicles.Cargo.Centre(item), out _))
                Items.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.6f + Vector3.up * 0.3f, 0f);
        }

        public void RequestCargo(int index, byte x, byte y, byte rot) => m_Inv.Link.RequestCargo(index, x, y, rot);

        public void RequestCargoMove(Vehicles.CargoItem item, byte x, byte y, byte rot) => m_Inv.Link.RequestCargoMove(item.Pack(), x, y, rot);

        /// <summary>Whether this player can work the car's bed (standing at the car, in the sewer or the basement).</summary>
        bool AtCarBed()
        {
            var car = TheCar;
            return InRun && car != null && m_Inv.CanAct && View.Phase is RunPhase.Sewer or RunPhase.Playing &&
                   (car.transform.position - m_Inv.transform.position).magnitude <= CarReach;
        }

        /// <summary>Server: a thing of the backpack onto exactly these cells of the car's bed (a full or taken spot: it stays).</summary>
        public void CargoServer(int index, byte x, byte y, byte rot)
        {
            if (index < 0 || index >= m_Inv.Backpack.Entries.Count || m_Inv.Backpack.Locked(index) || !AtCarBed()) return;
            var e = m_Inv.Backpack.Entries[index];
            if (!Cargo.Add(e.Shape, e.Color, x, y, rot)) return;
            m_Inv.Backpack.Entries.RemoveAt(index);
            m_Inv.Backpack.Changed();
        }

        /// <summary>Server: a thing of the car's bed to other cells of it (or turned there).</summary>
        public void CargoMoveServer(Vehicles.CargoItem item, byte x, byte y, byte rot)
        {
            if (AtCarBed()) Cargo.Move(item, x, y, rot);
        }

        /// <summary>A worker's bed's thing (the robot by its net id) into a cell of the backpack.</summary>
        public void RequestTakeRobotCargo(Enemies.RobotController robot, byte x, byte y, byte rot)
        {
            if (robot != null) m_Inv.Link.RequestTakeRobotCargo(robot.NetId, x, y, rot);
        }

        /// <summary>
        /// Server: the thing in a worker's bed straight into this cell — it lies there like on a shelf, no hack and no
        /// holding E; the worker drives on and finds out later (<see cref="Enemies.RobotController.HandOverCargoServer"/>).
        /// </summary>
        public void TakeRobotCargoServer(ulong robotNetId, byte x, byte y, byte rot)
        {
            if (!InRun || !m_Inv.CanAct) return;
            Enemies.RobotController robot = null;
            foreach (var r in Enemies.RobotController.Robots)
                if (r != null && r.NetId == robotNetId) { robot = r; break; }
            if (robot == null || !robot.GivesCargo) return;
            if ((robot.CargoPoint - m_Inv.transform.position).magnitude > PlayerInventory.ReachDistance + 1.5f) return;
            var (shape, _) = Enemies.Detector.DecodeCargo(robot.Cargo);
            if (!m_Inv.Backpack.CanTake(shape, rot, x, y)) return;
            if (!robot.HandOverCargoServer(out shape, out byte color)) return;
            m_Inv.Backpack.PlaceTaken(shape, color, x, y, rot, out var evicted);
            if (evicted is { } held) Items.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.4f, m_Inv.transform.eulerAngles.y);
        }

        /// <summary>How far from the car's middle its bed and hopper are within reach.</summary>
        public const float CarReach = 5f;
    }
}
