using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What a detector's zone takes up of the world (<see cref="FieldShape"/>).</summary>
    public class FieldBallTests
    {
        /// <summary>What the frustum is asked about: no point of a zone lies outside its ball, and a narrow cone's is about half the one round its lens.</summary>
        [Test]
        public void AZoneLiesWhollyInItsBall()
        {
            var rng = new System.Random(11);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            foreach (float angle in new[] { 20f, 60f, 90f, 120f, 170f, 360f })
            {
                var f = FieldView.Cone(new Vector3(3f, 2f, -1f), new Vector3(1f, -0.6f, 0.4f), angle, 10f, Color.blue);
                FieldShape.Ball(f, out var middle, out float radius);
                for (int i = 0; i < 2000; i++)
                {
                    var p = f.From + new Vector3(R(-10f, 10f), R(-10f, 10f), R(-10f, 10f));
                    if (FieldShape.Inside(f.From, f.Forward.normalized, angle * 0.5f, f.Range, p) < 0f) continue;
                    Assert.LessOrEqual((p - middle).magnitude, radius + 1e-3f, $"{angle} degrees: {p}");
                }
                if (angle < 70f) Assert.Less(radius, 6f);
            }
        }
    }
}
