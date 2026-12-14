// Copyright (c) Una Partida Mas. All rights reserved.
// Licensed under the MIT license.

using System;
using NUnit.Framework;
using UnaPartidaMas.Valkarn.Random.Distributions;
using UnaPartidaMas.Valkarn.Random.Internal;

namespace UnaPartidaMas.Valkarn.Random.Tests
{
    /// <summary>
    /// Golden fingerprints: the same values must come out on every platform and runtime. Measured identical on Windows x64
    /// and macOS ARM64 (.NET 9) and in Unity (Mono and Burst); with MathF.Log in float the Gaussian differed (3F548FE6D2A8185C on x64, 3ED2140DBE038B90 on
    /// ARM64). If one of these fails, the library no longer gives the same numbers everywhere, or its algorithm changed:
    /// both break every saved seed that depends on it.
    /// </summary>
    [TestFixture]
    public class CrossPlatformDeterminismTests
    {
        static ulong Fnv(ulong h, uint bits) => (h ^ bits) * 1099511628211UL;

        [Test]
        public void GaussianPolar_GoldenFingerprint()
        {
            ulong h = 1469598103934665603UL;
            for (ulong id = 0; id < 20000; id++)
            {
                var rng = new Pcg32(SplitMix64.Derive(0x504346384C4F4F4BUL, id));
                for (int k = 0; k < 32; k++)
                {
                    uint bits = FloatConversion.AsUInt(GaussianSampler.SamplePolar(ref rng, 0f, 1f));
                    for (int b = 0; b < 4; b++) h = Fnv(h, (bits >> (8 * b)) & 0xFF);
                }
            }
            Assert.AreEqual(0xAB79B44329FF0602UL, h, "polar Gaussian differs from the cross-platform golden value");
        }

        [Test]
        public void LogExp_GoldenFingerprint_AndAccuracy()
        {
            ulong h = 1469598103934665603UL;
            double worstLog = 0, worstExp = 0;
            for (uint bits = 0x00000001; bits < 0x7F800000; bits += 4093)
            {
                float x = FloatConversion.AsFloat(bits);
                float l = DeterministicMath.Log(x);
                worstLog = Math.Max(worstLog, Ulps(l, Math.Log(x)));
                h = Fnv(h, FloatConversion.AsUInt(l));
            }
            for (float x = -103.9f; x < 88.7f; x += 0.0013f)
            {
                float e = DeterministicMath.Exp(x);
                double t = Math.Exp(x);
                if (t < 1.2e-38) continue;
                worstExp = Math.Max(worstExp, Ulps(e, t));
                h = Fnv(h, FloatConversion.AsUInt(e));
            }
            Assert.Less(worstLog, 1.0, "log error in ulp");
            Assert.Less(worstExp, 1.0, "exp error in ulp");
            Assert.AreEqual(0xD3F8D3780722A904UL, h, "log/exp differ from the cross-platform golden value");
        }

        [Test]
        public void Log_EdgeCases()
        {
            Assert.AreEqual(float.NegativeInfinity, DeterministicMath.Log(0f));
            Assert.IsNaN(DeterministicMath.Log(-1f));
            Assert.AreEqual(float.PositiveInfinity, DeterministicMath.Log(float.PositiveInfinity));
            Assert.AreEqual(0f, DeterministicMath.Log(1f));
            Assert.AreEqual(1f, DeterministicMath.Exp(0f));
            Assert.AreEqual(float.PositiveInfinity, DeterministicMath.Exp(100f));
            Assert.AreEqual(0f, DeterministicMath.Exp(-200f));
        }

        static double Ulps(float value, double truth)
        {
            float t = (float)truth;
            float next = FloatConversion.AsFloat(FloatConversion.AsUInt(Math.Abs(t)) + 1);
            double ulp = next - Math.Abs(t);
            return Math.Abs(value - truth) / ulp;
        }
    }
}
