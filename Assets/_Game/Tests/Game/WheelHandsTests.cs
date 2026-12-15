using NUnit.Framework;
using Stealth.Configs;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The driver's hands hold the steering wheel: the skin itself is measured, for every person and turn of the wheel — no finger through the rim, none beside it.</summary>
    public class WheelHandsTests
    {
        /// <summary>The flesh may give this much on the rim, metres.</summary>
        const float Give = 0.004f;

        [Test]
        public void NoFingerGoesThroughTheRim([Values(0, 1, 2, 3)] int dept, [Values("Van", "Car")] string prefab, [Values(true, false)] bool leftHand)
        {
            var styles = GameConfig.Load().Styles;
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Car>($"Assets/_Game/Prefabs/Vehicles/{prefab}.prefab"));
            var go = Object.Instantiate(styles.PlayerHumans[dept]);
            var mesh = new Mesh();
            try
            {
                car.ApplySides(new CarSettings { LeftHandDrive = leftHand });
                var rig = go.GetComponent<HumanRig>();
                rig.ApplyLook(rig.PresetLook);
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                var under = car.Seats[0].position - Vector3.up * PlayerUseActions.ModelUnderSeat;
                foreach (float turn in new[] { 0f, -CarLook.HandsFollow, CarLook.HandsFollow })
                {
                    var a = car.WheelGrip(-CarLook.HandsAt, turn, out var hub, out var column);
                    var b = car.WheelGrip(CarLook.HandsAt, turn, out _, out _);
                    if (car.HandsCrossed(car.transform.right)) (a, b) = (b, a);
                    rig.Controls.HoldWheel(car.transform, a, b, hub, column);
                    go.transform.SetPositionAndRotation(under, car.transform.rotation);
                    rig.Pose(0f, false, false, 0f, true, BodyPose.None, 0f, holding: false);
                    rig.Settle();
                    for (int i = 0; i < 20; i++)
                    {
                        rig.Pose(0f, false, false, 0f, true, BodyPose.None, 0f, holding: false);
                        rig.Animator.Update(1f / 30f);
                        go.transform.SetPositionAndRotation(under, car.transform.rotation); // (the take's root motion)
                        rig.AfterAnimation(1f / 30f);
                    }
                    var rim = new RimGrip(hub, column, CarLook.RimRadius, CarLook.RimHalf);
                    rig.Skin.BakeMesh(mesh, true);
                    var skin = rig.Skin.transform;
                    var deepest = new[] { float.MaxValue, float.MaxValue };
                    var whose = new string[2];
                    var weights = rig.Skin.sharedMesh.boneWeights;
                    int at = -1;
                    foreach (var v in mesh.vertices)
                    {
                        var p = skin.TransformPoint(v);
                        int side = (p - a).sqrMagnitude < (p - b).sqrMagnitude ? 0 : 1;
                        at++;
                        string bone = rig.Skin.bones[weights[at].boneIndex0].name;
                        if (rim.Off(p) >= deepest[side]) continue;
                        deepest[side] = rim.Off(p);
                        whose[side] = bone;
                    }
                    for (int side = 0; side < 2; side++)
                    {
                        string hand = $"the {(side == 0 ? "left" : "right")} hand, the wheel at {turn}";
                        Assert.Greater(deepest[side], -Give, $"{hand}: the skin goes {-deepest[side] * 1000f:0.0} mm into the rim ({whose[side]})");
                        Assert.Less(deepest[side], Give, $"{hand}: nothing of it touches the rim");
                        var index = side == 0 ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal;
                        for (int f = 0; f < 4; f++)
                        {
                            // (a finger round the rim: its last joint near it on the far side from the palm)
                            var last = rig.Animator.GetBoneTransform(index + f * 3 + 2).position;
                            Assert.Less(rim.Off(last), 0.03f, $"{hand}: finger {f + 1} stands off the rim");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(car.gameObject);
            }
        }
    }
}
