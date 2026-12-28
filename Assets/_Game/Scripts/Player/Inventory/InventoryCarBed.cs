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
    /// The backpack and the car's floor (and a worker robot's bed): things off it (onto it they are dropped, <see cref="PlayerInventory.DropServer"/>).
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
            m_Inv.ShowItemNoise();
        }

        /// <summary>Server: a thing lying in the car into this cell (standing at the car in the sewer or the basement).</summary>
        public void TakeCargoServer(Vehicles.CargoItem item, byte x, byte y, byte rot)
        {
            var car = TheCar;
            if (!InRun || car == null || !m_Inv.CanAct || View.Phase is not (RunPhase.Sewer or RunPhase.Playing)) return;
            if ((car.transform.position - m_Inv.transform.position).magnitude > CarReach || !m_Inv.Backpack.CanTake(item.Shape, rot, x, y)) return;
            if (!Cargo.Remove(item)) return; // taken by somebody else meanwhile
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.PlaceTaken(item.Shape, item.Color, x, y, rot, out var evicted);
            // what it pushed out of the backpack: to where that one lay
            if (evicted is { } held) Cargo.Put(held.Shape, held.Color, item.Spot, item.Yaw, car.FloorAreas);
        }

        /// <summary>A worker's bed's thing (the robot by its net id) into a cell of the backpack.</summary>
        public void RequestTakeRobotCargo(Enemies.RobotController robot, byte x, byte y, byte rot)
        {
            if (robot == null) return;
            m_Inv.Link.RequestTakeRobotCargo(robot.NetId, x, y, rot);
            m_Inv.ShowItemNoise();
        }

        /// <summary>
        /// Server: the thing in a worker's bed straight into this cell — it lies there like on a shelf, no hack and no
        /// holding E; the worker drives on and finds out later (<see cref="Enemies.RobotController.HandOverCargoServer"/>).
        /// </summary>
        public void TakeRobotCargoServer(ulong robotNetId, byte x, byte y, byte rot)
        {
            if (!InRun || !m_Inv.CanAct) return;
            if (Enemies.Detector.Find(robotNetId) is not Enemies.RobotController robot || !robot.GivesCargo) return;
            if ((robot.CargoPoint - m_Inv.transform.position).magnitude > PlayerInventory.ReachDistance + 1.5f) return;
            var (shape, _) = Enemies.Detector.DecodeCargo(robot.Cargo);
            if (!m_Inv.Backpack.CanTake(shape, rot, x, y)) return;
            if (!robot.HandOverCargoServer(out shape, out byte color)) return;
            m_Inv.ItemNoiseServer();
            m_Inv.Backpack.PlaceTaken(shape, color, x, y, rot, out var evicted);
            if (evicted is { } held) Items.SpawnItemServer(held.Shape, held.Color, m_Inv.transform.position + m_Inv.transform.forward * 0.4f, m_Inv.transform.eulerAngles.y);
        }

        /// <summary>How far from the car's middle its floor and hopper are within reach.</summary>
        public const float CarReach = 5f;
    }
}
