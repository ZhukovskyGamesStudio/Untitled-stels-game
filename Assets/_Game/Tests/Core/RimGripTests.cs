using NUnit.Framework;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The rim of a steering wheel as the fingers close on it (<see cref="RimGrip"/>).</summary>
    public class RimGripTests
    {
        static readonly RimGrip s_Rim = new(Vector3.zero, Vector3.back, 0.18f, new Vector2(0.015f, 0.018f));

        [Test]
        public void TheDistanceIsTakenFromTheRimsSurface()
        {
            Assert.AreEqual(0f, s_Rim.Off(new Vector3(0.195f, 0f, 0f)), 1e-4f, "its outer edge");
            Assert.AreEqual(0f, s_Rim.Off(new Vector3(0f, 0.18f, -0.018f)), 1e-4f, "its face");
            Assert.Less(s_Rim.Off(new Vector3(0.18f, 0f, 0f)), -0.01f, "its core");
            Assert.Greater(s_Rim.Off(Vector3.zero), 0.1f, "the hub");
            Assert.Greater(Vector3.Dot(s_Rim.Out(new Vector3(0.2f, 0f, 0f)), Vector3.right), 0.99f, "out of the outer edge");
        }

        [Test]
        public void AFingerClosesRoundTheRimWithoutGoingIn()
        {
            // over the outer edge, pointing ahead: it has to curl back to the hub
            var chain = new[] { new Vector3(0.208f, 0f, -0.03f), new Vector3(0.208f, 0f, 0.015f), new Vector3(0.208f, 0f, 0.04f), new Vector3(0.208f, 0f, 0.06f) };
            var bends = new float[3];
            s_Rim.Close(chain, Vector3.down, new[] { 95f, 105f, 70f }, 0.009f, bends);
            Assert.Greater(bends[0] + bends[1] + bends[2], 90f, "it curled");
            Assert.Less(chain[3].x, 0.195f, "its tip came round to the far side");
            for (int j = 0; j < 3; j++)
                for (int i = 1; i <= 5; i++)
                    Assert.Greater(s_Rim.Off(Vector3.Lerp(chain[j], chain[j + 1], i / 5f)), 0.0085f, $"bone {j}");
        }

        [Test]
        public void AThumbInTheRimIsLiftedOut()
        {
            var chain = new[] { new Vector3(0.2f, 0f, -0.06f), new Vector3(0.19f, 0.02f, -0.03f), new Vector3(0.18f, 0.04f, -0.02f), new Vector3(0.175f, 0.06f, -0.02f) };
            for (int round = 0; round < 8; round++)
            {
                var q = s_Rim.Lift(chain, 0.012f);
                for (int k = 1; k < 4; k++) chain[k] = chain[0] + q * (chain[k] - chain[0]);
            }
            for (int j = 0; j < 3; j++)
                for (int i = 1; i <= 5; i++)
                    Assert.Greater(s_Rim.Off(Vector3.Lerp(chain[j], chain[j + 1], i / 5f)), 0.0105f, $"bone {j}");
            Assert.AreEqual(Quaternion.identity, s_Rim.Lift(new[] { Vector3.zero, Vector3.up * 0.01f, Vector3.up * 0.02f, Vector3.up * 0.03f }, 0.012f), "clear of it: left as it is");
        }
    }
}
