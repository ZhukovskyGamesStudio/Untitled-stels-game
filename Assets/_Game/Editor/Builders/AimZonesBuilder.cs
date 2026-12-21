using System;
using System.Collections.Generic;
using System.IO;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The zones the crosshair is looked for in (<see cref="AimShape"/>): every thing worked at by hand gets one over its own
    /// aim span, an open door's on its leaves, a device without a body one over its lens. Done to every prefab as it is
    /// built (<see cref="AssetBuilder.Prefab"/>), and to the ones already built that have none.
    /// </summary>
    static class AimZonesBuilder
    {
        /// <summary>A device with no collider is found by this ball round its HUD point, metres.</summary>
        const float DeviceRadius = 0.3f;

        /// <summary>Puts the missing zones into an object about to be saved as a prefab; true when there were any. What comes from another prefab has its zones there.</summary>
        internal static bool Dress(GameObject root)
        {
            bool added = false;
            var has = new HashSet<Component>();
            foreach (var zone in root.GetComponentsInChildren<AimShape>(true)) has.Add(zone.Of);
            foreach (var part in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (part == null || has.Contains(part) || PrefabUtility.IsPartOfPrefabInstance(part)) continue;
                if (part is IReachTarget target)
                {
                    var zone = Zone(part, part.transform, target.AimSpan);
                    if (part is Interactable used) used.AimZone = zone;
                    if (part is DoorHandle handle) handle.OnLeaves = OnLeaves(handle);
                }
                else if (part is Detector device && device.GetComponentInChildren<Collider>(true) == null)
                    Zone(device, device.transform, (device.Position, device.Position, DeviceRadius));
                else continue;
                added = true;
            }
            return added;
        }

        static AimShape Zone(Component of, Transform on, (Vector3, Vector3, float) span)
        {
            var go = new GameObject("AimZone") { layer = LevelMetrics.AimLayer };
            go.transform.SetParent(on, false);
            var zone = go.AddComponent<AimShape>();
            zone.Of = of;
            zone.Shape = go.AddComponent<CapsuleCollider>();
            zone.Shape.isTrigger = true;
            zone.Fit(span);
            return zone;
        }

        /// <summary>A zone riding on each leaf a player opens (the narrow leaf of a door-and-a-half is the robots').</summary>
        static AimShape[] OnLeaves(DoorHandle handle)
        {
            var door = handle.Door;
            if (door == null) return Array.Empty<AimShape>();
            var zones = new List<AimShape>();
            foreach (var leaf in door.Swing != null ? new[] { door.Swing, door.SecondForRobots ? null : door.SwingB } : new[] { door.PanelA, door.PanelB })
            {
                var drawn = leaf != null ? leaf.GetComponentInChildren<MeshRenderer>() : null;
                if (drawn == null) continue;
                var zone = Zone(handle, leaf, handle.SpanOn(drawn.bounds.center));
                zone.Shape.enabled = false; // (the door is built shut)
                zones.Add(zone);
            }
            return zones.ToArray();
        }

        /// <summary>The zones in every prefab already built that lacks them.</summary>
        internal static void AddMissing()
        {
            int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!Lacks(prefab)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!Dress(root)) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                    Debug.Log($"[Builder] aim zones: {Path.GetFileNameWithoutExtension(path)}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            if (changed > 0) Debug.Log($"[Builder] aim zones: {changed} prefabs");
        }

        /// <summary>Whether something in the prefab has no zone yet.</summary>
        static bool Lacks(GameObject prefab)
        {
            if (prefab == null) return false;
            var has = new HashSet<Component>();
            foreach (var zone in prefab.GetComponentsInChildren<AimShape>(true)) has.Add(zone.Of);
            foreach (var part in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                if (part != null && !has.Contains(part) && !PrefabUtility.IsPartOfPrefabInstance(part)
                    && (part is IReachTarget || (part is Detector && part.GetComponentInChildren<Collider>(true) == null))) return true;
            return false;
        }
    }
}
