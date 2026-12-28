using System;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A robot in rigid pieces (<see cref="MachineBody"/>), put together from its shell and run by hand, frame by frame.</summary>
    public sealed class MachineRun : IDisposable
    {
        public const float Step = 1f / 60f;

        readonly AssembledRobot m_Made;

        public static GameObject Shell(string kind) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/Robot{kind}.prefab");

        public Transform At => m_Made.Go.transform;
        public RobotAnimator Anim { get; }
        public RobotController Robot { get; }
        public RobotBody Body { get; }
        /// <summary>Its legs, if it walks.</summary>
        public ProceduralLegs Legs { get; }
        /// <summary>Its legs, if it is a tripod.</summary>
        public TripodRig Tripod { get; }

        public MachineRun(string kind)
        {
            Scopes.Begin(Scope.House);
            m_Made = new AssembledRobot(Shell(kind));
            Anim = At.GetComponent<RobotAnimator>();
            Robot = At.GetComponent<RobotController>();
            At.position = new Vector3(700f, 0f, 700f); // (away from anything another test left behind)
            Anim.Setup();
            Body = At.GetComponent<RobotParts>().Body;
            Legs = Body.GetComponent<ProceduralLegs>();
            if (Legs != null) Legs.Setup();
            Tripod = Body.GetComponentInChildren<TripodRig>();
        }

        public T Part<T>() where T : Component => Body.GetComponent<T>();

        /// <summary>A place in the robot's own axes.</summary>
        public Vector3 Local(Vector3 world) => At.InverseTransformPoint(world);

        /// <summary>It goes on for so long, at <paramref name="speed"/> m/s forward and turning, degrees a second.</summary>
        public void For(float seconds, float speed = 0f, float turn = 0f, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                At.Rotate(0f, turn * Step, 0f);
                At.position += At.forward * (speed * Step);
                Anim.Tick(Step);
                if (Legs != null) Legs.Step(Step);
                if (Tripod != null) Tripod.Step(Step);
                each?.Invoke();
            }
        }

        /// <summary>What the server would have told: its state, switched off or not.</summary>
        public void Told(RobotState state, bool hacked = false)
        {
            var told = DetectorSnapshot.Initial;
            told.Mode = (byte)state;
            told.Hacked = hacked;
            Robot.ApplyReplicated(told);
        }

        public void Dispose()
        {
            m_Made.Dispose();
            Scopes.Begin(Scope.House);
        }
    }
}
