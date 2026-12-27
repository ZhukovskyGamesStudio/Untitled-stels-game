using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What a pane mirrors of its room (<see cref="GlassMarch"/>).</summary>
    public class GlassMarchTests
    {
        static readonly Bounds Room = new(new Vector3(3f, 1.4f, 2.5f), new Vector3(6f, 2.8f, 5f));
        static readonly Bounds Bed = new(new Vector3(3f, 0.4f, 0.8f), new Vector3(1f, 0.8f, 1.4f));
        static readonly Vector3 Eye = new(3f, 1.5f, 2.5f);

        static float Hit(Vector3 from, Vector3 way)
        {
            float t = GlassMarch.Exit(from, way, Room.min, Room.max);
            return Bed.IntersectRay(new Ray(from, way), out float d) && d > 0f && d < t ? d : t;
        }

        static float Depth(Vector3 way) => Hit(Eye, way);

        [Test]
        public void ThePictureIsReadWhereTheRayMeetsTheRoom()
        {
            int met = 0, right = 0;
            var from = new Vector3(5.95f, 1.2f, 2f); // (a glass door in the +x wall)
            for (int a = -60; a <= 60; a += 4)
                for (int b = -40; b <= 30; b += 5)
                {
                    var way = (Quaternion.AngleAxis(a, Vector3.up) * Quaternion.AngleAxis(b, Vector3.back) * Vector3.left).normalized;
                    var truth = from + way * Hit(from, way);
                    var to = truth - Eye;
                    if (Depth(to.normalized) < to.magnitude - 0.05f) continue; // (the eye never saw it)
                    met++;
                    var at = GlassMarch.Meet(Depth, Eye, from, way, GlassMarch.Exit(from, way, Room.min, Room.max), out bool hidden);
                    if (!hidden && Vector3.Angle(at, to) < 3f) right++;
                }
            Assert.Greater(met, 200);
            Assert.Greater(right, met * 0.95f, $"{right} of {met} rays read the picture where they meet the room");
        }

        [Test]
        public void TheBedIsNotReadOffTheWallBehindIt()
        {
            var from = new Vector3(5.95f, 1.2f, 0.8f);
            var way = (new Vector3(3f, Bed.max.y, 0.8f) - from).normalized; // (its top: the side towards the glass is out of the eye's sight)
            float exit = GlassMarch.Exit(from, way, Room.min, Room.max);
            var at = GlassMarch.Meet(Depth, Eye, from, way, exit, out _);
            var bed = from + way * Hit(from, way) - Eye;
            Assert.Less(Vector3.Angle(at, bed), 3f);
            Assert.Greater(Vector3.Angle(from + way * exit - Eye, bed), 10f, "the walls' box alone puts it elsewhere");
        }

        [Test]
        public void ALampsImageHoldsItsWholeLightHoweverSmall()
        {
            // (the shares of all the pixels across a face come to the face's own width, a pixel finer or wider than it)
            foreach (float width in new[] { 0.02f, 0.25f, 2f })
            {
                float sum = 0f;
                for (float d = -3f; d < 3f; d += 0.001f) sum += GlassMarch.Cover(d, 0.3f, width) * 0.001f;
                Assert.AreEqual(0.6f, sum, 0.01f, $"a pixel of {width} m");
            }
            Assert.AreEqual(1f, GlassMarch.Cover(0.1f, 0.3f, 0.02f), 1e-4f);
            Assert.AreEqual(0f, GlassMarch.Cover(0.4f, 0.3f, 0.02f), 1e-4f);
        }

        [Test]
        public void ALampsFaceIsAsBrightAsTheLightItGives()
        {
            // the face summed in small pieces as the light on a floor two metres under it, against the lamp's own light there
            const float hx = 0.3f, hz = 0.6f, down = 2f, light = 5f;
            float face = GlassMarch.Radiance(light, hx, hz), sum = 0f;
            const int n = 60;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < n; k++)
                {
                    float x = ((i + 0.5f) / n * 2f - 1f) * hx, z = ((k + 0.5f) / n * 2f - 1f) * hz, d2 = x * x + z * z + down * down;
                    sum += face / Mathf.PI * (down * down / d2) / d2 * (4f * hx * hz / (n * n));
                }
            Assert.AreEqual(light / (down * down), sum, light / (down * down) * 0.1f); // (a wide face gives a little less than a point of its light)
        }

        [Test]
        public void TheShaderWalksTheSame()
        {
            string glass = System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/Glass.hlsl");
            StringAssert.Contains($"#define GLASS_STEPS {GlassMarch.Steps}", glass);
            StringAssert.Contains($"#define GLASS_HALVINGS {GlassMarch.Halvings}", glass);
            StringAssert.Contains(System.FormattableString.Invariant($"#define GLASS_THICK {GlassMarch.Thick}"), glass);
            StringAssert.Contains(System.FormattableString.Invariant($"#define GLASS_THICK_SHARE {GlassMarch.ThickShare}"), glass);
        }
    }
}
