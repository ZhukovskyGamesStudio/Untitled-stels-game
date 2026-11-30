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
        static StyleConfig Styles => Resources.Load<GameConfig>(GameConfig.ResourcePath).Styles;

        [Test]
        public void TheDefaultIsTheDepartmentsPerson()
        {
            var look = default(HumanLook);
            Assert.IsFalse(look.Custom);
            foreach (var shape in new[] { "sex", "waist+", "waist-", "nose_len+", "jaw_w-" })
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
            Assert.AreEqual(1f, HumanLookRules.ShapeWeight(HumanLookRules.Set(default, HumanLookRules.Sex, 1f), "sex"), 0.01f);
            Assert.AreEqual(1f + HumanLookRules.HeightRange, HumanLookRules.HeightScale(HumanLookRules.Set(default, HumanLookRules.Height, 1f)), 1e-3f);
            Assert.AreEqual(HumanLookRules.EditorSliders.Length, HumanLookRules.EditorKeys.Length, "a name for every slider shown");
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
            CollectionAssert.AreEqual(names, HumanLookRules.Params.Skip(2).ToArray());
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
                var skin = System.Array.Find(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name == "AccentHead");
                Assert.IsNotNull(skin);
                foreach (var shape in new[] { "sex", "jaw_w+", "jaw_w-", "nose_len+", "face_w-" })
                    Assert.GreaterOrEqual(skin.sharedMesh.GetBlendShapeIndex(shape), 0, $"the skin's shape {shape}");
                Assert.IsTrue(System.Array.Exists(go.GetComponentsInChildren<SkinnedMeshRenderer>(true), r => r.name.StartsWith("BodyClothes") && r.sharedMesh.GetBlendShapeIndex("waist+") >= 0),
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

        [Test]
        public void TheHairCyclesThroughTheStylesAndBackToThePresets()
        {
            var look = default(HumanLook);
            Assert.IsNull(HumanLookRules.HairItem(look));
            for (int i = 0; i < HumanLookRules.HairStyles.Length; i++)
            {
                look = HumanLookRules.NextHair(look);
                Assert.AreEqual(HumanLookRules.HairStyles[i], HumanLookRules.HairItem(look));
            }
            Assert.IsNull(HumanLookRules.HairItem(HumanLookRules.NextHair(look)), "after the last: the preset's again");
            Assert.AreEqual(HumanLookRules.HairStyles.Length + 1, HumanLookRules.HairKeys.Length);
            Assert.AreEqual(HumanLookRules.HairColours.Length + 1, HumanLookRules.HairToneKeys.Length);
        }

        /// <summary>Every hairstyle goes onto the model; under the designer's beret, its cut for the beret.</summary>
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
                    Assert.AreEqual(style + "@beret", wardrobe.ItemIn("hair"), "cut for the beret");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
