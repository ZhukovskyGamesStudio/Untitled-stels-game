using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The look from the eyes of whoever sits at a console: every lit monitor and the hands on the keys are in it.</summary>
    public class ScreensLookTests
    {
        const float Aspect = 16f / 9f;

        /// <summary>The corners of a console's things as they stand (the operator at +Z): its row of monitors, the row over it, the keyboard.</summary>
        static List<Vector3> Corners(float aside, float top)
        {
            var c = new List<Vector3>();
            foreach (float x in new[] { -aside, aside })
                foreach (float y in new[] { 0.9f, top })
                    c.Add(new Vector3(x, y, aside > 0.5f ? 0.03f : -0.1f));
            foreach (float x in new[] { 0.06f, 0.3f })
                foreach (float z in new[] { 0.17f, 0.26f })
                    c.Add(new Vector3(x, 0.772f, z));
            return c;
        }

        static float Farthest(Vector3 eye, List<Vector3> corners, Quaternion look, float fov)
        {
            float half = Mathf.Tan(fov / 2f * Mathf.Deg2Rad), most = 0f;
            foreach (var c in corners)
            {
                var p = Quaternion.Inverse(look) * (c - eye);
                Assert.Greater(p.z, 0f, "before the eyes");
                most = Mathf.Max(most, Mathf.Abs(p.x) / p.z / Aspect / half, Mathf.Abs(p.y) / p.z / half);
            }
            return most;
        }

        [Test]
        public void EveryMonitorAndTheHandsAreInThePicture()
        {
            var eye = new Vector3(0.11f, 1.15f, 0.62f);
            foreach (var (aside, top) in new[] { (0.25f, 1.19f), (0.74f, 1.19f), (0.74f, 1.53f) })
            {
                var corners = Corners(aside, top);
                MonitorRules.LookAt(eye, corners, Aspect, out var look, out float fov);
                float most = Farthest(eye, corners, look, fov);
                Assert.LessOrEqual(most, 1f, $"{aside}, {top}: all in the picture ({fov:0} degrees)");
                Assert.Greater(most, 0.8f, $"{aside}, {top}: and no smaller than it must be ({fov:0} degrees)");
                Assert.Less(Mathf.Abs((look * Vector3.right).y), 1e-3f, "level");
                Assert.Less((look * Vector3.forward).z, -0.8f, "at the console");
            }
        }

        [Test]
        public void TheLookIsNeitherASpyglassNorAFishEye()
        {
            var one = new List<Vector3> { new(-0.05f, 1f, -2f), new(0.05f, 1.1f, -2f) };
            MonitorRules.LookAt(new Vector3(0f, 1.1f, 1f), one, Aspect, out _, out float narrow);
            Assert.GreaterOrEqual(narrow, 40f);
            MonitorRules.LookAt(new Vector3(0f, 1.1f, 1f), one, Aspect, out _, out float kiosk, MonitorRules.LookLeastKiosk);
            Assert.Less(kiosk, narrow, "a kiosk's small screen is looked at closer");
            MonitorRules.LookAt(new Vector3(0f, 1.1f, 0.15f), Corners(0.74f, 1.53f), Aspect, out var look, out float wide);
            Assert.LessOrEqual(wide, MonitorRules.LookMost + 1e-3f);
            Assert.Less((look * Vector3.forward).z, 0f);
        }
    }
}
