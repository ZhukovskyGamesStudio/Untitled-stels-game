using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Where a standing robot looks: at what is open, not at the wall before it.</summary>
    public class LookRulesTests
    {
        readonly List<Vector3> m_Looks = new();

        [Test]
        public void ItLooksDownTheOpenWaysAndNotAtTheWalls()
        {
            // a corridor along x, a wall right before it
            LookRules.Pick(Vector3.forward, way => Mathf.Abs(way.x) > 0.95f ? 20f : 1f, 55f, m_Looks);
            Assert.AreEqual(2, m_Looks.Count, "both ways, nothing else");
            foreach (var look in m_Looks) Assert.Greater(Mathf.Abs(look.x), 0.95f);
            Assert.Less(m_Looks[0].x * m_Looks[1].x, 0f);
        }

        [Test]
        public void InTheOpenItLooksThreeWaysApart()
        {
            LookRules.Pick(Vector3.forward, _ => 20f, 55f, m_Looks);
            Assert.AreEqual(3, m_Looks.Count);
            Assert.Less(Vector3.Angle(m_Looks[0], Vector3.forward), 1f, "first where it faces");
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < i; j++) Assert.GreaterOrEqual(Vector3.Angle(m_Looks[i], m_Looks[j]), 54.9f);
        }

        [Test]
        public void WalledInItHasOneLook()
        {
            LookRules.Pick(Vector3.forward, _ => 1f, 55f, m_Looks);
            Assert.AreEqual(1, m_Looks.Count);
            Assert.AreEqual(m_Looks[0], LookRules.At(m_Looks, 9f, 3f));
        }

        [Test]
        public void AShortPauseHasFewerLooks()
        {
            LookRules.Pick(Vector3.forward, _ => 20f, 55f, m_Looks);
            Assert.AreEqual(m_Looks[0], LookRules.At(m_Looks, 1.9f, 2f));
            Assert.AreEqual(m_Looks[2], LookRules.At(m_Looks, 4.9f, 5f));
        }
    }
}
