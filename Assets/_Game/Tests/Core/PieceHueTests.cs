using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Each piece of furniture's own shade (<see cref="PieceHue"/>) and how it rides in a merged vertex.</summary>
    public class PieceHueTests
    {
        [Test]
        public void APieceKeepsItsShadeAndShadesSpreadOverTheRange()
        {
            int low = 0, high = 0;
            for (int i = 0; i < 400; i++)
            {
                var at = new Vector3(i * 0.73f, (i % 3) * 3.2f, i * 1.37f % 40f);
                float h = PieceHue.Of(at);
                Assert.AreEqual(h, PieceHue.Of(at));
                Assert.That(h, Is.InRange(-1f, 1f));
                if (h < -0.5f) low++;
                if (h > 0.5f) high++;
            }
            Assert.Greater(low, 60); Assert.Greater(high, 60);
        }

        [Test]
        public void TheShadeComesBackFromTheVertexAndTheMapsSignStaysReadable()
        {
            foreach (float sign in new[] { 0f, 2f, -2f })
                foreach (float hue in new[] { -1f, -0.3f, 0.5f, 1f })
                {
                    float y = PieceHue.Encode(sign, hue);
                    Assert.AreEqual(hue, PieceHue.Decode(y), 0.01f, $"sign {sign}, shade {hue}");
                    if (sign != 0f)
                    {
                        Assert.Less(Mathf.Abs(Mathf.Abs(y) - 2f), 0.25f, "still names the maps (SurfaceForward: |y| within 0.25 of 2)");
                        Assert.AreEqual(Mathf.Sign(sign), Mathf.Sign(y), "the mirror's sign kept");
                    }
                    else Assert.Less(Mathf.Abs(y), 1.5f, "a part without maps does not name any");
                }
            Assert.AreEqual(2f, PieceHue.Encode(2f, 0f), "no shade: the vertex as before");
            Assert.AreEqual(0f, PieceHue.Decode(1f), "a stream of ones reads as none");
            Assert.AreEqual(0f, PieceHue.Decode(0f));
        }
    }
}
