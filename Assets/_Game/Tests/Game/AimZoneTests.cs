using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// What E is pressed at is met by one cast from the eyes (<see cref="ReachSearch"/>): everything worked at by hand has
    /// its zone (<see cref="AimShape"/>), and the cast finds what asking every thing of the house one by one would.
    /// </summary>
    public class AimZoneTests
    {
        [Test, Category("Assets")]
        public void EverythingWorkedAtByHandHasItsZone()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var zones = prefab.GetComponentsInChildren<AimShape>(true);
                foreach (var zone in zones)
                {
                    Assert.AreEqual(LevelMetrics.AimLayer, zone.gameObject.layer, $"{path}: a zone on another layer is met by everything");
                    Assert.IsTrue(zone.Shape != null && zone.Shape.isTrigger, $"{path}: a zone is nothing to bump into");
                    Assert.IsNotNull(zone.Of, path);
                }
                foreach (var part in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (part is not IReachTarget target) continue;
                    var own = part is Interactable used ? used.AimZone : zones.FirstOrDefault(z => z.Of == part); // (a door's leaves have more)
                    Assert.IsNotNull(own, $"{path}: {part.GetType().Name} cannot be looked at (no AimShape: Tools/dev.sh assets)");
                    var (from, to, radius) = target.AimSpan;
                    var (a, b, r) = own.Span;
                    Assert.AreEqual(radius, r, 0.01f, $"{path}: {part.GetType().Name}");
                    Assert.Less(Mathf.Min((a - from).magnitude + (b - to).magnitude, (a - to).magnitude + (b - from).magnitude), 0.02f, $"{path}: {part.GetType().Name}");
                }
            }
        }

        /// <summary>A house left standing is round whatever the next test puts up (the van's driver looked at its stairs).</summary>
        [TearDown]
        public void ClearTheHouse() => ActiveLevel.Clear();

        [Test]
        public void TheCastFindsWhatAskingEveryThingWould()
        {
            var layout = TestHouses.First(HouseKind.Hospital, 1, seed => 1 + seed % 4)[0];
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            Physics.SyncTransforms();
            var root = ActiveLevel.Root;
            var used = root.GetComponentsInChildren<Interactable>().Where(i => i.Index >= 0).ToList();
            var safes = root.GetComponentsInChildren<SafeBox>().ToList();
            var terminals = root.GetComponentsInChildren<SecurityTerminal>().ToList();
            Assert.Greater(used.Count, 100, "a house full of things to use");
            var rng = new System.Random(5);
            int found = 0;
            for (int k = 0; k < 3000; k++)
            {
                // somewhere round a thing, looking about its way: near its edge as often as at it
                var thing = used[rng.Next(used.Count)];
                var feet = thing.Point + new Vector3((float)rng.NextDouble() * 4f - 2f, 0f, (float)rng.NextDouble() * 4f - 2f);
                feet.y = LevelLayout.FloorY(LevelLayout.FloorOf(thing.Point.y));
                var eye = feet + Vector3.up * 1.62f;
                var at = thing.Point + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
                var aim = new Aim(eye, at - eye);
                var hands = feet + Vector3.up * 1.2f;
                Same(used, feet, hands, 2.4f, aim, ref found);
                Same(safes, feet, hands, SafeBox.Reach, aim, ref found);
                Same(terminals, feet, hands, SecurityTerminal.Reach, aim, ref found);
            }
            Assert.Greater(found, 300, "the looks find nothing: they compare nothing");
        }

        static void Same<T>(List<T> all, Vector3 feet, Vector3 hands, float reach, Aim aim, ref int found) where T : Component, IReachTarget
        {
            // (a look along the very edge of a zone may go either way)
            var surely = Asked(all, feet, hands, reach, aim, -0.01f);
            if (surely != Asked(all, feet, hands, reach, aim, 0.01f)) return;
            foreach (var t in all)
            {
                // (the eyes inside the zone: met by any look towards its middle)
                var (a, b, r) = t.AimSpan;
                if ((Nearest(a, b, aim.Eye) - aim.Eye).magnitude < r + 0.01f) return;
            }
            var got = ReachSearch.Nearest<T>(feet, hands, reach, aim);
            Assert.AreSame(surely, got, $"{typeof(T).Name}: asked one by one {Name(surely)}, by the cast {Name(got)}, from {aim.Eye} to {aim.Forward}");
            if (got != null) found++;
        }

        static string Name(Component c) => c == null ? "nothing" : $"{c.GetType().Name} {c.transform.position}";

        static Vector3 Nearest(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            return ab.sqrMagnitude < 1e-8f ? a : a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        }

        /// <summary>As it was before the zones: every thing of the house asked whether the look passes it.</summary>
        static T Asked<T>(List<T> all, Vector3 player, Vector3 hands, float reach, Aim aim, float wider) where T : Component, IReachTarget
        {
            T best = null;
            float bestD = reach;
            foreach (var t in all)
            {
                var p = t.ReachPoint;
                if (Mathf.Abs(player.y + ReachSearch.Middle - p.y) > ReachSearch.Band) continue;
                float d = FlatMath.Distance(p, player);
                if (d > bestD || d > t.MaxReach || !t.CanReach(player)) continue;
                var (a, b, r) = t.AimSpan;
                if (!aim.At(a, b, r + wider)) continue;
                var into = t.HandsTo;
                if (into.HasValue && !Perception.ReachClear(hands, into.Value, t.ReachRoot)) continue;
                best = t;
                bestD = d;
            }
            return best;
        }

        /// <summary>On the van's shelves things lie one over the other: the one looked at is taken, not the one a little nearer to the player.</summary>
        [Test]
        public void OfThingsOneOverTheOtherTheOneLookedAtIsMeant()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Stealth.Vehicles.CargoPiece>("Assets/_Game/Prefabs/Vehicles/CargoPiece.prefab");
            Stealth.Vehicles.CargoPiece low = Object.Instantiate(prefab), high = Object.Instantiate(prefab);
            try
            {
                var far = new Vector3(500f, 0f, 500f); // (away from whatever else stands in the scene)
                low.Configure(0);
                high.Configure(1);
                low.transform.position = far + new Vector3(0f, 0.72f, 0f);
                high.transform.position = far + new Vector3(0.05f, 1.14f, 0f);
                Physics.SyncTransforms();
                var eye = far + new Vector3(0.7f, 1.62f, 0f);
                Assert.AreSame(low, Stealth.Vehicles.CargoPiece.LookedAt(new Aim(eye, low.Point - eye)));
                Assert.AreSame(high, Stealth.Vehicles.CargoPiece.LookedAt(new Aim(eye, high.Point - eye)));
                Assert.IsNull(Stealth.Vehicles.CargoPiece.LookedAt(new Aim(eye, Vector3.up)));
            }
            finally { Object.DestroyImmediate(low.gameObject); Object.DestroyImmediate(high.gameObject); }
        }

        [Test]
        public void WhatIsNearIsWhatGoingThroughThemAllWouldFind()
        {
            var layout = TestHouses.First(HouseKind.Hospital, 1, seed => 1 + seed % 4)[0];
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            Physics.SyncTransforms();
            var doors = ActiveLevel.Root.GetComponentsInChildren<AutoDoor>().ToList();
            var grates = ActiveLevel.Root.GetComponentsInChildren<VentGrate>().ToList();
            Assert.Greater(doors.Count, 10);
            Assert.Greater(grates.Count, 3);
            Near(doors, 14f);
            Near(doors, 3f);
            Near(grates, 1f);
        }

        static void Near<T>(System.Collections.Generic.List<T> all, float radius) where T : Component
        {
            var rng = new System.Random(8);
            var got = new System.Collections.Generic.List<T>();
            for (int k = 0; k < 60; k++)
            {
                var at = all[rng.Next(all.Count)].transform.position + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * radius;
                ReachSearch.Near(at, radius, got);
                // (a zone is round its thing: a few just beyond are met too, whoever asks measures)
                foreach (var t in all)
                    if ((t.transform.position - at).magnitude < radius - 0.01f) CollectionAssert.Contains(got, t, $"{t.name} is {(t.transform.position - at).magnitude:0.00} m from {at}");
            }
        }

        [Test]
        public void TheEyesInsideAZoneLookAtItOnlyFacingIt()
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/Crate.prefab"));
            try
            {
                var crate = go.GetComponentInChildren<Interactable>();
                crate.Configure(0);
                Physics.SyncTransforms();
                var (a, b, r) = ((IReachTarget)crate).AimSpan;
                var eye = (a + b) * 0.5f + Vector3.forward * (r * 0.5f);
                bool Met(Vector3 way) => ReachSearch.Under(new Aim(eye, way)).Any(z => z.Of == crate);
                Assert.IsTrue(Met(Vector3.back), "towards its middle");
                Assert.IsFalse(Met(Vector3.forward), "turned away from it");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
