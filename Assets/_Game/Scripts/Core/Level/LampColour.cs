using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The colour of a lamp's white from its colour temperature (pure): the point on the Planckian locus (CIE 1931, Kim et
    /// al. 2002 fit, 1667–25000 K), moved off it by Duv (CIE 1960 uv, positive = above the locus, toward green — as
    /// fluorescent tubes drift — negative toward magenta), seen by an eye adapted to <c>adapted</c> kelvin (von Kries in
    /// linear sRGB: a lamp of that temperature draws white). Returned in sRGB with its brightest channel at 1, as Light
    /// colours are given.
    /// </summary>
    public static class LampColour
    {
        /// <summary>The white of a lamp of <paramref name="kelvin"/> and <paramref name="duv"/> to an eye adapted to <paramref name="adapted"/> kelvin (sRGB, max channel 1).</summary>
        public static Color White(float kelvin, float duv, float adapted)
        {
            var lamp = Linear(kelvin, duv);
            var eye = Linear(adapted, 0f);
            var c = new Color(lamp.r / eye.r, lamp.g / eye.g, lamp.b / eye.b);
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            c = new Color(c.r / max, c.g / max, c.b / max);
            return new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), 1f);
        }

        /// <summary>Linear sRGB of the light of <paramref name="kelvin"/> off the locus by <paramref name="duv"/>, luminance 1.</summary>
        public static Color Linear(float kelvin, float duv)
        {
            float t = Mathf.Clamp(kelvin, 1667f, 25000f);
            var (u, v) = Uv(t);
            if (duv != 0f)
            {
                var (u2, v2) = Uv(t + 10f); // (the locus's direction here, toward the blue end; its normal turned to larger v: above it, green)
                float du = u2 - u, dv = v2 - v, len = Mathf.Sqrt(du * du + dv * dv);
                if (len > 1e-9f) { u += dv / len * duv; v += -du / len * duv; }
            }
            float d = 2f * u - 8f * v + 4f;
            float x = 3f * u / d, y = 2f * v / d;
            float X = x / y, Y = 1f, Z = (1f - x - y) / y;
            return new Color(
                Mathf.Max(0f, 3.2406f * X - 1.5372f * Y - 0.4986f * Z),
                Mathf.Max(0f, -0.9689f * X + 1.8758f * Y + 0.0415f * Z),
                Mathf.Max(0f, 0.0557f * X - 0.2040f * Y + 1.0570f * Z));
        }

        /// <summary>The Planckian locus at <paramref name="t"/> kelvin in CIE 1960 uv.</summary>
        static (float u, float v) Uv(float t)
        {
            double T = t, x = T <= 4000.0
                ? -0.2661239e9 / (T * T * T) - 0.2343589e6 / (T * T) + 0.8776956e3 / T + 0.179910
                : -3.0258469e9 / (T * T * T) + 2.1070379e6 / (T * T) + 0.2226347e3 / T + 0.240390;
            double y = T <= 2222.0 ? -1.1063814 * x * x * x - 1.34811020 * x * x + 2.18555832 * x - 0.20219683
                : T <= 4000.0 ? -0.9549476 * x * x * x - 1.37418593 * x * x + 2.09137015 * x - 0.16748867
                : 3.0817580 * x * x * x - 5.87338670 * x * x + 3.75112997 * x - 0.37001483;
            double den = -2.0 * x + 12.0 * y + 3.0;
            return ((float)(4.0 * x / den), (float)(6.0 * y / den));
        }
    }
}
