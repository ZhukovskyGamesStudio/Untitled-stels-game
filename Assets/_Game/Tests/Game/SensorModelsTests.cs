using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The camera and the laser barrier as assembled: what turns, what hangs where, what the beams come out of.</summary>
    public class SensorModelsTests
    {
        static GameObject Make(string sensor) => Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Sensors/{sensor}.prefab"));

        [Test]
        public void TheCameraHangsUnderTheCeilingAndLooksOutPastItsHood()
        {
            var go = Make("SecurityCamera");
            try
            {
                var camera = go.GetComponent<SecurityCamera>();
                float top = float.MinValue;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) top = Mathf.Max(top, r.bounds.max.y);
                Assert.AreEqual(0.3f, top, 0.03f, "its plate is on the ceiling, 0.3 m over its spot");
                Assert.AreSame(camera.Fork, camera.Pivot.parent, "the head nods in the fork");
                Assert.IsTrue(camera.Status.Renderers[0].transform.IsChildOf(camera.Pivot), "the lens goes with the head");
                float peak = float.MinValue;
                foreach (var r in camera.Pivot.GetComponentsInChildren<MeshRenderer>()) peak = Mathf.Max(peak, r.bounds.max.z);
                Assert.Greater(camera.Point.position.z, peak, "nothing of its own stands before it");
                Assert.Less(camera.Point.position.z - peak, 0.05f);
                float lens = camera.Status.Renderers[0].bounds.center.y;
                Assert.AreEqual(lens, camera.Point.position.y, 0.01f, "it looks out of the middle of its glass");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EveryBeamComesOutOfTwoLenses([Values] LaserPattern pattern)
        {
            var go = Make("LaserGate");
            try
            {
                var gate = go.GetComponent<LaserGate>();
                gate.Configure(pattern, 1.6f);
                gate.Spawned(5, false);
                int shown = 0;
                for (int i = 0; i < gate.Beams.Length; i++)
                {
                    bool used = gate.LampsA[i].gameObject.activeSelf;
                    Assert.AreEqual(used, gate.LampsB[i].gameObject.activeSelf);
                    if (!used) { Assert.IsFalse(gate.Beams[i].gameObject.activeSelf, "a beam out of nowhere"); continue; }
                    shown++;
                    for (int side = 0; side < 2; side++)
                    {
                        var lens = gate.Lenses[side * gate.Beams.Length + i];
                        var end = gate.Beams[i].TransformPoint(new Vector3(side == 0 ? -0.5f : 0.5f, 0f, 0f));
                        Assert.AreEqual(end.y, lens.bounds.center.y, 0.005f, $"beam {i}");
                        Assert.Less(lens.bounds.SqrDistance(end), 1e-4f, $"beam {i} begins in its lens");
                    }
                }
                Assert.AreEqual(pattern == LaserPattern.Blinking ? 3 : 1, shown);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheStandsTouchTheJambsAndTheFloor()
        {
            var go = Make("LaserGate");
            try
            {
                var gate = go.GetComponent<LaserGate>();
                gate.Configure(LaserPattern.Low, 1.6f);
                gate.Spawned(5, false);
                var box = gate.EmitterA.Find("Body").GetComponent<Renderer>().bounds;
                Assert.AreEqual(0f, box.min.y, 0.005f);
                Assert.AreEqual(-0.8f, box.min.x, 0.012f, "at the jamb, not in it");
                Assert.Less(box.max.z, LevelMetrics.WallThickness / 2f, "inside the wall's depth");
                Assert.Greater(box.min.z, -LevelMetrics.WallThickness / 2f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
