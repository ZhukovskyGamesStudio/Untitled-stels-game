using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The drone's body (Tools/Blender/drones): an old vacuum cleaner's ball in rigid pieces with baked maps, the propellers, the
    /// camera and the net's tube on pivots of their own (<see cref="DroneBody"/>), and the net it throws (<see cref="ThrownNet"/>:
    /// its mesh is <see cref="NetShape"/>'s, its texture Tools/Art/generate_net_rope.py's).
    /// </summary>
    public static class DroneBuilder
    {
        /// <summary>Its file: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string File = ModelsDir + "/Robots/Drone/drone.fbx";

        const string Textures = Root + "/Art/Textures/Drone";
        const string Data = Root + "/Data/Drone";

        /// <summary>The model's points (Tools/Blender/drones/drone.py EYE_AT, NET_AT, TUBE, HUB, BLADE_Z) in the robot's axes, metres.</summary>
        static readonly Vector3 EyeAt = new(0f, -0.0789f, 0.1618f), NetAt = new(0.030f, -0.200f, 0.020f), TubeRear = new(0.048f, -0.268f, -0.130f), TubeMouth = new(0.048f, -0.294f, 0.195f);
        const float Hub = 0.42f, Blades = 0.14f;

        internal static RobotBody Body()
        {
            RiggedRobots.ConfigureMaps(Textures, "drone_");
            WorkerBuilder.ConfigureRigid(File);
            return Prefab(ActorsBuilder.RobotBodies + "/RobotDroneBody.prefab", Build).GetComponent<RobotBody>();
        }

        static GameObject Build()
        {
            var root = new GameObject("RobotDroneBody");
            var body = root.AddComponent<RobotBody>();
            body.Model = Child(root.transform, "Model").transform;
            var file = Model("drone");
            file.transform.SetParent(root.transform, false);
            EnsureFolder(Data);
            var maps = RiggedRobots.Make($"{Data}/Drone.mat", $"{Textures}/drone");
            Renderer Hang(string part, Transform on, Material material)
            {
                var hung = Find(file, part);
                hung.SetParent(on, true);
                var r = hung.GetComponent<Renderer>();
                r.sharedMaterial = material;
                return r;
            }
            var drone = root.AddComponent<DroneBody>();
            Hang("Body", body.Model, maps);
            // front left, front right, rear left, rear right
            drone.Rotors = Enumerable.Range(0, 4).Select(i =>
                Child(body.Model, "Propeller" + i, new Vector3(i % 2 == 0 ? -Hub : Hub, Blades, i < 2 ? Hub : -Hub)).transform).ToArray();
            for (int i = 0; i < 4; i++)
            {
                var at = Find(file, "Rotor" + i).GetComponent<Renderer>().bounds.center;
                Hang("Rotor" + i, drone.Rotors.OrderBy(r => (r.localPosition - at).sqrMagnitude).First(), maps);
            }
            drone.Camera = Child(body.Model, "Camera", EyeAt).transform;
            Hang("EyeBall", drone.Camera, maps);
            body.Lens = new[] { Hang("Eye", drone.Camera, M("SensorGlow")) };
            drone.Launcher = Child(body.Model, "Launcher", NetAt).transform;
            Hang("Launcher", drone.Launcher, maps);
            drone.RolledNet = Hang("Net", drone.Launcher, maps).gameObject;
            body.Muzzle = Child(drone.Launcher, "Muzzle", TubeMouth - NetAt).transform;
            body.Muzzle.localRotation = Quaternion.LookRotation(TubeMouth - TubeRear);
            drone.NetPrefab = Net();
            Object.DestroyImmediate(file);                                // (empty now)

            body.Radius = 0.45f;
            body.Height = 0.9f;
            body.CenterY = 0f;
            body.AgentHeight = 0.75f;
            var lens = body.Lens[0].bounds.center;
            body.Eye = Child(root.transform, "EyePoint", lens).transform; // (it sees level however it tips)
            body.Point = Child(body.Model, "Point", lens).transform;
            body.StatusLight = ActorsBuilder.StatusLight(root.transform, lens + new Vector3(0f, 0.05f, 0.15f), 3.5f, 2.5f, 35f);
            return root;
        }

        /// <summary>The net out of its tube (also hung over a player: <see cref="Stealth.Player.PlayerController"/>'s NetPrefab).</summary>
        internal static ThrownNet Net() => Prefab($"{PrefabsDir}/FX/ThrownNet.prefab", () =>
        {
            EnsureFolder(Data);
            var path = $"{Data}/ThrownNet.asset";
            var made = NetShape.Build();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) AssetDatabase.CreateAsset(mesh = made, path);
            else
            {
                EditorUtility.CopySerialized(made, mesh);                 // (its GUID stays)
                Object.DestroyImmediate(made);
            }
            var rope = FamiliesBuilder.LitAsset($"{Data}/NetRope.mat");
            rope.SetColor("_BaseColor", Color.white);
            rope.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{Textures}/net_rope_base.png"));
            rope.SetFloat("_Smoothness", 0.14f);
            EditorUtility.SetDirty(rope);
            var go = new GameObject("ThrownNet");
            var net = go.AddComponent<ThrownNet>();
            net.Filter = go.AddComponent<MeshFilter>();
            net.Filter.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = rope;
            return go;
        }).GetComponent<ThrownNet>();
    }
}
