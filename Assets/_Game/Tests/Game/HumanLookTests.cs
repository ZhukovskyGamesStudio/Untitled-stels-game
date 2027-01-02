using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The character editor: its rules (pure), the one model's shapes and the departments' presets.</summary>
    public class HumanLookTests
    {
        static StyleConfig Styles => GameConfig.Load().Styles;

        [Test]
        public void TheDefaultIsTheDepartmentsPerson()
        {
            var look = default(HumanLook);
            Assert.IsFalse(look.Custom);
            foreach (var shape in new[] { "sex", "sex_face", "waist+", "waist-", "nose_len+", "jaw_w-" })
                Assert.AreEqual(0f, HumanLookRules.ShapeWeight(look, shape), shape);
            Assert.AreEqual(1f, HumanLookRules.HeightScale(look));
            var preset = HumanLookRules.Set(default, HumanLookRules.Index("jaw_w"), 0.5f);
            Assert.AreEqual(0.5f, HumanLookRules.Get(HumanLookRules.Resolve(look, preset), HumanLookRules.Index("jaw_w")), 0.01f, "untouched: the preset");
            Assert.AreEqual(default(HumanLook), HumanLookRules.Load("garbage"), "an unreadable save: the preset");
        }

        [Test]
        public void TheLookGoesOverTheWireAndIntoTheSaveWhole()
        {
            var look = default(HumanLook);
            for (int i = 0; i < HumanLookRules.Params.Length; i++) look = HumanLookRules.Set(look, i, i == 0 ? 0.7f : (i % 5 - 2) / 2f);
            look.Hair = 3;
            look.HairTone = 5;
            string saved = HumanLookRules.Save(look);
            Assert.LessOrEqual(saved.Length, 125, "fits the wire's FixedString128Bytes");
            var back = HumanLookRules.Load(saved);
            Assert.IsTrue(back.Custom);
            Assert.AreEqual(3, back.Hair);
            Assert.AreEqual(5, back.HairTone);
            for (int i = 0; i < HumanLookRules.Params.Length; i++)
                Assert.AreEqual(HumanLookRules.Get(look, i), HumanLookRules.Get(back, i), 0.01f, HumanLookRules.Params[i]);
            Assert.AreEqual(1f, HumanLookRules.Get(HumanLookRules.Set(look, 2, 5f), 2), "a slider stops at its end");
            Assert.AreEqual(0f, HumanLookRules.Get(HumanLookRules.Set(look, HumanLookRules.Sex, -1f), HumanLookRules.Sex), "the form runs 0 … 1");
        }

        [Test]
        public void ASliderDrivesItsTwoShapes()
        {
            var look = HumanLookRules.Set(default, HumanLookRules.Index("waist"), 0.6f);
            Assert.AreEqual(0.6f, HumanLookRules.ShapeWeight(look, "waist+"), 0.01f);
            Assert.AreEqual(0f, HumanLookRules.ShapeWeight(look, "waist-"));
            look = HumanLookRules.Set(look, HumanLookRules.Index("nose_w"), -0.4f);
            Assert.AreEqual(0.4f, HumanLookRules.ShapeWeight(look, "nose_w-"), 0.01f);
            Assert.AreEqual(1f, HumanLookRules.ShapeWeight(look, "under_torch", "torch"), "drawn in under what is worn");
            Assert.AreEqual(0f, HumanLookRules.ShapeWeight(look, "under_torch", "headphones"), "and under nothing else");
            Assert.AreEqual(0f, HumanLookRules.ShapeWeight(look, "under_torch"));
            Assert.AreEqual(1f, HumanLookRules.ShapeWeight(HumanLookRules.Set(default, HumanLookRules.Sex, 1f), "sex"), 0.01f);
            Assert.AreEqual(1f, HumanLookRules.ShapeWeight(HumanLookRules.Set(default, HumanLookRules.SexFace, 1f), "sex_face"), 0.01f);
            Assert.AreEqual(1f + HumanLookRules.HeightRange, HumanLookRules.HeightScale(HumanLookRules.Set(default, HumanLookRules.Height, 1f)), 1e-3f);
            Assert.AreEqual(HumanLookRules.EditorSliders.Length, HumanLookRules.EditorKeys.Length, "a name for every slider shown");
            foreach (var key in HumanLookRules.EditorKeys.Concat(new[] { "look.man", "look.woman", "look.ready_face" })) Assert.IsTrue(Loc.Has(key), key);
        }

        [Test]
        public void TheDiceMakeSomeoneWithinTheSliders()
        {
            var rng = new System.Random(5);
            for (int n = 0; n < 50; n++)
            {
                var look = HumanLookRules.Random(() => (float)rng.NextDouble());
                Assert.IsTrue(look.Custom);
                Assert.That(look.Hair, Is.InRange(1, HumanLookRules.HairStyles.Length));
                for (int i = 0; i < HumanLookRules.Params.Length; i++)
                {
                    var (min, max) = HumanLookRules.Range(i);
                    Assert.That(HumanLookRules.Get(look, i), Is.InRange(min, max), HumanLookRules.Params[i]);
                }
            }
        }

        [Test]
        public void TheDiceMakeMenAndWomenThatLookIt()
        {
            var rng = new System.Random(11);
            int women = 0, rolls = 0;
            for (int n = 0; n < 200; n++)
            {
                rolls = 0;
                var look = HumanLookRules.Random(() => { rolls++; return (float)rng.NextDouble(); });
                bool woman = HumanLookRules.Get(look, HumanLookRules.Sex) > 0.5f;
                women += woman ? 1 : 0;
                Assert.AreEqual(woman, HumanFaces.IsWoman(look), "the face goes with the body");
                Assert.IsTrue(HumanFaces.Of(woman).Any(f => f.Brow == look.Brow), "brows of the form's own");
                if (woman) Assert.AreEqual("", HumanLookRules.WornIn(look, HumanLookRules.Beard, null), "no beard on a woman");
            }
            Assert.That(women, Is.InRange(70, 130));
            // (who rolls people goes on with the same stream after them: a roll more would move everything behind)
            int threes = HumanLookRules.FirstPaint - 1, paints = 4;
            Assert.AreEqual(1 + 3 * threes + 2 * paints + 4 + HumanLookRules.WearSlots.Length, rolls);
        }

        [Test]
        public void AReadyFaceIsPutOnAndLeavesTheRest([Values(false, true)] bool woman)
        {
            var faces = HumanFaces.Of(woman);
            Assert.GreaterOrEqual(faces.Count, 5);
            CollectionAssert.AllItemsAreUnique(faces.Select(f => f.Name));
            var look = HumanLookRules.Set(HumanLookRules.Set(default, HumanLookRules.Index("waist"), 0.6f), HumanLookRules.Index("freckles"), 0.4f);
            look.Hair = 7;
            look.HairTone = 3;
            look = HumanFaces.Make(look, woman);
            byte hair = look.Hair;
            for (int i = 0; i < faces.Count; i++)
            {
                var put = HumanFaces.Put(look, faces[i]);
                Assert.That(faces[i].Brow, Is.InRange(1, HumanLookRules.BrowStyles.Length), faces[i].Name);
                Assert.That(faces[i].Hair, Is.InRange(1, HumanLookRules.HairStyles.Length), faces[i].Name);
                Assert.AreEqual(woman, HumanFaces.IsWoman(put), faces[i].Name);
                Assert.AreEqual(i, HumanFaces.Nearest(put), "each is itself: " + faces[i].Name);
                Assert.AreEqual((i + 1) % faces.Count, HumanFaces.Nearest(HumanFaces.Step(put, 1)), "the arrow goes to the next");
                Assert.AreEqual(put, HumanFaces.Step(HumanFaces.Step(put, 1), -1), "and back");
                Assert.AreEqual(0.6f, HumanLookRules.Get(put, HumanLookRules.Index("waist")), 0.01f, "the build stays");
                Assert.AreEqual(0.4f, HumanLookRules.Get(put, HumanLookRules.Index("freckles")), 0.01f, "the freckles stay");
                Assert.AreEqual(hair, put.Hair, "the hair stays");
                Assert.AreEqual(3, put.HairTone);
            }
        }

        [Test]
        public void ManAndWomanMakeThePersonOneAndTheOther()
        {
            var bearded = HumanLookRules.Set(new HumanLook { Hair = 1, Brow = 1, Wear = new byte[] { 2, 4, 3, 1, 2, 3 } }, HumanLookRules.Index("belly"), 0.5f);
            var her = HumanFaces.Make(bearded, true);
            Assert.AreEqual(1f, HumanLookRules.Get(her, HumanLookRules.Sex), 0.01f);
            Assert.IsTrue(HumanFaces.IsWoman(her));
            Assert.AreEqual("", HumanLookRules.WornIn(her, HumanLookRules.Beard, null), "no beard");
            Assert.AreEqual("beard", HumanLookRules.WornIn(bearded, HumanLookRules.Beard, null), "the look it was made from keeps its own");
            Assert.AreEqual("shirt", HumanLookRules.WornIn(her, 0, null), "the clothes stay");
            Assert.AreEqual(0.5f, HumanLookRules.Get(her, HumanLookRules.Index("belly")), 0.01f, "the build stays");
            var own = HumanLookRules.Set(her, HumanLookRules.Index("nose_len"), 1f);
            Assert.AreEqual(own, HumanFaces.Make(own, true), "a woman already: her face stays as it is");
            var him = HumanFaces.Make(her, false);
            Assert.AreEqual(0f, HumanLookRules.Get(him, HumanLookRules.Sex), 0.01f);
            Assert.IsFalse(HumanFaces.IsWoman(him));
        }

        /// <summary>The skin's tone is the look's: saved with it, darker all along the slider, the first tone in a save made before it.</summary>
        [Test]
        public void TheSkinsToneIsTheLooksOwn()
        {
            float last = float.MaxValue;
            for (float v = -1f; v <= 1.001f; v += 0.1f)
            {
                var look = HumanLookRules.Set(new HumanLook { Hair = 2 }, HumanLookRules.Skin, v);
                Assert.AreEqual(look, HumanLookRules.Load(HumanLookRules.Save(look)));
                var (r, g, b) = HumanLookRules.SkinTone(look);
                Assert.Less(r + g + b, last, $"darker at {v:0.0}");
                Assert.That(r > g && g > b, $"a skin's colour at {v:0.0}");
                last = r + g + b;
            }
            string saved = HumanLookRules.Save(HumanLookRules.Set(new HumanLook(), HumanLookRules.Skin, 1f));
            var old = HumanLookRules.Load(saved.Substring(0, saved.Length - 2));
            Assert.AreEqual(HumanLookRules.SkinTone(default), HumanLookRules.SkinTone(old), "a save without the slider: the tone the creator showed then");
            // the dice: every tone comes up, and a deep one never with fair hair or blue eyes
            int deep = 0, pale = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new System.Random(seed);
                var look = HumanLookRules.Random(() => (float)rng.NextDouble());
                float v = HumanLookRules.Get(look, HumanLookRules.Skin);
                if (v < -0.5f) pale++;
                if (v <= 0.5f) continue;
                deep++;
                Assert.That(look.HairTone is 1 or 2 or 7, $"seed {seed}: hair {look.HairTone}");
                Assert.That(look.EyeTone is 1 or 2, $"seed {seed}: eyes {look.EyeTone}");
            }
            Assert.Greater(deep, 25);
            Assert.Greater(pale, 25);
        }

        [Test]
        public void ASaveOfOneFormForBothGivesTheFaceTheBodys()
        {
            var her = HumanLookRules.Set(new HumanLook { Hair = 2 }, HumanLookRules.Sex, 1f);
            string saved = HumanLookRules.Save(her);
            Assert.AreEqual(0f, HumanLookRules.Get(HumanLookRules.Load(saved), HumanLookRules.SexFace), "a woman's body with a man's face, chosen so");
            string before = saved.Substring(0, saved.Length - 4);                   // (without the face's form and what came after it: made before the face had a form of its own)
            Assert.AreEqual(1f, HumanLookRules.Get(HumanLookRules.Load(before), HumanLookRules.SexFace), 0.01f, "it was one form then");
        }

        /// <summary>The game's sliders are the base's parameters, in its order (morph.py PARAMS, written to the sidecar).</summary>
        [Test]
        public void TheSlidersAreTheModelsParameters()
        {
            string json = System.IO.File.ReadAllText("Assets/_Game/Art/Models/Humans/human_base.json");
            int start = json.IndexOf("\"params\"", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "the base's sidecar lists its parameters");
            int open = json.IndexOf('[', start), close = json.IndexOf(']', start);
            var names = System.Text.RegularExpressions.Regex.Matches(json.Substring(open, close - open + 1), "\"([a-z_]+)\"")
                .Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEqual(names, HumanLookRules.Params.Skip(2).Where(p => p != "skin").ToArray(), "(the skin's tone is the game's own: a colour over the model's skin)");
        }

        /// <summary>
        /// Every department is the one model with its own preset (the four people as the sliders), carrying the shapes on
        /// its skin and its outfit; the rig puts a look on them — the shapes' weights and the height.
        /// </summary>
        [Test]
        public void EveryDepartmentIsTheModelWithItsPreset([Values(0, 1, 2, 3)] int department)
        {
            var go = Object.Instantiate(Styles.PlayerHumans[department]);
            try
            {
                var rig = go.GetComponent<HumanRig>();
                Assert.IsTrue(rig.PresetLook.Custom, "a preset");
                Assert.AreEqual(department == 1 || department == 3 ? 1f : 0f, HumanLookRules.Get(rig.PresetLook, HumanLookRules.Sex), 0.01f, "the tester and the designer are women");
                Assert.AreEqual(department == 1 || department == 3, HumanFaces.IsWoman(rig.PresetLook), "and their faces");
                Assert.AreEqual(PlayerLooks.DepartmentSkin[department], HumanLookRules.Get(rig.PresetLook, HumanLookRules.Skin), 0.01f, "its own skin's tone");
                var skin = System.Array.Find(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == "AccentHead");
                Assert.IsNotNull(skin);
                foreach (var shape in new[] { "sex", "sex_face", "jaw_w+", "jaw_w-", "nose_len+", "face_w-" })
                    Assert.GreaterOrEqual(skin.sharedMesh.GetBlendShapeIndex(shape), 0, $"the skin's shape {shape}");
                Assert.IsTrue(System.Array.Exists(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => WardrobeRules.SlotOfPart(r.name) == "top" && r.sharedMesh.GetBlendShapeIndex("waist+") >= 0),
                    "the garment follows the body");
                var look = HumanLookRules.Set(HumanLookRules.Set(rig.PresetLook, HumanLookRules.Index("jaw_w"), 1f), HumanLookRules.Height, 1f);
                rig.ApplyLook(look);
                Assert.AreEqual(100f, skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("jaw_w+")), 0.5f);
                Assert.AreEqual(0f, skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("jaw_w-")), 1e-3f);
                Assert.AreEqual(1f + HumanLookRules.HeightRange, go.transform.localScale.y, 1e-3f, "taller by the slider");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>The ends with nothing to do: these sliders only add (softness, a heavy lid, a hump).</summary>
        static readonly string[] OneWay = { "soft-", "lid-", "nose_hump-" };

        /// <summary>How near an item's spot must be to the skin or the own outfit to be held to what they do, metres.</summary>
        const float Near = 0.008f;

        /// <summary>How far such a spot may lag behind the skin's nearest point, metres. A whole face's form at once is steeper from one point to the next.</summary>
        static float Lag(string shape) => shape == "sex_face" ? 0.006f : 0.004f;

        /// <summary>
        /// Every slider of the body and the face moves the model, both ways, and whatever can be worn goes with what lies
        /// beside it: an item left behind by a slider would be drawn inside the body, or hang off it.
        /// </summary>
        [Test]
        public void EverySliderMovesTheModelAndAllItsClothesTogether()
        {
            var human = Styles.PlayerHumans[0];
            var own = human.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var skin = own.First(r => r.name == "AccentHead");
            var body = new ShapedMesh(skin.sharedMesh, Matrix4x4.identity);
            var shapes = Enumerable.Range(0, HumanLookRules.FirstPaint).Where(i => i != HumanLookRules.Height)
                .SelectMany(i => i == HumanLookRules.Sex ? new[] { "sex" } : new[] { HumanLookRules.Params[i] + "+", HumanLookRules.Params[i] + "-" }).Append("sex_face").ToArray();
            var wrong = new System.Collections.Generic.List<string>();
            var cells = body.Cells(Near);
            // (the trunk has no skin of its own under the clothes: its sliders are the outfit's)
            var outfit = own.Where(r => WardrobeRules.SlotOfPart(r.name) is "top" or "bottom").Select(r => new ShapedMesh(r.sharedMesh, Matrix4x4.identity)).ToArray();
            foreach (var shape in shapes.Except(OneWay))
            {
                float most = outfit.Append(body).Max(m => m.Of(shape)?.Max(v => v.magnitude) ?? 0f);
                if (most < 0.001f) wrong.Add($"{shape} moves the model {most * 1000f:0.00} mm");
            }
            foreach (var piece in Styles.Wardrobe.Where(p => p.Who == "base" && p.Slot != "feet"))
            foreach (var part in piece.Piece.Parts)
            {
                int head = System.Array.IndexOf(part.Bones, "head");
                int bone = head >= 0 ? head : 0;
                var bind = skin.sharedMesh.bindposes[System.Array.FindIndex(skin.bones, b => b.name == part.Bones[bone])].inverse;
                var item = new ShapedMesh(part.Renderer.sharedMesh, bind * part.Renderer.sharedMesh.bindposes[bone]);
                var pairs = item.NearestIn(body, cells, Near);
                if (pairs.Count == 0) continue;
                foreach (var shape in shapes)
                {
                    Vector3[] mine = item.Of(shape), its = body.Of(shape);
                    float worst = pairs.Max(p => ((mine != null ? item.Turn(mine[p.Item1]) : Vector3.zero) - (its != null ? its[p.Item2] : Vector3.zero)).magnitude);
                    if (worst > Lag(shape)) wrong.Add($"{piece.Item}/{part.Renderer.name} {shape}: {worst * 1000f:0.0} mm apart from the skin");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>A mesh's points and its shapes' moves, in the skin's own space.</summary>
        class ShapedMesh
        {
            readonly Mesh m_Mesh;
            readonly Matrix4x4 m_To;
            readonly Vector3[] m_At;
            readonly System.Collections.Generic.Dictionary<string, Vector3[]> m_Shapes = new();

            public ShapedMesh(Mesh mesh, Matrix4x4 to)
            {
                m_Mesh = mesh;
                m_To = to;
                m_At = mesh.vertices.Select(v => to.MultiplyPoint3x4(v)).ToArray();
            }

            public Vector3 Turn(Vector3 v) => m_To.MultiplyVector(v);

            public Vector3[] Of(string shape)
            {
                if (m_Shapes.TryGetValue(shape, out var moves)) return moves;
                int i = m_Mesh.GetBlendShapeIndex(shape);
                if (i >= 0) m_Mesh.GetBlendShapeFrameVertices(i, 0, moves = new Vector3[m_Mesh.vertexCount], null, null);
                return m_Shapes[shape] = moves;
            }

            static Vector3Int Cell(Vector3 p, float size) => Vector3Int.FloorToInt(p / size);

            public System.Collections.Generic.Dictionary<Vector3Int, int[]> Cells(float size) =>
                Enumerable.Range(0, m_At.Length).GroupBy(i => Cell(m_At[i], size)).ToDictionary(g => g.Key, g => g.ToArray());

            /// <summary>Every few points of this mesh with the nearest point of another, those nearer than <paramref name="near"/>.</summary>
            public System.Collections.Generic.List<(int, int)> NearestIn(ShapedMesh other, System.Collections.Generic.Dictionary<Vector3Int, int[]> cells, float near)
            {
                var pairs = new System.Collections.Generic.List<(int, int)>();
                for (int i = 0; i < m_At.Length; i += 7)
                {
                    var c = Cell(m_At[i], near);
                    int best = -1;
                    float least = near;
                    for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (cells.TryGetValue(c + new Vector3Int(x, y, z), out var there))
                            foreach (int j in there)
                            {
                                float d = (other.m_At[j] - m_At[i]).magnitude;
                                if (d < least) { least = d; best = j; }
                            }
                    if (best >= 0) pairs.Add((i, best));
                }
                return pairs;
            }
        }

        [Test]
        public void TheChoicesCycleRoundWithNoPresetsAmongThem()
        {
            var look = default(HumanLook);
            Assert.IsNull(HumanLookRules.HairItem(look), "an untouched look: the slot's person");
            for (int i = 0; i < HumanLookRules.HairStyles.Length; i++)
            {
                look = HumanLookRules.NextHair(look);
                Assert.AreEqual(HumanLookRules.HairStyles[i], HumanLookRules.HairItem(look));
            }
            Assert.AreEqual(HumanLookRules.HairStyles[0], HumanLookRules.HairItem(HumanLookRules.NextHair(look)), "after the last: the first, never \"own\"");
            for (int i = HumanLookRules.HairStyles.Length - 2; i >= 0; i--)
            {
                look = HumanLookRules.NextHair(look, -1);
                Assert.AreEqual(HumanLookRules.HairStyles[i], HumanLookRules.HairItem(look), "back through the list");
            }
            Assert.AreEqual(HumanLookRules.HairStyles[^1], HumanLookRules.HairItem(HumanLookRules.NextHair(look, -1)), "before the first: the last");
            Assert.AreEqual(HumanLookRules.HairStyles[^1], HumanLookRules.HairItem(HumanLookRules.NextHair(default, -1)), "back from an untouched look: the last");
            foreach (var key in HumanLookRules.HairKeys) Assert.IsTrue(Loc.Has(key), key);
            CollectionAssert.AllItemsAreUnique(HumanLookRules.HairStyles);
            var tone = look;
            for (int i = 0; i < 3 * HumanLookRules.HairColours.Length; i++)
            {
                tone = HumanLookRules.NextHairTone(tone);
                Assert.IsTrue(HumanLookRules.HairColour(tone, out _), "always one of the colours");
            }
            Assert.AreEqual(HumanLookRules.HairStyles.Length, HumanLookRules.HairKeys.Length);
            Assert.AreEqual(HumanLookRules.HairColours.Length, HumanLookRules.HairToneKeys.Length);
            Assert.AreEqual(HumanLookRules.BrowStyles.Length, HumanLookRules.BrowKeys.Length);
            Assert.AreEqual(HumanLookRules.EyeColours.Length, HumanLookRules.EyeToneKeys.Length);
            Assert.AreEqual(3, HumanLookRules.Nearest(HumanLookRules.HairColours, HumanLookRules.HairColours[2]));
        }

        [Test]
        public void TheOutfitIsAnyTopWithAnyTrousersAndHeadwear()
        {
            var template = Styles.PlayerOutfits[2].Items; // the sysadmin: vest, cargo, boots, buzz, beard, torch
            var look = new HumanLook { Person = 3 };
            Assert.AreEqual("vest", HumanLookRules.WornIn(look, 0, template), "untouched: the template person's own");
            Assert.AreEqual("torch", HumanLookRules.WornIn(look, 3, template));
            Assert.AreEqual("", HumanLookRules.WornIn(look, 4, template), "no glasses on the sysadmin");
            // every top with every pair of trousers and every headwear
            for (int top = 0; top < HumanLookRules.WearItems[0].Length; top++)
            for (int bottom = 0; bottom < HumanLookRules.WearItems[1].Length; bottom++)
            for (int hat = 0; hat < HumanLookRules.WearItems[3].Length; hat++)
            {
                var worn = look;
                worn.Wear = new byte[HumanLookRules.WearSlots.Length];
                worn.Wear[0] = (byte)(top + 1);
                worn.Wear[1] = (byte)(bottom + 1);
                worn.Wear[3] = (byte)(hat + 1);
                var outfit = HumanLookRules.Outfit(worn, template);
                Assert.Contains(HumanLookRules.WearItems[0][top], outfit);
                Assert.Contains(HumanLookRules.WearItems[1][bottom], outfit);
                Assert.AreEqual(hat == 0 ? 0 : 1, outfit.Count(i => System.Array.IndexOf(HumanLookRules.WearItems[3], i) > 0), "one hat or none");
                Assert.Contains("buzz", outfit, "the template's hair stays (the look's hairstyle goes over it)");
                Assert.Contains("boots", outfit, "an untouched slot: the template's");
            }
            // cycling a slot runs through all its items and comes round
            var cycled = HumanLookRules.FillWear(look, template);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < HumanLookRules.WearItems[1].Length; i++)
            {
                cycled = HumanLookRules.NextWear(cycled, 1, template);
                seen.Add(HumanLookRules.WornIn(cycled, 1, template));
            }
            Assert.AreEqual(HumanLookRules.WearItems[1].Length, seen.Count);
            Assert.IsTrue(cycled.Custom);
        }

        [Test]
        public void TheOutfitAndThePersonGoIntoTheSaveAndAnOldSaveStillLoads()
        {
            var look = HumanLookRules.Set(new HumanLook { Person = 4, Hair = 2 }, HumanLookRules.Index("jaw_w"), 0.5f);
            look.Wear = new byte[] { 2, 4, 3, 1, 2, 3 };
            string saved = HumanLookRules.Save(look);
            Assert.LessOrEqual(saved.Length, 125, "fits the wire's FixedString128Bytes");
            var back = HumanLookRules.Load(saved);
            Assert.AreEqual(look, back);
            Assert.AreEqual(4, back.Person);
            CollectionAssert.AreEqual(look.Wear, back.Wear);
            Assert.AreEqual(0.5f, HumanLookRules.Get(back, HumanLookRules.Index("jaw_w")), 0.01f);
            // a look saved before the outfit: flags, hair, tone, brows, eyes, then the parameters
            var old = new System.Text.StringBuilder("0103020100");
            for (int i = 0; i < HumanLookRules.Params.Length; i++) old.Append(i == HumanLookRules.Index("jaw_w") ? "40" : "00");
            var loaded = HumanLookRules.Load(old.ToString());
            Assert.IsTrue(loaded.Custom);
            Assert.AreEqual(3, loaded.Hair);
            Assert.AreEqual(0, loaded.Person, "the slot's person");
            Assert.IsNull(loaded.Wear, "the template's outfit");
            Assert.AreEqual(0.5f, HumanLookRules.Get(loaded, HumanLookRules.Index("jaw_w")), 0.01f);
        }

        [Test]
        public void ThePlayerKeepsSeveralCharacters()
        {
            var roster = new HumanRoster();
            Assert.AreEqual(-1, roster.Current);
            Assert.AreEqual(default(HumanLook), roster.CurrentLook, "none made: the slot's person");
            roster.Add(new HumanLook { Person = 1 }, "Первый");
            roster.Add(new HumanLook { Person = 2, Wear = new byte[] { 3, 1, 1, 4, 1, 1 } }, "Второй|с чертой\nи переносом");
            roster.Add(new HumanLook { Person = 4 });
            Assert.AreEqual(2, roster.Current, "a new one is open");
            roster.Step(1);
            Assert.AreEqual(0, roster.Current, "round the list");
            roster.Step(-1);
            roster.Step(-1);
            Assert.AreEqual(1, roster.Current);
            var back = HumanRoster.Load(roster.Save());
            Assert.AreEqual(3, back.Count);
            Assert.AreEqual(1, back.Current);
            Assert.AreEqual("Первый", back.Characters[0].Name);
            Assert.AreEqual(roster.Characters[1].Name, back.Characters[1].Name, "a bar in the name survives");
            Assert.AreEqual(roster.Characters[1].Look, back.Characters[1].Look);
            Assert.AreEqual("", back.Characters[2].Name);
            Assert.IsTrue(back.RemoveCurrent());
            Assert.AreEqual(0, back.Current, "the one before plays");
            Assert.IsTrue(back.RemoveCurrent());
            Assert.IsFalse(back.RemoveCurrent(), "one always stays");
            Assert.AreEqual(1, back.Count);
            Assert.AreEqual(HumanRoster.NameLength, HumanRoster.CleanName(new string('я', 40)).Length);
            Assert.AreEqual(0, HumanRoster.Load("garbage").Count);
        }

        [Test]
        public void TheHostagesVoiceIsHigherForAWomanAndDeeperForAMan()
        {
            var man = HumanLookRules.Set(default, HumanLookRules.Sex, 0f);
            var woman = HumanLookRules.Set(default, HumanLookRules.Sex, 1f);
            for (float roll = 0f; roll <= 1f; roll += 0.25f)
                Assert.Less(Audio.PeopleSounds.HostagePitch(man, roll), Audio.PeopleSounds.HostagePitch(woman, 0f), "every man's below every woman's");
            Assert.Less(Audio.PeopleSounds.HostagePitch(man, 1f), 1f, "a man's is deeper than the recording");
            Assert.Greater(Audio.PeopleSounds.HostagePitch(woman, 0f), 1.1f);
            Assert.AreNotEqual(Audio.PeopleSounds.HostagePitch(man, 0.1f), Audio.PeopleSounds.HostagePitch(man, 0.9f), "a little random");
        }

        /// <summary>Every item a player can pick is made for the one model (a piece of the wardrobe, or the model's own).</summary>
        [Test]
        public void EveryItemToPickIsInTheWardrobe()
        {
            var go = Object.Instantiate(Styles.PlayerHumans[0]);
            try
            {
                var wardrobe = go.GetComponent<HumanWardrobe>();
                foreach (var items in HumanLookRules.WearItems)
                foreach (var item in items)
                {
                    if (item.Length == 0) continue;
                    bool made = System.Array.Exists(wardrobe.Own, w => w.Item == item) || Styles.Wardrobe.Any(p => p != null && p.Who == wardrobe.Who && p.Item == item);
                    Assert.IsTrue(made, item);
                    Assert.AreNotEqual("look.i_" + item, Loc.T(HumanLookRules.WearItemKey(item)), "a name for " + item);
                }
                for (int s = 0; s < HumanLookRules.WearSlots.Length; s++)
                    Assert.AreNotEqual(HumanLookRules.WearSlotKey(s), Loc.T(HumanLookRules.WearSlotKey(s)), HumanLookRules.WearSlots[s]);
                // dressed: every slot wears its pick
                var look = new HumanLook { Wear = new byte[] { 3, 4, 2, 4, 2, 2 } };
                wardrobe.Dress(HumanLookRules.Outfit(look, Styles.PlayerOutfits[0].Items), Styles.Wardrobe);
                for (int s = 0; s < HumanLookRules.WearSlots.Length; s++)
                    Assert.AreEqual(HumanLookRules.WearItems[s][look.Wear[s] - 1], wardrobe.ItemIn(HumanLookRules.WearSlots[s]), HumanLookRules.WearSlots[s]);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>A head torch's straps lie over the whole hairstyle and draw it in: every one has that shape, set while the torch is worn and by nothing else.</summary>
        [Test]
        public void TheHeadTorchDrawsEveryHairstyleInUnderItsStraps()
        {
            string shape = HumanLookRules.Under + "torch";
            var go = Object.Instantiate(Styles.PlayerHumans[0]);
            try
            {
                var rig = go.GetComponent<HumanRig>();
                var wardrobe = go.GetComponent<HumanWardrobe>();
                WearItem Of(string item) => Styles.Wardrobe.First(p => p != null && p.Item == item);
                float Drawn(string style)
                {
                    wardrobe.WearHair(style, Styles.Wardrobe);
                    rig.ApplyLook(rig.PresetLook);
                    // (the rig's own hair stays under it, switched off, while another is worn)
                    var hair = go.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => WardrobeRules.SlotOfPart(r.name) == "hair");
                    int i = hair.sharedMesh.GetBlendShapeIndex(shape);
                    Assert.GreaterOrEqual(i, 0, style);
                    return hair.GetBlendShapeWeight(i);
                }
                foreach (var style in HumanLookRules.HairStyles)
                {
                    wardrobe.Wear(Of("torch"));
                    Assert.AreEqual(100f, Drawn(style), 1e-3f, style);
                    wardrobe.Wear(Of("headphones"));
                    Assert.AreEqual(0f, Drawn(style), 1e-3f, style);
                    wardrobe.TakeOff("head");
                    Assert.AreEqual(0f, Drawn(style), 1e-3f, style);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Every hairstyle goes onto the model; under any hat, its cut for the hat; under headphones, whole.</summary>
        [Test]
        public void EveryHairstyleGoesOnAndUnderTheBeretItsCut()
        {
            var go = Object.Instantiate(Styles.PlayerHumans[3]);
            try
            {
                var wardrobe = go.GetComponent<HumanWardrobe>();
                foreach (var style in HumanLookRules.HairStyles)
                {
                    wardrobe.WearHair(style, Styles.Wardrobe);
                    Assert.AreEqual(style, wardrobe.HairStyle, style);
                }
                wardrobe.Dress(Styles.PlayerOutfits[3].Items, Styles.Wardrobe);
                Assert.AreEqual("beret", wardrobe.ItemIn("head"), "the designer's outfit");
                foreach (var style in HumanLookRules.HairStyles)
                {
                    wardrobe.WearHair(style, Styles.Wardrobe);
                    Assert.That(wardrobe.ItemIn("hair"), Is.EqualTo(style + "@beret").Or.EqualTo(style + HumanWardrobe.AnyHat), "cut for the beret");
                    Assert.AreEqual(style, wardrobe.HairStyle, "the style under the beret");
                }
                foreach (var head in new[] { "beanie", "cap", "headphones" })
                {
                    wardrobe.Wear(Styles.Wardrobe.First(p => p != null && p.Item == head));
                    foreach (var style in HumanLookRules.HairStyles)
                    {
                        wardrobe.WearHair(style, Styles.Wardrobe);
                        Assert.AreEqual(head != "headphones", wardrobe.ItemIn("hair") != style, $"{style} under {head}: {wardrobe.ItemIn("hair")}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
