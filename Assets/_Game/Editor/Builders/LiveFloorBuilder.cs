using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>The floor of sensors: its control box on the wall (Tools/Blender/sensors/floorbox.py) and the glow over the room's floor.</summary>
    public static class LiveFloorBuilder
    {
        internal static GameObject Build() => ActorsBuilder.Device<LiveFloor>("SensorFloor", "sensor_floor", "LaserPost", false, false, (root, floor) =>
        {
            floor.Profile = ConfigBuilder.Profile<LiveFloorProfile>("SensorFloor", c => c.ForgetRate = 0.4f);
            // the box alone stops a hand and a body, not the conduit under it
            var box = root.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, LiveFloorPlan.BoxDepth / 2f);
            box.size = new Vector3(0.44f, 0.5f, LiveFloorPlan.BoxDepth);
            floor.Point.localPosition = box.center;

            // the clock's hand turns about the dial's middle
            var dial = Find(root, "Dial").GetComponent<Renderer>();
            dial.sharedMaterial = M("SorterBody");
            var hand = Find(root, "Hand");
            var pivot = Child(root.transform, "HandPivot", new Vector3(dial.bounds.center.x, dial.bounds.center.y, 0f));
            hand.SetParent(pivot.transform, true);
            floor.Hand = pivot.transform;

            var glow = Child(root.transform, "Glow", Vector3.zero);
            floor.Sheet = glow.AddComponent<LiveFloorSheet>();
            floor.Sheet.Filter = glow.AddComponent<MeshFilter>();
            floor.Sheet.Shown = glow.AddComponent<MeshRenderer>();
            floor.Sheet.Shown.sharedMaterial = Glow();
            floor.Sheet.Shown.shadowCastingMode = ShadowCastingMode.Off;
            floor.Sheet.Shown.receiveShadows = false;
        });

        static Material Glow()
        {
            const string path = Root + "/Art/Materials/FX/LiveFloor.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Stealth/LiveFloor"));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
