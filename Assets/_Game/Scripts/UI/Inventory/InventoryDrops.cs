using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// Where a dragged thing lands when the button is let go — the backpack, the hand, the belt, the stash, the car's bed, a shelf, the hopper, the radio, the world — and what the client asks the server for it; the hand's take of a thing, the stash-all key.
    /// </summary>
    public sealed class InventoryDrops
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameSewer Sewer => Run.Sewer;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;
        static CarRadio TheRadio => CarRadio.Active;

        readonly InventoryUI m_Ui;

        internal InventoryDrops(InventoryUI owner)
        {
            m_Ui = owner;
        }

        internal void Drop(PlayerController me, PlayerInventory inv, InventoryUI.Target over, Vector2Int target, Ray mouseRay, Vector2Int cell)
        {
            int dropRot = m_Ui.DragRot;
            if (over is InventoryUI.Target.Bed or InventoryUI.Target.Shelf) // a grid in the world: turned as it is seen from here (GridView)
            {
                dropRot = m_Ui.BedView.InWorldGrid(me, over, cell, out var gridGrab);
                target = cell - gridGrab;
            }
            byte x = (byte)Mathf.Clamp(target.x, 0, 254), y = (byte)Mathf.Clamp(target.y, 0, 254), rot = (byte)dropRot;
            var bank = Sfx.Bank;
            bool inside = target.x >= 0 && target.y >= 0;
            // a click (a press and release without a drag) on a thing of Linus's pack, the car's bed or a shelf takes it
            // into the backpack's first free spot, as a click on a thing in the world (play of P48c, 2026-12-06)
            if (m_Ui.m_DragTravel < InventoryUI.ClickTravel && m_Ui.Source is InventoryUI.DragSource.Stash or InventoryUI.DragSource.Cargo or InventoryUI.DragSource.Shelf)
            {
                m_Ui.ClickToBackpack(inv);
                return;
            }
            // batteries dropped onto a flashlight (in the backpack or in the hand) recharge it
            if (m_Ui.DragShape == ItemCatalog.Battery && (over == InventoryUI.Target.Backpack || over == InventoryUI.Target.Slot) && m_Ui.Source != InventoryUI.DragSource.Stash)
            {
                int flash = over == InventoryUI.Target.Slot ? inv.Backpack.IndexIn(m_Ui.OverSlot) : inv.Backpack.IndexAt(cell);
                if (flash >= 0 && flash != m_Ui.DragIndex && inv.Items[flash].Shape == ItemCatalog.Flashlight)
                {
                    if (!inv.Backpack.CanRecharge(flash)) { m_Ui.m_FullChargeUntil = Time.time + 1.5f; return; } // already full: the battery stays
                    if (m_Ui.Source == InventoryUI.DragSource.Inventory) inv.RequestRecharge(m_Ui.DragIndex, flash);
                    else if (m_Ui.Source == InventoryUI.DragSource.World) { inv.RequestRechargeWorld(m_Ui.m_DragWorld, flash); m_Ui.m_DragWorld.HideWhileTaking(Time.time); }
                    Sfx.Ui(bank?.Click, 0.7f);
                    return;
                }
            }
            switch (over)
            {
                case InventoryUI.Target.Slot:
                {
                    byte place = m_Ui.OverSlot;
                    if (!SlotTakes(inv, place)) return;
                    // from outside (the floor, the car's bed, the stash): into the hand the held thing makes way on the server
                    if (m_Ui.Source == InventoryUI.DragSource.World) Take(inv, place, 0, 0);
                    else if (m_Ui.Source == InventoryUI.DragSource.Cargo) { inv.CarBed.RequestTakeCargo(m_Ui.DragCargo, place, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Robot) { inv.CarBed.RequestTakeRobotCargo(m_Ui.m_DragRobot, place, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Stash) { inv.Stash.RequestUnstash(m_Ui.m_DragStashed, place, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Bench) { inv.Bench.RequestUnbench(m_Ui.DragBenched, place, 0, 0); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Shelf) m_Ui.ShelfView.UnshelfTo(inv, place, 0, 0);
                    else if (m_Ui.Source == InventoryUI.DragSource.Inventory && inv.Backpack.CanPlace(m_Ui.DragShape, 0, place, 0, m_Ui.DragIndex)) { inv.RequestMove(m_Ui.DragIndex, place, 0, 0); Sfx.Ui(bank?.Click, 0.5f); }
                    // a quick slot and the busy hand: the two swap, as the slot's key does
                    else if (QuickHandSwap(inv, place, out int quick)) { inv.RequestQuick(quick); Sfx.Ui(bank?.Click, 0.5f); }
                    // the hand is busy: the two swap (the held one where this one was, if there is room)
                    else if (m_Ui.Source == InventoryUI.DragSource.Inventory && place == Backpack.HandX && inv.Backpack.CanSwapHand(m_Ui.DragIndex, out _, out _, out _)) { inv.RequestSwapHand(m_Ui.DragIndex); Sfx.Ui(bank?.Click, 0.5f); }
                    return;
                }
                case InventoryUI.Target.Body:
                    return; // (the panel round the body's slots: nothing happens)
                case InventoryUI.Target.Backpack:
                case InventoryUI.Target.Belt:
                    if (!inside) return;
                    if (m_Ui.Source == InventoryUI.DragSource.World && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) Take(inv, x, y, rot);
                    else if (m_Ui.Source == InventoryUI.DragSource.Inventory && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y, m_Ui.DragIndex)) { inv.RequestMove(m_Ui.DragIndex, x, y, rot); Sfx.Ui(bank?.Click, 0.5f); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Stash && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) { inv.Stash.RequestUnstash(m_Ui.m_DragStashed, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Cargo && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) { inv.CarBed.RequestTakeCargo(m_Ui.DragCargo, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Robot && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) { inv.CarBed.RequestTakeRobotCargo(m_Ui.m_DragRobot, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Bench && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) { inv.Bench.RequestUnbench(m_Ui.DragBenched, x, y, rot); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Shelf && inv.Backpack.CanPlace(m_Ui.DragShape, rot, x, y)) m_Ui.ShelfView.UnshelfTo(inv, x, y, rot);
                    return;
                case InventoryUI.Target.Shelf:
                    if (inside) m_Ui.ShelfView.DropOnShelf(inv, x, y, rot);
                    return;
                case InventoryUI.Target.Bed:
                    if (inside) m_Ui.BedView.DropOnBed(inv, x, y, rot);
                    return;
                case InventoryUI.Target.Bench:
                    if (inside) m_Ui.BenchView.DropOnBench(inv, x, y, rot);
                    return;
                case InventoryUI.Target.Combine:
                case InventoryUI.Target.Info:
                    if (m_Ui.Source == InventoryUI.DragSource.Bench) m_Ui.BenchView.BenchToBackpack(inv);
                    return;
                case InventoryUI.Target.Stash:
                    if (!inside || InventoryUI.Stash == null) return;
                    bool placed = true;
                    if (m_Ui.Source == InventoryUI.DragSource.Inventory && InventoryUI.Stash.CanPlace(m_Ui.DragShape, rot, x, y)) inv.Stash.RequestStash(m_Ui.DragIndex, x, y, rot);
                    else if (m_Ui.Source == InventoryUI.DragSource.World && InventoryUI.Stash.CanPlace(m_Ui.DragShape, rot, x, y)) { inv.Stash.RequestStashWorld(m_Ui.m_DragWorld, x, y, rot); m_Ui.m_DragWorld.HideWhileTaking(Time.time); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Stash && InventoryUI.Stash.CanPlace(m_Ui.DragShape, rot, x, y, InventoryUI.Stash.IndexOf(m_Ui.m_DragStashed))) inv.Stash.RequestStashMove(m_Ui.m_DragStashed, x, y, rot);
                    else placed = false;
                    if (placed) Sfx.At(bank?.Stash, InventoryUI.Board.Root.position, 0.9f, Sfx.Group.Items);
                    return;
                case InventoryUI.Target.Sell:
                    if (m_Ui.Source == InventoryUI.DragSource.Inventory) inv.RequestDeposit(m_Ui.DragIndex);
                    else if (m_Ui.Source == InventoryUI.DragSource.World) { inv.Stash.RequestSellWorld(m_Ui.m_DragWorld); m_Ui.m_DragWorld.HideWhileTaking(Time.time); }
                    else if (m_Ui.Source == InventoryUI.DragSource.Stash) inv.Stash.RequestSellStashed(m_Ui.m_DragStashed);
                    return;
            }
            if (m_Ui.Source == InventoryUI.DragSource.Inventory && m_Ui.DragShape == ItemCatalog.Cassette && AtRadio(mouseRay))
            {
                // onto the car's radio: it goes in and plays (the one in it comes out into the backpack)
                inv.RequestCassette(m_Ui.DragIndex);
                Sfx.At(bank?.Pickup, TheRadio.transform.position, 0.8f, Sfx.Group.Items);
            }
            else if (m_Ui.Source == InventoryUI.DragSource.Inventory && AtHopper(me, mouseRay))
            {
                // into the shredder: this one thing burns into fuel
                inv.RequestDeposit(m_Ui.DragIndex);
                Sfx.At(bank?.Stash, TheCar.Hopper.Point, 0.9f, Sfx.Group.Items);
            }
            else if (m_Ui.Source == InventoryUI.DragSource.Inventory) DropIntoWorld(me, inv, mouseRay);
            // a thing from the bed let go anywhere but a cell: into the first free spot
            else if (m_Ui.Source == InventoryUI.DragSource.Cargo)
            {
                if (inv.Backpack.FindSpot(m_Ui.DragShape, out var cx, out var cy, out var cr)) { inv.CarBed.RequestTakeCargo(m_Ui.DragCargo, cx, cy, cr); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                else m_Ui.FullUntil = Time.time + 1.5f;
            }
            // a worker's bed's thing let go anywhere but a cell: into the first free spot, like a thing off a shelf
            else if (m_Ui.Source == InventoryUI.DragSource.Robot)
            {
                if (inv.Backpack.FindSpot(m_Ui.DragShape, out var rx, out var ry, out var rr)) { inv.CarBed.RequestTakeRobotCargo(m_Ui.m_DragRobot, rx, ry, rr); Sfx.Ui(bank?.Pickup, 0.8f, Sfx.Group.Items); }
                else m_Ui.FullUntil = Time.time + 1.5f;
            }
            // from the team stash straight onto the floor, the same way as from the backpack
            else if (m_Ui.Source == InventoryUI.DragSource.Stash) DropIntoWorld(me, inv, mouseRay, stashed: true);
            // off the bench anywhere but a grid: into the backpack's first free spot
            else if (m_Ui.Source == InventoryUI.DragSource.Bench) m_Ui.BenchView.BenchToBackpack(inv);
            // off the shelf anywhere but a grid: the same
            else if (m_Ui.Source == InventoryUI.DragSource.Shelf) m_Ui.ShelfView.ShelfToBackpack(inv);
            // A world item released anywhere but a grid (a click, or a drag that missed): into the first free spot.
            else if (m_Ui.Source == InventoryUI.DragSource.World)
            {
                if (inv.Backpack.FindSpot(m_Ui.DragShape, out var fx, out var fy, out var fr)) Take(inv, fx, fy, fr);
                else m_Ui.FullUntil = Time.time + 1.5f;
            }
        }

        /// <summary>
        /// Whether the dragged thing can be let go on the slot <paramref name="place"/>: a free slot that takes it (held things
        /// in the hand and the quick slots, worn ones on their body slot); the busy hand too — the held thing swaps or makes way.
        /// </summary>
        internal bool SlotTakes(PlayerInventory inv, byte place)
        {
            if (m_Ui.Source == InventoryUI.DragSource.Inventory)
                return inv.Backpack.CanPlace(m_Ui.DragShape, 0, place, 0, m_Ui.DragIndex)
                       || QuickHandSwap(inv, place, out _)
                       || place == Backpack.HandX && inv.Backpack.CanSwapHand(m_Ui.DragIndex, out _, out _, out _);
            return inv.Backpack.CanTake(m_Ui.DragShape, 0, place, 0);
        }

        /// <summary>
        /// Whether the dragged thing goes between a quick slot and the busy hand (one onto the other): the two swap, which
        /// quick slot's key does it (<see cref="Backpack.QuickToHand"/>).
        /// </summary>
        bool QuickHandSwap(PlayerInventory inv, byte place, out int quick)
        {
            quick = -1;
            if (m_Ui.Source != InventoryUI.DragSource.Inventory || !inv.CanAct || m_Ui.DragIndex < 0 || m_Ui.DragIndex >= inv.Items.Count) return false;
            var from = inv.Items[m_Ui.DragIndex];
            bool fromQuick = Backpack.InQuick(from), toQuick = place >= Backpack.QuickX0 && place < Backpack.QuickX0 + Backpack.QuickSlots;
            if (fromQuick && place == Backpack.HandX && inv.Backpack.HandIndex() >= 0) quick = from.X - Backpack.QuickX0;
            else if (Backpack.InHand(from) && toQuick && inv.Backpack.QuickIndex(place - Backpack.QuickX0) >= 0) quick = place - Backpack.QuickX0;
            return quick >= 0;
        }

        /// <summary>The whole backpack onto Linus's backpack, or at the car onto its bed (the server puts in what fits).</summary>
        internal void StashAll(PlayerController me, PlayerInventory inv)
        {
            if (inv.Items.Count == 0 || !InRun) return;
            if (m_Ui.StashActive(me))
            {
                inv.Stash.RequestStashAll();
                Sfx.At(Sfx.Bank?.Stash, InventoryUI.Board.Root.position, 0.9f, Sfx.Group.Items);
            }
            else if (View.Phase is RunPhase.Sewer or RunPhase.Playing && Sewer.AtCar(me.transform.position))
            {
                inv.Stash.RequestStashAll();
                var car = TheCar;
                Sfx.At(Sfx.Bank?.Stash, car.Bed != null ? car.Bed.position : car.transform.position, 0.9f, Sfx.Group.Items);
            }
        }

        /// <summary>Pick the dragged world item up into the backpack; it vanishes at once (the server confirms).</summary>
        internal void Take(PlayerInventory inv, byte x, byte y, byte rot)
        {
            inv.RequestPickup(m_Ui.m_DragWorld, x, y, rot);
            m_Ui.m_DragWorld.HideWhileTaking(Time.time);
            Sfx.Ui(Sfx.Bank?.Pickup, 0.8f, Sfx.Group.Items);
        }

        internal void DropIntoWorld(PlayerController me, PlayerInventory inv, Ray ray, bool stashed = false)
        {
            const int mask = ~(1 << LevelMetrics.CeilingLayer);
            float yaw = me.transform.eulerAngles.y;
            var at = me.transform.position + me.transform.forward * 0.8f;
            if (Physics.Raycast(ray, out var hit, PlayerInventory.ReachDistance, mask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                if (hit.normal.y < 0.5f &&
                    Physics.Raycast(hit.point + hit.normal * 0.3f + Vector3.up * 0.2f, Vector3.down, out var floor, 3f, mask, QueryTriggerInteraction.Ignore))
                    at = floor.point;
                at += Vector3.up * 0.01f;
                Sfx.At(Sfx.Bank?.Drop, at, 0.8f, Sfx.Group.Items);
            }
            if (stashed) inv.Stash.RequestDropStashed(m_Ui.m_DragStashed, at, yaw);
            else inv.RequestDrop(m_Ui.DragIndex, at, yaw);
        }

        /// <summary>The mouse is over the car's radio (fitted, within reach): a cassette let go there goes in.</summary>
        internal static bool AtRadio(Ray ray)
        {
            var radio = TheRadio;
            return radio != null && radio.Slot != null && radio.isActiveAndEnabled
                   && radio.Slot.Raycast(ray, out _, PlayerInventory.ReachDistance + 0.5f);
        }

        /// <summary>Whether the ray points at the car's hopper (a thing let go there burns into fuel).</summary>
        internal static bool AtHopper(PlayerController me, Ray ray)
        {
            var hopper = TheCar != null ? TheCar.Hopper : null;
            if (hopper == null || !hopper.Usable(me) || (hopper.Point - me.transform.position).magnitude > hopper.Reach + 0.8f) return false;
            var v = hopper.Point - ray.origin;
            float along = Vector3.Dot(v, ray.direction);
            return along > 0f && (v - ray.direction * along).magnitude < hopper.AimRadius + 0.25f;
        }
    }
}
