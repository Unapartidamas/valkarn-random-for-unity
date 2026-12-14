// Copyright (c) Una Partida Mas. All rights reserved.
// Licensed under the MIT license.
//
// Bit-identical logarithm and exponential for float on every platform (x64, ARM64, Mono, IL2CPP, CoreCLR, Burst).
//
// MathF.Log/Exp call the platform's libm, and libms differ in the last bit: the same PCG32 stream through the polar
// Gaussian gave different floats on Windows x64 and macOS ARM64 (same .NET 9). These versions use only IEEE 754 basic
// operations (+, -, *, / and integer bit manipulation), which are correctly rounded everywhere, in a fixed order and
// with no fused multiply-add (the JIT does not contract; Burst does not under FloatMode.Deterministic/Default).
// Accuracy: the float results are within 0.5 ulp (measured) over the whole float range.

using System.Runtime.CompilerServices;

namespace UnaPartidaMas.Valkarn.Random.Internal
{
    internal static class DeterministicMath
    {
        // Everything is computed in double and rounded to float once, at the end. Float arithmetic is not the same on
        // every runtime (measured: CoreCLR and Unity's Mono gave different bits for the same float expression), while
        // double +, -, *, / and sqrt are correctly rounded IEEE 754 on all of them (SSE2/NEON, no x87, no contraction).
        const double Ln2 = 0.69314718055994530942;
        const double Sqrt2 = 1.41421356237309504880;

        /// <summary>Natural logarithm, bit-identical on every platform and runtime. x ≤ 0 gives −∞ (0) or NaN (negative).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Log(float x) => (float)LogD(x);

        /// <summary>e^x, bit-identical on every platform and runtime.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Exp(float x) => (float)ExpD(x);

        /// <summary>Natural logarithm of a double built from a float (≈ 1e-12 relative), basic operations only.</summary>
        public static double LogD(double x)
        {
            if (!(x > 0.0)) return x == 0.0 ? double.NegativeInfinity : double.NaN;
            if (double.IsPositiveInfinity(x)) return x;

            // x = m · 2^e with m in [1, 2), from the bits (exact).
            ulong bits = FloatConversion.AsULong(x);
            int e = (int)((bits >> 52) & 0x7FF) - 1023;
            if (((bits >> 52) & 0x7FF) == 0)
            {
                bits = FloatConversion.AsULong(x * 4503599627370496.0); // 2^52
                e = (int)((bits >> 52) & 0x7FF) - 1023 - 52;
            }
            double m = FloatConversion.AsDouble((bits & 0x000FFFFFFFFFFFFFUL) | 0x3FF0000000000000UL);
            if (m > Sqrt2) { m *= 0.5; e++; }

            // log m = 2·atanh(s), s = (m − 1)/(m + 1), |s| ≤ 0.1716: odd series to s^21.
            double f = m - 1.0;
            double s = f / (2.0 + f);
            double z = s * s;
            double p = 1.0 / 21.0;
            p = p * z + 1.0 / 19.0;
            p = p * z + 1.0 / 17.0;
            p = p * z + 1.0 / 15.0;
            p = p * z + 1.0 / 13.0;
            p = p * z + 1.0 / 11.0;
            p = p * z + 1.0 / 9.0;
            p = p * z + 1.0 / 7.0;
            p = p * z + 1.0 / 5.0;
            p = p * z + 1.0 / 3.0;
            p = p * z + 1.0;
            return e * Ln2 + 2.0 * s * p;
        }

        /// <summary>e^x in double (≈ 1e-13 relative), basic operations only. Saturates outside the float range.</summary>
        public static double ExpD(double x)
        {
            if (double.IsNaN(x)) return x;
            if (x > 88.8) return double.PositiveInfinity;
            if (x < -104.0) return 0.0;

            // x = k·ln2 + r, |r| ≤ ln2/2; e^x = 2^k · e^r.
            double kf = x * 1.4426950408889634;
            int k = (int)(kf + (kf >= 0.0 ? 0.5 : -0.5));
            double r = x - k * Ln2;

            // e^r by Taylor to r^13 (|r| ≤ 0.347).
            double q = 1.0 / 6227020800.0;
            q = q * r + 1.0 / 479001600.0;
            q = q * r + 1.0 / 39916800.0;
            q = q * r + 1.0 / 3628800.0;
            q = q * r + 1.0 / 362880.0;
            q = q * r + 1.0 / 40320.0;
            q = q * r + 1.0 / 5040.0;
            q = q * r + 1.0 / 720.0;
            q = q * r + 1.0 / 120.0;
            q = q * r + 1.0 / 24.0;
            q = q * r + 1.0 / 6.0;
            q = q * r + 0.5;
            q = q * r + 1.0;
            q = q * r + 1.0;
            return q * FloatConversion.AsDouble((ulong)(k + 1023) << 52);
        }
    }
}
