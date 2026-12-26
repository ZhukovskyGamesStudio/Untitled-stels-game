using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The one light path's numbers (<see cref="LampFixtureRules"/>): what the surfaces' shader is handed of a ceiling
    /// fixture and what it makes of it — the far form of a face's light against the face summed in small pieces and
    /// against what the lamp's own Light gave, the fade to its reach, a spot's cone, the table of the rooms' runs.
    /// </summary>
    public class LampFixtureRulesTests
    {
        /// <summary>A face of the list at the origin's height <paramref name="y"/>, light of 1, flat.</summary>
        static Vector4[] Face(float halfX, float halfZ, float y = 2.7f, float range = 100f, bool flat = true, float outer = 0f, float inner = 0f)
        {
            var list = new Vector4[LampFixtureRules.Stride];
            LampFixtureRules.Pack(list, 0, new Vector3(0f, y, 0f), halfX, halfZ, y, range, Vector3.one, flat, outer, inner);
            return list;
        }

        /// <summary>
        /// The light a flat face of intensity 1 (straight down) puts on a point, summed over the face in small pieces:
        /// each piece a flat diffuser — its cosine, the surface's, over the distance squared.
        /// </summary>
        static float Summed(float halfX, float halfZ, float y, Vector3 point, Vector3 normal, int n = 96)
        {
            double sum = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    var at = new Vector3(((i + 0.5f) / n * 2f - 1f) * halfX, y, ((j + 0.5f) / n * 2f - 1f) * halfZ);
                    var r = at - point;
                    float r2 = r.sqrMagnitude;
                    sum += Mathf.Max(0f, Vector3.Dot(normal, r)) * r.y / (r2 * r2);
                }
            return (float)(sum / (n * n));
        }

        [Test]
        public void TheFarFormIsTheFacesLightFromThreeHalfDiagonalsOn()
        {
            foreach (var (hx, hz) in new[] { (0.3f, 0.3f), (0.6f, 0.3f), (0.6f, 0.15f) })
            {
                var list = Face(hx, hz);
                float diagonal = Mathf.Sqrt(hx * hx + hz * hz);
                foreach (var (k, floor, any) in new[] { (LampFixtureRules.FarFrom, 0.035f, 0.02f), (LampFixtureRules.FarTo, 0.006f, 0.01f) })
                {
                    float d = k * diagonal;
                    float under = Summed(hx, hz, 2.7f, new Vector3(0f, 2.7f - d, 0f), Vector3.up);
                    foreach (float tilt in new[] { 0f, 10f, 20f, 40f, 60f, 75f })
                        foreach (float turn in new[] { 0f, 30f, 45f, 90f })
                        {
                            float t = tilt * Mathf.Deg2Rad, p = turn * Mathf.Deg2Rad;
                            var point = new Vector3(d * Mathf.Sin(t) * Mathf.Cos(p), 2.7f - d * Mathf.Cos(t), d * Mathf.Sin(t) * Mathf.Sin(p));
                            var towards = new Vector3(-Mathf.Cos(p), 0f, -Mathf.Sin(p));
                            foreach (var normal in new[] { Vector3.up, towards, (Vector3.up + towards).normalized, new Vector3(Mathf.Sin(p), 0f, -Mathf.Cos(p)), Vector3.forward })
                            {
                                float real = Summed(hx, hz, 2.7f, point, normal), far = LampFixtureRules.Far(list, 0, point, normal);
                                // (against the light straight under the face at that distance: a wall under the lamp that
                                // half the face lights from the side gets next to nothing, and is off by a part of that)
                                Assert.AreEqual(real, far, any * under, $"{hx}x{hz} at {k} half diagonals, {tilt}° off, turned {turn}°, facing {normal}");
                                if (normal == Vector3.up && real > 0.01f * under) Assert.AreEqual(1f, far / real, floor, $"a floor {tilt}° off a {hx}x{hz} face at {k} half diagonals");
                            }
                        }
                }
            }
        }

        [Test]
        public void TheWalkedFormFadesIntoTheFarOneWithoutAStep()
        {
            float from = LampFixtureRules.FarFrom, to = LampFixtureRules.FarTo;
            Assert.AreEqual(1f, LampFixtureRules.Near(0f));
            Assert.AreEqual(1f, LampFixtureRules.Near(from * from), 1e-6f, "all of it walked up to where the fade starts");
            Assert.AreEqual(0f, LampFixtureRules.Near(to * to), 1e-6f, "all of it the far form from where it ends");
            Assert.AreEqual(0f, LampFixtureRules.Near(1000f));
            float last = 1f;
            for (float k = from; k <= to; k += 0.05f)
            {
                float near = LampFixtureRules.Near(k * k);
                Assert.LessOrEqual(near, last + 1e-6f);
                Assert.Less(last - near, 0.04f, "no step");
                last = near;
            }
            // (the shader has the two ends as numbers: 25 and 1 / 16)
            Assert.AreEqual(25f, to * to);
            Assert.AreEqual(0.0625f, 1f / (to * to - from * from));
        }

        /// <summary>
        /// Far off, a pooled fixture's light is what its own Light put there (a point light under the pooled cookie of a
        /// flat diffuser: the cosine from straight down) and what the room's solve counts for it.
        /// </summary>
        [Test]
        public void AFixtureFarOffLightsAsItsOwnLightDid()
        {
            // (a small face: from six of its half diagonals on its size is under 2 % of the light straight under it)
            var list = Face(0.15f, 0.15f, 2.7f, 9f);
            foreach (var point in new[] { new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 1f), new Vector3(3f, 0.8f, -2f), new Vector3(-1f, 1.2f, 4f) })
                foreach (var normal in new[] { Vector3.up, new Vector3(-0.6f, 0.8f, 0f), Vector3.back })
                {
                    var to = new Vector3(0f, 2.7f, 0f) - point;
                    float distance = to.magnitude;
                    var l = to / distance;
                    // (a point light: its fade and inverse square, the diffuser's cosine as its cookie, the surface's own)
                    float lights = LightMath.Attenuation(distance, 9f) * l.y * Mathf.Max(0f, Vector3.Dot(normal, l));
                    Assert.AreEqual(lights, LampFixtureRules.Far(list, 0, point, normal), 0.02f * LightMath.Attenuation(distance, 9f) + 1e-6f, $"{point} facing {normal}");
                }
            // (past its reach, and level with its face or above it: nothing)
            Assert.AreEqual(0f, LampFixtureRules.Far(list, 0, new Vector3(9.5f, 2f, 0f), Vector3.up));
            Assert.AreEqual(0f, LampFixtureRules.Far(list, 0, new Vector3(1f, 2.7f, 0f), Vector3.left));
            Assert.AreEqual(0f, LampFixtureRules.Far(list, 0, new Vector3(1f, 3f, 0f), Vector3.down));
            // (a fixture that reaches nothing — a dead lamp's range of 0)
            Assert.AreEqual(0f, LampFixtureRules.Far(Face(0.3f, 0.3f, 2.7f, 0f), 0, Vector3.zero, Vector3.up));
        }

        [Test]
        public void TheFadeIsThePipelinesWithoutItsInverseSquare()
        {
            const float range = 7f;
            foreach (float d in new[] { 0.6f, 1f, 3f, 5f, 6.5f, 6.99f })
                Assert.AreEqual(LightMath.Attenuation(d, range) * d * d, LampFixtureRules.Fade(d * d, 1f / (range * range)), 1e-5f, $"{d} m");
            Assert.AreEqual(0f, LampFixtureRules.Fade(49f, 1f / 49f));
            Assert.AreEqual(0f, LampFixtureRules.Fade(100f, 1f / 49f));
        }

        [Test]
        public void ASpotsConeIsThePipelines()
        {
            // (a tall room's lamp: a spot straight down)
            const float outer = 90f, inner = 60f;
            var cone = LampFixtureRules.Cone(outer, inner);
            foreach (float angle in new[] { 0f, 20f, 29f, 35f, 40f, 44f, 46f, 60f })
            {
                float cos = Mathf.Cos(angle * Mathf.Deg2Rad), share = Mathf.Clamp01(cos * cone.x + cone.y);
                Assert.AreEqual(LightMath.SpotFactor(angle, inner, outer), share * share, 1e-4f, $"{angle}° off its axis");
            }
            Assert.AreEqual(new Vector2(0f, 1f), LampFixtureRules.Cone(0f, 0f), "a point light: all of it everywhere");
            // (and in the list: under the spot all of a point's light, outside its cone none)
            var list = Face(0.3f, 0.3f, 4f, 20f, false, outer, inner);
            Assert.AreEqual(1f / 16f, LampFixtureRules.Far(list, 0, Vector3.zero, Vector3.up), 1e-3f);
            Assert.AreEqual(0f, LampFixtureRules.Far(list, 0, new Vector3(5f, 0f, 0f), Vector3.up));
        }

        [Test]
        public void AFlatFaceIsThePooledLampOfTheLook()
        {
            Assert.IsTrue(LampFixtureRules.Flat(false, true, 1f));
            Assert.IsFalse(LampFixtureRules.Flat(true, true, 1f), "a spot is a point in its cone");
            Assert.IsFalse(LampFixtureRules.Flat(false, false, 1f), "an even lamp is a point");
            Assert.IsFalse(LampFixtureRules.Flat(false, true, 0f), "the look's lamps are not flat diffusers");
            var shown = new Color(0.5f, 0.25f, 1f);
            Assert.AreEqual(new Vector3(0.5f, 0.25f, 1f) * (0.8f * LightMath.PoolGain(1f)), LampFixtureRules.Light(shown, false, true, 0.8f, 1f));
            Assert.AreEqual(new Vector3(0.5f, 0.25f, 1f) * 0.8f, LampFixtureRules.Light(shown, true, false, 0.8f, 1f), "a spot is not gathered under itself");
        }

        [Test]
        public void TheListHoldsAFixtureInFourVectors()
        {
            var list = new Vector4[LampFixtureRules.Stride * 2];
            LampFixtureRules.Pack(list, 1, new Vector3(3f, 2.7f, 5f), 0.6f, 0.3f, 2.65f, 8f, new Vector3(1f, 2f, 3f), true, 0f, 0f, 4);
            Assert.AreEqual(Vector4.zero, list[0], "its neighbour is not touched");
            Assert.AreEqual(new Vector4(3f, 2.7f, 5f, 1f / 64f), list[4]);
            Assert.AreEqual(new Vector4(0.6f, 0.3f, 2.65f, 5f), list[5], "half sides, its light's height, its map's number + 1");
            Assert.AreEqual(new Vector4(1f, 2f, 3f, 1f), list[6]);
            Assert.AreEqual(new Vector4(0f, 1f, 0f, 0f), list[7]);
            LampFixtureRules.Pack(list, 0, Vector3.zero, 0.3f, 0.3f, 0f, 0f, Vector3.one, false, 0f, 0f);
            Assert.AreEqual(0f, list[0].w, "no reach: the shader steps over it");
            Assert.AreEqual(0f, list[1].w, "no map");
            Assert.AreEqual(0f, list[2].w, "a point");
        }

        [Test]
        public void ACellListsTheFixturesOfItsRoomThatReachIt()
        {
            // (two rooms side by side along x, 4 x 4 m and 12 x 4 m: cells 0..7 and 8..31; the plan's corner at (10, 20))
            var house = new HousePlan(1, 32, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 32; x++) house.Set(0, x, z, CellKind.Room, x < 8 ? 0 : 1);
            house.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            house.Rooms.Add(new PlanRoom { Id = 1, Area = 48f });
            house.DeriveWalls();
            var plan = new LightGrid(house);
            var origin = new Vector2(10f, 20f);
            // (fixture 0 is the small room's; 1..3 the long room's: by the wall, at its far end, and one that reaches nothing)
            var at = new[] { new Vector3(12f, 2.7f, 22f), new Vector3(15f, 2.7f, 22f), new Vector3(25f, 2.7f, 22f), new Vector3(20f, 2.7f, 22f) };
            var range = new[] { 6f, 6f, 6f, 0f };
            var runs = new Dictionary<int, Vector2Int> { [0] = new Vector2Int(0, 1), [1] = new Vector2Int(1, 3) };
            var list = new List<int> { 99 };
            const float slack = 0.2f;
            var table = LampFixtureRules.Cells(plan, origin, runs, at, range, slack, list);
            Assert.AreEqual(plan.NX * plan.Floors * plan.NZ * 4, table.Length);
            List<int> Of(int x, int z)
            {
                int k = (x + plan.NX * (0 + plan.Floors * z)) * 4;
                int first = table[k] + 256 * table[k + 1] + 65536 * table[k + 2], count = table[k + 3];
                return list.GetRange(first, count);
            }
            CollectionAssert.AreEqual(new[] { 0 }, Of(2, 2), "the small room's cell: its own fixture, never the next room's by the wall");
            CollectionAssert.AreEqual(new[] { 1 }, Of(9, 4), "the long room by the wall: the far end's does not reach");
            CollectionAssert.AreEqual(new[] { 1, 2 }, Of(20, 4), "its middle: both");
            CollectionAssert.AreEqual(new[] { 2 }, Of(31, 0));
            // every place a fixture's light reaches finds it in its cell's list, a step off the cell too
            var rng = new System.Random(5);
            for (int n = 0; n < 4000; n++)
            {
                var p = new Vector2(origin.x + (float)rng.NextDouble() * 16f, origin.y + (float)rng.NextDouble() * 4f);
                int x = Mathf.Min((int)((p.x - origin.x) / HousePlan.Res), plan.NX - 1), z = Mathf.Min((int)((p.y - origin.y) / HousePlan.Res), plan.NZ - 1);
                int room = plan.RoomAt(0, x, z);
                var listed = Of(x, z);
                var off = p + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized * (slack * (float)rng.NextDouble());
                for (int i = 0; i < at.Length; i++)
                {
                    bool own = i >= runs[room].x && i < runs[room].x + runs[room].y;
                    bool reached = range[i] > 0f && Vector2.Distance(off, new Vector2(at[i].x, at[i].z)) <= range[i];
                    if (own && reached) CollectionAssert.Contains(listed, i, $"fixture {i} reaches ({off.x:0.00}, {off.y:0.00}) by cell {x}, {z}");
                    if (!own) CollectionAssert.DoesNotContain(listed, i);
                }
                CollectionAssert.DoesNotContain(listed, 3, "a light without a reach lights nothing");
            }
        }

        [Test]
        public void ACellsListHoldsNoMoreThanAByteCounts()
        {
            var house = new HousePlan(1, 2, 2);
            for (int z = 0; z < 2; z++)
                for (int x = 0; x < 2; x++) house.Set(0, x, z, CellKind.Room, 0);
            house.Rooms.Add(new PlanRoom { Id = 0, Area = 1f });
            house.DeriveWalls();
            var plan = new LightGrid(house);
            var at = new Vector3[300];
            var range = new float[300];
            for (int i = 0; i < 300; i++) { at[i] = new Vector3(0.5f, 2.7f, 0.5f); range[i] = 5f; }
            var list = new List<int>();
            var table = LampFixtureRules.Cells(plan, Vector2.zero, new Dictionary<int, Vector2Int> { [0] = new Vector2Int(0, 300) }, at, range, 0.2f, list);
            Assert.AreEqual(LampFixtureRules.MostInCell * 4, list.Count);
            for (int k = 0; k < 4; k++)
            {
                Assert.AreEqual(LampFixtureRules.MostInCell, table[k * 4 + 3]);
                Assert.AreEqual(k * LampFixtureRules.MostInCell, table[k * 4] + 256 * table[k * 4 + 1] + 65536 * table[k * 4 + 2], "where its list starts among the cells' lists");
            }
        }
    }
}
