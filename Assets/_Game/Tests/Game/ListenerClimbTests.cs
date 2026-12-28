using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The listener's real prefab going round a room on the floor, along the walls and under the ceiling (the user 2026-12-28): the
    /// ends of its legs' meshes are where its props hold, its head is out of the walls, its capsule goes with it, switched off it falls.
    /// </summary>
    public class ListenerClimbTests
    {
        const float Wide = 6f, Deep = 5f, High = LevelMetrics.WallHeight;
        static readonly Vector3 s_At = new(700f, 0f, 700f);
        readonly List<GameObject> m_Made = new();
        MachineRun m_Run;
        TripodRig m_Rig;
        Vector3[] m_Head;

        [SetUp]
        public void Build()
        {
            void Solid(Vector3 at, Vector3 size)
            {
                var go = new GameObject("Wall");
                go.transform.position = s_At + at;
                go.AddComponent<BoxCollider>().size = size;
                m_Made.Add(go);
            }
            Solid(new Vector3(0f, -0.5f, 0f), new Vector3(Wide + 2f, 1f, Deep + 2f));
            Solid(new Vector3(0f, High + 0.5f, 0f), new Vector3(Wide + 2f, 1f, Deep + 2f));
            for (int side = -1; side <= 1; side += 2)
            {
                Solid(new Vector3(side * (Wide / 2f + 0.5f), High / 2f, 0f), new Vector3(1f, High, Deep + 2f));
                Solid(new Vector3(0f, High / 2f, side * (Deep / 2f + 0.5f)), new Vector3(Wide + 2f, High, 1f));
            }
            m_Run = new MachineRun("Listener");
            m_Rig = m_Run.Part<TripodRig>();
            m_Head = m_Rig.Head.GetComponentsInChildren<MeshFilter>()
                .SelectMany(f => f.sharedMesh.vertices.Where((_, i) => i % 11 == 0).Select(v => m_Rig.Head.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Clear()
        {
            m_Run.Dispose();
            foreach (var go in m_Made) Object.DestroyImmediate(go);
            m_Made.Clear();
        }

        static float Free(Vector3 world)
        {
            var p = world - s_At;
            return Mathf.Min(Mathf.Min(Wide / 2f - Mathf.Abs(p.x), Deep / 2f - Mathf.Abs(p.z)), Mathf.Min(p.y, High - p.y));
        }

        /// <summary>Round the room, a metre off its walls, one lane after another.</summary>
        void Go(float seconds, float speed, BraceLane lane, System.Action each)
        {
            m_Run.Robot.SetAnchor(new Vector3(1f, BraceWay.Height(lane), 0f)); // (it goes round to the right: its feet to the wall on its left)
            for (float t = 0f; t < seconds; t += MachineRun.Step)
            {
                var at = m_Run.At;
                var p = at.position - s_At;
                // steered along the loop as the agent would: the nearest place of it a little ahead
                var ahead = new Vector3(Mathf.Clamp(p.x, -(Wide / 2f - 1f), Wide / 2f - 1f), 0f, Mathf.Clamp(p.z, -(Deep / 2f - 1f), Deep / 2f - 1f)) + Along(p) * 0.6f;
                ahead = Loop(ahead) - p;
                ahead.y = 0f;
                at.rotation = Quaternion.RotateTowards(at.rotation, Quaternion.LookRotation(ahead), 360f * MachineRun.Step);
                at.position += ahead.normalized * (speed * BraceLegs.Pace(m_Rig.Props?.Lag ?? 0f) * MachineRun.Step);
                Physics.SyncTransforms();
                m_Run.Anim.Tick(MachineRun.Step);
                m_Rig.Step(MachineRun.Step);
                each();
            }
        }

        static Vector3 Along(Vector3 p)
        {
            float x = Wide / 2f - 1f, z = Deep / 2f - 1f;
            return Mathf.Abs(p.x) / x > Mathf.Abs(p.z) / z ? new Vector3(0f, 0f, p.x > 0f ? -1f : 1f) : new Vector3(p.z > 0f ? 1f : -1f, 0f, 0f);
        }

        static Vector3 Loop(Vector3 p)
        {
            float x = Wide / 2f - 1f, z = Deep / 2f - 1f, k = Mathf.Max(Mathf.Abs(p.x) / x, Mathf.Abs(p.z) / z);
            return new Vector3(Mathf.Clamp(p.x / Mathf.Min(k, 1f), -x, x), 0f, Mathf.Clamp(p.z / Mathf.Min(k, 1f), -z, z));
        }

        [Test]
        public void ItPropsItselfRoundTheRoomByTheFloorTheWallsAndTheCeiling([Values(1f, 1.6f)] float speed)
        {
            m_Run.At.position = s_At + new Vector3(0f, 0f, Deep / 2f - 1f);
            m_Run.At.rotation = Quaternion.LookRotation(Vector3.right);
            int frames = 0, least = 3;
            float miss = 0f, head = 9f, lag = 0f, capsule = 9f;
            var surfaces = new HashSet<int>();
            var box = m_Run.At.GetComponent<CapsuleCollider>();
            foreach (var lane in new[] { BraceLane.Floor, BraceLane.Wall, BraceLane.Ceiling, BraceLane.Wall, BraceLane.Floor, BraceLane.Ceiling, BraceLane.Floor })
            {
                Go(9f, speed, lane, () =>
                {
                    frames++;
                    least = Mathf.Min(least, m_Rig.Props.Holding);
                    lag = Mathf.Max(lag, m_Rig.Props.Lag);
                    for (int k = 0; k < 3; k++)
                    {
                        var f = m_Rig.Props.Feet[k];
                        if (!f.Holds) continue;
                        miss = Mathf.Max(miss, Vector3.Distance(m_Rig.Shoes[k].TransformPoint(0f, -TripodGait.Shin, 0f), f.At));
                        var p = f.At - s_At;
                        surfaces.Add(p.y < 0.02f ? 0 : p.y > High - 0.02f ? 1 : 2);
                    }
                    if (frames % 5 == 0) foreach (var v in m_Head) head = Mathf.Min(head, Free(m_Rig.Head.TransformPoint(v)));
                    capsule = Mathf.Min(capsule, 0.6f - Mathf.Abs(m_Run.At.TransformPoint(box.center).y - (m_Rig.Head.position + m_Rig.Head.up * 0.35f).y));
                });
                var up = m_Rig.Head.up;
                if (lane == BraceLane.Floor) Assert.Greater(up.y, 0.95f, "upright on the floor");
                if (lane == BraceLane.Wall) Assert.Less(Mathf.Abs(up.y), 0.5f, "on its side halfway up");
                if (lane == BraceLane.Ceiling) Assert.Less(up.y, -0.95f, "upside down under the ceiling");
            }
            Debug.Log($"[listener] {speed}: least {least} hold, legs miss by {miss:0.000}, head free by {head:0.000}, lag {lag:0.00}, capsule {capsule:0.00}, surfaces {surfaces.Count}");
            Assert.GreaterOrEqual(least, 1, "one always holds");
            Assert.AreEqual(3, surfaces.Count, "the floor, the walls and the ceiling");
            Assert.Less(miss, 0.03f, "the legs' ends are where they hold");
            Assert.Greater(head, -0.02f, "its head is in no wall");
            Assert.Less(lag, 1.6f);
            Assert.Greater(capsule, 0f, "what one touches is where it is seen");
        }

        [Test]
        public void SwitchedOffUnderTheCeilingItFallsAndLies()
        {
            Go(9f, 1f, BraceLane.Ceiling, () => { });
            Assert.Greater(m_Rig.Head.position.y, 1.5f);
            m_Run.Told(RobotState.Patrol, hacked: true);
            float lowest = 9f;
            m_Run.For(3f, each: () =>
            {
                foreach (var v in m_Head.Where((_, i) => i % 5 == 0)) lowest = Mathf.Min(lowest, m_Rig.Head.TransformPoint(v).y);
            });
            Assert.Greater(m_Rig.Head.up.y, 0.99f, "it lies upright");
            Assert.Less(m_Rig.Head.position.y, 0.8f, "on the floor");
            Assert.Greater(lowest, -0.05f, "not through it");
        }
    }
}
