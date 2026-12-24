using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Static batching of what never moves in a built house, a piece at a time, and what must never be batched.
    /// </summary>
    public static class StaticBatching
    {
        /// <summary>Static batching of everything that never moves (walls, slabs, stairs, windows). Doors stay dynamic.</summary>
        /// <summary>
        /// A renderer that moves or changes while the house is played (a door's leaves, the lift's doors and cab, a vent's
        /// grille, a cage's door): never batched — a batched mesh stays where it was merged, whatever its transform does.
        /// </summary>
        public static bool KeepsMoving(Renderer r) => r.GetComponentInParent<AutoDoor>(true) != null || r.GetComponentInParent<KeepUnmerged>(true) != null;

        /// <summary>Renderers static-batched per call: each call is its own batch, so the work can be split over frames.</summary>
        public const int CombinePerStep = 160;

        internal static IEnumerable<bool> CombineStaticSteps(GameObject root)
        {
            FrameBudget.Step = "house: static batching";
            var list = new List<GameObject>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (KeepsMoving(r)) continue;
                // the unchanging shell is merged per room cell instead (PropBatches): static batching would keep each renderer
                if (PropBatches.IsShell(r, root.transform) && MeshBatcher.CanMerge(r, out _)) continue;
                list.Add(r.gameObject);
            }
            yield return true;
            // (development, the scenario "rtproof" and the bake of the lamps' shadows: a batch's mesh is made by the engine on the GPU alone, and a mesh there
            // cannot be given buffers a compute shader reads — the pieces stay their own readable meshes)
            if (MeshBatcher.RawBuffers) yield break;
            for (int i = 0; i < list.Count; i += CombinePerStep)
            {
                StaticBatchingUtility.Combine(list.GetRange(i, Mathf.Min(CombinePerStep, list.Count - i)).ToArray(), root);
                yield return true;
            }
        }
    }
}
