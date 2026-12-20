using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The vacuum casts a half of its fan only for a player in its sheet: nobody it would have caught is left out.</summary>
    public class FanSheetTests
    {
        [Test]
        public void WhoeverTheFanTouchesStandsInItsSheetOnThatSide()
        {
            const float reach = 1.6f, span = 2.7f;
            var apex = new Vector3(3f, span, -2f);
            var full = new Vector2[ScanLine.FanRays];
            for (int i = 0; i < full.Length; i++) full[i] = ScanLine.FanRay(i, full.Length, reach, span, out float length) * length;
            var none = new Vector2[0];
            int touched = 0;
            for (float yaw = 0f; yaw < 360f; yaw += 35f)
            {
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                for (float x = -2.5f; x <= 2.5f; x += 0.11f)
                    for (float z = -2.5f; z <= 2.5f; z += 0.11f)
                    {
                        var feet = new Vector3(apex.x + x, 0f, apex.z + z);
                        bool touches = ScanLine.FanTouches(apex, dir, full, full, feet, 1.8f);
                        bool near = ScanLine.InFanSheet(apex, dir, reach, feet, out bool ahead);
                        if (!touches) continue;
                        touched++;
                        Assert.IsTrue(near, $"yaw {yaw}, {x:0.00} {z:0.00}: caught, though not in the sheet");
                        Assert.IsTrue(ScanLine.FanTouches(apex, dir, ahead ? full : none, ahead ? none : full, feet, 1.8f), "the other half is what caught them");
                    }
            }
            Assert.Greater(touched, 100);
        }
    }
}
