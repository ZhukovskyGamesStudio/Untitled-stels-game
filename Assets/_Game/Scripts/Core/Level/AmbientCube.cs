using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// An ambient cube — the light falling on faces along +x, −x, +y, −y, +z, −z (a probe of <see cref="RoomRadiosity"/>) —
    /// as the spherical harmonics the engine's lit shaders read.
    /// </summary>
    public static class AmbientCube
    {
        static readonly Vector3[] Axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        // the six coefficients that can tell the six faces apart: the constant, the three linear ones, z² and x² − y²
        static readonly int[] Terms = { 0, 1, 2, 3, 6, 8 };
        static float[,] s_FromFaces; // [term, face]: the coefficient per unit of light on a face

        /// <summary>
        /// The harmonics whose value along each axis is the cube's face there, times <paramref name="scale"/>. The engine's
        /// own evaluation is asked once what each coefficient gives along the axes (its constants and signs are not ours
        /// to guess), and that is turned round.
        /// </summary>
        public static SphericalHarmonicsL2 ToSH(ReadOnlySpan<Vector3> six, float scale = 1f)
        {
            s_FromFaces ??= Calibrate();
            var sh = new SphericalHarmonicsL2();
            for (int t = 0; t < Terms.Length; t++)
            {
                var sum = Vector3.zero;
                for (int f = 0; f < 6; f++) sum += six[f] * s_FromFaces[t, f];
                for (int c = 0; c < 3; c++) sh[c, Terms[t]] = sum[c] * scale;
            }
            return sh;
        }

        /// <summary>What each of the six coefficients reads along the six axes, inverted (Gauss–Jordan).</summary>
        static float[,] Calibrate()
        {
            const int n = 6;
            var m = new double[n, n * 2]; // [face, term | identity]
            var read = new Color[n];
            for (int t = 0; t < n; t++)
            {
                var one = new SphericalHarmonicsL2();
                one[0, Terms[t]] = 1f;
                one.Evaluate(Axes, read);
                for (int f = 0; f < n; f++) m[f, t] = read[f].r;
            }
            for (int i = 0; i < n; i++) m[i, n + i] = 1.0;
            for (int col = 0; col < n; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < n; r++)
                    if (Math.Abs(m[r, col]) > Math.Abs(m[pivot, col])) pivot = r;
                if (Math.Abs(m[pivot, col]) < 1e-9) throw new InvalidOperationException("AmbientCube: the engine's harmonics do not tell the six axes apart");
                for (int k = 0; k < n * 2; k++) (m[col, k], m[pivot, k]) = (m[pivot, k], m[col, k]);
                double d = m[col, col];
                for (int k = 0; k < n * 2; k++) m[col, k] /= d;
                for (int r = 0; r < n; r++)
                {
                    if (r == col) continue;
                    double by = m[r, col];
                    if (by == 0.0) continue;
                    for (int k = 0; k < n * 2; k++) m[r, k] -= by * m[col, k];
                }
            }
            var inverse = new float[n, n];
            for (int t = 0; t < n; t++)
                for (int f = 0; f < n; f++) inverse[t, f] = (float)m[t, n + f];
            return inverse;
        }
    }
}
