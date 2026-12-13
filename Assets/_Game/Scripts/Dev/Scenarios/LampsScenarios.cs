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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): LampsScenario.
    /// </summary>
    public sealed class LampsScenarios : DevScenarioSet
    {
        internal LampsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "lamps" (2026-11-30, fewer shadowed lamps): down the house's longest corridors and halls, end to end,
        /// one shot each — what the far lamps the shadow budget leaves dark (-shadowbudget) take from the picture. The lamps
        /// drawn at each shot are logged. Rendering only.
        /// </summary>
        internal IEnumerator LampsScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Log($"lamps: shadow budget {(DevFlags.ShadowBudget > 0f ? DevFlags.ShadowBudget : LightBudget.Budget)}");
            yield return new WaitForSeconds(9f); // (the entry banner, the pictures taken at load)
            var l = ActiveLevel.Layout;
            var rooms = l.Rooms.Where(r => r.Levels == 1 && (r.Type == RoomType.Corridor || r.Type == RoomType.Hall || r.Type == RoomType.Lobby))
                .OrderByDescending(r => Mathf.Max(r.Bounds.width, r.Bounds.height)).Take(4).ToList();
            // and the biggest rooms, corner to corner (many lamps in one room: the far ones are the budget's first cut)
            var big = l.Rooms.Where(r => r.Levels == 1 && !rooms.Contains(r)).OrderByDescending(r => r.Area).Take(4).ToList();
            // and the biggest room two floors high (a workshop, an atrium): its lamps hang a floor up (2026-12-05: the garage's
            // hall stood dark under its lamps)
            var tall = l.Rooms.Where(r => r.Levels > 1).OrderByDescending(r => r.Area).FirstOrDefault();
            if (tall != null) big.Add(tall);
            foreach (var r in rooms.Concat(big))
            {
                var b = r.Bounds;
                bool alongX = b.width >= b.height;
                float y = r.Center.y;
                bool corner = big.Contains(r);
                var from = corner ? new Vector3(b.xMin + 0.8f, y, b.yMin + 0.8f) : alongX ? new Vector3(b.xMin + 0.6f, y, b.center.y) : new Vector3(b.center.x, y, b.yMin + 0.6f);
                var to = corner ? new Vector3(b.xMax, y + 1.2f, b.yMax) : alongX ? new Vector3(b.xMax, y + 1.4f, b.center.y) : new Vector3(b.center.x, y + 1.4f, b.yMax);
                LookFrom(from, to);
                yield return new WaitForSeconds(2.5f); // (the budget re-sorts the lamps every 0.2 s; the picture settles)
                var drawn = Object.FindObjectsByType<Light>().Where(x => x.enabled && x.type != LightType.Directional && x.range >= 4f && x.cullingMask != 0).ToList();
                int lit = drawn.Count(x => x.shadows != LightShadows.None);
                Log($"lamps: room {r.Id} {r.Type} floor {r.Floor}, {r.Area:0} m2, {Mathf.Max(b.width, b.height):0} m long, {lit} shadowed lamps drawn, {drawn.Count - lit} without shadows");
                var budget = Object.FindFirstObjectByType<LightBudget>();
                if (budget != null) Log($"lamps: queue {budget.DescribeQueue(14)}");
                yield return Shot($"room{r.Id}");
            }
        }
    }
}
