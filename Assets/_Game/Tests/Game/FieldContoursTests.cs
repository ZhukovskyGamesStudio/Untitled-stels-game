using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The zones of what detectors sense (<see cref="FieldContours"/>) among many doors: until 2026-12-20 every one of the
    /// 9,216 rays asked every leaf near it for its transform, and a hall with cameras and doors ran at 6 frames a second.
    /// </summary>
    public class FieldContoursTests
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly List<GameObject> m_Made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in m_Made) if (go != null) Object.DestroyImmediate(go);
            m_Made.Clear();
        }

        GameObject Put(string prefab, Vector3 at, float yaw)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{prefab}.prefab"), at, Quaternion.Euler(0f, yaw, 0f));
            m_Made.Add(go);
            return go;
        }

        /// <summary>A registry's own list (edit mode enables and spawns nothing: the test fills it by hand).</summary>
        static List<T> Live<T>() => (List<T>)typeof(T).GetField("s_All", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        static void Call(object target, string method)
        {
            for (var t = target.GetType(); t != null; t = t.BaseType)
                if (t.GetMethod(method, Private | BindingFlags.DeclaredOnly, null, System.Type.EmptyTypes, null) is { } m) { m.Invoke(target, null); return; }
        }

        /// <summary>Cameras over a block of doors, and the zones running: <paramref name="run"/> gets what draws them.</summary>
        void AmongDoors(int cameras, int doors, System.Action<FieldContours> run)
        {
            var eyes = SceneQuery.ViewCamera(); // (the empty scene's own, when it has one: the zones are drawn for that one)
            if (eyes == null)
            {
                eyes = new GameObject("Eyes") { tag = "MainCamera" }.AddComponent<Camera>();
                m_Made.Add(eyes.gameObject);
            }
            var (wasAt, wasTurned) = (eyes.transform.position, eyes.transform.rotation);
            eyes.transform.SetPositionAndRotation(new Vector3(8f, 1.6f, -16f), Quaternion.identity); // (the whole block in view, none farther than the 30 m zones are drawn to)
            var allDoors = Live<AutoDoor>();
            var allDetectors = Live<Detector>();
            int wereDoors = allDoors.Count, wereDetectors = allDetectors.Count;
            for (int i = 0; i < doors; i++)
                allDoors.Add(Put(i % 3 == 0 ? "Level/ClinicSwingDoor" : "Level/FlatDoor", new Vector3(i % 10 * 2.2f, 0f, i / 10 * 2.2f), i % 2 * 90f).GetComponent<AutoDoor>());
            for (int i = 0; i < doors; i += 2) allDoors[wereDoors + i].ShowSwing(1f, 1f); // (every other one open)
            for (int i = 0; i < cameras; i++)
                allDetectors.Add(Put("Sensors/SecurityCamera", new Vector3(i % 4 * 5f, 2.6f, i / 4 * 4f), i * 40f).GetComponent<SecurityCamera>());
            Physics.SyncTransforms();
            var fields = new GameObject("Fields").AddComponent<FieldContours>();
            m_Made.Add(fields.gameObject);
            Call(fields, "OnEnable");
            try { run(fields); }
            finally
            {
                Call(fields, "OnDisable");
                eyes.transform.SetPositionAndRotation(wasAt, wasTurned);
                allDoors.RemoveRange(wereDoors, allDoors.Count - wereDoors);
                allDetectors.RemoveRange(wereDetectors, allDetectors.Count - wereDetectors);
            }
        }

        [Test]
        public void SixteenCamerasAmongEightyDoorsCostTheFrameNextToNothing() => AmongDoors(16, 80, fields =>
        {
            var times = new List<double>();
            for (int i = 0; i < 40; i++)
            {
                var watch = Stopwatch.StartNew();
                Call(fields, "LateUpdate");
                times.Add(watch.Elapsed.TotalMilliseconds);
                System.Threading.Thread.Sleep(4); // (the rest of the frame: the worker threads' turn)
            }
            double median = times.Skip(10).OrderBy(x => x).ElementAt(15);
            TestContext.Out.WriteLine($"80 doors, 16 cameras: {median:0.00} ms a frame");
            Assert.AreEqual(16f, Shader.GetGlobalFloat("_FieldCount"), "every camera's zone is drawn");
            Assert.Less(median, 4.0, "ms of the main thread a frame");
            var eye = SceneQuery.ViewCamera().transform;
            eye.position = new Vector3(8f, 1.6f, -26f);
            Call(fields, "LateUpdate");
            Assert.Greater(Shader.GetGlobalFloat("_FieldCount"), 3f, "from farther off some are still drawn");
            eye.rotation = Quaternion.Euler(0f, 180f, 0f);
            Call(fields, "LateUpdate");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_FieldCount"), "and turned away from them, none is left for the screen to ask about");
        });

        /// <summary>The worker threads' maps against the plain way: each ray cast by itself (a door's leaf stops it like a wall, shut or open).</summary>
        [Test]
        public void AZonesMapIsWhatItsRaysMeetOneByOne() => AmongDoors(6, 40, fields =>
        {
            var solid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_Made.Add(solid);
            solid.transform.localScale = new Vector3(40f, 0.1f, 40f);
            solid.transform.position = new Vector3(10f, -0.05f, 8f); // a floor
            Physics.SyncTransforms();
            Call(fields, "LateUpdate");
            Call(fields, "LateUpdate");
            ((Unity.Jobs.JobHandle)typeof(FieldContours).GetField("m_Job", Private).GetValue(fields)).Complete();
            var maps = (Unity.Collections.NativeArray<Vector4>)typeof(FieldContours).GetField("m_Maps", Private).GetValue(fields);
            var starts = Shader.GetGlobalVectorArray("_FieldMapDir");
            var lenses = Shader.GetGlobalVectorArray("_FieldMapPos");
            Assert.AreEqual(6f, Shader.GetGlobalFloat("_FieldCount"));
            int atShut = 0, atOpen = 0, atFloor = 0;
            for (int n = 0; n < 6; n++)
            {
                Assert.IsTrue(Detector.All[n].Field(out var f));
                int at = -1;
                for (int k = 0; k < 6; k++) if (((Vector3)lenses[k] - f.From).magnitude < 1e-3f) at = (int)starts[k].w;
                Assert.GreaterOrEqual(at, 0, "its map is published");
                for (int i = 0; i < FieldContours.Res * FieldContours.Res; i++)
                {
                    var dir = FieldShape.ConeCell(f.Forward.normalized, FieldShape.TanHalf(f), FieldContours.Res, i % FieldContours.Res, i / FieldContours.Res);
                    bool met = Physics.Raycast(f.From, dir, out var hit, f.Range, Perception.SightMask, QueryTriggerInteraction.Ignore);
                    if (met && hit.collider.GetComponentInParent<Detector>() != null) continue; // (a body: cast on past it)
                    if (met && hit.collider.gameObject.layer == LevelMetrics.DoorLeafLayer) atOpen++;
                    else if (met && hit.collider.GetComponentInParent<AutoDoor>() != null) atShut++;
                    else if (met) atFloor++;
                    var want = FieldShape.Met(dir, met ? hit.distance : f.Range, met ? hit.normal : Vector3.zero);
                    Assert.Less((maps[at + i] - want).magnitude, 2e-3f, $"camera {n}, ray {i}: {maps[at + i]} for {want}");
                }
            }
            Assert.Greater(atShut, 30, "some rays end on a shut door");
            Assert.Greater(atOpen, 30, "some on the leaf of an open one");
            Assert.Greater(atFloor, 30, "and some on what is solid");
        });
    }
}
