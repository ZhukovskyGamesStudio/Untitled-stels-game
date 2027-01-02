using NUnit.Framework;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How a person takes a thing of himself: what each way of holding costs the arm, and where the hand is for it.</summary>
    public class HoldRulesTests
    {
        static readonly HoldWish s_Torch = HoldRules.Of(GripKind.Wrap, true);

        static float Torch(float bend, float side, float twist, float elbowOut, float off) => HoldRules.Cost(new WristStrain(bend, side, twist), elbowOut, off, s_Torch);

        [Test]
        public void AHandshakeOnATorchIsCheaperThanAPalmTurnedDownOverIt()
        {
            // (both point the torch well enough; the second is what the first hold inside a wrist's limits used to give)
            float handshake = Torch(8f, -18f, 20f, 5f, 10f), palmDown = Torch(2f, -23f, 57f, 45f, 0f);
            Assert.Less(handshake, palmDown);
            Assert.Less(new WristStrain(2f, -23f, 57f).Worst, 1f, "(a wrist can bear the palm turned down: that alone does not rule it out)");
        }

        [Test]
        public void EveryWayOffEaseCostsAndEaseItselfCostsNothing()
        {
            foreach (GripKind kind in System.Enum.GetValues(typeof(GripKind)))
                foreach (var (ahead, face) in new[] { (false, false), (true, false), (false, true) })
                {
                    var wish = HoldRules.Of(kind, ahead, face);
                    float At(float bend, float side, float twist, float elbowOut, float off) => HoldRules.Cost(new WristStrain(bend, side, twist), elbowOut, off, wish);
                    float ease = At(0f, -6f, wish.Twist, 0f, 0f);
                    Assert.AreEqual(0f, ease, 1e-4f, $"{kind}: the arm at ease, the thing as it should show");
                    foreach (float way in new[] { -25f, 25f })
                    {
                        Assert.Greater(At(way, -6f, wish.Twist, 0f, 0f), 0.5f, $"{kind}: the wrist bent");
                        Assert.Greater(At(0f, -6f + way, wish.Twist, 0f, 0f), 0.5f, $"{kind}: the wrist tipped");
                        Assert.Greater(At(0f, -6f, wish.Twist + way, 0f, 0f), 0.2f, $"{kind}: the forearm twisted");
                    }
                    Assert.Greater(At(0f, -6f, wish.Twist, 50f, 0f), 0.5f, $"{kind}: the elbow lifted out");
                    Assert.Greater(At(0f, -6f, wish.Twist, 0f, 40f), 0.5f, $"{kind}: the thing turned away");
                }
        }

        [Test]
        public void WhatEachHandWishesForIsWithinItsWrist()
        {
            foreach (GripKind kind in System.Enum.GetValues(typeof(GripKind)))
                foreach (var (ahead, face) in new[] { (false, false), (true, false), (false, true) })
                {
                    var wish = HoldRules.Of(kind, ahead, face);
                    Assert.Less(new WristStrain(0f, 0f, wish.Twist).Worst, 0.7f, $"{kind}");
                    // in the picture, which ends 37.5° down: the wrist at its very edge was too low (the user)
                    Assert.Greater(wish.Wrist.y / wish.Wrist.z, -Mathf.Tan(31f * Mathf.Deg2Rad), $"{kind}: the hand is at the picture's edge");
                }
            Assert.Less(HoldRules.Of(GripKind.Wrap, false, true).Twist, -20f, "a face to read: the palm half up");
        }

        [Test]
        public void AnElbowHangsUnderItsArmOrIsOutByTheAngleItIsSwung()
        {
            Vector3 shoulder = Vector3.zero, wrist = new(0f, 0f, 0.4f);
            Assert.AreEqual(0f, HoldRules.ElbowOut(shoulder, new Vector3(0f, -0.2f, 0.2f), wrist, Vector3.up), 0.1f, "under it");
            Assert.AreEqual(90f, HoldRules.ElbowOut(shoulder, new Vector3(0.2f, 0f, 0.2f), wrist, Vector3.up), 0.1f, "straight out to the side");
            Assert.AreEqual(45f, HoldRules.ElbowOut(shoulder, new Vector3(-0.2f, -0.2f, 0.2f), wrist, Vector3.up), 0.1f, "half way, the other side");
            Assert.AreEqual(0f, HoldRules.ElbowOut(shoulder, new Vector3(0f, 0f, 0.2f), wrist, Vector3.up), 0.1f, "a straight arm has none");
        }

        [Test]
        public void OnlyTheLongToolsPointAhead()
        {
            foreach (int shape in new[] { ItemCatalog.Flashlight, ItemCatalog.Screwdriver, ItemCatalog.ProScrewdriver, ItemCatalog.Finder })
                Assert.IsTrue(ItemCatalog.PointsAhead(shape), ItemCatalog.Shapes[shape].Id);
            foreach (int shape in new[] { ItemCatalog.Hammer, ItemCatalog.Coffee, ItemCatalog.Keyboard, ItemCatalog.Battery, ItemCatalog.ChessDetector })
                Assert.IsFalse(ItemCatalog.PointsAhead(shape), ItemCatalog.Shapes[shape].Id);
        }
    }
}
