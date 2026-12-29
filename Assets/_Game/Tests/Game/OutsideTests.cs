using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The outside: the gas kept visually away from the house, the sky above it, a few windows, furniture sized to a person.</summary>
    public class OutsideTests
    {
        static readonly OpenAir House = new(Plan(1, 40, 40, (_, x, z) => x >= 10 && x < 30 && z >= 10 && z < 30)); // a 10 x 10 m house around (10, 10)

        static HousePlan Plan(int floors, int nx, int nz, System.Func<int, int, int, bool> inside)
        {
            var plan = new HousePlan(floors, nx, nz);
            for (int f = 0; f < floors; f++)
                for (int z = 0; z < nz; z++)
                    for (int x = 0; x < nx; x++)
                        plan.Set(f, x, z, inside(f, x, z) ? CellKind.Room : CellKind.Outside, 0);
            return plan;
        }

        [Test]
        public void TheGasIsDrawnBetweenTheWingsAndOnTheTerraces()
        {
            // two storeys: a U open to −z (its yard x 10…20, z 0…15), the upper one only over the back, x 0…30, z 15…25
            var air = new OpenAir(Plan(2, 60, 50, (f, x, z) => z >= 30 || (f == 0 && (x < 20 || x >= 40))));
            Assert.AreEqual(5f, air.FarAt(new Vector3(15f, 1f, 5f)), 0.3f, "the yard's middle: as far as its nearest wall");
            Assert.AreEqual(0f, air.FarAt(new Vector3(5f, 1f, 5f)), "in a wing");
            Assert.AreEqual(5f, air.FarAt(new Vector3(5f, LevelLayout.FloorY(1) + 1f, 10f)), 0.3f, "the terrace over the wing");
            Assert.AreEqual(OpenAir.Reach, air.FarAt(new Vector3(15f, 1f, -60f)), "far off");
        }

        [Test]
        public void EveryOpenCellWithinTheBoxLiesInAPocket()
        {
            foreach (var layout in TestHouses.Kinds(3).Select(k => k.layout).Concat(TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4)))
            {
                var plan = layout.Plan;
                var air = layout.OpenAir;
                Assert.LessOrEqual(air.Pockets.Count, OpenAir.MaxPockets);
                for (int f = 0; f < plan.Floors; f++)
                    for (int z = 0; z < plan.NZ; z++)
                        for (int x = 0; x < plan.NX; x++)
                        {
                            var c = HousePlan.CellCenter(x, z);
                            var p = new Vector3(c.x, LevelLayout.FloorY(f) + 1f, c.y);
                            bool open = plan.KindAt(f, x, z) == CellKind.Outside;
                            if (open != (air.Far[((z + 32) * air.Floors + f) * air.NX + x + 32] > 0)) Assert.Fail($"{layout.PlanKind} {layout.Seed}: {p} open {open}, but not so for the gas");
                            if (open && !air.Pockets.Any(k => k.Area.Contains(c) && p.y >= k.From)) Assert.Fail($"{layout.PlanKind} {layout.Seed}: the open air at {p} is in no pocket");
                        }
            }
        }

        [Test]
        public void TheGasThickensLinearlyOverTenMetresFromTheWalls()
        {
            var w = new StyleWorld();
            Assert.AreEqual(10f, w.GasClear, "the street's fog thickens over 10 m from the house");
            Assert.AreEqual(0f, GasView.Density(new Vector3(10f, 1f, 10f), House, w), "none inside");
            Assert.AreEqual(0f, GasView.Density(new Vector3(15f, 1f, 10f), House, w), w.GasDensity * 0.02f, "none at the wall");
            Assert.AreEqual(w.GasDensity * 0.5f, GasView.Density(new Vector3(20f, 1f, 10f), House, w), w.GasDensity * 0.02f, "half way: half");
            Assert.AreEqual(w.GasDensity, GasView.Density(new Vector3(25f, 1f, 10f), House, w), w.GasDensity * 0.02f, "full 10 m out");
            Assert.AreEqual(w.GasDensity, GasView.Density(new Vector3(60f, 1f, 60f), House, w), 1e-4f, "full far away");
        }

        [Test]
        public void TheGasIsALayerOverTheGroundTheSkyShowsAboveIt()
        {
            var w = new StyleWorld();
            var far = new Vector3(60f, 0f, 10f);
            float low = GasView.Density(far + Vector3.up * 1.7f, House, w);
            float roofs = GasView.Density(far + Vector3.up * 7f, House, w);
            float high = GasView.Density(far + Vector3.up * 30f, House, w);
            Assert.AreEqual(w.GasDensity, low, 1e-4f, "eye height is in the full gas");
            Assert.AreEqual(w.GasDensity, roofs, 1e-4f, "so are the neighbours' lower floors: nothing far stands out of it");
            Assert.Less(high, low * 0.01f, "30 m up it is almost clear");
        }

        [Test]
        public void TheDerelictStyleHasASky()
        {
            var style = AssetDatabase.LoadAssetAtPath<VisualStyle>("Assets/_Game/Data/Styles/S16_Derelict.asset");
            Assert.IsNotNull(style.World.Sky, "the world outside");
            Assert.IsNotNull(Shader.Find("Stealth/GasFog"));
            var window = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/Environment/Window.mat");
            Assert.AreEqual(MaterialGloss.GlassShader, window.shader.name, "window glass takes light and mirrors its room");
            Assert.GreaterOrEqual(window.renderQueue, 3000, "and is see-through: the real outside shows through the hole");
            Assert.Less(window.GetColor("_BaseColor").a, 0.5f, "clear glass, not a white panel");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/Window.prefab");
            Assert.IsNotNull(prefab.GetComponent<BoxCollider>(), "the glass stops bodies and items");
        }

        [Test]
        public void TestHousesHaveNoneToTwoWindows()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/_Game/Data/Config/RoomsTest/Level.asset");
            var counts = new System.Collections.Generic.HashSet<int>();
            RoomsTestHouses.RoomsTests(24); // (made at once)
            for (int seed = 1; seed <= 24; seed++)
            {
                var l = RoomsTestHouses.RoomsTest(seed - 1);
                int n = LevelGeometry.WindowSpots(l).Count;
                Assert.That(n, Is.InRange(0, 2), $"seed {seed}");
                Assert.AreEqual(n, LevelGeometry.WindowSpots(l).Count, "the same windows every time");
                counts.Add(n);
            }
            Assert.IsTrue(counts.Contains(0) && counts.Contains(2), "sometimes none, sometimes two");
            Assert.AreEqual(-1, new BuildingSettings().WindowLimit(5), "the game's houses: a window wherever one fits");
        }

        [Test]
        public void WhatFitsALockerCompartmentStandsInsideIt()
        {
            // a compartment of the lockers facing −Z (Tools/Blender/kitchen.py model_lockers): the door 0.10…2.03 m, 0.47 m wide;
            // inside, the floor at 0.10 under the hat shelf (its underside at 1.66), 0.465 m deep behind the carcass's front edge
            var door = new Bounds(new Vector3(0f, 1.065f, -0.2445f), new Vector3(0.47f, 1.93f, 0.021f));
            var inside = new Bounds(new Vector3(0f, 0.8775f, 0.002f), new Vector3(0.47f, 1.555f, 0.465f));
            int fit = 0;
            for (int shape = 0; shape < Items.ItemCatalog.Shapes.Length; shape++)
            {
                if (!Items.ItemCatalog.IsLoot(shape)) continue;
                var size = Items.ItemCatalog.ModelSize(shape);
                if (!Items.StorageMath.Fits(size, door, Vector3.back, 0.46f, drawer: false)) continue;
                fit++;
                var (pos, rot) = Items.StorageMath.LootPose(size, door, Vector3.back, 0.46f, drawer: false);
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = Vector3.Scale(size, new Vector3((corner & 1) - 0.5f, corner >> 1 & 1, (corner >> 2) - 0.5f));
                    var p = pos + rot * local;
                    Assert.IsTrue(inside.Contains(p), $"{Items.ItemCatalog.Shapes[shape].Id}: {p} sticks out of the compartment");
                }
            }
            Assert.Greater(fit, 30, "a locker takes nearly everything");
        }

        [TestCase("Lockers", 2.0f, 2.1f, 0.97f, 1.03f)]
        [TestCase("Cabinet", 1.15f, 1.22f, 0.88f, 0.92f)]
        public void FurnitureIsSizedToAPerson(string prefab, float minH, float maxH, float minW, float maxW)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{prefab}.prefab");
            var meshes = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
            var b = new Bounds();
            bool first = true;
            foreach (var f in meshes)
            {
                var mb = f.sharedMesh.bounds;
                foreach (var c in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.max.y, mb.min.z), new Vector3(mb.max.x, mb.min.y, mb.max.z) })
                {
                    var p = go.transform.InverseTransformPoint(f.transform.TransformPoint(c));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            Assert.That(b.size.y, Is.InRange(minH, maxH), $"{prefab} height (a person is 1.8 m)");
            Assert.That(b.size.x, Is.InRange(minW, maxW), $"{prefab} width");
        }
    }
}
