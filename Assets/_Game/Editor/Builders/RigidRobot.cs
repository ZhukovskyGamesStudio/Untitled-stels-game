using System.Collections.Generic;
using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The body prefab of a robot in rigid pieces (Tools/Blender/rigid_build.py: <c>Models/Robots/&lt;Name&gt;/&lt;name&gt;.fbx</c> and its atlas
    /// in <c>Textures/&lt;Name&gt;</c>) in the making: hangs the file's parts under the body's model or on pivots at their joints.
    /// Points are given as the model's script has them (<see cref="At"/>).
    /// </summary>
    internal sealed class RigidRobot
    {
        readonly GameObject m_File;
        readonly Material m_Maps;
        readonly List<ProceduralLegs.Leg> m_Legs = new();

        internal GameObject Root { get; }
        internal RobotBody Body { get; }
        /// <summary>What leans and shakes as one: everything but what stays on the floor (wheels, axles — they go under <see cref="Root"/>).</summary>
        internal Transform Model => Body.Model;

        internal static string FileOf(string name) => $"{ModelsDir}/Robots/{name}/{name.ToLowerInvariant()}.fbx";

        /// <summary>A file of this kind, which <see cref="AssetBuilder"/>'s common import leaves alone.</summary>
        internal static bool Is(string path) => Names.Any(name => path == FileOf(name));

        static readonly string[] Names = { "Listener", "Thumper", "Driller", "Exterminator", "Banshee", "Salesman", "Repairman" };

        /// <summary>A point of the model's script (Blender: front −y, up z, its left +x) in the robot's axes.</summary>
        internal static Vector3 At(float x, float y, float z) => new(-x, z, -y);

        /// <summary>The body prefab of <paramref name="name"/> (<c>Robot&lt;Name&gt;Body</c>): <paramref name="fill"/> hangs every part of the file and fills the body.</summary>
        internal static RobotBody Prefab(string name, System.Action<RigidRobot> fill)
        {
            RiggedRobots.ConfigureMaps($"{AssetBuilder.Root}/Art/Textures/{name}", name.ToLowerInvariant() + "_");
            WorkerBuilder.ConfigureRigid(FileOf(name));
            return AssetBuilder.Prefab($"{ActorsBuilder.RobotBodies}/Robot{name}Body.prefab", () =>
            {
                var robot = new RigidRobot(name);
                fill(robot);
                robot.Finish();
                return robot.Root;
            }).GetComponent<RobotBody>();
        }

        RigidRobot(string name)
        {
            Root = new GameObject($"Robot{name}Body");
            Body = Root.AddComponent<RobotBody>();
            Body.Model = Child(Root.transform, "Model").transform;
            m_File = AssetBuilder.Model(name.ToLowerInvariant());
            m_File.transform.SetParent(Root.transform, false);
            EnsureFolder($"{AssetBuilder.Root}/Data/{name}");
            m_Maps = RiggedRobots.Make($"{AssetBuilder.Root}/Data/{name}/{name}.mat", $"{AssetBuilder.Root}/Art/Textures/{name}/{name.ToLowerInvariant()}");
        }

        /// <summary>Hangs a part where it stands under <paramref name="on"/>; its material is the atlas's, if no other is given.</summary>
        internal Renderer Hang(string part, Transform on, Material material = null)
        {
            var hung = Find(m_File, part);
            hung.SetParent(on, true);
            var r = hung.GetComponent<Renderer>();
            r.sharedMaterial = material != null ? material : m_Maps;
            return r;
        }

        /// <summary>A pivot at a joint (<see cref="At"/>, in the robot's axes) under <paramref name="on"/>, square to the robot; its own Z along <paramref name="axis"/>, if one is given.</summary>
        internal Transform Pivot(string name, Vector3 at, Transform on, Vector3 axis = default)
        {
            var pivot = Child(on, name + "Pivot").transform;
            pivot.SetPositionAndRotation(Root.transform.TransformPoint(at), axis == default ? Root.transform.rotation : Quaternion.LookRotation(axis));
            return pivot;
        }

        /// <summary>A part on a pivot of its own.</summary>
        internal Transform Joint(string part, Vector3 at, Transform on, Vector3 axis = default)
        {
            var pivot = Pivot(part, at, on, axis);
            Hang(part, pivot);
            return pivot;
        }

        /// <summary>The lens: the part Eye, blue on a robot that sees.</summary>
        internal Renderer Lens(Transform on)
        {
            var lens = Hang("Eye", on, M("SensorGlow"));
            Body.Lens = new[] { lens };
            return lens;
        }

        /// <summary>A leg that walks by itself (<see cref="ProceduralLegs"/>): legs of one <paramref name="group"/> step together, <paramref name="knee"/> bends towards <paramref name="hint"/>.</summary>
        internal void Leg(string upper, string lower, Vector3 hip, Vector3 knee, Vector3 foot, Vector3 hint, int group)
        {
            var thigh = Joint(upper, hip, Model);
            var shin = Joint(lower, knee, thigh);
            m_Legs.Add(new ProceduralLegs.Leg
            {
                Hip = thigh, Knee = shin, RestFoot = foot, FootInKnee = shin.InverseTransformPoint(Root.transform.TransformPoint(foot)), KneeHint = hint.normalized,
                Upper = Vector3.Distance(hip, knee), Lower = Vector3.Distance(knee, foot), Group = group,
            });
        }

        /// <summary>Its size (<see cref="RobotBody"/>), and where it looks from: <paramref name="light"/> — a robot that sees shines there.</summary>
        internal void Size(float radius, float height, Vector3 eye, bool light, Transform on = null)
        {
            Body.Radius = radius;
            Body.Height = Body.AgentHeight = height;
            Body.CenterY = height * 0.5f;
            Body.Eye = Body.Point = Pivot("Eye", eye, on != null ? on : Root.transform);
            if (light) Body.StatusLight = ActorsBuilder.StatusLight(Root.transform, eye + new Vector3(0f, 0.05f, 0.15f), 3.5f, 2.5f, 35f);
        }

        void Finish()
        {
            if (m_Legs.Count > 0) Root.AddComponent<ProceduralLegs>().Legs = m_Legs.ToArray();
            var left = m_File.GetComponentsInChildren<Renderer>(true).Select(r => r.name).ToArray();
            if (left.Length > 0) Debug.LogError($"[RigidRobot] {Root.name}: parts of the file hung nowhere: {string.Join(", ", left)}");
            Object.DestroyImmediate(m_File);
        }
    }
}
