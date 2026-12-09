using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The see-through passes run only while someone has renderers on their layer (<see cref="XrayPasses"/>): a layer is in
    /// use from the first owner's mark to the last one's unmark, and an owner destroyed while marked stops counting.
    /// </summary>
    public class XrayPassesTests
    {
        [Test]
        public void ALayerIsInUseWhileAnyOwnerHasItAndNotAfterTheLastIsGone()
        {
            int layer = MarkedThings.XrayLayer;
            var a = new GameObject("a");
            var b = new GameObject("b");
            try
            {
                Assert.IsFalse(XrayPasses.InUse(layer), "nobody marked");
                XrayPasses.Use(a, layer, true);
                XrayPasses.Use(b, layer, true);
                XrayPasses.Use(a, layer, false);
                Assert.IsTrue(XrayPasses.InUse(layer), "one owner still has it");
                Object.DestroyImmediate(b);
                Assert.IsFalse(XrayPasses.InUse(layer), "the last owner was destroyed with its renderers");
                XrayPasses.Use(a, 3, true);
                Assert.IsFalse(XrayPasses.InUse(3), "a layer without see-through passes is not tracked");
            }
            finally
            {
                if (a != null) { XrayPasses.Use(a, layer, false); Object.DestroyImmediate(a); }
                if (b != null) Object.DestroyImmediate(b);
            }
        }
    }
}
