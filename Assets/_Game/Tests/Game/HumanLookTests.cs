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
