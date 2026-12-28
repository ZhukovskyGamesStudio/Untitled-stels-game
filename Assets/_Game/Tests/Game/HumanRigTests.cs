using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;
using ChargePower = Stealth.Level.ChargePower;
using ConsoleSeats = Stealth.Level.ConsoleSeats;
using DeskChair = Stealth.Level.DeskChair;
using PropKind = Stealth.Level.PropKind;
using PropPlacement = Stealth.Level.PropPlacement;
using SecurityTerminal = Stealth.Level.SecurityTerminal;
using TerminalKind = Stealth.Level.TerminalKind;

namespace Stealth.Tests
{
    /// <summary>The rigged humans shown instead of the player model: real-size people of four departments that can move.</summary>
    public class HumanRigTests
    {
        /// <summary>
        /// The strands' picture is imported as hair needs it (HumansBuilder.ConfigureHumanTextures; its own settings were once written for a
        /// name the search never found): a card seen along its length stays sharp, and the three numbers in its colours apart.
        /// </summary>
        [Test]
        public void TheStrandsPictureIsImportedForHair()
        {
            foreach (var picture in new[] { "hair_strands", "hair_locks" })
            {
                var strands = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath($"Assets/_Game/Art/Textures/Humans/{picture}.png");
                Assert.IsTrue(strands.mipmapEnabled && strands.sRGBTexture, picture);
                Assert.GreaterOrEqual(strands.anisoLevel, 8, $"{picture}: cards seen along their length are what a head of hair is made of");
                Assert.AreEqual(TextureWrapMode.Clamp, strands.wrapMode, picture);
                Assert.AreEqual(UnityEditor.TextureImporterCompression.CompressedHQ, strands.textureCompression, $"{picture}: three numbers a texel, not a colour");
            }
        }

        /// <summary>
        /// A hairstyle grown strand by strand (cut out of hair_locks) has its hairs counted — the shade inside it, in the third and fourth
        /// UV (Stealth/Hair, Deep); lost on the way through the model file, the hair is lit through and through. By the light's way they are
        /// counted in the card's own axes: the import must read the same ones off the picture, or the shade falls on the wrong side.
        /// </summary>
        [Test]
        public void HairGrownStrandByStrandKnowsItsOwnShade()
        {
            int seen = 0;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Player" }))
                foreach (var r in UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_Absorb")) continue;
                    bool grown = r.sharedMaterial.GetTexture("_BaseMap")?.name == "hair_locks";
                    Assert.AreEqual(r.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2), grown,
                        $"{r.name} of {r.sharedMesh.name}: its cards are cut out of the other hair picture (the material is older than the model: Tools/dev.sh humans)");
                    if (!grown) continue;
                    seen++;
                    var count = new List<Vector2>();
                    var way = new List<Vector2>();
                    r.sharedMesh.GetUVs(2, count);
                    r.sharedMesh.GetUVs(3, way);
                    Assert.AreEqual(r.sharedMesh.vertexCount, count.Count, $"{r.name} of {r.sharedMesh.name}: its hairs are not counted");
                    Assert.AreEqual(r.sharedMesh.vertexCount, way.Count, $"{r.name} of {r.sharedMesh.name}: … by the light's way");
                    Assert.Greater(count.Max(c => c.x), 5f, $"{r.name}: nothing lies deep in it");
                    Assert.Greater(r.sharedMaterial.GetFloat("_Absorb"), 0f, r.sharedMaterial.name);
                    Assert.Greater(DeeperInwardsShare(r.sharedMesh, count, way), 0.7f, $"{r.sharedMesh.name}: more hairs lie towards the head than away from it");
                    Assert.Less(MirroredShare(r.sharedMesh), 0.15f, $"{r.sharedMesh.name}: cards whose hairs the shader takes to run the other way");
                }
            Assert.Greater(seen, 90, "every hairstyle, each with its hat versions, and the beard are grown (Tools/Blender/human_pilot/build.sh)");
        }

        /// <summary>
        /// Every hair material has the hair's own highlight: started as URP's Lit, they kept Lit's <c>_SpecColor</c>, a dark grey, under the
        /// same name, and no hair shone.
        /// </summary>
        [Test]
        public void EveryHairMaterialShines()
        {
            int seen = 0;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Data/Styles/Humans" }))
            {
                var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (m.shader.name != "Stealth/Hair") continue;
                seen++;
                Assert.Greater(m.GetColor("_SpecColor").maxColorComponent, 0.9f, m.name);
                Assert.Greater(m.GetFloat("_SpecStrength"), 0f, m.name);
            }
            Assert.Greater(seen, 50, "the hair materials are looked for where they are");
        }

        /// <summary>The share of hair's points at which the hairs, counted by the light's way in the shader's own axes, grow in number towards the head.</summary>
        static float DeeperInwardsShare(Mesh mesh, List<Vector2> count, List<Vector2> way)
        {
            var (v, n, t) = (mesh.vertices, mesh.normals, mesh.tangents);
            Vector3 middle = mesh.bounds.center;
            int inwards = 0, all = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (count[i].y == 0f && way[i] == Vector2.zero) continue;       // (the felt on the scalp: as dark from every side)
                Vector3 more = (Vector3)t[i] * count[i].y + Vector3.Cross(n[i], t[i]) * (t[i].w * way[i].x) + n[i] * way[i].y;
                all++;
                if (Vector3.Dot(more, n[i] + (v[i] - middle).normalized) < 0f) inwards++;
            }
            return inwards / Mathf.Max(1f, all);
        }

        /// <summary>The share of a mesh's triangles on which "along the picture" as a shader makes it — cross(normal, tangent) · w — is not where the picture's v runs.
        /// (Never none: a card that twists shows its back for a stretch, while its normals go on looking out of the hair.)</summary>
        static float MirroredShare(Mesh mesh)
        {
            var (v, n, t, uv, tri) = (mesh.vertices, mesh.normals, mesh.tangents, mesh.uv, mesh.triangles);
            int bad = 0;
            for (int i = 0; i < tri.Length; i += 3)
            {
                int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                Vector2 d1 = uv[b] - uv[a], d2 = uv[c] - uv[a];
                float det = d1.x * d2.y - d2.x * d1.y;
                Vector3 up = ((v[c] - v[a]) * d1.x - (v[b] - v[a]) * d2.x) * Mathf.Sign(det);
                if (Vector3.Dot(Vector3.Cross(n[a], t[a]) * t[a].w, up) < 0f) bad++;
            }
            return bad / (tri.Length / 3f);
        }

        [Test]
        public void HeadFollowsThePitchWithinLimits()
        {
            Assert.AreEqual(14f, HumanMath.HeadPitch(20f, 0.7f, false), 1e-4f);
            Assert.AreEqual(45f, HumanMath.HeadPitch(88f, 0.7f, false), 1e-4f);
            Assert.AreEqual(-45f, HumanMath.HeadPitch(-88f, 0.7f, false), 1e-4f);
            Assert.AreEqual(0f, HumanMath.HeadPitch(60f, 0.7f, true), 1e-4f, "a downed player's head lies still");
        }

        [Test]
        public void HeadTurnsWhereTheHeldBodysOwnerLooks()
        {
            Assert.AreEqual(-80f, HumanMath.HeadYaw(-80f, BodyPose.Ladder, false), 1e-4f, "on the ladder: the head turns as the player looks");
            Assert.AreEqual(HumanMath.MaxHeadYaw, HumanMath.HeadYaw(170f, BodyPose.None, false), 1e-4f, "never round the back");
            Assert.AreEqual(0f, HumanMath.HeadYaw(60f, BodyPose.None, true), "lying: still");
            Assert.AreEqual(0f, HumanMath.HeadYaw(60f, BodyPose.Terminal, false), "at a terminal the take moves the head");
        }

        [Test]
        public void ASeatedBodyDoesNotWalk()
        {
            Assert.AreEqual(0f, HumanMath.WalkSpeed(9f, true), "riding in the car is not walking");
            Assert.AreEqual(3f, HumanMath.WalkSpeed(3f, false));
        }

        [Test]
        public void TheCommonSkeletonMakesAHumanoid()
        {
            var mapped = HumanSkeleton.Map.Select(m => m.human).ToArray();
            foreach (var bone in HumanSkeleton.Required) Assert.Contains(bone, mapped, $"{bone} is required by a humanoid Avatar");
            Assert.AreEqual(mapped.Length, mapped.Distinct().Count(), "every humanoid bone once");
            Assert.AreEqual(HumanSkeleton.Map.Length, HumanSkeleton.Map.Select(m => m.bone).Distinct().Count(), "every bone of ours once");
            // the T-pose: arms straight out to their side, flat; the spine up; the legs down
            Assert.AreEqual(Vector3.up, HumanSkeleton.Direction(HumanSkeleton.Aim.Up, Vector3.zero));
            Assert.AreEqual(Vector3.down, HumanSkeleton.Direction(HumanSkeleton.Aim.Down, Vector3.zero));
            var outward = HumanSkeleton.Direction(HumanSkeleton.Aim.Out, new Vector3(0.2f, 0.1f, 0.01f));
            Assert.AreEqual(0f, outward.y, 1e-5f, "flat");
            Assert.Greater(outward.x, 0.99f);
            var arm = new Vector3(0.3f, -0.5f, 0.05f); // an A-pose arm, down and out
            Assert.Less(Vector3.Angle(HumanSkeleton.Turn(arm, outward) * arm, outward), 0.01f, "turned straight out");
            Assert.AreEqual(Quaternion.identity, HumanSkeleton.Turn(Vector3.zero, outward));
            // every bone the T-pose turns is ours
            var bones = HumanSkeleton.Map.Select(m => m.bone).ToArray();
            foreach (var (bone, child, _) in HumanSkeleton.TPose)
            {
                Assert.Contains(bone, bones);
                if (child != null) Assert.Contains(child, bones); // (a finger's last bone has no child)
            }
        }

        [Test]
        public void TheHandCarriesWhatItHoldsWhenItIsFree()
        {
            Assert.IsTrue(HumanMath.Carries(true, false, false, BodyPose.None));
            Assert.IsFalse(HumanMath.Carries(false, false, false, BodyPose.None), "nothing in the hand");
            Assert.IsFalse(HumanMath.Carries(true, true, false, BodyPose.None), "lying");
            Assert.IsFalse(HumanMath.Carries(true, false, true, BodyPose.None), "driving (the hands on the wheel)");
            Assert.IsTrue(HumanMath.Carries(true, false, false, HumanMath.Shown(BodyPose.None, false, true)), "seated, not driving (a passenger, a newcomer's seat): the hand holds its thing");
            Assert.IsTrue(HumanMath.Carries(true, false, false, BodyPose.Work), "at work the right hand keeps its tool (the left one works)");
            Assert.IsFalse(HumanMath.Carries(true, false, false, BodyPose.Terminal), "both hands on the keys");
            Assert.IsFalse(HumanMath.Carries(true, false, false, BodyPose.Ladder), "on the rungs");
            Assert.IsTrue(HumanSkeleton.Grip.Any(g => g.muscle.StartsWith("RightHand.Index") && g.value < -0.5f), "the fingers curl");
            foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                Assert.AreEqual(3, HumanSkeleton.Grip.Count(g => g.muscle.StartsWith($"RightHand.{finger}.") && g.muscle.EndsWith("Stretched")), $"every joint of the {finger}");
            Assert.Less(HumanSkeleton.Grip.Where(g => g.muscle.Contains("Index")).Min(g => g.value), HumanSkeleton.Cup.Where(g => g.muscle.Contains("Index")).Min(g => g.value), "a cupped palm is more open than a fist");
            Assert.AreEqual(15 * 2, HumanSkeleton.Map.Count(m => m.human >= HumanBodyBones.LeftThumbProximal && m.human <= HumanBodyBones.RightLittleDistal), "three bones for every finger of both hands");
        }

        [Test]
        public void TheFeetStandOnTheFloorNotOverIt()
        {
            // the capsule floats ~9 cm over the floor: the body goes down so the lower ankle is its height over the floor
            Assert.AreEqual(-0.09f, HumanMath.PlantShift(0.17f, 0f, 0.08f), 1e-4f);
            Assert.AreEqual(0.02f, HumanMath.PlantShift(0.06f, 0f, 0.08f), 1e-4f, "sunk a little: up");
            Assert.AreEqual(-0.15f, HumanMath.PlantShift(2f, 0f, 0.08f), 1e-4f, "high in the air (falling): no dragging down");
            // a sole is where the foot stands: under the ankle when flat, under the ball when the heel is up
            Assert.AreEqual(0f, HumanMath.Sole(0.085f, 0.02f, 0.085f, 0.02f), 1e-5f, "flat on the floor");
            Assert.AreEqual(0f, HumanMath.Sole(0.16f, 0.02f, 0.085f, 0.02f), 1e-5f, "on its ball, the heel up: still on the floor");
            Assert.AreEqual(-0.03f, HumanMath.Sole(0.10f, -0.01f, 0.085f, 0.02f), 1e-5f, "the toes under the floor");
            Assert.AreEqual(0.015f, HumanMath.Sole(0.10f, float.PositiveInfinity, 0.085f, 0.02f), 1e-5f, "a rig without toes: by the ankle");
            // up at once, down slowly: a run's flight does not pull the body to the floor
            float up = HumanMath.PlantFollow(0f, 0.05f, 0.05f), down = HumanMath.PlantFollow(0f, -0.05f, 0.05f);
            Assert.Greater(up, 0.035f, "out of the floor within a frame or two");
            Assert.Greater(down, -0.012f, "a twentieth of a second in the air: the body hardly follows");
            Assert.AreEqual(-0.05f, HumanMath.PlantFollow(0f, -0.05f, 5f), 1e-3f, "standing: it settles onto the floor");
            Assert.AreEqual(0f, HumanMath.PlantFollow(0f, 0.05f, 0f), 1e-6f);
        }

        [Test]
        public void TheStepsQuickenAboveTheTakesSpeed()
        {
            Assert.AreEqual(1f, HumanMath.StrideRate(0f, false));
            Assert.AreEqual(1f, HumanMath.StrideRate(HumanMath.WalkTakeSpeed, false), "below the run's speed the blend slows the steps");
            Assert.AreEqual(1f, HumanMath.StrideRate(HumanMath.RunTakeSpeed, false), 1e-5f);
            Assert.AreEqual(1.5f, HumanMath.StrideRate(HumanMath.RunTakeSpeed * 1.5f, false), 1e-4f, "a sprint: quicker steps, no sliding");
            Assert.AreEqual(2f, HumanMath.StrideRate(50f, false), "not a blur");
            Assert.AreEqual(1.6f, HumanMath.StrideRate(HumanMath.CrouchTakeSpeed * 1.6f, true), 1e-4f, "crouched: by the crouched walk's speed");
            Assert.Less(HumanMath.WalkTakeSpeed, HumanMath.RunTakeSpeed);
            Assert.Less(HumanMath.StrideRate(new MovementSettings().CrouchSpeed, true), 1.3f,
                "sneaking is long slow steps, not a scurry (the user, 2026-12-24: it ran the take at nearly twice its rate)");
            Assert.IsTrue(HumanMath.Planted(false, false, BodyPose.None));
            Assert.IsTrue(HumanMath.Planted(false, false, BodyPose.Work));
            Assert.IsFalse(HumanMath.Planted(false, true, BodyPose.None), "seated");
            Assert.IsFalse(HumanMath.Planted(true, false, BodyPose.None), "lying");
            Assert.IsFalse(HumanMath.Planted(false, false, BodyPose.Ladder), "on a ladder");
        }

        [Test]
        public void StrugglingTheHandsDragTheNetApartAndGatherItBack()
        {
            float min = 1f, max = 0f;
            for (float t = 0f; t < HumanMath.StrugglePeriod; t += 0.02f)
            {
                float pull = HumanMath.StrugglePull(t);
                Assert.That(pull, Is.InRange(0f, 1f));
                Assert.AreEqual(pull, HumanMath.StrugglePull(t + 3f * HumanMath.StrugglePeriod), 1e-3f, "a heave each period");
                min = Mathf.Min(min, pull);
                max = Mathf.Max(max, pull);
                foreach (bool own in new[] { true, false })
                {
                    var l = HumanMath.StruggleWrist(true, pull, own);
                    var r = HumanMath.StruggleWrist(false, pull, own);
                    Assert.Less(l.x, 0f, "the left hand on the left");
                    Assert.Greater(r.x, 0f);
                    Assert.Greater(l.z, 0.2f, "before the face");
                    Assert.Less(l.y, 0f, "below the eyes: the owner sees his hands at the bottom of the view");
                }
            }
            Assert.Less(min, 0.05f, "together");
            Assert.Greater(max, 0.95f, "apart");
            float near = HumanMath.StruggleWrist(false, 0f, false).x, far = HumanMath.StruggleWrist(false, 1f, false).x;
            Assert.Greater(far - near, 0.15f, "pulled well apart");
        }

        [Test]
        public void InACocoonTheArmsCrossOnTheChestAndTheLegsPressTogether()
        {
            var chest = new Vector3(0f, 1.3f, -0.02f);
            var l = HumanMath.WrappedWrist(chest, left: true);
            var r = HumanMath.WrappedWrist(chest, left: false);
            Assert.Greater(l.x, 0f, "the left wrist on the right of the chest");
            Assert.Less(r.x, 0f);
            Assert.Greater(l.y, r.y, "the left forearm over the right: they cross, not run through each other");
            Assert.Greater(l.z, chest.z + 0.1f, "before the chest");
            Assert.Less(l.y, chest.y, "below the chest bone");
            Assert.Less(HumanMath.WrappedElbow(chest, true).x, 0f, "the elbow at its own side");
            var ankle = HumanMath.WrappedAnkle(new Vector3(-0.12f, 0.08f, 0.05f), left: true);
            Assert.AreEqual(-HumanMath.WrappedAnkleSide, ankle.x, 1e-5f);
            Assert.AreEqual(0.08f, ankle.y, 1e-5f, "its own height");
            Assert.AreEqual(0f, ankle.z, 1e-5f, "side by side");
            Assert.Less(HumanMath.WrappedAnkleSide, 0.08f, "pressed together (the cocoon narrows to its point)");
        }

        [Test]
        public void TheBodyIsBusyWithOneThingAtATime()
        {
            Assert.AreEqual(BodyPose.Ladder, HumanMath.PoseOf(true, true, true), "on a ladder nothing else shows");
            Assert.AreEqual(BodyPose.Terminal, HumanMath.PoseOf(false, true, true));
            Assert.AreEqual(BodyPose.Work, HumanMath.PoseOf(false, false, true));
            Assert.AreEqual(BodyPose.None, HumanMath.PoseOf(false, false, false));
            Assert.AreEqual(BodyPose.Struggle, HumanMath.PoseOf(false, true, true, struggling: true), "tearing at a net beats the hands' other work");
            Assert.IsFalse(HumanMath.Carries(true, false, false, BodyPose.Struggle), "both hands are in the net");
            Assert.AreEqual(BodyPose.Hit, HumanMath.PoseOf(false, false, false, hitting: true));
            Assert.AreEqual(BodyPose.Ladder, HumanMath.PoseOf(true, false, false, hitting: true));
            Assert.IsTrue(HumanMath.Carries(true, false, false, BodyPose.Hit), "a blow is struck with the other hand or the leg: what it holds stays in its hand");
            Assert.AreEqual(0f, HumanMath.HeadShare(0.7f, BodyPose.Struggle), "the head does not follow the look while struggling");
            Assert.AreEqual(BodyPose.None, HumanMath.Shown(BodyPose.Work, downed: true, seated: false), "knocked out, the hands are not at work");
            Assert.AreEqual(BodyPose.None, HumanMath.Shown(BodyPose.Terminal, downed: false, seated: true));
            Assert.AreEqual(BodyPose.Ladder, HumanMath.Shown(BodyPose.Ladder, false, false));
            // a hold's progress is kept when E is let go: only its growing is work
            Assert.IsTrue(HumanMath.Growing(0.31f, 0.3f));
            Assert.IsFalse(HumanMath.Growing(0.3f, 0.3f));
            Assert.IsFalse(HumanMath.Growing(0f, 0.3f));
        }

        [Test]
        public void TheClimbTakeFollowsTheLadder()
        {
            // the take is played by the body's height: two rungs a cycle, backwards on the way down, still when hanging
            Assert.AreEqual(0.5f, HumanMath.ClimbShare(ClimbRules.RungSpacing, 1f), 1e-4f, "a rung up: half the take");
            Assert.AreEqual(HumanMath.ClimbShare(0.1f, 1f), HumanMath.ClimbShare(0.1f + 2f * ClimbRules.RungSpacing, 1f), 1e-4f, "two rungs on: the same pose");
            Assert.Less(HumanMath.ClimbShare(0.25f, 1f), HumanMath.ClimbShare(0.3f, 1f), "up the ladder the take goes on");
            Assert.That(HumanMath.ClimbShare(-0.1f, 1f), Is.InRange(0f, 1f), "under rung zero too");
            Assert.AreEqual(0f, HumanMath.HeadShare(0.7f, BodyPose.Terminal), "at a terminal the take moves the head");
            Assert.AreEqual(0.7f, HumanMath.HeadShare(0.7f, BodyPose.Ladder), "on a ladder the head looks where the player does");
            Assert.AreEqual(0f, HumanMath.WalkSpeed(3f, true));
        }

        /// <summary>
        /// The clips the game plays are the takes that were authored: every bone of every person, at a few moments of every
        /// take, is where anim.py put it. (A humanoid Avatar described in a wrong T-pose — worked out from the pose the file
        /// comes in instead of the bind pose, facing -Z, palms ahead — bent the knees sideways and twisted thighs and arms a
        /// quarter turn.) The reference is written by Stealth → Human Rig Audit; run it after exporting the takes anew.
        /// </summary>
        [Test]
        public void TheGamePlaysTheTakesAsAuthored([Values("base")] string who)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string file = System.IO.Path.Combine(Application.dataPath, "_Game/Tests/Game/HumanTakesReference.csv");
            Assert.IsTrue(System.IO.File.Exists(file), "no reference: run Tools/human_audit.sh");
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Models/Humans/human_{who}.fbx");
            Assert.IsNotNull(asset);
            var clips = GameConfig.Load().Styles.PlayerHumans[0].GetComponent<HumanRig>().Animator.runtimeAnimatorController.animationClips;
            var go = Object.Instantiate(asset);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                string sampled = null;
                int checkedBones = 0;
                float worstCm = 0f, worstDeg = 0f;
                string worst = "", worstTurn = "";
                foreach (var line in System.IO.File.ReadLines(file))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    var f = line.Split(',');
                    string key = f[0] + "@" + f[1];
                    if (key != sampled)
                    {
                        var clip = clips.FirstOrDefault(c => c.name == f[0]);
                        Assert.IsNotNull(clip, $"the controller has no {f[0]} clip");
                        clip.SampleAnimation(go, float.Parse(f[1], inv) * clip.length);
                        sampled = key;
                    }
                    Assert.IsTrue(bones.TryGetValue(f[2], out var bone), $"no bone {f[2]}");
                    var at = new Vector3(float.Parse(f[3], inv), float.Parse(f[4], inv), float.Parse(f[5], inv));
                    var turn = new Quaternion(float.Parse(f[6], inv), float.Parse(f[7], inv), float.Parse(f[8], inv), float.Parse(f[9], inv));
                    float cm = Vector3.Distance(at, go.transform.InverseTransformPoint(bone.position)) * 100f;
                    float deg = Quaternion.Angle(turn, Quaternion.Inverse(go.transform.rotation) * bone.rotation);
                    // (a thumb's last joints bend about one axis in a humanoid, a little off the one the takes use: its tip
                    // stays in place — the position is held — and turns a few degrees more about itself)
                    if (f[2].StartsWith("thumb.")) deg *= 20f / 32f;
                    // (the takes are made on the newest person's skeleton — bigger hands: an older person's finger joints
                    // are where their own smaller hand has them; their turn is what the take gives them)
                    // (… and within twice the margin: their own fingers fan and curl at rest a little differently)
                    if (HumanSkeleton.Fingers.Any(finger => f[2].StartsWith(finger + "."))) { cm = 0f; deg *= 0.45f; }
                    if (cm > worstCm) worst = $"{key} {f[2]}: {cm:0.0} cm, {deg:0} deg";
                    if (deg > worstDeg) worstTurn = $"{key} {f[2]}: {cm:0.0} cm, {deg:0} deg";
                    worstCm = Mathf.Max(worstCm, cm);
                    worstDeg = Mathf.Max(worstDeg, deg);
                    checkedBones++;
                }
                Assert.Greater(checkedBones, 500, "the reference is empty");
                Assert.Less(worstCm, 2.5f, $"a bone is not where the take puts it ({worst})");
                Assert.Less(worstDeg, 20f, $"a bone is twisted against the take ({worstTurn})");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Standing still (Idle, CrouchIdle) through the humanoid retargeting onto each person: the balls of the feet stay
        /// where they stand while the body sways over them. (The Idle take bent the legs by their angles under a drifting
        /// pelvis: the feet skated 7 cm to and fro and the start screen's row floated, its legs dangling; without Foot IK on
        /// the legs' states the retargeting alone still slid them 2-3 cm. What is left is the ball's bone as the heel lifts.)
        /// </summary>
        [Test]
        public void TheFeetStayPutStandingStill([Values(0, 1, 2, 3)] int department, [Values(false, true)] bool crouching)
        {
            var prefab = GameConfig.Load().Styles.PlayerHumans[department];
            var go = Object.Instantiate(prefab);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rig = go.GetComponent<HumanRig>();
                var animator = rig.Animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // (no camera sees it here: culled, the bones stood still)
                animator.Rebind();
                animator.SetBool("Crouch", crouching);
                animator.Update(0f);
                animator.Update(1f); // (into the crouch: past its transition)
                var feet = new[] { rig.ToeL, rig.ToeR };
                var start = feet.Select(f => new Vector2(f.position.x, f.position.z)).ToArray();
                float worst = 0f;
                for (int i = 0; i < 48; i++) // the whole 8 s of Idle (CrouchIdle: three of its cycles)
                {
                    animator.Update(1f / 6f);
                    for (int s = 0; s < 2; s++) worst = Mathf.Max(worst, Vector2.Distance(start[s], new Vector2(feet[s].position.x, feet[s].position.z)));
                }
                Assert.Less(worst * 100f, 0.5f, $"a foot slides {worst * 100f:0.0} cm over the floor while the body stands still");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Up off the knees after low work the hips only rise: a hand let go by the floor asked the body down again after
        /// the place it came from, and the legs sank through the floor for a moment.
        /// </summary>
        [Test]
        public void GettingUpFromTheKneesTheHipsOnlyRise()
        {
            const float dt = 1f / 30f;
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rig = go.GetComponent<HumanRig>();
                var animator = rig.Animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                void Step(BodyPose pose, bool works)
                {
                    rig.Pose(0f, false, false, 60f, pose: pose);
                    if (works)
                    {
                        rig.Reach.Touch(true, new Vector3(-0.15f, 0.3f, 0.3f), Vector3.up, HandShape.Flat, true);
                        rig.Reach.Want(false, new Vector3(0.05f, 0.25f, 0.4f), null);
                    }
                    animator.Update(dt);
                    rig.AfterAnimation(dt);
                }
                for (int i = 0; i < 15; i++) Step(BodyPose.None, false);
                float standing = rig.Hips.position.y;
                for (int i = 0; i < 60; i++) Step(BodyPose.Kneel, true);
                float last = rig.Hips.position.y;
                Assert.Less(last, 0.6f * standing, "down on the knees");
                for (int i = 0; i < 45; i++)
                {
                    Step(BodyPose.None, false);
                    float now = rig.Hips.position.y;
                    Assert.Greater(now, last - 0.015f, $"the hips go down again {i * dt:0.00} s after the work");
                    last = now;
                }
                Assert.AreEqual(standing, last, 0.03f, "up again");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// A hand held ready at a low keypad, then its first key: the body goes down to it, but the owner's view with it only
        /// as fast as a person stoops — it was thrown down half a metre in one frame — and up again the same way.
        /// </summary>
        [Test]
        public void TheOwnersViewNeverJumpsWhenTheBodyStoops()
        {
            const float dt = 1f / 30f;
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            var head = new GameObject("View").transform;
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rig = go.GetComponent<HumanRig>();
                var animator = rig.Animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                rig.Eyes = head;
                var key = new Vector3(0.05f, 0.45f, 0.55f);
                float worst = 0f, lowest = float.MaxValue;
                float Step(ReachPace? pace, bool counts)
                {
                    float was = head.position.y;
                    head.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f) + rig.ViewLean, Quaternion.Euler(50f, 0f, 0f));
                    if (counts) worst = Mathf.Max(worst, Mathf.Abs(head.position.y - was));
                    lowest = Mathf.Min(lowest, head.position.y);
                    rig.Pose(0f, false, false, 50f);
                    if (pace.HasValue) rig.Reach.Touch(false, key, Vector3.back, HandShape.Point, pace: pace.Value);
                    animator.Update(dt);
                    rig.AfterAnimation(dt);
                    return head.position.y;
                }
                for (int i = 0; i < 10; i++) Step(null, false);
                for (int i = 0; i < 30; i++) Step(new ReachPace { Time = 0.2f, Mark = 1, Steady = true }, true);
                Assert.Greater(lowest, 1.5f, "it goes down for a look already");
                for (int i = 0; i < 45; i++) Step(new ReachPace { Time = 0.2f, Mark = 2, Steady = true, Stoops = true, Lean = HandWorkRules.PressLean }, true);
                Assert.Less(lowest, 1.3f, "it does not go down to the key");
                float up = 0f;
                for (int i = 0; i < 60; i++) up = Step(null, true);
                Assert.Greater(up, 1.57f, "it stays down after the hand is back");
                Assert.Less(worst, 0.13f, $"the view jumps {worst * 100f:0} cm in one frame");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(head.gameObject);
            }
        }

        /// <summary>
        /// A bottom drawer: till it is in reach the hand is held out to it from the shoulder as the body goes down, before and
        /// under it — measured from the upright one it stayed up in the air beside the face.
        /// </summary>
        [Test]
        public void AHandGoesDownWithTheBodyThatStoops()
        {
            const float dt = 1f / 30f;
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                var handle = new Vector3(0.05f, 0.28f, 0.6f);
                float highest = float.MinValue, stretch = 9f;
                for (int i = -10; i < 30; i++)
                {
                    rig.Pose(0f, false, false, 50f);
                    if (i >= 0) rig.Reach.Touch(false, handle, Vector3.back, HandShape.Flat, palm: true, pace: new ReachPace
                        { Time = 0.25f, Mark = 1, Steady = true, Stoops = true, Lean = HandWorkRules.PressLean, HeldOut = HandWorkRules.HeldOut(stretch) });
                    rig.Animator.Update(dt);
                    rig.AfterAnimation(dt);
                    Assert.IsTrue(rig.Reach.ArmNow(false, out var shoulder, out float arm));
                    stretch = (handle - shoulder).magnitude / arm;
                    if (i >= 0) highest = Mathf.Max(highest, rig.HandR.position.y - shoulder.y);
                }
                Assert.Less(stretch, HandWorkRules.DoorReach, "the body does not go down to it");
                Assert.Less(highest, -0.15f, "the hand up at the shoulder");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// A hand held out to a bar, straight on its forearm yet, tells how the whole grip would bend it: by what it had of the
        /// grip it closed on a van's door swinging off, and was folded right over.
        /// </summary>
        [Test]
        public void AHandHeldOutTellsHowItsWholeGripWouldBendIt()
        {
            const float dt = 1f / 30f;
            var go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                (float drawn, float whole) At(float heldOut)
                {
                    for (int i = 0; i < 40; i++)
                    {
                        rig.Pose(0f, false, false, 20f);
                        rig.Reach.Grip(false, new Vector3(0.2f, 1.1f, 0.5f), Vector3.right, Vector3.back, 0.012f, new ReachPace { Time = 0.25f, Mark = 1, Steady = true, HeldOut = heldOut });
                        rig.Animator.Update(dt);
                        rig.AfterAnimation(dt);
                    }
                    return (rig.Reach.WristBend(false), rig.Reach.GripBend(false));
                }
                var on = At(0f);
                Assert.Greater(on.drawn, 20f, "a grip that bends the wrist");
                Assert.AreEqual(on.drawn, on.whole, 2f, "all of the grip: as it is drawn");
                var half = At(0.5f);
                Assert.Less(half.drawn, on.drawn * 0.8f, "held out, straighter");
                Assert.AreEqual(on.whole, half.whole, 12f, "and yet it tells of the whole grip");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// At a console its owner sees their own hands on the keys, from its chair and on their feet, whoever they are — with the
        /// chair a little farther off the hands stayed in the lap — and the view does not rock as they type. On their feet they walk up
        /// crouched: the view gets up with the head, the arms do not trail behind the body, the wrists are not flung over.
        /// </summary>
        [Test]
        public void TheTypistsHandsAreOnTheKeys([Values(0, 1, 2, 3)] int department, [Values(false, true)] bool seated)
        {
            const float dt = 1f / 30f;
            GameObject Make(string name) => Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab"));
            GameObject desk = Make("Terminal"), chair = Make("OperatorChair"), go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[department]);
            var head = new GameObject("View").transform;
            try
            {
                var terminal = desk.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Hacking);
                var at = seated ? ConsoleSeats.UpTo(new PropPlacement { Kind = PropKind.Terminal }) : terminal.Keyboard.position + Vector3.forward * HandWorkRules.BeforeKeys;
                at.y = 0f;
                var place = at;
                float sink = seated ? PlayerUseActions.ModelUnderSeat - chair.GetComponent<DeskChair>().SeatTop : 0f;
                go.transform.SetPositionAndRotation(at + Vector3.down * sink, Quaternion.Euler(0f, 180f, 0f));
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                rig.Eyes = head;
                rig.AtDesk = rig.Passenger = seated;
                rig.SeatFloor = sink;
                float low = float.MaxValue, high = float.MinValue, walks = seated ? 0f : 0.6f;
                var elbows = new[] { -1f, -1f };
                for (int i = -20; i < 180; i++)
                {
                    bool types = i >= 0;
                    if (types) walks = Mathf.Max(0f, walks - 1.1f * dt);
                    at.z = place.z + walks;
                    go.transform.position = at + Vector3.down * sink;
                    head.SetPositionAndRotation(new Vector3(at.x, rig.EyeHeight > 0f ? rig.EyeHeight - sink : 1.6f, at.z) + rig.ViewLean, Quaternion.Euler(35f, 180f, 0f));
                    rig.Work.Play(types ? new HandAct(HandJob.Keys, false, default, 0, 1) : default, terminal);
                    rig.Work.Step(dt, float.NaN, 4f, false, default, default);
                    rig.Pose(0f, !types && !seated, false, 35f, seated, seated ? BodyPose.Sit : walks > 0.25f ? BodyPose.None : BodyPose.Terminal);
                    rig.Animator.Update(dt);
                    rig.AfterAnimation(dt);
                    if (!seated && types)
                    {
                        foreach (bool left in new[] { true, false })
                        {
                            Transform hand = left ? rig.m_HandL : rig.HandR, fore = left ? rig.m_ForearmL : rig.m_ForearmR;
                            float ahead = Vector3.Dot(hand.position - rig.Hips.position, go.transform.forward);
                            Assert.Greater(ahead, -0.2f, $"the {(left ? "left" : "right")} hand is {-ahead * 100f:0} cm behind the body {i * dt:0.00} s after E");
                            float bent = Quaternion.Angle(fore.rotation * rig.Forearms.First(f => f.Bone == fore).HandRest, hand.rotation);
                            Assert.Less(bent, 75f, $"the {(left ? "left" : "right")} wrist is bent {bent:0} degrees {i * dt:0.00} s after E");
                            float elbow = Vector3.Angle(fore.position - fore.parent.position, hand.position - fore.position), was = elbows[left ? 0 : 1];
                            if (was >= 0f) Assert.Less(Mathf.Abs(elbow - was), 35f, $"the {(left ? "left" : "right")} elbow jumped from {was:0} to {elbow:0} degrees in a frame {i * dt:0.00} s after E");
                            elbows[left ? 0 : 1] = elbow;
                        }
                        float under = rig.EyesNow().y - head.position.y;
                        if (i >= 25) Assert.Less(Mathf.Abs(under), 0.12f, $"the view is {under * 100f:0} cm under the eyes {i * dt:0.00} s after E");
                    }
                    if (i < 90) continue;
                    low = Mathf.Min(low, head.position.y);
                    high = Mathf.Max(high, head.position.y);
                    foreach (bool left in new[] { true, false })
                    {
                        Assert.IsTrue(rig.Reach.Reaching(left), $"the {(left ? "left" : "right")} hand is not at the keys after {i * dt:0.0} s");
                        float off = ((left ? rig.m_HandL : rig.HandR).position - rig.Reach.Goal(left, out _)).magnitude;
                        Assert.Less(off, 0.02f, $"the {(left ? "left" : "right")} hand is {off * 100f:0} cm short of the keys");
                    }
                }
                Assert.Less(high - low, 0.045f, $"the view rocks {(high - low) * 100f:0} cm up and down");
            }
            finally
            {
                foreach (var o in new[] { desk, chair, go, head.gameObject }) Object.DestroyImmediate(o);
            }
        }

        /// <summary>
        /// Crouched before a charging room's power dial: the right hand takes the knob, turns with it to a new setting — the knob does not
        /// stir before the hand is on it —, then waits beside it, the pointer to be read; whoever is short or tall, before their own eyes
        /// and (<paramref name="seen"/>) before a teammate's.
        /// </summary>
        [Test]
        public void AHandTurnsThePowerDial([Values(0.93f, 1f, 1.07f)] float size, [Values(false, true)] bool seen)
        {
            const float dt = 1f / 30f;
            GameObject stand = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/Terminal.prefab")), go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            go.transform.localScale *= size;
            var (head, mesh) = (new GameObject("View").transform, new Mesh());
            try
            {
                var terminal = stand.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Overload);
                terminal.PoseDial(dt);
                var at = terminal.KnobPoint + terminal.KnobOutward * (HandWorkRules.BeforeKnob + PlayerHandWork.Near);
                at.y = 0f;
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                rig.Eyes = seen ? null : head;
                var act = new HandAct(HandJob.Keys, false, default, 0, 0);
                var hand = Vector3.zero;
                float before = terminal.KnobTurn, onAt = -1f, turnedAt = -1f;
                int held = 0, after = 0;
                const int touched = 30, beside = 140, turns = 150, again = 260; // (frames: it crouches from the start, E, the hand gone from the knob, the setting changed, gone again)
                void Frame(HandAct now)
                {
                    head.SetPositionAndRotation(new Vector3(at.x, rig.EyeHeight > 0f ? rig.EyeHeight : 0.95f, at.z) + rig.ViewLean, Quaternion.Euler(10f, 180f, 0f));
                    rig.Work.Play(now, terminal);
                    rig.Work.Step(dt, float.NaN, 4f, false, default, default);
                    rig.Pose(0f, true, false, 10f, false, BodyPose.None);
                    rig.Animator.Update(dt);
                    rig.AfterAnimation(dt);
                    terminal.PoseDial(dt);
                }
                for (int i = -20; i < again; i++)
                {
                    float t = (i - turns) * dt;
                    if (i == turns) terminal.PreviewLevel(ChargePower.Default + 4); // (more than one hold turns it: HumanMath.PowerRollSpan)
                    Frame(i >= 0 ? act : default);
                    if (i > 1) Assert.Less((rig.HandR.position - hand).magnitude / dt, 3f, $"the hand is flung {i * dt:0.00} s after E");
                    hand = rig.HandR.position;
                    if (i >= 0) TheSkinIsOnTheKnob(rig, terminal, mesh, $"{i * dt:0.00} s after E", holds: false); // (on its way there, off it, back and at a new hold: never through it)
                    if (i < touched) continue;
                    // (the thumb's side and the fingers': the index fingertip is on the knob's rim)
                    float off = (rig.HandR.TransformPoint(rig.Fingers.Tip(false, KnobHold.Power.On)) - terminal.KnobPoint).magnitude;
                    if (i == touched) Assert.Less(off, 0.07f, $"the hand is {off * 100f:0} cm off the knob a second after E, the knob {rig.Work.StretchTo(false, terminal.KnobPoint):0.00} arm's lengths from the shoulder");
                    // (a moment on it — the fingers closed —, and at its new setting)
                    if (rig.Reach.There(false) && off < 0.07f && ++held == 6) TheSkinIsOnTheKnob(rig, terminal, mesh, $"{i * dt:0.00} s after E", holds: true);
                    if (turnedAt >= 0f && !terminal.KnobTurns && off < 0.07f && ++after == 6) TheSkinIsOnTheKnob(rig, terminal, mesh, $"{t:0.00} s after the wheel, at the new setting", holds: true);
                    if (i == beside) Assert.Greater(off, 0.13f, "it does not hide the pointer while one reads");
                    if (i >= turns && onAt < 0f && off < 0.07f) onAt = t;
                    if (i >= turns && turnedAt < 0f && Mathf.Abs(terminal.KnobTurn - before) > 0.001f) turnedAt = t;
                    if (onAt >= 0f && terminal.KnobTurns)
                    {
                        Assert.Less(off, 0.09f, $"the knob turns without the hand {t:0.00} s after the wheel");
                        Assert.Less(rig.Reach.WristBend(false), 80f, $"the wrist is broken {t:0.00} s after the wheel");
                    }
                    Assert.IsFalse(rig.Reach.Reaching(true), "the left hand has nothing to do");
                }
                Assert.GreaterOrEqual(held, 6, "the hand stays on the knob");
                Assert.GreaterOrEqual(after, 6, "...and a moment at its new setting");
                Assert.That(onAt, Is.InRange(0.05f, 0.5f), "the hand is at the knob soon after the wheel");
                Assert.GreaterOrEqual(turnedAt, onAt - dt * 1.5f, "the knob waits for the hand");
                Assert.IsFalse(terminal.KnobTurns, "and gets to its setting");
                Assert.AreEqual(before - ChargePower.Angle(ChargePower.Default + 4) / 360f, terminal.KnobTurn, 1e-4f);
                Assert.Greater(ChargePower.Angle(ChargePower.Default + 4), HumanMath.PowerRollSpan / 2f, "the turn needs a new hold");
                Assert.Greater((rig.HandR.TransformPoint(rig.Fingers.Tip(false, KnobHold.Power.On)) - terminal.KnobPoint).magnitude, 0.13f, "it waits beside it again");

                // let go with the hand on the knob: it comes off it before the arm goes back
                const int leaves = 18;
                terminal.PreviewLevel(ChargePower.Default + 2);
                for (int i = 0; i < 50; i++)
                {
                    Frame(i < leaves ? act : default);
                    if (i == leaves - 1) Assert.IsTrue(rig.Reach.There(false) && (rig.HandR.TransformPoint(rig.Fingers.Tip(false, KnobHold.Power.On)) - terminal.KnobPoint).magnitude < 0.07f, "on the knob as it is let go");
                    TheSkinIsOnTheKnob(rig, terminal, mesh, $"{(i + 1 - leaves) * dt:0.00} s after it is let go", holds: false);
                }
            }
            finally
            {
                foreach (var o in new Object[] { stand, go, head.gameObject, mesh }) Object.DestroyImmediate(o);
            }
        }

        /// <summary>
        /// The right hand's skin itself against the power dial's knob: none of it goes in deeper than flesh gives; while it
        /// <paramref name="holds"/> the knob, the thumb and three fingers touch it and the little one hangs by it. (The bones' ends will not do: a finger's flesh is up to a centimetre round them.)
        /// </summary>
        static void TheSkinIsOnTheKnob(HumanRig rig, SecurityTerminal terminal, Mesh mesh, string when, bool holds)
        {
            // the knob as Tools/Blender/terminals.py makes it (terminal_overload): its edge rounded, a wide flat skirt behind it
            const float give = 0.004f, edge = 0.009f, skirt = 0.068f, skirtBehind = 0.041f, little = 0.012f;
            var of = new System.Collections.Generic.Dictionary<Transform, int> { [rig.HandR] = 5 };
            for (int i = 0; i < HeldGrip.FingerBones; i++) of[rig.Animator.GetBoneTransform(HeldGrip.Bone(i))] = i / 3;
            var deepest = new[] { float.MinValue, float.MinValue, float.MinValue, float.MinValue, float.MinValue, float.MinValue };
            rig.Skin.BakeMesh(mesh, true);
            var (weights, bones) = (rig.Skin.sharedMesh.boneWeights, rig.Skin.bones);
            var points = mesh.vertices;
            for (int v = 0; v < points.Length; v++)
            {
                if (!of.TryGetValue(bones[weights[v].boneIndex0], out int finger)) continue;
                var p = rig.Skin.transform.TransformPoint(points[v]) - terminal.KnobPoint;
                float ahead = Vector3.Dot(p, terminal.KnobOutward), round = Vector3.ProjectOnPlane(p, terminal.KnobOutward).magnitude;
                float a = round - SecurityTerminal.KnobRadius + edge, b = ahead + edge;
                float off = Mathf.Min(Mathf.Max(a, b), 0f) + new Vector2(Mathf.Max(a, 0f), Mathf.Max(b, 0f)).magnitude - edge;
                deepest[finger] = Mathf.Max(deepest[finger], -Mathf.Min(off, Mathf.Max(round - skirt, ahead + skirtBehind)));
            }
            var said = "thumb, index, middle, ring, little finger, palm in the knob by, mm (below 0: clear of it): " + string.Join(" ", deepest.Select(d => (d * 1000f).ToString("0.0")));
            for (int f = 0; f < 6; f++)
            {
                Assert.Less(deepest[f], give, $"{when}: the skin goes into the knob — {said}");
                if (holds && f < 5) Assert.Greater(deepest[f], f == 4 ? -little : -give, $"{when}: a finger is off the knob — {said}");
            }
        }

        /// <summary>
        /// At a map one reads: from the chair the hands lie on the keys and an index finger presses one as a floor is flipped — the
        /// left one for the floor before; at a kiosk a finger comes up and touches the screen for it, and the arm hangs again —
        /// whoever is short or tall, before their own eyes and (<paramref name="seen"/>) before a teammate's.
        /// </summary>
        [TestCase(false, 1f, false), TestCase(true, 0.93f, false), TestCase(true, 1f, false), TestCase(true, 1.07f, false)]
        [TestCase(true, 0.93f, true), TestCase(true, 1f, true), TestCase(true, 1.07f, true)]
        public void AtAMapAFingerFlipsTheFloors(bool kiosk, float size, bool seen)
        {
            const float dt = 1f / 30f;
            GameObject Make(string name) => Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab"));
            GameObject desk = Make("Terminal"), chair = Make("OperatorChair"), go = Object.Instantiate(GameConfig.Load().Styles.PlayerHumans[0]);
            go.transform.localScale *= size;
            var head = new GameObject("View").transform;
            try
            {
                var terminal = desk.GetComponent<SecurityTerminal>();
                terminal.Configure(0, TerminalKind.Map, kiosk);
                var at = kiosk ? terminal.WorkedAt.position + Vector3.forward * (HandWorkRules.BeforeScreen + PlayerHandWork.Near) : ConsoleSeats.UpTo(new PropPlacement { Kind = PropKind.Terminal });
                at.y = 0f;
                float sink = kiosk ? 0f : PlayerUseActions.ModelUnderSeat - chair.GetComponent<DeskChair>().SeatTop;
                go.transform.SetPositionAndRotation(at + Vector3.down * sink, Quaternion.Euler(0f, 180f, 0f));
                var rig = go.GetComponent<HumanRig>();
                rig.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                rig.Animator.Rebind();
                rig.Eyes = seen ? null : head;
                rig.AtDesk = rig.Passenger = !kiosk;
                rig.SeatFloor = sink;
                // (the first touch wakes it; then the next floor, and back to the one before)
                var act = new HandAct(HandJob.Keys, false, default, 0, 3);
                var touched = new float[3];
                float restLeft = 0f, restRight = 0f;
                var wrist = Vector3.zero;
                for (int i = -20; i < 300; i++)
                {
                    if (i == 120) act = new HandAct(HandJob.Keys, false, default, 0, 4);
                    if (i == 210) act = new HandAct(HandJob.Keys, true, default, 0, 5);
                    head.SetPositionAndRotation(new Vector3(at.x, rig.EyeHeight > 0f ? rig.EyeHeight - sink : 1.6f, at.z) + rig.ViewLean, Quaternion.Euler(35f, 180f, 0f));
                    rig.Work.Play(i >= 0 ? act : default, terminal);
                    rig.Work.Step(dt, float.NaN, 4f, false, default, default);
                    rig.Pose(0f, false, false, 35f, !kiosk, kiosk ? BodyPose.None : BodyPose.Sit);
                    rig.Animator.Update(dt);
                    rig.AfterAnimation(dt);
                    if (i > 0) Assert.Less((rig.HandR.position - wrist).magnitude / dt, 3f, $"the hand is flung {i * dt:0.00} s after E");
                    wrist = rig.HandR.position;
                    if (i < 0) continue;
                    int flip = i < 120 ? 0 : i < 210 ? 1 : 2;
                    if (!kiosk)
                    {
                        if (i == 119 || i == 209) (restLeft, restRight) = (rig.m_HandL.position.y, rig.HandR.position.y);
                        if (i > 60) Assert.IsTrue(rig.Reach.There(true) && rig.Reach.There(false), $"the hands lie on the keys at {i * dt:0.00} s");
                        if (flip > 0) touched[flip] = Mathf.Max(touched[flip], flip == 1 ? restRight - rig.HandR.position.y : restLeft - rig.m_HandL.position.y);
                        continue;
                    }
                    float bent = rig.Reach.WristBend(false);
                    Assert.Less(bent, 75f, $"the wrist is bent {bent:0} degrees at {i * dt:0.00} s");
                    if (rig.Reach.Pressed(false) > 0.9f)
                    {
                        touched[flip] = 1f;
                        var place = terminal.TouchOn(act.Left).Point;
                        float off = (rig.HandR.TransformPoint(rig.Fingers.Tip(false, HandShape.Point)) - place).magnitude;
                        Assert.Less(off, 0.015f, $"the fingertip is {off * 100f:0.0} cm off the screen's place");
                    }
                    if (i is 119 or 209 or 299)
                    {
                        Assert.IsFalse(rig.Reach.Reaching(false), $"the hand is still up {i * dt:0.0} s after E: one reads with the arms down");
                        Assert.Less(rig.HandR.position.y, rig.Chest.position.y - 0.2f, "the arm hangs");
                    }
                    Assert.IsFalse(rig.Reach.Reaching(true), "the left hand has nothing to do");
                }
                for (int flip = kiosk ? 0 : 1; flip < 3; flip++) Assert.Greater(touched[flip], kiosk ? 0.5f : 0.0015f, $"nothing pressed for flip {flip}");
            }
            finally
            {
                foreach (var o in new[] { desk, chair, go, head.gameObject }) Object.DestroyImmediate(o);
            }
        }

        /// <summary>The wrist behind the rim it holds (towards the driver) and a little out from the hub: the rim in the palm.</summary>
        [Test]
        public void TheWristIsBehindTheRimItHolds()
        {
            var hub = new Vector3(0.4f, 1.1f, 0.5f);
            var column = new Vector3(0f, 0.42f, -0.9f).normalized;
            var rim = hub + Vector3.Cross(column, Vector3.right).normalized * -0.18f;
            var wrist = HumanMath.WheelWrist(rim, hub, column, 1f);
            Assert.AreEqual(HumanMath.WheelWristBack, Vector3.Dot(wrist - rim, column), 1e-4f, "towards the driver along the column");
            Assert.Greater(Vector3.Distance(wrist, hub), Vector3.Distance(rim, hub), "out from the hub, not into the wheel");
            Assert.AreEqual(2f * Vector3.Distance(wrist, rim), Vector3.Distance(HumanMath.WheelWrist(rim, hub, column, 2f), rim), 1e-4f, "by the person's size");
        }

        [Test]
        public void EveryStyleShowsTheDepartments()
        {
            var styles = GameConfig.Load().Styles;
            Assert.AreEqual(4, styles.PlayerHumans.Length, "one rigged human per department");
            foreach (var style in styles.Styles.Where(s => s != null))
                Assert.IsNull(style.Geometry.PlayerRig, $"{style.name} has a human of its own: its players would not show their departments");
            Assert.AreEqual(ModelFamily.Realistic, styles.Styles.First(s => s != null && s.name == "S16_Derelict").Geometry.Family, "S16 is a realistic style now (the derelict look is the abandoned station's)");
        }

        [Test]
        public void DepartmentHumansWork([Values(0, 1, 2, 3)] int department)
        {
            var prefab = GameConfig.Load().Styles.PlayerHumans[department];
            Assert.IsNotNull(prefab, "no rigged human");

            var rig = prefab.GetComponent<HumanRig>();
            Assert.IsNotNull(rig);
            Assert.IsNotNull(rig.HeadBone, "no head bone");
            Assert.IsNotNull(rig.Animator);
            var controller = rig.Animator.runtimeAnimatorController;
            Assert.IsNotNull(controller, "no animator controller");
            var clips = controller.animationClips.Select(c => c.name).ToArray();
            foreach (var n in new[] { "Idle", "Walk", "Run", "CrouchIdle", "CrouchWalk", "Down", "Sit", "Climb", "Terminal", "Work", "Kneel", "HitFist", "HitKick", "HitHip", "HitHead", "HitSlap" })
                Assert.Contains(n, clips, $"the controller has no {n} clip");
            foreach (var c in controller.animationClips.Where(c => c.name.StartsWith("Hit")))
                Assert.IsFalse(c.isLooping, $"{c.name}: at its end it stands, not at its start again");
            Assert.IsFalse(rig.Animator.applyRootMotion, "the player controller moves the body, not the animation");
            // a humanoid on the common skeleton, the takes shared by everybody, a layer each for the legs, the upper body, the
            // head and the right hand's grip
            Assert.IsNotNull(rig.Animator.avatar, "no Avatar");
            Assert.IsTrue(rig.Animator.avatar.isValid && rig.Animator.avatar.isHuman, "not a valid humanoid Avatar");
            var layered = (UnityEditor.Animations.AnimatorController)controller;
            Assert.AreEqual(HumanLayers.Count, layered.layers.Length);
            Assert.AreEqual("Legs", layered.layers[HumanLayers.Legs].name);
            Assert.AreEqual("UpperBody", layered.layers[HumanLayers.UpperBody].name);
            Assert.AreEqual("Head", layered.layers[HumanLayers.Head].name);
            Assert.AreEqual("RightHand", layered.layers[HumanLayers.RightHand].name);
            Assert.IsTrue(layered.layers[HumanLayers.UpperBody].iKPass, "IK for the hands");
            Assert.IsFalse(layered.layers[HumanLayers.Head].iKPass, "no look-at IK: on this Avatar it bowed every head (the look turns the head after the animation)");
            Assert.IsTrue(layered.layers[HumanLayers.Head].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head));
            Assert.IsFalse(layered.layers[HumanLayers.Head].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg));
            Assert.IsNull(layered.layers[HumanLayers.Legs].avatarMask, "the base plays the whole body: masked, it put the pelvis lower than the take has it");
            Assert.IsTrue(layered.layers[HumanLayers.RightHand].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers));
            Assert.IsTrue(controller.animationClips.Any(c => c.name == "HumanGrip"), "the grip of the right hand");
            Assert.IsTrue(controller.animationClips.Any(c => c.name == "HumanCup"), "the palm cupped under a compact thing");
            Assert.IsTrue(layered.parameters.Any(p => p.name == "Cup"), "fist … cupped palm");
            Assert.IsTrue(controller.animationClips.Where(c => c.name != "HumanGrip" && c.name != "HumanCup").All(c => UnityEditor.AssetDatabase.GetAssetPath(c).EndsWith("human_base.fbx")),
                "one set of takes for everybody");
            Assert.IsNotNull(rig.Animator.GetComponent<HumanIK>(), "the IK relay beside the Animator");
            Assert.IsTrue(rig.HandR != null, "the right hand's bone");

            Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "the human is decoration: no colliders");
            var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            // (EyeDetails — headphones, glasses, a belt — is worn by some and not by others)
            // (a part of the person's own outfit is "<part>.<slot>": the wardrobe swaps it by its slot)
            // (no AccentBand on everyone: the team's armband and the scarf are gone, a lanyard and a cable coil remain)
            // (the clothes are painted in their own colours — Outfit —, none is tinted with a department's: no BodyClothes)
            foreach (var part in new[] { "AccentHead", "Sclera", "Outfit" })
                Assert.IsTrue(renderers.Any(r => WardrobeRules.PartOf(r.name) == part), $"no part {part} (PlayerLooks paints by part name)");
            var wardrobe = prefab.GetComponent<HumanWardrobe>();
            Assert.IsNotNull(wardrobe, "the wardrobe on the rig");
            foreach (var slot in new[] { "top", "bottom", "feet", "hair" })
                Assert.IsTrue(wardrobe.Own.Any(w => w.Slot == slot && w.Renderers.Length > 0 && !string.IsNullOrEmpty(w.Item)), $"the person's own {slot} is not in the wardrobe");
            // lit per pixel: every part has the person's baked maps — albedo, a normal map (not the eyes), occlusion and smoothness
            int triangles = 0;
            foreach (var r in renderers)
            {
                var m = r.sharedMaterial;
                Assert.IsNotNull(m, $"{r.name}: no material");
                if (r.enabled) triangles += r.sharedMesh.triangles.Length / 3; // (the own view's skin is drawn instead of the other)
                if (WardrobeRules.PartOf(r.name) == "Hair" || r.name.StartsWith("Brows"))     // (the brows are hairs too)
                {
                    // hair cards: the strand texture cut out by alpha, both sides, lit as hair (Stealth/Hair) by the card's
                    // second UV (across the card, light reaching it) and its tangent (along the hairs)
                    Assert.AreEqual("Stealth/Hair", m.shader.name, $"{r.name}: hair is not lit as hair");
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), $"{r.name}: no strand texture");
                    var cardUv = new System.Collections.Generic.List<Vector2>();
                    r.sharedMesh.GetUVs(1, cardUv);
                    Assert.AreEqual(r.sharedMesh.vertexCount, cardUv.Count, $"{r.name}: no card UV (across the card, depth)");
                    // (a brow's fine hairs lie flat on the skin, drawn blended: their cards are not rounded into locks)
                    if (r.name.StartsWith("Brows")) Assert.AreEqual(3000, m.renderQueue, $"{r.name}: the brow's hairs are not blended");
                    // (x is ±the card's roundness across it: locks 0.55, roots 0.30 — lit by the hairdo's smooth normals, rounder
                    // cards each caught their own highlight)
                    else Assert.IsTrue(cardUv.Any(c => c.x < -0.2f) && cardUv.Any(c => c.x > 0.2f), $"{r.name}: the card UV does not run across the card");
                    Assert.AreEqual(r.sharedMesh.vertexCount, r.sharedMesh.tangents.Length, $"{r.name}: no tangents (the sheen runs along them)");
                    continue;
                }
                Assert.IsNotNull(m.GetTexture("_BaseMap"), $"{r.name}: no baked albedo");
                Assert.IsNotNull(m.GetTexture("_MetallicGlossMap"), $"{r.name}: no baked mask (occlusion, smoothness)");
                if (r.name != "Sclera") Assert.IsNotNull(m.GetTexture("_BumpMap"), $"{r.name}: no baked normal map");
                Assert.IsTrue(r.sharedMesh.uv.Length == r.sharedMesh.vertexCount, $"{r.name}: no UVs");
                Assert.IsTrue(r.sharedMesh.tangents.Length == r.sharedMesh.vertexCount, $"{r.name}: no tangents (the normal map needs them)");
                Assert.LessOrEqual(r.quality == SkinQuality.Auto ? 4 : (int)r.quality, 4);
            }
            // (~21.5 thousand and the hair cards: the head 6500 with the eyes, nose and lips held, each hand 3000 — fingers were
            // octagons, a lip six segments —, a hairstyle's cards up to ~9 thousand)
            // (the hair is cards alone now — layers of locks over the scalp, ~21 thousand for this one, up to ~29 thousand for others — and
            // the four brows of hairs lie in the model, one shown)
            Assert.That(triangles, Is.InRange(9000, 60000), "the triangle budget of a player");
            // the four are different people on the one model: their presets differ — in height too —, the mesh is shared
            var presets = GameConfig.Load().Styles.PlayerHumans.Select(h => h.GetComponent<HumanRig>().PresetLook).ToArray();
            var heights = presets.Select(HumanLookRules.HeightScale).ToArray();
            Assert.Greater(heights.Max() - heights.Min(), 0.05f, "the tallest and the shortest differ by a few centimetres at least");
            Assert.AreEqual(presets.Length, presets.Select(HumanLookRules.Save).Distinct().Count(), "each department a person of its own");
            // the bones the takes and the head tilt need
            var bones = prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
            foreach (var bone in new[] { "hips", "spine", "chest", "neck", "head", "upper_arm.L", "forearm.R", "hand.L", "index.1.L", "middle.3.R", "little.2.L", "thumb.1.R", "thigh.L", "shin.R", "foot.L", "toe.R" })
                Assert.Contains(bone, bones, $"no bone {bone}");
            var planted = prefab.GetComponent<HumanRig>();
            // the forearms turn at the wrist, not at the elbow: each with its three twist bones, its rest turn and its axis
            Assert.AreEqual(2, planted.Forearms.Length, "both forearms with their twist bones (forearm_twist.1…3)");
            foreach (var forearm in planted.Forearms)
            {
                Assert.AreEqual(HumanSkeleton.ForearmUntwist.Length, forearm.Twists.Length);
                Assert.IsTrue(forearm.Twists.All(t => t != null && t.parent == forearm.Bone), "the twist bones are the forearm's children");
                Assert.AreEqual(1f, forearm.Axis.magnitude, 1e-3f, "the forearm's length, in its own axes");
                Assert.IsTrue(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.bones.Contains(forearm.Twists[0])), "skin on the twist bones");
            }
            // the shoulder's skin goes half of the arm's way: each upper arm with its helper bone beside it
            Assert.AreEqual(2, planted.ArmRoots.Length, "both upper arms with their helper bones (upper_arm_half)");
            foreach (var root in planted.ArmRoots)
            {
                Assert.AreEqual(root.Bone.parent, root.Half.parent, "the helper is the collar bone's child, beside the upper arm");
                Assert.Less(Quaternion.Angle(root.Rest, root.HalfRest), 1f, "it lies as the upper arm does at rest");
                Assert.IsTrue(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.bones.Contains(root.Half)), "skin on the helper bone");
            }
            Assert.IsTrue(planted.Hips != null && planted.FootL != null && planted.FootR != null, "the bones that plant the feet");
            Assert.That(planted.AnkleHeight, Is.InRange(0.03f, 0.16f), "the ankle's height over the sole");
            Assert.IsTrue(planted.ToeL != null && planted.ToeR != null, "the balls of the feet: a heel up does not sink the toes");
            Assert.IsNotNull(planted.Chest, "the chest the hands on a wheel and a dial are counted from");
            Assert.That(planted.ChestStanding.y, Is.InRange(1.05f, 1.45f), "the standing chest's height, in the model's own size");
            Assert.Less(Mathf.Abs(planted.ChestStanding.x), 0.03f);
            Assert.That(planted.BallHeight, Is.InRange(0.005f, 0.05f), "the ball's height over the sole");
            Assert.Less(planted.BallHeight, planted.AnkleHeight);
            var walking = planted.Animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            Assert.IsTrue(walking.parameters.Any(p => p.name == "Stride" && Mathf.Approximately(p.defaultFloat, 1f)), "the steps' rate, 1 until the rig sets it");

            // a real adult, standing on the floor, facing +Z
            var go = Object.Instantiate(prefab);
            try
            {
                // standing: the Animator itself plays the Idle state through the humanoid Avatar (the retargeting is what is
                // checked: a wrong T-pose in the Avatar's description twists the arms out or up)
                var animator = go.GetComponent<HumanRig>().Animator;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // (no camera sees it here: culled, it kept the rest pose)
                animator.Rebind();
                animator.Update(0f);
                animator.Update(0.5f);
                Transform B(string n) => go.GetComponentsInChildren<Transform>().First(t => t.name == n);
                foreach (var side in new[] { "L", "R" })
                {
                    Assert.Less(B("hand." + side).position.y, B("upper_arm." + side).position.y - 0.35f, $"{side}: the arm hangs down in the idle");
                    Assert.Less(Mathf.Abs(B("hand." + side).position.x - B("hips").position.x), 0.5f, $"{side}: the hand by the thigh, not out to the side");
                }
                Assert.That(B("hips").position.y, Is.InRange(0.8f, 1.15f), "the hips at a standing person's height");
                Assert.Greater(B("head").position.y, B("chest").position.y + 0.2f, "the head over the chest");
                // the posed geometry in world space (skinned bounds are not updated in edit mode)
                Bounds Baked(SkinnedMeshRenderer r)
                {
                    var m = new Mesh();
                    r.BakeMesh(m, true);
                    var pts = m.vertices.Select(v => r.transform.TransformPoint(v)).ToArray();
                    Object.DestroyImmediate(m);
                    var bb = new Bounds(pts[0], Vector3.zero);
                    foreach (var p in pts) bb.Encapsulate(p);
                    return bb;
                }
                var parts = go.GetComponentsInChildren<SkinnedMeshRenderer>();
                var b = parts.Select(Baked).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                Assert.That(b.size.y, Is.InRange(1.6f, 1.9f), "height");
                Assert.That(b.min.y, Is.InRange(-0.05f, 0.05f), "feet on the floor");
                Assert.That(b.size.x, Is.LessThan(0.9f), "lying on its side?");
                var head = go.GetComponentsInChildren<Transform>().First(t => t.name == "head");
                var eyes = Baked(parts.First(r => r.name == "Sclera"));
                Assert.Greater(eyes.center.z, head.position.z, "the face looks forward (+Z)");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
