using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The worker's body (Tools/Blender/workers): a little truck in rigid pieces with baked maps. What rides on its springs is
    /// the body's model — the cab, the bed, the arm on pivots at its joints (<see cref="CargoMotion"/>), the cargo —, the
    /// wheels and the axles stand beside it on the floor (<see cref="TruckBody"/>).
    /// </summary>
    public static class WorkerBuilder
    {
        /// <summary>Its file: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string File = ModelsDir + "/Robots/Worker/worker.fbx";

        const string Textures = Root + "/Art/Textures/Worker";
        const string Data = Root + "/Data/Worker";

        static readonly string[] Wheels = { "AccentWheel0", "AccentWheel1", "AccentWheel2", "AccentWheel3" };

        internal static RobotBody Body()
        {
            RiggedRobots.ConfigureMaps(Textures, "worker_");
            ConfigureRigid(File);
            return Prefab(ActorsBuilder.RobotBodies + "/RobotWorkerBody.prefab", Build).GetComponent<RobotBody>();
        }

        /// <summary>The import of a robot in rigid pieces with baked maps (the drone's too).</summary>
        internal static void ConfigureRigid(string file)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(file);
            if (imp.materialImportMode == ModelImporterMaterialImportMode.None && imp.animationType == ModelImporterAnimationType.None && !imp.importAnimation
                && !imp.isReadable && imp.importNormals == ModelImporterNormals.Import && imp.importTangents == ModelImporterTangents.CalculateMikk) return;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
            imp.isReadable = false;
            imp.importNormals = ModelImporterNormals.Import;              // (the normal maps were baked against these)
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.SaveAndReimport();
        }

        static GameObject Build()
        {
            var root = new GameObject("RobotWorkerBody");
            var body = root.AddComponent<RobotBody>();
            body.Model = Child(root.transform, "Model").transform;
            var file = Model("worker");
            file.transform.SetParent(root.transform, false);

            Material cab = Maps("Cab"), works = Maps("Works");
            Renderer Hang(string part, Transform on, Material material)
            {
                var hung = Find(file, part);
                hung.SetParent(on, true);
                var r = hung.GetComponent<Renderer>();
                r.sharedMaterial = material;
                return r;
            }
            Hang("Body", body.Model, cab);
            Hang("BodyWorks", body.Model, works);
            body.Lens = new[] { Hang("Eye", body.Model, M("SensorGlow")) };
            Hang("Axles", root.transform, works);

            // the arm: modelled straight up over its shoulder, each link on a pivot at its joint
            var arm = Child(body.Model, "Arm").transform;
            var elbow = CargoMotion.Shoulder + Vector3.up * CargoMotion.UpperLength;
            var wrist = elbow + Vector3.up * CargoMotion.ForeLength;
            body.ArmUpper = Child(arm, "ArmUpperPivot", CargoMotion.Shoulder).transform;
            body.ArmFore = Child(arm, "ArmForePivot", elbow).transform;
            body.ArmHand = Child(arm, "ArmHandPivot", wrist).transform;
            Hang("ArmUpper", body.ArmUpper, works);
            Hang("ArmFore", body.ArmFore, works);
            Hang("ArmHand", body.ArmHand, works);
            // (each finger on a pivot at its place by the wrist: it slides to the middle to close)
            body.ArmFingers = new[] { "ArmFingerL", "ArmFingerR" }.Select(name =>
            {
                var finger = Child(body.ArmHand, name + "Pivot", Vector3.right * Find(file, name).GetComponent<Renderer>().bounds.center.x).transform;
                Hang(name, finger, works);
                return finger;
            }).ToArray();
            body.CargoSlot = Child(arm, "Cargo", CargoMotion.BedSpot).transform;

            // (kept at rest: it is drawn so before its first frame)
            var rest = CargoMotion.AtRest;
            RobotAnimator.Place(body.ArmUpper, CargoMotion.Shoulder, rest.Elbow);
            RobotAnimator.Place(body.ArmFore, rest.Elbow, rest.Hand);
            body.ArmHand.localPosition = rest.Hand;

            var truck = root.AddComponent<TruckBody>();
            truck.Wheels = Wheels.Select(name => Find(file, name).GetComponent<Renderer>().bounds.center)
                .Select((hub, i) => Child(root.transform, "Wheel" + i + RobotAnimator.PivotSuffix, new Vector3(hub.x, TruckRide.WheelRadius, hub.z)).transform).ToArray();
            for (int i = 0; i < Wheels.Length; i++) Hang(Wheels[i], truck.Wheels[i], works);
            // front left, front right, rear left, rear right
            truck.Wheels = truck.Wheels.OrderByDescending(w => w.localPosition.z > 0f).ThenBy(w => w.localPosition.x).ToArray();
            Object.DestroyImmediate(file);                                // (empty now)

            body.Radius = 0.45f;
            body.Height = 0.9f;
            body.CenterY = 0.45f;
            body.AgentHeight = 0.8f;
            var lens = body.Lens[0].bounds.center;
            body.Eye = body.Point = Child(root.transform, "EyePoint", lens).transform;
            body.StatusLight = ActorsBuilder.StatusLight(root.transform, lens + new Vector3(0f, 0.05f, 0.15f), 3.5f, 2.5f, 35f);
            return root;
        }

        static Material Maps(string part)
        {
            EnsureFolder(Data);
            return RiggedRobots.Make($"{Data}/Worker{part}.mat", $"{Textures}/worker_{part.ToLowerInvariant()}");
        }
    }
}
