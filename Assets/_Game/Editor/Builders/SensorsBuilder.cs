using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Net;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The camera and the laser barrier (Tools/Blender/sensors), rigid pieces with baked maps: a works' television camera in a
    /// fork under the ceiling, and two floor lamps' stands with a tin lamp for every beam.
    /// </summary>
    public static class SensorsBuilder
    {
        /// <summary>Their files: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string CameraFile = ModelsDir + "/Sensors/works_camera.fbx", LaserFile = ModelsDir + "/Sensors/laser_stand.fbx";
        const string Textures = Root + "/Art/Textures/Sensors";
        const string Data = Root + "/Data/Sensors";

        /// <summary>Where the camera's head nods (sensors/camera.py, TILT_AT).</summary>
        static readonly Vector3 TiltAt = new(0f, -0.05f, 0f);
        /// <summary>Just past the peak of its hood, or the hood's shadow would lie over what it sees.</summary>
        const float LookFrom = 0.25f;

        static Material Maps(string sensor, string file)
        {
            EnsureFolder(Data);
            RiggedRobots.ConfigureMaps(Textures, sensor + "_");
            WorkerBuilder.ConfigureRigid(file);
            return RiggedRobots.Make($"{Data}/{sensor}.mat", $"{Textures}/{sensor}");
        }

        static Renderer Hang(GameObject model, string part, Transform on, Material material)
        {
            var hung = Find(model, part);
            hung.SetParent(on, true);
            var r = hung.GetComponent<Renderer>();
            r.sharedMaterial = material;
            return r;
        }

        internal static GameObject Camera()
        {
            var maps = Maps("camera", CameraFile);
            var root = ActorsBuilder.NetworkedRoot("SecurityCamera", false, false);
            var model = Model("works_camera");
            model.transform.SetParent(root.transform, false);
            var fork = Child(root.transform, "ForkPivot", Vector3.zero).transform;
            var head = Child(fork, "Pivot", TiltAt).transform;
            Hang(model, "Body", root.transform, maps);
            Hang(model, "Fork", fork, maps);
            Hang(model, "Head", head, maps);
            var lens = Hang(model, "Eye", head, M("SensorGlow"));
            Object.DestroyImmediate(model); // (empty now)

            var spotGo = Child(head, "Spot", new Vector3(0f, 0f, LookFrom));
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            LevelLightBuilder.ShadowedLight(spot, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium);

            var camera = root.AddComponent<SecurityCamera>();
            root.AddComponent<DetectorNet>();
            camera.Point = spotGo.transform;
            camera.Fork = fork;
            camera.Pivot = head;
            camera.Spot = spot;
            camera.Profile = ConfigBuilder.Profile<CameraProfile>("SecurityCamera");
            camera.Status.Renderers = new[] { lens };
            return root;
        }

        internal static GameObject Laser()
        {
            var maps = Maps("laser", LaserFile);
            var root = ActorsBuilder.NetworkedRoot("LaserGate", false, false);
            var gate = root.AddComponent<LaserGate>();
            gate.Profile = ConfigBuilder.Profile<LaserGateProfile>("LaserGate");
            root.AddComponent<LaserGateNet>();
            gate.LensLit = M("Laser");
            gate.LensDark = FamiliesBuilder.LitAsset($"{Data}/LensDark.mat");
            gate.LensDark.SetColor("_BaseColor", new Color(0.10f, 0.008f, 0.010f));
            gate.LensDark.SetFloat("_Smoothness", 0.9f);
            EditorUtility.SetDirty(gate.LensDark);
            (Transform stand, Transform[] lamps, Renderer[] lenses) Side(string name, float yaw)
            {
                var stand = Child(root.transform, name).transform;
                var lamps = new Transform[LaserGate.MostBeams];
                var lenses = new Renderer[lamps.Length];
                for (int i = 0; i < lamps.Length; i++)
                {
                    var model = Model("laser_stand");
                    model.transform.SetParent(stand, false);
                    model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    if (i == 0) Hang(model, "Body", stand, maps);
                    lamps[i] = Child(stand, "Lamp" + i).transform;
                    Hang(model, "Lamp", lamps[i], maps);
                    lenses[i] = Hang(model, "Eye", lamps[i], gate.LensLit);
                    Object.DestroyImmediate(model);
                }
                return (stand, lamps, lenses);
            }
            var a = Side("EmitterA", 90f);
            var b = Side("EmitterB", -90f);
            (gate.EmitterA, gate.LampsA, gate.EmitterB, gate.LampsB) = (a.stand, a.lamps, b.stand, b.lamps);
            gate.Lenses = a.lenses.Concat(b.lenses).ToArray();
            gate.Beams = Enumerable.Range(0, LaserGate.MostBeams)
                .Select(i => Cube(root.transform, $"Beam{i}", new Vector3(0, 1f, 0), new Vector3(1.8f, LaserGate.BeamThickness, LaserGate.BeamThickness), M("LaserCore"), false).transform)
                .ToArray();
            // a beam of light, not a painted rod: two crossed sheets of soft glow along each core (children of the beam:
            // they stretch with it — the gate scales its length — and hide with it), 13 cm across
            foreach (var beam in gate.Beams)
                for (int k = 0; k < 2; k++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = k == 0 ? "GlowUp" : "GlowFlat";
                    q.transform.SetParent(beam, false);
                    q.transform.localRotation = Quaternion.Euler(k * 90f, 0f, 0f);
                    q.transform.localScale = new Vector3(1f, 0.13f / LaserGate.BeamThickness, 1f);
                    var r = q.GetComponent<MeshRenderer>();
                    r.sharedMaterial = M("LaserGlow");
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            return root;
        }
    }
}
