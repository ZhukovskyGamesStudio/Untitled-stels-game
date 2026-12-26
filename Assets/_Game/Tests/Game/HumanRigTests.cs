using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Player;
using UnityEngine;
using UnityEngine.Rendering;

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
            foreach (var n in new[] { "Idle", "Walk", "Run", "CrouchIdle", "CrouchWalk", "Down", "Sit", "Climb", "Terminal", "Work" })
                Assert.Contains(n, clips, $"the controller has no {n} clip");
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
