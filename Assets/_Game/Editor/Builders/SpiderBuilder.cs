using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Net;
using Stealth.Player;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The spider (Tools/Blender/spiders): a sewing machine on eight legs of needles and shears, rigid pieces with baked maps,
    /// and what it sews of string and wool — its web's sheets and the cocoon round a person.
    /// </summary>
    public static class SpiderBuilder
    {
        /// <summary>Its file: set up here, not by <see cref="AssetBuilder"/>'s common import.</summary>
        internal const string File = ModelsDir + "/Robots/Spider/spider.fbx";
        const string Textures = Root + "/Art/Textures/Spider";
        const string Data = Root + "/Data/Spider";
        const int LegCount = 8;

        static Material Maps(string name, TextureWrapMode wrap)
        {
            EnsureFolder(Data);
            RiggedRobots.ConfigureMaps(Textures, name + "_", wrap);
            return RiggedRobots.Make($"{Data}/{name}.mat", $"{Textures}/{name}");
        }

        /// <summary>Its string and wool (the threads' own map runs along each of them, over and over).</summary>
        static Material Thread() => Maps("thread", TextureWrapMode.Repeat);

        internal static GameObject Spider(GameObject strand)
        {
            WorkerBuilder.ConfigureRigid(File);
            var maps = Maps("spider", TextureWrapMode.Clamp);
            var root = ActorsBuilder.NetworkedRoot("RobotSpider", true, true);
            var file = Model("spider");
            file.transform.SetParent(root.transform, false);
            var model = Child(root.transform, "Model", Vector3.zero).transform;
            Vector3 At(string part) => root.transform.InverseTransformPoint(Find(file, part).position);
            Renderer Hang(string part, Transform on, Material material)
            {
                var hung = Find(file, part);
                hung.SetParent(on, true);
                var r = hung.GetComponent<Renderer>();
                r.sharedMaterial = material;
                return r;
            }
            Transform Moves(string part)
            {
                var pivot = Child(model, part + "Pivot", At(part)).transform;
                Hang(part, pivot, maps);
                return pivot;
            }
            Hang("Body", model, maps);
            var lamp = Hang("Eye", model, M("SensorGlow"));
            var body = root.AddComponent<SpiderBody>();
            body.Model = model;
            body.Needle = Moves("Needle");
            body.Lever = Moves("Lever");
            body.Wheel = Moves("Wheel");
            body.Yarn = Moves("Yarn");
            var middle = LocalBounds(model.gameObject).center;
            body.Legs = root.AddComponent<ProceduralLegs>();
            body.Legs.Climbs = true;
            body.Legs.Legs = Enumerable.Range(0, LegCount).Select(n =>
            {
                string upper = $"AccentLeg{n}Upper", lower = $"AccentLeg{n}Lower";
                Vector3 hipAt = At(upper), kneeAt = At(lower), foot = At("Foot" + n);
                var hip = Child(model, upper + RobotAnimator.PivotSuffix, hipAt).transform;
                var knee = Child(hip, lower + RobotAnimator.PivotSuffix, kneeAt - hipAt).transform;
                Hang(upper, hip, maps);
                Hang(lower, knee, maps);
                return new ProceduralLegs.Leg
                {
                    Hip = hip, Knee = knee, RestFoot = foot, FootInKnee = foot - kneeAt, KneeHint = Vector3.up,
                    Upper = (kneeAt - hipAt).magnitude, Lower = (foot - kneeAt).magnitude,
                };
            }).OrderBy(leg => leg.RestFoot.z).ToArray();
            // the gait: alternate along each side and between the sides
            int left = 0, right = 1;
            foreach (var leg in body.Legs.Legs) leg.Group = (leg.RestFoot.x < 0f ? left++ : right++) % 2;
            Object.DestroyImmediate(file); // (only the feet's marks are left in it)

            var all = LocalBounds(root);
            var box = root.AddComponent<BoxCollider>();
            box.center = all.center;
            box.size = all.size;
            root.AddComponent<RobotAnimator>().Model = model;
            var spider = root.AddComponent<SpiderBot>();
            root.AddComponent<DetectorNet>();
            spider.Point = Child(root.transform, "EyePoint", middle).transform;
            spider.Status.Renderers = new[] { lamp };
            spider.Profile = ConfigBuilder.Profile<SpiderProfile>("RobotSpider");
            spider.Strand = strand;
            spider.Body = body;
            return root;
        }

        /// <summary>
        /// A sheet of its web, the unit square along +Z and up +Y (stretched to each sheet), in the variants
        /// <see cref="SpiderWebs.Variant"/> picks from; no collider, no shadow.
        /// </summary>
        internal static GameObject Strand()
        {
            var thread = Thread();
            var root = new GameObject("SpiderStrand");
            var file = Model("thread_web");
            file.transform.SetParent(root.transform, false);
            for (int i = 0; i < SpiderWebs.Variants; i++)
            {
                var web = Find(file, "Web" + i);
                web.SetParent(root.transform, true);
                var r = web.GetComponent<MeshRenderer>();
                r.sharedMaterial = thread;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Object.DestroyImmediate(file);
            return root;
        }

        /// <summary>The cocoon a caught person hangs in, under the player's root, hidden until then (PlayerController.CocoonView).</summary>
        internal static GameObject Cocoon(GameObject player)
        {
            var view = Model("thread_cocoon");
            view.name = "Cocoon";
            view.transform.SetParent(player.transform, false);
            Find(view, "Shell").GetComponent<Renderer>().sharedMaterial = Maps("wound", TextureWrapMode.Repeat);
            Find(view, "Cords").GetComponent<Renderer>().sharedMaterial = Thread();
            view.SetActive(false);
            return view;
        }
    }
}
