using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Loading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): CampScenario, StallScenario.
    /// </summary>
    public sealed class CampScenarios : DevScenarioSet
    {
        internal CampScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>The frame from where the eye stands: as the bunker is lit, and without its solved light and its walls round the lamps (what the two cost).</summary>
        IEnumerator FrameTimes(string where)
        {
            int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            float bounce = RoomGIField.GIStrength;
            while (SewerLocation.Active != null && !SewerLocation.Active.LightReady) yield return null; // (the camp just changed)
            yield return null;
            var map = RoomLightView.Below;
            if (map == null) Log($"FAIL: frame, {where}: the bunker's light is not shown");
            float range = map?.WallRange ?? 0f;
            for (int pass = 0; pass < 4; pass++)
            {
                bool lit = pass % 2 == 0;
                RoomGIField.GIStrength = lit ? bounce : 0f;
                if (map != null) { map.WallRange = lit ? range : 0f; RoomLightView.Show(); }
                yield return new WaitForSeconds(0.3f);
                var ms = new List<float>();
                for (int i = 0; i < 200; i++) { yield return null; ms.Add(Time.unscaledDeltaTime * 1000f); }
                ms.Sort();
                Log($"frame, {where}, {(lit ? "lit" : "without")}: median {ms[100]:0.00} ms, 95 % {ms[190]:0.00} ms");
            }
            RoomGIField.GIStrength = bounce;
            if (map != null) { map.WallRange = range; RoomLightView.Show(); }
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = cap;
        }

        /// <summary>
        /// The survivors' camp for the eye (<c>Tools/dev.sh run camp</c>, Docs/Metaprogression.md M8–M11): the run starts in
        /// the camp's sewer — the hall from the way in and from above with nothing built, then every building at level 1 and
        /// at level 3 (the stages of life, the keepers), each building close, the residents turning their heads, the board,
        /// and a reactor part in hand.
        /// </summary>
        internal IEnumerator CampScenario()
        {
            DevFlags.FreezeRobots = true;
            DevFlags.Peaceful = true;
            var gm = GameManager.Instance;
            yield return new WaitForSeconds(1.5f);
            var sewer = SewerLocation.Active;
            if (gm.Phase != RunPhase.Sewer || sewer == null || sewer.Plan.Camp == null) { Log("FAIL: the run does not start in the camp"); yield break; }
            var plan = sewer.Plan;
            var camp = plan.Camp;
            var t = sewer.transform;
            float x0 = plan.HubX + SewerHall.Wall, x1 = x0 + SewerHall.Cell * SewerHall.CampLength;

            // the AI's terminal, a fresh camp: its «!» and a call, then used — the errand on everyone's notes
            for (int b = 0; b < MetaProgress.BuildingCount; b++) gm.CampSite.CheatCampServer((CampBuilding)b, 0);
            var chief = Object.FindAnyObjectByType<CampChief>();
            if (chief == null) Log("FAIL: no chief in the camp");
            else
            {
                var cp = chief.transform.position;
                var cf = chief.transform.forward;
                LookFrom(cp + cf * 4.5f + chief.transform.right * 1.2f, cp + Vector3.up * 2.1f);
                yield return new WaitForSeconds(1.2f);
                yield return Shot("00_chief_calls");
                LookFrom(cp + chief.transform.right * 1.6f + cf * 0.9f, cp + Vector3.up * 1.55f);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("00_chief_close");
                LookFrom(cp + cf * 1.9f, cp + Vector3.up * 1.6f);
                yield return new WaitForSeconds(0.4f);
                Log($"at the chief: target {(Me.UseTarget != null ? Me.UseTarget.name : "none")}, prompt '{Me.UsePrompt}'");
                gm.Features.UseServer(Me, UseKind.Chief, 0);
                yield return new WaitForSeconds(0.8f);
                Log($"the chief's errand: {gm.Errand} target {gm.ErrandTarget}");
                LookFrom(cp + cf * 4.5f + chief.transform.right * 1.2f, cp + Vector3.up * 2.1f);
                yield return new WaitForSeconds(0.5f);
                yield return Shot("00_chief_errand");
            }

            for (int level = 0; level <= 3; level += level == 0 ? 1 : 2)
            {
                for (int b = 0; b < MetaProgress.BuildingCount; b++) gm.CampSite.CheatCampServer((CampBuilding)b, level);
                yield return new WaitForSeconds(1.2f);
                Log($"camp at level {level}: stage {MetaRules.CampStage(gm.Camp, GameManager.CampRules)}, residents shown " +
                    $"{Object.FindObjectsByType<Resident>(FindObjectsSortMode.None).Count(r => r.gameObject.activeInHierarchy)}");
                // from the way in, along the hall
                LookFrom(t.TransformPoint(new Vector3(x0 + 0.8f, 0.1f, 0f)), t.TransformPoint(new Vector3(x1, 1.2f, 0f)));
                yield return new WaitForSeconds(0.6f);
                yield return Shot($"L{level}_01_from_entry");
                // from each side wall's corner across
                LookFrom(t.TransformPoint(new Vector3(x0 + 1f, 0.1f, 11f)), t.TransformPoint(new Vector3(x1 - 4f, 1f, -6f)));
                yield return new WaitForSeconds(0.4f);
                yield return Shot($"L{level}_02_left_corner");
                yield return FrameTimes($"level {level}");
                LookFrom(t.TransformPoint(new Vector3(x1 - 1.5f, 0.1f, -11f)), t.TransformPoint(new Vector3(x0 + 4f, 1f, 6f)));
                yield return new WaitForSeconds(0.4f);
                yield return Shot($"L{level}_03b_far_right_corner");
                // from the car's bay through the cordon
                LookFrom(t.TransformPoint(new Vector3(x1 + 3f, 0.1f, 2.2f)), t.TransformPoint(new Vector3(x0 + 10f, 1f, 0f)));
                yield return new WaitForSeconds(0.4f);
                yield return Shot($"L{level}_03_from_the_bay");
                // from above (the vaults are one-sided: seen from above they are not drawn)
                Me.Placement.TeleportOwner(t.TransformPoint(new Vector3((x0 + x1) / 2f + 4f, 30f, 0f)), Quaternion.LookRotation(t.right));
                Me.Motor.SetPitch(89f);
                yield return new WaitForSeconds(0.5f);
                ClearAir();
                yield return Shot($"L{level}_04_from_above");
                RestoreAir();
                if (level == 0) continue;
                // every building close, from in front of its stand
                foreach (var (building, at, yaw) in camp.Buildings)
                {
                    var face = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    LookFrom(t.TransformPoint(at + face * 5.2f + Vector3.up * 0.1f), t.TransformPoint(at + Vector3.up * 1.1f));
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot($"L{level}_05_{building}");
                }
            }

            // the residents: close, a step in front (their heads turn to the nearest player ahead)
            int shown = 0;
            foreach (var r in Object.FindObjectsByType<Resident>(FindObjectsSortMode.None).Where(r => r.gameObject.activeInHierarchy).OrderBy(r => r.name))
            {
                if (shown >= 4) break;
                var p = r.transform.position;
                var ahead = r.transform.forward;
                var side = r.transform.right * (shown % 2 == 0 ? 1.2f : -1.2f);
                LookFrom(p + ahead * 2.4f + side, p + Vector3.up * 1.3f);
                yield return new WaitForSeconds(1.0f); // (the head turns smoothly)
                yield return Shot($"06_resident_{shown++}");
            }

            // the bunkroom as a newcomer's start screen sees it: from across the room at our own bed, our name on it
            if (gm.Choosing.ChoosingCamera(Me, out var camAt, out var camTurn))
            {
                var seat = camAt + camTurn * Vector3.forward * Stealth.Game.PickingRules.Out;
                LookFrom(new Vector3(camAt.x, t.position.y + 0.1f, camAt.z), seat);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("07a_bunkroom_bed");
            }
            // a newcomer's start screen for real: we sit down on our bed (the camera across the room), then get up
            Me.Loadout.BeginChoosingServer();
            GameManager.SitDownServer(Me);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("07b_start_screen_seated");
            Log($"choosing: seated at {Me.transform.position.y - t.position.y:0.00} m, seat {CampPlan.SeatOf(Me.ClientId)}");
            Me.Loadout.FinishChoosing();
            yield return new WaitForSeconds(1.0f);
            Log($"got up: choosing {Me.Choosing}, at {Me.transform.position.y - t.position.y:0.00} m");
            // the board
            var board = camp.Board;
            LookFrom(t.TransformPoint(board.position + board.rotation * Vector3.forward * 2.6f), t.TransformPoint(board.position + Vector3.up * 1.6f));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("07_board");

            // a reactor part (it is no thing for the hand: it rides in the backpack): on the floor, near and from a few metres
            var inv = Me.GetComponent<PlayerInventory>();
            bool given = inv.GiveServer(ItemCatalog.Reactor, 1);
            yield return new WaitForSeconds(0.3f);
            int idx = ReactorIndex(inv);
            Log($"reactor part: in the backpack {given} (at {idx}), carried {inv.Backpack.Carries(ItemCatalog.Reactor)}");
            if (idx >= 0)
            {
                var standAt = t.TransformPoint(new Vector3(x0 + 6f, 0.1f, 0f));
                var floor = standAt + t.right * 1.3f;
                inv.DropServer(idx, floor + Vector3.up * 0.3f, 20f);
                yield return new WaitForSeconds(1.5f);
                LookFrom(standAt, floor);
                yield return new WaitForSeconds(0.4f);
                yield return Shot("08_part_near");
                LookFrom(standAt - t.right * 2.5f + t.forward * 1.5f, floor + Vector3.up * 0.2f);
                yield return new WaitForSeconds(0.4f);
                yield return Shot("09_part_far");
            }
        }

        static int ReactorIndex(PlayerInventory inv)
        {
            for (int i = 0; i < inv.Items.Count; i++) if (inv.Items[i].Shape == ItemCatalog.Reactor) return i;
            return -1;
        }

        /// <summary>
        /// A stall of the barracks and the reactor's courier for the eye (<c>Tools/dev.sh run stall</c>, M10–M11): the run
        /// starts in a house, the barracks at level 3 (every kind may stand), a part about from the house before — down into
        /// the house's own sewer, the stall and the courier close.
        /// </summary>
        internal IEnumerator StallScenario()
        {
            DevFlags.FreezeRobots = true;
            DevFlags.Peaceful = true;
            var gm = GameManager.Instance;
            gm.CampSite.CheatCampServer(CampBuilding.Barracks, 3);
            // a part from the house before about (the courier waits under this one): the dev hook sets the server's record
            typeof(GameManager).GetProperty(nameof(GameManager.PartHouse)).SetValue(gm, gm.Level.Index - 1);
            var inv = Me.GetComponent<PlayerInventory>();
            Log($"part given: {inv.GiveServer(ItemCatalog.Reactor, 0)}");
            float t0 = Time.time;
            SewerLocation sewer = null;
            while (Time.time - t0 < 30f && (sewer == null || !sewer.UnderHouse || SewerStallView.All.Count == 0 && sewer.Plan.HasStall))
            {
                sewer = SewerLocation.Active;
                yield return null;
            }
            yield return new WaitForSeconds(3f);
            if (sewer == null || !sewer.UnderHouse) { Log("FAIL: no sewer under the house"); yield break; }
            var plan = sewer.Plan;
            var t = sewer.transform;
            var stall = SewerStallView.Of(plan.Depth);
            Log($"house {gm.Level.Index}: stall place {plan.HasStall}, roll {plan.StallRoll:0.00}, kind {(stall != null ? stall.Kind : -9)}, " +
                $"courier place {plan.HasCourier}, part house {gm.PartHouse}");

            if (plan.HasStall && stall != null)
            {
                var face = plan.Stall.rotation * Vector3.forward;
                var at = plan.Stall.position;
                LookFrom(t.TransformPoint(at + face * 6.5f + Vector3.up * 0.1f), t.TransformPoint(at + face * 1.5f + Vector3.up * 1.0f));
                yield return new WaitForSeconds(1.0f);
                yield return Shot($"01_stall_{(stall.Kind >= 0 ? ((SewerStall)stall.Kind).ToString() : "none")}");
                LookFrom(t.TransformPoint(at + face * 3.4f + Vector3.up * 0.1f), t.TransformPoint(at + face * 2.2f + Vector3.up * 0.65f));
                yield return new WaitForSeconds(1.0f);
                Log($"at the counter: target {(Me.UseTarget != null ? Me.UseTarget.name : "none")}, prompt '{Me.UsePrompt}'");
                yield return Shot("02_stall_counter");
                var right = Quaternion.Euler(0f, 90f, 0f) * face;
                LookFrom(t.TransformPoint(at + face * 4.5f + right * 4f + Vector3.up * 0.1f), t.TransformPoint(at + face * 1.4f + Vector3.up * 1.0f));
                yield return new WaitForSeconds(0.6f);
                yield return Shot("03_stall_side");
            }
            if (plan.HasCourier)
            {
                var face = plan.Courier.rotation * Vector3.forward;
                var at = plan.Courier.position;
                LookFrom(t.TransformPoint(at + face * 5f + Vector3.up * 0.1f), t.TransformPoint(at + Vector3.up * 1.2f));
                yield return new WaitForSeconds(1.0f);
                yield return Shot("04_courier");
                LookFrom(t.TransformPoint(at + face * 1.8f + Vector3.up * 0.1f), t.TransformPoint(at + Vector3.up * 1.3f));
                yield return new WaitForSeconds(1.0f);
                Log($"at the courier: target {(Me.UseTarget != null ? Me.UseTarget.name : "none")}, prompt '{Me.UsePrompt}'");
                yield return Shot("05_courier_close");
            }
            // the hall as a whole, from its way in
            LookFrom(t.TransformPoint(new Vector3(plan.HubX + 1f, 0.1f, 0f)), t.TransformPoint(new Vector3(plan.HubX + 14f, 1.2f, 0f)));
            yield return new WaitForSeconds(0.5f);
            yield return Shot("06_hall");
        }
    }
}
