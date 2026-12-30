using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What tells a player about a door — its lamps, the storage sign, the vault's plate, the exit sign — is in sight: out of the wall, under the ceiling.</summary>
    public class DoorSignTests
    {
        const float Face = LevelMetrics.WallThickness / 2f + DecorGeometry.FinishLift;

        static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Level/{name}.prefab");

        static Bounds Of(Renderer r, Transform root)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh.bounds;
            var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(mesh.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            return b;
        }

        [Test]
        public void LockLampsStandOutOfTheWallOnBothSides()
        {
            int doors = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Level" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var door = prefab.GetComponent<AutoDoor>();
                if (door == null || door.LockLamps == null) continue;
                var over = door.LockLamps.Where(r => r.transform.parent == prefab.transform).Select(r => Of(r, prefab.transform)).ToList();
                if (over.Count == 0) continue;
                doors++;
                Assert.IsTrue(over.Any(b => b.max.z > Face + 0.05f) && over.Any(b => b.min.z < -Face - 0.05f), $"{prefab.name}: past the casing on both faces");
                foreach (var b in over)
                {
                    Assert.GreaterOrEqual(Mathf.Abs(b.center.z) + b.extents.z, Face + 0.05f, $"{prefab.name}: a lamp inside the wall");
                    Assert.LessOrEqual(b.max.y, LevelMetrics.WallHeight, $"{prefab.name}: a lamp over the ceiling");
                    Assert.GreaterOrEqual(b.min.y, LevelMetrics.DoorHeight, $"{prefab.name}: a lamp in the opening");
                }
            }
            Assert.Greater(doors, 5);
        }

        [Test]
        public void TheSignsAreUnderTheCeilingAndOverTheDoorsTrim()
        {
            foreach (var sign in new[] { DoorPlacer.StorageSign, DoorPlacer.VaultSign })
            {
                Assert.LessOrEqual(sign.Center.y + sign.HalfHeight, LevelMetrics.WallHeight, "under the ceiling");
                Assert.GreaterOrEqual(sign.Center.y - sign.HalfHeight, LevelMetrics.DoorHeight + 0.16f, "over the casing");
            }
            var storage = Prefab("StorageDoor");
            foreach (var r in storage.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Sign")))
                Assert.LessOrEqual(Of(r, storage.transform).max.y, LevelMetrics.WallHeight, r.name);
            // the vault's plate hangs at the sign's middle, clear of the round door's ring
            var plate = Prefab("VaultPanel");
            foreach (var r in plate.GetComponentsInChildren<MeshRenderer>(true))
            {
                var b = Of(r, plate.transform);
                Assert.LessOrEqual(Mathf.Max(b.max.y, -b.min.y), DoorPlacer.VaultSign.HalfHeight + 0.005f, r.name);
                Assert.LessOrEqual(Mathf.Max(b.max.x, -b.min.x), DoorPlacer.VaultSign.HalfWidth + 0.005f, r.name);
            }
            var vault = Prefab("VaultDoor");
            float ring = vault.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>() != null && !r.name.StartsWith("Wall")).Max(r => Of(r, vault.transform).max.y);
            Assert.LessOrEqual(ring, DoorPlacer.VaultSign.Center.y - DoorPlacer.VaultSign.HalfHeight, "the round door's ring under the plate");
        }

        [Test]
        public void TheExitSignShowsOnBothFacesOfItsWall()
        {
            var sign = Prefab("ExitSign");
            var eye = sign.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name.StartsWith("Eye"));
            var b = Of(eye, sign.transform);
            Assert.GreaterOrEqual(b.max.z, Face + 0.05f);
            Assert.LessOrEqual(b.min.z, -Face - 0.05f);
        }

        [Test]
        public void NothingOfTheServicesHangsBeforeASign()
        {
            var art = TestAssets.LevelArt;
            int signs = 0;
            foreach (var (seed, house) in new[] { (99991, 4), (7, 3), (42, 5), (12, 4) })
            {
                var l = TestHouses.Get(seed, house);
                ActiveLevel.Load(l, art);
                foreach (var s in ActiveLevel.Shell.Signs)
                {
                    signs++;
                    Assert.AreEqual(1f, s.Along.magnitude, 1e-3f);
                    var n = new Vector3(-s.Along.z, 0f, s.Along.x);
                    foreach (var part in UtilityPlan.Make(l, ActiveLevel.Shell))
                    {
                        if (part.Slot is UtilitySlot.Conduit) continue; // (the thin cables that run to the door itself)
                        var d = part.Center - s.Center;
                        float across = Mathf.Abs(Vector3.Dot(d, n)) - Mathf.Abs(Vector3.Dot(part.Size, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z)))) / 2f;
                        float along = Mathf.Abs(Vector3.Dot(d, s.Along)) - Mathf.Abs(Vector3.Dot(part.Size, new Vector3(Mathf.Abs(s.Along.x), 0f, Mathf.Abs(s.Along.z)))) / 2f;
                        float up = Mathf.Abs(d.y) - part.Size.y / 2f;
                        Assert.IsFalse(across < 0.5f && along < s.HalfWidth && up < s.HalfHeight, $"seed {seed}: {part.Slot} at {part.Center} before the sign at {s.Center}");
                    }
                }
            }
            Assert.Greater(signs, 0);
            ActiveLevel.Clear();
        }

        [Test]
        public void ARoomsPlateSaysItsNumberAndNameInBothLanguages()
        {
            foreach (string name in RoomTitles.All) Assert.IsTrue(Loc.Has(RoomTitles.KeyOf(name)), $"no text for {name}");
            foreach (SignDesign design in System.Enum.GetValues(typeof(SignDesign)))
            {
                var prefab = TestAssets.LevelArt.RoomPlates[(int)design];
                var go = Object.Instantiate(prefab);
                try
                {
                    var plate = go.GetComponent<RoomPlate>();
                    plate.Show(new RoomPlateSpot { Number = 214, Title = "xray", Unit = HospitalUnit.Diagnostics });
                    Assert.AreEqual("214", plate.Number.text);
                    Assert.AreEqual(Loc.T("room.xray"), plate.Title.text);
                    Assert.IsTrue(plate.Strip.enabled, "its department's colour");
                    Assert.AreEqual(prefab.GetComponent<RoomPlate>().UnitColours.Length, (int)HospitalUnit.Admin + 1);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        /// <summary>User's references, 2026-12-29: one design of signs a hospital, and a direction sign says which rooms are that way.</summary>
        [Test]
        public void AHospitalsSignsAreOfOneDesignAndNameTheRooms()
        {
            Assert.AreEqual(HospitalProfile.SignDesigns, Enumerable.Range(1, 60).Select(HospitalProfile.SignsOf).Distinct().Count(), "every design is met");
            var art = TestAssets.LevelArt;
            foreach (var signs in new[] { art.WaySigns, art.FloorSigns, art.RoomPlates })
            {
                Assert.AreEqual(HospitalProfile.SignDesigns, signs.Length);
                Assert.AreEqual(signs.Length, signs.Distinct().Count());
                foreach (var sign in signs)
                {
                    // (drawn with the scene and lit by the room, not over the finished picture; put away when far)
                    CollectionAssert.AreEquivalent(sign.GetComponentsInChildren<Canvas>(true), sign.GetComponent<SignReach>().Faces, sign.name);
                    foreach (var g in sign.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    {
                        Assert.AreEqual("Stealth/SignInk", g.material.shader.name, $"{sign.name}: {g.name} takes the light");
                        Assert.AreNotEqual(LevelMetrics.WorldTextLayer, g.gameObject.layer, $"{sign.name}: {g.name}");
                        Assert.IsTrue(g.GetComponentInParent<Canvas>(true).additionalShaderChannels.HasFlag(AdditionalCanvasShaderChannels.Normal), $"{sign.name}: its light needs its normals");
                    }
                    foreach (var mf in sign.GetComponentsInChildren<MeshFilter>(true)) FacesOutwards(mf.sharedMesh);
                }
            }

            var l = TestHouses.First(HouseKind.Hospital, 1, seed => 1 + seed % 4)[0];
            var ways = Wayfinding.Of(l);
            int named = 0;
            foreach (var prefab in art.WaySigns)
            {
                var go = Object.Instantiate(prefab);
                try
                {
                    var sign = go.GetComponent<WaySign>();
                    foreach (var post in ways.Posts)
                    {
                        sign.Show(post, l);
                        for (int i = 0; i < post.Rows.Count; i++)
                        {
                            var row = post.Rows[i];
                            var numbers = RoomPlates.Of(l).Where(p => p.Floor == post.Floor && p.Unit == row.Unit).Select(p => p.Number).ToList();
                            string expected = row.Target != WayTarget.Unit || numbers.Count == 0 ? "" : numbers.Min() == numbers.Max() ? $"{numbers.Min()}" : $"{numbers.Min()}–{numbers.Max()}";
                            Assert.AreEqual(expected, sign.Numbers[i].text);
                            if (expected != "") named++;
                        }
                        if (sign.Foot != null) Assert.AreEqual(-sign.Plate.localScale.y, sign.Foot.localPosition.y, 1e-4f, "the lower rail at the plate's edge");
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }
            Assert.Greater(named, 0, "rooms on the signs");
        }

        static void FacesOutwards(Mesh mesh)
        {
            var (v, n, t) = (mesh.vertices, mesh.normals, mesh.triangles);
            for (int i = 0; i < t.Length; i += 3)
            {
                var way = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (way.sqrMagnitude < 1e-16f) continue; // (normalized gives zero for a chamfer's 2 mm corners)
                Assert.Greater(Vector3.Dot(way / way.magnitude, n[t[i]]), 0.5f, $"{mesh.name}: a face looks inwards");
            }
        }
    }
}
