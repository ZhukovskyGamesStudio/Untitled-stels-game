using System.Linq;
using Stealth.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The polluter's body (Tools/Blender/polluters): a Soviet washing machine in rigid pieces with baked maps, what turns,
    /// swings and looks on pivots of its own (<see cref="WasherBody"/>), the bare sheets its goo runs over, and the sheet that
    /// the house's goo is drawn on (<see cref="GooSheet"/>) — all four of one liquid (Stealth/Goo).
    /// </summary>
    public static class PolluterBuilder
    {
        /// <summary>Its file: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string File = ModelsDir + "/Robots/Polluter/polluter.fbx";

        const string Textures = Root + "/Art/Textures/Polluter";
        const string Data = Root + "/Data/Polluter";

        /// <summary>The model's points (Tools/Blender/polluters/washer.py) in the robot's axes, metres.</summary>
        static readonly Vector3 EyeAt = new(-0.160f, 0.575f, 0.237f), KnobAt = new(0.035f, 0.577f, 0.239f), Mouth = new(0.015f, 0.365f, 0.225f), PulleyAt = new(0.196f, 0.392f, -0.030f),
            DoorAt = new(0.175f, 0.365f, 0.251f), LidAt = new(0f, 0.676f, -0.205f), RollerA = new(-0.0051f, 0.7736f, -0.0783f), RollerB = new(-0.0076f, 0.8264f, -0.0822f),
            CrankAt = new(-0.1862f, 0.764f, -0.0941f), Across = new(-0.9948f, -0.0523f, -0.0870f);
        const float FrontAxle = 0.170f, RearAxle = -0.175f;
        /// <summary>The tub's goo at rest and brimming, metres.</summary>
        static readonly Vector2 Pool = new(0.585f, 0.664f);

        internal static RobotBody Body()
        {
            RiggedRobots.ConfigureMaps(Textures, "polluter_");
            WorkerBuilder.ConfigureRigid(File);
            return Prefab(ActorsBuilder.RobotBodies + "/RobotPolluterBody.prefab", Build).GetComponent<RobotBody>();
        }

        static GameObject Build()
        {
            var root = new GameObject("RobotPolluterBody");
            var body = root.AddComponent<RobotBody>();
            body.Model = Child(root.transform, "Model").transform;
            var file = Model("polluter");
            file.transform.SetParent(root.transform, false);
            EnsureFolder(Data);
            var maps = RiggedRobots.Make($"{Data}/Polluter.mat", $"{Textures}/polluter");
            Renderer Hang(string part, Transform on, Material material)
            {
                var hung = Find(file, part);
                hung.SetParent(on, true);
                var r = hung.GetComponent<Renderer>();
                r.sharedMaterial = material;
                return r;
            }
            Transform Turns(string part, Vector3 at, Vector3 axis)
            {
                var pivot = Child(body.Model, part + "Pivot", at).transform;
                pivot.localRotation = Quaternion.LookRotation(axis);
                Hang(part, pivot, maps);
                return pivot;
            }
            var washer = root.AddComponent<WasherBody>();
            Hang("Body", body.Model, maps);
            Hang("Axles", root.transform, maps);
            washer.Drum = Turns("Drum", Mouth, Vector3.forward);
            washer.Knob = Turns("Knob", KnobAt, Vector3.forward);
            washer.RollerLow = Turns("RollerA", RollerA, Across);
            washer.RollerHigh = Turns("RollerB", RollerB, Across);
            washer.Crank = Turns("Crank", CrankAt, Across);
            washer.Pulley = Turns("Pulley", PulleyAt, Vector3.forward);
            washer.Door = Turns("Door", DoorAt, Vector3.forward);
            washer.Lid = Turns("Lid", LidAt, Vector3.forward);
            washer.Camera = Turns("EyeBall", EyeAt, Vector3.forward);
            body.Lens = new[] { Hang("Eye", washer.Camera, M("SensorGlow")) };
            // front left, front right, rear left, rear right
            washer.Wheels = Enumerable.Range(0, 4).Select(i =>
                Child(root.transform, "Wheel" + i + RobotAnimator.PivotSuffix, new Vector3(i % 2 == 0 ? -WasherSpin.HalfTrack : WasherSpin.HalfTrack, WasherSpin.WheelRadius, i < 2 ? FrontAxle : RearAxle)).transform).ToArray();
            for (int i = 0; i < 4; i++)
            {
                var at = Find(file, "AccentWheel" + i).GetComponent<Renderer>().bounds.center;
                Hang("AccentWheel" + i, washer.Wheels.OrderBy(w => (w.position - at).sqrMagnitude).First(), maps);
            }
            MeshRenderer Liquid(string part, int kind, bool shown)
            {
                var r = (MeshRenderer)Hang(part, body.Model, Goo(part, kind));
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = shown;
                return r;
            }
            washer.Film = Liquid("GooFilm", 1, false);
            washer.Stream = Liquid("GooStream", 2, false);
            washer.Pool = Liquid("GooPool", 3, true);
            washer.PoolHeights = Pool;
            washer.Pool.transform.localPosition = new Vector3(0f, Pool.x, 0f);
            var falls = washer.Stream.GetComponent<MeshFilter>().sharedMesh.bounds;
            washer.Lands = Child(root.transform, "Lands", new Vector3(falls.center.x, 0f, falls.max.z - 0.03f)).transform;
            washer.FloorPrefab = Sheet();
            Object.DestroyImmediate(file);                                // (empty now)

            body.Radius = 0.42f;
            body.Height = 0.95f;
            body.CenterY = 0.475f;
            body.AgentHeight = 0.95f;
            body.Eye = body.Point = Child(root.transform, "EyePoint", body.Lens[0].bounds.center).transform; // (blind: no light of its own)
            return root;
        }

        static Material Goo(string name, int kind)
        {
            var goo = FamiliesBuilder.LitAsset($"{Data}/{name}.mat");
            goo.shader = Shader.Find("Stealth/Goo");
            goo.SetFloat("_Kind", kind);
            // (a wet, murky green; its froth is old washing powder)
            goo.SetColor("_BaseColor", new Color(0.44f, 0.48f, 0.16f));
            goo.SetColor("_DeepColor", new Color(0.25f, 0.31f, 0.08f));
            goo.SetColor("_FrothColor", new Color(0.70f, 0.72f, 0.54f));
            goo.SetFloat("_Froth", 0.8f);
            goo.SetFloat("_Smoothness", 0.93f);
            goo.SetFloat("_Metallic", 0f);
            goo.renderQueue = -1;
            EditorUtility.SetDirty(goo);
            return goo;
        }

        /// <summary>What the goo on the house's floors is drawn on.</summary>
        internal static GooSheet Sheet() => Prefab($"{PrefabsDir}/FX/GooSheet.prefab", () =>
        {
            EnsureFolder(Data);
            var go = new GameObject("GooSheet");
            var sheet = go.AddComponent<GooSheet>();
            sheet.Filter = go.AddComponent<MeshFilter>();
            sheet.Shown = go.AddComponent<MeshRenderer>();
            sheet.Shown.sharedMaterial = Goo("GooFloor", 0);
            sheet.Shown.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }).GetComponent<GooSheet>();
    }
}
