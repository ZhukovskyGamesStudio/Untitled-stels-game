using System.Collections.Generic;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a player uses with E (the server's handler is picked by it: <see cref="Game.GameManager.UseServer"/>).
    /// <see cref="DoorLock"/>, <see cref="Safe"/> and <see cref="StoragePart"/> are not <see cref="Interactable"/>s: a locked
    /// door's lock (index: the door), a safe's dial (the prop), a storage part (<see cref="OpenKeys.StoragePart"/>: the prop
    /// and its part). <see cref="CarBench"/> — the car's workbench — opens
    /// its grid on this peer, the server is not asked. <see cref="SafeKey"/> — a key of a code safe's keypad (index: <see cref="Items.CodeLock.KeyIndex"/>).
    /// <see cref="CarDoor"/> — a door of the van opened or shut from outside (index: the door part's place in the car's doors).
    /// <see cref="CarOut"/> — a front seat's own door from inside: one gets out through it (index: the seat).
    /// <see cref="CarTerminal"/> — the van's terminal: the AI answers on this peer, only an errand is asked of the server.
    /// <see cref="Lamp"/> — a lamp standing on a piece of furniture (index: the prop).
    /// <see cref="FurnitureHit"/> — a whole piece of furniture knocked open with one blow (index: the prop; its own key, <see cref="GameAction.HitOpen"/>).
    /// </summary>
    public enum UseKind : byte { Crate, MedTable, Workbench, KeyDoor, GateLever, CarSeat, CarHopper, CarCargo, VaultConsole, Cage, HandDryer, VaultDoor, LightSwitch, VentGrate, ShaftHatch, LiftCall, LiftFloor, VentGrille, DoorLock, Safe, StoragePart, CarBench, Door, ExitButton, PetBot, CarPanic, Mimic, NameSign, SafeKey, CampStand, Stall, Courier, Chief, Overload, Clothes, CarDoor, CarCrates, Lamp, CarOut, CarTerminal, FurnitureHit }
}
