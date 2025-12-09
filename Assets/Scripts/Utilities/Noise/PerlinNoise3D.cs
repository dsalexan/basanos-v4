using System;
using Basanos.Utilities.Mathematics;

namespace Basanos.Utilities.Mathematics.Noise {
    /// <summary>
    /// 3D Perlin noise implementation.
    /// </summary>
    public sealed class PerlinNoise3D {
        #region Fields

        private readonly int[] perm;

        #endregion

        #region Constructor

        public PerlinNoise3D(int seed = 1337) {
            // Build permutation table
            perm = new int[512];
            var p = new int[256];

            var rng = new System.Random(seed);
            for (int i = 0; i < 256; i++)
                p[i] = i;

            // Fisher–Yates shuffle
            for (int i = 255; i > 0; i--) {
                int j = rng.Next(i + 1);
                (p[i], p[j]) = (p[j], p[i]);
            }

            for (int i = 0; i < 512; i++)
                perm[i] = p[i & 255];
        }

        #endregion

        #region Public Methods

        public double Sample(Double3 p) {
            double x = p.x;
            double y = p.y;
            double z = p.z;

            // Find unit cube that contains point
            int X = FastFloor(x) & 255;
            int Y = FastFloor(y) & 255;
            int Z = FastFloor(z) & 255;

            // Relative position within cube
            x -= System.Math.Floor(x);
            y -= System.Math.Floor(y);
            z -= System.Math.Floor(z);

            // Fade curves for each coordinate
            double u = Fade(x);
            double v = Fade(y);
            double w = Fade(z);

            // Hash coordinates of the 8 cube corners
            int A  = perm[X] + Y;
            int AA = perm[A] + Z;
            int AB = perm[A + 1] + Z;
            int B  = perm[X + 1] + Y;
            int BA = perm[B] + Z;
            int BB = perm[B + 1] + Z;

            // Add blended results from the 8 corners of the cube
            double res = Lerp(
                Lerp(
                    Lerp(Grad(perm[AA],     x,     y,     z),
                         Grad(perm[BA],     x - 1, y,     z),     u),
                    Lerp(Grad(perm[AB],     x,     y - 1, z),
                         Grad(perm[BB],     x - 1, y - 1, z),     u),
                    v),
                Lerp(
                    Lerp(Grad(perm[AA + 1], x,     y,     z - 1),
                         Grad(perm[BA + 1], x - 1, y,     z - 1), u),
                    Lerp(Grad(perm[AB + 1], x,     y - 1, z - 1),
                         Grad(perm[BB + 1], x - 1, y - 1, z - 1), u),
                    v),
                w);

            // Perlin output is roughly in [-1,1]
            return res;
        }

        #endregion

        #region Private Methods

        private static int FastFloor(double x) => x > 0 ? (int)x : (int)x - 1;

        private static double Fade(double t) {
            // 6t^5 - 15t^4 + 10t^3
            return t * t * t * (t * (t * 6 - 15) + 10);
        }

        private static double Lerp(double a, double b, double t) => a + t * (b - a);

        private static double Grad(int hash, double x, double y, double z) {
            // 12 gradient directions
            int h = hash & 15;
            double u = h < 8 ? x : y;
            double v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
            return (((h & 1) == 0) ? u : -u) + (((h & 2) == 0) ? v : -v);
        }

        #endregion
    }
}

