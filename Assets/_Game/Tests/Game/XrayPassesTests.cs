using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Stealth.Tests
{
    /// <summary>
    /// What is drawn through walls (<see cref="XrayPasses"/>): a look is a rendering-layer bit on its owner's renderers, the
    /// stronger look wins on a shared one, the object's own layer is never touched, and the passes are needed only while
    /// someone wears their look.
    /// </summary>
    public class XrayPassesTests
    {
        GameObject m_A, m_B;
        Renderer m_Part;

        [SetUp]
        public void Make()
        {
            m_A = new GameObject("a");
            m_B = new GameObject("b");
            m_Part = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<Renderer>();
        }

        [TearDown]
        public void Clear()
        {
            XrayPasses.Hide(m_A);
            XrayPasses.Hide(m_B);
            foreach (var go in new[] { m_A, m_B, m_Part != null ? m_Part.gameObject : null }) if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void ALookIsInUseWhileAnyOwnerWearsItAndNotAfterTheLastIsGone()
        {
            var none = new Renderer[0];
            Assert.IsFalse(XrayPasses.InUse(XrayLook.Thing), "nobody marked");
            XrayPasses.Show(m_A, XrayLook.Thing, none);
            XrayPasses.Show(m_B, XrayLook.Thing, none);
            XrayPasses.Hide(m_A);
            Assert.IsTrue(XrayPasses.InUse(XrayLook.Thing), "one owner still wears it");
            Assert.IsFalse(XrayPasses.InUse(XrayLook.Marked));
            Object.DestroyImmediate(m_B);
            Assert.IsFalse(XrayPasses.InUse(XrayLook.Thing), "the last owner was destroyed with its renderers");
        }

        [Test]
        public void ThePartShowsTheStrongestLookAndGetsItsOwnBack([Values(false, true)] bool strongFirst)
        {
            uint own = m_Part.renderingLayerMask;
            m_Part.gameObject.layer = 11;
            var parts = new[] { m_Part };
            if (strongFirst) XrayPasses.Show(m_A, XrayLook.Marked, parts);
            XrayPasses.Show(m_B, XrayLook.Thing, parts);
            if (!strongFirst) XrayPasses.Show(m_A, XrayLook.Marked, parts);
            Assert.AreEqual(own | XrayPasses.MaskOf(XrayLook.Marked), m_Part.renderingLayerMask, "one look, the stronger: two would fill it twice");
            Assert.IsTrue(XrayPasses.Shows(m_Part));
            XrayPasses.Hide(m_A);
            Assert.AreEqual(own | XrayPasses.MaskOf(XrayLook.Thing), m_Part.renderingLayerMask, "the other mark still holds");
            XrayPasses.Hide(m_B);
            Assert.AreEqual(own, m_Part.renderingLayerMask);
            Assert.AreEqual(11, m_Part.gameObject.layer, "its own layer is nobody's to change");
        }

        [Test]
        public void EveryLookHasItsFourPassesAndNoneIsLeftOnAnObjectLayer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var features = data.rendererFeatures.OfType<RenderObjects>().ToArray();
            for (var look = XrayLook.Thing; look <= XrayLook.Marked; look++)
            {
                var own = features.Where(f => f.settings.filterSettings.RenderingLayerMask.value == XrayPasses.MaskOf(look)).ToArray();
                CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, own.Select(f => f.settings.overrideMaterialPassIndex), $"{look}: in view, mask, outline, fill, in this order");
                Assert.IsTrue(own.All(f => f.settings.filterSettings.LayerMask.value == ~0 && f.settings.overrideMaterial.shader.name == "Stealth/MarkedXray"), $"{look}");
            }
            Assert.AreEqual(16, features.Count(f => f.settings.overrideMaterial != null && f.settings.overrideMaterial.shader.name == "Stealth/MarkedXray"));
        }
    }
}
