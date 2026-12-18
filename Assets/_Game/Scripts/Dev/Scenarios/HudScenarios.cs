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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): CheatsScenario, UiScenario.
    /// </summary>
    public sealed class HudScenarios : DevScenarioSet
    {
        internal HudScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>The F4 cheat panel (robots off, invulnerable) and the map outside the building.</summary>
        internal IEnumerator CheatsScenario()
        {
            var gm = GameManager.Instance;
            var panel = UI.CheatPanel.Instance;
            if (panel != null) panel.SetOpen(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("panel");
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(0.4f);
            bool wasDown = Me.Downed;
            if (Me.IsServer) Me.HitServer(Me.transform.position + Me.transform.right);
            yield return new WaitForSeconds(0.3f);
            Log($"cheats: robots off {Detector.All.Count(d => d.IsHacked)}/{Detector.All.Count}, invulnerable down {wasDown} -> {Me.Downed}, panel open {UI.CheatPanel.IsOpen}");
            if (panel != null) panel.SetOpen(false);

            // outside: the yard round the player opens on the map, not further
            var l = ActiveLevel.Layout;
            Me.Placement.TeleportOwner(new Vector3(-3f, 0.05f, l.SizeZ / 2f), Quaternion.LookRotation(Vector3.right));
            yield return new WaitForSeconds(1.5f);
            var map = gm.Exploration;
            var here = ExplorationMap.TileOf(Me.transform.position);
            Log($"outside: tile under the player seen {map.IsRevealed(0, here.x, here.y)}, floor 0 seen {map.RevealedShare(0) * 100f:0.0}%");
            yield return Shot("outside_minimap");
            map.RevealAll();
            UI.GameHUD.Instance.SetBigMap(true);
            yield return new WaitForSeconds(0.6f);
            yield return Shot("whole_map");
            UI.GameHUD.Instance.SetBigMap(false);
        }

        /// <summary>Screenshots of the HUD in typical situations.</summary>
        internal IEnumerator UiScenario()
        {
            var layout = ActiveLevel.Layout;
            Me.Placement.TeleportOwner(layout.PlayerSpawns[0] + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(layout.HatchPosition - layout.PlayerSpawns[0])));
            Me.Motor.SetPitch(10f);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("spawn");

            var item = WorldItem.All.OrderBy(i => Vector3.Distance(i.transform.position, Me.transform.position)).FirstOrDefault();
            if (item != null)
            {
                var ip = item.transform.position + Vector3.up * 0.1f;
                LookAtFrom(ViewPoint(ip, 1.6f), ip);
                yield return new WaitForSeconds(0.6f);
                Log($"hover item: {(UI.InventoryUI.Instance.Hover != null)} prompt='{UI.GameHUD.Instance.CurrentPrompt.Text}'");
                yield return Shot("hover_item");

                var inv = Me.GetComponent<PlayerInventory>();
                if (inv.Backpack.FindSpot(item.Shape, out var x, out var y, out var rot)) inv.RequestPickup(item, x, y, rot);
                yield return new WaitForSeconds(0.5f);
            }

            Me.Placement.TeleportOwner(layout.HatchPosition + new Vector3(1.3f, 0.05f, 0), Quaternion.LookRotation(Vector3.left));
            Me.Motor.SetPitch(30f);
            yield return new WaitForSeconds(0.6f);
            Log($"at hatch prompt='{UI.GameHUD.Instance.CurrentPrompt.Text}'");
            yield return Shot("hatch_with_item");

            // Hit from the right side: arc should point right, light vignette afterwards.
            if (Me.IsServer)
            {
                Me.HitServer(Me.transform.position + Me.transform.right * 1.5f);
                yield return new WaitForSeconds(0.25f);
                yield return Shot("hit_from_right");
                yield return new WaitForSeconds(2f);
                yield return Shot("low_hp");
            }
            yield return Shot("compact_inventory");
            DevFlags.ForceHandsMode = true;
            yield return new WaitForSeconds(0.4f);
            yield return Shot("hands_mode");
            DevFlags.ForceHandsMode = false;
            yield return UiScenarioExtra();
        }

        IEnumerator UiScenarioExtra()
        {
            var steps = new System.Collections.Generic.List<IEnumerator>();
            Auto.UiExtra.UiScenarioExtraImpl(steps);
            foreach (var s in steps) yield return s;
        }
    }
}
